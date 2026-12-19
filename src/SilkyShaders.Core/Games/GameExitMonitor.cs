// Phase 2: recorder status
using SCSKiller.Linux.Core.Drivers;
using SCSKiller.Linux.Core.Models;

namespace SCSKiller.Linux.Core.Games;

/// <summary>Watches running processes for known games.
/// When a running game exits and no other game is running, imports any newly recorded pipelines and refreshes UI state,
/// and optionally triggers an incremental compile when AutoCompileOnExit is enabled in Settings (default: OFF).</summary>
// Phase 2: recorder status — read-only snapshot of anti-cheat and proxy presence,
// emitted separately from activity cues so 'installed' is never confused with 'capturing'.
public sealed record RecorderStatus(bool AntiCheatDetected, string? AntiCheatName, bool IsInstalled);

public sealed class GameExitMonitor : IDisposable
{
    private sealed class PendingExitState
    {
        public PendingExitState(GameInfo game, DateTime exitedAtUtc)
        {
            Game = game;
            ExitedAtUtc = exitedAtUtc;
        }

        public GameInfo Game { get; }
        public DateTime ExitedAtUtc { get; set; }
        public bool ExitCallbackAttempted { get; set; }
    }

    private readonly Func<IReadOnlyList<GameInfo>> _getKnownGames;
    private readonly Func<GameInfo, int, CancellationToken, Task> _onGameReadyToCompile;
    private readonly Func<GameInfo, int, CancellationToken, Task>? _onGameExited;
    private readonly Func<GameInfo, RecordingSnapshot, bool, CancellationToken, Task>? _onRecordingUpdate;
    private readonly Func<GameInfo, bool, CancellationToken, Task>? _onRunningStateUpdate;
    private readonly Func<GameInfo, RecorderStatus, CancellationToken, Task>? _onRecorderStatus;
    private readonly Func<GameInfo, string?> _resolveMesaIsolationFolder;
    private readonly Func<GameInfo, bool> _isGameRunning;
    private readonly bool _hasCustomRunningCheck;
    private readonly HashSet<string> _runningGameIds = new(StringComparer.Ordinal);
    // Phase 2: last-emitted status time per game (dedupe for the 30s slow poll).
    private readonly Dictionary<string, DateTime> _lastRecorderStatusAt = new(StringComparer.Ordinal);
    // Exit transitions remain pending while another game runs or the recorder inbox is temporarily busy.
    private readonly Dictionary<string, PendingExitState> _pendingExitedGames = new(StringComparer.Ordinal);
    private readonly CancellationTokenSource _cts = new();
    private Task? _loopTask;

    public GameExitMonitor(
        Func<IReadOnlyList<GameInfo>> getKnownGames,
        Func<GameInfo, int, CancellationToken, Task> onGameReadyToCompile,
        Func<GameInfo, bool>? isGameRunning = null,
        Func<GameInfo, int, CancellationToken, Task>? onGameExited = null,
        Func<GameInfo, string?>? resolveMesaIsolationFolder = null,
        Func<GameInfo, RecordingSnapshot, bool, CancellationToken, Task>? onRecordingUpdate = null,
        Func<GameInfo, bool, CancellationToken, Task>? onRunningStateUpdate = null,
        Func<GameInfo, RecorderStatus, CancellationToken, Task>? onRecorderStatus = null)
    {
        _getKnownGames = getKnownGames;
        _onGameReadyToCompile = onGameReadyToCompile;
        _hasCustomRunningCheck = isGameRunning != null;
        _isGameRunning = isGameRunning ?? (g => ProtonRunner.IsGameRunning(g));
        _onGameExited = onGameExited;
        _onRecordingUpdate = onRecordingUpdate;
        _onRunningStateUpdate = onRunningStateUpdate;
        _onRecorderStatus = onRecorderStatus;
        _resolveMesaIsolationFolder = resolveMesaIsolationFolder ?? (_ => null);
    }

    public void Start(TimeSpan? pollInterval = null, TimeSpan? settleDelay = null)
    {
        if (_loopTask != null) return;
        var interval = pollInterval ?? TimeSpan.FromSeconds(3);
        var settle = settleDelay ?? TimeSpan.FromSeconds(3);
        _loopTask = Task.Run(() => MonitorLoopAsync(interval, settle, _cts.Token));
    }

    /// <summary>Updates <paramref name="runningGameIds"/> with the current running state of <paramref name="games"/>
    /// and returns every game that just transitioned from running to exited; processing is deferred separately.</summary>
    public static IReadOnlyList<GameInfo> DetectExitedGames(
        IReadOnlyList<GameInfo> games,
        ISet<string> runningGameIds,
        Func<GameInfo, bool>? isRunningPredicate = null)
    {
        var checkRunning = isRunningPredicate ?? (g => ProtonRunner.IsGameRunning(g));
        var exited = new List<GameInfo>();

        foreach (var game in games)
        {
            bool runningNow = true; // Fail closed: a process-detection error must not create a false exit.
            try { runningNow = checkRunning(game); } catch { runningNow = true; }

            if (runningNow)
            {
                if (runningGameIds.Add(game.Id))
                {
                    Console.Error.WriteLine(
                        $"[game-exit-diag] Observed running: {game.Name} ({game.Id})");
                }
            }
            else if (runningGameIds.Remove(game.Id))
            {
                Console.Error.WriteLine(
                    $"[game-exit-diag] Exit transition detected: {game.Name} ({game.Id})");
                exited.Add(game);
            }
        }

        // Never start a background compile while another game is still running
        // Return every exit transition. The monitor loop defers processing via its pending-exit queue.
        return exited;
    }

    /// <summary>Determines whether an exited game should trigger AutoCompileOnExit.
    /// Checks <see cref="RecorderManager.UnwarmedRecordedPsos"/> directly so auto-compile still triggers even if a
    /// concurrent UI scan already imported shaderless.db into recording.db (making <paramref name="newlyImported"/> 0)
    /// and even when static UE5 warmed keys outnumber total recorded PSOs.</summary>
    public static bool ShouldAutoCompileAfterExit(GameInfo exited, int newlyImported)
    {
        // Auto mode is specifically for newly collected, not-yet-warmed pipelines.
        // Do not trigger a broad stale-cache replay when no new work exists.
        return RecorderManager.UnwarmedRecordedPsos(exited) > 0;
    }

    private async Task InvokeGameExitedOnceAsync(
        PendingExitState pending,
        int newlyImported,
        CancellationToken ct)
    {
        if (_onGameExited == null)
        {
            Console.Error.WriteLine(
                $"[game-exit-diag] Callback unavailable: {pending.Game.Name} ({pending.Game.Id})");
            return;
        }

        if (pending.ExitCallbackAttempted)
        {
            Console.Error.WriteLine(
                $"[game-exit-diag] Callback already attempted: {pending.Game.Name} ({pending.Game.Id})");
            return;
        }

        // Mark before invocation: the callback may start background work and then
        // throw while sending a UI update. Retrying it could launch duplicate replays.
        pending.ExitCallbackAttempted = true;
        try
        {
            Console.Error.WriteLine(
                $"[game-exit-diag] Invoking callback: {pending.Game.Name} ({pending.Game.Id}); newlyImported={newlyImported}");
            await _onGameExited(pending.Game, newlyImported, ct);
            Console.Error.WriteLine(
                $"[game-exit-diag] Callback returned: {pending.Game.Name} ({pending.Game.Id})");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(
                $"[game-exit-monitor] Game-exited callback failed for {pending.Game.Name}: {ex.Message}");
        }
    }

    private async Task MonitorLoopAsync(TimeSpan pollInterval, TimeSpan settleDelay, CancellationToken ct)
    {
        // Recording snapshots are expensive (full shaderless.db parse + driver cache stat).
        // Poll them at 1/5 the exit-detection frequency — process checks stay at full speed
        // so exit is still detected within one poll. Card counter updates every 15s during play
        // instead of every 3s; the exit-time snapshot is authoritative for the compile anyway.
        var snapshotInterval = TimeSpan.FromSeconds(15);
        var lastSnapshotAt = new System.Collections.Generic.Dictionary<string, DateTime>(StringComparer.Ordinal);

        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(pollInterval, ct);

                var games = _getKnownGames();
                if (games == null || games.Count == 0) continue;

                var previouslyRunning = new HashSet<string>(_runningGameIds, StringComparer.Ordinal);
                var exitedGames = DetectExitedGames(games, _runningGameIds, _isGameRunning);
                foreach (var game in games)
                {
                    bool wasRunning = previouslyRunning.Contains(game.Id);
                    bool isRunning = _runningGameIds.Contains(game.Id);
                    if (wasRunning != isRunning && _onRunningStateUpdate != null)
                    {
                        try { await _onRunningStateUpdate(game, isRunning, ct); } catch { }
                    }
                    // Phase 2: emit recorder-status on every transition to running,
                    // and again every 30s while the game keeps running, so a manual
                    // install/uninstall mid-session updates the card.
                    if (isRunning && _onRecorderStatus != null)
                    {
                        bool _statusDue = !_lastRecorderStatusAt.TryGetValue(game.Id, out var _lastStatusAt)
                                          || (DateTime.UtcNow - _lastStatusAt) >= TimeSpan.FromSeconds(30);
                        if (_statusDue)
                        {
                            _lastRecorderStatusAt[game.Id] = DateTime.UtcNow;
                            try
                            {
                                var _ac = RecorderManager.DetectAntiCheat(game);
                                bool _installed = RecorderManager.IsInstalled(game);
                                var _status = new RecorderStatus(
                                    AntiCheatDetected: _ac != SCSKiller.Core.AntiCheat.None,
                                    AntiCheatName: _ac != SCSKiller.Core.AntiCheat.None ? _ac.ToString() : null,
                                    IsInstalled: _installed);
                                await _onRecorderStatus(game, _status, ct);
                            }
                            catch { }
                        }
                    }
                    else if (!isRunning)
                    {
                        _lastRecorderStatusAt.Remove(game.Id);
                    }
                }

                var exitedAtUtc = DateTime.UtcNow;
                foreach (var exited in exitedGames)
                    _pendingExitedGames[exited.Id] = new PendingExitState(exited, exitedAtUtc);

                // Publish lightweight recording snapshots for games that are still running,
                // throttled to snapshotInterval. The card's counter lags up to 15s during play;
                // the exit-time snapshot (below) is exact.
                if (_onRecordingUpdate != null)
                {
                    var _snapshotNow = DateTime.UtcNow;
                    foreach (var recordingGame in games)
                    {
                        if (!_runningGameIds.Contains(recordingGame.Id) || !recordingGame.RecorderInstalled)
                            continue;

                        if (lastSnapshotAt.TryGetValue(recordingGame.Id, out var _last) && (_snapshotNow - _last) < snapshotInterval)
                            continue;

                        lastSnapshotAt[recordingGame.Id] = _snapshotNow;
                        try
                        {
                            var snapshot = RecorderManager.GetRecordingSnapshot(recordingGame);
                            await _onRecordingUpdate(recordingGame, snapshot, true, ct);
                        }
                        catch { }
                    }
                }

                foreach (var _exited in exitedGames) lastSnapshotAt.Remove(_exited.Id);

                if (_pendingExitedGames.Count == 0) continue;

                // Preserve the global safety gate: no post-exit import or compile while ANY known game runs.
                var latestGames = _getKnownGames();
                bool anyGameRunning = latestGames.Any(g => { try { return _isGameRunning(g); } catch { return true; } });
                if (anyGameRunning)
                {
                    Console.Error.WriteLine(
                        $"[game-exit-diag] Pending exit held by global safety gate; pending={string.Join(", ", _pendingExitedGames.Values.Select(p => $"{p.Game.Name} ({p.Game.Id})"))}");
                    continue;
                }

                // Each exit gets its own bounded settle window. This avoids sleeping on every poll and
                // retains pending exits when another game was active at the time of the transition.
                var nowUtc = DateTime.UtcNow;
                var readyExitedGames = _pendingExitedGames.Values
                    .Where(p => nowUtc - p.ExitedAtUtc >= settleDelay)
                    .ToList();
                if (readyExitedGames.Count == 0) continue;

                bool autoCompile = false;
                try { autoCompile = SettingsManager.Load().AutoCompileOnExit; }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"[game-exit-monitor] Could not read auto-compile setting: {ex.Message}");
                }

                foreach (var pending in readyExitedGames)
                {
                    if (ct.IsCancellationRequested) break;
                    var exited = pending.Game;
                    try
                    {
                        if (_isGameRunning(exited)) continue;

                        try
                        {
                            ProtonRunner.FinalizeGameDriverCaches(
                                exited,
                                _resolveMesaIsolationFolder(exited));
                        }
                        catch { }

                        int newlyImported = 0;
                        bool importSucceeded = false;
                        try
                        {
                            var importResult = RecorderManager.ImportWithResult(exited, _hasCustomRunningCheck ? _isGameRunning : null);
                            newlyImported = importResult.Added;
                            importSucceeded = importResult.Succeeded;
                        }
                        catch { importSucceeded = false; }

                        // C: import couldn't run (e.g., a Wine wrapper still holds the inbox) — retry at the next poll
                        if (!importSucceeded)
                        {
                            // Recorder import is retried, but it must not suppress the independent
                            // game-exited callback (which may start Vulkan replay). Invoke that
                            // callback once, then retain this pending item for recorder retry.
                            pending.ExitedAtUtc = DateTime.UtcNow - settleDelay;
                            await InvokeGameExitedOnceAsync(pending, newlyImported, ct);
                            continue;
                        }

                        _pendingExitedGames.Remove(exited.Id);

                        // Publish the final snapshot after import, before any compile or recorder cleanup.
                        if (_onRecordingUpdate != null && exited.RecorderInstalled)
                        {
                            try
                            {
                                var snapshot = RecorderManager.GetRecordingSnapshot(exited);
                                await _onRecordingUpdate(exited, snapshot, false, ct);
                            }
                            catch { }
                        }

                        if (autoCompile)
                        {
                            try
                            {
                                if (ShouldAutoCompileAfterExit(exited, newlyImported))
                                    await _onGameReadyToCompile(exited, newlyImported, ct);
                            }
                            catch (OperationCanceledException) when (ct.IsCancellationRequested)
                            {
                                throw;
                            }
                            catch (Exception ex)
                            {
                                // A D3D auto-compile failure must not block Vulkan post-exit work.
                                Console.Error.WriteLine(
                                    $"[game-exit-monitor] Auto-compile callback failed for {exited.Name}: {ex.Message}");
                            }
                        }

                        await InvokeGameExitedOnceAsync(pending, newlyImported, ct);
                    }
                    catch { }
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch { }
        }
    }

    public void Dispose()
    {
        try { _cts.Cancel(); } catch { }
        try { _cts.Dispose(); } catch { }
    }
}
