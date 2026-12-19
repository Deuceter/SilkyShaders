using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace SCSKiller.Linux.Core.Pipelines;

/// <summary>
/// A GPU target resolved by the Vulkan inspector.
/// CompatibilityConfirmed must only be true after PCI identity and bucket
/// feature requirements have been checked against the actual Vulkan device.
/// </summary>
public sealed record SteamFossilizeGpuTarget(
    string PciId,
    string Fingerprint,
    string PipelineCacheUuid,
    int VendorId,
    int VulkanDeviceIndex,
    bool CompatibilityConfirmed,
    bool DescriptorBuffer,
    bool? DescriptorHeap,
    bool BufferDeviceAddress)
{
    public bool? DescriptorHeapCaptureReplay { get; init; }
}

public enum SteamFossilizeReplayExecutionStatus
{
    Completed,
    ProcessFailed,
    TimedOut,
    Cancelled,
    InputChanged
}

public sealed record SteamFossilizeArchiveSnapshot(
    string Path,
    long SizeBytes,
    long LastWriteTimeUtcTicks)
{
    public string Sha256 { get; init; } = "";
}

public sealed record SteamFossilizeProcessInfo(
    int ProcessId,
    int ParentProcessId,
    string Name);

public sealed record SteamFossilizeReplayExecutionResult(
    SteamFossilizeReplayExecutionStatus Status,
    string AppId,
    string BucketId,
    string GpuPciId,
    int VulkanDeviceIndex,
    string RunDirectory,
    string LogPath,
    string ProcessManifestPath,
    int? ProcessId,
    int? ParentProcessId,
    int? ExitCode,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset FinishedAtUtc,
    double ElapsedSeconds,
    bool TimedOut,
    bool Cancelled,
    bool ProcessTreeKillAttempted,
    bool InputsUnchanged,
    string Message)
{
    public string? ReplayCachePath { get; init; }
    public string? ReplayCacheBackupDirectory { get; init; }
    public bool ReplayCacheMerged { get; init; }
    public int? ReplayCacheMergedEntries { get; init; }
}

public sealed record SteamFossilizeReplayExecutionRequest(
    SteamFossilizeReplayPlan Plan,
    SteamFossilizeInputValidationReport Validation,
    string BucketId,
    string ReplayExecutable,
    string PerGameCacheRoot,
    string? SelectedGpuPciId = null,
    TimeSpan? Timeout = null);

/// <summary>
/// Executes one validated Steam Fossilize bucket using Steam's own cache layout.
///
/// Source pipeline archives are staged privately and verified. Replay markers are
/// written to the selected bucket's UUID-specific Steam replay-cache stem, then
/// numbered Fossilize fragments are merged into Steam's canonical replay ledger.
/// RADV writes its driver cache into the game's Steam shadercache/AMDv1 directory.
/// Backend A remains separate and unchanged.
/// </summary>
public sealed class SteamFossilizeReplayExecutor
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim>
        InProcessLocks = new(StringComparer.Ordinal);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private static readonly TimeSpan DefaultTimeout =
        TimeSpan.FromHours(4);

    private readonly record struct FozEntryKey(
        ulong A, ulong B, ulong C, ulong D, ulong E);

    private static FozEntryKey GetFozEntryKey(ReadOnlySpan<byte> header) =>
        new(
            BinaryPrimitives.ReadUInt64LittleEndian(header[..8]),
            BinaryPrimitives.ReadUInt64LittleEndian(header.Slice(8, 8)),
            BinaryPrimitives.ReadUInt64LittleEndian(header.Slice(16, 8)),
            BinaryPrimitives.ReadUInt64LittleEndian(header.Slice(24, 8)),
            BinaryPrimitives.ReadUInt64LittleEndian(header.Slice(32, 8)));

    public async Task<SteamFossilizeReplayExecutionResult> ExecuteAsync(
        SteamFossilizeReplayExecutionRequest request,
        Action<string>? outputLine = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Plan);
        ArgumentNullException.ThrowIfNull(request.Validation);

        ValidateRequest(request);

        SteamFossilizeReplayBucketPlan bucket =
            request.Plan.Buckets.Single(x => x.BucketId == request.BucketId);

        SteamFossilizeVulkanInspectionReport inspection =
            await new SteamFossilizeVulkanInspector().InspectAsync(
                request.SelectedGpuPciId,
                bucket,
                cancellationToken);

        if (!inspection.CompatibilityConfirmed || inspection.Target is null)
        {
            string details = string.Join(
                Environment.NewLine,
                inspection.Diagnostics);

            throw new InvalidOperationException(
                "Steam Fossilize GPU compatibility inspection failed."
                + (string.IsNullOrWhiteSpace(details)
                    ? string.Empty
                    : Environment.NewLine + details));
        }

        SteamFossilizeGpuTarget gpu = inspection.Target;

        TimeSpan timeout = request.Timeout ?? DefaultTimeout;
        if (timeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(
                nameof(request.Timeout), "Replay timeout must be positive.");

        SteamFossilizeReplayBucketPlan selectedBucket =
            request.Plan.Buckets.Single(x => x.BucketId == request.BucketId);
        string bucketDirectory = Path.GetFullPath(selectedBucket.BucketDirectoryPath);

        string gpuDirectoryName = SafeComponent(gpu.Fingerprint);
        string bucketDirectoryName = SafeComponent(request.BucketId);

        string perGameCacheRoot = Path.GetFullPath(request.PerGameCacheRoot);

        // Derive the only valid pipeline-cache root from the selected
        // Steam library and this game's App ID.
        string expectedPipelineRoot = Path.GetFullPath(Path.Combine(
            selectedBucket.LibraryPath,
            "steamapps",
            "shadercache",
            request.Plan.AppId,
            "fozpipelinesv6"));

        const string flatRootPrefix = "flat-root-";
        bool isFlatRootBucket = request.BucketId.StartsWith(
            flatRootPrefix, StringComparison.Ordinal);

        string pipelineRootDirectory;

        if (isFlatRootBucket)
        {
            // Recompute the ID using the planner's authoritative generator.
            string expectedFlatRootBucketId =
                SteamFossilizeReplayPlanner.CreateFlatRootBucketId(
                    selectedBucket.LibraryPath);

            if (!string.Equals(
                    request.BucketId,
                    expectedFlatRootBucketId,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "The synthetic flat-root bucket ID does not match its library.");
            }

            // A flat-root bucket is the fozpipelinesv6 directory itself.
            // Do not accept an arbitrary directory just because its ID
            // has the synthetic prefix.
            if (!string.Equals(
                    bucketDirectory,
                    expectedPipelineRoot,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "The synthetic flat-root bucket does not resolve to "
                    + "this game's Steam fozpipelinesv6 directory.");
            }

            pipelineRootDirectory = bucketDirectory;
        }
        else
        {
            // Ordinary Steam buckets must remain direct children of
            // this game's fozpipelinesv6 directory.
            pipelineRootDirectory = Path.GetDirectoryName(bucketDirectory)
                ?? throw new IOException(
                    "The Steam bucket has no parent directory.");

            if (!string.Equals(
                    pipelineRootDirectory,
                    expectedPipelineRoot,
                    StringComparison.Ordinal)
                || !string.Equals(
                    Path.GetFileName(bucketDirectory),
                    $"steamapprun_pipeline_cache.{request.BucketId}",
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "The selected bucket is not under this game's Steam "
                    + "shadercache/fozpipelinesv6 directory.");
            }
        }

        // Both layouts share the same shader-cache parent:
        // <appid>/fozpipelinesv6/<bucket>  -> <appid>
        // <appid>/fozpipelinesv6           -> <appid>
        string shaderCacheDirectory = Path.GetFullPath(
            Path.Combine(pipelineRootDirectory, ".."));

        if (!string.Equals(
                Path.GetFileName(shaderCacheDirectory),
                request.Plan.AppId,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "The selected Steam pipeline root does not belong "
                + "to this game's shader cache.");
        }

        string replayCacheUuid = ResolveReplayCacheUuid(
            gpu.PipelineCacheUuid,
            bucket);
        string replayCacheStem = Path.Combine(bucketDirectory, "replay_cache");
        string replayCachePath = Path.Combine(
            bucketDirectory,
            $"replay_cache.{replayCacheUuid}.foz");

        string amdPipelineCacheDirectory = Path.Combine(
            shaderCacheDirectory,
            "AMDv1");

        if (gpu.VendorId == 0x1002)
            Directory.CreateDirectory(amdPipelineCacheDirectory);

        string executionBucketRoot = Path.Combine(
            perGameCacheRoot,
            "steam-fossilize",
            bucketDirectoryName);

        string executionRoot = Path.Combine(
            executionBucketRoot,
            gpuDirectoryName);

        Directory.CreateDirectory(executionBucketRoot);
        SetPrivateDirectoryPermissions(executionBucketRoot);
        Directory.CreateDirectory(executionRoot);
        SetPrivateDirectoryPermissions(executionRoot);

        // One lock per Steam bucket, not per GPU fingerprint: two GPU targets
        // must never concurrently mutate the same bucket's replay-cache state.
        string lockPath = Path.Combine(executionBucketRoot, ".executor.lock");

        await using FileStream runLock = await AcquireLockAsync(
            lockPath, cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        // Establish the UUID-specific Steam ledger baseline immediately after
        // acquiring our exclusive bucket/GPU lock, before staging or replay work.
        SteamFossilizeArchiveSnapshot[] replayCacheBefore =
            SnapshotReplayCacheFiles(bucketDirectory, replayCacheUuid);

        string runName =
            "run-" +
            DateTimeOffset.UtcNow.ToString(
                "yyyyMMdd'T'HHmmssfff'Z'",
                CultureInfo.InvariantCulture) +
            "-" + Guid.NewGuid().ToString("N")[..8];

        string runDirectory = Path.Combine(executionRoot, runName);
        string replayCacheBackupDirectory =
            Path.Combine(runDirectory, "replay-cache-backups");

        string logPath = Path.Combine(runDirectory, "run.log");
        string stdoutPath = Path.Combine(runDirectory, "stdout.log");
        string stderrPath = Path.Combine(runDirectory, "stderr.log");
        string manifestPath = Path.Combine(runDirectory, "process.json");

        Directory.CreateDirectory(runDirectory);
        Directory.CreateDirectory(replayCacheBackupDirectory);

        SetPrivateDirectoryPermissions(runDirectory);
        SetPrivateDirectoryPermissions(replayCacheBackupDirectory);

        string[] databases = GetDatabaseInputs(bucket);
        string? whitelist = GetWhitelist(bucket);

        string[] inputPaths = databases
            .Concat(whitelist is null ? Array.Empty<string>() : new[] { whitelist })
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        // Capture the original source state before staging.
        SteamFossilizeArchiveSnapshot[] before =
            SnapshotInputs(inputPaths);

        string privateInputsDirectory =
            Path.Combine(runDirectory, "inputs");

        Directory.CreateDirectory(privateInputsDirectory);
        SetPrivateDirectoryPermissions(privateInputsDirectory);

        // Fossilize receives private copies, never the Steam originals.
        Dictionary<string, string> copiedInputs =
            CopyInputsToPrivateDirectory(
                inputPaths,
                before,
                privateInputsDirectory);

        // Refuse to launch if an original changed during staging.
        SteamFossilizeArchiveSnapshot[] afterStaging =
            SnapshotInputs(inputPaths);

        if (!SnapshotsEqual(before, afterStaging))
            throw new IOException(
                "A Steam source archive changed while private replay inputs were being staged. Replay was not started.");

        string[] privateInputPaths = inputPaths
            .Select(path => copiedInputs[path])
            .ToArray();

        SteamFossilizeArchiveSnapshot[] privateCopiesBefore =
            SnapshotInputs(privateInputPaths);

        string[] replayCacheBackupFiles = BackupReplayCacheFiles(
            bucketDirectory,
            replayCacheUuid,
            replayCacheBackupDirectory);

        SteamFossilizeArchiveSnapshot[] replayCacheAfterBackup =
            SnapshotReplayCacheFiles(bucketDirectory, replayCacheUuid);

        if (!SnapshotsEqual(replayCacheBefore, replayCacheAfterBackup))
            throw new IOException(
                "Steam's existing UUID-specific replay cache changed while its backup was being created.");

        // Match Steam's positional database order: the game's own archive first,
        // followed by the shared Steam pipeline archive and any discovered shards.
        var arguments = databases
            .Select(path => copiedInputs[path])
            .ToList();

        arguments.AddRange(new[]
        {
            "--device-index",
            gpu.VulkanDeviceIndex.ToString(CultureInfo.InvariantCulture),
            "--num-threads",
            "2",
            "--spirv-val",
            "--replayer-cache",
            replayCacheStem,
            "--progress",
            "--timeout-seconds",
            "10"
        });

        if (whitelist is not null)
        {
            arguments.Add("--on-disk-validation-whitelist");
            string copiedWhitelist = copiedInputs[whitelist];
            arguments.Add(Path.Combine(
                Path.GetDirectoryName(copiedWhitelist)!,
                Path.GetFileNameWithoutExtension(copiedWhitelist)));
        }

        if (whitelist is not null
            && Path.GetFileName(databases[0]).Equals(
                "steamapp_pipeline_cache.foz",
                StringComparison.OrdinalIgnoreCase))
        {
            arguments.Add("--implicit-whitelist");
            arguments.Add("0");
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = request.ReplayExecutable,
            WorkingDirectory = runDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        // Remove inherited overlays/layers and cache-disable switches. Steam's
        // replay runs against the driver directly, not the desktop overlay stack.
        foreach (string variable in new[]
        {
            "MESA_SHADER_CACHE_DISABLE",
            "MESA_GLSL_CACHE_DISABLE",
            "VK_INSTANCE_LAYERS",
            "VK_LOADER_LAYERS_ENABLE",
            "ENABLE_VK_LAYER_VALVE_steam_fossilize_1",
            "ENABLE_VK_LAYER_VALVE_steam_overlay_1",
            "LD_PRELOAD"
        })
        {
            startInfo.Environment.Remove(variable);
        }

        // Match Steam's per-game driver-cache environment. The game's shadercache
        // root is shared; RADV's AMD Vulkan pipeline cache lives specifically in AMDv1.
        string mesaCacheMaxSize =
            SCSKiller.Linux.Core.SettingsManager.Load().MesaMaxCacheSize;

        startInfo.Environment["MESA_SHADER_CACHE_DIR"] =
            shaderCacheDirectory;
        startInfo.Environment["MESA_GLSL_CACHE_DIR"] =
            shaderCacheDirectory;
        startInfo.Environment["MESA_SHADER_CACHE_MAX_SIZE"] =
            mesaCacheMaxSize;
        startInfo.Environment["MESA_GLSL_CACHE_MAX_SIZE"] =
            mesaCacheMaxSize;
        startInfo.Environment["MESA_DISK_CACHE_SINGLE_FILE"] = "1";
        string readOnlyFozDatabases = string.Join(
            ",",
            new[] { "steam_cache", "steam_precompiled" }
                .Concat(request.Plan.Buckets.Select(
                    plannedBucket => $"steam_precompiled_{plannedBucket.BucketId}"))
                .Distinct(StringComparer.Ordinal));
        startInfo.Environment["MESA_DISK_CACHE_READ_ONLY_FOZ_DBS"] =
            readOnlyFozDatabases;

        if (gpu.VendorId == 0x1002)
        {
            startInfo.Environment["AMD_VK_PIPELINE_CACHE_PATH"] =
                amdPipelineCacheDirectory;
            startInfo.Environment["AMD_VK_PIPELINE_CACHE_FILENAME"] =
                "steamapp_shader_cache";
            startInfo.Environment["AMD_VK_USE_PIPELINE_CACHE"] = "1";

            string radvDebug = Environment.GetEnvironmentVariable("RADV_DEBUG") ?? "";
            if (!radvDebug.Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Contains("nomemorycache", StringComparer.OrdinalIgnoreCase))
            {
                startInfo.Environment["RADV_DEBUG"] =
                    string.IsNullOrWhiteSpace(radvDebug)
                        ? "nomemorycache"
                        : radvDebug + ",nomemorycache";
            }
        }

        // Replay only against the driver, without overlays or implicit layers.
        startInfo.Environment["VK_LOADER_LAYERS_DISABLE"] = "~implicit~";
        startInfo.Environment["DISABLE_MANGOHUD"] = "1";

        foreach (string argument in arguments)
            startInfo.ArgumentList.Add(argument);

        DateTimeOffset startedAt = DateTimeOffset.UtcNow;
        DateTimeOffset finishedAt = startedAt;

        int? processId = null;
        int? parentProcessId = null;
        int? exitCode = null;

        bool timedOut = false;
        bool cancelled = false;
        bool killAttempted = false;
        bool inputsUnchanged = false;

        IReadOnlyList<SteamFossilizeProcessInfo> treeBeforeKill =
            Array.Empty<SteamFossilizeProcessInfo>();

        IReadOnlyList<SteamFossilizeProcessInfo> treeAfterExit =
            Array.Empty<SteamFossilizeProcessInfo>();

        string? processError = null;

        using var process = new Process { StartInfo = startInfo };

        var outputSync = new object();

        await using var combinedWriter = new StreamWriter(
            new FileStream(
                logPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.Read))
        {
            AutoFlush = true
        };

        Task stdoutTask = Task.CompletedTask;
        Task stderrTask = Task.CompletedTask;

        try
        {
            string? activeProcess = FindActiveSteamGameOrReplay(
                request.Plan.AppId,
                bucketDirectory);

            if (activeProcess is not null)
                throw new InvalidOperationException(
                    $"Refusing Steam-integrated replay while a game or Steam replay is active: {activeProcess}");

            SteamFossilizeArchiveSnapshot[] sourcesBeforeLaunch =
                SnapshotInputs(inputPaths);
            SteamFossilizeArchiveSnapshot[] copiesBeforeLaunch =
                SnapshotInputs(privateInputPaths);
            SteamFossilizeArchiveSnapshot[] ledgerBeforeLaunch =
                SnapshotReplayCacheFiles(bucketDirectory, replayCacheUuid);

            if (!SnapshotsEqual(before, sourcesBeforeLaunch)
                || !SnapshotsEqual(privateCopiesBefore, copiesBeforeLaunch)
                || !SnapshotsEqual(replayCacheBefore, ledgerBeforeLaunch))
            {
                throw new IOException(
                    "A source archive, staged copy, or backed-up Steam replay-cache file changed before process launch.");
            }

            activeProcess = FindActiveSteamGameOrReplay(
                request.Plan.AppId,
                bucketDirectory);

            if (activeProcess is not null)
                throw new InvalidOperationException(
                    $"Refusing Steam-integrated replay immediately before launch: {activeProcess}");

            if (!process.Start())
                throw new InvalidOperationException(
                    "Steam fossilize_replay did not start.");

            processId = process.Id;
            parentProcessId = ReadParentProcessId(process.Id);

            startedAt = DateTimeOffset.UtcNow;

            stdoutTask = PumpOutputAsync(
                process.StandardOutput,
                stdoutPath,
                "OUT",
                combinedWriter,
                outputSync,
                outputLine);

            stderrTask = PumpOutputAsync(
                process.StandardError,
                stderrPath,
                "ERR",
                combinedWriter,
                outputSync,
                outputLine);

            using var timeoutSource =
                CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken);

            timeoutSource.CancelAfter(timeout);

            try
            {
                await process.WaitForExitAsync(timeoutSource.Token);
            }
            catch (OperationCanceledException)
            {
                cancelled = cancellationToken.IsCancellationRequested;
                timedOut = !cancelled;

                killAttempted = true;
                treeBeforeKill = CaptureProcessTree(process.Id);

                try
                {
                    if (!process.HasExited)
                        process.Kill(entireProcessTree: true);
                }
                catch (Exception ex)
                {
                    processError = "Process-tree termination error: " + ex.Message;
                }

                try
                {
                    await process.WaitForExitAsync(CancellationToken.None);
                }
                catch (Exception ex)
                {
                    processError = (processError is null ? "" : processError + " | ")
                        + "Wait after termination failed: " + ex.Message;
                }
            }

            await Task.WhenAll(stdoutTask, stderrTask);

            if (process.HasExited)
                exitCode = process.ExitCode;

            treeAfterExit = CaptureProcessTree(process.Id);
        }
        catch (Exception ex)
        {
            processError = ex.ToString();

            if (processId.HasValue)
            {
                try
                {
                    if (!process.HasExited)
                    {
                        killAttempted = true;
                        treeBeforeKill = CaptureProcessTree(process.Id);
                        process.Kill(entireProcessTree: true);
                        await process.WaitForExitAsync(CancellationToken.None);
                    }
                }
                catch { }
            }

            try
            {
                await Task.WhenAll(stdoutTask, stderrTask);
            }
            catch { }
        }
        finally
        {
            finishedAt = DateTimeOffset.UtcNow;
        }

        SteamFossilizeArchiveSnapshot[] after = SnapshotInputs(inputPaths);

        SteamFossilizeArchiveSnapshot[] privateCopiesAfter =
            SnapshotInputs(privateInputPaths);

        SteamFossilizeArchiveSnapshot[] replayCacheAfterReplay =
            SnapshotReplayCacheFiles(bucketDirectory, replayCacheUuid);

        bool privateCopiesUnchanged =
            SnapshotsEqual(privateCopiesBefore, privateCopiesAfter);

        bool replayCacheInputsUnchanged =
            ReplayCacheSnapshotsPreserved(
                replayCacheBefore,
                replayCacheAfterReplay);

        inputsUnchanged =
            SnapshotsEqual(before, afterStaging) &&
            SnapshotsEqual(before, after) &&
            privateCopiesUnchanged &&
            replayCacheInputsUnchanged;

        if (!inputsUnchanged)
        {
            await combinedWriter.WriteLineAsync(
                "WARNING: Source archives, staged copies, or pre-existing UUID-specific Steam replay-cache files changed unexpectedly.");
        }

        bool replayCacheMerged = false;
        int? replayCacheMergedEntries = null;
        string[] quarantinedReplayCacheFiles = Array.Empty<string>();
        string[] truncatedReplayCacheTailFilesIgnored = Array.Empty<string>();

        if (exitCode == 0
            && processError is null
            && !timedOut
            && !cancelled
            && inputsUnchanged)
        {
            try
            {
                string? activeProcess = FindActiveSteamGameOrReplay(
                    request.Plan.AppId,
                    bucketDirectory);

                if (activeProcess is not null)
                    throw new InvalidOperationException(
                        $"Refusing replay-cache merge while a game or Steam replay is active: {activeProcess}");

                replayCacheMergedEntries =
                    MergeReplayCacheFragments(
                        replayCachePath,
                        out truncatedReplayCacheTailFilesIgnored);

                if (truncatedReplayCacheTailFilesIgnored.Length > 0)
                {
                    string affectedFiles = string.Join(
                        ", ",
                        truncatedReplayCacheTailFilesIgnored.Select(
                            path => Path.GetFileName(path)));

                    await combinedWriter.WriteLineAsync(
                        "INFO: Valve-compatible recovery ignored an incomplete final " +
                        $"Fossilize entry in {truncatedReplayCacheTailFilesIgnored.Length} " +
                        $"replay-cache file(s): {affectedFiles}");
                }

                replayCacheMerged = true;
            }
            catch (Exception ex)
            {
                processError = "Steam replay-cache merge failed: " + ex.Message;
                await combinedWriter.WriteLineAsync("ERROR: " + processError);
            }
        }

        if (!replayCacheMerged && replayCacheInputsUnchanged)
        {
            try
            {
                string? activeProcess = FindActiveSteamGameOrReplay(
                    request.Plan.AppId,
                    bucketDirectory);

                if (activeProcess is null)
                {
                    quarantinedReplayCacheFiles =
                        QuarantineNewReplayCacheFiles(
                            replayCacheBefore,
                            replayCacheAfterReplay,
                            runDirectory);
                }
            }
            catch (Exception ex)
            {
                processError = (processError is null ? "" : processError + " | ")
                    + "Could not quarantine unmerged replay-cache output: "
                    + ex.Message;
            }
        }

        SteamFossilizeArchiveSnapshot[] replayCacheAfterMerge =
            SnapshotReplayCacheFiles(bucketDirectory, replayCacheUuid);

        string message = processError
            ?? (timedOut
                ? $"Replay exceeded the {timeout} timeout."
                : cancelled
                    ? "Replay was cancelled; process-tree termination was requested."
                    : !inputsUnchanged
                        ? "Replay inputs or pre-existing Steam replay-cache files changed during execution."
                        : exitCode == 0 && replayCacheMerged
                            ? "Steam Fossilize replay and UUID-specific replay-cache merge completed successfully."
                            : exitCode == 0
                                ? "The replayer exited successfully, but the Steam replay-cache ledger was not verified."
                                : $"Steam Fossilize replay exited with code {exitCode?.ToString(CultureInfo.InvariantCulture) ?? "unknown"}.");

        SteamFossilizeReplayExecutionStatus status =
            !inputsUnchanged
                ? SteamFossilizeReplayExecutionStatus.InputChanged
                : timedOut
                    ? SteamFossilizeReplayExecutionStatus.TimedOut
                    : cancelled
                        ? SteamFossilizeReplayExecutionStatus.Cancelled
                        : exitCode == 0
                            && processError is null
                            && replayCacheMerged
                                ? SteamFossilizeReplayExecutionStatus.Completed
                                : SteamFossilizeReplayExecutionStatus.ProcessFailed;

        var manifest = new
        {
            SchemaVersion = 3,
            AppId = request.Plan.AppId,
            BucketId = request.BucketId,
            BucketDirectory = bucketDirectory,

            Gpu = new
            {
                gpu.PciId,
                gpu.Fingerprint,
                gpu.PipelineCacheUuid,
                gpu.VendorId,
                gpu.VulkanDeviceIndex,
                gpu.CompatibilityConfirmed,
                gpu.DescriptorBuffer,
                gpu.DescriptorHeap,
                gpu.DescriptorHeapCaptureReplay,
                gpu.BufferDeviceAddress,
                DescriptorHeapCaptureReplaySupported =
                    inspection.DescriptorHeapCaptureReplaySupported
            },

            Executable = request.ReplayExecutable,
            Arguments = arguments,
            WorkingDirectory = runDirectory,

            Process = new
            {
                ProcessId = processId,
                ParentProcessId = parentProcessId,
                ParentProcessAtLaunch = Environment.ProcessId,
                ExitCode = exitCode,
                StartedAtUtc = startedAt,
                FinishedAtUtc = finishedAt,
                ElapsedSeconds = (finishedAt - startedAt).TotalSeconds,
                TimedOut = timedOut,
                Cancelled = cancelled,
                ProcessTreeKillAttempted = killAttempted,
                ProcessTreeBeforeTermination = treeBeforeKill,
                ProcessTreeAfterExit = treeAfterExit,
                Error = processError
            },

            Inputs = new
            {
                OriginalPaths = inputPaths,
                PrivateDirectory = privateInputsDirectory,
                Before = before,
                AfterStaging = afterStaging,
                PrivateCopiesBefore = privateCopiesBefore,
                PrivateCopiesAfter = privateCopiesAfter,
                PrivateCopiesUnchanged = privateCopiesUnchanged,
                After = after,
                ReplayCacheBefore = replayCacheBefore,
                ReplayCacheAfterBackup = replayCacheAfterBackup,
                ReplayCacheAfterReplay = replayCacheAfterReplay,
                ReplayCacheAfterMerge = replayCacheAfterMerge,
                ReplayCachePreExistingFilesUnchanged = replayCacheInputsUnchanged,
                Unchanged = inputsUnchanged
            },

            SteamIntegration = new
            {
                ShaderCacheDirectory = shaderCacheDirectory,
                AmdPipelineCacheDirectory = gpu.VendorId == 0x1002
                    ? amdPipelineCacheDirectory
                    : null,
                ReplayCacheStem = replayCacheStem,
                ReplayCacheUuid = replayCacheUuid,
                ReplayCachePath = replayCachePath,
                ReplayCacheBackupDirectory = replayCacheBackupDirectory,
                ReplayCacheBackupFiles = replayCacheBackupFiles,
                ReplayCacheMerged = replayCacheMerged,
                ReplayCacheMergedEntries = replayCacheMergedEntries,
                TruncatedReplayCacheTailFilesIgnored = truncatedReplayCacheTailFilesIgnored,
                QuarantinedReplayCacheFiles = quarantinedReplayCacheFiles
            },

            Outputs = new
            {
                Log = logPath,
                Stdout = stdoutPath,
                Stderr = stderrPath,
                SteamReplayCache = replayCachePath
            },

            Result = new
            {
                Status = status.ToString(),
                Message = message
            }
        };

        await File.WriteAllTextAsync(
            manifestPath,
            JsonSerializer.Serialize(manifest, JsonOptions),
            CancellationToken.None);

        return new SteamFossilizeReplayExecutionResult(
            status,
            request.Plan.AppId,
            request.BucketId,
            gpu.PciId,
            gpu.VulkanDeviceIndex,
            runDirectory,
            logPath,
            manifestPath,
            processId,
            parentProcessId,
            exitCode,
            startedAt,
            finishedAt,
            (finishedAt - startedAt).TotalSeconds,
            timedOut,
            cancelled,
            killAttempted,
            inputsUnchanged,
            message)
        {
            ReplayCachePath = replayCachePath,
            ReplayCacheBackupDirectory = replayCacheBackupDirectory,
            ReplayCacheMerged = replayCacheMerged,
            ReplayCacheMergedEntries = replayCacheMergedEntries
        };
    }

    private static void ValidateRequest(
        SteamFossilizeReplayExecutionRequest request)
    {
        if (!request.Plan.Eligible || !request.Validation.Eligible)
            throw new InvalidOperationException(
                "Steam replay is not eligible for this game.");

        if (!string.Equals(
                request.Plan.AppId,
                request.Validation.AppId,
                StringComparison.Ordinal))
            throw new InvalidOperationException(
                "The replay plan and validation report belong to different AppIDs.");

        if (string.IsNullOrWhiteSpace(request.BucketId))
            throw new ArgumentException("A bucket ID is required.");

        var matchingPlans = request.Plan.Buckets
            .Where(x => x.BucketId == request.BucketId)
            .ToArray();

        if (matchingPlans.Length != 1)
            throw new InvalidOperationException(
                "The requested bucket is missing or ambiguous in the replay plan.");

        var matchingValidation = request.Validation.Buckets
            .Where(x => x.BucketId == request.BucketId)
            .ToArray();

        if (matchingValidation.Length != 1)
            throw new InvalidOperationException(
                "The requested bucket is missing or ambiguous in the validation report.");

        // Do not use the report's aggregate InputValidationPassed property.
        if (!matchingValidation[0].InputValidationPassed)
            throw new InvalidOperationException(
                $"Bucket '{request.BucketId}' did not pass its own input validation.");

        SteamFossilizeReplayBucketPlan bucket = matchingPlans[0];

        if (bucket.State != SteamFossilizeReplayPlanState.CandidateForInputValidation)
            throw new InvalidOperationException(
                $"Bucket '{request.BucketId}' does not have exactly one base pipeline archive.");

        if (bucket.ReplayWhitelists.Count > 1)
            throw new InvalidOperationException(
                "Multiple replay whitelists were found; input selection is ambiguous.");

        if (string.IsNullOrWhiteSpace(request.ReplayExecutable) ||
            !File.Exists(request.ReplayExecutable))
            throw new FileNotFoundException(
                "The selected Steam replay executable does not exist.",
                request.ReplayExecutable);

        string executable = Path.GetFullPath(request.ReplayExecutable);

        if (!request.Plan.ReplayExecutableCandidates.Any(path =>
                SamePath(path, executable)))
            throw new InvalidOperationException(
                "The selected replay executable was not discovered by Steam inventory.");

        var executableChecks = request.Validation.ReplayExecutables
            .Where(x => SamePath(x.Path, executable))
            .ToArray();

        if (executableChecks.Length != 1 ||
            !executableChecks[0].Exists ||
            executableChecks[0].IsExecutable != true)
            throw new InvalidOperationException(
                "The selected replay executable did not pass executable validation.");

        string[] expectedArchives = GetDatabaseInputs(bucket)
            .Concat(bucket.ReplayWhitelists)
            .ToArray();

        foreach (string path in expectedArchives)
        {
            var checks = request.Validation.Buckets
                .Single(x => x.BucketId == request.BucketId)
                .Archives
                .Where(x => SamePath(x.Path, path))
                .ToArray();

            if (checks.Length != 1 ||
                checks[0].Status != SteamFossilizeArchiveValidationStatus.Opened)
                throw new InvalidOperationException(
                    $"Archive did not pass validation or is ambiguous: {path}");
        }

        if (string.IsNullOrWhiteSpace(request.PerGameCacheRoot))
            throw new ArgumentException("A per-game cache root is required.");
    }

    private static string[] GetDatabaseInputs(
        SteamFossilizeReplayBucketPlan bucket)
    {
        if (bucket.PipelineArchives.Count != 1)
            throw new InvalidOperationException(
                "Exactly one base pipeline archive is required.");

        if (bucket.ApplicationArchives.Count > 1)
            throw new InvalidOperationException(
                "Multiple application pipeline archives were found; Steam input order is ambiguous.");

        string[] databases = bucket.ApplicationArchives
            .OrderBy(x => x, StringComparer.Ordinal)
            .Concat(new[] { bucket.PipelineArchives[0] })
            .Concat(bucket.PipelineArchiveShards
                .OrderBy(ShardNumber)
                .ThenBy(x => x, StringComparer.Ordinal))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (databases.Length == 0)
            throw new InvalidOperationException(
                "No positional Fossilize databases were selected.");

        return databases;
    }

    private static string? GetWhitelist(
        SteamFossilizeReplayBucketPlan bucket)
    {
        if (bucket.ReplayWhitelists.Count == 0)
            return null;

        if (bucket.ReplayWhitelists.Count != 1)
            throw new InvalidOperationException(
                "Replay whitelist selection is ambiguous.");

        return Path.GetFullPath(bucket.ReplayWhitelists[0]);
    }

    private static Dictionary<string, string> CopyInputsToPrivateDirectory(
        IReadOnlyList<string> sourcePaths,
        IReadOnlyList<SteamFossilizeArchiveSnapshot> sourceSnapshots,
        string privateDirectory)
    {
        var snapshotsByPath = sourceSnapshots.ToDictionary(
            x => x.Path,
            StringComparer.Ordinal);

        var copies = new Dictionary<string, string>(
            StringComparer.Ordinal);

        for (int i = 0; i < sourcePaths.Count; i++)
        {
            string sourcePath = Path.GetFullPath(sourcePaths[i]);

            if (!snapshotsByPath.TryGetValue(
                    sourcePath, out SteamFossilizeArchiveSnapshot? expected))
                throw new IOException(
                    $"No original integrity snapshot exists for: {sourcePath}");

            string fileName = Path.GetFileName(sourcePath);

            string destinationPath = Path.Combine(
                privateDirectory,
                $"{i:D3}-{fileName}");

            if (File.Exists(destinationPath))
                throw new IOException(
                    $"Private replay input already exists: {destinationPath}");

            File.Copy(sourcePath, destinationPath, overwrite: false);

            // Keep the private copy user-readable and writable by Fossilize.
            try
            {
                File.SetUnixFileMode(
                    destinationPath,
                    UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
            catch
            {
                // Permission hardening is best-effort.
            }

            var copyInfo = new FileInfo(destinationPath);
            copyInfo.Refresh();

            string copyHash;
            using (FileStream stream = File.OpenRead(destinationPath))
            {
                copyHash = Convert.ToHexString(
                    SHA256.HashData(stream)).ToLowerInvariant();
            }

            if (!copyInfo.Exists ||
                copyInfo.Length != expected.SizeBytes ||
                !string.Equals(
                    copyHash,
                    expected.Sha256,
                    StringComparison.Ordinal))
            {
                throw new IOException(
                    $"Private replay input failed size or SHA-256 verification: {sourcePath}");
            }

            copies.Add(sourcePath, destinationPath);
        }

        return copies;
    }

    private static SteamFossilizeArchiveSnapshot[] SnapshotInputs(
        IReadOnlyList<string> paths)
    {
        var snapshots = new List<SteamFossilizeArchiveSnapshot>();

        foreach (string path in paths)
        {
            var info = new FileInfo(path);
            info.Refresh();

            if (!info.Exists || info.Length <= 0)
                throw new IOException(
                    $"A replay input is missing or empty: {path}");

            // Capture metadata before hashing.
            long sizeBeforeHash = info.Length;
            long writeTicksBeforeHash = info.LastWriteTimeUtc.Ticks;

            string sha256;

            using (FileStream stream = File.OpenRead(path))
            {
                sha256 = Convert.ToHexString(
                    SHA256.HashData(stream)).ToLowerInvariant();
            }

            // Reject a snapshot if the file changed while being hashed.
            info.Refresh();

            if (!info.Exists ||
                info.Length != sizeBeforeHash ||
                info.LastWriteTimeUtc.Ticks != writeTicksBeforeHash)
            {
                throw new IOException(
                    $"A replay input changed while hashing; a stable integrity snapshot could not be taken: {path}");
            }

            snapshots.Add(new SteamFossilizeArchiveSnapshot(
                Path.GetFullPath(path),
                sizeBeforeHash,
                writeTicksBeforeHash)
            {
                Sha256 = sha256
            });
        }

        return snapshots.ToArray();
    }

    private static bool SnapshotsEqual(
        IReadOnlyList<SteamFossilizeArchiveSnapshot> before,
        IReadOnlyList<SteamFossilizeArchiveSnapshot> after)
    {
        if (before.Count != after.Count)
            return false;

        var afterByPath = after.ToDictionary(
            x => x.Path, StringComparer.Ordinal);

        foreach (var original in before)
        {
            if (!afterByPath.TryGetValue(original.Path, out var current))
                return false;

            if (original.SizeBytes != current.SizeBytes ||
                original.LastWriteTimeUtcTicks != current.LastWriteTimeUtcTicks ||
                !string.Equals(
                    original.Sha256,
                    current.Sha256,
                    StringComparison.Ordinal))
                return false;
        }

        return true;
    }


    private static string ResolveReplayCacheUuid(
        string pipelineCacheUuid,
        SteamFossilizeReplayBucketPlan bucket)
    {
        if (string.IsNullOrWhiteSpace(pipelineCacheUuid))
            throw new InvalidOperationException(
                "The Vulkan inspector returned an empty pipeline-cache UUID.");

        string raw = new string(
            pipelineCacheUuid.Where(Uri.IsHexDigit).ToArray())
            .ToLowerInvariant();

        if (raw.Length != 32)
            throw new InvalidOperationException(
                $"Vulkan pipeline-cache UUID is not a 16-byte hexadecimal value: '{pipelineCacheUuid}'.");

        // Fossilize serializes each UUID byte with its two nibbles reversed.
        var chars = raw.ToCharArray();
        for (int i = 0; i < chars.Length; i += 2)
            (chars[i], chars[i + 1]) = (chars[i + 1], chars[i]);

        string fossilizeKey = new(chars);

        var existingKeys = bucket.ReplayCaches
            .Select(ReplayCacheKeyFromPath)
            .Where(key => key is not null)
            .Cast<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        bool hasFossilizeKey = existingKeys.Contains(fossilizeKey);
        bool hasRawKey = existingKeys.Contains(raw);

        if (hasFossilizeKey && hasRawKey && !string.Equals(
                fossilizeKey, raw, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "The bucket contains replay-cache files matching both the raw Vulkan UUID and Fossilize's byte-nibble-swapped UUID.");
        }

        // Prefer an existing matching Steam ledger. Otherwise use the exact
        // UUID encoding generated by Valve's Fossilize replayer.
        return hasFossilizeKey ? fossilizeKey : hasRawKey ? raw : fossilizeKey;
    }

    private static string? ReplayCacheKeyFromPath(string path)
    {
        string name = Path.GetFileName(path);
        Match match = Regex.Match(
            name,
            @"^replay_cache\.([0-9a-f]{32})(?:\.\d+)?\.foz$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        return match.Success ? match.Groups[1].Value.ToLowerInvariant() : null;
    }

    private static string[] GetReplayCacheFiles(
        string bucketDirectory,
        string uuid)
    {
        string pattern = "^replay_cache\\." + Regex.Escape(uuid)
            + @"(?:\.(\d+))?\.foz$";

        return Directory.EnumerateFiles(
                bucketDirectory,
                "replay_cache.*.foz",
                SearchOption.TopDirectoryOnly)
            .Where(path => Regex.IsMatch(
                Path.GetFileName(path),
                pattern,
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            .OrderBy(path => ReplayCacheShardNumber(path))
            .ThenBy(path => Path.GetFileName(path), StringComparer.Ordinal)
            .ToArray();
    }

    private static int ReplayCacheShardNumber(string path)
    {
        Match match = Regex.Match(
            Path.GetFileName(path),
            @"^replay_cache\.[0-9a-f]{32}\.(\d+)\.foz$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        return match.Success
            && int.TryParse(match.Groups[1].Value, out int number)
                ? number
                : -1;
    }

    private static SteamFossilizeArchiveSnapshot[] SnapshotReplayCacheFiles(
        string bucketDirectory,
        string uuid)
    {
        var snapshots = new List<SteamFossilizeArchiveSnapshot>();

        foreach (string path in GetReplayCacheFiles(bucketDirectory, uuid))
        {
            var info = new FileInfo(path);
            info.Refresh();

            if (!info.Exists)
                throw new IOException(
                    $"A UUID-specific Steam replay-cache file disappeared: {path}");

            long sizeBeforeHash = info.Length;
            long writeTicksBeforeHash = info.LastWriteTimeUtc.Ticks;
            string sha256 = Sha256File(path);

            info.Refresh();

            if (!info.Exists
                || info.Length != sizeBeforeHash
                || info.LastWriteTimeUtc.Ticks != writeTicksBeforeHash)
            {
                throw new IOException(
                    $"A Steam replay-cache file changed while hashing: {path}");
            }

            snapshots.Add(new SteamFossilizeArchiveSnapshot(
                Path.GetFullPath(path),
                sizeBeforeHash,
                writeTicksBeforeHash)
            {
                Sha256 = sha256
            });
        }

        return snapshots.ToArray();
    }

    private static string[] BackupReplayCacheFiles(
        string bucketDirectory,
        string uuid,
        string backupDirectory)
    {
        Directory.CreateDirectory(backupDirectory);
        SetPrivateDirectoryPermissions(backupDirectory);

        SteamFossilizeArchiveSnapshot[] before =
            SnapshotReplayCacheFiles(bucketDirectory, uuid);

        var backups = new List<string>();

        foreach (SteamFossilizeArchiveSnapshot snapshot in before)
        {
            string destination = Path.Combine(
                backupDirectory,
                Path.GetFileName(snapshot.Path));

            if (File.Exists(destination))
                throw new IOException(
                    $"Replay-cache backup destination already exists: {destination}");

            File.Copy(snapshot.Path, destination, overwrite: false);

            try
            {
                File.SetUnixFileMode(
                    destination,
                    UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
            catch
            {
                // Best-effort private backup permissions.
            }

            using (var backupStream = new FileStream(
                destination,
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.Read))
            {
                backupStream.Flush(flushToDisk: true);
            }

            string sourceHash = Sha256File(snapshot.Path);
            string backupHash = Sha256File(destination);

            if (!string.Equals(
                    sourceHash,
                    snapshot.Sha256,
                    StringComparison.Ordinal)
                || !string.Equals(
                    sourceHash,
                    backupHash,
                    StringComparison.Ordinal))
            {
                throw new IOException(
                    $"Replay-cache backup failed SHA-256 verification: {snapshot.Path}");
            }

            backups.Add(destination);
        }

        SteamFossilizeArchiveSnapshot[] after =
            SnapshotReplayCacheFiles(bucketDirectory, uuid);

        if (!SnapshotsEqual(before, after))
            throw new IOException(
                "Steam's existing UUID-specific replay cache changed while its backup was being created.");

        var manifest = backups.Select(path => new
        {
            Path = path,
            SizeBytes = new FileInfo(path).Length,
            Sha256 = Sha256File(path)
        }).ToArray();

        File.WriteAllText(
            Path.Combine(backupDirectory, "backup-manifest.json"),
            JsonSerializer.Serialize(manifest, JsonOptions));

        return backups.ToArray();
    }

    private static string Sha256File(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private static bool ReplayCacheSnapshotsPreserved(
        IReadOnlyList<SteamFossilizeArchiveSnapshot> before,
        IReadOnlyList<SteamFossilizeArchiveSnapshot> after)
    {
        var afterByPath = after.ToDictionary(
            snapshot => snapshot.Path,
            StringComparer.Ordinal);

        foreach (SteamFossilizeArchiveSnapshot original in before)
        {
            if (!afterByPath.TryGetValue(original.Path, out var current))
                return false;

            if (original.SizeBytes != current.SizeBytes
                || original.LastWriteTimeUtcTicks != current.LastWriteTimeUtcTicks
                || !string.Equals(
                    original.Sha256,
                    current.Sha256,
                    StringComparison.Ordinal))
            {
                return false;
            }
        }

        // New numbered shards are expected; pre-existing files must remain intact.
        return true;
    }


    private static string[] QuarantineNewReplayCacheFiles(
        IReadOnlyList<SteamFossilizeArchiveSnapshot> before,
        IReadOnlyList<SteamFossilizeArchiveSnapshot> afterReplay,
        string runDirectory)
    {
        var originalPaths = before
            .Select(snapshot => snapshot.Path)
            .ToHashSet(StringComparer.Ordinal);

        SteamFossilizeArchiveSnapshot[] newFiles = afterReplay
            .Where(snapshot => !originalPaths.Contains(snapshot.Path))
            .ToArray();

        if (newFiles.Length == 0)
            return Array.Empty<string>();

        string quarantineDirectory = Path.Combine(
            runDirectory,
            "unmerged-replay-cache-fragments");

        Directory.CreateDirectory(quarantineDirectory);
        SetPrivateDirectoryPermissions(quarantineDirectory);

        var quarantined = new List<string>();

        foreach (SteamFossilizeArchiveSnapshot snapshot in newFiles)
        {
            string destination = Path.Combine(
                quarantineDirectory,
                Path.GetFileName(snapshot.Path));

            if (File.Exists(destination))
                throw new IOException(
                    $"Quarantine destination already exists: {destination}");

            // Copy and verify before removing the unmerged output from Steam's
            // live bucket. This also works when the private root is another filesystem.
            File.Copy(snapshot.Path, destination, overwrite: false);

            using (var quarantineStream = new FileStream(
                destination,
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.Read))
            {
                quarantineStream.Flush(flushToDisk: true);
            }

            string copiedHash = Sha256File(destination);
            if (!string.Equals(
                    copiedHash,
                    snapshot.Sha256,
                    StringComparison.Ordinal))
            {
                throw new IOException(
                    $"Quarantined replay-cache fragment failed SHA-256 verification: {snapshot.Path}");
            }

            string currentSourceHash = Sha256File(snapshot.Path);
            if (!string.Equals(
                    currentSourceHash,
                    snapshot.Sha256,
                    StringComparison.Ordinal))
            {
                throw new IOException(
                    $"Replay-cache fragment changed during quarantine; original was preserved: {snapshot.Path}");
            }

            File.Delete(snapshot.Path);
            quarantined.Add(destination);
        }

        return quarantined.ToArray();
    }

    private static int MergeReplayCacheFragments(
        string canonicalPath,
        out string[] truncatedTailFilesIgnored)
    {
        truncatedTailFilesIgnored = Array.Empty<string>();

        string bucketDirectory = Path.GetDirectoryName(canonicalPath)
            ?? throw new IOException("Replay-cache path has no parent directory.");

        string uuid = ReplayCacheKeyFromPath(canonicalPath)
            ?? throw new InvalidDataException(
                $"Replay-cache filename does not contain a valid UUID: {canonicalPath}");

        string[] allFiles = GetReplayCacheFiles(bucketDirectory, uuid);
        string[] fragments = allFiles
            .Where(path => !SamePath(path, canonicalPath))
            .ToArray();

        if (fragments.Length == 0)
        {
            if (!File.Exists(canonicalPath))
                throw new IOException(
                    "Fossilize produced no UUID-specific replay-cache base or numbered fragments.");

            int canonicalCount = ValidateFozArchive(
                canonicalPath,
                out bool canonicalTailIgnored);

            if (canonicalTailIgnored)
                truncatedTailFilesIgnored = new[] { canonicalPath };

            return canonicalCount;
        }

        var sources = new List<string>();
        if (File.Exists(canonicalPath))
            sources.Add(canonicalPath);
        sources.AddRange(fragments);

        string temporaryPath = canonicalPath
            + $".merge-{Environment.ProcessId}-{Guid.NewGuid():N}.tmp";

        try
        {
            int written = WriteMergedFozArchive(
                temporaryPath,
                sources,
                out truncatedTailFilesIgnored);

            int verified = ValidateFozArchive(
                temporaryPath,
                out bool mergedTailIgnored);

            if (mergedTailIgnored)
                throw new InvalidDataException(
                    "The merged temporary replay-cache archive still contains an incomplete final entry.");

            if (written != verified)
                throw new InvalidDataException(
                    $"Merged replay-cache entry count mismatch: wrote {written}, verified {verified}.");

            // Same-directory rename gives an atomic replacement on the Steam cache filesystem.
            File.Move(temporaryPath, canonicalPath, overwrite: true);

            int finalCount = ValidateFozArchive(
                canonicalPath,
                out bool canonicalTailIgnored);

            if (canonicalTailIgnored)
                throw new InvalidDataException(
                    "The canonical replay-cache archive still contains an incomplete final entry after merge.");

            if (finalCount != written)
                throw new InvalidDataException(
                    $"Canonical replay-cache verification mismatch: expected {written}, found {finalCount}.");

            // Only remove numbered fragments after the canonical replacement verifies.
            foreach (string fragment in fragments)
                File.Delete(fragment);

            return finalCount;
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                try { File.Delete(temporaryPath); }
                catch { /* Preserve the original and numbered sources if cleanup fails. */ }
            }
        }
    }

    private static int WriteMergedFozArchive(
        string temporaryPath,
        IReadOnlyList<string> sources,
        out string[] truncatedTailFilesIgnored)
    {
        truncatedTailFilesIgnored = Array.Empty<string>();
        var truncatedSources = new List<string>();

        byte[] magic =
        {
            0x81, (byte)'F', (byte)'O', (byte)'S', (byte)'S',
            (byte)'I', (byte)'L', (byte)'I', (byte)'Z', (byte)'E',
            (byte)'D', (byte)'B'
        };

        using var output = new FileStream(
            temporaryPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            1 << 16,
            FileOptions.SequentialScan);

        byte[] archiveHeader = new byte[16];
        magic.CopyTo(archiveHeader, 0);
        archiveHeader[15] = 6;
        output.Write(archiveHeader);

        var seenEntries = new HashSet<FozEntryKey>();
        byte[] payloadBuffer = new byte[1 << 16];
        int written = 0;

        foreach (string sourcePath in sources)
        {
            using var input = new FileStream(
                sourcePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                1 << 16,
                FileOptions.SequentialScan);

            ValidateFozHeader(input, sourcePath);

            long remaining = input.Length - input.Position;
            byte[] entryHeader = new byte[56];

            while (remaining > 0)
            {
                if (remaining < entryHeader.Length)
                {
                    // Valve StreamArchive explicitly permits an incomplete final entry.
                    // Preserve all preceding complete entries and discard this tail.
                    truncatedSources.Add(sourcePath);
                    break;
                }

                input.ReadExactly(entryHeader);
                remaining -= entryHeader.Length;

                uint payloadLength = BinaryPrimitives.ReadUInt32LittleEndian(
                    entryHeader.AsSpan(40, 4));

                if (payloadLength > remaining)
                {
                    // The complete header declares a payload extending beyond EOF.
                    // Match Valve's reader: drop this final entry, not earlier records.
                    truncatedSources.Add(sourcePath);
                    break;
                }

                bool unique = seenEntries.Add(
                    GetFozEntryKey(entryHeader.AsSpan(0, 40)));

                if (unique)
                {
                    output.Write(entryHeader);
                    written++;
                }

                CopyExactly(input, output, payloadLength, unique, payloadBuffer);
                remaining -= payloadLength;
            }
        }

        output.Flush(flushToDisk: true);
        truncatedTailFilesIgnored = truncatedSources.ToArray();
        return written;
    }

    private static int ValidateFozArchive(
        string path,
        out bool truncatedTailIgnored)
    {
        truncatedTailIgnored = false;
        using var input = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            1 << 16,
            FileOptions.SequentialScan);

        ValidateFozHeader(input, path);

        long remaining = input.Length - input.Position;
        byte[] entryHeader = new byte[56];
        var seenEntries = new HashSet<FozEntryKey>();
        byte[] payloadBuffer = new byte[1 << 16];
        int count = 0;

        while (remaining > 0)
        {
            if (remaining < entryHeader.Length)
            {
                // Match Valve StreamArchive: an incomplete final entry is ignored.
                truncatedTailIgnored = true;
                break;
            }

            input.ReadExactly(entryHeader);
            remaining -= entryHeader.Length;

            uint payloadLength = BinaryPrimitives.ReadUInt32LittleEndian(
                entryHeader.AsSpan(40, 4));

            if (payloadLength > remaining)
            {
                // The declared payload runs past EOF; discard only this final entry.
                truncatedTailIgnored = true;
                break;
            }

            FozEntryKey key = GetFozEntryKey(entryHeader.AsSpan(0, 40));
            if (!seenEntries.Add(key))
                throw new InvalidDataException(
                    $"Duplicate Fossilize entry remained after merge in {path}.");

            CopyExactly(input, Stream.Null, payloadLength, write: false, buffer: payloadBuffer);
            remaining -= payloadLength;
            count++;
        }

        return count;
    }

    private static void ValidateFozHeader(Stream input, string path)
    {
        byte[] header = new byte[16];
        input.ReadExactly(header);

        byte[] expectedMagic =
        {
            0x81, (byte)'F', (byte)'O', (byte)'S', (byte)'S',
            (byte)'I', (byte)'L', (byte)'I', (byte)'Z', (byte)'E',
            (byte)'D', (byte)'B'
        };

        if (!header.AsSpan(0, 12).SequenceEqual(expectedMagic))
            throw new InvalidDataException(
                $"Not a Fossilize archive: {path}");

        if (header[15] is < 5 or > 6)
            throw new InvalidDataException(
                $"Unsupported Fossilize archive version {header[15]}: {path}");
    }

    private static void CopyExactly(
        Stream input,
        Stream output,
        uint byteCount,
        bool write,
        byte[] buffer)
    {
        ulong remaining = byteCount;

        while (remaining > 0)
        {
            int requested = (int)Math.Min(
                (ulong)buffer.Length,
                remaining);

            int read = input.Read(buffer, 0, requested);
            if (read <= 0)
                throw new EndOfStreamException(
                    "Unexpected end of Fossilize entry payload.");

            if (write)
                output.Write(buffer, 0, read);

            remaining -= (uint)read;
        }
    }

    private static string? FindActiveSteamGameOrReplay(
        string appId,
        string bucketDirectory)
    {
        string normalizedBucket = Path.GetFullPath(bucketDirectory);

        try
        {
            foreach (string processDirectory in Directory.EnumerateDirectories("/proc"))
            {
                string pidText = Path.GetFileName(processDirectory);
                if (!int.TryParse(pidText, out int pid) || pid == Environment.ProcessId)
                    continue;

                try
                {
                    string commandLine = Encoding.UTF8.GetString(
                        File.ReadAllBytes(Path.Combine(processDirectory, "cmdline")));

                    if (commandLine.Contains(
                            $"SteamLaunch AppId={appId}",
                            StringComparison.OrdinalIgnoreCase))
                    {
                        return $"Steam game launch process PID {pid}";
                    }

                    if (commandLine.Contains(
                            "fossilize_replay",
                            StringComparison.OrdinalIgnoreCase)
                        && commandLine.Contains(
                            normalizedBucket,
                            StringComparison.Ordinal))
                    {
                        return $"Steam Fossilize replay for this bucket (PID {pid})";
                    }

                    string environment = Encoding.UTF8.GetString(
                        File.ReadAllBytes(Path.Combine(processDirectory, "environ")));

                    foreach (string entry in environment.Split('\0'))
                    {
                        const string prefix = "STEAM_COMPAT_DATA_PATH=";
                        if (!entry.StartsWith(prefix, StringComparison.Ordinal))
                            continue;

                        string compatPath = entry[prefix.Length..]
                            .TrimEnd(Path.DirectorySeparatorChar);

                        string expectedSuffix = Path.Combine(
                            "compatdata",
                            appId);

                        if (compatPath.EndsWith(
                                expectedSuffix,
                                StringComparison.Ordinal))
                        {
                            return $"Proton game process using AppID {appId} (PID {pid})";
                        }
                    }
                }
                catch
                {
                    // Processes may exit or restrict /proc reads during enumeration.
                }
            }
        }
        catch
        {
            // If /proc cannot be enumerated, the caller's existing game-running gate remains.
        }

        return null;
    }

    private static int ShardNumber(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        Match match = Regex.Match(name, @"\.(\d+)$");

        return match.Success
            && int.TryParse(match.Groups[1].Value, out int number)
                ? number
                : int.MaxValue;
    }

    private static async Task PumpOutputAsync(
        StreamReader reader,
        string outputPath,
        string label,
        StreamWriter combined,
        object sync,
        Action<string>? callback)
    {
        await using var writer = new StreamWriter(
            new FileStream(
                outputPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.Read))
        {
            AutoFlush = true
        };

        while (await reader.ReadLineAsync() is { } line)
        {
            await writer.WriteLineAsync(line);

            lock (sync)
            {
                combined.WriteLine($"[{label}] {line}");
                combined.Flush();
            }

            try { callback?.Invoke(line); }
            catch { /* Logging callbacks must not break process draining. */ }
        }
    }

    private static async Task<FileStream> AcquireLockAsync(
        string lockPath,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                return new FileStream(
                    lockPath,
                    FileMode.OpenOrCreate,
                    FileAccess.ReadWrite,
                    FileShare.None);
            }
            catch (IOException)
            {
                await Task.Delay(250, cancellationToken);
            }
        }
    }

    private static IReadOnlyList<SteamFossilizeProcessInfo>
        CaptureProcessTree(int rootPid)
    {
        var processes = new Dictionary<int, SteamFossilizeProcessInfo>();

        try
        {
            foreach (string directory in Directory.EnumerateDirectories("/proc"))
            {
                string name = Path.GetFileName(directory);

                if (!int.TryParse(name, out int pid))
                    continue;

                try
                {
                    string stat = File.ReadAllText(
                        Path.Combine(directory, "stat"));

                    int close = stat.LastIndexOf(')');
                    if (close < 0 || close + 2 >= stat.Length)
                        continue;

                    string[] fields = stat[(close + 2)..]
                        .Split(' ', StringSplitOptions.RemoveEmptyEntries);

                    if (fields.Length < 2 ||
                        !int.TryParse(fields[1], out int ppid))
                        continue;

                    string processName = stat[(stat.IndexOf('(') + 1)..close];

                    processes[pid] = new SteamFossilizeProcessInfo(
                        pid, ppid, processName);
                }
                catch { }
            }
        }
        catch { }

        var result = new List<SteamFossilizeProcessInfo>();
        var included = new HashSet<int> { rootPid };

        if (processes.TryGetValue(rootPid, out var root))
            result.Add(root);

        bool changed;
        do
        {
            changed = false;

            foreach (var entry in processes.Values)
            {
                if (included.Contains(entry.ProcessId) ||
                    !included.Contains(entry.ParentProcessId))
                    continue;

                included.Add(entry.ProcessId);
                result.Add(entry);
                changed = true;
            }
        }
        while (changed);

        return result;
    }

    private static int ReadParentProcessId(int pid)
    {
        try
        {
            string stat = File.ReadAllText($"/proc/{pid}/stat");
            int close = stat.LastIndexOf(')');
            if (close < 0)
                return -1;

            string[] fields = stat[(close + 2)..]
                .Split(' ', StringSplitOptions.RemoveEmptyEntries);

            return fields.Length >= 2 &&
                   int.TryParse(fields[1], out int ppid)
                ? ppid
                : -1;
        }
        catch
        {
            return -1;
        }
    }

    private static bool SamePath(string left, string right)
    {
        try
        {
            return string.Equals(
                Path.GetFullPath(left),
                Path.GetFullPath(right),
                StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    private static string SafeComponent(string value)
    {
        var invalid = Path.GetInvalidFileNameChars().ToHashSet();
        var result = new string(value
            .Select(c => invalid.Contains(c) || c == '/' || c == '\\'
                ? '_'
                : c)
            .ToArray());

        result = result.Trim('.', ' ');

        return string.IsNullOrWhiteSpace(result)
            ? "unknown"
            : result;
    }

    private static void SetPrivateDirectoryPermissions(string path)
    {
        try
        {
            File.SetUnixFileMode(
                path,
                UnixFileMode.UserRead |
                UnixFileMode.UserWrite |
                UnixFileMode.UserExecute);
        }
        catch
        {
            // Permission hardening is best-effort; do not hide the main error.
        }
    }
}
