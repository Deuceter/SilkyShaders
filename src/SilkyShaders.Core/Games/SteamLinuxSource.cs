// native: linux64 ELF wins over root .exe launcher stub
// native Linux (Stage 1+2): platform, api, gpu backend
using SCSKiller.Linux.Core.Models;
using System.Text.RegularExpressions;

namespace SCSKiller.Linux.Core.Games;

public class SteamLinuxSource : IGameSource
{
    private readonly string? _homeOverride;
    private readonly string? _xdgDataOverride;

    // Steam CDN artwork fallback: local librarycache often has only logo.png or
    // tiny stubs for content-addressed titles (e.g. Insurgency 581320). Valve
    // serves the exact portrait cover the Steam client shows at a public CDN.
    // Fire-and-forget download to <cache>/steam-artwork/<appid>.jpg on first
    // encounter; next scan picks it up. Dedupe with 5-minute TTL so a failed
    // download doesn't retry every 3s.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, DateTime> _steamArtworkDownloadAttempts = new(StringComparer.Ordinal);
    private static readonly System.Net.Http.HttpClient _artworkHttp = new() { Timeout = TimeSpan.FromSeconds(10) };

    private static string SteamArtworkCachePath(string appId)
    {
        string cacheHome = SCSKiller.Linux.Core.AppPaths.GetXdgCacheHome();
        return Path.Combine(cacheHome, "silkshaders", "steam-artwork", appId + ".jpg");
    }

    private static void QueueSteamArtworkDownload(string appId)
    {
        if (_steamArtworkDownloadAttempts.TryGetValue(appId, out var last))
        {
            if ((DateTime.UtcNow - last) < TimeSpan.FromMinutes(5)) return;
        }
        _steamArtworkDownloadAttempts[appId] = DateTime.UtcNow;
        _ = Task.Run(async () =>
        {
            try
            {
                string cachePath = SteamArtworkCachePath(appId);
                if (File.Exists(cachePath) && new FileInfo(cachePath).Length > 0) return;
                Directory.CreateDirectory(Path.GetDirectoryName(cachePath)!);
                string[] urls =
                {
                    $"https://steamcdn-a.akamaihd.net/steam/apps/{appId}/library_600x900_2x.jpg",
                    $"https://steamcdn-a.akamaihd.net/steam/apps/{appId}/library_600x900.jpg",
                    $"https://steamcdn-a.akamaihd.net/steam/apps/{appId}/header.jpg",
                };
                foreach (var url in urls)
                {
                    try
                    {
                        byte[] bytes = await _artworkHttp.GetByteArrayAsync(url);
                        if (bytes != null && bytes.Length > 10_000)
                        {
                            string tmp = cachePath + ".tmp";
                            await File.WriteAllBytesAsync(tmp, bytes);
                            File.Move(tmp, cachePath, overwrite: true);
                            Console.Error.WriteLine($"[steam-art] {appId} CDN downloaded from {Path.GetFileName(url)} ({bytes.Length} bytes)");
                            return;
                        }
                    }
                    catch (System.Net.Http.HttpRequestException) { continue; }
                    catch (TaskCanceledException) { continue; }
                }
                Console.Error.WriteLine($"[steam-art] {appId} CDN download failed (all endpoints returned nothing or errored)");
            }
            catch (Exception ex)
            {
                try { Console.Error.WriteLine($"[steam-art] {appId} CDN download error: {ex.Message}"); } catch { }
            }
        });
    }

    public SteamLinuxSource(string? homeDir = null, string? xdgDataHome = null)
    {
        _homeOverride = homeDir;
        _xdgDataOverride = xdgDataHome;
    }

    public GameSource SourceType => GameSource.Steam;

    public async Task<IReadOnlyList<GameInfo>> DiscoverGamesAsync(CancellationToken cancellationToken = default)
    {
        var diag = await DiagnoseAsync(cancellationToken);
        return diag.DiscoveredGames;
    }

    public async Task<SourceDiagnostic> DiagnoseAsync(CancellationToken cancellationToken = default)
    {
        return await Task.Run(() =>
        {
            var checkedPaths = new List<CheckedPathInfo>();
            var discovered = new List<GameInfo>();
            var skipped = new List<SkippedItemInfo>();
            string? topError = null;

            try
            {
                string home = _homeOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                string xdgData = AppPaths.GetXdgDataHome(home, _xdgDataOverride);
                string defaultData = Path.Combine(home, ".local", "share");

                var candidateRoots = new List<(string Path, string Description, bool IsFlatpak)>();
                if (!string.Equals(AppPaths.GetCanonicalPath(xdgData), AppPaths.GetCanonicalPath(defaultData), StringComparison.Ordinal))
                {
                    candidateRoots.Add((Path.Combine(xdgData, "Steam"), "Native Steam ($XDG_DATA_HOME/Steam)", false));
                }

                candidateRoots.AddRange(new[]
                {
                    (Path.Combine(home, ".local", "share", "Steam"), "Native Steam (~/.local/share/Steam)", false),
                    (Path.Combine(home, ".steam", "steam"), "Native Steam symlink (~/.steam/steam)", false),
                    (Path.Combine(home, ".steam", "root"), "Native Steam symlink (~/.steam/root)", false),
                    (Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam"), "Flatpak Steam (~/.var/app/com.valvesoftware.Steam/.local/share/Steam)", true),
                    (Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", "data", "Steam"), "Flatpak Steam symlink (~/.var/app/com.valvesoftware.Steam/data/Steam)", true)
                });

                var activeRoots = new List<(string Root, bool IsFlatpak)>();
                var seenCanonicalRoots = new HashSet<string>(StringComparer.Ordinal);

                foreach (var candidate in candidateRoots)
                {
                    bool exists = Directory.Exists(candidate.Path);
                    checkedPaths.Add(new CheckedPathInfo(candidate.Path, candidate.Description, exists, candidate.IsFlatpak));
                    if (!exists) continue;

                    string canonical = AppPaths.GetCanonicalPath(candidate.Path);
                    if (seenCanonicalRoots.Add(canonical))
                    {
                        activeRoots.Add((candidate.Path, candidate.IsFlatpak));
                    }
                }

                foreach (var (steamRoot, isFlatpak) in activeRoots)
                {
                    var libraryFolders = new List<string> { steamRoot };
                    var seenCanonicalLibraries = new HashSet<string>(StringComparer.Ordinal)
                    {
                        AppPaths.GetCanonicalPath(steamRoot)
                    };

                    string vdfPath = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
                    bool vdfExists = File.Exists(vdfPath);
                    checkedPaths.Add(new CheckedPathInfo(
                        vdfPath,
                        isFlatpak ? "Flatpak Steam libraryfolders.vdf" : "Native Steam libraryfolders.vdf",
                        vdfExists,
                        isFlatpak));

                    if (vdfExists)
                    {
                        try
                        {
                            var content = File.ReadAllText(vdfPath);
                            var matches = Regex.Matches(content, @"""path""\s+""([^""]+)""");
                            foreach (Match m in matches)
                            {
                                if (m.Groups.Count <= 1) continue;
                                string rawLib = m.Groups[1].Value.Replace(@"\\", "/");
                                bool libExists = Directory.Exists(rawLib);
                                string canonicalLib = AppPaths.GetCanonicalPath(rawLib);
                                if (seenCanonicalLibraries.Add(canonicalLib))
                                {
                                    checkedPaths.Add(new CheckedPathInfo(
                                        rawLib,
                                        isFlatpak ? "Flatpak Steam library folder" : "Steam library folder",
                                        libExists,
                                        isFlatpak));
                                    if (libExists)
                                    {
                                        libraryFolders.Add(rawLib);
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            skipped.Add(new SkippedItemInfo("libraryfolders.vdf", vdfPath, $"Unreadable VDF: {ex.Message}", isFlatpak));
                        }
                    }

                    var seenAppIdsInScope = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                    foreach (var library in libraryFolders)
                    {
                        string steamapps = Path.Combine(library, "steamapps");
                        if (!Directory.Exists(steamapps)) continue;

                        string[] manifestFiles;
                        try
                        {
                            manifestFiles = Directory.GetFiles(steamapps, "appmanifest_*.acf");
                        }
                        catch (Exception ex)
                        {
                            skipped.Add(new SkippedItemInfo("steamapps", steamapps, $"Cannot enumerate manifests: {ex.Message}", isFlatpak));
                            continue;
                        }

                        foreach (var manifest in manifestFiles)
                        {
                            try
                            {
                                var text = File.ReadAllText(manifest);
                                string? appId = Regex.Match(text, @"""appid""\s+""([^""]+)""").Groups[1].Value;
                                string? name = Regex.Match(text, @"""name""\s+""([^""]+)""").Groups[1].Value;
                                string? installDir = Regex.Match(text, @"""installdir""\s+""([^""]+)""").Groups[1].Value;

                                if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(installDir))
                                {
                                    skipped.Add(new SkippedItemInfo(Path.GetFileName(manifest), manifest, "Manifest missing appid or installdir", isFlatpak));
                                    continue;
                                }

                                string displayLabel = string.IsNullOrWhiteSpace(name) ? $"{installDir} ({appId})" : $"{name} ({appId})";

                                // Skip Steam runtimes and common redistributables
                                if (installDir.StartsWith("SteamLinuxRuntime", StringComparison.OrdinalIgnoreCase) ||
                                    installDir.StartsWith("Proton", StringComparison.OrdinalIgnoreCase) ||
                                    installDir.Equals("Steamworks Shared", StringComparison.OrdinalIgnoreCase))
                                {
                                    skipped.Add(new SkippedItemInfo(displayLabel, manifest, "Steam runtime / Proton compatibility tool", isFlatpak));
                                    continue;
                                }

                                if (!seenAppIdsInScope.Add(appId))
                                {
                                    continue;
                                }

                                string gamePath = Path.Combine(steamapps, "common", installDir);
                                if (!Directory.Exists(gamePath))
                                {
                                    skipped.Add(new SkippedItemInfo(displayLabel, gamePath, "Game install directory missing on disk", isFlatpak));
                                    continue;
                                }

                                string prefixPath = Path.Combine(steamapps, "compatdata", appId, "pfx");
                                if (!Directory.Exists(prefixPath))
                                {
                                    string rootPrefix = Path.Combine(steamRoot, "steamapps", "compatdata", appId, "pfx");
                                    prefixPath = Directory.Exists(rootPrefix) ? rootPrefix : string.Empty;
                                }

                                string? exe = GameEngineDetector.FindExecutable(gamePath);
                                var (engine, estimatedShaders) = GameEngineDetector.Detect(gamePath);

                                if (string.IsNullOrEmpty(exe) && engine != GameEngine.Dagor)
                                {
                                    skipped.Add(new SkippedItemInfo(displayLabel, gamePath, "No Windows .exe found (Linux native build or empty folder)", isFlatpak));
                                    continue;
                                }

                                // native Linux (Stage 1+2): the Dagor exception above lets a
                                // native game reach here with exe == null. Detect the platform
                                // (which should be NativeLinux for this path) and the graphics
                                // API so the card and downstream logic know what kind of game
                                // this is. Detection is conservative: Unknown is fine, and the
                                // defaults keep every other game on the Windows path.
                                GamePlatform platform = GamePlatform.Windows;
                                GraphicsApi graphicsApi = GraphicsApi.Unknown;
                                GpuBackend gpuBackend = GpuBackend.Unknown;
                                // native: DetectNativePlatform is authoritative and runs
                                // unconditionally. If it reports NativeLinux, the root .exe
                                // is a Windows launcher stub (Gaijin downloader etc.) and
                                // must not be kept as ExecutablePath — no consumer needs
                                // a stub, and keeping it prevents the Dagor exception from
                                // recognising the game as exe-less.
                                try
                                {
                                    platform = GameEngineDetector.DetectNativePlatform(gamePath);
                                    if (platform == GamePlatform.NativeLinux)
                                    {
                                        graphicsApi = GameEngineDetector.DetectNativeGraphicsApi(gamePath);
                                        gpuBackend = GameEngineDetector.DetectGpuBackend();
                                        if (!string.IsNullOrEmpty(exe))
                                        {
                                            Console.Error.WriteLine($"[native] {displayLabel}: dropping Windows launcher stub '{Path.GetFileName(exe)}' (game is native Linux)");
                                            exe = null;
                                        }
                                    }
                                }
                                catch { }

                               // var (engine, estimatedShaders) = GameEngineDetector.Detect(gamePath);

                                // Locate banner artwork (multi-layout tolerant probe;
                                // CDN fallback is a separate future patch).
                                string banner = ResolveSteamArtwork(steamRoot, appId) ?? string.Empty;

                                string gameId = isFlatpak ? $"flatpak_{appId}" : appId;

                                discovered.Add(new GameInfo(
                                    Id: gameId,
                                    Name: string.IsNullOrWhiteSpace(name) ? installDir : name,
                                    Source: GameSource.Steam,
                                    InstallPath: gamePath,
                                    ExecutablePath: exe,
                                    PrefixPath: string.IsNullOrEmpty(prefixPath) ? null : prefixPath,
                                    BannerPath: string.IsNullOrEmpty(banner) ? null : banner,
                                    Engine: engine,
                                    State: CacheState.NeedsCompilation,
                                    TotalShadersEstimated: estimatedShaders,
                                    CompiledShadersCount: 0,
                                    LastCompiledAt: null,
                                    IsFlatpak: isFlatpak,
                                    Platform: platform,
                                    GraphicsApi: graphicsApi,
                                    GpuBackend: gpuBackend
                                ));
                            }
                            catch (Exception ex)
                            {
                                skipped.Add(new SkippedItemInfo(Path.GetFileName(manifest), manifest, $"Manifest parse error: {ex.Message}", isFlatpak));
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                topError = ex.Message;
            }

            return new SourceDiagnostic(GameSource.Steam, checkedPaths, discovered, skipped, topError);
        }, cancellationToken);
    }

    /// <summary>Resolves the best available Steam library artwork for an app. Priority:
    /// (1) CDN cache from a previous download — portrait 2:3, exact cover Steam shows;
    /// (2) local portrait candidates — same image Steam itself cached;
    /// (3) local wide (header/capsule) — correct game, wrong aspect, triggers CDN upgrade;
    /// (4) recursive content-addressed subdirs — logo or other asset, triggers CDN upgrade;
    /// (5) nothing — triggers CDN download, returns null this scan (card shows blank).
    /// Frontend crops to 167x167 regardless.</summary>
    private static string? ResolveSteamArtwork(string steamRoot, string appId)
    {
        // Priority 1: CDN cache from a previous download attempt (portrait 2:3).
        string cdnCache = SteamArtworkCachePath(appId);
        try { if (File.Exists(cdnCache) && new FileInfo(cdnCache).Length > 0) return cdnCache; } catch { }

        string libraryCache = Path.Combine(steamRoot, "appcache", "librarycache");
        if (!Directory.Exists(libraryCache))
        {
            QueueSteamArtworkDownload(appId);
            return null;
        }

        // Priority 2: local portrait — same image Steam shows. No CDN needed.
        string[] portraitCandidates =
        {
            Path.Combine(libraryCache, appId, "library_600x900_2x.jpg"),
            Path.Combine(libraryCache, appId, "library_600x900.jpg"),
            Path.Combine(libraryCache, $"{appId}_library_600x900_2x.jpg"),
            Path.Combine(libraryCache, $"{appId}_library_600x900.jpg"),
        };
        foreach (var c in portraitCandidates)
        {
            try { if (File.Exists(c) && new FileInfo(c).Length > 0) return c; }
            catch { }
        }

        // Priority 3: local wide — correct game but 2.14:1 aspect. Return it now,
        // queue CDN portrait for the next scan to improve the card layout.
        string[] wideCandidates =
        {
            Path.Combine(libraryCache, appId, "header.jpg"),
            Path.Combine(libraryCache, $"{appId}_header.jpg"),
            Path.Combine(libraryCache, appId, "library_capsule.jpg"),
            Path.Combine(libraryCache, $"{appId}_library_capsule.jpg"),
        };
        foreach (var c in wideCandidates)
        {
            try
            {
                if (File.Exists(c) && new FileInfo(c).Length > 0)
                {
                    QueueSteamArtworkDownload(appId);
                    return c;
                }
            }
            catch { }
        }

        // Priority 4: recursive content-addressed subdirs. Insurgency 581320 has
        // only logo.png (173KB) here — return it as a stopgap and queue CDN upgrade.
        string appDir = Path.Combine(libraryCache, appId);
        if (Directory.Exists(appDir))
        {
            string? bestNonLogo = null;
            long bestNonLogoSize = 0;
            string? bestLogo = null;
            long bestLogoSize = 0;
            try
            {
                foreach (var f in Directory.EnumerateFiles(appDir, "*", SearchOption.AllDirectories))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext != ".jpg" && ext != ".jpeg" && ext != ".png" && ext != ".webp") continue;
                    try
                    {
                        long len = new FileInfo(f).Length;
                        if (len < 10_000) continue;
                        string name = Path.GetFileNameWithoutExtension(f).ToLowerInvariant();
                        bool isLogo = name.Contains("logo");
                        if (isLogo)
                        {
                            if (len > bestLogoSize) { bestLogo = f; bestLogoSize = len; }
                        }
                        else
                        {
                            if (len > bestNonLogoSize) { bestNonLogo = f; bestNonLogoSize = len; }
                        }
                    }
                    catch { }
                }
            }
            catch { }
            string? fallback = bestNonLogo ?? bestLogo;
            if (fallback != null)
            {
                try { Console.Error.WriteLine($"[steam-art] {appId} fallback -> {Path.GetFileName(fallback)} ({new FileInfo(fallback).Length} bytes)"); } catch { }
                QueueSteamArtworkDownload(appId);
                return fallback;
            }
        }

        // Priority 5: nothing local — queue CDN download, return null this scan.
        QueueSteamArtworkDownload(appId);
        return null;
    }
}
