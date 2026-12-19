namespace SCSKiller.Linux.Core;

/// <summary>SilkyShaders's data folder (~/.local/share/shaderless). The first use moves the folder of builds from before the
/// rename (~/.local/share/scskiller-linux) there, recordings, plans and prefixes included.</summary>
public static class AppPaths
{
    public const string AppName = "SilkyShaders";

    /// <summary>The app's version (set once, in SCSKiller.Linux.Core.csproj), e.g. "0.1.1-beta".</summary>
    public static string Version { get; } =
        (typeof(AppPaths).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion ?? "dev")
        .Split('+')[0];
    static readonly Lazy<string> _dataDir = new(Resolve);
    public static string DataDir => _dataDir.Value;

    static AppPaths()
    {
        try { MigrateCacheFolder(); } catch { }
    }

    static string Resolve()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var share = GetXdgDataHome(home);
        var newDir = Path.Combine(share, "silkshaders");
        var shaderlessDir = Path.Combine(share, "shaderless");
        var scsDir = Path.Combine(share, "scskiller-linux");
        try
        {
            if (!Directory.Exists(newDir))
            {
                if (Directory.Exists(shaderlessDir))
                    Directory.Move(shaderlessDir, newDir);
                else if (Directory.Exists(scsDir))
                    Directory.Move(scsDir, newDir);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Directory.Exists(newDir) ? newDir : shaderlessDir;
        }
        Directory.CreateDirectory(newDir);
        return newDir;
    }

    static void MigrateCacheFolder()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var cacheHome = GetXdgCacheHome(home);
        var newCacheDir = Path.Combine(cacheHome, "silkshaders");
        var shaderlessCache = Path.Combine(cacheHome, "shaderless");
        if (!Directory.Exists(newCacheDir) && Directory.Exists(shaderlessCache))
        {
            try { Directory.Move(shaderlessCache, newCacheDir); } catch { }
        }
    }

    public static string GetXdgDataHome(string? homeOverride = null, string? xdgDataOverride = null)
    {
        string? env = xdgDataOverride ?? Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        if (!string.IsNullOrWhiteSpace(env))
            return env.Trim();

        string home = homeOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(home, ".local", "share");
    }

    public static string GetXdgConfigHome(string? homeOverride = null, string? xdgConfigOverride = null)
    {
        string? env = xdgConfigOverride ?? Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        if (!string.IsNullOrWhiteSpace(env))
            return env.Trim();

        string home = homeOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(home, ".config");
    }

    public static string GetXdgCacheHome(string? homeOverride = null, string? xdgCacheOverride = null)
    {
        string? env = xdgCacheOverride ?? Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
        if (!string.IsNullOrWhiteSpace(env))
            return env.Trim();

        string home = homeOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(home, ".cache");
    }

    public static string GetCanonicalPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return string.Empty;
        try
        {
            string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            var parts = full.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
            string current = Path.DirectorySeparatorChar.ToString();
            foreach (var part in parts)
            {
                string next = Path.Combine(current, part);
                if (Directory.Exists(next))
                {
                    var di = new DirectoryInfo(next);
                    if (di.LinkTarget != null)
                    {
                        var target = Directory.ResolveLinkTarget(next, returnFinalTarget: true);
                        if (target != null)
                        {
                            current = target.FullName;
                            continue;
                        }
                    }
                }
                else if (File.Exists(next))
                {
                    var fi = new FileInfo(next);
                    if (fi.LinkTarget != null)
                    {
                        var target = File.ResolveLinkTarget(next, returnFinalTarget: true);
                        if (target != null)
                        {
                            current = target.FullName;
                            continue;
                        }
                    }
                }
                current = next;
            }
            return Path.TrimEndingDirectorySeparator(current);
        }
        catch
        {
            return Path.TrimEndingDirectorySeparator(path);
        }
    }
}
