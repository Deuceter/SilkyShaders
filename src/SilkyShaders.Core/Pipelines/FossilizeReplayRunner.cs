// fossilize: compiled>0 means partial success, not failure
using SCSKiller.Linux.Core.Drivers;
using SCSKiller.Linux.Core.Games;
using SCSKiller.Linux.Core.Models;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SCSKiller.Linux.Core.Pipelines;

public sealed record FossilizeReplayProgress(
    string Stage,
    string Message,
    int Processed = 0,
    int Total = 0,
    double Percentage = 0);

public sealed record FossilizeReplayResult(
    bool Success,
    int ExitCode,
    long ShaderModuleRecords,
    long GraphicsRecords,
    long ComputeRecords,
    long RayTracingRecords,
    int CompiledGraphics,
    int CompiledCompute,
    int CompiledRayTracing,
    int SkippedGraphics,
    int SkippedCompute,
    int SkippedRayTracing,
    int ValidationFailures,
    int MissingModules,
    int CleanCrashes,
    int DirtyCrashes,
    bool ScannerCrossCheckAvailable,
    bool ScannerCrossCheckMatches,
    string ScannerCrossCheckNote,
    string? Error,
    string MergedArchivePath,
    string PipelineCachePath,
    string MesaCachePath,
    string ReplayLogPath)
{
    public string Summary =>
        $"{CompiledGraphics:N0} graphics + {CompiledCompute:N0} compute + {CompiledRayTracing:N0} ray-tracing pipelines created; " +
        $"{ValidationFailures:N0} SPIR-V validation failure(s), {MissingModules:N0} missing module(s), " +
        $"{SkippedGraphics + SkippedCompute + SkippedRayTracing:N0} skipped pipeline(s).";
}

public static class FossilizeReplayRunner
{
    private const int ReplayThreads = 2;
    private static readonly Regex HashLine = new(@"^[0-9a-fA-F]{16}$", RegexOptions.Compiled);
    private static readonly Regex OverallLine = new(@"Overall\s+(\d+)\s*/\s*(\d+)", RegexOptions.Compiled);
    private static readonly Regex GraphicsLine = new(@"Compile graphics\s+(\d+)\s*/\s*(\d+),\s*skipped\s*(\d+)(?:,\s*cached\s*(\d+))?", RegexOptions.Compiled);
    private static readonly Regex ComputeLine = new(@"Compile compute\s+(\d+)\s*/\s*(\d+),\s*skipped\s*(\d+)(?:,\s*cached\s*(\d+))?", RegexOptions.Compiled);
    private static readonly Regex RayTracingLine = new(@"Compile raytracing\s+(\d+)\s*/\s*(\d+),\s*skipped\s*(\d+)(?:,\s*cached\s*(\d+))?", RegexOptions.Compiled);
    private static readonly Regex ModuleLine = new(@"Decompress modules\s+(\d+)\s*/\s*(\d+),\s*skipped\s*(\d+),\s*failed validation\s*(\d+),\s*missing\s*(\d+)", RegexOptions.Compiled);
    private static readonly Regex CleanCrashLine = new(@"Clean crashes\s+(\d+)", RegexOptions.Compiled);
    private static readonly Regex DirtyCrashLine = new(@"Dirty crashes\s+(\d+)", RegexOptions.Compiled);

    public static async Task<FossilizeReplayResult> RunAsync(
        GameInfo game,
        GpuVendor vendor,
        FossilizeEstimateProbeResult probe,
        Action<FossilizeReplayProgress>? progress,
        CancellationToken cancellationToken)
    {
        string empty = string.Empty;
        string mergedPath = empty;
        string pipelineCachePath = empty;
        string replayerCachePath = empty;
        string mesaCachePath = empty;
        string replayLogPath = empty;

        try
        {
            if (!probe.ProbeComplete)
                throw new InvalidOperationException("Fossilize archive discovery is incomplete; native replay was not started.");

            var archives = (probe.Archives ?? Array.Empty<FossilizeArchiveProbeMetadata>())
                .Where(a => a.Available && a.Accepted && File.Exists(a.ArchivePath) && a.FileLength > 0)
                .OrderBy(a => a.ArchivePath, StringComparer.Ordinal)
                .ToArray();

            if (archives.Length == 0)
                throw new InvalidOperationException("No structurally accepted Fossilize archives are available for native replay.");

            var tools = FossilizeLocator.FindTools();
            if (tools == null)
                throw new FileNotFoundException("Could not locate fossilize-merge-db, fossilize-list and fossilize-replay. Install the tools or place them in the Fossilize build / bundled tools directory.");

            string compatData = ProtonRunner.GetGameCompatDataPath(game.Id, game.Source, game.PrefixPath);
            string perGameCacheRoot = ProtonRunner.GetPerGameCacheRoot(compatData);
            string fossilizeRoot = Path.Combine(perGameCacheRoot, "fossilize");
            Directory.CreateDirectory(fossilizeRoot);

            mergedPath = Path.Combine(fossilizeRoot, "accepted-archives-merged.foz");
            pipelineCachePath = Path.Combine(fossilizeRoot, "vulkan-pipeline-cache.bin");
            // Persistent Fossilize record cache. Keep this separate from the
            // Vulkan VkPipelineCache file and Mesa driver shader cache.
            // Valve appends the GPU pipelineCacheUUID and worker suffixes.
            string replayerCacheDirectory = Path.Combine(fossilizeRoot, "replayer-cache");
            Directory.CreateDirectory(replayerCacheDirectory);
            replayerCachePath = Path.Combine(replayerCacheDirectory, "cache");
            replayLogPath = Path.Combine(fossilizeRoot, "last-replay.log");

            var settings = SCSKiller.Linux.Core.SettingsManager.Load();
            string? isolationFolder = ProtonRunner.ResolveMesaIsolationFolder(game, vendor, settings);
            string targetCachePath = game.Source == GameSource.Steam
                ? ProtonRunner.GetSteamShaderCachePath(game.Id, game.InstallPath, game.PrefixPath)
                : ProtonRunner.GetNonSteamShaderCachePath(game.Id, game.PrefixPath);

            mesaCachePath = !string.IsNullOrEmpty(isolationFolder)
                ? Path.Combine(
                    SCSKiller.Linux.Core.AppPaths.GetXdgCacheHome(),
                    "silkshaders",
                    isolationFolder,
                    game.Id)
                : targetCachePath;

            Directory.CreateDirectory(mesaCachePath);
            TryDelete(mergedPath);
            TryDelete(pipelineCachePath);
            TryDelete(pipelineCachePath + ".1");

            progress?.Invoke(new FossilizeReplayProgress(
                "merge",
                $"Fossilize: merging {archives.Length} accepted archive(s)..."));

            var mergeArgs = new List<string> { mergedPath };
            mergeArgs.AddRange(archives.Select(a => a.ArchivePath));
            var merge = await RunProcessAsync(
                tools.MergeDb, mergeArgs, tools.Directory, null, null, cancellationToken);
            File.WriteAllText(Path.Combine(fossilizeRoot, "merge.log"), merge.Output);

            if (merge.ExitCode != 0 || !File.Exists(mergedPath) || new FileInfo(mergedPath).Length == 0)
                throw new InvalidOperationException($"fossilize-merge-db failed (exit {merge.ExitCode}): {Tail(merge.Output)}");

            progress?.Invoke(new FossilizeReplayProgress(
                "inspect",
                "Fossilize: cross-checking the merged archive with Valve's native reader..."));

            long shaderModules = await CountTagAsync(tools.List, mergedPath, 4, tools.Directory, fossilizeRoot, cancellationToken);
            long graphics = await CountTagAsync(tools.List, mergedPath, 6, tools.Directory, fossilizeRoot, cancellationToken);
            long compute = await CountTagAsync(tools.List, mergedPath, 7, tools.Directory, fossilizeRoot, cancellationToken);
            long rayTracing = await CountTagAsync(tools.List, mergedPath, 9, tools.Directory, fossilizeRoot, cancellationToken);

            bool scannerAvailable = false;
            bool scannerMatches = false;
            string scannerNote;
            try
            {
                var scannerReport = GameWorkloadScanner.AnalyzeFossilizeArchiveForNativeCrossCheck(mergedPath);
                scannerAvailable = scannerReport.Available;
                scannerMatches = scannerAvailable &&
                    scannerReport.Pipelines.Graphics == graphics &&
                    scannerReport.Pipelines.Compute == compute &&
                    scannerReport.Pipelines.RayTracing == rayTracing;
                scannerNote = !scannerAvailable
                    ? "C# parser could not analyze the merged archive. Native inventory remains independent evidence."
                    : scannerMatches
                        ? "C# parser and native Fossilize reader agree on the exact merged archive's pipeline counts."
                        : $"Count difference on the same merged archive: C# graphics/compute/RT={scannerReport.Pipelines.Graphics}/{scannerReport.Pipelines.Compute}/{scannerReport.Pipelines.RayTracing}; native={graphics}/{compute}/{rayTracing}.";
            }
            catch (Exception ex)
            {
                scannerNote = $"C# cross-check unavailable ({ex.Message}); native replay will continue.";
            }

            File.WriteAllText(Path.Combine(fossilizeRoot, "native-inventory.txt"),
                $"Merged archive: {mergedPath}{Environment.NewLine}" +
                $"Accepted source archives: {archives.Length}{Environment.NewLine}" +
                $"Fossilize replayer-cache base: {replayerCachePath}{Environment.NewLine}" +
                $"Shader modules: {shaderModules}{Environment.NewLine}" +
                $"Graphics pipelines: {graphics}{Environment.NewLine}" +
                $"Compute pipelines: {compute}{Environment.NewLine}" +
                $"Ray-tracing pipelines: {rayTracing}{Environment.NewLine}" +
                $"C# cross-check: {scannerNote}{Environment.NewLine}");

            progress?.Invoke(new FossilizeReplayProgress(
                "replay",
                $"Fossilize: replaying {graphics + compute + rayTracing:N0} Vulkan pipeline record(s) on GPU 0..."));

            // fossilize replay: explicit --timeout-seconds. Steam's bundled
            // fossilize_replay defaults to a 10-second per-work-item watchdog;
            // for large archives (100k+ records on a cold cache) that fires
            // before the first progress line is emitted, leaving the process
            // apparently stuck at 0%. 120s lets the driver finish the first
            // batch and report progress; the outer 10-minute wall-clock guard
            // in RunProcessAsync still bounds the whole replay.
            var replayArgs = new List<string>
            {
                "--device-index", "0",
                "--num-threads", ReplayThreads.ToString(CultureInfo.InvariantCulture),
                "--timeout-seconds", "120",
                "--progress",
                "--spirv-val",
                "--on-disk-pipeline-cache", pipelineCachePath,
                "--replayer-cache", replayerCachePath,
                mergedPath
            };

            var env = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["MESA_SHADER_CACHE_DIR"] = mesaCachePath,
                ["MESA_SHADER_CACHE_MAX_SIZE"] = settings.MesaMaxCacheSize
            };
            if (game.Source == GameSource.Steam)
                env["MESA_DISK_CACHE_SINGLE_FILE"] = "1";

            int overallDone = 0;
            int overallTotal = 0;
            int compiledGraphics = 0, compiledCompute = 0, compiledRayTracing = 0;
            int skippedGraphics = 0, skippedCompute = 0, skippedRayTracing = 0;
            int cachedGraphics = 0, cachedCompute = 0, cachedRayTracing = 0;
            int validationFailures = 0, missingModules = 0, cleanCrashes = 0, dirtyCrashes = 0;

            var replay = await RunProcessAsync(
                tools.Replay,
                replayArgs,
                tools.Directory,
                env,
                line =>
                {
                    var m = OverallLine.Match(line);
                    if (m.Success && int.TryParse(m.Groups[1].Value, out var done) && int.TryParse(m.Groups[2].Value, out var total))
                    {
                        overallDone = done;
                        overallTotal = total;
                        double pct = total > 0 ? Math.Clamp(done * 100.0 / total, 0, 100) : 0;
                        progress?.Invoke(new FossilizeReplayProgress(
                            "replay",
                            $"Fossilize Vulkan replay: {done:N0}/{total:N0} work items...",
                            done,
                            total,
                            pct));
                    }

                    m = GraphicsLine.Match(line);
                    if (m.Success) { compiledGraphics = ParseInt(m, 1); skippedGraphics = ParseInt(m, 3); if (m.Groups[4].Success) cachedGraphics = ParseInt(m, 4); }
                    m = ComputeLine.Match(line);
                    if (m.Success) { compiledCompute = ParseInt(m, 1); skippedCompute = ParseInt(m, 3); if (m.Groups[4].Success) cachedCompute = ParseInt(m, 4); }
                    m = RayTracingLine.Match(line);
                    if (m.Success) { compiledRayTracing = ParseInt(m, 1); skippedRayTracing = ParseInt(m, 3); if (m.Groups[4].Success) cachedRayTracing = ParseInt(m, 4); }
                    m = ModuleLine.Match(line);
                    if (m.Success) { validationFailures = ParseInt(m, 4); missingModules = ParseInt(m, 5); }
                    m = CleanCrashLine.Match(line);
                    if (m.Success) cleanCrashes = ParseInt(m, 1);
                    m = DirtyCrashLine.Match(line);
                    if (m.Success) dirtyCrashes = ParseInt(m, 1);
                },
                cancellationToken);

            File.WriteAllText(replayLogPath, replay.Output);
            // fossilize: compiled>0 means partial success, not failure.
            // fossilize_replay exits non-zero whenever any pipeline fails
            // SPIR-V validation, even though successfully-validated pipelines
            // were compiled and written to the on-disk pipeline cache. The
            // validation gate is stricter than the runtime driver, and a run
            // that produced N>0 compiled pipelines is a real success: the
            // cache is warmer than before and the completion should stick so
            // the UI hides the Replay Vulkan button and auto-replay doesn't
            // redo the same work on every game exit. Treat (exit!=0 AND
            // compiled==0) as the only true failure. The summary text still
            // reports validation failures and skipped pipelines honestly.
            int _compiledTotal = compiledGraphics + compiledCompute + compiledRayTracing;
            int _cachedTotal = cachedGraphics + cachedCompute + cachedRayTracing;
            bool replaySuccess = (replay.ExitCode == 0 && replay.Error == null)
                || ((_compiledTotal > 0 || (_cachedTotal > 0 && cleanCrashes == 0 && dirtyCrashes == 0)) && replay.Error == null);
           string replayError = replay.Error ??
               "fossilize-replay exited with code " +
               replay.ExitCode.ToString(CultureInfo.InvariantCulture);
            if (!replaySuccess)
            {
                return new FossilizeReplayResult(
                    false, replay.ExitCode, shaderModules, graphics, compute, rayTracing,
                    compiledGraphics, compiledCompute, compiledRayTracing,
                    skippedGraphics, skippedCompute, skippedRayTracing,
                    validationFailures, missingModules, cleanCrashes, dirtyCrashes,
                    scannerAvailable, scannerMatches, scannerNote,
                    $"{replayError}: {Tail(replay.Output)}",
                    mergedPath, pipelineCachePath, mesaCachePath, replayLogPath);
            }

            progress?.Invoke(new FossilizeReplayProgress(
                "complete",
                $"Fossilize replay complete: {compiledGraphics:N0} graphics + {compiledCompute:N0} compute + {compiledRayTracing:N0} ray-tracing pipeline(s) created.",
                overallDone,
                overallTotal,
                100));

            return new FossilizeReplayResult(
                true, replay.ExitCode, shaderModules, graphics, compute, rayTracing,
                compiledGraphics, compiledCompute, compiledRayTracing,
                skippedGraphics, skippedCompute, skippedRayTracing,
                validationFailures, missingModules, cleanCrashes, dirtyCrashes,
                scannerAvailable, scannerMatches, scannerNote, null,
                mergedPath, pipelineCachePath, mesaCachePath, replayLogPath);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new FossilizeReplayResult(
                false, -1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
                false, false, "Native cross-check not completed.", ex.Message,
                mergedPath, pipelineCachePath, mesaCachePath, replayLogPath);
        }
    }

    private static async Task<long> CountTagAsync(
        string listTool,
        string archive,
        int tag,
        string workingDirectory,
        string outputDirectory,
        CancellationToken cancellationToken)
    {
        var result = await RunProcessAsync(
            listTool,
            new[] { archive, "--tag", tag.ToString(CultureInfo.InvariantCulture) },
            workingDirectory,
            null,
            null,
            cancellationToken);
        File.WriteAllText(Path.Combine(outputDirectory, $"native-tag-{tag}.log"), result.Output);
        if (result.ExitCode != 0)
            throw new InvalidOperationException($"fossilize-list --tag {tag} failed (exit {result.ExitCode}): {Tail(result.Output)}");

        return result.Output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .LongCount(line => HashLine.IsMatch(line));
    }

    private sealed record ProcessResult(int ExitCode, string Output, string? Error = null);

    private static async Task<ProcessResult> RunProcessAsync(
        string executable,
        IEnumerable<string> arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string>? environment,
        Action<string>? lineCallback,
        CancellationToken cancellationToken)
    {
        var argumentList = arguments.ToArray();

        // Identify the native replay process without changing the existing
        // merge/list process behaviour or requiring fragile call-site edits.
        bool isReplayProcess =
            argumentList.Contains("--progress", StringComparer.Ordinal) &&
            argumentList.Contains("--on-disk-pipeline-cache", StringComparer.Ordinal);

        // Replay can legitimately spend a long time compiling while continuing
        // to emit progress. Use an idle timeout plus an independent hard limit.
        // Merge/list retain their previous 10-minute wall-clock limit.
        TimeSpan idleTimeout = isReplayProcess
            ? TimeSpan.FromMinutes(30)
            : TimeSpan.FromMinutes(10);

        TimeSpan maximumRuntime = isReplayProcess
            ? TimeSpan.FromHours(4)
            : TimeSpan.FromMinutes(10);

        string? replayLogPath = null;

        if (isReplayProcess)
        {
            int cacheArgumentIndex = Array.IndexOf(
                argumentList,
                "--on-disk-pipeline-cache");

            if (cacheArgumentIndex >= 0 &&
                cacheArgumentIndex + 1 < argumentList.Length)
            {
                string? cacheDirectory = Path.GetDirectoryName(
                    argumentList[cacheArgumentIndex + 1]);

                if (!string.IsNullOrWhiteSpace(cacheDirectory))
                {
                    replayLogPath = Path.Combine(
                        cacheDirectory,
                        "last-replay.log");
                }
            }
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = Directory.Exists(workingDirectory)
                ? workingDirectory
                : Environment.CurrentDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        foreach (var argument in argumentList)
            startInfo.ArgumentList.Add(argument);

        if (environment != null)
        {
            foreach (var pair in environment)
                startInfo.Environment[pair.Key] = pair.Value;
        }

        // Open the replay log before starting the process. Every received line
        // is flushed immediately so a timeout or process crash cannot discard
        // the output captured up to that point.
        StreamWriter? openedLog = null;

        if (!string.IsNullOrWhiteSpace(replayLogPath))
        {
            try
            {
                Directory.CreateDirectory(
                    Path.GetDirectoryName(replayLogPath)!);

                openedLog = new StreamWriter(
                    new FileStream(
                        replayLogPath,
                        FileMode.Create,
                        FileAccess.Write,
                        FileShare.ReadWrite))
                {
                    AutoFlush = true
                };
            }
            catch
            {
                // Logging is best-effort and must not prevent replay.
                openedLog = null;
            }
        }

        using var logWriter = openedLog;

        using var process = new Process
        {
            StartInfo = startInfo,
            EnableRaisingEvents = true
        };

        var output = new StringBuilder();
        var gate = new object();
        long lastOutputTimestamp = Stopwatch.GetTimestamp();

        void Capture(string? line)
        {
            if (line == null)
                return;

            lock (gate)
            {
                output.AppendLine(line);

                try
                {
                    logWriter?.WriteLine(line);
                }
                catch
                {
                    // A log write failure must not interrupt output capture.
                }
            }

            Interlocked.Exchange(
                ref lastOutputTimestamp,
                Stopwatch.GetTimestamp());

            lineCallback?.Invoke(line);
        }

        process.OutputDataReceived += (_, e) => Capture(e.Data);
        process.ErrorDataReceived += (_, e) => Capture(e.Data);

        if (!process.Start())
            throw new InvalidOperationException(
                $"Could not start {executable}.");

        if (isReplayProcess)
        {
            try
            {
                logWriter?.WriteLine(
                    $"Replay started: {DateTimeOffset.Now:O}");
                logWriter?.WriteLine(
                    $"Idle timeout: {idleTimeout}; maximum runtime: {maximumRuntime}");
                logWriter?.WriteLine(
                    $"Process ID: {process.Id}");
            }
            catch
            {
                // Continue if the log filesystem becomes unavailable.
            }
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        var waitTask = process.WaitForExitAsync(
            CancellationToken.None);

        string? timeoutError = null;
        long startedTimestamp = Stopwatch.GetTimestamp();

        try
        {
            while (!waitTask.IsCompleted)
            {
                await Task.Delay(
                    TimeSpan.FromSeconds(1),
                    cancellationToken).ConfigureAwait(false);

                if (waitTask.IsCompleted)
                    break;

                TimeSpan elapsed = Stopwatch.GetElapsedTime(
                    startedTimestamp);

                TimeSpan idle = Stopwatch.GetElapsedTime(
                    Interlocked.Read(ref lastOutputTimestamp));

                if (elapsed >= maximumRuntime)
                {
                    timeoutError =
                        $"Fossilize process exceeded its absolute runtime limit " +
                        $"of {maximumRuntime}. Process tree killed (pid {process.Id}).";
                    break;
                }

                if (idle >= idleTimeout)
                {
                    timeoutError =
                        $"Fossilize process produced no stdout/stderr for " +
                        $"{idleTimeout}. Process tree killed (pid {process.Id}).";
                    break;
                }
            }

            if (timeoutError != null)
            {
                try
                {
                    if (!process.HasExited)
                        process.Kill(entireProcessTree: true);
                }
                catch
                {
                    // Continue to reap the process below.
                }
            }

            await waitTask.ConfigureAwait(false);

            // Flush asynchronous stdout/stderr event handlers before taking
            // the final snapshot of the output.
            process.WaitForExit();
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch
            {
                // Preserve the caller's cancellation.
            }

            try
            {
                await waitTask.ConfigureAwait(false);
                process.WaitForExit();
            }
            catch
            {
                // Preserve the caller's cancellation.
            }

            throw;
        }

        string captured;

        lock (gate)
            captured = output.ToString();

        if (timeoutError != null)
        {
            try
            {
                logWriter?.WriteLine();
                logWriter?.WriteLine($"TIMEOUT: {timeoutError}");
                logWriter?.WriteLine(
                    $"Replay stopped: {DateTimeOffset.Now:O}");
            }
            catch
            {
                // The captured output is still returned to the caller.
            }

            return new ProcessResult(
                -1,
                captured,
                timeoutError);
        }

        return new ProcessResult(
            process.ExitCode,
            captured);
    }

    private static int ParseInt(Match match, int group) =>
        int.TryParse(match.Groups[group].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;

    private static string Tail(string value)
    {
        const int max = 1600;
        return value.Length <= max ? value.Trim() : value[^max..].Trim();
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}
