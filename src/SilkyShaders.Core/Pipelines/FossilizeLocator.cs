namespace SCSKiller.Linux.Core.Pipelines;

public sealed record FossilizeToolPaths(
    string MergeDb,
    string List,
    string Replay,
    string Directory);

public static class FossilizeLocator
{
    // Resolution: a full CLI toolchain (fossilize-merge-db + fossilize-list
    // + fossilize-replay) is preferred because FossilizeReplayRunner passes
    // CLI flags (--timeout-seconds, --progress, --replayer-cache) that are
    // tested against the dev/distro build. Steam's bundled fossilize_replay
    // is an older binary whose flag support varies, so it is used only as a
    // per-tool fallback for `replay` when no full toolchain is present.
    // A typical end user has no dev build and no distro fossilize package,
    // but Steam always ships fossilize_replay — so the fallback keeps the
    // replay working for them.
    public static FossilizeToolPaths? FindTools()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string appDir = Environment.GetEnvironmentVariable("APPDIR") ?? string.Empty;

        // Fixed data-dir path: independent of AppContext.BaseDirectory.
        // Works the same under dotnet run, a published binary, or an AppImage.
        // Created by the app on first run (or by the installer script).
        string dataDirTools = Path.Combine(
            SCSKiller.Linux.Core.AppPaths.DataDir,
            "tools", "fossilize", "linux-x64");

        // Bundled dirs next to the binary. These are the App's output/publish
        // dirs; the tools are copied there by the csproj ItemGroup.
        var bundledDirs = new List<string>
        {
            dataDirTools,
            Path.Combine(AppContext.BaseDirectory, "tools", "fossilize", "linux-x64"),
            Path.Combine(AppContext.BaseDirectory, "tools", "fossilize"),
            Path.Combine(AppContext.BaseDirectory, "fossilize"),
        };

        // First pass: bundled dirs must contain all three tools together.
        foreach (string dir in bundledDirs)
        {
            try
            {
                string full = Path.GetFullPath(dir);
                string merge = Path.Combine(full, "fossilize-merge-db");
                string list = Path.Combine(full, "fossilize-list");
                string replay = Path.Combine(full, "fossilize-replay");
                if (File.Exists(merge) && File.Exists(list) && File.Exists(replay))
                    return new FossilizeToolPaths(merge, list, replay, full);
            }
            catch { }
        }

        // Second pass: external dev build, then system packages / PATH.
        // Handles both the old ~/Development and the renamed ~/Development-Renamed
        // locations, in case the tools are not bundled.
        var toolchainDirs = new List<string>
        {
            Path.Combine(home, "Development-Renamed", "Fossilize", "out", "build", "linux-release", "cli"),
            Path.Combine(home, "Development", "Fossilize", "out", "build", "linux-release", "cli"),
            Path.Combine(AppContext.BaseDirectory, "..", "tools", "fossilize"),
            Path.Combine(appDir, "usr", "bin"),
            "/usr/bin",
            "/usr/local/bin"
        };
        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(pathEnv))
            toolchainDirs.AddRange(pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string candidate in toolchainDirs)
        {
            string dir;
            try { dir = Path.GetFullPath(candidate); }
            catch { continue; }
            if (!seen.Add(dir)) continue;

            string merge = Path.Combine(dir, "fossilize-merge-db");
            string list = Path.Combine(dir, "fossilize-list");
            string replay = Path.Combine(dir, "fossilize-replay");
            if (File.Exists(merge) && File.Exists(list) && File.Exists(replay))
                return new FossilizeToolPaths(merge, list, replay, dir);
        }

        // Third pass: per-tool resolution. Merge/list from toolchain dirs,
        // replay from toolchain, then Steam as an optional last resort.
        // This is the end-user case: no dev build, no distro package, but
        // Steam's fossilize_replay is present.
        string? mergeTool = FindInDirs(toolchainDirs, "fossilize-merge-db");
        string? listTool = FindInDirs(toolchainDirs, "fossilize-list");
        string? replayTool = FindInDirs(toolchainDirs, "fossilize-replay")
            ?? FindInDirs(toolchainDirs, "fossilize_replay");

        if (replayTool == null)
        {
            var steamReplayCandidates = new[]
            {
                Path.Combine(home, ".local", "share", "Steam", "ubuntu12_64", "fossilize_replay"),
                Path.Combine(home, ".local", "share", "Steam", "steamrt64", "fossilize_replay"),
                Path.Combine(home, ".steam", "steam", "ubuntu12_64", "fossilize_replay"),
                Path.Combine(home, ".steam", "steam", "steamrt64", "fossilize_replay"),
                Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", "data", "Steam", "ubuntu12_64", "fossilize_replay"),
                Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", "data", "Steam", "steamrt64", "fossilize_replay"),
            };
            replayTool = steamReplayCandidates.FirstOrDefault(File.Exists);
        }

        if (mergeTool != null && listTool != null && replayTool != null)
        {
            string replayDir = Path.GetDirectoryName(Path.GetFullPath(replayTool)) ?? string.Empty;
            return new FossilizeToolPaths(mergeTool, listTool, replayTool, replayDir);
        }

        return null;
    }

    private static string? FindInDirs(IReadOnlyList<string> dirs, string fileName)
    {
        foreach (string dir in dirs)
        {
            try
            {
                string p = Path.Combine(Path.GetFullPath(dir), fileName);
                if (File.Exists(p)) return p;
            }
            catch { }
        }
        return null;
    }


    // Keep the older single-tool lookup for callers that only need Steam's replay binary.
    public static string? FindFossilizeReplay()
    {
        var tools = FindTools();
        if (tools != null) return tools.Replay;

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var candidates = new[]
        {
            "/usr/bin/fossilize-replay",
            "/usr/local/bin/fossilize-replay",
            "/usr/bin/fossilize_replay",
            Path.Combine(home, ".local", "share", "Steam", "ubuntu12_64", "fossilize_replay"),
            Path.Combine(home, ".local", "share", "Steam", "steamrt64", "fossilize_replay"),
            Path.Combine(home, ".steam", "steam", "ubuntu12_64", "fossilize_replay"),
            Path.Combine(home, ".steam", "steam", "steamrt64", "fossilize_replay"),
            Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", "data", "Steam", "ubuntu12_64", "fossilize_replay")
        };
        foreach (string path in candidates)
            if (File.Exists(path)) return path;

        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(pathEnv))
        {
            foreach (string directory in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                string replay = Path.Combine(directory, "fossilize-replay");
                if (File.Exists(replay)) return replay;
                replay = Path.Combine(directory, "fossilize_replay");
                if (File.Exists(replay)) return replay;
            }
        }

        return null;
    }
}
