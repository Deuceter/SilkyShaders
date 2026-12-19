using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace SCSKiller.Linux.Core.Pipelines;

public enum SteamFossilizeArchiveValidationStatus
{
    Missing,
    Empty,
    ToolUnavailable,
    Opened,
    Failed,
    TimedOut
}

public sealed record SteamFossilizeTagValidation(
    int Tag,
    int RecordCount,
    int ExitCode,
    string? Error);

public sealed record SteamFossilizeArchiveValidation(
    string Path,
    SteamFossilizeArchiveKind Kind,
    long SizeBytes,
    SteamFossilizeArchiveValidationStatus Status,
    IReadOnlyList<SteamFossilizeTagValidation> Tags,
    string? Error)
{
    public bool OpenedSuccessfully =>
        Status == SteamFossilizeArchiveValidationStatus.Opened;
}

public sealed record SteamFossilizeExecutableCheck(
    string Path,
    bool Exists,
    bool? IsExecutable,
    string Note);

public sealed record SteamFossilizeBucketValidation(
    string BucketId,
    string EngineName,
    int? VendorId,
    bool HasUniqueBaseArchive,
    bool AllPresentInputsReadable,
    IReadOnlyList<SteamFossilizeArchiveValidation> Archives,
    IReadOnlyList<string> Warnings)
{
    public bool InputValidationPassed =>
        HasUniqueBaseArchive
        && AllPresentInputsReadable;
}

public sealed record SteamFossilizeInputValidationReport(
    string AppId,
    bool Eligible,
    string FossilizeListPath,
    IReadOnlyList<SteamFossilizeExecutableCheck> ReplayExecutables,
    IReadOnlyList<SteamFossilizeBucketValidation> Buckets,
    IReadOnlyList<string> Warnings)
{
    public bool InputValidationPassed =>
        Eligible
        && Buckets.Count > 0
        && Buckets.Any(bucket => bucket.InputValidationPassed);

    // Stage 3 is validation only. This never authorizes replay.
    public bool IsExecutionEnabled => false;

    // Vulkan driver/GPU compatibility requires a separate capability check.
    public bool GpuCompatibilityEvaluated => false;
}

/// <summary>
/// Read-only validator for Steam Fossilize bucket inputs.
///
/// Uses fossilize-list to open and enumerate existing archives.
/// It does not merge, modify, copy, rename, delete, or replay Steam data.
/// </summary>
public sealed class SteamFossilizeInputValidator
{
    private static readonly Regex HashLine = new(
        @"^\s*[0-9a-fA-F]{16}\s*$",
        RegexOptions.Compiled | RegexOptions.Multiline);

    private static readonly int[] PipelineTags = { 4, 6, 7, 9 };
    private static readonly int[] ApplicationTags = { 1, 2, 3, 4, 6, 7, 9 };

    private readonly TimeSpan _commandTimeout;

    public SteamFossilizeInputValidator(TimeSpan? commandTimeout = null)
    {
        _commandTimeout = commandTimeout ?? TimeSpan.FromSeconds(45);

        if (_commandTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(commandTimeout));
    }

    public async Task<SteamFossilizeInputValidationReport> ValidateAsync(
        SteamFossilizeReplayPlan plan,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var warnings = new List<string>(plan.Warnings);
        var executableChecks = plan.ReplayExecutableCandidates
            .Select(CheckExecutable)
            .ToArray();

        var tools = FossilizeLocator.FindTools();
        string listPath = tools?.List ?? string.Empty;

        if (tools is null)
        {
            warnings.Add(
                "Local Fossilize tools were not found. Archive contents could not be enumerated.");
        }

        var bucketResults = new List<SteamFossilizeBucketValidation>();

        if (!plan.Eligible)
        {
            warnings.Add("Input validation skipped because the game is not eligible.");
        }
        else
        {
            foreach (var bucket in plan.Buckets)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var archivePaths = bucket.PipelineArchives
                    .Concat(bucket.PipelineArchiveShards)
                    .Concat(bucket.ApplicationArchives)
                    .Concat(bucket.ReplayWhitelists)
                    .Concat(bucket.ReplayCaches)
                    .Distinct(StringComparer.Ordinal)
                    .ToArray();

                var archiveResults = new List<SteamFossilizeArchiveValidation>();

                foreach (string path in archivePaths)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var kind = FindKind(bucket, path);
                    int[] tags = TagsFor(kind);

                    archiveResults.Add(
                        await ValidateArchiveAsync(
                            path,
                            kind,
                            tags,
                            listPath,
                            cancellationToken));
                }

                bool uniqueBase = bucket.PipelineArchives.Count == 1;

                var warningsForBucket = new List<string>(bucket.Warnings);

                if (!uniqueBase)
                {
                    warningsForBucket.Add(
                        $"Expected exactly one base pipeline archive; found {bucket.PipelineArchives.Count}.");
                }

                if (bucket.ReplayWhitelists.Count == 0)
                {
                    warningsForBucket.Add(
                        "No replay whitelist discovered. This is not treated as proof the bucket is unusable.");
                }

                if (bucket.ReplayCaches.Count == 0)
                {
                    warningsForBucket.Add(
                        "No replay cache discovered. Existing replay markers cannot be assessed.");
                }

                bool allReadable =
                    tools is not null
                    && archiveResults.Count > 0
                    && archiveResults.All(result => result.OpenedSuccessfully);

                if (!allReadable)
                {
                    warningsForBucket.Add(
                        "One or more present bucket inputs could not be confirmed readable.");
                }

                bucketResults.Add(new SteamFossilizeBucketValidation(
                    bucket.BucketId,
                    bucket.EngineName ?? "(unknown)",
                    bucket.VendorId,
                    uniqueBase,
                    allReadable,
                    archiveResults,
                    warningsForBucket));
            }
        }

        return new SteamFossilizeInputValidationReport(
            plan.AppId,
            plan.Eligible,
            listPath,
            executableChecks,
            bucketResults,
            warnings.Distinct(StringComparer.Ordinal).ToArray());
    }

    private async Task<SteamFossilizeArchiveValidation> ValidateArchiveAsync(
        string path,
        SteamFossilizeArchiveKind kind,
        IReadOnlyList<int> tags,
        string listPath,
        CancellationToken cancellationToken)
    {
        FileInfo info;

        try
        {
            info = new FileInfo(path);

            if (!info.Exists)
            {
                return Result(
                    path, kind, 0,
                    SteamFossilizeArchiveValidationStatus.Missing,
                    "Archive file does not exist.");
            }

            if (info.Length <= 0)
            {
                return Result(
                    path, kind, info.Length,
                    SteamFossilizeArchiveValidationStatus.Empty,
                    "Archive file is empty.");
            }
        }
        catch (Exception ex)
        {
            return Result(
                path, kind, 0,
                SteamFossilizeArchiveValidationStatus.Failed,
                ex.Message);
        }

        if (string.IsNullOrWhiteSpace(listPath))
        {
            return Result(
                path, kind, info.Length,
                SteamFossilizeArchiveValidationStatus.ToolUnavailable,
                "fossilize-list is unavailable.");
        }

        var tagResults = new List<SteamFossilizeTagValidation>();
        bool timedOut = false;
        bool failed = false;

        foreach (int tag in tags)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var tagResult = await RunListAsync(
                listPath, path, tag, cancellationToken);

            tagResults.Add(tagResult);

            if (tagResult.ExitCode == -2)
                timedOut = true;
            else if (tagResult.ExitCode != 0)
                failed = true;

            if (timedOut)
                break;
        }

        var status = timedOut
            ? SteamFossilizeArchiveValidationStatus.TimedOut
            : failed
                ? SteamFossilizeArchiveValidationStatus.Failed
                : SteamFossilizeArchiveValidationStatus.Opened;

        string? error = failed || timedOut
            ? string.Join(
                " | ",
                tagResults
                    .Where(tag => tag.Error is not null)
                    .Select(tag => $"tag {tag.Tag}: {tag.Error}"))
            : null;

        return new SteamFossilizeArchiveValidation(
            path, kind, info.Length, status, tagResults, error);
    }

    private async Task<SteamFossilizeTagValidation> RunListAsync(
        string executable,
        string archive,
        int tag,
        CancellationToken cancellationToken)
    {
        using var process = new Process();

        process.StartInfo = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        process.StartInfo.ArgumentList.Add(archive);
        process.StartInfo.ArgumentList.Add("--tag");
        process.StartInfo.ArgumentList.Add(
            tag.ToString(CultureInfo.InvariantCulture));

        try
        {
            if (!process.Start())
            {
                return new SteamFossilizeTagValidation(
                    tag, 0, -1, "Could not start fossilize-list.");
            }

            Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
            Task<string> stderrTask = process.StandardError.ReadToEndAsync();

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken);

            timeout.CancelAfter(_commandTimeout);

            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                try
                {
                    if (!process.HasExited)
                        process.Kill(entireProcessTree: true);
                }
                catch { }

                await process.WaitForExitAsync();

                if (cancellationToken.IsCancellationRequested)
                    throw;

                await Task.WhenAll(stdoutTask, stderrTask);

                return new SteamFossilizeTagValidation(
                    tag, 0, -2,
                    $"Enumeration exceeded {_commandTimeout.TotalSeconds:N0} seconds.");
            }

            string stdout = await stdoutTask;
            string stderr = await stderrTask;

            int count = HashLine.Matches(stdout).Count;

            string? error = process.ExitCode == 0
                ? null
                : Truncate(
                    string.IsNullOrWhiteSpace(stderr) ? stdout : stderr,
                    1200);

            return new SteamFossilizeTagValidation(
                tag,
                count,
                process.ExitCode,
                error);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new SteamFossilizeTagValidation(
                tag, 0, -1, ex.Message);
        }
    }

    private static SteamFossilizeExecutableCheck CheckExecutable(string path)
    {
        if (!File.Exists(path))
        {
            return new SteamFossilizeExecutableCheck(
                path, false, false, "Executable candidate is missing.");
        }

        try
        {
            UnixFileMode mode = File.GetUnixFileMode(path);

            bool executable =
                (mode & (UnixFileMode.UserExecute
                    | UnixFileMode.GroupExecute
                    | UnixFileMode.OtherExecute)) != 0;

            return new SteamFossilizeExecutableCheck(
                path,
                true,
                executable,
                executable
                    ? "File exists and has an execute permission bit."
                    : "File exists but has no execute permission bit.");
        }
        catch (Exception ex)
        {
            return new SteamFossilizeExecutableCheck(
                path, true, null,
                $"Could not inspect executable permissions: {ex.Message}");
        }
    }

    private static SteamFossilizeArchiveKind FindKind(
        SteamFossilizeReplayBucketPlan bucket,
        string path)
    {
        if (bucket.PipelineArchives.Contains(path, StringComparer.Ordinal))
            return SteamFossilizeArchiveKind.PipelineArchive;

        if (bucket.PipelineArchiveShards.Contains(path, StringComparer.Ordinal))
            return SteamFossilizeArchiveKind.PipelineArchiveShard;

        if (bucket.ApplicationArchives.Contains(path, StringComparer.Ordinal))
            return SteamFossilizeArchiveKind.ApplicationArchive;

        if (bucket.ReplayWhitelists.Contains(path, StringComparer.Ordinal))
            return SteamFossilizeArchiveKind.ReplayWhitelist;

        if (bucket.ReplayCaches.Contains(path, StringComparer.Ordinal))
            return SteamFossilizeArchiveKind.ReplayCache;

        return SteamFossilizeArchiveKind.Other;
    }

    private static int[] TagsFor(SteamFossilizeArchiveKind kind) =>
        kind == SteamFossilizeArchiveKind.ApplicationArchive
            ? ApplicationTags
            : kind is SteamFossilizeArchiveKind.PipelineArchive
                or SteamFossilizeArchiveKind.PipelineArchiveShard
                or SteamFossilizeArchiveKind.ReplayWhitelist
                or SteamFossilizeArchiveKind.ReplayCache
                    ? PipelineTags
                    : Array.Empty<int>();

    private static SteamFossilizeArchiveValidation Result(
        string path,
        SteamFossilizeArchiveKind kind,
        long size,
        SteamFossilizeArchiveValidationStatus status,
        string error) =>
        new(path, kind, size, status,
            Array.Empty<SteamFossilizeTagValidation>(), error);

    private static string Truncate(string value, int maximum) =>
        value.Length <= maximum ? value : value[..maximum] + "...";
}
