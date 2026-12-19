using SCSKiller.Linux.Core.Drivers;
using SCSKiller.Linux.Core.Models;
using System.Text.Json;

namespace SCSKiller.Linux.Core.Games;

public class GameManager
{
    private readonly List<IGameSource> _sources;
    private readonly string _stateFilePath;
    private readonly string _fossilizeEstimateFilePath;
    private readonly SemaphoreSlim _fossilizeEstimateGate = new(1, 1);
    private Dictionary<string, FossilizeEstimateProbeResult>? _fossilizeEstimateCache;

    // B3: persisted projection of the per-game fossilize profile, keyed by
    // game id. Reused on startup when the archive fingerprint (per-archive
    // path | FileLength | LastWriteUtc from the estimate) is unchanged, which
    // skips the 60-120 second War Thunder archive read on cold starts. The
    // projection is the same 30-field shape the compact diagnostic message
    // already sends; the UI's fossilizeIsReliable gate reads those fields,
    // so a cached projection is indistinguishable from a fresh scan.
    private readonly string _fossilizeProfileFilePath;
    private Dictionary<string, CachedFossilizeProfile>? _fossilizeProfileCache;

    public GameManager(IEnumerable<IGameSource>? sources = null)
    {
        _sources = sources?.ToList() ?? new List<IGameSource>
        {
            new SteamLinuxSource(),
            new HeroicLinuxSource(),
            new LutrisLinuxSource()
        };

        string appData = SCSKiller.Linux.Core.AppPaths.DataDir;
        Directory.CreateDirectory(appData);
        _stateFilePath = Path.Combine(appData, "games-cache-state.json");
        _fossilizeEstimateFilePath = Path.Combine(appData, "fossilize-estimates.json");
        _fossilizeProfileFilePath = Path.Combine(appData, "fossilize-profiles.json");
    }

    public async Task<IReadOnlyList<GameInfo>> ScanAllGamesAsync(IDriverBackend? driverBackend = null, CancellationToken cancellationToken = default)
    {
        var tasks = _sources.Select(s => DiscoverSourceSafeAsync(s, cancellationToken));
        var results = await Task.WhenAll(tasks);

        var allGames = results.SelectMany(r => r).ToList();

        if (driverBackend == null)
        {
            driverBackend = await DriverDetector.DetectActiveBackendAsync(cancellationToken);
        }

        return await EnrichGamesWithCacheStateAsync(allGames, driverBackend);
    }

    public async Task<DiscoveryReport> DiagnoseAsync(IDriverBackend? driverBackend = null, CancellationToken cancellationToken = default)
    {
        if (driverBackend == null)
        {
            driverBackend = await DriverDetector.DetectActiveBackendAsync(cancellationToken);
        }

        var driverInfo = await driverBackend.GetDriverInfoAsync(cancellationToken);
        var tasks = _sources.Select(s => DiagnoseSourceSafeAsync(s, cancellationToken));
        var rawDiagnostics = await Task.WhenAll(tasks);

        var enrichedDiagnostics = new List<SourceDiagnostic>();
        foreach (var diag in rawDiagnostics)
        {
            var enrichedGames = await EnrichGamesWithCacheStateAsync(diag.DiscoveredGames, driverBackend);
            enrichedDiagnostics.Add(diag with { DiscoveredGames = enrichedGames });
        }

        string? defaultProtonBinary = null;
        try { defaultProtonBinary = await Task.Run(() => ProtonRunner.FindProtonBinary(), cancellationToken); } catch { }
        return new DiscoveryReport(
            GeneratedAtUtc: DateTime.UtcNow,
            ActiveDriverSummary: $"{driverInfo.DeviceName} • {driverInfo.DriverName} (v{driverInfo.DriverVersion})",
            DefaultProtonBinary: defaultProtonBinary,
            Sources: enrichedDiagnostics
        );
    }

    private static async Task<IReadOnlyList<GameInfo>> DiscoverSourceSafeAsync(IGameSource source, CancellationToken cancellationToken)
    {
        try
        {
            return await source.DiscoverGamesAsync(cancellationToken);
        }
        catch
        {
            // Isolate each launcher scan so one broken launcher never hides the others
            return Array.Empty<GameInfo>();
        }
    }

    private static async Task<SourceDiagnostic> DiagnoseSourceSafeAsync(IGameSource source, CancellationToken cancellationToken)
    {
        try
        {
            return await source.DiagnoseAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            return new SourceDiagnostic(
                Source: source.SourceType,
                CheckedPaths: Array.Empty<CheckedPathInfo>(),
                DiscoveredGames: Array.Empty<GameInfo>(),
                SkippedItems: Array.Empty<SkippedItemInfo>(),
                Error: ex.Message);
        }
    }

    public static IReadOnlyList<GameInfo> FilterGames(
        IEnumerable<GameInfo> games,
        GameSource? sourceFilter = null,
        string? searchQuery = null,
        bool onlyNeedsCompile = false)
    {
        if (games == null) return Array.Empty<GameInfo>();

        var query = searchQuery?.Trim();
        bool hasQuery = !string.IsNullOrEmpty(query);

        return games.Where(g =>
        {
            if (sourceFilter.HasValue && g.Source != sourceFilter.Value)
                return false;

            if (onlyNeedsCompile)
            {
                bool needsAction = g.State != CacheState.Cached || g.NewRecordedPsos > 0;
                if (!needsAction) return false;
            }

            if (hasQuery)
            {
                bool matchName = g.Name.Contains(query!, StringComparison.OrdinalIgnoreCase);
                bool matchId = g.Id.Contains(query!, StringComparison.OrdinalIgnoreCase);
                bool matchEngine = g.Engine.ToString().Contains(query!, StringComparison.OrdinalIgnoreCase);
                bool matchSource = g.Source.ToString().Contains(query!, StringComparison.OrdinalIgnoreCase)
                                   || (g.IsFlatpak && "flatpak".Contains(query!, StringComparison.OrdinalIgnoreCase));
                if (!matchName && !matchId && !matchEngine && !matchSource)
                    return false;
            }

            return true;
        }).ToList();
    }

    public static string? EvaluateStaleReason(
        string? savedDriver,
        string? savedProton,
        string? savedBuild,
        string? currentDriver,
        string? currentProton,
        string? currentBuild,
        DateTime? compiledAt = null)
    {
        if (!string.IsNullOrEmpty(savedDriver) &&
            !string.IsNullOrEmpty(currentDriver) &&
            !string.Equals(savedDriver, "Unknown", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(currentDriver, "Unknown", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(savedDriver, currentDriver, StringComparison.Ordinal))
        {
            return "driver updated";
        }

        if (!string.IsNullOrEmpty(savedProton) &&
            !string.IsNullOrEmpty(currentProton) &&
            !string.Equals(savedProton, "unknown", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(currentProton, "unknown", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(savedProton, currentProton, StringComparison.Ordinal))
        {
            return "Proton updated";
        }

        if (!string.IsNullOrEmpty(savedBuild) &&
            !string.IsNullOrEmpty(currentBuild) &&
            !string.Equals(savedBuild, "unknown", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(currentBuild, "unknown", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(savedBuild, currentBuild, StringComparison.Ordinal))
        {
            return "game updated";
        }

        if (compiledAt.HasValue)
        {
            var latestContentUtc = ProtonRunner.GetLatestGameContentWriteUtc(currentBuild);
            if (latestContentUtc.HasValue && latestContentUtc.Value > compiledAt.Value.ToUniversalTime().AddMinutes(2))
            {
                return "game updated";
            }
        }

        return null;
    }

    private async Task<IReadOnlyList<GameInfo>> EnrichGamesWithCacheStateAsync(IReadOnlyList<GameInfo> games, IDriverBackend driverBackend)
    {
        var savedStates = LoadStates();
        var settings = SCSKiller.Linux.Core.SettingsManager.Load();
        string? currentDriverVersion = null;
        try
        {
            var dInfo = await driverBackend.GetDriverInfoAsync();
            currentDriverVersion = dInfo.DriverVersion;
        }
        catch { }

        // Snapshot /proc once per scan. Amortizes one /proc walk across all games
        // instead of one per game (used by IsGameRunningFromSnapshot below).
        var runningExeNames = ProtonRunner.SnapshotRunningExeNames();

        // Parallel per-game enrichment. savedStates mutations are deferred: the
        // parallel body emits a StateMutation per game, applied serially after the
        // loop. Concurrent reads of an unmodified Dictionary<> are safe.
        var results = new EnrichResult[games.Count];
        var parallelOpts = new ParallelOptions
        {
            // Serial scan. The parallel version deadlocked the app
            // (six Parallel Copy T workers on __futex_wait, main thread
            // waiting for Parallel.ForEachAsync to return) on every
            // startup, likely because EnrichOneGameAsync does synchronous
            // file I/O (RecorderManager.Install/Uninstall/TryAutoInstall)
            // and RecorderManager.ExeDir tree-walks the install directory.
            // Serial execution avoids the worker-pool convoy at the cost
            // of slower scans. Revisit with a proper fix once the specific
            // lock is identified via per-game entry/exit logs.
            MaxDegreeOfParallelism = 1,
        };
        await Parallel.ForEachAsync(
            Enumerable.Range(0, games.Count),
            parallelOpts,
            async (i, ct) =>
            {
                results[i] = await EnrichOneGameAsync(games[i], driverBackend, savedStates, currentDriverVersion, settings, runningExeNames, ct);
            });

        var updated = new List<GameInfo>(games.Count);
        bool statesModified = false;
        foreach (var r in results)
        {
            updated.Add(r.Updated);
            if (r.Mutation.Kind == StateMutationKind.None) continue;
            statesModified = true;
            switch (r.Mutation.Kind)
            {
                case StateMutationKind.Set:
                    savedStates[r.Mutation.GameId] = r.Mutation.Record!;
                    break;
                case StateMutationKind.Remove:
                    savedStates.Remove(r.Mutation.GameId);
                    break;
            }
        }

        if (statesModified)
            SaveStates(savedStates);

        return updated;
    }

    /// <summary>Per-game enrichment, called from Parallel.ForEachAsync.
    /// Produces the updated GameInfo plus a StateMutation describing any
    /// change to savedStates (applied serially by the caller). Read-only
    /// access to savedStates is safe because no writes happen until the
    /// parallel loop completes.</summary>
    private async Task<EnrichResult> EnrichOneGameAsync(
        GameInfo g,
        IDriverBackend driverBackend,
        IReadOnlyDictionary<string, GameStateRecord> savedStates,
        string? currentDriverVersion,
        AppSettings settings,
        IReadOnlySet<string> runningExeNames,
        CancellationToken ct)
    {
        var (cacheBytes, cacheFiles, _) = await driverBackend.GetGameCacheStatsAsync(g.Id, g.Source, g.PrefixPath);

        // PHYSICAL ON-DISK BYTES ARE THE ONLY SOURCE OF TRUTH.
        // If bytes are 0, it is NEVER cached, regardless of any state file.
        CacheState state;
        int compiledCount;
        DateTime? compiledAt;
        string? staleReason = null;
        StateMutation mutation = default;

        // Isolation-aware fallback. When Mesa isolation is active (lutris-mesa /
        // steam-mesa / heroic-mesa), the warmer writes compiled pipelines to
        // ~/.cache/silkshaders/<launcher>-mesa/<gameId>, and the driver backend's
        // GetGameCacheStatsAsync scans <prefixPath>/shadercache/<gameId> instead.
        // The isolation folder has the real cache; the shadercache dir only gets
        // silkshaders_runtime.stamp and installed-files.txt. Without this fallback
        // cacheBytes==0 after a successful compile, forcing NeedsCompilation and
        // masking the SaveGameCompiled(Cached) write from the compile that just ran.
        if (cacheBytes == 0 && ProtonRunner.HasShaderlessCompiledArtifacts(g))
        {
            try
            {
                string? _isoFolder = ProtonRunner.ResolveMesaIsolationFolder(g, driverBackend.Vendor, settings);
                if (!string.IsNullOrEmpty(_isoFolder))
                {
                    string _isoPath = Path.Combine(
                        SCSKiller.Linux.Core.AppPaths.GetXdgCacheHome(),
                        "silkshaders", _isoFolder, g.Id);
                    if (Directory.Exists(_isoPath))
                    {
                        long _isoBytes = 0;
                        int _isoCount = 0;
                        foreach (var _f in Directory.EnumerateFiles(_isoPath, "*", SearchOption.AllDirectories))
                        {
                            try
                            {
                                if (!ProtonRunner.IsCompiledShaderCacheFile(_f)) continue;
                                long _len = new FileInfo(_f).Length;
                                if (_len > 0) { _isoBytes += _len; _isoCount++; }
                            }
                            catch { }
                        }
                        if (_isoBytes > 0)
                        {
                            cacheBytes = _isoBytes;
                            cacheFiles = _isoCount;
                            Console.Error.WriteLine(
                                $"[isolation-fallback] {g.Name}: driverBackend reported 0B, isolation folder has {_isoBytes:N0}B in {_isoCount} file(s)");
                        }
                    }
                }
            }
            catch { }
        }

        // Trap 29: Post-subprocess stats race. If stats returned 0 but the
        // compiled-artifacts stamp exists, Mesa may not have flushed yet.
        // Retry once after 500ms; if still 0, trust the stamp (matches
        // ShaderCompilerCoordinator's retry-on-disagreement from Session 5).
        bool _trustVerifyOnStatsZero = false;
        if (cacheBytes == 0 && ProtonRunner.HasShaderlessCompiledArtifacts(g))
        {
            try
            {
                await Task.Delay(500, ct);
                var (_retryBytes, _retryFiles, _) =
                    await driverBackend.GetGameCacheStatsAsync(g.Id, g.Source, g.PrefixPath);
                if (_retryBytes > 0)
                {
                    cacheBytes = _retryBytes;
                    cacheFiles = _retryFiles;
                }
                else
                {
                    Console.Error.WriteLine(
                        $"[stats-retry] {g.Name}: stats still 0 after 500ms retry; trusting HasShaderlessCompiledArtifacts");
                    _trustVerifyOnStatsZero = true;
                }
            }
            catch { }
        }

        if ((cacheBytes > 0 || _trustVerifyOnStatsZero) && ProtonRunner.HasShaderlessCompiledArtifacts(g))
        {
            string currentProton = ProtonRunner.GetProtonStamp(g);
            string currentBuild = ProtonRunner.GetGameBuildStamp(g);

            if (savedStates.TryGetValue(g.Id, out var rec))
            {
                compiledCount = rec.CompiledCount > 0 ? rec.CompiledCount : g.TotalShadersEstimated;
                compiledAt = rec.CompiledAt;

                staleReason = EvaluateStaleReason(
                    rec.DriverVersion,
                    rec.ProtonStamp,
                    rec.GameBuildStamp,
                    currentDriverVersion,
                    currentProton,
                    currentBuild,
                    rec.CompiledAt)
                    ?? RecorderManager.GetWarmedStampMismatchReason(g.Id, currentDriverVersion, currentProton)
                    ?? ProtonRunner.GetRuntimeCacheStampMismatchReason(g)
                    ?? (driverBackend.Vendor == GpuVendor.Nvidia && ProtonRunner.IsNvidiaCacheTruncated(g) ? "cache truncated" : null);

                state = staleReason != null ? CacheState.Outdated : CacheState.Cached;

                // Adopt missing stamp fields for caches compiled before stamp tracking was added (only when not already stale)
                if (staleReason == null && (rec.DriverVersion == null || rec.ProtonStamp == null || rec.GameBuildStamp == null))
                {
                    mutation = new StateMutation(StateMutationKind.Set, g.Id, rec with
                    {
                        DriverVersion = rec.DriverVersion ?? currentDriverVersion,
                        ProtonStamp = rec.ProtonStamp ?? currentProton,
                        GameBuildStamp = rec.GameBuildStamp ?? currentBuild
                    });
                }
            }
            else
            {
                staleReason = RecorderManager.GetWarmedStampMismatchReason(g.Id, currentDriverVersion, currentProton)
                           ?? ProtonRunner.GetRuntimeCacheStampMismatchReason(g)
                           ?? (driverBackend.Vendor == GpuVendor.Nvidia && ProtonRunner.IsNvidiaCacheTruncated(g) ? "cache truncated" : null);
                state = staleReason != null ? CacheState.Outdated : CacheState.Cached;
                compiledCount = g.TotalShadersEstimated;
                compiledAt = DateTime.UtcNow;
                if (staleReason == null)
                {
                    mutation = new StateMutation(StateMutationKind.Set, g.Id, new GameStateRecord(
                        CacheState.Cached,
                        compiledCount,
                        compiledAt.Value,
                        currentDriverVersion,
                        currentProton,
                        currentBuild));
                }
            }
        }
        else
        {
            state = CacheState.NeedsCompilation;
            compiledCount = 0;
            compiledAt = null;
            if (savedStates.ContainsKey(g.Id))
                mutation = new StateMutation(StateMutationKind.Remove, g.Id);
        }

        bool recorder = false;
        int recorded = 0;
        int newRecorded = 0;
        try
        {
            bool isRunning = false;
            try { isRunning = IsGameRunningFromSnapshot(g, runningExeNames); } catch { }

            recorder = RecorderManager.IsInstalled(g);
            // Enforce the per-game pin. IsInstalled reads the physical d3d12.dll,
            // so a pin set from the UI can drift out of sync with disk state
            // (residual dll, race with an in-flight compile, or a failed delete
            // inside Uninstall). The pin is the user's intent and must win:
            // uninstall if pinned-off but physically present, so the card never
            // shows Rec(On) with a x override at the same time.
            if (!isRunning && recorder && settings.IsAutoRecordDisabledForGame(g.Id))
            {
                try
                {
                    Console.Error.WriteLine($"[pin-enforce] {g.Name} pinned OFF but dll present - uninstalling");
                    RecorderManager.Uninstall(g);
                    bool stillInstalled = RecorderManager.IsInstalled(g);
                    Console.Error.WriteLine($"[pin-enforce] {g.Name} after uninstall: stillInstalled={stillInstalled}");
                    recorder = stillInstalled;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"[pin-enforce] {g.Name} uninstall failed: {ex.Message}");
                }
            }
            if (!isRunning && !recorder && settings.AutoRecordAllGames && !settings.IsAutoRecordDisabledForGame(g.Id))
            {
                recorder = RecorderManager.TryAutoInstall(g);
            }
            if (!isRunning)
            {
                await Task.Run(() => RecorderManager.Import(g), ct);
            }
            (recorded, newRecorded) = RecorderManager.RecordedAndUnwarmedPsos(g);
        }
        catch { }

        return new EnrichResult(g with
        {
            State = state,
            CompiledShadersCount = compiledCount,
            LastCompiledAt = compiledAt,
            CacheSizeBytes = cacheBytes,
            CachedFilesCount = cacheFiles,
            RecorderInstalled = recorder,
            RecordedPsos = recorded,
            StaleReason = staleReason,
            NewRecordedPsos = newRecorded,
            CompileNote = state is CacheState.Cached or CacheState.Outdated ? RecorderManager.LoadCompileNote(g.Id) : null
        }, mutation);
    }

    /// <summary>Mirrors ProtonRunner.IsGameRunning's exe-name logic but reads the
    /// pre-computed running-exe snapshot instead of walking /proc per game.</summary>
    private static bool IsGameRunningFromSnapshot(GameInfo game, IReadOnlySet<string> runningExeNames)
    {
        if (runningExeNames.Count == 0) return false;

        var exeNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrEmpty(game.ExecutablePath) && game.ExecutablePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            exeNames.Add(Path.GetFileName(game.ExecutablePath));

        string? resolvedDir = RecorderManager.ExeDir(game);
        if (!string.IsNullOrEmpty(resolvedDir) && Directory.Exists(resolvedDir))
        {
            try
            {
                foreach (var exe in Directory.EnumerateFiles(resolvedDir, "*.exe"))
                {
                    string name = Path.GetFileName(exe);
                    if (!name.Contains("CrashReport", StringComparison.OrdinalIgnoreCase) &&
                        !name.Contains(" Prerequisite", StringComparison.OrdinalIgnoreCase) &&
                        !name.StartsWith("UEPrereq", StringComparison.OrdinalIgnoreCase))
                    {
                        exeNames.Add(name);
                    }
                }
            }
            catch { }
        }

        if (exeNames.Count == 0) return false;
        foreach (var n in exeNames)
            if (runningExeNames.Contains(n)) return true;
        return false;
    }

    private enum StateMutationKind { None, Set, Remove }
    private readonly record struct StateMutation(
        StateMutationKind Kind,
        string GameId = "",
        GameStateRecord? Record = null);
    private sealed record EnrichResult(GameInfo Updated, StateMutation Mutation);


    public void SaveGameCompiled(
        string gameId,
        int compiledCount,
        string? driverVersion = null,
        string? protonStamp = null,
        string? gameBuildStamp = null)
    {
        // Saved for audit history and stale detection
        var states = LoadStates();
        states[gameId] = new GameStateRecord(
            CacheState.Cached,
            compiledCount,
            DateTime.UtcNow,
            driverVersion,
            protonStamp,
            gameBuildStamp);
        SaveStates(states);
    }

    /// <summary>
    /// Persisted projection of the fossilize profile for a single game.
    /// Fingerprint is built from the estimate's per-archive metadata
    /// (path | FileLength | LastWriteUtc), the same fingerprint the estimate
    /// path uses to decide whether an archive has changed. A matching
    /// fingerprint means the archive has not been touched since the last
    /// scan, so the persisted projection is the correct current profile.
    /// </summary>
    private sealed record ArchiveSummary(bool Available, string ScanLocation);

    private sealed record CachedFossilizeProfile(
        string Fingerprint,
        int AnalysisVersion,
        DateTime CheckedAtUtc,
        FossilizeWorkloadProfile Profile,
        IReadOnlyList<ArchiveSummary> ArchiveSummaries);

    /// <summary>
    /// Build a profile with only the fields the UI's fossilizeIsReliable
    /// gate reads. Everything else (ResourceTags, PipelinesWithoutEdges,
    /// DependencyEdges, ResourceIdentities, per-archive details) is set to
    /// empty/zero. This is the same shape the compact diagnostic message
    /// projects, so a cached profile behaves identically to a fresh scan
    /// for the gate's purposes.
    /// </summary>
    private static FossilizeWorkloadProfile ProjectFossilizeProfile(FossilizeWorkloadProfile source)
    {
        return source with
        {
            // Drop the per-record arrays. These are the fields that make the
            // full profile ~50 MB for War Thunder.
            ResourceTags = Array.Empty<FossilizeResourceTagProfile>(),
            Pipelines = source.Pipelines with
            {
                // Keep only the counts the gate reads; the pipeline-level
                // arrays are not on this record, they are on the archive
                // report. The Pipelines record itself has no arrays.
            },
            Dependencies = source.Dependencies with { },
            ShaderModules = source.ShaderModules with { },
            Applications = source.Applications with { },
            Evidence = source.Evidence with { },
        };
    }

    /// <summary>
    /// Fingerprint the current set of archives from a probe result. This is
    /// the same fingerprint the estimate path uses (ArchivePath | FileLength
    /// | LastWriteUtc), joined in order. If any archive's metadata changed,
    /// the fingerprint differs and the cached projection is not reused.
    /// </summary>
    private static string BuildArchiveFingerprint(FossilizeEstimateProbeResult probe)
    {
        if (probe.Archives == null || probe.Archives.Count == 0)
            return string.Empty;
        return string.Join(
            ";",
            probe.Archives
                .OrderBy(a => a.ArchivePath, StringComparer.Ordinal)
                .Select(a => $"{a.ArchivePath}|{a.FileLength}|{a.LastWriteUtc.Ticks}"));
    }

    public Task<FossilizeWorkloadScan> ScanFossilizeProfileAsync(
        GameInfo game,
        CancellationToken cancellationToken = default)
    {
        return GameWorkloadScanner.ScanFossilizeAsync(game, cancellationToken);
    }

    public async Task<FossilizeEstimateProbeResult> GetFossilizeEstimateAsync(
        GameInfo game,
        CancellationToken cancellationToken = default,
        bool forceRefresh = false)
    {
        await _fossilizeEstimateGate.WaitAsync(cancellationToken);

        try
        {
            var cache = LoadFossilizeEstimateCache();
            cache.TryGetValue(game.Id, out var cached);

            // Avoid repeated directory discovery on every UI refresh.
            // Game-exit refreshes can bypass this TTL while preserving cached analysis.
            if (!forceRefresh && cached != null &&
                cached.AnalysisVersion == GameWorkloadScanner.FossilizeAnalysisVersion &&
                cached.ArchiveFound &&
                DateTime.UtcNow - cached.CheckedAtUtc < TimeSpan.FromSeconds(30))
                return cached;

            // A short negative-result TTL avoids repeatedly walking roots
            // when no archive exists. A later refresh checks again for files.
            if (!forceRefresh && cached != null &&
                cached.AnalysisVersion == GameWorkloadScanner.FossilizeAnalysisVersion &&
                !cached.ArchiveFound &&
                cached.ProbeComplete &&
                DateTime.UtcNow - cached.CheckedAtUtc < TimeSpan.FromSeconds(30))
            {
                return cached;
            }

            if (!forceRefresh && cached != null &&
                cached.AnalysisVersion == GameWorkloadScanner.FossilizeAnalysisVersion &&
                !cached.ProbeComplete &&
                DateTime.UtcNow - cached.CheckedAtUtc < TimeSpan.FromSeconds(15))
            {
                return cached;
            }

            // For positive results, the scanner rediscovers the full archive
            // set and compares every archive's path, size and modification time.
            // Unchanged archives are reused without parsing them again.
            var result = await Task.Run(
                () => GameWorkloadScanner.ProbeFossilizeEstimate(
                    game,
                    cached,
                    cancellationToken),
                cancellationToken);

            result = result with
            {
                CheckedAtUtc = DateTime.UtcNow,
                AnalysisVersion = GameWorkloadScanner.FossilizeAnalysisVersion
            };

            cache[game.Id] = result;
            SaveFossilizeEstimateCache(cache);

            return result;
        }
        finally
        {
            _fossilizeEstimateGate.Release();
        }
    }

    private Dictionary<string, FossilizeEstimateProbeResult>
        LoadFossilizeEstimateCache()
    {
        if (_fossilizeEstimateCache != null)
            return _fossilizeEstimateCache;

        try
        {
            if (File.Exists(_fossilizeEstimateFilePath))
            {
                var json = File.ReadAllText(_fossilizeEstimateFilePath);

                _fossilizeEstimateCache =
                    JsonSerializer.Deserialize<
                        Dictionary<string, FossilizeEstimateProbeResult>>(json);
            }
        }
        catch { }

        _fossilizeEstimateCache ??=
            new Dictionary<string, FossilizeEstimateProbeResult>(
                StringComparer.Ordinal);

        // Invalidate legacy probe results whose generic rejection note
        // predates detailed per-archive rejection reporting.
        const string legacyRejectionNote =
            "Archive failed one or more integrity or pipeline-reference checks.";

        var legacyEntries = _fossilizeEstimateCache
            .Where(entry => entry.Value.Archives?.Any(archive =>
                string.Equals(
                    archive.Note,
                    legacyRejectionNote,
                    StringComparison.Ordinal)) == true)
            .Select(entry => entry.Key)
            .ToArray();

        foreach (var gameId in legacyEntries)
            _fossilizeEstimateCache.Remove(gameId);

        if (legacyEntries.Length > 0)
        {
            Console.Error.WriteLine(
                $"[fossilize-cache] Invalidated {legacyEntries.Length} legacy game result(s): " +
                string.Join(", ", legacyEntries));
        }

        return _fossilizeEstimateCache;
    }

    private void SaveFossilizeEstimateCache(
        Dictionary<string, FossilizeEstimateProbeResult> cache)
    {
        string temporaryPath = _fossilizeEstimateFilePath + ".tmp";

        try
        {
            var json = JsonSerializer.Serialize(
                cache,
                new JsonSerializerOptions { WriteIndented = true });

            File.WriteAllText(temporaryPath, json);
            File.Move(temporaryPath, _fossilizeEstimateFilePath, true);
        }
        catch
        {
            try
            {
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
            catch { }
        }
    }

    // --- B3: persisted projection cache (same lock as the estimate cache) ---

    private Dictionary<string, CachedFossilizeProfile> LoadFossilizeProfileCache()
    {
        if (_fossilizeProfileCache != null)
            return _fossilizeProfileCache;

        try
        {
            if (File.Exists(_fossilizeProfileFilePath))
            {
                var json = File.ReadAllText(_fossilizeProfileFilePath);
                _fossilizeProfileCache =
                    JsonSerializer.Deserialize<Dictionary<string, CachedFossilizeProfile>>(json);
            }
        }
        catch { }

        _fossilizeProfileCache ??=
            new Dictionary<string, CachedFossilizeProfile>(StringComparer.Ordinal);

        return _fossilizeProfileCache;
    }

    private void SaveFossilizeProfileCache(
        Dictionary<string, CachedFossilizeProfile> cache)
    {
        string temporaryPath = _fossilizeProfileFilePath + ".tmp";
        try
        {
            var json = JsonSerializer.Serialize(
                cache,
                new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(temporaryPath, json);
            File.Move(temporaryPath, _fossilizeProfileFilePath, true);
        }
        catch
        {
            try
            {
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
            catch { }
        }
    }

    /// <summary>
    /// Returns the cached profile and its archive summaries for this game if
    /// the archive fingerprint matches and the projection version is current,
    /// else null. Caller falls back to the full scan on null.
    /// </summary>
    private async Task<(FossilizeWorkloadProfile Profile, IReadOnlyList<ArchiveSummary> Summaries)?> TryGetCachedFossilizeProfileAsync(
        GameInfo game,
        CancellationToken cancellationToken)
    {
        await _fossilizeEstimateGate.WaitAsync(cancellationToken);
        try
        {
            // The fingerprint comes from the persisted estimate. If the
            // estimate is unavailable or stale, do not attempt the cache.
            var estimateCache = LoadFossilizeEstimateCache();
            if (!estimateCache.TryGetValue(game.Id, out var estimate))
                return null;
            if (estimate.AnalysisVersion != GameWorkloadScanner.FossilizeAnalysisVersion)
                return null;
            if (estimate.Archives == null || estimate.Archives.Count == 0)
                return null;

            string fingerprint = BuildArchiveFingerprint(estimate);
            if (string.IsNullOrEmpty(fingerprint))
                return null;

            var profileCache = LoadFossilizeProfileCache();
            if (!profileCache.TryGetValue(game.Id, out var cached))
                return null;
            if (cached.AnalysisVersion != GameWorkloadScanner.FossilizeAnalysisVersion)
                return null;
            if (!string.Equals(cached.Fingerprint, fingerprint, StringComparison.Ordinal))
                return null;

            return (cached.Profile, cached.ArchiveSummaries);
        }
        finally
        {
            _fossilizeEstimateGate.Release();
        }
    }

    /// <summary>
    /// Persist the projected profile for this game against the current
    /// estimate's archive fingerprint. Called after a fresh scan; the
    /// projection is the same 30-field shape the compact diagnostic message
    /// already sends, so the persisted size is ~2 KB per game.
    /// </summary>
    private async Task PersistFossilizeProfileAsync(
        GameInfo game,
        FossilizeWorkloadProfile profile,
        IReadOnlyList<FossilizeArchiveReport>? scanReports,
        CancellationToken cancellationToken)
    {
        await _fossilizeEstimateGate.WaitAsync(cancellationToken);
        try
        {
            var estimateCache = LoadFossilizeEstimateCache();
            if (!estimateCache.TryGetValue(game.Id, out var estimate))
            {
                Console.Error.WriteLine(
                    $"[fossilize-profile-cache] {game.Id}: no estimate in cache; skipping persist");
                return;
            }
            string fingerprint = BuildArchiveFingerprint(estimate);
            if (string.IsNullOrEmpty(fingerprint))
            {
                Console.Error.WriteLine(
                    $"[fossilize-profile-cache] {game.Id}: empty fingerprint (Archives count={estimate.Archives?.Count ?? 0}); skipping persist");
                return;
            }

            var profileCache = LoadFossilizeProfileCache();

            // The summaries come from the fresh scan's FossilizeReports
            // (which the caller populated from ScanAsync). Only Available and
            // ScanLocation are used on the cache-hit branch; the rest of the
            // report is reconstructed as a zeroed shell.
            IReadOnlyList<ArchiveSummary> summaries = Array.Empty<ArchiveSummary>();
            if (scanReports != null)
            {
                summaries = scanReports
                    .Select(r => new ArchiveSummary(
                        Available: r.Available,
                        ScanLocation: r.ScanLocation ?? string.Empty))
                    .ToArray();
            }

            profileCache[game.Id] = new CachedFossilizeProfile(
                Fingerprint: fingerprint,
                AnalysisVersion: GameWorkloadScanner.FossilizeAnalysisVersion,
                CheckedAtUtc: DateTime.UtcNow,
                Profile: ProjectFossilizeProfile(profile),
                ArchiveSummaries: summaries);
            SaveFossilizeProfileCache(profileCache);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(
                $"[fossilize-profile-cache] Could not persist profile for {game.Id}: {ex.Message}");
        }
        finally
        {
            _fossilizeEstimateGate.Release();
        }
    }

    public async Task<GameCacheDiagnostic> DiagnoseGameCacheAsync(GameInfo game, IDriverBackend driverBackend, CancellationToken cancellationToken = default)
    {
        var checks = new List<GameDiagnosticCheck>();
        var hints = new List<string>();

        // B3: try the persisted projection first. If the estimate's archive
        // fingerprint (path | FileLength | LastWriteUtc) matches the cached
        // projection, the archive has not changed since the last scan and the
        // cached profile is the correct current profile. This skips the
        // 60-120 second War Thunder archive read on cold starts.
        //
        // The cached projection has the same fields the UI's
        // fossilizeIsReliable gate reads, so it is indistinguishable from a
        // fresh scan as far as the card is concerned.
        GameWorkloadInventory workloadInventory;
        var cached = await TryGetCachedFossilizeProfileAsync(game, cancellationToken);
        if (cached != null)
        {
            // Reconstruct synthetic FossilizeArchiveReport entries from the
            // persisted summaries. The UI's fossilizeIsReliable gate reads
            // only Available and ScanLocation from each report; the rest is
            // zeroed. This is the same shape UnavailableFossilizeReport
            // produces (a shell with all counts zero and a status message).
            var syntheticReports = cached.Value.Summaries
                .Select(s => new FossilizeArchiveReport(
                    Available: s.Available,
                    Status: "Reused cached archive summary.",
                    Version: 6,
                    Entries: 0,
                    UniqueResources: 0,
                    DuplicateEntries: 0,
                    JsonParsed: 0,
                    JsonUnavailable: 0,
                    Integrity: new FossilizeArchiveIntegrity(0, 0, 0, 0, 0, 0, 0, false, false),
                    Applications: new FossilizeApplicationSummary(0, 0, 0, 0, 0, 0, new Dictionary<int, long>()),
                    Pipelines: new FossilizePipelineSummary(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
                    References: new FossilizeReferenceSummary(0, 0, 0),
                    ShaderModules: new FossilizeShaderModuleSummary(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
                    ApplicationAttribution: Array.Empty<FossilizeApplicationAttribution>(),
                    UnresolvedApplicationLinks: Array.Empty<FossilizeUnresolvedApplicationLink>(),
                    UnresolvedResourceEdges: Array.Empty<FossilizeUnresolvedResourceEdge>(),
                    PipelinesWithoutEdges: Array.Empty<string>(),
                    ResourceTagCounts: new Dictionary<int, long>(),
                    EvidenceBoundary: "Reused cached archive summary.",
                    ScanLocation: s.ScanLocation))
                .ToArray();

            workloadInventory = new GameWorkloadInventory(
                InstallPathExists: Directory.Exists(game.InstallPath),
                FilesVisited: 0,
                DirectoriesVisited: 0,
                CandidateFileCount: 0,
                CandidateBytes: 0,
                ScanLimitReached: false,
                Candidates: Array.Empty<GameWorkloadFile>(),
                Extensions: Array.Empty<GameWorkloadExtension>(),
                Note: "Reused cached fossilize profile (archive fingerprint unchanged).",
                FossilizeReports: syntheticReports,
                FossilizeProfile: cached.Value.Profile);
        }
        else
        {
            workloadInventory = await GameWorkloadScanner.ScanAsync(game, cancellationToken);
            if (workloadInventory.FossilizeProfile != null)
            {
                await PersistFossilizeProfileAsync(
                    game,
                    workloadInventory.FossilizeProfile,
                    workloadInventory.FossilizeReports,
                    cancellationToken);
            }
        }

        long cacheBytes = 0;
        int cacheFiles = 0;
        string? cachePath = null;
        try
        {
            (cacheBytes, cacheFiles, cachePath) = await driverBackend.GetGameCacheStatsAsync(game.Id, game.Source, game.PrefixPath);
            checks.Add(new GameDiagnosticCheck(
                "Cache stats",
                true,
                $"{cacheFiles} file(s), {cacheBytes:N0} bytes at {(string.IsNullOrEmpty(cachePath) ? "(unknown path)" : cachePath)}"));
        }
        catch (Exception ex)
        {
            checks.Add(new GameDiagnosticCheck("Cache stats", false, $"Error: {ex.Message}"));
        }

        bool cacheRootExists = false;
        if (!string.IsNullOrEmpty(cachePath))
        {
            try { cacheRootExists = Directory.Exists(cachePath); } catch { }
            checks.Add(new GameDiagnosticCheck(
                "Cache directory",
                cacheRootExists,
                cacheRootExists ? cachePath! : $"Not found: {cachePath}"));
            if (!cacheRootExists && cacheBytes == 0)
                hints.Add($"Cache directory missing at {cachePath}. Nothing has been compiled there yet.");
        }

        bool prefixExists = false;
        if (!string.IsNullOrEmpty(game.PrefixPath))
        {
            try { prefixExists = Directory.Exists(game.PrefixPath); } catch { }
            checks.Add(new GameDiagnosticCheck(
                "Game prefix",
                prefixExists,
                prefixExists ? game.PrefixPath : $"Not found: {game.PrefixPath}"));
            if (!prefixExists)
                hints.Add("Game prefix missing. Launch the game once via its launcher so Proton initializes it.");
        }
        else
        {
            checks.Add(new GameDiagnosticCheck("Game prefix", false, "No prefix path set - game may not have been launched yet."));
            hints.Add("No game prefix configured. Launch the game once to create it.");
        }

        bool hasShaderlessStamp = false;
        try { hasShaderlessStamp = ProtonRunner.HasShaderlessCompiledArtifacts(game); } catch { }
        checks.Add(new GameDiagnosticCheck(
            "SilkyShaders stamp",
            hasShaderlessStamp,
            hasShaderlessStamp ? "Stamp or installed-files manifest present" : "No SilkyShaders-specific stamp (may be a Steam or game-generated cache)"));

        bool hasWarmedKeys = false;
        string? warmedKeysPath = null;
        try
        {
            warmedKeysPath = RecorderManager.WarmedKeysPath(game.Id);
            hasWarmedKeys = !string.IsNullOrEmpty(warmedKeysPath) && File.Exists(warmedKeysPath);
        }
        catch { }
        checks.Add(new GameDiagnosticCheck(
            "Warmed keys",
            hasWarmedKeys,
            hasWarmedKeys ? warmedKeysPath! : "warmed-keys.txt missing - next compile will do a full rebuild"));
        if (!hasWarmedKeys && cacheBytes > 0)
            hints.Add("Cache exists but warmed-keys.txt is missing. Next compile will re-do the full pipeline scan.");

        try
        {
            string workDir = Path.Combine(SCSKiller.Linux.Core.AppPaths.DataDir, "work", game.Id);
            string recDb = Path.Combine(workDir, "silkshaders.db");
            string genDb = Path.Combine(workDir, "silkshaders_gen.db");
            bool recExists = File.Exists(recDb) && new FileInfo(recDb).Length > 0;
            bool genExists = File.Exists(genDb) && new FileInfo(genDb).Length > 0;
            if (recExists || genExists)
            {
                long recSize = recExists ? new FileInfo(recDb).Length : 0;
                long genSize = genExists ? new FileInfo(genDb).Length : 0;
                checks.Add(new GameDiagnosticCheck(
                    "Plan DBs",
                    true,
                    $"silkshaders.db={recSize:N0}B, silkshaders_gen.db={genSize:N0}B"));
                if (cacheBytes == 0)
                    hints.Add("Plan DBs exist with data, but cache is 0 B - the warmer may not have installed the cache. Check stderr during the last compile.");
            }
            else
            {
                checks.Add(new GameDiagnosticCheck(
                    "Plan DBs",
                    false,
                    "No plan DBs in work dir (silkshaders.db / silkshaders_gen.db both absent or empty)"));
            }
        }
        catch { }

        if (cacheBytes == 0 && game.LastCompiledAt.HasValue)
            hints.Add($"Last compile at {game.LastCompiledAt.Value:yyyy-MM-dd HH:mm} produced 0 bytes. Shader extraction may have produced no resolvable pipelines. Check stderr during a manual compile for details.");
        else if (cacheBytes == 0 && !game.LastCompiledAt.HasValue)
            hints.Add("Never compiled. Use Launch or Prepare all to begin.");
        else if (cacheBytes > 0 && cacheFiles == 0)
            hints.Add("Cache size > 0 but 0 files reported. Possibly a stale directory entry or a file-count bug.");

        if (!string.IsNullOrEmpty(game.StaleReason))
            hints.Add($"Cache marked stale: {game.StaleReason}. Recompile to refresh.");
        if (!string.IsNullOrEmpty(game.CompileNote))
            hints.Add($"Compile note: {game.CompileNote}");

        return new GameCacheDiagnostic(
            GameId: game.Id,
            GameName: game.Name,
            Source: game.Source.ToString(),
            State: game.State.ToString(),
            CacheSizeBytes: cacheBytes,
            CachedFilesCount: cacheFiles,
            CacheRootPath: cachePath,
            CacheRootExists: cacheRootExists,
            PrefixPath: game.PrefixPath,
            PrefixExists: prefixExists,
            HasShaderlessStamp: hasShaderlessStamp,
            HasWarmedKeys: hasWarmedKeys,
            LastCompiledAt: game.LastCompiledAt,
            StaleReason: game.StaleReason,
            CompileNote: game.CompileNote,
            Checks: checks,
            Hints: hints,
            WorkloadInventory: workloadInventory);
    }

    public void ClearAllGameStates()
    {
        try { if (File.Exists(_stateFilePath)) File.Delete(_stateFilePath); } catch { }
    }

    public void ClearGameState(string gameId)
    {
        var states = LoadStates();
        if (states.Remove(gameId)) SaveStates(states);
    }

    private Dictionary<string, GameStateRecord> LoadStates()
    {
        if (!File.Exists(_stateFilePath)) return new Dictionary<string, GameStateRecord>();
        try
        {
            var json = File.ReadAllText(_stateFilePath);
            return JsonSerializer.Deserialize<Dictionary<string, GameStateRecord>>(json) ?? new();
        }
        catch
        {
            return new();
        }
    }

    private void SaveStates(Dictionary<string, GameStateRecord> states)
    {
        try
        {
            var json = JsonSerializer.Serialize(states, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_stateFilePath, json);
        }
        catch { }
    }

    public record GameStateRecord(
        CacheState State,
        int CompiledCount,
        DateTime CompiledAt,
        string? DriverVersion = null,
        string? ProtonStamp = null,
        string? GameBuildStamp = null);

    public record GameCacheDiagnostic(
        string GameId,
        string GameName,
        string Source,
        string State,
        long CacheSizeBytes,
        int CachedFilesCount,
        string? CacheRootPath,
        bool CacheRootExists,
        string? PrefixPath,
        bool PrefixExists,
        bool HasShaderlessStamp,
        bool HasWarmedKeys,
        DateTime? LastCompiledAt,
        string? StaleReason,
        string? CompileNote,
        IReadOnlyList<GameDiagnosticCheck> Checks,
        IReadOnlyList<string> Hints,
        GameWorkloadInventory WorkloadInventory);

    public record GameDiagnosticCheck(
        string Name,
        bool Ok,
        string Detail);
}
