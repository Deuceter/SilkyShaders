using System.Collections.Concurrent;
using SCSKiller.Core.App;

namespace SCSKiller.Linux.Core.Games;

/// <summary>Memoized wrapper around <see cref="ScsKiller.IsOurProxy"/>. The underlying
/// call reads the entire d3d12.dll (~100 KB to ~2 MB) into memory on every invocation,
/// and the scan calls it 5-10x per game (IsInstalled, MigrateLegacyFiles, TryAutoInstall).
/// Cache keyed on (path, length, mtime): any write to the DLL — Install, a mod update,
/// an external tool — invalidates the entry naturally without explicit busting.
/// A 50-game scan drops from ~2,500 MB of raw I/O to a few MB with this in place.</summary>
public static class ProxyChecker
{
    private static readonly ConcurrentDictionary<string, (long Length, long Mtime, bool Ours)> _cache
        = new(StringComparer.OrdinalIgnoreCase);

    public static bool IsOurProxy(string dll)
    {
        try
        {
            var fi = new FileInfo(dll);
            if (!fi.Exists) return false;
            var (len, mtime) = (fi.Length, fi.LastWriteTimeUtc.Ticks);
            if (_cache.TryGetValue(dll, out var c) && c.Length == len && c.Mtime == mtime) return c.Ours;
            bool ours = ScsKiller.IsOurProxy(dll);
            _cache[dll] = (len, mtime, ours);
            return ours;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Forget a specific path (or all with null). Not required for the fast
    /// path — the mtime check catches any normal write. Provided for tests and for any
    /// future caller that wants to force a re-read after a copy that preserves mtime.</summary>
    public static void Invalidate(string? dll = null)
    {
        if (dll == null) _cache.Clear();
        else _cache.TryRemove(dll, out _);
    }
}
