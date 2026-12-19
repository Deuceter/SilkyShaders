// native Linux routing: Vulkan -> fossilize, OpenGL -> no-op
// anti-cheat card: hide recorded row, show warning
// DX12-timeout fix
// Phase 2: recorder status
using Photino.NET;
using SilkyShaders.App;
using SCSKiller.Linux.Core.Drivers;
using SCSKiller.Linux.Core.Games;
using SCSKiller.Linux.Core.Models;
using SCSKiller.Linux.Core.Pipelines;
using System.Text.Json;

namespace SCSKiller.Linux.App;

// silky-patch: AppLog file logger
// Writes to stderr and, when enabled, appends to silkshaders.log next to the
// application binary. Critical errors keep using Console.Error.WriteLine so
// they are reported regardless of the EnableLogging setting.
static class AppLog
{
    private static readonly object _lock = new();
    private static string? _path;
    public static bool Enabled { get; set; } = true;

    // silky-patch: log lives in the app data dir (~/.local/share/silkshaders),
    // not next to the binary — AppContext.BaseDirectory is a read-only squashfs
    // mount when running as an AppImage.
    private static string ResolveLogPath()
    {
        try
        {
            string dataDir = SCSKiller.Linux.Core.AppPaths.DataDir;
            System.IO.Directory.CreateDirectory(dataDir);
            return System.IO.Path.Combine(dataDir, "silkshaders.log");
        }
        catch { }
        try
        {
            string appDir = System.AppContext.BaseDirectory;
            string probe = System.IO.Path.Combine(appDir, ".silky-log-write-test");
            System.IO.File.WriteAllText(probe, "");
            System.IO.File.Delete(probe);
            return System.IO.Path.Combine(appDir, "silkshaders.log");
        }
        catch { }
        return System.IO.Path.Combine(System.IO.Path.GetTempPath(), "silkshaders.log");
    }

    private static string LogPath => _path ??= ResolveLogPath();
    public static string CurrentLogPath => LogPath;

    public static void Init(bool enabled) => Enabled = enabled;

    public static void Write(string line)
    {
        Console.Error.WriteLine(line);
        if (!Enabled) return;
        // // silky-patch: suppress per-scan enrichment chatter from the log file
        // The enrichment worker's per-scan chatter ([fossilize-diag], [fossilize-auto],
        // [fossilize-auto-archive], [fossilize-profile]) is high-volume and goes to
        // stderr only. It lands in the log file only when the line reports an issue
        // (error / failed / could not / exception), so problems are still recorded.
        bool _isEnrichmentChatter =
            line.Contains("[fossilize-diag]", StringComparison.Ordinal)
            || line.Contains("[fossilize-auto]", StringComparison.Ordinal)
            || line.Contains("[fossilize-auto-archive]", StringComparison.Ordinal)
            || line.Contains("[fossilize-profile]", StringComparison.Ordinal);
        bool _isIssue =
            line.Contains("error", StringComparison.OrdinalIgnoreCase)
            || line.Contains("failed", StringComparison.OrdinalIgnoreCase)
            || line.Contains("could not", StringComparison.OrdinalIgnoreCase)
            || line.Contains("exception", StringComparison.OrdinalIgnoreCase);
        if (_isEnrichmentChatter && !_isIssue)
            return;
        try
        {
            lock (_lock)
                System.IO.File.AppendAllText(
                    LogPath,
                    $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {line}{Environment.NewLine}");
        }
        catch { }
    }

    public static void WriteEnvironmentHeader()
    {
        Write("===== SilkyShaders environment =====");
        Write($"timestamp: {DateTimeOffset.Now:O}");
        try { Write($"app version: {SCSKiller.Linux.Core.AppPaths.Version}"); } catch { }
        string osPretty = "unknown";
        try
        {
            if (System.IO.File.Exists("/etc/os-release"))
            {
                foreach (var l in System.IO.File.ReadAllLines("/etc/os-release"))
                {
                    if (l.StartsWith("PRETTY_NAME=", StringComparison.Ordinal))
                    {
                        osPretty = l.Substring("PRETTY_NAME=".Length).Trim().Trim('"');
                        break;
                    }
                }
            }
        }
        catch { }
        Write($"OS: {osPretty}");
        string kernel = "unknown";
        try { kernel = System.IO.File.ReadAllText("/proc/sys/kernel/osrelease").Trim(); } catch { }
        Write($"kernel: {kernel}");
        Write($"architecture: {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture} / {System.Runtime.InteropServices.RuntimeInformation.OSArchitecture}");
        Write($".NET: {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}");
        string session = Environment.GetEnvironmentVariable("XDG_SESSION_TYPE") ?? "unknown";
        string disp = Environment.GetEnvironmentVariable("DISPLAY") ?? "(none)";
        string wl = Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") ?? "(none)";
        Write($"display server: {session} (DISPLAY={disp}, WAYLAND_DISPLAY={wl})");

        // CPU x86-64-v2 baseline flags (relevant for .NET 11 on older CPUs)
        string flags = "";
        try { flags = System.IO.File.ReadAllText("/proc/cpuinfo"); } catch { }
        string[] need = { "cx16", "popcnt", "ssse3", "sse4_1", "sse4_2" };
        var present = new List<string>();
        var missing = new List<string>();
        foreach (var f in need)
            (flags.Contains(" " + f + " ") || flags.Contains("\t" + f + "\t") || flags.Contains(f + " ") ? present : missing).Add(f);
        Write($"CPU x86-64-v2 baseline: present=[{string.Join(",", present)}] missing=[{(missing.Count == 0 ? "none" : string.Join(",", missing))}]");

        // Vulkan ICD presence probe (no user data; just which drivers are installed)
        string[] icdDirs = { "/usr/share/vulkan/icd.d", "/etc/vulkan/icd.d" };
        var icds = new List<string>();
        foreach (var d in icdDirs)
        {
            try
            {
                if (System.IO.Directory.Exists(d))
                    foreach (var f in System.IO.Directory.GetFiles(d, "*.json"))
                    {
                        // Only 64-bit ICDs are usable by this process; skip i686/32-bit entries.
                        string icdName = System.IO.Path.GetFileNameWithoutExtension(f);
                        if (icdName.Contains("i686", StringComparison.OrdinalIgnoreCase)
                            || icdName.Contains("i386", StringComparison.OrdinalIgnoreCase)
                            || icdName.Contains("32", StringComparison.Ordinal))
                            continue;
                        icds.Add(icdName);
                    }
            }
            catch { }
        }
        Write($"Vulkan ICDs: {(icds.Count == 0 ? "none found" : string.Join(", ", icds))}");
        bool lavapipeOnly = icds.Count > 0 && icds.All(n => n.Contains("lvp", StringComparison.OrdinalIgnoreCase) || n.Contains("lavapipe", StringComparison.OrdinalIgnoreCase));
        if (lavapipeOnly) Write("Vulkan ICD warning: software renderer only (lavapipe) — no hardware Vulkan driver found");
        Write($"log file: {LogPath}");
        Write("=====================================");
    }

    public static void WriteDriverInfo(
        SCSKiller.Linux.Core.Drivers.DriverInfo? info,
        string? selectionError)
    {
        Write("===== SilkyShaders driver detection =====");
        if (info == null)
        {
            Write($"FAILED: {selectionError ?? "no driver backend detected"}");
            Write("=========================================");
            return;
        }
        Write($"vendor: {info.Vendor}");
        Write($"device: {info.DeviceName}");
        Write($"driver: {info.DriverName} {info.DriverVersion}");
        Write($"status: {info.Status}");
        Write($"status message: {info.StatusMessage ?? "(none)"}");
        Write($"shader cache path: {info.ShaderCachePath}");
        Write("=========================================");
    }
}

class Program
{
    [System.Runtime.InteropServices.DllImport("libc.so.6", SetLastError = true)]
    private static extern int setenv(string name, string value, int overwrite);

    private static void SetNativeEnv(string name, string value)
    {
        Environment.SetEnvironmentVariable(name, value);
        try { setenv(name, value, 1); } catch { }
    }

    private static void TrySetNativeClipboard(string text)
    {
        if (string.IsNullOrEmpty(text)) return;

        var candidates = new List<(string Exe, string[] Args)>();
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
        {
            candidates.Add(("wl-copy", Array.Empty<string>()));
        }
        candidates.Add(("xclip", new[] { "-selection", "clipboard" }));
        candidates.Add(("xsel", new[] { "--clipboard", "--input" }));

        foreach (var (exe, args) in candidates)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo(exe)
                {
                    RedirectStandardInput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                foreach (var a in args) psi.ArgumentList.Add(a);

                using var proc = System.Diagnostics.Process.Start(psi);
                if (proc == null) continue;
                proc.StandardInput.Write(text);
                proc.StandardInput.Close();
                proc.WaitForExit(250);
                return;
            }
            catch
            {
                // Try next clipboard utility
            }
        }
    }

    /// <summary>Finds the game's exe OR winedevice.exe in /proc. winedevice.exe is a
    /// Wine subprocess that appears 1-3s after Wine init, often before the game exe
    /// on slow disks. Used by the launch handler to give real launch confirmation.</summary>
    private static bool IsGameOrWineDeviceRunning(GameInfo game, string procRoot = "/proc")
    {
        try { if (SCSKiller.Linux.Core.Drivers.ProtonRunner.IsGameRunning(game, procRoot)) return true; } catch { }
        try
        {
            var prefixes = new HashSet<string>(StringComparer.Ordinal);
            void AddPrefix(string? v)
            {
                if (string.IsNullOrWhiteSpace(v)) return;
                string s = v.Trim().TrimEnd('/');
                if (s.Length == 0) return;
                prefixes.Add(s);
                try { prefixes.Add(Path.GetFullPath(s).TrimEnd('/')); } catch { }
            }

            AddPrefix(game.PrefixPath);
            if (!string.IsNullOrWhiteSpace(game.PrefixPath))
                AddPrefix(Path.Combine(game.PrefixPath.Trim().TrimEnd('/'), "pfx"));
            if (game.Source == GameSource.Steam && !string.IsNullOrWhiteSpace(game.Id) && !string.IsNullOrWhiteSpace(game.InstallPath))
            {
                try
                {
                    var dir = new DirectoryInfo(game.InstallPath);
                    while (dir != null && !dir.Name.Equals("steamapps", StringComparison.OrdinalIgnoreCase))
                        dir = dir.Parent;
                    if (dir != null)
                    {
                        string cd = Path.Combine(dir.FullName, "compatdata", game.Id.Trim());
                        AddPrefix(cd);
                        AddPrefix(Path.Combine(cd, "pfx"));
                    }
                }
                catch { }
            }

            string appId = game.Source == GameSource.Steam && !string.IsNullOrWhiteSpace(game.Id)
                ? game.Id.Trim() : string.Empty;

            foreach (var dir in Directory.EnumerateDirectories(procRoot))
            {
                string pidStr = Path.GetFileName(dir);
                if (!pidStr.All(char.IsDigit)) continue;
                string cmdlineFile = Path.Combine(dir, "cmdline");
                if (!File.Exists(cmdlineFile)) continue;
                string raw;
                try { raw = File.ReadAllText(cmdlineFile); }
                catch { continue; }
                if (string.IsNullOrEmpty(raw)) continue;
                if (raw.Contains("/silkshaders/work/", StringComparison.OrdinalIgnoreCase)) continue;
                if (raw.Contains("\\silkshaders\\work\\", StringComparison.OrdinalIgnoreCase)) continue;

                bool isWineDevice = false;
                foreach (var arg in raw.Split('\0', StringSplitOptions.RemoveEmptyEntries))
                {
                    string name = arg.Replace('\\', '/');
                    int slash = name.LastIndexOf('/');
                    if (slash >= 0) name = name[(slash + 1)..];
                    if (name.Equals("winedevice.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        isWineDevice = true;
                        break;
                    }
                }
                if (!isWineDevice) continue;

                string envFile = Path.Combine(dir, "environ");
                if (!File.Exists(envFile))
                {
                    if (prefixes.Count == 0 && appId.Length == 0) return true;
                    continue;
                }

                string envRaw;
                try { envRaw = File.ReadAllText(envFile); }
                catch { continue; }
                foreach (var entry in envRaw.Split('\0', StringSplitOptions.RemoveEmptyEntries))
                {
                    int eq = entry.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = entry[..eq];
                    string v = entry[(eq + 1)..].TrimEnd('/');
                    if (appId.Length > 0 &&
                        (k.Equals("SteamAppId", StringComparison.Ordinal) ||
                         k.Equals("SteamGameId", StringComparison.Ordinal)) &&
                        v.Equals(appId, StringComparison.Ordinal))
                        return true;
                    if (k.Equals("WINEPREFIX", StringComparison.Ordinal) && v.Length > 0)
                    {
                        if (prefixes.Contains(v)) return true;
                        try { if (prefixes.Contains(Path.GetFullPath(v).TrimEnd('/'))) return true; } catch { }
                    }
                }
            }
        }
        catch { }
        return false;
    }
    private static void TryShowNotification(string title, string body, string urgency = "normal")
    {
        if (string.IsNullOrEmpty(title)) return;
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo("notify-send")
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };
            psi.ArgumentList.Add("-a");
            psi.ArgumentList.Add("SilkyShaders");
            psi.ArgumentList.Add("-u");
            psi.ArgumentList.Add(urgency);
            psi.ArgumentList.Add(title);
            if (!string.IsNullOrEmpty(body))
                psi.ArgumentList.Add(body);
            using var proc = System.Diagnostics.Process.Start(psi);
        }
        catch { }
    }

    // Computes DX API for every game in parallel, with a 500 ms cap per exe.
    // A slow network mount cannot block the whole scan; failures return "Unknown".
    private static async Task<Dictionary<string, string>> ComputeDxApisAsync(
        IReadOnlyList<GameInfo> games, CancellationToken ct = default)
    {
        var dxApis = new Dictionary<string, string>(StringComparer.Ordinal);
        if (games.Count == 0) return dxApis;

        try
        {
            var dxTasks = games.Select(async g =>
            {
                try
                {
                    var detectTask = Task.Run(() =>
                    {
                        try
                        {
                            return SCSKiller.Linux.Core.Models.DirectXDetector.DetectEnhanced(g.ExecutablePath ?? "", g.InstallPath).ToString();
                        }
                        catch { return "Unknown"; }
                    }, ct);
                    // DX12-timeout fix: outer budget must exceed the detector's
                    // inner 3000ms Task.WaitAll budget plus overhead, or this outer
                    // timeout re-introduces the same D3D11 fallback race.
                    var completed = await Task.WhenAny(detectTask, Task.Delay(4000, ct));
                    return (g.Id, completed == detectTask && detectTask.IsCompletedSuccessfully
                        ? detectTask.Result : "Unknown");
                }
                catch { return (g.Id, "Unknown"); }
            }).ToArray();

            foreach (var (id, api) in await Task.WhenAll(dxTasks))
                dxApis[id] = api;
        }
        catch (Exception ex)
        {
            AppLog.Write($"[dx-detect] failed: {ex.Message}");
            foreach (var g in games) dxApis[g.Id] = "Unknown";
        }

        return dxApis;
    }

        /// <summary>
    /// Copies the bundled Fossilize CLI tools (fossilize-merge-db,
    /// fossilize-list, fossilize-replay) from the application's output
    /// directory into the user's data directory on first run. The locator
    /// checks the data-dir path first so this copy makes the lookup
    /// independent of AppContext.BaseDirectory and of how the app was
    /// launched (dotnet run, published binary, AppImage).
    /// No-op when the tools are already there or not bundled.
    /// </summary>
    private static void EnsureBundledFossilizeTools()
    {
        try
        {
            string bundled = Path.Combine(
                AppContext.BaseDirectory, "tools", "fossilize", "linux-x64");
            if (!Directory.Exists(bundled))
                return;

            string dataDirTools = Path.Combine(
                SCSKiller.Linux.Core.AppPaths.DataDir,
                "tools", "fossilize", "linux-x64");
            Directory.CreateDirectory(dataDirTools);

            var tools = new[] { "fossilize-merge-db", "fossilize-list", "fossilize-replay" };
            int copied = 0;
            foreach (string tool in tools)
            {
                string src = Path.Combine(bundled, tool);
                string dst = Path.Combine(dataDirTools, tool);
                if (!File.Exists(src)) continue;
                if (File.Exists(dst))
                {
                    // Update if the bundled copy is newer (e.g. app update
                    // shipped a new Fossilize build).
                    try
                    {
                        if (new FileInfo(src).LastWriteTimeUtc <= new FileInfo(dst).LastWriteTimeUtc)
                            continue;
                    }
                    catch { }
                }
                File.Copy(src, dst, overwrite: true);
                try
                {
                    File.SetUnixFileMode(dst,
                        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                        UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                        UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                }
                catch { }
                copied++;
            }
            if (copied > 0)
                AppLog.Write(
                    $"[fossilize-tools] copied {copied} bundled tool(s) to {dataDirTools}");
        }
        catch (Exception ex)
        {
            // Tool copy is best-effort; the locator falls back to other
            // candidates if it fails.
            AppLog.Write($"[fossilize-tools] copy failed: {ex.Message}");
        }
    }

    [STAThread]
    static void Main(string[] args)
    {
        EnsureBundledFossilizeTools();
        // Fix GTK3 / WebKitGTK Wayland & DMA-BUF rendering issues on both NVIDIA and AMD (RADV)
        SetNativeEnv("GDK_BACKEND", "x11");
        SetNativeEnv("WEBKIT_DISABLE_DMABUF_RENDERER", "1");
        SetNativeEnv("WEBKIT_DISABLE_COMPOSITING_MODE", "1");

        // Refresh SilkyShaders-managed Proton settings before the UI can launch a game.
        // The installer only updates prefixes carrying our ownership marker.
        // silky-patch: initialise the file logger from persisted settings
        try { AppLog.Init(SCSKiller.Linux.Core.SettingsManager.Load().EnableLogging); } catch { }
        AppLog.WriteEnvironmentHeader();

        try
        {
            ProtonRunner.RefreshInstalledProtonShaderCacheSettings();
            AppLog.Write("[proton-settings] Startup refresh completed.");
        }
        catch (Exception ex)
        {
            AppLog.Write($"[proton-settings] Startup refresh failed: {ex.Message}");
        }

        LinuxDesktopIntegration.InitProgramIdentity();

        var window = new PhotinoWindow()
            .SetTitle($"SilkyShaders v{SCSKiller.Linux.Core.AppPaths.Version}")
            .SetUseOsDefaultSize(false)
            .SetMinSize(900, 600)
            .SetSize(1150, 750)
            .Center()
            .SetResizable(true);

        LinuxDesktopIntegration.ConfigureWindowIcon(window);

        IDriverBackend? driverBackend = null;
        IReadOnlyList<GpuDeviceInfo>? gpuInventory = null;
        string? gpuSelectionError = null;
        bool driverDetectionLogged = false;
        // silky-patch: dedupe duplicate prepare-vulkan scheduling (old post-refresh gate + hoisted gate)
        var _prepareVulkanLastRun = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        GameManager gameManager = new GameManager();
        bool clientAcknowledged = false;
        var stateLock = new SemaphoreSlim(1, 1);
        // B: scanLock serialises the scan/build; stateLock protects only the send.
        var scanLock = new SemaphoreSlim(1, 1);
        var compileLock = new SemaphoreSlim(1, 1);
        var sendLock = new object();
        object batchLock = new();
        CancellationTokenSource? batchCts = null;
        IReadOnlyList<GameInfo> lastKnownGames = Array.Empty<GameInfo>();
        var recordingSnapshots = new Dictionary<string, (RecordingSnapshot Snapshot, bool IsRecording)>();

        // Short-TTL scan cache. UI actions like save-settings / toggle-deep-compile /
        // clear-* all call SendCurrentStateAsync, which used to trigger a full library
        // rescan each time. A 3 s TTL absorbs bursts without making the UI noticeably
        // stale; explicit InvalidateScanCache() after mutations forces the next push
        // to reflect the change immediately.
        var _scanCacheLock = new object();
        (DateTime At, IReadOnlyList<GameInfo> Games)? _scanCache = null;
        // DX12-timeout fix: raised from 3s to 30s. Every cache miss re-runs
        // ComputeDxApisAsync for every game; on a Steam library with a large
        // UE4 shipping exe that's seconds of I/O per cache miss. A 30s TTL
        // still feels fresh to the user (state pushes happen more often than
        // that on the UI side) but stops a post-session refresh from re-
        // triggering the timeout cascade. Explicit InvalidateScanCache() calls
        // (post-compile, clear, import) still force a fresh scan immediately.
        const int ScanCacheTtlMs = 30000;
        void InvalidateScanCache() { lock (_scanCacheLock) { _scanCache = null; } }
        bool TryGetCachedScan(out IReadOnlyList<GameInfo> cachedGames)
        {
            lock (_scanCacheLock)
            {
                if (_scanCache is { } v && (DateTime.UtcNow - v.At).TotalMilliseconds < ScanCacheTtlMs)
                {
                    cachedGames = v.Games;
                    return true;
                }
                cachedGames = Array.Empty<GameInfo>();
                return false;
            }
        }
        void SetCachedScan(IReadOnlyList<GameInfo> scannedGames)
        {
            lock (_scanCacheLock) { _scanCache = (DateTime.UtcNow, scannedGames); }
        }

        void SafeSendWebMessage(string json)
        {
            lock (sendLock)
            {
                window.SendWebMessage(json);
            }
        }

        // Persist successful Vulkan replay completion against the exact accepted archive set.
        // A changed archive fingerprint invalidates the saved completion and makes replay available again.
        var fossilizeReplayCompletionLock = new object();
        string fossilizeReplayCompletionPath = Path.Combine(
            SCSKiller.Linux.Core.AppPaths.DataDir,
            "fossilize-replay-completions.json");
        var completedFossilizeReplayFingerprints = new Dictionary<string, string>(StringComparer.Ordinal);
        // Backend B has its own persistent completion record and pipeline counts.
        // It must never share Backend A's marker: the two backends warm different
        // cache destinations (Backend A -> ~/.cache/silkshaders/, Backend B ->
        // steamapps/shadercache/<appid>/), so one completing says nothing about
        // the other's destination.
        var steamBackendBReplayCompletionLock = new object();
        string steamBackendBReplayCompletionPath = Path.Combine(
            SCSKiller.Linux.Core.AppPaths.DataDir,
            "steam-backend-b-fossilize-replay-completions.json");
        var completedSteamBackendBReplayFingerprints = new Dictionary<string, string>(StringComparer.Ordinal);
        string steamBackendBReplayPipelineCountsPath = Path.Combine(
            SCSKiller.Linux.Core.AppPaths.DataDir,
            "steam-backend-b-fossilize-replay-pipeline-counts.json");
        var completedSteamBackendBReplayPipelineCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        string steamBackendBReplayLifetimePipelineCountsPath = Path.Combine(
            SCSKiller.Linux.Core.AppPaths.DataDir,
            "steam-backend-b-fossilize-replay-lifetime-pipeline-counts.json");
        var lifetimeSteamBackendBReplayPipelineCounts = new Dictionary<string, long>(StringComparer.Ordinal);
        string fossilizeReplayPipelineCountsPath = Path.Combine(
            SCSKiller.Linux.Core.AppPaths.DataDir,
            "fossilize-replay-pipeline-counts.json");
        var completedFossilizeReplayPipelineCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        string fossilizeReplayLifetimePipelineCountsPath = Path.Combine(
            SCSKiller.Linux.Core.AppPaths.DataDir,
            "fossilize-replay-lifetime-pipeline-counts.json");
        var lifetimeFossilizeReplayPipelineCounts = new Dictionary<string, long>(StringComparer.Ordinal);

        try
        {
            if (File.Exists(fossilizeReplayCompletionPath))
            {
                var saved = JsonSerializer.Deserialize<Dictionary<string, string>>(
                    File.ReadAllText(fossilizeReplayCompletionPath));
                if (saved != null)
                {
                    foreach (var entry in saved)
                    {
                        if (!string.IsNullOrWhiteSpace(entry.Key) && !string.IsNullOrWhiteSpace(entry.Value))
                            completedFossilizeReplayFingerprints[entry.Key] = entry.Value;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Write($"[fossilize-replay-state] Could not load completion state: {ex.Message}");
        }

        try
        {
            if (File.Exists(fossilizeReplayPipelineCountsPath))
            {
                var savedCounts = JsonSerializer.Deserialize<Dictionary<string, int>>(
                    File.ReadAllText(fossilizeReplayPipelineCountsPath));
                if (savedCounts != null)
                {
                    foreach (var entry in savedCounts)
                    {
                        if (!string.IsNullOrWhiteSpace(entry.Key) && entry.Value >= 0)
                            completedFossilizeReplayPipelineCounts[entry.Key] = entry.Value;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Write($"[fossilize-replay-state] Could not load replay pipeline counts: {ex.Message}");
        }

        try
        {
            if (File.Exists(fossilizeReplayLifetimePipelineCountsPath))
            {
                var savedLifetimeCounts = JsonSerializer.Deserialize<Dictionary<string, long>>(
                    File.ReadAllText(fossilizeReplayLifetimePipelineCountsPath));
                if (savedLifetimeCounts != null)
                {
                    foreach (var entry in savedLifetimeCounts)
                    {
                        if (!string.IsNullOrWhiteSpace(entry.Key) && entry.Value >= 0)
                            lifetimeFossilizeReplayPipelineCounts[entry.Key] = entry.Value;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Write($"[fossilize-replay-state] Could not load lifetime pipeline counts: {ex.Message}");
        }

        try
        {
            if (File.Exists(steamBackendBReplayCompletionPath))
            {
                var saved = JsonSerializer.Deserialize<Dictionary<string, string>>(
                    File.ReadAllText(steamBackendBReplayCompletionPath));
                if (saved != null)
                {
                    foreach (var entry in saved)
                    {
                        if (!string.IsNullOrWhiteSpace(entry.Key) && !string.IsNullOrWhiteSpace(entry.Value))
                            completedSteamBackendBReplayFingerprints[entry.Key] = entry.Value;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Write($"[fossilize-backend-b-state] Could not load completion state: {ex.Message}");
        }

        try
        {
            if (File.Exists(steamBackendBReplayPipelineCountsPath))
            {
                var savedCounts = JsonSerializer.Deserialize<Dictionary<string, int>>(
                    File.ReadAllText(steamBackendBReplayPipelineCountsPath));
                if (savedCounts != null)
                {
                    foreach (var entry in savedCounts)
                    {
                        if (!string.IsNullOrWhiteSpace(entry.Key) && entry.Value >= 0)
                            completedSteamBackendBReplayPipelineCounts[entry.Key] = entry.Value;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Write($"[fossilize-backend-b-state] Could not load replay pipeline counts: {ex.Message}");
        }

        try
        {
            if (File.Exists(steamBackendBReplayLifetimePipelineCountsPath))
            {
                var savedLifetimeCounts = JsonSerializer.Deserialize<Dictionary<string, long>>(
                    File.ReadAllText(steamBackendBReplayLifetimePipelineCountsPath));
                if (savedLifetimeCounts != null)
                {
                    foreach (var entry in savedLifetimeCounts)
                    {
                        if (!string.IsNullOrWhiteSpace(entry.Key) && entry.Value >= 0)
                            lifetimeSteamBackendBReplayPipelineCounts[entry.Key] = entry.Value;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Write($"[fossilize-backend-b-state] Could not load lifetime pipeline counts: {ex.Message}");
        }

        string? GetAcceptedFossilizeFingerprint(FossilizeEstimateProbeResult probe)
        {
            if (!probe.ProbeComplete || probe.Archives == null)
                return null;

            // fingerprint: mtime-independent (FileLength only).
            // The completion-persistence key must not include LastWriteUtc:
            // Steam rewrites the foz file's mtime on every launch/exit,
            // which invalidates the completion on every scan even when no
            // new pipelines were added. FileLength grows only when Steam
            // *appends* pipeline records (i.e. genuinely new content), so
            // length alone is the correct change signal.
            var accepted = probe.Archives
                .Where(a => a.Available && a.Accepted)
                .OrderBy(a => a.ArchivePath, StringComparer.Ordinal)
                .Select(a => $"{a.ArchivePath}|{a.FileLength}")
                .ToArray();

            return accepted.Length == 0 ? null : string.Join(";", accepted);
        }

        void SaveFossilizeReplayCompletionsLocked()
        {
            string temporaryPath = fossilizeReplayCompletionPath + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(fossilizeReplayCompletionPath)!);
            File.WriteAllText(
                temporaryPath,
                JsonSerializer.Serialize(
                    completedFossilizeReplayFingerprints,
                    new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporaryPath, fossilizeReplayCompletionPath, true);
        }

        void SaveFossilizeReplayPipelineCountsLocked()
        {
            string temporaryPath = fossilizeReplayPipelineCountsPath + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(fossilizeReplayPipelineCountsPath)!);
            File.WriteAllText(
                temporaryPath,
                JsonSerializer.Serialize(
                    completedFossilizeReplayPipelineCounts,
                    new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporaryPath, fossilizeReplayPipelineCountsPath, true);
        }

        void SaveFossilizeReplayLifetimePipelineCountsLocked()
        {
            string temporaryPath = fossilizeReplayLifetimePipelineCountsPath + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(fossilizeReplayLifetimePipelineCountsPath)!);
            File.WriteAllText(
                temporaryPath,
                JsonSerializer.Serialize(
                    lifetimeFossilizeReplayPipelineCounts,
                    new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporaryPath, fossilizeReplayLifetimePipelineCountsPath, true);
        }

        bool TrySaveFossilizeReplayPipelineCount(string gameId, int count)
        {
            lock (fossilizeReplayCompletionLock)
            {
                int normalizedCount = Math.Max(0, count);

                bool hadPreviousSession =
                    completedFossilizeReplayPipelineCounts.TryGetValue(gameId, out var previousSession);
                bool hadPreviousLifetime =
                    lifetimeFossilizeReplayPipelineCounts.TryGetValue(gameId, out var previousLifetime);

                try
                {
                    long lifetimeBefore = hadPreviousLifetime ? previousLifetime : 0L;

                    completedFossilizeReplayPipelineCounts[gameId] = normalizedCount;
                    lifetimeFossilizeReplayPipelineCounts[gameId] =
                        checked(lifetimeBefore + normalizedCount);

                    SaveFossilizeReplayPipelineCountsLocked();
                    SaveFossilizeReplayLifetimePipelineCountsLocked();
                    return true;
                }
                catch (Exception ex)
                {
                    if (hadPreviousSession)
                        completedFossilizeReplayPipelineCounts[gameId] = previousSession;
                    else
                        completedFossilizeReplayPipelineCounts.Remove(gameId);

                    if (hadPreviousLifetime)
                        lifetimeFossilizeReplayPipelineCounts[gameId] = previousLifetime;
                    else
                        lifetimeFossilizeReplayPipelineCounts.Remove(gameId);

                    // Best-effort restoration if one of the two persistence writes failed.
                    try { SaveFossilizeReplayPipelineCountsLocked(); } catch { }
                    try { SaveFossilizeReplayLifetimePipelineCountsLocked(); } catch { }

                    AppLog.Write(
                        $"[fossilize-replay-state] Could not persist pipeline totals for {gameId}: {ex.Message}");
                    return false;
                }
            }
        }

        int GetFossilizeReplayPipelineCount(string gameId)
        {
            lock (fossilizeReplayCompletionLock)
                return completedFossilizeReplayPipelineCounts.TryGetValue(gameId, out var count)
                    ? count : 0;
        }

        long GetFossilizeReplayLifetimePipelineCount(string gameId)
        {
            lock (fossilizeReplayCompletionLock)
                return lifetimeFossilizeReplayPipelineCounts.TryGetValue(gameId, out var count)
                    ? count : 0L;
        }

        Dictionary<string, long> GetFossilizeReplayLifetimePipelineCounts()
        {
            lock (fossilizeReplayCompletionLock)
                return new Dictionary<string, long>(
                    lifetimeFossilizeReplayPipelineCounts, StringComparer.Ordinal);
        }

        bool IsFossilizeReplayCompleted(string gameId, string fingerprint)
        {
            lock (fossilizeReplayCompletionLock)
            {
                if (!completedFossilizeReplayFingerprints.TryGetValue(gameId, out var savedFingerprint))
                    return false;

                if (string.Equals(savedFingerprint, fingerprint, StringComparison.Ordinal))
                    return true;

                // Archive set changed: invalidate the old completion.
                completedFossilizeReplayFingerprints.Remove(gameId);
                completedFossilizeReplayPipelineCounts.Remove(gameId);
                try { SaveFossilizeReplayPipelineCountsLocked(); }
                catch (Exception ex)
                {
                    AppLog.Write($"[fossilize-replay-state] Could not clear stale replay count for {gameId}: {ex.Message}");
                }
                try { SaveFossilizeReplayCompletionsLocked(); }
                catch (Exception ex)
                {
                    AppLog.Write($"[fossilize-replay-state] Could not persist invalidation for {gameId}: {ex.Message}");
                }
                return false;
            }
        }

        bool TryMarkFossilizeReplayCompleted(string gameId, string fingerprint)
        {
            lock (fossilizeReplayCompletionLock)
            {
                bool hadPrevious = completedFossilizeReplayFingerprints.TryGetValue(gameId, out var previous);
                completedFossilizeReplayFingerprints[gameId] = fingerprint;
                try
                {
                    SaveFossilizeReplayCompletionsLocked();
                    return true;
                }
                catch (Exception ex)
                {
                    if (hadPrevious) completedFossilizeReplayFingerprints[gameId] = previous!;
                    else completedFossilizeReplayFingerprints.Remove(gameId);
                    AppLog.Write($"[fossilize-replay-state] Could not persist completion for {gameId}: {ex.Message}");
                    return false;
                }
            }
        }

        string[] GetCompletedFossilizeReplayGameIds()
        {
            lock (fossilizeReplayCompletionLock)
                return completedFossilizeReplayFingerprints.Keys.ToArray();
        }

        // --- Backend B completion helpers (separate file, separate dictionary, separate lock) ---
        void SaveSteamBackendBReplayCompletionsLocked()
        {
            string temporaryPath = steamBackendBReplayCompletionPath + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(steamBackendBReplayCompletionPath)!);
            File.WriteAllText(
                temporaryPath,
                JsonSerializer.Serialize(
                    completedSteamBackendBReplayFingerprints,
                    new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporaryPath, steamBackendBReplayCompletionPath, true);
        }

        void SaveSteamBackendBReplayPipelineCountsLocked()
        {
            string temporaryPath = steamBackendBReplayPipelineCountsPath + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(steamBackendBReplayPipelineCountsPath)!);
            File.WriteAllText(
                temporaryPath,
                JsonSerializer.Serialize(
                    completedSteamBackendBReplayPipelineCounts,
                    new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporaryPath, steamBackendBReplayPipelineCountsPath, true);
        }

        void SaveSteamBackendBReplayLifetimePipelineCountsLocked()
        {
            string temporaryPath = steamBackendBReplayLifetimePipelineCountsPath + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(steamBackendBReplayLifetimePipelineCountsPath)!);
            File.WriteAllText(
                temporaryPath,
                JsonSerializer.Serialize(
                    lifetimeSteamBackendBReplayPipelineCounts,
                    new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporaryPath, steamBackendBReplayLifetimePipelineCountsPath, true);
        }

        bool TrySaveSteamBackendBReplayPipelineCount(string gameId, int count)
        {
            lock (steamBackendBReplayCompletionLock)
            {
                int normalizedCount = Math.Max(0, count);
                bool hadPreviousSession =
                    completedSteamBackendBReplayPipelineCounts.TryGetValue(gameId, out var previousSession);
                bool hadPreviousLifetime =
                    lifetimeSteamBackendBReplayPipelineCounts.TryGetValue(gameId, out var previousLifetime);
                try
                {
                    long lifetimeBefore = hadPreviousLifetime ? previousLifetime : 0L;
                    completedSteamBackendBReplayPipelineCounts[gameId] = normalizedCount;
                    lifetimeSteamBackendBReplayPipelineCounts[gameId] =
                        checked(lifetimeBefore + normalizedCount);
                    SaveSteamBackendBReplayPipelineCountsLocked();
                    SaveSteamBackendBReplayLifetimePipelineCountsLocked();
                    return true;
                }
                catch (Exception ex)
                {
                    if (hadPreviousSession)
                        completedSteamBackendBReplayPipelineCounts[gameId] = previousSession;
                    else
                        completedSteamBackendBReplayPipelineCounts.Remove(gameId);
                    if (hadPreviousLifetime)
                        lifetimeSteamBackendBReplayPipelineCounts[gameId] = previousLifetime;
                    else
                        lifetimeSteamBackendBReplayPipelineCounts.Remove(gameId);
                    try { SaveSteamBackendBReplayPipelineCountsLocked(); } catch { }
                    try { SaveSteamBackendBReplayLifetimePipelineCountsLocked(); } catch { }
                    AppLog.Write(
                        $"[fossilize-backend-b-state] Could not persist pipeline totals for {gameId}: {ex.Message}");
                    return false;
                }
            }
        }

        int GetSteamBackendBReplayPipelineCount(string gameId)
        {
            lock (steamBackendBReplayCompletionLock)
                return completedSteamBackendBReplayPipelineCounts.TryGetValue(gameId, out var count)
                    ? count : 0;
        }

        long GetSteamBackendBReplayLifetimePipelineCount(string gameId)
        {
            lock (steamBackendBReplayCompletionLock)
                return lifetimeSteamBackendBReplayPipelineCounts.TryGetValue(gameId, out var count)
                    ? count : 0L;
        }

        Dictionary<string, long> GetSteamBackendBReplayLifetimePipelineCounts()
        {
            lock (steamBackendBReplayCompletionLock)
                return new Dictionary<string, long>(
                    lifetimeSteamBackendBReplayPipelineCounts, StringComparer.Ordinal);
        }

        bool IsSteamBackendBReplayCompleted(string gameId, string fingerprint)
        {
            lock (steamBackendBReplayCompletionLock)
            {
                if (!completedSteamBackendBReplayFingerprints.TryGetValue(gameId, out var savedFingerprint))
                    return false;
                if (string.Equals(savedFingerprint, fingerprint, StringComparison.Ordinal))
                    return true;
                // Archive set changed: invalidate the old Backend B completion only.
                completedSteamBackendBReplayFingerprints.Remove(gameId);
                completedSteamBackendBReplayPipelineCounts.Remove(gameId);
                try { SaveSteamBackendBReplayPipelineCountsLocked(); }
                catch (Exception ex) { AppLog.Write($"[fossilize-backend-b-state] Could not clear stale replay count for {gameId}: {ex.Message}"); }
                try { SaveSteamBackendBReplayCompletionsLocked(); }
                catch (Exception ex) { AppLog.Write($"[fossilize-backend-b-state] Could not persist invalidation for {gameId}: {ex.Message}"); }
                return false;
            }
        }

        bool TryMarkSteamBackendBReplayCompleted(string gameId, string fingerprint)
        {
            lock (steamBackendBReplayCompletionLock)
            {
                bool hadPrevious = completedSteamBackendBReplayFingerprints.TryGetValue(gameId, out var previous);
                completedSteamBackendBReplayFingerprints[gameId] = fingerprint;
                try
                {
                    SaveSteamBackendBReplayCompletionsLocked();
                    return true;
                }
                catch (Exception ex)
                {
                    if (hadPrevious) completedSteamBackendBReplayFingerprints[gameId] = previous!;
                    else completedSteamBackendBReplayFingerprints.Remove(gameId);
                    AppLog.Write($"[fossilize-backend-b-state] Could not persist completion for {gameId}: {ex.Message}");
                    return false;
                }
            }
        }

        string[] GetCompletedSteamBackendBReplayGameIds()
        {
            lock (steamBackendBReplayCompletionLock)
                return completedSteamBackendBReplayFingerprints.Keys.ToArray();
        }


        // backend: "a" = Backend A (isolated SilkyShaders cache);
        //          "b" = Backend B (Steam shadercache);
        //          null = aggregate/legacy event with no backend attribution.
        // The UI keeps separate completion flags per backend; this message must
        // never cause the other backend's state to be marked complete.
        // Load the persisted fossilize-estimates.json so the initial state
        // push can include the last known archive data per game. The card
        // then renders the Vulkan archives row immediately on startup,
        // instead of waiting for the enrichment worker's scan (which for
        // War Thunder's 100 GB install can take 5+ minutes on NTFS).
        Dictionary<string, object> LoadFossilizeEstimatesForState()
        {
            var result = new Dictionary<string, object>(StringComparer.Ordinal);
            string path = Path.Combine(SCSKiller.Linux.Core.AppPaths.DataDir, "fossilize-estimates.json");
            if (!File.Exists(path))
                return result;
            try
            {
                // Deserialize directly to an object tree (Dictionary/List/
                // string/number/bool). Do NOT store JsonElement values from
                // a `using var doc = JsonDocument.Parse(...)` block: the
                // JsonElement references the document's buffer, which the
                // `using` disposes before the state payload is serialized,
                // and JsonSerializer.Serialize throws
                // "Cannot access a disposed object. Object name: 'JsonDocument'."
                var parsed = JsonSerializer.Deserialize<Dictionary<string, object>>(
                    File.ReadAllText(path));
                if (parsed == null)
                    return result;
                foreach (var kv in parsed)
                {
                    if (!string.IsNullOrWhiteSpace(kv.Key) && kv.Value != null)
                        result[kv.Key] = kv.Value;
                }
            }
            catch (Exception ex)
            {
                AppLog.Write($"[fossilize-state] Could not load estimate cache: {ex.Message}");
            }
            return result;
        }

        void SendFossilizeReplayState(GameInfo game, bool completed, string? backend = null)
        {
            int pipelineCount = 0;
            long lifetimePipelineCount = 0;
            if (completed)
            {
                if (backend == "b")
                {
                    pipelineCount = GetSteamBackendBReplayPipelineCount(game.Id);
                    lifetimePipelineCount = GetSteamBackendBReplayLifetimePipelineCount(game.Id);
                }
                else
                {
                    // Default to Backend A for backward compatibility with any
                    // existing caller that omits backend.
                    pipelineCount = GetFossilizeReplayPipelineCount(game.Id);
                    lifetimePipelineCount = GetFossilizeReplayLifetimePipelineCount(game.Id);
                }
            }

            SafeSendWebMessage(JsonSerializer.Serialize(
                new
                {
                    type = "fossilize-replay-state",
                    gameId = game.Id,
                    backend,
                    completed,
                    pipelineCount,
                    lifetimePipelineCount
                },
                new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
        }

        // Automatic Fossilize enrichment is queued only after the initial
        // game state has been sent. One worker processes games sequentially.
        var fossilizeQueueLock = new object();
        // Serialize asynchronous API classification so overlapping state/ACK
        // notifications cannot race while establishing the initial queue order.
        var fossilizeQueueOrderLock = new SemaphoreSlim(1, 1);
        var fossilizeQueue = new Queue<GameInfo>();
        var fossilizeActiveIds = new HashSet<string>(StringComparer.Ordinal);
        var fossilizeLastSent = new Dictionary<string, string>(StringComparer.Ordinal);
        var fossilizeProfileLastSent = new Dictionary<string, (DateTime At, string Fingerprint)>(StringComparer.Ordinal);
        // ACK can arrive while a game is already in the enrichment worker.
        // Keep a separate force marker so startup hydration cannot be suppressed
        // by the active-game guard or an unchanged profile fingerprint.
        var fossilizeForceProfileRefreshIds = new HashSet<string>(StringComparer.Ordinal);
        bool fossilizeWorkerRunning = false;


        void StartFossilizeEnrichment(
            IReadOnlyList<GameInfo> games,
            bool forceProfileRefresh = false)
        {
            if (games.Count == 0)
                return;

            // Record forced ACK requests immediately. API classification happens
            // asynchronously, so an already-active game can still observe the
            // force marker and schedule its follow-up profile pass.
            if (forceProfileRefresh)
            {
                lock (fossilizeQueueLock)
                {
                    foreach (var game in games)
                        fossilizeForceProfileRefreshIds.Add(game.Id);
                }
            }

            _ = Task.Run(async () =>
            {
                await fossilizeQueueOrderLock.WaitAsync();
                try
                {
                    // Priority ordering is disabled. SelectFossilizePriorityOrderAsync
                    // calls ComputeDxApisAsync, which runs DirectXDetector.DetectEnhanced
                    // on each game's exe. On War Thunder's 100 GB NTFS install that
                    // read blocks for minutes beyond the 4 s outer timeout. The state
                    // push already computes dxApis; the enrichment worker does not
                    // need to recompute them. Process games in incoming order.
                    var orderedGames = games;
                    bool startWorker = false;
                    int queuedCount;
                    int activeCount;

                    lock (fossilizeQueueLock)
                    {
                        foreach (var game in orderedGames)
                        {
                            if (!fossilizeActiveIds.Add(game.Id))
                                continue;

                            fossilizeQueue.Enqueue(game);
                        }

                        if (!fossilizeWorkerRunning && fossilizeQueue.Count > 0)
                        {
                            fossilizeWorkerRunning = true;
                            startWorker = true;
                        }

                        queuedCount = fossilizeQueue.Count;
                        activeCount = fossilizeActiveIds.Count;
                    }

                    AppLog.Write(
                        $"[fossilize-diag] Queue updated; incoming={games.Count}; " +
                        $"queued={queuedCount}; active={activeCount}; " +
                        $"workerRunning={fossilizeWorkerRunning}; startWorker={startWorker}");

                    if (startWorker)
                    {
                        AppLog.Write(
                            "[fossilize-diag] Starting enrichment worker");
                        _ = Task.Run(ProcessFossilizeEnrichmentQueueAsync);
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Write(
                        $"[fossilize-diag] Priority ordering failed; preserving incoming order: {ex.Message}");

                    bool startWorker = false;
                    lock (fossilizeQueueLock)
                    {
                        foreach (var game in games)
                        {
                            if (!fossilizeActiveIds.Add(game.Id))
                                continue;

                            fossilizeQueue.Enqueue(game);
                        }

                        if (!fossilizeWorkerRunning && fossilizeQueue.Count > 0)
                        {
                            fossilizeWorkerRunning = true;
                            startWorker = true;
                        }
                    }

                    if (startWorker)
                        _ = Task.Run(ProcessFossilizeEnrichmentQueueAsync);
                }
                finally
                {
                    fossilizeQueueOrderLock.Release();
                }
            });
        }

        async Task ProcessFossilizeEnrichmentQueueAsync()
        {
            while (true)
            {
                GameInfo game;

                lock (fossilizeQueueLock)
                {
                    if (fossilizeQueue.Count == 0)
                    {
                        fossilizeWorkerRunning = false;
                        return;
                    }

                    game = fossilizeQueue.Dequeue();
                }

                AppLog.Write(
                    $"[fossilize-diag] Dequeued {game.Name} ({game.Id})");

                // If another ACK requests a refresh while this item is already
                // active, finally can enqueue one follow-up pass after it finishes.
                bool profileScanStarted = false;

                try
                {
                    bool isRunning = false;

                    try
                    {
                        isRunning = ProtonRunner.IsGameRunning(game);
                    }
                    catch { }

                    AppLog.Write(
                        $"[fossilize-diag] Running check: {game.Name}; isRunning={isRunning}");

                    // A running game may still be writing its pipeline archive.
                    // A later state refresh will queue it again after it exits.
                    if (isRunning)
                    {
                        AppLog.Write(
                            $"[fossilize-diag] SKIPPED running game: {game.Name}");
                        continue;
                    }

                    // Populate the same detailed Fossilize profile used by Check,
                    // without running cache statistics or opening the diagnostic panel.
                    // This deliberately uses the Check scanner's roots, traversal limits,
                    // .foz classification, archive analyser and profile builder; the
                    // lightweight estimate below remains a separate, unchanged path.
                    try
                    {
                        bool forceProfileScan;
                        lock (fossilizeQueueLock)
                        {
                            forceProfileScan = fossilizeForceProfileRefreshIds.Remove(game.Id);
                        }

                        bool shouldScanProfile;
                        lock (fossilizeQueueLock)
                        {
                            shouldScanProfile =
                                forceProfileScan ||
                                !fossilizeProfileLastSent.TryGetValue(game.Id, out var cachedProfile) ||
                                DateTime.UtcNow - cachedProfile.At >= TimeSpan.FromSeconds(30);
                        }

                        if (shouldScanProfile)
                        {
                            profileScanStarted = true;
                            // Tell the UI the scan is in progress. The card shows
                            // a "Scanning Vulkan archives..." line instead of the
                            // stale "No usable pipeline records" entry while the
                            // 1.75 GB archive is read and parsed (60-120 seconds
                            // on NTFS). The diagnostic message that follows the
                            // scan clears the indicator.
                            try
                            {
                                SafeSendWebMessage(JsonSerializer.Serialize(new
                                {
                                    type = "fossilize-scan-start",
                                    gameId = game.Id
                                }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
                            }
                            catch (Exception ex)
                            {
                                AppLog.Write(
                                    $"[fossilize-scan] Could not send scan-start for {game.Name}: {ex.Message}");
                            }
                            if (driverBackend == null)
                                driverBackend = await DriverDetector.DetectActiveBackendAsync();
                            var profileScan = await gameManager.DiagnoseGameCacheAsync(game, driverBackend);
                            // Hoist the nullable profile once so the compiler proves the
                            // null-check covers every member read below.
                            var _fpForDiagnostic = profileScan.WorkloadInventory.FossilizeProfile;
                            var profileJsonOptions = new JsonSerializerOptions
                            {
                                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                            };
                            string profileFingerprint = JsonSerializer.Serialize(new
                            {
                                profile = profileScan.WorkloadInventory.FossilizeProfile,
                                reports = (profileScan.WorkloadInventory.FossilizeReports ?? Array.Empty<FossilizeArchiveReport>()).Select(archive => new
                                {
                                    archive.Available,
                                    archive.ScanLocation
                                }).ToArray(),
                                profileScan.WorkloadInventory.ScanLimitReached
                            }, profileJsonOptions);

                            bool profileChanged;
                            lock (fossilizeQueueLock)
                            {
                                // A forced startup refresh is sent even when the
                                // profile is identical to the last one.
                                bool forceSend = forceProfileScan ||
                                    fossilizeForceProfileRefreshIds.Remove(game.Id);

                                profileChanged =
                                    forceSend ||
                                    !fossilizeProfileLastSent.TryGetValue(game.Id, out var previousProfile) ||
                                    !string.Equals(previousProfile.Fingerprint, profileFingerprint, StringComparison.Ordinal);

                                fossilizeProfileLastSent[game.Id] = (DateTime.UtcNow, profileFingerprint);
                            }

                            if (profileChanged)
                            {
                                SafeSendWebMessage(JsonSerializer.Serialize(new
                                {
                                    type = "game-diagnostic",
                                    gameId = game.Id,
                                    silent = true,
                                    report = new
                                    {
                                        workloadInventory = new
                                        {
                                            // Project the profile to only the fields the UI's
                                            // fossilizeIsReliable computation reads. The full
                                            // FossilizeWorkloadProfile serializes to ~50 MB for a
                                            // 227k-pipeline archive; the WebView's JSON.parse blocks
                                            // for 30+ seconds on that, freezing the card until the
                                            // parse finishes. Projection drops it to ~2 KB and the
                                            // card populates in the same tick as the message.
                                            fossilizeProfile = _fpForDiagnostic == null ? null : new
                                            {
                                                archiveCount = _fpForDiagnostic.ArchiveCount,
                                                availableArchiveCount = _fpForDiagnostic.AvailableArchiveCount,
                                                unavailableArchiveCount = _fpForDiagnostic.UnavailableArchiveCount,
                                                duplicateEntriesObserved = _fpForDiagnostic.DuplicateEntriesObserved,
                                                evidence = new
                                                {
                                                    archiveAnalysisComplete = _fpForDiagnostic.Evidence.ArchiveAnalysisComplete,
                                                    archiveIntegrityClean = _fpForDiagnostic.Evidence.ArchiveIntegrityClean,
                                                    jsonCoverageComplete = _fpForDiagnostic.Evidence.JsonCoverageComplete,
                                                    scanLimitReached = _fpForDiagnostic.Evidence.ScanLimitReached,
                                                    checksumMismatches = _fpForDiagnostic.Evidence.ChecksumMismatches,
                                                    deflateInvalid = _fpForDiagnostic.Evidence.DeflateInvalid,
                                                    uncompressedSizeMismatches = _fpForDiagnostic.Evidence.UncompressedSizeMismatches,
                                                    truncatedArchives = _fpForDiagnostic.Evidence.TruncatedArchives,
                                                    malformedArchives = _fpForDiagnostic.Evidence.MalformedArchives,
                                                },
                                                pipelines = new
                                                {
                                                    totalRecords = _fpForDiagnostic.Pipelines?.TotalRecords,
                                                    withUnresolvedDependencies = _fpForDiagnostic.Pipelines.WithUnresolvedDependencies,
                                                },
                                                dependencies = new
                                                {
                                                    pipelineUnresolvedReferences = _fpForDiagnostic.Dependencies.PipelineUnresolvedReferences,
                                                },
                                            },
                                            fossilizeReports = (profileScan.WorkloadInventory.FossilizeReports ?? Array.Empty<FossilizeArchiveReport>()).Select(archive => new
                                            {
                                                available = archive.Available,
                                                scanLocation = archive.ScanLocation
                                            }).ToArray()
                                        }
                                    }
                                }, profileJsonOptions));
                            }

                            AppLog.Write(
                                $"[fossilize-profile] {game.Name}: reports={profileScan.WorkloadInventory.FossilizeReports.Count}; " +
                                $"pipelines={profileScan.WorkloadInventory.FossilizeProfile?.Pipelines?.TotalRecords ?? 0}; " +
                                $"scanLimitReached={profileScan.WorkloadInventory.ScanLimitReached}; changed={profileChanged}");
                        }
                    }
                    catch (Exception profileEx)
                    {
                        AppLog.Write(
                            $"[fossilize-profile] Detailed profile scan failed for {game.Name}: {profileEx.Message}");
                    }

                    AppLog.Write(
                        $"[fossilize-diag] Estimate probe starting: {game.Name}");

                    // Steam writes steamapp_pipeline_cache.foz right after a game
                    // exits. A probe that lands during that write sees the file
                    // change, marks probeComplete=false, and produces no accepted
                    // fingerprint — which is why cards show no Vulkan data and the
                    // auto-fossilize gate never fires. Retry while the probe says
                    // an archive is present but has not settled.
                    //
                    // Bounded: 3 attempts x 3 s (9 s worst case). Only fires when
                    // ArchiveFound=true; a game with no archives is not retried.
                    // Acceptance rules are unchanged — this only gives Steam time
                    // to finish writing.
                    FossilizeEstimateProbeResult result = null!;
                    for (int _probeAttempt = 1; _probeAttempt <= 3; _probeAttempt++)
                    {
                        // Attempt 1 uses the cache (fast path). Attempts 2 and
                        // 3 force a fresh probe, because the cached result for
                        // a rejected archive is the same rejection every time;
                        // re-reading it three times cannot produce a different
                        // outcome. This is the fix for "the retry runs but does
                        // not change the outcome".
                        result = await gameManager.GetFossilizeEstimateAsync(
                            game,
                            forceRefresh: _probeAttempt > 1);

                        bool _hasAcceptedArchive =
                            result.Archives?.Any(a => a.Available && a.Accepted) ?? false;
                        bool _needRetry = result.ArchiveFound && (!result.ProbeComplete || !_hasAcceptedArchive);

                        if (!_needRetry)
                            break;

                        if (_probeAttempt < 3)
                        {
                            AppLog.Write(
                                $"[fossilize-diag] Probe incomplete for {game.Name}: {result.Note}; " +
                                $"retrying in 3s (attempt {_probeAttempt}/3)");
                            await Task.Delay(TimeSpan.FromSeconds(3));
                        }
                    }

                    AppLog.Write(
                        $"[fossilize-diag] Estimate returned: {game.Name}; " +
                        $"archiveFound={result.ArchiveFound}; accepted={result.Accepted}; " +
                        $"probeComplete={result.ProbeComplete}; records={result.PipelineRecords}; " +
                        $"archives={result.ArchiveCount}");

                    string? acceptedArchiveFingerprint = GetAcceptedFossilizeFingerprint(result);
                    // Two independent completion flags: Backend A and Backend B warm
                    // different destinations. The UI must be told both; it must never
                    // infer one from the other. Aggregate display is the UI's job.
                    bool replayCompletedBackendA = acceptedArchiveFingerprint != null
                        && IsFossilizeReplayCompleted(game.Id, acceptedArchiveFingerprint);
                    bool replayCompletedBackendB = acceptedArchiveFingerprint != null
                        && IsSteamBackendBReplayCompleted(game.Id, acceptedArchiveFingerprint);

                    string archiveFingerprint = string.Join(
                        ";",
                        result.Archives?.Select(archive =>
                            $"{archive.ArchivePath}|{archive.FileLength}|{archive.LastWriteUtc.Ticks}")
                        ?? Enumerable.Empty<string>());

                    string fingerprint =
                        $"{result.ArchiveFound}|{result.Accepted}|" +
                        $"{result.PipelineRecords}|{result.ArchiveCount}|" +
                        $"{result.ScanLocation}|{archiveFingerprint}|{result.Note}";

                    bool changed;

                    lock (fossilizeQueueLock)
                    {
                        changed =
                            !fossilizeLastSent.TryGetValue(game.Id, out var previous) ||
                            !string.Equals(previous, fingerprint, StringComparison.Ordinal);

                        if (changed)
                            fossilizeLastSent[game.Id] = fingerprint;
                    }

                    AppLog.Write(
                        $"[fossilize-diag] Fingerprint: {game.Name}; changed={changed}");

                    if (changed)
                    {
                        var jsonOptions = new JsonSerializerOptions
                        {
                            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                        };

                        SafeSendWebMessage(JsonSerializer.Serialize(
                            new
                            {
                                type = "fossilize-estimate",
                                gameId = game.Id,
                                result,
                                replayCompletedBackendA,
                                replayCompletedBackendB,
                                backendBApplicable = IsSteamBackendBApplicable(game),
                                replayPipelineCountBackendA = replayCompletedBackendA
                                    ? GetFossilizeReplayPipelineCount(game.Id)
                                    : 0,
                                replayPipelineCountBackendB = replayCompletedBackendB
                                    ? GetSteamBackendBReplayPipelineCount(game.Id)
                                    : 0
                            },
                            jsonOptions));

                        AppLog.Write(
                            $"[fossilize-diag] Estimate message sent to SafeSendWebMessage: {game.Name}");

                        AppLog.Write(
                            $"[fossilize-auto] {game.Name}: " +
                            (result.Accepted
                                ? $"{result.PipelineRecords:N0} validated pipeline records"
                                : result.Note));

                        if (result.Archives is { } archives)
                        {
                            foreach (var archive in archives)
                            {
                                AppLog.Write(
                                    $"[fossilize-auto-archive] {game.Name}: " +
                                    $"accepted={archive.Accepted}; " +
                                    $"available={archive.Available}; " +
                                    $"pipelines={archive.PipelineRecords:N0}; " +
                                    $"bytes={archive.FileLength:N0}; " +
                                    $"location={archive.ScanLocation}; " +
                                    $"path={archive.ArchivePath}; " +
                                    $"note={archive.Note}");
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Write(
                        $"[fossilize-diag] EXCEPTION for {game.Name}: {ex}");
                    AppLog.Write(
                        $"[fossilize-auto] {game.Name}: {ex.Message}");
                }
                finally
                {
                    lock (fossilizeQueueLock)
                    {
                        fossilizeActiveIds.Remove(game.Id);

                        // If a forced ACK arrived after this item's force marker
                        // was consumed, schedule one follow-up pass. A game skipped
                        // because it is running keeps its marker for a later refresh.
                        if (profileScanStarted &&
                            fossilizeForceProfileRefreshIds.Contains(game.Id) &&
                            fossilizeActiveIds.Add(game.Id))
                        {
                            fossilizeQueue.Enqueue(game);
                        }
                    }
                }
            }
        }

        void SendRecordingUpdate(GameInfo game, RecordingSnapshot snapshot, bool isRecording)
        {
            lock (recordingSnapshots)
            {
                recordingSnapshots[game.Id] = (snapshot, isRecording);
            }

            var message = new
            {
                type = "recording",
                gameId = game.Id,
                isRecording,
                uniquePipelines = snapshot.UniquePipelines,
                newCreationEvents = snapshot.NewCreationEvents,
                knownCreationEvents = snapshot.KnownCreationEvents,
                databaseBytes = snapshot.DatabaseBytes,
                csvBytes = snapshot.CsvBytes
            };

            SafeSendWebMessage(JsonSerializer.Serialize(
                message,
                new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
        }
        // Phase 2: read-only recorder status. Emitted independently from recording activity
        // so 'Recorder not installed' is never confused with 'waiting for activity'.
        void SendRecorderStatus(GameInfo game, RecorderStatus status)
        {
            SafeSendWebMessage(JsonSerializer.Serialize(
                new
                {
                    type = "recorder-status",
                    gameId = game.Id,
                    antiCheatDetected = status.AntiCheatDetected,
                    antiCheatName = status.AntiCheatName,
                    isInstalled = status.IsInstalled
                },
                new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
        }

        void SendRecordingMetricsUpdate(GameInfo game, RecordingSnapshot snapshot)
        {
            var message = new
            {
                type = "recording",
                gameId = game.Id,
                isRecording = (bool?)null,
                uniquePipelines = snapshot.UniquePipelines,
                newCreationEvents = snapshot.NewCreationEvents,
                knownCreationEvents = snapshot.KnownCreationEvents,
                databaseBytes = snapshot.DatabaseBytes,
                csvBytes = snapshot.CsvBytes
            };

            SafeSendWebMessage(JsonSerializer.Serialize(
                message,
                new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
        }
        async Task SendCurrentStateAsync(bool waitIfBusy = false)
        {
            // B: scanLock serialises the scan/build; stateLock protects only the
            // send. Before this split, stateLock was held across the whole method,
            // so a slow scan (War Thunder's 1.75 GB archive on NTFS, 60-120 s)
            // blocked every other state push and the send was serialised with
            // the scan. Now two concurrent callers can scan without waiting on
            // each other's send, and the send is a short, separately-locked step.
            if (waitIfBusy)
            {
                await scanLock.WaitAsync();
            }
            else if (!await scanLock.WaitAsync(0))
            {
                return;
            }

            string payload = "{}";
            IReadOnlyList<GameInfo> gamesSnapshot = Array.Empty<GameInfo>();
            try
            {
                var settings = SCSKiller.Linux.Core.SettingsManager.Load();
                gpuInventory ??= await GpuInventoryDetector.DetectAsync();

                if (driverBackend == null)
                {
                    try
                    {
                        driverBackend = await DriverDetector.DetectActiveBackendAsync(
                            settings.SelectedGpuPciId);
                        gpuSelectionError = null;
                    }
                    catch (InvalidOperationException ex)
                    {
                        gpuSelectionError = ex.Message;
                    }
                    // silky-patch: log driver detection result once
                    if (!driverDetectionLogged)
                    {
                        driverDetectionLogged = true;
                        try
                        {
                            var _di = driverBackend == null ? null : await driverBackend.GetDriverInfoAsync();
                            AppLog.WriteDriverInfo(_di, gpuSelectionError);
                        }
                        catch (Exception _dex) { AppLog.WriteDriverInfo(null, gpuSelectionError ?? _dex.Message); }
                    }
                }

                DriverInfo? driver = null;
                IReadOnlyList<GameInfo> games = Array.Empty<GameInfo>();
                if (driverBackend != null)
                {
                    driver = await driverBackend.GetDriverInfoAsync();
                    IReadOnlyList<GameInfo> _scanResult;
                    if (!TryGetCachedScan(out _scanResult))
                    {
                        _scanResult = await gameManager.ScanAllGamesAsync(driverBackend);
                        SetCachedScan(_scanResult);
                    }
                    games = _scanResult;
                    lastKnownGames = games;
                }

                var vkd3dCaps = await Vkd3dCapabilityProbe.ProbeAsync();

                // Compute DX API detection in parallel with a 500 ms per-exe cap.
                var dxApis = await ComputeDxApisAsync(games);

                // Per-game artwork availability (Heroic only). Cheap: cache map lookup,
                // no file reads. The UI requests each visible image lazily via get-artwork.
                var artworkAvailability = new Dictionary<string, bool>(StringComparer.Ordinal);
                foreach (var g in games)
                {
                    if (g.Source == GameSource.Heroic)
                    {
                        try { artworkAvailability[g.Id] = SCSKiller.Linux.Core.Games.HeroicArtworkLocator.HasArtwork(g.RawId); }
                        catch { artworkAvailability[g.Id] = false; }
                    }
                    else if (g.Source == GameSource.Lutris || g.Source == GameSource.Steam)
                    {
                        // Lutris and Steam art resolution lives in each source's DiagnoseAsync().
                        // BannerPath is null when no file was found on disk across all known
                        // locations (DataDir coverart/banners, XDG/Flatpak cache, Steam librarycache).
                        artworkAvailability[g.Id] = !string.IsNullOrEmpty(g.BannerPath);
                    }
                }

                // anti-cheat card: per-game anti-cheat identity, populated at scan time
                // the same way dxApis is. Read-only detection (RecorderManager.DetectAntiCheat
                // returns None on failure, so this is never used as a safety proof — only
                // as a warning flag and to hide meaningless 'Recorded Pipelines: 0' rows.
                var antiCheatByGameId = new Dictionary<string, string?>(StringComparer.Ordinal);
                foreach (var g in games)
                {
                    try
                    {
                        var ac = RecorderManager.DetectAntiCheat(g);
                        antiCheatByGameId[g.Id] = ac != SCSKiller.Core.AntiCheat.None ? ac.ToString() : null;
                    }
                    catch { antiCheatByGameId[g.Id] = null; }
                }

                var communityImportsMap = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var g in games)
                {
                    try
                    {
                        var (c, at) = CommunityRecordingManager.ReadImports(g.Id);
                        if (c > 0)
                            communityImportsMap[g.Id] = new { count = c, lastAtUtc = at?.ToString("o") };
                    }
                    catch { }
                }

                payload = JsonSerializer.Serialize(new
                {
                    type = "state",
                    driver,
                    games,
                    settings,
                    gpus = gpuInventory,
                    gpuSelectionError
                ,
                    vkd3dCapabilities = vkd3dCaps, dxApis,
                    artworkAvailability,
                    antiCheatByGameId,
                    communityImports = communityImportsMap,
                    // Backend-specific completion state. Do NOT send a single
                    // "fossilizeReplayCompletedGames" union: the UI needs to know
                    // which backend completed which game so it can keep the per-
                    // backend buttons and statuses accurate.
                    fossilizeReplayCompletedGamesBackendA = GetCompletedFossilizeReplayGameIds(),
                    fossilizeReplayCompletedGamesBackendB = GetCompletedSteamBackendBReplayGameIds(),
                    fossilizeReplayPipelineCountsBackendA = GetCompletedFossilizeReplayGameIds()
                        .ToDictionary(id => id, GetFossilizeReplayPipelineCount, StringComparer.Ordinal),
                    fossilizeReplayPipelineCountsBackendB = GetCompletedSteamBackendBReplayGameIds()
                        .ToDictionary(id => id, GetSteamBackendBReplayPipelineCount, StringComparer.Ordinal),
                    fossilizeReplayLifetimePipelineCountsBackendA = GetFossilizeReplayLifetimePipelineCounts(),
                    fossilizeReplayLifetimePipelineCountsBackendB = GetSteamBackendBReplayLifetimePipelineCounts(),
                    // Last known per-game estimates, loaded from
                    // fossilize-estimates.json. The UI writes these into
                    // window._fossilizePipelineProfiles on the first state
                    // push so the card shows the archives row before the
                    // enrichment worker's (slow) scan completes.
                    fossilizeEstimates = LoadFossilizeEstimatesForState()
                }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });

                gamesSnapshot = games;
            }
            catch (Exception ex)
            {
                AppLog.Write($"Error preparing state dispatch: {ex.Message}");
            }
            finally
            {
                scanLock.Release();
            }

            await stateLock.WaitAsync();
            try
            {
                SafeSendWebMessage(payload);

                // Never await Fossilize analysis here: the initial game cards
                // are already visible before the background queue starts.
                // Do not dispatch enrichment messages before the WebView
                // acknowledges that it has received and processed its state.
                if (clientAcknowledged)
                    StartFossilizeEnrichment(gamesSnapshot);
            }
            finally
            {
                stateLock.Release();
            }
        }

        async Task<bool> RunGameCompilationAsync(GameInfo game, CancellationToken ct = default, bool notifyOnComplete = true, bool automatic = false)
        {
            // native Linux routing: a native Vulkan game has no D3D12 pipeline for the
            // ShaderCompilerCoordinator planner to build, so routing it through
            // CompileGameShadersAsync produces an 'Unsupported game archive' failure
            // even after the fossilize stage succeeds. Send it to the Vulkan-only replay
            // path instead, which is the same thing the ▶ Replay Vulkan button does.
            // A native OpenGL game has neither a D3D12 plan nor a .foz archive: the
            // honest outcome is a no-op with a clear message, not a planner failure.
            if (game.Platform == GamePlatform.NativeLinux)
            {
                if (game.GraphicsApi == GraphicsApi.Vulkan)
                {
                    AppLog.Write($"[compile-route] {game.Name}: native Vulkan -> Steam Fossilize replay when eligible (automatic={automatic})");
                    return await RunPrepareVulkanAsync(game, automatic, ct);
                }
                if (game.GraphicsApi == GraphicsApi.OpenGL)
                {
                    AppLog.Write($"[compile-route] {game.Name}: native OpenGL, no shader-cache path");
                    string message = $"{game.Name} is a native OpenGL game. SilkyShaders has no pre-compilation path for it: Mesa builds the GLSL cache on first launch. Launch the game once and it will compile its own shaders.";
                    SafeSendWebMessage(JsonSerializer.Serialize(new
                    {
                        type = "progress",
                        gameId = game.Id,
                        gameName = game.Name,
                        processedShaders = 0,
                        totalShaders = 0,
                        percentage = 0,
                        currentAction = message,
                        isComplete = true,
                        failed = true,
                        errorMessage = message
                    }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
                    if (notifyOnComplete)
                        TryShowNotification($"{game.Name} — nothing to compile", "Native OpenGL games build their shader cache on first launch.", "low");
                    return false;
                }
                // Native platform but graphics API not detected: try the fossilize path
                // anyway (it will find nothing and return false cleanly, no planner noise).
                AppLog.Write($"[compile-route] {game.Name}: native (API Unknown) -> Steam Fossilize replay when eligible (automatic={automatic})");
                return await RunPrepareVulkanAsync(game, automatic, ct);
            }
            if (!await compileLock.WaitAsync(0, ct))
                return false;

            bool _compileSucceeded = false;
            try
            {
                if (driverBackend == null)
                    driverBackend = await DriverDetector.DetectActiveBackendAsync(ct);

                // Gracefully uninstall the recorder before compile if present and safe.
                // Uninstall imports any pending shaderless.db inbox into recording.db
                // and removes the custom d3d12.dll from the game folder. This prevents
                // the recorder DLL from interfering with the warmer's DLL staging
                // (the reported "Smoothen + recording on = Action Needed" failure).
                // Skipped when game is running - the compile guard will handle that case.
                AppLog.Write($"[compile-entry] {game.Name} recorderInstalled={game.RecorderInstalled}");
                bool _wasRecordingBeforeCompile = game.RecorderInstalled;
                if (game.RecorderInstalled)
                {
                    bool _recUninstallRunning = false;
                    try { _recUninstallRunning = ProtonRunner.IsGameRunning(game); } catch { }
                    if (!_recUninstallRunning)
                    {
                        try
                        {
                            AppLog.Write($"[compile] gracefully uninstalling recorder on {game.Name} before compile");
                            var _gameForUninstall = game;
                            await Task.Run(() => RecorderManager.Uninstall(_gameForUninstall));
                            game = game with { RecorderInstalled = false };
                        }
                        catch (Exception ex)
                        {
                            AppLog.Write($"[compile] recorder uninstall failed: {ex.Message} (continuing)");
                        }
                    }
                    else
                    {
                        AppLog.Write($"[compile] recorder on {game.Name} but game is running - leaving installed");
                    }
                }

                var coordinator = new ShaderCompilerCoordinator(gameManager, driverBackend);
                CompilationProgress? lastProgress = null;
                long _lastProgressSentAt = 0;
                const int _progressThrottleMs = 100;
                await foreach (var progress in coordinator.CompileGameShadersAsync(game, ct))
                {
                    lastProgress = progress;
                    // Throttle UI updates to ~10/s. The warmer emits progress far faster
                    // than WebKit can repaint; flooding SendWebMessage serialises the GTK
                    // main loop and delays the final "Done" message. Boundary events
                    // (IsComplete/Failed) are always forwarded so the UI never misses them.
                    bool _isProgressBoundary = progress.IsComplete || progress.Failed
                        || progress.Fossilize?.Stage is "complete" or "failed";
                    long _progressNow = Environment.TickCount64;
                    if (!_isProgressBoundary && _progressNow - _lastProgressSentAt < _progressThrottleMs)
                        continue;
                    _lastProgressSentAt = _progressNow;
                    var pJson = SerializeCompilationProgress(progress);
                    SafeSendWebMessage(pJson);
                }

                if (notifyOnComplete && lastProgress is { IsComplete: true })
                {
                    string actionText = lastProgress.CurrentAction ?? "";
                    bool isNoOp = actionText.Contains("0 new pipelines", StringComparison.OrdinalIgnoreCase);
                    string notifTitle = lastProgress.Failed
                        ? $"{game.Name} — compile failed"
                        : isNoOp ? $"{game.Name} — nothing new to compile"
                                 : $"{game.Name} ready";
                    string notifBody = isNoOp
                        ? "This session's pipelines were already in the cache."
                        : actionText;
                    if (notifBody.Length > 220) notifBody = notifBody[..217] + "…";
                    TryShowNotification(notifTitle, notifBody, lastProgress.Failed ? "normal" : "low");
                }

                // Re-enable the recorder if it was on before the compile, OR if AutoRecordAllGames
                // is on and the game is not opted out. The graceful uninstall above removed the
                // recorder so the warmer could stage DLLs cleanly; this restores state so users
                // don't lose recording after clicking Smoothen.
                try
                {
                    bool _shouldReinstall = false;
                    try
                    {
                        var _settings = SCSKiller.Linux.Core.SettingsManager.Load();
                        bool _isOptedOut = _settings.IsAutoRecordDisabledForGame(game.Id);
                        if (!_isOptedOut)
                        {
                            if (_wasRecordingBeforeCompile || _settings.AutoRecordAllGames)
                                _shouldReinstall = true;
                        }
                    }
                    catch { }
                    AppLog.Write($"[compile-reinstall-check] shouldReinstall={_shouldReinstall} wasRec={_wasRecordingBeforeCompile} currentRecInstalled={game.RecorderInstalled}");
                    if (_shouldReinstall && !game.RecorderInstalled)
                    {
                        bool _stillRunning = false;
                        try { _stillRunning = ProtonRunner.IsGameRunning(game); } catch { }
                        if (!_stillRunning)
                        {
                            var _gameForReinstall = game;
                            if (await Task.Run(() => RecorderManager.TryAutoInstall(_gameForReinstall)))
                            {
                                game = game with { RecorderInstalled = true };
                                AppLog.Write($"[compile] re-enabled recorder on {game.Name} after compile");
                            }
                            else
                            {
                                AppLog.Write($"[compile] could not re-enable recorder on {game.Name} after compile");
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Write($"[compile] recorder re-enable failed: {ex.Message}");
                }

                // Refresh database metrics after the compiler has imported the recording inbox.
                // Keep the final CSV/event figures because recorder uninstall may have deleted the CSV.
                (RecordingSnapshot Snapshot, bool IsRecording) previousRecording;
                bool hasPreviousRecording;
                lock (recordingSnapshots)
                {
                    hasPreviousRecording = recordingSnapshots.TryGetValue(game.Id, out previousRecording);
                }

                if (hasPreviousRecording && !previousRecording.IsRecording)
                {
                    var refreshed = RecorderManager.GetRecordingSnapshot(game);
                    var merged = refreshed with
                    {
                        NewCreationEvents = previousRecording.Snapshot.NewCreationEvents,
                        KnownCreationEvents = previousRecording.Snapshot.KnownCreationEvents,
                        CsvBytes = previousRecording.Snapshot.CsvBytes
                    };

                    SendRecordingMetricsUpdate(game, merged);
                }

                _compileSucceeded = true;
            }
            finally
            {
                compileLock.Release();
            }

            // Release the compile lock BEFORE the post-compile state push so other
            // compile clicks aren't silently refused while the state refresh rescans.
            // SendCurrentStateAsync has its own stateLock and does not need compileLock.
            InvalidateScanCache();
            await SendCurrentStateAsync(waitIfBusy: true);
            AppLog.Write($"[compile-exit] {game.Name} recorderInstalled={game.RecorderInstalled}");
            return _compileSucceeded;
        }

        // Serializes a progress record for the UI. ProgressKind and Fossilize are forwarded so the
        // existing Vulkan replay UI receives them; standaloneReplay marks the Vulkan-only action so the
        // UI does not count it against a D3D batch.
        string SerializeCompilationProgress(CompilationProgress progress, bool standaloneReplay = false, string? backend = null)
        {
            var pObj = new
            {
                type = "progress",
                gameId = progress.GameId,
                gameName = progress.GameName,
                processedShaders = progress.ProcessedShaders,
                totalShaders = progress.TotalShaders,
                percentage = progress.Percentage,
                currentAction = progress.CurrentAction,
                isComplete = progress.IsComplete,
                failed = progress.Failed,
                errorMessage = progress.ErrorMessage,
                failedShaders = progress.FailedShaders,
                cacheVerified = progress.CacheVerified,
                progressKind = progress.ProgressKind,
                fossilize = progress.Fossilize,
                standaloneReplay,
                backend
            };
            return JsonSerializer.Serialize(pObj, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        }

        // Auto replay runs at most once per distinct accepted-archive set per game (per app session): a stuck set is
        // not retried after every exit, and a flapping running-state cannot chain replays.
        var autoReplayGate = new object();
        var autoReplayLastFingerprint = new Dictionary<string, string>(StringComparer.Ordinal);

        // Steam-integrated Fossilize replay. Backend B is selected by discovered Steam data,
        // the installed library, and live GPU compatibility—not by a game or bucket ID.
        // A null result means Backend B is not applicable and the caller should use Backend A.
        // False means Backend B was applicable but could not safely complete; do not retry via A.
        bool IsSteamBackendBApplicable(GameInfo game)
        {
            if (game.Source != GameSource.Steam)
                return false;
            try
            {
                var inventory = new SteamFossilizeDiscoveryService().Discover(game);
                if (!inventory.Eligible || inventory.Libraries.Count == 0)
                    return false;

                string? installLibraryRoot = null;
                if (!string.IsNullOrWhiteSpace(game.InstallPath))
                {
                    string full = Path.GetFullPath(game.InstallPath).TrimEnd(Path.DirectorySeparatorChar);
                    string marker = Path.DirectorySeparatorChar + "steamapps" + Path.DirectorySeparatorChar + "common";
                    int index = full.IndexOf(marker, StringComparison.Ordinal);
                    if (index > 0)
                        installLibraryRoot = full[..index];
                }

                SteamFossilizeLibraryCacheInfo? selectedLibrary = null;
                if (installLibraryRoot != null)
                {
                    string canonInstall;
                    try { canonInstall = SCSKiller.Linux.Core.AppPaths.GetCanonicalPath(installLibraryRoot); }
                    catch { canonInstall = Path.GetFullPath(installLibraryRoot); }

                    var matches = inventory.Libraries
                        .Where(library =>
                        {
                            string canonLib;
                            try { canonLib = SCSKiller.Linux.Core.AppPaths.GetCanonicalPath(library.LibraryPath); }
                            catch { canonLib = Path.GetFullPath(library.LibraryPath); }
                            return string.Equals(canonLib, canonInstall, StringComparison.Ordinal);
                        })
                        .ToArray();

                    if (matches.Length != 1)
                        return false;
                    selectedLibrary = matches[0];
                }
                else if (inventory.Libraries.Count == 1)
                {
                    selectedLibrary = inventory.Libraries[0];
                }
                else
                {
                    return false;
                }

                var selectedInventory = inventory with { Libraries = new[] { selectedLibrary! } };
                var plan = new SteamFossilizeReplayPlanner().BuildPlan(selectedInventory);
                return plan.Eligible && plan.Buckets.Count > 0;
            }
            catch
            {
                return false;
            }
        }

        async Task<bool?> RunSteamFossilizeBackendBAsync(
            GameInfo game,
            bool automatic = false,
            CancellationToken ct = default)
        {
            if (game.Source != GameSource.Steam)
                return null;

            // Backend B progress. The executor's outputLine callback fires for
            // every line fossilize_replay prints. The card's progress bar reads
            // p.fossilize.* when progressKind is fossilize-only; without a
            // fossilize sub-object the bar stays at 0 and looks stuck. We parse
            // the executor's "Compile graphics N/M" / "Compile compute N/M" /
            // "Compile ray tracing N/M" lines to compute a percentage, and we
            // pass every line through as the message so the card shows live
            // activity, not a frozen placeholder.
            long _bGraphicsDone = 0, _bGraphicsTotal = 0;
            long _bComputeDone = 0, _bComputeTotal = 0;
            long _bRtDone = 0, _bRtTotal = 0;
            // silky-patch: totals for the one-line Fossilize B summary
            long _bGraphicsCached = 0, _bComputeCached = 0, _bRtCached = 0;
            long _bGraphicsSkipped = 0, _bComputeSkipped = 0, _bRtSkipped = 0;
            long _bGraphicsFailed = 0, _bComputeFailed = 0, _bRtFailed = 0;
            long _bCleanCrashes = 0, _bDirtyCrashes = 0;
            long _bModulesFailed = 0, _bModulesMissing = 0;

            void SendSteamReplayProgress(
                string message,
                bool complete = false,
                bool failed = false,
                string? error = null)
            {
                long _done = _bGraphicsDone + _bComputeDone + _bRtDone;
                long _total = _bGraphicsTotal + _bComputeTotal + _bRtTotal;
                // At completion, always report 100%. The executor's
                // "processed" counters (_done / _total) count every scanned
                // pipeline; most are cached or skipped, so the ratio at
                // completion is near 0% (War Thunder: 496 / 213405 = 0.2%).
                // The card is done — show it as done.
                double _pct = complete && !failed
                    ? 100.0
                    : (_total > 0
                        ? Math.Min(100.0, Math.Round((double)_done / _total * 100.0, 1))
                        : 0.0);
                string _stage = failed ? "failed"
                    : (complete ? "complete"
                    : (_total > 0 ? "compiling" : "starting"));
                SafeSendWebMessage(JsonSerializer.Serialize(new
                {
                    type = "progress",
                    gameId = game.Id,
                    gameName = game.Name,
                    backend = "b",
                    processedShaders = _done,
                    totalShaders = _total,
                    percentage = _pct,
                    currentAction = message,
                    isComplete = complete,
                    failed,
                    errorMessage = error,
                    progressKind = "fossilize-only",
                    standaloneReplay = true,
                    fossilize = new
                    {
                        stage = _stage,
                        message,
                        percentage = _pct,
                        // Explicit truth values: true on success, false on
                        // failure, null while running. The prior
                        // (failed ? false : null) never reported true, so
                        // callers that gate on success===true missed the
                        // completion. The card's status label reads
                        // p.isComplete && !p.failed, so it worked regardless,
                        // but the message's own success field should be
                        // truthful for any consumer that reads it.
                        success = failed ? false : (complete ? true : (bool?)null),
                        compiledGraphics = _bGraphicsDone,
                        compiledCompute = _bComputeDone,
                        compiledRayTracing = _bRtDone,
                        skippedGraphics = 0L,
                        skippedCompute = 0L,
                        skippedRayTracing = 0L,
                        validationFailures = 0L,
                        missingModules = 0L,
                        error = error
                    }
                },
                new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
            }

            // Parse fossilize_replay counter lines. The binary prints one of:
            //   Compile graphics N/M
            //   Compile compute N/M
            //   Compile ray tracing N/M
            // and, at completion, "Overall N/M pipelines compiled".
            // Parsing is defensive: any unrecognized line is a no-op.
            void AbsorbExecutorLine(string line)
            {
                if (string.IsNullOrEmpty(line)) return;
                try
                {
                    // Compile graphics N / M, skipped S, cached C
                    var m = System.Text.RegularExpressions.Regex.Match(
                        line,
                        @"Compile\s+graphics\s+(\d+)\s*/\s*(\d+)(?:,\s*skipped\s+(\d+))?(?:,\s*cached\s+(\d+))?",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        _bGraphicsDone = long.Parse(m.Groups[1].Value);
                        _bGraphicsTotal = long.Parse(m.Groups[2].Value);
                        if (m.Groups[3].Success) _bGraphicsSkipped = long.Parse(m.Groups[3].Value);
                        if (m.Groups[4].Success) _bGraphicsCached = long.Parse(m.Groups[4].Value);
                        return;
                    }
                    m = System.Text.RegularExpressions.Regex.Match(
                        line,
                        @"Compile\s+compute\s+(\d+)\s*/\s*(\d+)(?:,\s*skipped\s+(\d+))?(?:,\s*cached\s+(\d+))?",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        _bComputeDone = long.Parse(m.Groups[1].Value);
                        _bComputeTotal = long.Parse(m.Groups[2].Value);
                        if (m.Groups[3].Success) _bComputeSkipped = long.Parse(m.Groups[3].Value);
                        if (m.Groups[4].Success) _bComputeCached = long.Parse(m.Groups[4].Value);
                        return;
                    }
                    m = System.Text.RegularExpressions.Regex.Match(
                        line,
                        @"Compile\s+ray\s*tracing\s+(\d+)\s*/\s*(\d+)(?:,\s*skipped\s+(\d+))?(?:,\s*cached\s+(\d+))?",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        _bRtDone = long.Parse(m.Groups[1].Value);
                        _bRtTotal = long.Parse(m.Groups[2].Value);
                        if (m.Groups[3].Success) _bRtSkipped = long.Parse(m.Groups[3].Value);
                        if (m.Groups[4].Success) _bRtCached = long.Parse(m.Groups[4].Value);
                        return;
                    }
                    // Parsed graphics N / M, failed F, cached C
                    m = System.Text.RegularExpressions.Regex.Match(
                        line,
                        @"Parsed\s+graphics\s+(\d+)\s*/\s*(\d+),\s*failed\s+(\d+),\s*cached\s+(\d+)",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        _bGraphicsFailed = long.Parse(m.Groups[3].Value);
                        _bGraphicsCached = long.Parse(m.Groups[4].Value);
                        return;
                    }
                    m = System.Text.RegularExpressions.Regex.Match(
                        line,
                        @"Parsed\s+compute\s+(\d+)\s*/\s*(\d+),\s*failed\s+(\d+),\s*cached\s+(\d+)",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        _bComputeFailed = long.Parse(m.Groups[3].Value);
                        _bComputeCached = long.Parse(m.Groups[4].Value);
                        return;
                    }
                    m = System.Text.RegularExpressions.Regex.Match(
                        line,
                        @"Parsed\s+ray\s*tracing\s+(\d+)\s*/\s*(\d+),\s*failed\s+(\d+),\s*cached\s+(\d+)",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        _bRtFailed = long.Parse(m.Groups[3].Value);
                        _bRtCached = long.Parse(m.Groups[4].Value);
                        return;
                    }
                    // Decompress modules N / M, skipped S, failed validation F, missing X
                    m = System.Text.RegularExpressions.Regex.Match(
                        line,
                        @"Decompress\s+modules\s+(\d+)\s*/\s*(\d+),\s*skipped\s+(\d+),\s*failed\s+validation\s+(\d+),\s*missing\s+(\d+)",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        _bModulesFailed = long.Parse(m.Groups[4].Value);
                        _bModulesMissing = long.Parse(m.Groups[5].Value);
                        return;
                    }
                    // Clean crashes N / Dirty crashes N
                    m = System.Text.RegularExpressions.Regex.Match(
                        line,
                        @"Clean\s+crashes\s+(\d+)",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        _bCleanCrashes = long.Parse(m.Groups[1].Value);
                        return;
                    }
                    m = System.Text.RegularExpressions.Regex.Match(
                        line,
                        @"Dirty\s+crashes\s+(\d+)",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        _bDirtyCrashes = long.Parse(m.Groups[1].Value);
                        return;
                    }
                }
                catch { /* never let line parsing abort a replay */ }
            }

            void Refuse(string reason)
            {
                SendSteamReplayProgress(reason, complete: true, failed: true, error: reason);
                AppLog.Write($"[fossilize-backend-b] {game.Name}: {reason}");
            }

            static string CanonicalSteamPath(string path)
            {
                try { return SCSKiller.Linux.Core.AppPaths.GetCanonicalPath(path); }
                catch { return Path.GetFullPath(path); }
            }

            static string? GetInstallLibraryRoot(string installPath)
            {
                if (string.IsNullOrWhiteSpace(installPath))
                    return null;

                try
                {
                    string full = Path.GetFullPath(installPath).TrimEnd(Path.DirectorySeparatorChar);
                    string marker = Path.DirectorySeparatorChar + "steamapps"
                        + Path.DirectorySeparatorChar + "common";
                    int index = full.IndexOf(marker, StringComparison.Ordinal);
                    return index > 0 ? full[..index] : null;
                }
                catch
                {
                    return null;
                }
            }

            // Use the same accepted archive fingerprint as Backend A, but retain
            // independent completion records and automatic-attempt deduplication.
            var replayProbe = await gameManager.GetFossilizeEstimateAsync(game, ct);
            string? replayFingerprint = GetAcceptedFossilizeFingerprint(replayProbe);
            if (replayFingerprint == null)
            {
                AppLog.Write(
                    $"[fossilize-backend-b] {game.Name}: no complete accepted Steam Fossilize archive set; using Backend A.");
                return null;
            }

            if (IsSteamBackendBReplayCompleted(game.Id, replayFingerprint))
            {
                AppLog.Write(
                    $"[fossilize-backend-b] {game.Name}: skipped; this accepted archive set was already replayed by Backend B.");
                SendFossilizeReplayState(game, completed: true, backend: "b");
                return true;
            }

            if (IsGameOrWineDeviceRunning(game))
            {
                Refuse($"{game.Name} or one of its game processes is still running. Exit the game before replay.");
                return false;
            }

            bool lockAcquired = automatic
                ? await compileLock.WaitAsync(TimeSpan.FromSeconds(120), ct)
                : await compileLock.WaitAsync(0, ct);

            if (!lockAcquired)
            {
                Refuse("Another compilation or replay is running. Try again when it finishes.");
                return false;
            }

            bool executionStarted = false;
            bool succeeded = false;

            try
            {
                if (IsGameOrWineDeviceRunning(game))
                {
                    Refuse($"{game.Name} started running before replay could begin.");
                    return false;
                }

                SendSteamReplayProgress("Steam Fossilize: discovering this game's Steam shader cache...");

                var inventory = new SteamFossilizeDiscoveryService().Discover(game);
                if (!inventory.Eligible || inventory.Libraries.Count == 0)
                {
                    AppLog.Write(
                        $"[fossilize-backend-b] {game.Name}: discovery not applicable ({inventory.EligibilityNote}); using Backend A.");
                    return null;
                }

                foreach (string warning in inventory.Warnings)
                    AppLog.Write($"[fossilize-backend-b] discovery: {warning}");

                // A game can have shader-cache directories in more than one library after
                // a move. Prefer the library containing the installed game; never guess
                // between multiple unrelated cache roots.
                string? installLibraryRoot = GetInstallLibraryRoot(game.InstallPath ?? string.Empty);
                SteamFossilizeLibraryCacheInfo? selectedLibrary = null;

                if (installLibraryRoot != null)
                {
                    var matches = inventory.Libraries
                        .Where(library => string.Equals(
                            CanonicalSteamPath(library.LibraryPath),
                            CanonicalSteamPath(installLibraryRoot),
                            StringComparison.Ordinal))
                        .ToArray();

                    if (matches.Length == 1)
                        selectedLibrary = matches[0];
                    else
                    {
                        AppLog.Write(
                            $"[fossilize-backend-b] {game.Name}: installed library '{installLibraryRoot}' has {matches.Length} discovered cache matches; using Backend A.");
                        return null;
                    }
                }
                else if (inventory.Libraries.Count == 1)
                {
                    selectedLibrary = inventory.Libraries[0];
                }
                else
                {
                    AppLog.Write(
                        $"[fossilize-backend-b] {game.Name}: install library is unknown and {inventory.Libraries.Count} cache roots were found; using Backend A.");
                    return null;
                }

                var selectedInventory = inventory with
                {
                    Libraries = new[] { selectedLibrary! }
                };
                var plan = new SteamFossilizeReplayPlanner().BuildPlan(selectedInventory);

                if (!plan.Eligible || plan.Buckets.Count == 0)
                {
                    AppLog.Write(
                        $"[fossilize-backend-b] {game.Name}: no bucketed Steam Fossilize plan; using Backend A.");
                    return null;
                }

                var candidateBuckets = plan.Buckets
                    .Where(bucket => bucket.State == SteamFossilizeReplayPlanState.CandidateForInputValidation)
                    .ToArray();

                if (candidateBuckets.Length == 0)
                {
                    AppLog.Write(
                        $"[fossilize-backend-b] {game.Name}: no bucket has exactly one base pipeline archive; using Backend A.");
                    return null;
                }

                if (plan.Buckets.Select(bucket => bucket.BucketId)
                    .Distinct(StringComparer.Ordinal).Count() != plan.Buckets.Count)
                {
                    AppLog.Write(
                        $"[fossilize-backend-b] {game.Name}: duplicate bucket identifiers exist in the selected library; refusing ambiguous selection.");
                    return null;
                }

                bool hasUnusableBucketData = plan.Buckets.Any(bucket =>
                    bucket.State != SteamFossilizeReplayPlanState.CandidateForInputValidation
                    && (bucket.PipelineArchives.Count
                        + bucket.PipelineArchiveShards.Count
                        + bucket.ApplicationArchives.Count
                        + bucket.ReplayWhitelists.Count
                        + bucket.OtherArchives.Count) > 0);

                if (hasUnusableBucketData)
                {
                    AppLog.Write(
                        $"[fossilize-backend-b] {game.Name}: one or more populated buckets are structurally ambiguous; using Backend A.");
                    return null;
                }

                SendSteamReplayProgress(
                    $"Steam Fossilize: validating {candidateBuckets.Length} replay bucket(s)...");

                var validation = await new SteamFossilizeInputValidator()
                    .ValidateAsync(plan, ct);

                if (!validation.Eligible)
                {
                    AppLog.Write(
                        $"[fossilize-backend-b] {game.Name}: validator did not accept the Steam plan; using Backend A.");
                    return null;
                }

                var validationByBucket = new Dictionary<string, SteamFossilizeBucketValidation>(StringComparer.Ordinal);
                foreach (var bucket in candidateBuckets)
                {
                    var matching = validation.Buckets
                        .Where(item => string.Equals(item.BucketId, bucket.BucketId, StringComparison.Ordinal))
                        .ToArray();

                    if (matching.Length != 1 || !matching[0].InputValidationPassed)
                    {
                        string detail = matching.Length == 1
                            ? string.Join("; ", matching[0].Warnings)
                            : $"Expected one validation record; found {matching.Length}.";
                        AppLog.Write(
                            $"[fossilize-backend-b] {game.Name}: bucket '{bucket.BucketId}' failed preflight ({detail}); using Backend A.");
                        return null;
                    }

                    validationByBucket.Add(bucket.BucketId, matching[0]);
                }

                var executableChecks = validation.ReplayExecutables
                    .Where(check =>
                        check.Exists
                        && check.IsExecutable == true
                        && plan.ReplayExecutableCandidates.Any(candidate =>
                            string.Equals(
                                Path.GetFullPath(candidate),
                                Path.GetFullPath(check.Path),
                                StringComparison.Ordinal)))
                    .ToArray();

                if (executableChecks.Length == 0)
                {
                    AppLog.Write(
                        $"[fossilize-backend-b] {game.Name}: no Steam fossilize_replay executable passed validation; using Backend A.");
                    return null;
                }

                string replayExecutable = executableChecks[0].Path;
                if (!File.Exists(replayExecutable))
                {
                    AppLog.Write(
                        $"[fossilize-backend-b] {game.Name}: validated replay executable disappeared; using Backend A.");
                    return null;
                }

                if (automatic)
                {
                    // Backend B uses its own dedup key. Sharing game.Id with Backend A
                    // would let A's attempt suppress B (and vice versa). A previous
                    // attempt is not proof of success; return null so the wrapper can
                    // try Backend A. Genuine prior completion is handled above by
                    // IsSteamBackendBReplayCompleted.
                    string backendBAutoKey = "steam-backend-b:" + game.Id;
                    lock (autoReplayGate)
                    {
                        if (autoReplayLastFingerprint.TryGetValue(backendBAutoKey, out var previousFingerprint)
                            && string.Equals(previousFingerprint, replayFingerprint, StringComparison.Ordinal))
                        {
                            // silky-patch: backend-b dedup returns success for completed archive set
                            // autoReplayLastFingerprint is only set on a successful completion
                            // (TryMarkSteamBackendBReplayCompleted, line ~2420). A fingerprint hit
                            // therefore means a prior run succeeded for this archive set — return
                            // true so the aggregate reports Backend B as complete. The "remains
                            // incomplete" path is kept only for the edge case where the in-memory
                            // fingerprint was set but the persisted completion was later invalidated.
                            if (IsSteamBackendBReplayCompleted(game.Id, replayFingerprint))
                            {
                                AppLog.Write(
                                    $"[fossilize-auto-replay] {game.Name}: Backend B already completed this archive set this session; treating as success.");
                                return true;
                            }
                            AppLog.Write(
                                $"[fossilize-auto-replay] {game.Name}: Backend B already attempted this archive set this session; Backend B remains incomplete.");
                            return false;
                        }

                        // Do not record an attempt here. Failed executions must be
                        // retryable when this same archive set is seen at a later exit.
                    }
                }

                string perGameCacheRoot = ProtonRunner.GetPerGameCacheRootForGame(game);
                string? selectedGpuPciId = SCSKiller.Linux.Core.SettingsManager.Load().SelectedGpuPciId;
                if (string.IsNullOrWhiteSpace(selectedGpuPciId))
                    selectedGpuPciId = null;

                int completedBuckets = 0;
                int backendBCompiledTotal = 0;
                string? lastLogPath = null;

                foreach (var bucket in candidateBuckets)
                {
                    ct.ThrowIfCancellationRequested();

                    // The executor addresses a bucket by ID. Narrow each request to one
                    // bucket so identical IDs in other Steam libraries can never collide.
                    var bucketPlan = plan with { Buckets = new[] { bucket } };
                    var bucketValidation = validation with
                    {
                        Buckets = new[] { validationByBucket[bucket.BucketId] }
                    };

                    SendSteamReplayProgress(
                        $"Steam Fossilize: replaying bucket {bucket.BucketId} ({completedBuckets + 1}/{candidateBuckets.Length})...");

                    var request = new SteamFossilizeReplayExecutionRequest(
                        Plan: bucketPlan,
                        Validation: bucketValidation,
                        BucketId: bucket.BucketId,
                        ReplayExecutable: replayExecutable,
                        PerGameCacheRoot: perGameCacheRoot,
                        SelectedGpuPciId: selectedGpuPciId);

                    long lastProgressSentAt = 0;
                    executionStarted = true;

                    var result = await new SteamFossilizeReplayExecutor().ExecuteAsync(
                        request,
                        outputLine: line =>
                        {
                            // silky-patch: every Fossilize INFO line is absorbed for the
                            // counters, but nothing is logged per-line. The one-line
                            // summary is written when the bucket completes.
                            AbsorbExecutorLine(line);

                            long now = Environment.TickCount64;
                            bool important =
                                line.Contains("error", StringComparison.OrdinalIgnoreCase)
                                || line.Contains("failed", StringComparison.OrdinalIgnoreCase)
                                || line.Contains("complete", StringComparison.OrdinalIgnoreCase)
                                || line.StartsWith("Compile ", StringComparison.OrdinalIgnoreCase);

                            // Compile lines are the progress heartbeat; never
                            // throttle them, or the bar freezes for 500 ms at a
                            // time on a slow executor.
                            if (!important && now - lastProgressSentAt < 500)
                                return;

                            lastProgressSentAt = now;
                            SendSteamReplayProgress($"Steam Fossilize: {line}");
                        },
                        cancellationToken: ct);

                    // // silky-patch: empty bucket merge-found-nothing is not a failure
                    // A bucket that contains no preparable pipelines makes
                    // fossilize-replay exit 0 without writing any replay-cache
                    // fragments; the merge step then throws 'no UUID-specific
                    // replay-cache base or numbered fragments'. That is an empty
                    // bucket, not a replay failure. Treat it as complete and do
                    // not send the red Refuse progress message.
                    bool bucketMergeFoundNoFragments =
                        result.Status != SteamFossilizeReplayExecutionStatus.Completed
                        && result.ExitCode == 0
                        && result.Message != null
                        && result.Message.Contains(
                            "Fossilize produced no UUID-specific replay-cache base or numbered fragments",
                            StringComparison.Ordinal);

                    bool bucketSucceeded =
                        (result.Status == SteamFossilizeReplayExecutionStatus.Completed
                            && result.ExitCode == 0)
                        || bucketMergeFoundNoFragments;

                    if (!bucketSucceeded)
                    {
                        string failure =
                            $"Steam Fossilize replay failed for bucket {bucket.BucketId}: {result.Message} " +
                            $"GPU {result.GpuPciId}, Vulkan device {result.VulkanDeviceIndex}, " +
                            $"exit code {result.ExitCode?.ToString() ?? "(none)"}. Log: {result.LogPath}";
                        Refuse(failure);
                        return false;
                    }

                    if (bucketMergeFoundNoFragments)
                    {
                        AppLog.Write(
                            $"[fossilize-backend-b] {game.Name}: bucket {bucket.BucketId} had no preparable cache files; treated as complete.");
                        SendSteamReplayProgress(
                            $"Steam Fossilize: bucket {bucket.BucketId} had no preparable cache files; skipped.");
                    }

                    completedBuckets++;
                    // Sum every bucket's compiled count so the completion
                    // message and the persisted "compiled this run" value
                    // match what the executor actually compiled. Without
                    // this the card shows 0 for every game even after a
                    // successful Backend B replay.
                    backendBCompiledTotal +=
                        (int)(_bGraphicsDone + _bComputeDone + _bRtDone);
                    lastLogPath = result.LogPath;
                    AppLog.Write(
                        $"[fossilize-backend-b] {game.Name}: bucket {bucket.BucketId} completed; " +
                        $"GPU {result.GpuPciId}, Vulkan device {result.VulkanDeviceIndex}, exit code {result.ExitCode}.");
                }

                succeeded = completedBuckets == candidateBuckets.Length;
                if (!succeeded)
                    return false;

                // Persist Backend B's own completion and pipeline counts. Backend A's
                // marker is left untouched: A and B warm different destinations.
                // Persist the count BEFORE sending the completion message so
                // SendFossilizeReplayState reads the fresh value.
                TrySaveSteamBackendBReplayPipelineCount(game.Id, backendBCompiledTotal);

                if (TryMarkSteamBackendBReplayCompleted(game.Id, replayFingerprint))
                {
                    if (automatic)
                    {
                        string backendBAutoKey = "steam-backend-b:" + game.Id;
                        lock (autoReplayGate)
                            autoReplayLastFingerprint[backendBAutoKey] = replayFingerprint;
                    }

                    SendFossilizeReplayState(game, completed: true, backend: "b");
                }
                else
                {
                    AppLog.Write(
                        $"[fossilize-backend-b-state] {game.Name}: replay succeeded, but Backend B completion state could not be persisted.");
                }

                string summary =
                    $"Steam Fossilize replay completed for {completedBuckets} bucket(s). " +
                    $"GPU selected from SilkyShaders settings. " +
                    $"Log: {lastLogPath ?? "(not available)"}";

                // silky-patch: one consolidated Fossilize B summary line for the log.
                string _fossilizeBSummary =
                    $"[fossilize-backend-b] {game.Name}: Fossilize B complete — " +
                    $"buckets {completedBuckets}/{candidateBuckets.Length}, " +
                    $"compiled {_bGraphicsDone}/{_bComputeDone}/{_bRtDone} " +
                    $"(gfx/cmp/rt), cached {_bGraphicsCached}/{_bComputeCached}/{_bRtCached}, " +
                    $"skipped {_bGraphicsSkipped}/{_bComputeSkipped}/{_bRtSkipped}, " +
                    $"validation failed {_bGraphicsFailed}/{_bComputeFailed}/{_bRtFailed}, " +
                    $"archive module validation failures {_bModulesFailed}, missing {_bModulesMissing}, " +
                    $"crashes clean/dirty {_bCleanCrashes}/{_bDirtyCrashes}";
                SendSteamReplayProgress(summary, complete: true);
                AppLog.Write(_fossilizeBSummary);
                TryShowNotification(
                    $"{game.Name} — Steam Vulkan replay complete",
                    $"Successfully replayed {completedBuckets} Steam Fossilize bucket(s).",
                    "low");
            }
            catch (OperationCanceledException)
            {
                Refuse("Steam Fossilize replay was cancelled.");
                throw;
            }
            catch (Exception ex)
            {
                AppLog.Write($"[fossilize-backend-b] {game.Name}: {ex}");
                if (executionStarted)
                {
                    Refuse($"Steam Fossilize replay failed: {ex.Message}");
                    return false;
                }

                AppLog.Write(
                    $"[fossilize-backend-b] {game.Name}: preflight could not safely select Backend B; using Backend A.");
                return null;
            }
            finally
            {
                compileLock.Release();
            }

            if (succeeded)
            {
                InvalidateScanCache();
                await SendCurrentStateAsync(waitIfBusy: true);
                return true;
            }

            return executionStarted ? false : null;
        }

        // One Vulkan preparation action. Backend A (isolated Mesa/RADV cache)
        // runs first; Backend B (Steam-integrated cache) runs second when applicable.
        // Each backend retains its own fingerprint, completion record, counters,
        // progress and failure state. A failure never erases the other backend's success.
        async Task<bool> RunPrepareVulkanAsync(
            GameInfo game,
            bool automatic = false,
            CancellationToken ct = default)
        {
            // The UI must track the complete A-then-B operation, not
            // mistake one backend's terminal progress for overall completion.
            try
            {
                SafeSendWebMessage(JsonSerializer.Serialize(new
                {
                    type = "prepare-vulkan-start",
                    gameId = game.Id
                }));
            }
            catch (Exception ex)
            {
                AppLog.Write(
                    $"[prepare-vulkan] Could not send start event for {game.Name}: {ex.Message}");
            }

            AppLog.Write(
                $"[prepare-vulkan] {game.Name}: starting unified Vulkan preparation (automatic={automatic}).");

            bool backendASucceeded =
                await RunFossilizeReplayAsync(game, automatic, ct);

            ct.ThrowIfCancellationRequested();

            bool? backendBResult =
                await RunSteamFossilizeBackendBAsync(game, automatic, ct);

            // null means Backend B is genuinely not applicable.
            // false means it was applicable but did not complete successfully.
            bool backendBSucceeded =
                !backendBResult.HasValue || backendBResult.Value;

            bool succeeded = backendASucceeded && backendBSucceeded;

            AppLog.Write(
                $"[prepare-vulkan] {game.Name}: finished. " +
                $"Backend A={(backendASucceeded ? "complete" : "incomplete")}; " +
                $"Backend B={(!backendBResult.HasValue ? "not applicable" : backendBResult.Value ? "complete" : "incomplete")}.");

            // Send one aggregate result only after both backends have returned.
            // Backend B not applicable is distinct from Backend B completed.
            try
            {
                SafeSendWebMessage(JsonSerializer.Serialize(new
                {
                    type = "prepare-vulkan-complete",
                    gameId = game.Id,
                    backendACompleted = backendASucceeded,
                    backendBApplicable = backendBResult.HasValue,
                    backendBCompleted = backendBResult == true,
                    succeeded
                }));
            }
            catch (Exception ex)
            {
                AppLog.Write(
                    $"[prepare-vulkan] Could not send completion result for {game.Name}: {ex.Message}");
            }

            return succeeded;
        }

        // Vulkan-only Fossilize replay. Shares compileLock with compile/launch so the two can never overlap,
        // and always releases it (success, failure, cancellation). automatic = post-exit run: silent unless
        // the game has structurally accepted archives.
        async Task<bool> RunFossilizeReplayAsync(GameInfo game, bool automatic = false, CancellationToken ct = default)
        {
            void SendReplayRefusal(string message)
            {
                SafeSendWebMessage(SerializeCompilationProgress(new CompilationProgress(
                    GameId: game.Id,
                    GameName: game.Name,
                    ProcessedShaders: 0,
                    TotalShaders: 0,
                    Percentage: 0,
                    CurrentAction: message,
                    IsComplete: true,
                    Failed: true,
                    ErrorMessage: message,
                    ProgressKind: "fossilize-only",
                    Fossilize: new FossilizeProgressData("failed", message, Success: false, Error: message)),
                    standaloneReplay: true,
                    backend: "a"));
            }

            if (automatic)
            {
                // Right after a game exits, wine helper processes (winedevice.exe) can linger and Steam may still be
                // writing its archives. Wait (bounded, and outside the compile lock so launching stays possible).
                var settleStart = DateTime.UtcNow;
                string notReadyReason;
                while (true)
                {
                    notReadyReason = "";
                    if (IsGameOrWineDeviceRunning(game))
                    {
                        notReadyReason = "game or wine helper process still running";
                    }
                    else
                    {
                        var settleProbe = await gameManager.GetFossilizeEstimateAsync(game, ct);
                        bool settleReady = settleProbe.ProbeComplete
                            && (settleProbe.Archives?.Any(a => a.Available && a.Accepted) ?? false);
                        if (settleReady)
                            break;
                        notReadyReason = $"archive set not ready: {settleProbe.Note}";
                    }
                    if (DateTime.UtcNow - settleStart > TimeSpan.FromSeconds(120))
                    {
                        AppLog.Write($"[fossilize-auto-replay] {game.Name}: gave up after 120s ({notReadyReason})");
                        return false;
                    }
                    await Task.Delay(TimeSpan.FromSeconds(3), ct);
                }
            }

            bool lockAcquired = automatic
                ? await compileLock.WaitAsync(TimeSpan.FromSeconds(120), ct)
                : await compileLock.WaitAsync(0, ct);

            if (!lockAcquired)
            {
                if (!automatic)
                    SendReplayRefusal("Another compilation is already running. Try again when it finishes.");
                else
                    AppLog.Write(
                        $"[fossilize-auto-replay] {game.Name}: timed out waiting for the compile lock.");
                return false;
            }

            bool succeeded = false;
            try
            {
                if (IsGameOrWineDeviceRunning(game))
                {
                    if (!automatic)
                        SendReplayRefusal($"{game.Name} is running. Vulkan pipelines can be compiled after it exits.");
                    return false;
                }

                if (driverBackend == null)
                    driverBackend = await DriverDetector.DetectActiveBackendAsync(ct);

                var replayProbe = await gameManager.GetFossilizeEstimateAsync(game, ct);
                string? replayFingerprint = GetAcceptedFossilizeFingerprint(replayProbe);
                if (replayFingerprint == null)
                {
                    string reason = $"No complete, accepted Fossilize archive set: {replayProbe.Note}";
                    if (!automatic) SendReplayRefusal(reason);
                    else AppLog.Write($"[fossilize-auto-replay] {game.Name}: skipped ({reason})");
                    return false;
                }

                if (IsFossilizeReplayCompleted(game.Id, replayFingerprint))
                {
                    AppLog.Write($"[fossilize-replay] {game.Name}: skipped (this accepted archive set was already replayed successfully)");
                    SendFossilizeReplayState(game, completed: true, backend: "a");
                    return true;
                }

                if (automatic)
                {
                    string autoFingerprint = replayFingerprint;
                    lock (autoReplayGate)
                    {
                        if (autoReplayLastFingerprint.TryGetValue(game.Id, out var previousFingerprint)
                            && string.Equals(previousFingerprint, autoFingerprint, StringComparison.Ordinal))
                        {
                            AppLog.Write($"[fossilize-auto-replay] {game.Name}: skipped (accepted archive set unchanged since the last automatic replay)");
                            return false;
                        }
                    }
                    AppLog.Write($"[fossilize-auto-replay] {game.Name}: starting automatic Vulkan replay");
                }

                var replayCoordinator = new ShaderCompilerCoordinator(gameManager, driverBackend);
                CompilationProgress? lastProgress = null;
                long lastSentAt = 0;
                await foreach (var progress in replayCoordinator.ReplayFossilizeOnlyAsync(game, ct))
                {
                    lastProgress = progress;
                    bool boundary = progress.IsComplete || progress.Failed
                        || progress.Fossilize?.Stage is "complete" or "failed";
                    long now = Environment.TickCount64;
                    if (!boundary && now - lastSentAt < 100)
                        continue;
                    lastSentAt = now;
                    SafeSendWebMessage(SerializeCompilationProgress(progress, standaloneReplay: true, backend: "a"));
                }

                succeeded = lastProgress is { IsComplete: true, Failed: false };

                // Count only pipelines actually created by the successful Fossilize replay.
                // Archive record estimates, skipped pipelines and validation failures are not included.
                int replayedPipelineCount = Math.Max(0,
                    Convert.ToInt32(lastProgress?.Fossilize?.CompiledGraphics)
                    + Convert.ToInt32(lastProgress?.Fossilize?.CompiledCompute)
                    + Convert.ToInt32(lastProgress?.Fossilize?.CompiledRayTracing));

                if (succeeded)
                    TrySaveFossilizeReplayPipelineCount(game.Id, replayedPipelineCount);

                if (succeeded && replayFingerprint != null
                    && TryMarkFossilizeReplayCompleted(game.Id, replayFingerprint))
                {
                    if (automatic)
                    {
                        lock (autoReplayGate)
                            autoReplayLastFingerprint[game.Id] = replayFingerprint;
                    }

                    SendFossilizeReplayState(game, completed: true, backend: "a");
                }

                string replayText = lastProgress?.CurrentAction ?? "";
                if (replayText.Length > 220) replayText = replayText[..217] + "…";
                TryShowNotification(
                    succeeded ? $"{game.Name} — Vulkan compilation complete" : $"{game.Name} — Vulkan compilation failed",
                    replayText,
                    succeeded ? "low" : "normal");
            }
            catch (OperationCanceledException)
            {
                SendReplayRefusal("Vulkan pipeline compilation was cancelled.");
            }
            catch (Exception ex)
            {
                AppLog.Write($"[fossilize-replay] {game.Name}: {ex}");
                SendReplayRefusal("Vulkan pipeline compilation failed: " + ex.Message);
            }
            finally
            {
                compileLock.Release();
            }

            InvalidateScanCache();
            await SendCurrentStateAsync(waitIfBusy: true);
            return succeeded;
        }

        using var exitMonitor = new GameExitMonitor(
            () => lastKnownGames,
            async (exitedGame, newlyImported, ct) =>
            {
                GameInfo target = exitedGame;
                try
                {
                    // Rescan (the exit monitor already imported the finished session) and push it to the window before the
                    // compile starts, so the card shows the new "Recorded Pipelines" count instead of the pre-launch one.
                    if (clientAcknowledged)
                        await SendCurrentStateAsync(waitIfBusy: true);
                    else if (driverBackend != null)
                        lastKnownGames = await gameManager.ScanAllGamesAsync(driverBackend);
                    target = lastKnownGames.FirstOrDefault(g => g.Id == exitedGame.Id) ?? exitedGame;
                }
                catch { }

                // A: warming-started notification (the compile IS the action now; no "click Even smoother" needed)
                string warmBody = newlyImported > 0
                    ? $"{newlyImported:N0} new pipeline{(newlyImported == 1 ? "" : "s")} captured. Warming cache now."
                    : "Warming cache for the latest driver or recording.";
                TryShowNotification($"{target.Name} — warming cache", warmBody, "low");

                await RunGameCompilationAsync(target, ct, notifyOnComplete: true, automatic: true);
            },
            isGameRunning: game => ProtonRunner.IsGameRunning(game),
            onGameExited: async (exitedGame, newlyImported, ct) =>
            {
                AppLog.Write(
                    $"[fossilize-auto-replay-diag] Exit callback entered: {exitedGame.Name} ({exitedGame.Id}); source={exitedGame.Source}; newlyImported={newlyImported}");

                // silky-patch: hoisted auto-replay gate (v2)
                // No await before this point: the gate runs synchronously even if
                // the callback's task is orphaned at a later await. The replay is
                // scheduled via Task.Run with its own try/catch, so it cannot be
                // lost to a cancelled/failed refresh below.
                try
                {
                    var _hoistedAutoReplayEnabled =
                        SCSKiller.Linux.Core.SettingsManager.Load().AutoReplayFossilizeOnExit;
                    AppLog.Write(
                        $"[fossilize-auto-replay-diag] Gate evaluated: {exitedGame.Name} ({exitedGame.Id}); enabled={_hoistedAutoReplayEnabled}; source={exitedGame.Source}; isSteam={exitedGame.Source == GameSource.Steam}");
                    if (_hoistedAutoReplayEnabled && exitedGame.Source == GameSource.Steam)
                    {
                        var _hoistedReplayTarget = lastKnownGames.FirstOrDefault(x => x.Id == exitedGame.Id) ?? exitedGame;
                        AppLog.Write($"[fossilize-auto-replay] {exitedGame.Name}: exit detected; scheduling automatic Vulkan replay (hoisted)");
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                await RunPrepareVulkanAsync(_hoistedReplayTarget, automatic: true);
                            }
                            catch (Exception ex)
                            {
                                AppLog.Write($"[fossilize-auto-replay] {_hoistedReplayTarget.Name}: {ex.Message}");
                            }
                        });
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Write($"[fossilize-auto-replay] {exitedGame.Name}: hoisted gate failed: {ex.Message}");
                }

                // Steam may finish writing its Fossilize archive just after the
                // game process exits. Give it a moment, then bypass the estimate
                // TTL while retaining the scanner's existing archive reuse logic.
                if (exitedGame.Source == GameSource.Steam)
                {
                    try
                    {
                        await Task.Delay(TimeSpan.FromSeconds(5), ct);

                        // Same Steam-write race as in the enrichment worker,
                        // but this is the path that decides whether auto-fossilize
                        // runs. If the forced refresh lands mid-write, the probe
                        // returns no accepted fingerprint and the replay gate is
                        // skipped entirely. Retry while the archive is settling.
                        //
                        // Bounded: 3 attempts x 3 s, on top of the existing 5 s
                        // post-exit settle. Worst case ~14 s after exit before the
                        // gate is evaluated. Acceptance rules unchanged.
                        FossilizeEstimateProbeResult fossilizeResult = null!;
                        for (int _refreshAttempt = 1; _refreshAttempt <= 3; _refreshAttempt++)
                        {
                            fossilizeResult = await gameManager.GetFossilizeEstimateAsync(
                                exitedGame,
                                ct,
                                forceRefresh: true);

                            bool _hasAcceptedArchive =
                                fossilizeResult.Archives?.Any(a => a.Available && a.Accepted) ?? false;
                            bool _needRetry =
                                fossilizeResult.ArchiveFound
                                && (!fossilizeResult.ProbeComplete || !_hasAcceptedArchive);

                            if (!_needRetry)
                                break;

                            if (_refreshAttempt < 3)
                            {
                                AppLog.Write(
                                    $"[fossilize-exit-refresh] {exitedGame.Name}: probe incomplete " +
                                    $"({fossilizeResult.Note}); retrying in 3s (attempt {_refreshAttempt}/3)");
                                await Task.Delay(TimeSpan.FromSeconds(3), ct);
                            }
                        }

                        string archiveFingerprint = string.Join(
                            ";",
                            fossilizeResult.Archives?.Select(archive =>
                                $"{archive.ArchivePath}|{archive.FileLength}|{archive.LastWriteUtc.Ticks}")
                            ?? Enumerable.Empty<string>());

                        string fingerprint =
                            $"{fossilizeResult.ArchiveFound}|{fossilizeResult.Accepted}|" +
                            $"{fossilizeResult.PipelineRecords}|{fossilizeResult.ArchiveCount}|" +
                            $"{fossilizeResult.ScanLocation}|{archiveFingerprint}|{fossilizeResult.Note}";

                        bool changed;

                        lock (fossilizeQueueLock)
                        {
                            changed =
                                !fossilizeLastSent.TryGetValue(exitedGame.Id, out var previous) ||
                                !string.Equals(previous, fingerprint, StringComparison.Ordinal);

                            if (changed)
                                fossilizeLastSent[exitedGame.Id] = fingerprint;
                        }

                        if (changed)
                        {
                            string? acceptedFingerprint =
                                GetAcceptedFossilizeFingerprint(fossilizeResult);

                            bool replayCompletedBackendA = acceptedFingerprint != null
                                && IsFossilizeReplayCompleted(exitedGame.Id, acceptedFingerprint);

                            bool replayCompletedBackendB = acceptedFingerprint != null
                                && IsSteamBackendBReplayCompleted(exitedGame.Id, acceptedFingerprint);

                            SafeSendWebMessage(JsonSerializer.Serialize(
                                new
                                {
                                    type = "fossilize-estimate",
                                    gameId = exitedGame.Id,
                                    result = fossilizeResult,
                                    replayCompletedBackendA,
                                    replayCompletedBackendB,
                                    backendBApplicable = IsSteamBackendBApplicable(exitedGame),
                                    replayPipelineCountBackendA = replayCompletedBackendA
                                        ? GetFossilizeReplayPipelineCount(exitedGame.Id)
                                        : 0,
                                    replayPipelineCountBackendB = replayCompletedBackendB
                                        ? GetSteamBackendBReplayPipelineCount(exitedGame.Id)
                                        : 0
                                },
                                new JsonSerializerOptions
                                {
                                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                                }));

                            AppLog.Write(
                                $"[fossilize-exit-refresh] {exitedGame.Name}: " +
                                (fossilizeResult.Accepted
                                    ? $"{fossilizeResult.PipelineRecords:N0} validated pipeline records"
                                    : fossilizeResult.Note));
                        }
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested)
                    {
                        // App is closing; no refresh is needed.
                    }
                    catch (Exception ex)
                    {
                        AppLog.Write(
                            $"[fossilize-exit-refresh] {exitedGame.Name}: {ex.Message}");
                    }
                }

                // H: nudge when auto-compile is off but a real recording was captured
                try
                {
                    var _s = SCSKiller.Linux.Core.SettingsManager.Load();
                    if (!_s.AutoCompileOnExit && newlyImported >= 100)
                    {
                        TryShowNotification(
                            $"{exitedGame.Name} — recording captured",
                            $"{newlyImported:N0} new pipelines. Click Even smoother on the card, or enable auto-compile in Settings.",
                            "low");
                    }
                }
                catch { }

                // Opt-in Vulkan-only replay. Runs in the background so the exit monitor keeps polling.
                try
                {
                    var _autoReplayEnabled =
                        SCSKiller.Linux.Core.SettingsManager.Load().AutoReplayFossilizeOnExit;

                    AppLog.Write(
                        $"[fossilize-auto-replay-diag] Gate evaluated: {exitedGame.Name} ({exitedGame.Id}); enabled={_autoReplayEnabled}; source={exitedGame.Source}; isSteam={exitedGame.Source == GameSource.Steam}");

                    if (_autoReplayEnabled
                        && exitedGame.Source == GameSource.Steam)
                    {
                        var _replayTarget = lastKnownGames.FirstOrDefault(x => x.Id == exitedGame.Id) ?? exitedGame;
                        AppLog.Write($"[fossilize-auto-replay] {exitedGame.Name}: exit detected; evaluating automatic Vulkan replay");
                        // Not '_ =': the enclosing callback has a parameter named '_'.
                        var _autoReplayTask = Task.Run(async () =>
                        {
                            try
                            {
                                await RunPrepareVulkanAsync(
                                    _replayTarget, automatic: true);
                            }
                            catch (Exception ex) { AppLog.Write($"[fossilize-auto-replay] {_replayTarget.Name}: {ex.Message}"); }
                        });
                    }
                }
                catch { }

                if (clientAcknowledged && compileLock.CurrentCount > 0)
                {
                    await SendCurrentStateAsync(waitIfBusy: true);
                }
            },
            resolveMesaIsolationFolder: g =>
            {
                if (driverBackend == null) return null;
                return ProtonRunner.ResolveMesaIsolationFolder(g, driverBackend.Vendor, null);
            },
            onRecordingUpdate: async (game, snapshot, isRecording, ct) =>
            {
                SendRecordingUpdate(game, snapshot, isRecording);
                await Task.CompletedTask;
            },
            onRunningStateUpdate: async (game, isRunning, ct) =>
            {
                SafeSendWebMessage(JsonSerializer.Serialize(new
                {
                    type = "game-running-state",
                    gameId = game.Id,
                    isRunning
                }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
                await Task.CompletedTask;
            },
            onRecorderStatus: async (game, status, ct) =>
            {
                // A d3d12.dll proxy cannot record a native ELF. The exit monitor
                // reports status for any running game; for a native Vulkan or
                // OpenGL game the status is noise (it renders "Recording
                // unavailable · <anticheat> detected" on a card where the
                // recorder was never applicable). Skip at the source.
                if (game.Platform == GamePlatform.NativeLinux)
                {
                    await Task.CompletedTask;
                    return;
                }
                SendRecorderStatus(game, status);
                await Task.CompletedTask;
            });
        exitMonitor.Start();

        using var configWatchCts = new CancellationTokenSource();
        _ = Task.Run(async () =>
        {
            string? lastProtonSig = null;
            try { lastProtonSig = ProtonRunner.GetLauncherProtonConfigSignature(); } catch { }

            while (!configWatchCts.Token.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(2000, configWatchCts.Token);
                    if (!clientAcknowledged || compileLock.CurrentCount == 0)
                        continue;

                    string currentSig = ProtonRunner.GetLauncherProtonConfigSignature();
                    if (lastProtonSig == null)
                    {
                        lastProtonSig = currentSig;
                        continue;
                    }

                    if (!string.Equals(lastProtonSig, currentSig, StringComparison.Ordinal))
                    {
                        lastProtonSig = currentSig;
                        try { ProtonRunner.InvalidateProtonBinaryForGameCache(); } catch { }
                        await SendCurrentStateAsync(waitIfBusy: true);
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch { }
            }
        });

        // silky-patch: GitHub releases update check (once per day, fail-silent)
        async Task CheckForUpdatesAsync(bool force)
        {
            try
            {
                var _st = SCSKiller.Linux.Core.SettingsManager.Load();
                if (!force && _st.LastUpdateCheckUtc is { } _last
                    && (DateTime.UtcNow - _last).TotalHours < 24)
                    return;
                SCSKiller.Linux.Core.SettingsManager.Save(_st with { LastUpdateCheckUtc = DateTime.UtcNow });
                var _cur = new Version(
                    string.IsNullOrWhiteSpace(SCSKiller.Linux.Core.AppPaths.Version)
                        ? "0.0" : SCSKiller.Linux.Core.AppPaths.Version.Split('-')[0]);
                var _check = await SCSKiller.Linux.Core.App.UpdateChecker.CheckForUpdateDetailedAsync(_cur);
                var _info = _check.Update;
                if (_info != null)
                {
                    SafeSendWebMessage(JsonSerializer.Serialize(new
                    {
                        type = "update-available",
                        version = _info.Version.ToString(),
                        tagName = _info.TagName,
                        name = _info.ReleaseName,
                        url = _info.ReleaseUrl
                    }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
                    AppLog.Write($"[update] available: {_info.TagName} ({_info.ReleaseUrl})");
                }
                else
                {
                    AppLog.Write("[update] no newer release found");
                    if (force)
                    {
                        SafeSendWebMessage(JsonSerializer.Serialize(new
                        {
                            type = "update-check-result",
                            found = false,
                            error = _check.CheckSucceeded ? (string?)null : _check.Error
                        }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
                    }
                }
            }
            catch (Exception _ex)
            {
                AppLog.Write($"[update] check failed: {_ex.Message}");
                if (force)
                {
                    SafeSendWebMessage(JsonSerializer.Serialize(new
                    {
                        type = "update-check-result",
                        found = false,
                        error = _ex.Message
                    }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
                }
            }
        }

        window.RegisterWebMessageReceivedHandler((sender, message) =>
        {
            Task.Run(async () =>
            {
                try
                {
                    using var doc = JsonDocument.Parse(message);
                    string? action = doc.RootElement.GetProperty("action").GetString();

                    if (action == "ack")
                    {
                        clientAcknowledged = true;

                        AppLog.Write(
                            $"[fossilize-diag] ACK received; games={lastKnownGames.Count}");

                        // Rehydrate the WebView from the persisted Fossilize
                        // cache even when the backend sent identical results before.
                        lock (fossilizeQueueLock)
                        {
                            fossilizeLastSent.Clear();
                            fossilizeProfileLastSent.Clear();
                        }

                        // The WebView has processed the initial state and is
                        // ready to receive asynchronous Fossilize estimates.
                        StartFossilizeEnrichment(lastKnownGames, forceProfileRefresh: true);
                        _ = CheckForUpdatesAsync(force: false);

                        return;
                    }

                    if (action == "copy-text")
                    {
                        if (doc.RootElement.TryGetProperty("text", out var txtProp))
                        {
                            string? text = txtProp.GetString();
                            if (!string.IsNullOrEmpty(text) && text.Length <= 512)
                            {
                                TrySetNativeClipboard(text);
                            }
                        }
                        return;
                    }

                    if (action == "check-update")
                    {
                        await CheckForUpdatesAsync(force: true);
                        return;
                    }
                    if (action == "open-url")
                    {
                        if (doc.RootElement.TryGetProperty("url", out var urlProp))
                        {
                            string? url = urlProp.GetString();
                            if (!string.IsNullOrWhiteSpace(url) &&
                                Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
                                uri.Scheme == Uri.UriSchemeHttps)
                            {
                                try
                                {
                                    var psi = new System.Diagnostics.ProcessStartInfo("xdg-open")
                                    {
                                        UseShellExecute = false,
                                        CreateNoWindow = true
                                    };
                                    psi.ArgumentList.Add(uri.AbsoluteUri);
                                    System.Diagnostics.Process.Start(psi);
                                }
                                catch (Exception ex)
                                {
                                    AppLog.Write($"Failed to open external URL: {ex.Message}");
                                }
                            }
                        }
                        return;
                    }

                    if (driverBackend == null)
                    {
                        driverBackend = await DriverDetector.DetectActiveBackendAsync();
                    }

                    if (action == "scan")
                    {
                        await SendCurrentStateAsync();
                    }
                    else if (action == "recheck-vkd3d")
                    {
                        Vkd3dCapabilityProbe.InvalidateCache();
                        await SendCurrentStateAsync(waitIfBusy: true);
                    }
                    else if (action == "view-log")
                    {
                        string _logPath = AppLog.CurrentLogPath;
                        string _logContent = "";
                        bool _logTruncated = false;
                        try
                        {
                            if (File.Exists(_logPath))
                            {
                                var _lines = File.ReadAllLines(_logPath);
                                if (_lines.Length > 200) { _lines = _lines[^200..]; _logTruncated = true; }
                                _logContent = string.Join("\n", _lines);
                            }
                            else _logContent = "(log file not found: " + _logPath + ")";
                        }
                        catch (Exception _ex) { _logContent = "(could not read log: " + _ex.Message + ")"; }
                        SafeSendWebMessage(JsonSerializer.Serialize(new
                        {
                            type = "log-content",
                            path = _logPath,
                            content = _logContent,
                            truncated = _logTruncated
                        }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
                    }
                    else if (action == "copy-log")
                    {
                        try
                        {
                            string _logPath = AppLog.CurrentLogPath;
                            if (File.Exists(_logPath))
                                TrySetNativeClipboard(File.ReadAllText(_logPath));
                        }
                        catch { }
                    }
                    else if (action == "diagnose")
                    {
                        var report = await gameManager.DiagnoseAsync(driverBackend);
                        var diagJson = JsonSerializer.Serialize(new
                        {
                            type = "diagnostics",
                            report,
                            communityExports = CommunityRecordingManager.ExportRoot,
                            communityImports = CommunityRecordingManager.ImportRoot
                        }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
                        SafeSendWebMessage(diagJson);
                    }
                    else if (action == "diagnose-game")
                    {
                        string diagGameId = doc.RootElement.GetProperty("gameId").GetString()!;
                        GameInfo? diagGame = lastKnownGames.FirstOrDefault(x => x.Id == diagGameId);
                        if (diagGame == null)
                        {
                            var games = await gameManager.ScanAllGamesAsync(driverBackend);
                            lastKnownGames = games;
                            diagGame = games.FirstOrDefault(x => x.Id == diagGameId);
                        }
                        if (diagGame != null)
                        {
                            try
                            {
                                var diagReport = await gameManager.DiagnoseGameCacheAsync(diagGame, driverBackend);
                                var diagOpts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
                                SafeSendWebMessage(JsonSerializer.Serialize(new { type = "game-diagnostic", gameId = diagGameId, report = diagReport }, diagOpts));
                            }
                            catch (Exception ex)
                            {
                                var diagOpts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
                                SafeSendWebMessage(JsonSerializer.Serialize(new { type = "error", message = $"Diagnostic failed: {ex.Message}" }, diagOpts));
                            }
                        }
                    }
                    else if (action == "reset-vulkan-state")
                    {
                        string rvGameId = doc.RootElement.GetProperty("gameId").GetString()!;
                        var rvGame = lastKnownGames.FirstOrDefault(g => g.Id == rvGameId);
                        if (rvGame == null)
                        {
                            SafeSendWebMessage(JsonSerializer.Serialize(new
                            {
                                type = "error",
                                gameId = rvGameId,
                                message = "Game not found in the current scan."
                            }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
                            return;
                        }

                        // Refuse if the game is running: the caches may be locked.
                        if (IsGameOrWineDeviceRunning(rvGame))
                        {
                            SafeSendWebMessage(JsonSerializer.Serialize(new
                            {
                                type = "error",
                                gameId = rvGameId,
                                message = "Exit the game before resetting its Vulkan state."
                            }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
                            return;
                        }

                        // Back up every file we touch. The backup dir is
                        // timestamped and per-game. The user can restore from it.
                        string backupStamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
                        string backupRoot = Path.Combine(
                            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                            "silky-backups",
                            $"vulkan-reset-{rvGameId}-{backupStamp}");
                        Directory.CreateDirectory(backupRoot);

                        var removedPaths = new List<string>();
                        var backupFiles = new List<string>();

                        // Helper: back up a file, then delete it. The backup
                        // keeps the filename. The delete is scoped to the
                        // allowlist; nothing else is touched.
                        void BackupAndDelete(string filePath)
                        {
                            try
                            {
                                if (!File.Exists(filePath)) return;
                                string dest = Path.Combine(backupRoot, Path.GetFileName(filePath));
                                File.Copy(filePath, dest, overwrite: true);
                                backupFiles.Add(dest);
                                File.Delete(filePath);
                                removedPaths.Add(filePath);
                            }
                            catch (Exception ex)
                            {
                                AppLog.Write($"[vulkan-reset] {rvGame.Name}: failed on {filePath}: {ex.Message}");
                            }
                        }

                        // Helper: strip this game's entry from a JSON dictionary
                        // file, writing back the same shape with the entry removed.
                        void StripJsonEntry(string filePath)
                        {
                            try
                            {
                                if (!File.Exists(filePath)) return;
                                string raw = File.ReadAllText(filePath);
                                using var doc2 = JsonDocument.Parse(raw);
                                if (doc2.RootElement.ValueKind != JsonValueKind.Object) return;
                                var filtered = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                                bool found = false;
                                foreach (var prop in doc2.RootElement.EnumerateObject())
                                {
                                    if (string.Equals(prop.Name, rvGameId, StringComparison.Ordinal))
                                    {
                                        found = true;
                                        continue;
                                    }
                                    filtered[prop.Name] = prop.Value;
                                }
                                if (!found) return;
                                // Back up first (full original file), then write
                                // the filtered version.
                                string dest = Path.Combine(backupRoot, Path.GetFileName(filePath));
                                File.Copy(filePath, dest, overwrite: true);
                                backupFiles.Add(dest);
                                File.WriteAllText(filePath, JsonSerializer.Serialize(filtered, new JsonSerializerOptions { WriteIndented = true }));
                                removedPaths.Add(filePath + "#" + rvGameId);
                            }
                            catch (Exception ex)
                            {
                                AppLog.Write($"[vulkan-reset] {rvGame.Name}: failed on {filePath}: {ex.Message}");
                            }
                        }

                        string dataDir = SCSKiller.Linux.Core.AppPaths.DataDir;

                        // 1. The completion and pipeline-count files.
                        StripJsonEntry(Path.Combine(dataDir, "fossilize-replay-completions.json"));
                        StripJsonEntry(Path.Combine(dataDir, "fossilize-replay-pipeline-counts.json"));
                        StripJsonEntry(Path.Combine(dataDir, "fossilize-replay-lifetime-pipeline-counts.json"));
                        StripJsonEntry(Path.Combine(dataDir, "steam-backend-b-fossilize-replay-completions.json"));
                        StripJsonEntry(Path.Combine(dataDir, "steam-backend-b-fossilize-replay-pipeline-counts.json"));
                        StripJsonEntry(Path.Combine(dataDir, "steam-backend-b-fossilize-replay-lifetime-pipeline-counts.json"));

                        // 2. The estimate and the profile cache.
                        StripJsonEntry(Path.Combine(dataDir, "fossilize-estimates.json"));
                        StripJsonEntry(Path.Combine(dataDir, "fossilize-profiles.json"));

                        // 3. The driver caches SilkyShaders wrote, under the
                        // game's Steam shadercache. Only the allowlist: the
                        // base .foz archives are Steam's and are NOT removed.
                        if (rvGame.Source == GameSource.Steam)
                        {
                            try
                            {
                                string scc = SCSKiller.Linux.Core.Drivers.ProtonRunner.GetSteamShaderCachePath(
                                    rvGame.Id, rvGame.InstallPath, rvGame.PrefixPath);
                                // The pipeline cache the replay wrote.
                                BackupAndDelete(Path.Combine(scc, "vulkan-pipeline-cache.bin"));
                                foreach (var shard in Directory.EnumerateFiles(scc, "vulkan-pipeline-cache.bin.*"))
                                    BackupAndDelete(shard);
                                // The replay cache shards the replayer wrote.
                                string foz = Path.Combine(scc, "fozpipelinesv6");
                                if (Directory.Exists(foz))
                                {
                                    foreach (var shard in Directory.EnumerateFiles(foz, "replay_cache.*.foz"))
                                        BackupAndDelete(shard);
                                }
                                // The runtime stamp that marks the cache as
                                // SilkyShaders-built; the reset clears it so
                                // the next replay starts fresh.
                                BackupAndDelete(Path.Combine(scc, "silkshaders_runtime.stamp"));
                            }
                            catch (Exception ex)
                            {
                                AppLog.Write($"[vulkan-reset] {rvGame.Name}: shadercache cleanup failed: {ex.Message}");
                            }
                        }

                        // 4. The isolated per-game cache (Backend A's output).
                        try
                        {
                            string perGameRoot = SCSKiller.Linux.Core.Drivers.ProtonRunner.GetPerGameCacheRootForGame(rvGame);
                            if (Directory.Exists(perGameRoot))
                            {
                                string dest = Path.Combine(backupRoot, "game-cache");
                                Directory.CreateDirectory(dest);
                                foreach (var f in Directory.EnumerateFiles(perGameRoot, "*", SearchOption.AllDirectories))
                                {
                                    try
                                    {
                                        string rel = Path.GetRelativePath(perGameRoot, f);
                                        string dst = Path.Combine(dest, rel);
                                        Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
                                        File.Copy(f, dst, overwrite: true);
                                        backupFiles.Add(dst);
                                    }
                                    catch { }
                                }
                                Directory.Delete(perGameRoot, recursive: true);
                                removedPaths.Add(perGameRoot);
                            }
                        }
                        catch (Exception ex)
                        {
                            AppLog.Write($"[vulkan-reset] {rvGame.Name}: isolated cache cleanup failed: {ex.Message}");
                        }

                        AppLog.Write(
                            $"[vulkan-reset] {rvGame.Name}: reset complete. " +
                            $"{removedPaths.Count} item(s) removed, {backupFiles.Count} file(s) backed up to {backupRoot}");

                        // Acknowledge to the UI with the backup path and the
                        // list of removed items.
                        SafeSendWebMessage(JsonSerializer.Serialize(new
                        {
                            type = "vulkan-reset-done",
                            gameId = rvGameId,
                            gameName = rvGame.Name,
                            backupRoot,
                            removedCount = removedPaths.Count,
                            removed = removedPaths.Take(50).ToArray()
                        }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));

                        // Push the new state so the card updates without a restart.
                        InvalidateScanCache();
                        await SendCurrentStateAsync(waitIfBusy: true);
                    }
                    else if (action == "save-settings")
                    {
                        var current = SCSKiller.Linux.Core.SettingsManager.Load();
                        bool wasAutoRecordAllGames = current.AutoRecordAllGames;
                        string? selectedGpuPciId = current.SelectedGpuPciId;
                        if (doc.RootElement.TryGetProperty("selectedGpuPciId", out var gpuProp))
                        {
                            selectedGpuPciId = gpuProp.ValueKind == JsonValueKind.String
                                ? gpuProp.GetString()
                                : null;
                        }
                        bool autoRecord = doc.RootElement.TryGetProperty("autoRecordAllGames", out var arProp)
                            ? arProp.GetBoolean()
                            : current.AutoRecordAllGames;
                        bool autoCompile = doc.RootElement.TryGetProperty("autoCompileOnExit", out var acProp)
                            ? acProp.GetBoolean()
                            : current.AutoCompileOnExit;
                        bool autoReplayFossilize = doc.RootElement.TryGetProperty("autoReplayFossilizeOnExit", out var arfProp)
                            && (arfProp.ValueKind == JsonValueKind.True || arfProp.ValueKind == JsonValueKind.False)
                            ? arfProp.GetBoolean()
                            : current.AutoReplayFossilizeOnExit;
                        bool enableLogging = doc.RootElement.TryGetProperty("enableLogging", out var elProp)
                            && (elProp.ValueKind == JsonValueKind.True || elProp.ValueKind == JsonValueKind.False)
                            ? elProp.GetBoolean()
                            : current.EnableLogging;
                        int maxCacheGb = current.EffectiveMaxCacheSizeGb;
                        if (doc.RootElement.TryGetProperty("maxCacheSizeGb", out var mcProp))
                        {
                            if (mcProp.ValueKind == JsonValueKind.Number && mcProp.TryGetInt32(out int parsedGb))
                                maxCacheGb = AppSettings.ClampMaxCacheSizeGb(parsedGb);
                            else if (mcProp.ValueKind == JsonValueKind.String && int.TryParse(mcProp.GetString(), out int strGb))
                                maxCacheGb = AppSettings.ClampMaxCacheSizeGb(strGb);
                        }
                        bool heroicMesaIsolation = doc.RootElement.TryGetProperty("heroicMesaCacheIsolation", out var hmProp)
                        ? hmProp.GetBoolean()
                        : current.HeroicMesaCacheIsolation;
                        bool lutrisMesaIsolation = doc.RootElement.TryGetProperty("lutrisMesaCacheIsolation", out var lmProp)
                        ? lmProp.GetBoolean()
                        : current.LutrisMesaCacheIsolation;
                        bool steamMesaIsolation = doc.RootElement.TryGetProperty("steamMesaCacheIsolation", out var smProp)
                        ? smProp.GetBoolean()
                        : current.SteamMesaCacheIsolation;
                        bool mesaGlslIsolation = doc.RootElement.TryGetProperty("mesaGlslCacheIsolation", out var mgProp)
                        ? mgProp.GetBoolean()
                        : current.MesaGlslCacheIsolation;
                        bool vkd3dIsolation = doc.RootElement.TryGetProperty("vkd3dCacheIsolation", out var vkProp)
                        ? vkProp.GetBoolean()
                        : current.Vkd3dCacheIsolation;
                        bool dxvkIsolation = doc.RootElement.TryGetProperty("dxvkCacheIsolation", out var dxProp)
                        ? dxProp.GetBoolean()
                        : current.DxvkCacheIsolation;
                        bool amdVulkanIsolation = doc.RootElement.TryGetProperty("amdVulkanCacheIsolation", out var avProp)
                        ? avProp.GetBoolean()
                        : current.AmdVulkanCacheIsolation;
                        bool enableWmmaRdna3Workaround = doc.RootElement.TryGetProperty("enableWmmaRdna3Workaround", out var wmmaProp)
                            ? wmmaProp.GetBoolean()
                            : current.EnableWmmaRdna3Workaround;
                        bool enableMesaCacheStats = doc.RootElement.TryGetProperty("enableMesaCacheStats", out var statsProp)
                            ? statsProp.GetBoolean()
                            : current.EnableMesaCacheStats;
                        bool enableRadvNirCache = doc.RootElement.TryGetProperty("enableRadvNirCache", out var nirProp)
                            ? nirProp.GetBoolean()
                            : current.EnableRadvNirCache;
                        bool enableRadvDmaShaders = doc.RootElement.TryGetProperty("enableRadvDmaShaders", out var dmaProp)
                            ? dmaProp.GetBoolean()
                            : current.EnableRadvDmaShaders;
                        bool enableVkd3dDescriptorHeap = doc.RootElement.TryGetProperty("enableVkd3dDescriptorHeap", out var heapProp)
                            ? heapProp.GetBoolean()
                            : current.EnableVkd3dDescriptorHeap;
                        bool enableVkd3dPipelineLibraryAppCache = doc.RootElement.TryGetProperty("enableVkd3dPipelineLibraryAppCache", out var pipelineProp)
                            ? pipelineProp.GetBoolean()
                            : current.EnableVkd3dPipelineLibraryAppCache;
                        string settingsTab = current.SettingsTab;
                        if (doc.RootElement.TryGetProperty("settingsTab", out var tabProp) && tabProp.ValueKind == JsonValueKind.String)
                        {
                            var requestedTab = tabProp.GetString()?.ToLowerInvariant();
                            if (requestedTab == "basic" || requestedTab == "advanced")
                                settingsTab = requestedTab;
                        }
                        string globalDeepBakeDefault = current.GlobalDeepBakeDefault;
                        if (doc.RootElement.TryGetProperty("globalDeepBakeDefault", out var gdProp) && gdProp.ValueKind == JsonValueKind.String)
                        {
                            var requestedDefault = gdProp.GetString()?.ToLowerInvariant();
                            AppLog.Write($"[save-settings] received={requestedDefault}");
                            if (requestedDefault == AppSettings.DeepBakeNormal || requestedDefault == AppSettings.DeepBakeDeep)
                                globalDeepBakeDefault = requestedDefault;
                        }
                        // Per-game opt-outs (DisabledAutoRecordGameIds) are preserved here; the Auto-Record cascade below skips any pinned game.
                        var updated = current with
                        {
                            AutoRecordAllGames = autoRecord,
                            AutoCompileOnExit = autoCompile,
                            AutoReplayFossilizeOnExit = autoReplayFossilize,
                            MaxCacheSizeGb = maxCacheGb,
                            HeroicMesaCacheIsolation = heroicMesaIsolation,
                            LutrisMesaCacheIsolation = lutrisMesaIsolation,
                            SteamMesaCacheIsolation = steamMesaIsolation,
                            MesaGlslCacheIsolation = mesaGlslIsolation,
                            Vkd3dCacheIsolation = vkd3dIsolation,
                            DxvkCacheIsolation = dxvkIsolation,
                            AmdVulkanCacheIsolation = amdVulkanIsolation,
                            EnableWmmaRdna3Workaround = enableWmmaRdna3Workaround,
                            EnableMesaCacheStats = enableMesaCacheStats,
                            EnableRadvNirCache = enableRadvNirCache,
                            EnableRadvDmaShaders = enableRadvDmaShaders,
                            EnableVkd3dDescriptorHeap = enableVkd3dDescriptorHeap,
                            EnableVkd3dPipelineLibraryAppCache = enableVkd3dPipelineLibraryAppCache,
                            SelectedGpuPciId = selectedGpuPciId,
                            GlobalDeepBakeDefault = globalDeepBakeDefault,
                            SettingsTab = settingsTab,
                            EnableLogging = enableLogging
                        };
                        SCSKiller.Linux.Core.SettingsManager.Save(updated);
                        AppLog.Enabled = updated.EnableLogging;   // silky-patch: apply logging toggle immediately
                        var _rl = SCSKiller.Linux.Core.SettingsManager.Load();
                        AppLog.Write($"[save-settings] saved={globalDeepBakeDefault}, reloaded={_rl.GlobalDeepBakeDefault}");

                        try {
                            var _path = SCSKiller.Linux.Core.SettingsManager.DefaultSettingsFilePath;
                            if (System.IO.File.Exists(_path)) {
                                var _raw = System.IO.File.ReadAllText(_path);
                                var _idx = _raw.IndexOf("globalDeepBakeDefault");
                                if (_idx >= 0) {
                                    var _colon = _raw.IndexOf(':', _idx);
                                    var _q1 = _raw.IndexOf('"', _colon);
                                    var _q2 = _raw.IndexOf('"', _q1 + 1);
                                    if (_q1 > 0 && _q2 > _q1) {
                                        var _val = _raw.Substring(_q1 + 1, _q2 - _q1 - 1);
                                        AppLog.Write($"[save-settings] file value: {_val}");
                                    }
                                } else {
                                    AppLog.Write("[save-settings] file value: NOT PRESENT");
                                }
                            }
                        } catch (Exception _ex2) { AppLog.Write($"[save-settings] read error: {_ex2.Message}"); }
                        if (!string.Equals(current.SelectedGpuPciId, updated.SelectedGpuPciId, StringComparison.OrdinalIgnoreCase))
                        {
                            driverBackend = null;
                            gpuSelectionError = null;
                        }
                        var _refreshSettingsSnapshot = updated;
                        _ = Task.Run(() => ProtonRunner.RefreshInstalledProtonShaderCacheSettings(_refreshSettingsSnapshot));

                        // Cascade global Auto-Record transitions to per-game recorders.
                        // Only fires on ON<->OFF change, so manual per-game installs done
                        // while global was steady survive future scans. Pinned games
                        // (in DisabledAutoRecordGameIds) are always skipped. Running
                        // games are skipped so we never yank a d3d12.dll mid-session.
                        if (wasAutoRecordAllGames != updated.AutoRecordAllGames && lastKnownGames.Count > 0)
                        {
                            int _installed = 0, _uninstalled = 0, _skipped = 0, _failed = 0;
                            foreach (var _g in lastKnownGames)
                            {
                                if (updated.IsAutoRecordDisabledForGame(_g.Id)) { _skipped++; continue; }
                                bool _isRunning = false;
                                try { _isRunning = ProtonRunner.IsGameRunning(_g); } catch { }
                                if (_isRunning) { _skipped++; continue; }
                                try
                                {
                                    if (updated.AutoRecordAllGames && !_g.RecorderInstalled)
                                    {
                                        if (RecorderManager.TryAutoInstall(_g)) _installed++;
                                    }
                                    else if (!updated.AutoRecordAllGames && _g.RecorderInstalled)
                                    {
                                        RecorderManager.Uninstall(_g);
                                        _uninstalled++;
                                    }
                                }
                                catch (Exception _ex)
                                {
                                    _failed++;
                                    AppLog.Write($"[auto-record] cascade {_g.Name} failed: {_ex.Message}");
                                }
                            }
                            AppLog.Write(
                                $"[auto-record] global {(updated.AutoRecordAllGames ? "ON" : "OFF")} cascade: " +
                                $"installed={_installed} uninstalled={_uninstalled} skipped={_skipped} failed={_failed}");
                        }

                        await SendCurrentStateAsync(waitIfBusy: true);
                    }
                    else if (action == "toggle-deep-compile")
                    {
                        string toggleGameId = doc.RootElement.GetProperty("gameId").GetString()!;
                        bool checkedState = doc.RootElement.TryGetProperty("checked", out var checkedProp) && checkedProp.ValueKind == JsonValueKind.True;
                        var toggleCurrent = SCSKiller.Linux.Core.SettingsManager.Load();
                        var newMode = checkedState ? AppSettings.DeepBakeDeep : AppSettings.DeepBakeNormal;
                        var toggleUpdated = toggleCurrent.WithDeepBakeMode(toggleGameId, newMode);
                        SCSKiller.Linux.Core.SettingsManager.Save(toggleUpdated);
                        await SendCurrentStateAsync(waitIfBusy: true);
                    }
                                        else if (action == "compile")
                    {
                        string gameId = doc.RootElement.GetProperty("gameId").GetString()!;
                        // the bar shows at once: the scan below reads every library first
                        SafeSendWebMessage(JsonSerializer.Serialize(new
                        {
                            type = "progress", gameId, gameName = "", processedShaders = 0, totalShaders = 0, percentage = 0,
                            currentAction = "Starting...", isComplete = false, failed = false, errorMessage = (string?)null
                        }));
                        // Prefer the already-scanned list; only rescan if this game is
                        // unknown to us (first click after launch, or a newly added game).
                        // The post-compile SendCurrentStateAsync always invalidates and
                        // refreshes, so any staleness is corrected automatically.
                        var game = lastKnownGames.FirstOrDefault(g => g.Id == gameId);
                        if (game == null)
                        {
                            var games = await gameManager.ScanAllGamesAsync(driverBackend);
                            lastKnownGames = games;
                            game = games.FirstOrDefault(g => g.Id == gameId);
                        }

                        if (game != null)
                        {
                            await RunGameCompilationAsync(game);
                        }
                    }
                    else if (action == "replay-fossilize")
                    {
                        string gameId = doc.RootElement.GetProperty("gameId").GetString()!;
                        var game = lastKnownGames.FirstOrDefault(g => g.Id == gameId);
                        if (game == null)
                        {
                            var games = await gameManager.ScanAllGamesAsync(driverBackend);
                            lastKnownGames = games;
                            game = games.FirstOrDefault(g => g.Id == gameId);
                        }
                        if (game == null) return;

                        await RunPrepareVulkanAsync(game);
                    }
                    else if (action == "compile-new-pipelines")
                    {
                        string gameId = doc.RootElement.GetProperty("gameId").GetString()!;
                        var game = lastKnownGames.FirstOrDefault(g => g.Id == gameId);
                        if (game == null)
                        {
                            var games = await gameManager.ScanAllGamesAsync(driverBackend);
                            lastKnownGames = games;
                            game = games.FirstOrDefault(g => g.Id == gameId);
                        }
                        if (game == null) return;
                        if (IsGameOrWineDeviceRunning(game))
                        {
                            SafeSendWebMessage(JsonSerializer.Serialize(new { type = "error", gameId, message = "This game is still running. New pipelines can be compiled after it exits." }));
                            return;
                        }
                        int unwarmed = 0;
                        try { unwarmed = await Task.Run(() => RecorderManager.UnwarmedRecordedPsos(game)); } catch { }
                        if (unwarmed <= 0)
                        {
                            SafeSendWebMessage(JsonSerializer.Serialize(new { type = "error", gameId, message = $"No new pipelines to compile for {game.Name}." }));
                            return;
                        }
                        SafeSendWebMessage(JsonSerializer.Serialize(new { type = "progress", gameId, gameName = game.Name, processedShaders = 0, totalShaders = unwarmed, percentage = 0, currentAction = $"Compiling {unwarmed} new pipelines...", isComplete = false, failed = false, errorMessage = (string?)null }));
                        await RunGameCompilationAsync(game);
                    }
                    else if (action == "compile-all")
                    {
                        CancellationToken batchToken;
                        lock (batchLock)
                        {
                            if (batchCts != null) return;
                            batchCts = new CancellationTokenSource();
                            batchToken = batchCts.Token;
                        }
                        try
                        {
                            var games = await gameManager.ScanAllGamesAsync(driverBackend);
                            lastKnownGames = games;
                            var eligible = games.Where(g => g.State != CacheState.Cached || g.NewRecordedPsos > 0).ToList();
                            int total = eligible.Count;

                            if (total == 0)
                            {
                                TryShowNotification("SilkyShaders", "All games are already prepared — nothing to compile.", "low");
                                return;
                            }

                            int completed = 0;
                            int failedCount = 0;
                            var jsonOpts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
                            SafeSendWebMessage(JsonSerializer.Serialize(new { type = "batch", phase = "start", totalGames = total }, jsonOpts));

                            try
                            {
                                foreach (var game in eligible)
                                {
                                    if (batchToken.IsCancellationRequested) break;
                                    try
                                    {
                                        bool ok = await RunGameCompilationAsync(game, batchToken, notifyOnComplete: false);
                                        if (ok) completed++;
                                        else failedCount++;
                                    }
                                    catch (OperationCanceledException) { break; }
                                    catch { failedCount++; }
                                }
                            }
                            finally
                            {
                                try
                                {
                                    SafeSendWebMessage(JsonSerializer.Serialize(new
                                    {
                                        type = "batch",
                                        phase = "complete",
                                        totalGames = total,
                                        completedCount = completed,
                                        failedCount = failedCount,
                                        cancelled = batchToken.IsCancellationRequested
                                    }, jsonOpts));
                                }
                                catch { }
                            }

                            string notifTitle = failedCount > 0
                                ? $"Batch: {completed} ready, {failedCount} failed"
                                : $"Batch: {completed} game{(completed == 1 ? "" : "s")} ready";
                            string notifBody = batchToken.IsCancellationRequested
                                ? $"Compilation cancelled after {completed} of {total}."
                                : "All selected games are cached.";
                            TryShowNotification(notifTitle, notifBody, "low");
                        }
                        finally
                        {
                            lock (batchLock)
                            {
                                batchCts?.Dispose();
                                batchCts = null;
                            }
                        }
                    }
                    else if (action == "launch-game")
                    {
                        string launchGameId = doc.RootElement.GetProperty("gameId").GetString()!;
                        bool skipCompile = doc.RootElement.TryGetProperty("skipCompile", out var scProp) && scProp.ValueKind == JsonValueKind.True;
                        var jsonOpts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
                        var scan = await gameManager.ScanAllGamesAsync(driverBackend);
                        lastKnownGames = scan;
                        var g = scan.FirstOrDefault(x => x.Id == launchGameId);
                        if (g == null) return;
                        if (IsGameOrWineDeviceRunning(g))
                        {
                            SafeSendWebMessage(JsonSerializer.Serialize(new { type = "error", gameId = launchGameId, message = $"{g.Name} is already running." }, jsonOpts));
                            SafeSendWebMessage(JsonSerializer.Serialize(new { type = "game-running-state", gameId = launchGameId, isRunning = true }, jsonOpts));
                            return;
                        }
                        // A compile or standalone Vulkan replay holds compileLock: never launch over it.
                        if (compileLock.CurrentCount == 0)
                        {
                            SafeSendWebMessage(JsonSerializer.Serialize(new { type = "launch-status", gameId = launchGameId, phase = "manual-launch-needed", launcher = g.Source.ToString(), message = "A compilation is still running. Wait for it to finish, then launch again." }, jsonOpts));
                            return;
                        }
                        bool stale = g.State == CacheState.Outdated;
                        bool needsCompile = stale || g.NewRecordedPsos > 0;
                        if (needsCompile && !skipCompile)
                        {
                            SafeSendWebMessage(JsonSerializer.Serialize(new { type = "launch-status", gameId = launchGameId, phase = "compiling" }, jsonOpts));
                            bool _launchCompileRan = false, _launchCompileThrew = false;
                            try { _launchCompileRan = await RunGameCompilationAsync(g, notifyOnComplete: false); } catch { _launchCompileThrew = true; }
                            if (!_launchCompileRan && !_launchCompileThrew)
                            {
                                // false without an exception means the compile lock was busy: do not launch over it.
                                SafeSendWebMessage(JsonSerializer.Serialize(new { type = "launch-status", gameId = launchGameId, phase = "manual-launch-needed", launcher = g.Source.ToString(), message = "A compilation is still running. Wait for it to finish, then launch again." }, jsonOpts));
                                return;
                            }
                            scan = await gameManager.ScanAllGamesAsync(driverBackend);
                            lastKnownGames = scan;
                            g = scan.FirstOrDefault(x => x.Id == launchGameId) ?? g;
                        }
                        var launchApi = SCSKiller.Linux.Core.Models.DirectXDetector.Api.Unknown;
                        try { if (!string.IsNullOrEmpty(g.ExecutablePath) && File.Exists(g.ExecutablePath)) launchApi = SCSKiller.Linux.Core.Models.DirectXDetector.DetectEnhanced(g.ExecutablePath, g.InstallPath); } catch { }
                        bool dx12Family = launchApi is
                            SCSKiller.Linux.Core.Models.DirectXDetector.Api.D3D12
                            or SCSKiller.Linux.Core.Models.DirectXDetector.Api.Both;
                        var _launchSettings = SCSKiller.Linux.Core.SettingsManager.Load();
                        if (!g.RecorderInstalled && dx12Family && RecorderManager.DetectAntiCheat(g) == SCSKiller.Core.AntiCheat.None
                            && _launchSettings.AutoRecordAllGames
                            && !_launchSettings.IsAutoRecordDisabledForGame(g.Id))
                        {
                            try { RecorderManager.Install(g); } catch { }
                        }
                        string? launchUrl = g.Source switch
                        {
                            GameSource.Steam => $"steam://rungameid/{g.RawId}",
                            GameSource.Heroic => $"heroic://launch/{g.RawId}",
                            GameSource.Lutris => $"lutris:rungameid/{g.RawId}",
                            _ => null
                        };
                        bool launched = false;
                        string? managedLaunchMarker = null;
                        if (!string.IsNullOrEmpty(launchUrl))
                        {
                            try
                            {
                                if (g.Source == GameSource.Steam && _launchSettings.AmdVulkanCacheIsolation)
                                {
                                    try
                                    {
                                        string managedCacheRoot = ProtonRunner.GetPerGameCacheRootForGame(g);
                                        Directory.CreateDirectory(managedCacheRoot);
                                        managedLaunchMarker = Path.Combine(
                                            managedCacheRoot,
                                            ".silkyshaders-managed-launch");

                                        File.WriteAllText(
                                            managedLaunchMarker,
                                            DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(
                                                System.Globalization.CultureInfo.InvariantCulture));
                                    }
                                    catch
                                    {
                                        managedLaunchMarker = null;
                                    }
                                }

                                var psi = new System.Diagnostics.ProcessStartInfo("xdg-open")
                                { UseShellExecute = false, CreateNoWindow = true };
                                psi.ArgumentList.Add(launchUrl);
                                System.Diagnostics.Process.Start(psi);
                                launched = true;
                            }
                            catch
                            {
                                if (managedLaunchMarker != null)
                                {
                                    try { File.Delete(managedLaunchMarker); } catch { }
                                    managedLaunchMarker = null;
                                }
                            }
                        }
                        SafeSendWebMessage(JsonSerializer.Serialize(new
                        {
                            type = "launch-status",
                            gameId = launchGameId,
                            phase = launched ? "launched" : "manual-launch-needed",
                            launcher = g.Source.ToString(),
                            message = launched ? null : $"Start {g.Name} from your launcher — recording is on."
                        }, jsonOpts));
                        await SendCurrentStateAsync(waitIfBusy: true);
                        if (launched)
                        {
                            // Wait 8s before polling. Heroic launches through umu-run, which
                            // carries the game exe path as an argument from ~1s in. Checking
                            // earlier false-positives on the wrapper; at t=8s the real game
                            // or winedevice.exe is up, so detection is truthful.
                            await Task.Delay(8000);
                            bool processDetected = false;
                            for (int attempt = 0; attempt < 30; attempt++)
                            {
                                await Task.Delay(500);
                                try { if (IsGameOrWineDeviceRunning(g)) { processDetected = true; break; } } catch { }
                            }
                            SafeSendWebMessage(JsonSerializer.Serialize(new
                            {
                                type = "launch-status",
                                gameId = launchGameId,
                                phase = processDetected ? "process-detected" : "process-timeout",
                                launcher = g.Source.ToString()
                            }, jsonOpts));
                        }

                        if (managedLaunchMarker != null)
                        {
                            try { File.Delete(managedLaunchMarker); } catch { }
                        }
                    }
                    else if (action == "export-recording")
                    {
                        string expGameId = doc.RootElement.GetProperty("gameId").GetString()!;
                        var expGame = lastKnownGames.FirstOrDefault(x => x.Id == expGameId);
                        if (expGame == null) return;
                        var jsonOpts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
                        try
                        {
                            DriverInfo? expDriver = null;
                            try { if (driverBackend != null) expDriver = await driverBackend.GetDriverInfoAsync(); } catch { }
                            var (bundlePath, sidecar) = await Task.Run(() =>
                                CommunityRecordingManager.Export(expGame, expDriver, null, null));
                            SafeSendWebMessage(JsonSerializer.Serialize(new
                            {
                                type = "export-done",
                                gameId = expGameId,
                                bundlePath,
                                sidecarPath = sidecar,
                                folderPath = Path.GetDirectoryName(bundlePath)
                            }, jsonOpts));
                            try
                            {
                                var psi = new System.Diagnostics.ProcessStartInfo("xdg-open")
                                { UseShellExecute = false, CreateNoWindow = true };
                                psi.ArgumentList.Add(Path.GetDirectoryName(bundlePath)!);
                                System.Diagnostics.Process.Start(psi);
                            }
                            catch { }
                        }
                        catch (Exception ex)
                        {
                            SafeSendWebMessage(JsonSerializer.Serialize(new
                            {
                                type = "error",
                                message = $"Export failed: {ex.Message}"
                            }, jsonOpts));
                        }
                    }
                    else if (action == "inspect-bundle")
                    {
                        string bundlePath = doc.RootElement.GetProperty("path").GetString()!;
                        var jsonOpts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
                        try
                        {
                            var vr = await Task.Run(() =>
                                CommunityRecordingManager.Inspect(bundlePath, lastKnownGames));
                            SafeSendWebMessage(JsonSerializer.Serialize(new
                            {
                                type = "bundle-inspected",
                                path = bundlePath,
                                ok = vr.Ok,
                                error = vr.Error,
                                manifest = vr.Manifest,
                                bundleSha512 = vr.BundleSha512,
                                recordingDbBytes = vr.RecordingDbBytes,
                                recordCount = vr.RecordCount,
                                executableCount = vr.ExecutableCount,
                                matchedGameId = vr.MatchedGameId,
                                matchedGameName = vr.MatchedGameName,
                                warnings = vr.Warnings
                            }, jsonOpts));
                        }
                        catch (Exception ex)
                        {
                            SafeSendWebMessage(JsonSerializer.Serialize(new
                            {
                                type = "error",
                                message = $"Inspect failed: {ex.Message}"
                            }, jsonOpts));
                        }
                    }
                    else if (action == "import-bundle")
                    {
                        string impGameId = doc.RootElement.GetProperty("gameId").GetString()!;
                        string bundlePath = doc.RootElement.GetProperty("path").GetString()!;
                        var jsonOpts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
                        var impGame = lastKnownGames.FirstOrDefault(x => x.Id == impGameId);
                        if (impGame == null)
                        {
                            SafeSendWebMessage(JsonSerializer.Serialize(new
                            {
                                type = "error",
                                message = $"game {impGameId} not in library"
                            }, jsonOpts));
                            return;
                        }
                        try
                        {
                            var ir = await Task.Run(() =>
                                CommunityRecordingManager.Import(impGame, bundlePath, lastKnownGames, dryRun: false));

                            // For the 0-add modal: compute post-import recorded/unwarmed counts
                            // so the UI can explain exactly why "nothing new" happened.
                            int _recordedNow = 0;
                            int _unwarmedNow = 0;
                            if (ir.Ok)
                            {
                                try
                                {
                                    var _snap = await Task.Run(() => RecorderManager.RecordedAndUnwarmedPsos(impGame));
                                    _recordedNow = _snap.Recorded;
                                    _unwarmedNow = _snap.Unwarmed;
                                }
                                catch { }
                            }

                            int _importedTotal = 0;
                            try { _importedTotal = CommunityRecordingManager.ReadImports(impGameId).Count; } catch { }

                            SafeSendWebMessage(JsonSerializer.Serialize(new
                            {
                                type = "import-done",
                                gameId = impGameId,
                                gameName = impGame.Name,
                                bundlePath,
                                ok = ir.Ok,
                                error = ir.Error,
                                added = ir.AddedCount,
                                recordCountInBundle = ir.RecordCountInBundle,
                                extractedDbPath = ir.ExtractedDbPath,
                                recordedNow = _recordedNow,
                                unwarmedNow = _unwarmedNow,
                                importedTotal = _importedTotal
                            }, jsonOpts));
                            if (ir.Ok)
                            {
                                InvalidateScanCache();
                                await SendCurrentStateAsync(waitIfBusy: true);
                            }
                        }
                        catch (Exception ex)
                        {
                            SafeSendWebMessage(JsonSerializer.Serialize(new
                            {
                                type = "error",
                                message = $"Import failed: {ex.Message}"
                            }, jsonOpts));
                        }
                    }
                    else if (action == "list-community-bundles")
                    {
                        var jsonOpts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
                        try
                        {
                            var bundles = new List<object>();
                            string exportsRoot = CommunityRecordingManager.ExportRoot;
                            string importsRoot = CommunityRecordingManager.ImportRoot;
                            if (Directory.Exists(exportsRoot))
                            {
                                foreach (var gameDir in Directory.EnumerateDirectories(exportsRoot))
                                {
                                    foreach (var bundleFile in Directory.EnumerateFiles(gameDir, "*.silkyshaders", SearchOption.TopDirectoryOnly).Concat(Directory.EnumerateFiles(gameDir, "*.shaderless", SearchOption.TopDirectoryOnly)))
                                    {
                                        try
                                        {
                                            var fi = new FileInfo(bundleFile);
                                            bundles.Add(new
                                            {
                                                path = bundleFile,
                                                gameId = Path.GetFileName(gameDir),
                                                sizeBytes = fi.Length,
                                                modifiedAtUtc = fi.LastWriteTimeUtc.ToString("o"),
                                                hasSidecar = File.Exists(bundleFile + ".sha512")
                                            });
                                        }
                                        catch { }
                                    }
                                }
                            }
                            // Newest first
                            bundles = bundles
                                .OrderByDescending(o =>
                                {
                                    try
                                    {
                                        var _mv = o.GetType().GetProperty("modifiedAtUtc")?.GetValue(o);
                                        if (_mv is DateTime _dt) return _dt;
                                        if (_mv is string _s && DateTime.TryParse(_s, null,
                                            System.Globalization.DateTimeStyles.RoundtripKind, out var _parsed)) return _parsed;
                                        return DateTime.MinValue;
                                    }
                                    catch { return DateTime.MinValue; }
                                })
                                .ToList();
                            SafeSendWebMessage(JsonSerializer.Serialize(new
                            {
                                type = "community-bundles",
                                bundles,
                                exportsRoot,
                                importsRoot
                            }, jsonOpts));
                        }
                        catch (Exception ex)
                        {
                            SafeSendWebMessage(JsonSerializer.Serialize(new
                            {
                                type = "error",
                                message = $"list bundles failed: {ex.Message}"
                            }, jsonOpts));
                        }
                    }
                    else if (action == "pick-community-bundle")
                    {
                        var jsonOpts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
                        string startDir = "";
                        if (doc.RootElement.TryGetProperty("startDir", out var sdProp) && sdProp.ValueKind == JsonValueKind.String)
                            startDir = sdProp.GetString() ?? "";
                        if (string.IsNullOrEmpty(startDir) || !Directory.Exists(startDir))
                            startDir = CommunityRecordingManager.ExportRoot;

                        string? picked = null;
                        try
                        {
                            var candidates = new List<(string Exe, string[] Args)>();
                            string dirArg = Directory.Exists(startDir) ? startDir : ".";
                            candidates.Add(("zenity", new[]
                            {
                                "--file-selection",
                                "--title=Select a SilkyShaders bundle",
                                "--filename=" + dirArg + Path.DirectorySeparatorChar,
                                "--file-filter=SilkyShaders bundles | *.silkyshaders",
                                "--file-filter=Legacy bundles | *.shaderless",
                                "--file-filter=All files | *"
                            }));
                            candidates.Add(("kdialog", new[]
                            {
                                "--getopenfilename",
                                dirArg,
                                "*.silkyshaders *.shaderless|SilkyShaders bundles\n*|All files"
                            }));

                            foreach (var (exe, args) in candidates)
                            {
                                try
                                {
                                    var psi = new System.Diagnostics.ProcessStartInfo(exe)
                                    {
                                        RedirectStandardOutput = true,
                                        RedirectStandardError = true,
                                        UseShellExecute = false,
                                        CreateNoWindow = true
                                    };
                                    foreach (var a in args) psi.ArgumentList.Add(a);
                                    using var proc = System.Diagnostics.Process.Start(psi);
                                    if (proc == null) continue;
                                    string stdout = proc.StandardOutput.ReadToEnd();
                                    string _stderr = proc.StandardError.ReadToEnd();
                                    proc.WaitForExit(120_000);
                                    if (proc.ExitCode == 0)
                                    {
                                        string trimmed = stdout.Trim();
                                        if (!string.IsNullOrEmpty(trimmed) && File.Exists(trimmed))
                                        {
                                            picked = trimmed;
                                            break;
                                        }
                                    }
                                    // exit 1 (both zenity and kdialog) = user cancelled silently
                                }
                                catch (System.ComponentModel.Win32Exception) { /* exe not installed, try next */ }
                                catch (Exception ex)
                                {
                                    AppLog.Write($"[community] picker '{exe}' error: {ex.Message}");
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            AppLog.Write($"[community] picker setup failed: {ex.Message}");
                        }

                        if (picked != null)
                        {
                            SafeSendWebMessage(JsonSerializer.Serialize(new
                            {
                                type = "bundle-picked",
                                path = picked
                            }, jsonOpts));
                        }
                    }
                    else if (action == "list-community-bundles")
                    {
                        var jsonOpts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
                        try
                        {
                            var bundles = new List<object>();
                            string exportsRoot = CommunityRecordingManager.ExportRoot;
                            string importsRoot = CommunityRecordingManager.ImportRoot;
                            if (Directory.Exists(exportsRoot))
                            {
                                foreach (var gameDir in Directory.EnumerateDirectories(exportsRoot))
                                {
                                    foreach (var bundleFile in Directory.EnumerateFiles(gameDir, "*.silkyshaders", SearchOption.TopDirectoryOnly).Concat(Directory.EnumerateFiles(gameDir, "*.shaderless", SearchOption.TopDirectoryOnly)))
                                    {
                                        try
                                        {
                                            var fi = new FileInfo(bundleFile);
                                            bundles.Add(new
                                            {
                                                path = bundleFile,
                                                gameId = Path.GetFileName(gameDir),
                                                sizeBytes = fi.Length,
                                                modifiedAtUtc = fi.LastWriteTimeUtc.ToString("o"),
                                                hasSidecar = File.Exists(bundleFile + ".sha512")
                                            });
                                        }
                                        catch { }
                                    }
                                }
                            }
                            // Newest first
                            bundles = bundles
                                .OrderByDescending(o =>
                                {
                                    try
                                    {
                                        var _mv = o.GetType().GetProperty("modifiedAtUtc")?.GetValue(o);
                                        if (_mv is DateTime _dt) return _dt;
                                        if (_mv is string _s && DateTime.TryParse(_s, null,
                                            System.Globalization.DateTimeStyles.RoundtripKind, out var _parsed)) return _parsed;
                                        return DateTime.MinValue;
                                    }
                                    catch { return DateTime.MinValue; }
                                })
                                .ToList();
                            SafeSendWebMessage(JsonSerializer.Serialize(new
                            {
                                type = "community-bundles",
                                bundles,
                                exportsRoot,
                                importsRoot
                            }, jsonOpts));
                        }
                        catch (Exception ex)
                        {
                            SafeSendWebMessage(JsonSerializer.Serialize(new
                            {
                                type = "error",
                                message = $"list bundles failed: {ex.Message}"
                            }, jsonOpts));
                        }
                    }
                    else if (action == "pick-community-bundle")
                    {
                        var jsonOpts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
                        string startDir = "";
                        if (doc.RootElement.TryGetProperty("startDir", out var sdProp) && sdProp.ValueKind == JsonValueKind.String)
                            startDir = sdProp.GetString() ?? "";
                        if (string.IsNullOrEmpty(startDir) || !Directory.Exists(startDir))
                            startDir = CommunityRecordingManager.ExportRoot;

                        string? picked = null;
                        try
                        {
                            var candidates = new List<(string Exe, string[] Args)>();
                            string dirArg = Directory.Exists(startDir) ? startDir : ".";
                            candidates.Add(("zenity", new[]
                            {
                                "--file-selection",
                                "--title=Select a SilkyShaders bundle",
                                "--filename=" + dirArg + Path.DirectorySeparatorChar,
                                "--file-filter=SilkyShaders bundles | *.silkyshaders",
                                "--file-filter=Legacy bundles | *.shaderless",
                                "--file-filter=All files | *"
                            }));
                            candidates.Add(("kdialog", new[]
                            {
                                "--getopenfilename",
                                dirArg,
                                "*.silkyshaders *.shaderless|SilkyShaders bundles\n*|All files"
                            }));

                            foreach (var (exe, args) in candidates)
                            {
                                try
                                {
                                    var psi = new System.Diagnostics.ProcessStartInfo(exe)
                                    {
                                        RedirectStandardOutput = true,
                                        RedirectStandardError = true,
                                        UseShellExecute = false,
                                        CreateNoWindow = true
                                    };
                                    foreach (var a in args) psi.ArgumentList.Add(a);
                                    using var proc = System.Diagnostics.Process.Start(psi);
                                    if (proc == null) continue;
                                    string stdout = proc.StandardOutput.ReadToEnd();
                                    string _stderr = proc.StandardError.ReadToEnd();
                                    proc.WaitForExit(120_000);
                                    if (proc.ExitCode == 0)
                                    {
                                        string trimmed = stdout.Trim();
                                        if (!string.IsNullOrEmpty(trimmed) && File.Exists(trimmed))
                                        {
                                            picked = trimmed;
                                            break;
                                        }
                                    }
                                    // exit 1 (both zenity and kdialog) = user cancelled silently
                                }
                                catch (System.ComponentModel.Win32Exception) { /* exe not installed, try next */ }
                                catch (Exception ex)
                                {
                                    AppLog.Write($"[community] picker '{exe}' error: {ex.Message}");
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            AppLog.Write($"[community] picker setup failed: {ex.Message}");
                        }

                        if (picked != null)
                        {
                            SafeSendWebMessage(JsonSerializer.Serialize(new
                            {
                                type = "bundle-picked",
                                path = picked
                            }, jsonOpts));
                        }
                    }
                    else if (action == "force-recompile-test")
                    {
                        string frtGameId = doc.RootElement.GetProperty("gameId").GetString()!;
                        var frtGame = lastKnownGames.FirstOrDefault(x => x.Id == frtGameId);
                        if (frtGame == null) return;
                        var jsonOpts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
                        try
                        {
                            string wk = RecorderManager.WarmedKeysPath(frtGame.Id);
                            string? backupPath = null;
                            if (File.Exists(wk))
                            {
                                string stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
                                backupPath = wk + ".bak.test." + stamp;
                                File.Copy(wk, backupPath, overwrite: false);
                                File.Delete(wk);
                                AppLog.Write($"[force-recompile-test] {frtGame.Name}: backed up {wk} -> {backupPath}");
                            }
                            else
                            {
                                AppLog.Write($"[force-recompile-test] {frtGame.Name}: {wk} missing, nothing to back up");
                            }
                            InvalidateScanCache();
                            await SendCurrentStateAsync(waitIfBusy: true);
                            SafeSendWebMessage(JsonSerializer.Serialize(new
                            {
                                type = "force-recompile-done",
                                gameId = frtGame.Id,
                                gameName = frtGame.Name,
                                backupPath
                            }, jsonOpts));
                        }
                        catch (Exception ex)
                        {
                            SafeSendWebMessage(JsonSerializer.Serialize(new
                            {
                                type = "error",
                                message = $"force-recompile-test failed: {ex.Message}"
                            }, jsonOpts));
                        }
                    }
                    else if (action == "get-artwork")
                    {
                        string artGameId = doc.RootElement.GetProperty("gameId").GetString()!;
                        string? dataUri = null;
                        try
                        {
                            var artGame = lastKnownGames.FirstOrDefault(x => x.Id == artGameId);
                            if (artGame != null)
                            {
                                if (artGame.Source == GameSource.Heroic)
                                {
                                    dataUri = SCSKiller.Linux.Core.Games.HeroicArtworkLocator.LoadAsDataUri(artGame.RawId);
                                }
                                else if ((artGame.Source == GameSource.Lutris || artGame.Source == GameSource.Steam) &&
                                         !string.IsNullOrEmpty(artGame.BannerPath) &&
                                         File.Exists(artGame.BannerPath))
                                {
                                    try
                                    {
                                        byte[] artBytes = File.ReadAllBytes(artGame.BannerPath);
                                        string artMime = artGame.BannerPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                                            ? "image/png"
                                            : artGame.BannerPath.EndsWith(".webp", StringComparison.OrdinalIgnoreCase)
                                                ? "image/webp"
                                                : "image/jpeg";
                                        dataUri = $"data:{artMime};base64,{Convert.ToBase64String(artBytes)}";
                                    }
                                    catch { }
                                }
                            }
                        }
                        catch { }
                        if (dataUri != null)
                        {
                            var artOpts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
                            SafeSendWebMessage(JsonSerializer.Serialize(new { type = "artwork", gameId = artGameId, dataUri }, artOpts));
                        }
                    }
                    else if (action == "remove-deep-override")
                    {
                        string id = doc.RootElement.GetProperty("gameId").GetString()!;
                        var cur = SCSKiller.Linux.Core.SettingsManager.Load();
                        var updated = cur.WithoutDeepBakeMode(id);
                        SCSKiller.Linux.Core.SettingsManager.Save(updated);
                        AppLog.Write($"[settings] cleared Deep Bake override for {id}");
                        await SendCurrentStateAsync(waitIfBusy: true);
                    }
                    else if (action == "clear-recorder-override")
                    {
                        string id = doc.RootElement.GetProperty("gameId").GetString()!;
                        SCSKiller.Linux.Core.SettingsManager.SetGameAutoRecordOptOut(id, optOut: false);
                        AppLog.Write($"[recorder] cleared auto-record override for {id}");
                        // The state push re-scans, and EnrichGamesWithCacheStateAsync will
                        // re-install the recorder if AutoRecordAllGames is on and the game
                        // is no longer in DisabledAutoRecordGameIds.
                        await SendCurrentStateAsync(waitIfBusy: true);
                    }
                    else if (action == "reset-deep-overrides")
                    {
                        var cur = SCSKiller.Linux.Core.SettingsManager.Load();
                        if (cur.DeepBakeModePerGame != null && cur.DeepBakeModePerGame.Count > 0)
                        {
                            var cleared = cur with { DeepBakeModePerGame = new Dictionary<string, string>(StringComparer.Ordinal) };
                            SCSKiller.Linux.Core.SettingsManager.Save(cleared);
                            AppLog.Write($"[settings] cleared {cur.DeepBakeModePerGame.Count} per-game Deep Bake override(s)");
                        }
                        await SendCurrentStateAsync(waitIfBusy: true);
                    }
                    else if (action == "debug-log")
                    {
                        if (doc.RootElement.TryGetProperty("message", out var dbgMsg))
                            AppLog.Write($"[ui] {dbgMsg.GetString()}");
                    }
                    else if (action == "set-settings-tab")
                    {
                        if (doc.RootElement.TryGetProperty("tab", out var tabProp) && tabProp.ValueKind == JsonValueKind.String)
                        {
                            var requestedTab = tabProp.GetString()?.ToLowerInvariant();
                            if (requestedTab == "basic" || requestedTab == "advanced")
                            {
                                try
                                {
                                    var cur = SCSKiller.Linux.Core.SettingsManager.Load();
                                    var upd = cur with { SettingsTab = requestedTab };
                                    SCSKiller.Linux.Core.SettingsManager.Save(upd);
                                    AppLog.Write($"[set-settings-tab] saved SettingsTab={requestedTab}");
                                }
                                catch (Exception ex)
                                {
                                    AppLog.Write($"[set-settings-tab] error: {ex.Message}");
                                }
                                await SendCurrentStateAsync(waitIfBusy: true);
                                return;
                            }
                            AppLog.Write($"[set-settings-tab] invalid tab value: {requestedTab}");
                        }
                        else
                        {
                            AppLog.Write("[set-settings-tab] no tab property in payload");
                        }
                    }
                    else if (action == "cancel-batch")
                    {
                        lock (batchLock)
                        {
                            batchCts?.Cancel();
                        }
                    }
                    else if (action == "clear-game")
                    {
                        string gameId = doc.RootElement.GetProperty("gameId").GetString()!;
                        var games = await gameManager.ScanAllGamesAsync(driverBackend);
                        var game = games.FirstOrDefault(g => g.Id == gameId);
                        if (game != null)
                        {
                            await driverBackend.ClearGameCacheAsync(game.Id, game.Source, game.PrefixPath);
                            gameManager.ClearGameState(game.Id);
                            InvalidateScanCache();
                            var _singleGameForClear = game!;
                            await Task.Run(() => RecorderManager.ClearCacheMetadata(_singleGameForClear));
                        }
                        await SendCurrentStateAsync(waitIfBusy: true);
                    }
                    else if (action == "clear-cache" || action == "clear-all")
                    {
                        await driverBackend.ClearAllCachesAsync();
                        gameManager.ClearAllGameStates();
                        InvalidateScanCache();
                        var _cacheClearGames = lastKnownGames;
                        await Task.Run(() => RecorderManager.ClearAllCacheMetadata(_cacheClearGames));
                        await SendCurrentStateAsync(waitIfBusy: true);
                    }
                    else if (action == "toggle-recorder")
                    {
                        string gameId = doc.RootElement.GetProperty("gameId").GetString()!;
                        var games = await gameManager.ScanAllGamesAsync(driverBackend);
                        var game = games.FirstOrDefault(g => g.Id == gameId);
                        if (game != null)
                        {
                            // Guard: the D3D12 recorder can't hook D3D11/D3D10/Vulkan games.
                            if (!game.RecorderInstalled)
                            {
                                var toggleApi = SCSKiller.Linux.Core.Models.DirectXDetector.Api.Unknown;
                                try
                                {
                                    if (!string.IsNullOrEmpty(game.ExecutablePath) && File.Exists(game.ExecutablePath))
                                        toggleApi = SCSKiller.Linux.Core.Models.DirectXDetector.DetectEnhanced(game.ExecutablePath, game.InstallPath);
                                }
                                catch { }
                                if (toggleApi != SCSKiller.Linux.Core.Models.DirectXDetector.Api.D3D12
                                    && toggleApi != SCSKiller.Linux.Core.Models.DirectXDetector.Api.Both)
                                {
                                    SafeSendWebMessage(JsonSerializer.Serialize(new
                                    {
                                        type = "error",
                                        gameId,
                                        message = $"The SilkyShaders recorder hooks D3D12 pipeline creation. " +
                                                  $"This game uses {toggleApi} and can't be recorded yet. " +
                                                  $"Static-analysis compilation still works for this game."
                                    }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
                                    await SendCurrentStateAsync(waitIfBusy: true);
                                    return;
                                }
                            }

string? error = null;
                            try
                            {
                                if (game.RecorderInstalled)
                                {
                                    // Preserve CSV/event metrics before uninstall deletes the CSV.
                                    var beforeUninstall = RecorderManager.GetRecordingSnapshot(game);

                                    RecorderManager.Uninstall(game);
                                    SCSKiller.Linux.Core.SettingsManager.SetGameAutoRecordOptOut(game.Id, optOut: true);

                                    // Uninstall imports the inbox DB. Read the database totals again afterwards.
                                    var afterUninstall = RecorderManager.GetRecordingSnapshot(game);
                                    var finishedSnapshot = afterUninstall with
                                    {
                                        NewCreationEvents = beforeUninstall.NewCreationEvents,
                                        KnownCreationEvents = beforeUninstall.KnownCreationEvents,
                                        CsvBytes = beforeUninstall.CsvBytes
                                    };

                                    SendRecordingUpdate(game, finishedSnapshot, isRecording: false);
                                }
                                else
                                {
                                    RecorderManager.Install(game);
                                    SCSKiller.Linux.Core.SettingsManager.SetGameAutoRecordOptOut(game.Id, optOut: false);

                                    var activeSnapshot = RecorderManager.GetRecordingSnapshot(game);
                                    SendRecordingUpdate(game, activeSnapshot, isRecording: true);
                                    TryShowNotification($"{game.Name} — recording on", "Play normally; pipelines are being captured for the next compile.", "low");
                                }
                            }
                            catch (Exception ex) { error = ex.Message; }
                            if (error != null)
                                SafeSendWebMessage(JsonSerializer.Serialize(new { type = "error", gameId, message = error }));
                            InvalidateScanCache();
                        }
                        await SendCurrentStateAsync(waitIfBusy: true);
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Write($"Error handling UI message: {ex.Message}");
                }
            });
        });

        // Loop initial dispatch until UI acknowledges receipt
        Task.Run(async () =>
        {
            for (int i = 0; i < 5 && !clientAcknowledged; i++)
            {
                await Task.Delay(300 + (i * 200));
                if (!clientAcknowledged)
                {
                    await SendCurrentStateAsync();
                }
            }
        });

        window.LoadRawString(UiAssets.GetHtml());
        window.WaitForClose();
        configWatchCts.Cancel();
    }
}
