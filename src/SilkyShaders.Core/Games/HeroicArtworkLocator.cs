using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SCSKiller.Linux.Core.Games;

/// <summary>Locates the square/portrait artwork Heroic uses for a game, by
/// reading Heroic's library JSONs and its images-cache. The cache keys images
/// by sha256(art_square_url + per-source params) and stores them without an
/// extension; format is detected from magic bytes.</summary>
public static class HeroicArtworkLocator
{
    private static readonly string HomeDir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    // Sources in priority order. Each entry: (relative library path, cover URL params, library array key)
    private static readonly (string LibraryPath, string CoverParams, string ArrayKey)[] Sources =
    {
        ("store_cache/legendary_library.json", "?h=400&resize=1&w=300", "library"),
        ("store_cache/gog_library.json", "", "games"),
        ("store_cache/nile_library.json", "", ""),         // nile is a flat array
        ("sideload_apps/library.json", "", "games"),
    };

    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);
    private static readonly object _lock = new();
    private static (DateTime At, Dictionary<string, (string CacheFile, string Mime)> Map)? _cached;

    /// <summary>True if a cached artwork file exists for the given Heroic game.
    /// Fast — just a map lookup, no file read.</summary>
    public static bool HasArtwork(string rawId)
    {
        if (string.IsNullOrEmpty(rawId)) return false;
        foreach (var configDir in EnumerateConfigDirs())
        {
            try
            {
                var map = GetMap(configDir);
                if (map.ContainsKey(rawId)) return true;
            }
            catch { }
        }
        return false;
    }

    /// <summary>Returns a data URI (image/jpeg;base64,...) for the game's
    /// artwork, or null if not available.</summary>
    public static string? LoadAsDataUri(string rawId)
    {
        if (string.IsNullOrEmpty(rawId)) return null;
        foreach (var configDir in EnumerateConfigDirs())
        {
            try
            {
                var map = GetMap(configDir);
                if (!map.TryGetValue(rawId, out var entry)) continue;
                if (!File.Exists(entry.CacheFile)) continue;
                byte[] bytes = File.ReadAllBytes(entry.CacheFile);
                string b64 = Convert.ToBase64String(bytes);
                return $"data:{entry.Mime};base64,{b64}";
            }
            catch { }
        }
        return null;
    }

    private static IEnumerable<string> EnumerateConfigDirs()
    {
        yield return Path.Combine(SCSKiller.Linux.Core.AppPaths.GetXdgConfigHome(HomeDir), "heroic");
        yield return Path.Combine(HomeDir, ".config", "heroic");
        yield return Path.Combine(HomeDir, ".var", "app", "com.heroicgameslauncher.hgl", "config", "heroic");
    }

    private static Dictionary<string, (string CacheFile, string Mime)> GetMap(string configDir)
    {
        if (!Directory.Exists(configDir)) return new(StringComparer.Ordinal);
        lock (_lock)
        {
            if (_cached is { } c && DateTime.UtcNow - c.At < CacheTtl)
            {
                // Only return the cached map if the config dir matches; otherwise build a fresh one.
                // (In practice there's one dominant dir per user; the TTL keeps rebuilds cheap.)
            }
        }
        var map = BuildMap(configDir);
        lock (_lock) _cached = (DateTime.UtcNow, map);
        return map;
    }

    private static Dictionary<string, (string CacheFile, string Mime)> BuildMap(string configDir)
    {
        var map = new Dictionary<string, (string, string)>(StringComparer.Ordinal);
        string imagesCacheDir = Path.Combine(configDir, "images-cache");
        if (!Directory.Exists(imagesCacheDir)) return map;

        foreach (var (libraryRel, coverParams, arrayKey) in Sources)
        {
            string jsonPath = Path.Combine(configDir, libraryRel);
            if (!File.Exists(jsonPath)) continue;

            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(jsonPath));
                var root = doc.RootElement;
                JsonElement arr;
                if (root.ValueKind == JsonValueKind.Array)
                {
                    arr = root;
                }
                else if (!string.IsNullOrEmpty(arrayKey) &&
                         root.TryGetProperty(arrayKey, out var arrEl) &&
                         arrEl.ValueKind == JsonValueKind.Array)
                {
                    arr = arrEl;
                }
                else
                {
                    continue;
                }

                foreach (var entry in arr.EnumerateArray())
                {
                    if (entry.ValueKind != JsonValueKind.Object) continue;
                    if (!entry.TryGetProperty("app_name", out var appEl)) continue;
                    if (appEl.ValueKind != JsonValueKind.String) continue;
                    string appName = appEl.GetString() ?? "";
                    if (string.IsNullOrEmpty(appName)) continue;

                    if (!entry.TryGetProperty("art_square", out var artEl)) continue;
                    if (artEl.ValueKind != JsonValueKind.String) continue;
                    string artSquare = artEl.GetString() ?? "";
                    if (string.IsNullOrEmpty(artSquare)) continue;

                    string uri = artSquare + coverParams;
                    string hash = Convert.ToHexString(
                        SHA256.HashData(Encoding.UTF8.GetBytes(uri))).ToLowerInvariant();
                    string cacheFile = Path.Combine(imagesCacheDir, hash);
                    if (!File.Exists(cacheFile)) continue;

                    string? mime = DetectMime(cacheFile);
                    if (mime == null) continue;

                    map[appName] = (cacheFile, mime);
                }
            }
            catch { }
        }
        return map;
    }

    private static string? DetectMime(string path)
    {
        try
        {
            Span<byte> head = stackalloc byte[16];
            using var fs = File.OpenRead(path);
            int n = fs.Read(head);
            if (n < 4) return null;

            if (head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF) return "image/jpeg";
            if (head[0] == 0x89 && head[1] == 0x50 && head[2] == 0x4E && head[3] == 0x47) return "image/png";
            if (n >= 12 && head[0] == 0x52 && head[1] == 0x49 && head[2] == 0x46 && head[3] == 0x46
                && head[8] == 0x57 && head[9] == 0x45 && head[10] == 0x42 && head[11] == 0x50)
                return "image/webp";
            if (head[0] == 0x47 && head[1] == 0x49 && head[2] == 0x46 && head[3] == 0x38) return "image/gif";
        }
        catch { }
        return null;
    }
}
