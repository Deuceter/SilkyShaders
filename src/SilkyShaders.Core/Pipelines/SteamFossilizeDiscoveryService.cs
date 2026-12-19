using System.Text.Json;
using System.Text.RegularExpressions;
using SCSKiller.Linux.Core.Games;
using SCSKiller.Linux.Core.Models;

namespace SCSKiller.Linux.Core.Pipelines;

public enum SteamFossilizeArchiveKind
{
    Unknown,
    PipelineArchive,
    ApplicationArchive,
    ReplayWhitelist,
    ReplayCache,
    PipelineArchiveShard,
    Other
}

public sealed record SteamFossilizeArchiveInfo(
    string Path,
    SteamFossilizeArchiveKind Kind,
    string BucketId,
    long SizeBytes,
    DateTime LastWriteTimeUtc);

public sealed record SteamFossilizeBucketInfo(
    string BucketId,
    string DirectoryPath,
    string? EngineName,
    int? EngineVersionMajor,
    int? EngineVersionMinor,
    int? VendorId,
    bool? DescriptorBuffer,
    bool? DescriptorHeap,
    bool? BufferDeviceAddress,
    IReadOnlyList<SteamFossilizeArchiveInfo> Archives);

public sealed record SteamFossilizeLibraryCacheInfo(
    string LibraryPath,
    string ShaderCachePath,
    string PipelineCachePath,
    IReadOnlyList<SteamFossilizeArchiveInfo> RootArchives,
    IReadOnlyList<SteamFossilizeBucketInfo> Buckets)
{
    public IEnumerable<SteamFossilizeArchiveInfo> Archives =>
        RootArchives.Concat(Buckets.SelectMany(bucket => bucket.Archives));
}

/// <summary>Read-only Steam Fossilize inventory. It never launches a process or writes to Steam data.</summary>
public sealed record SteamFossilizeInventory(
    string AppId,
    bool Eligible,
    string EligibilityNote,
    IReadOnlyList<SteamFossilizeLibraryCacheInfo> Libraries,
    IReadOnlyList<string> ReplayExecutables,
    IReadOnlyList<string> Warnings)
{
    public IEnumerable<SteamFossilizeArchiveInfo> Archives => Libraries.SelectMany(library => library.Archives);
    public int ArchiveCount => Archives.Count();
    public int BucketCount => Libraries.Sum(library => library.Buckets.Count);
}

/// <summary>
/// Discovers per-game Steam Fossilize archives, bucket metadata, and Steam's replay binary.
/// Selection policy and replay execution are deliberately left to later Backend B stages.
/// </summary>
public sealed class SteamFossilizeDiscoveryService
{
    private const string PipelineDirectoryName = "fozpipelinesv6";
    private static readonly Regex LibraryPathRegex = new(
        @"""path""\s+""([^""]+)""",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public SteamFossilizeInventory Discover(GameInfo game)
    {
        ArgumentNullException.ThrowIfNull(game);

        string appId = game.RawId;
        bool eligible = game.Source == GameSource.Steam
            && appId.Length > 0
            && appId.All(c => c >= '0' && c <= '9');
        string note = eligible
            ? "Steam game; Fossilize archive availability and Vulkan GPU compatibility determine replay eligibility."
            : game.Source != GameSource.Steam
                ? "Backend B targets Steam games only."
                : "The Steam application ID is missing or invalid.";

        var warnings = new List<string>();
        var libraries = new List<SteamFossilizeLibraryCacheInfo>();
        var replayExecutables = new List<string>();
        if (!eligible)
            return new SteamFossilizeInventory(appId, false, note, libraries, replayExecutables, warnings);

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrWhiteSpace(home))
            home = Environment.GetEnvironmentVariable("HOME") ?? string.Empty;

        var steamRoots = DiscoverSteamRoots(home);
        var libraryRoots = new List<string>();
        var seenLibraryRoots = new HashSet<string>(StringComparer.Ordinal);
        foreach (string root in steamRoots)
            AddDirectory(root, libraryRoots, seenLibraryRoots);
        AddInstallLibrary(game.InstallPath, libraryRoots, seenLibraryRoots);

        foreach (string root in steamRoots)
        {
            AddReplayExecutable(Path.Combine(root, "steamrt64", "fossilize_replay"), replayExecutables);
            AddReplayExecutable(Path.Combine(root, "ubuntu12_64", "fossilize_replay"), replayExecutables);

            string vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(vdf))
                continue;
            try
            {
                foreach (Match match in LibraryPathRegex.Matches(File.ReadAllText(vdf)))
                {
                    string path = match.Groups[1].Value.Replace(@"\\", "/");
                    if (path.Length > 0)
                        AddDirectory(path, libraryRoots, seenLibraryRoots);
                }
            }
            catch (Exception ex)
            {
                warnings.Add($"Could not read '{vdf}': {ex.Message}");
            }
        }

        var seenCaches = new HashSet<string>(StringComparer.Ordinal);
        foreach (string libraryRoot in libraryRoots)
        {
            try
            {
                string canonical = CanonicalPath(libraryRoot);
                if (!seenCaches.Add(canonical))
                    continue;
                string shaderCache = Path.Combine(libraryRoot, "steamapps", "shadercache", appId);
                if (!Directory.Exists(shaderCache))
                    continue;
                libraries.Add(ReadLibrary(libraryRoot, shaderCache, warnings));
            }
            catch (Exception ex)
            {
                warnings.Add($"Could not inspect Steam library '{libraryRoot}': {ex.Message}");
            }
        }

        if (libraries.Count == 0)
            warnings.Add($"No Steam shader-cache directory found for AppID {appId}.");
        if (!libraries.SelectMany(library => library.Archives).Any())
            warnings.Add($"No Fossilize .foz archives found for AppID {appId}.");
        if (replayExecutables.Count == 0)
            warnings.Add("No Steam-bundled fossilize_replay executable found.");

        return new SteamFossilizeInventory(
            appId, true, note, libraries, replayExecutables,
            warnings.Distinct(StringComparer.Ordinal).ToArray());
    }

    private static List<string> DiscoverSteamRoots(string home)
    {
        var roots = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(home))
            return roots;

        string xdgData;
        try { xdgData = AppPaths.GetXdgDataHome(home, null); }
        catch { xdgData = Path.Combine(home, ".local", "share"); }
        string defaultData = Path.Combine(home, ".local", "share");
        if (!SamePath(xdgData, defaultData))
            AddDirectory(Path.Combine(xdgData, "Steam"), roots, seen);

        string[] candidates =
        {
            Path.Combine(home, ".local", "share", "Steam"),
            Path.Combine(home, ".steam", "steam"),
            Path.Combine(home, ".steam", "root"),
            Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam"),
            Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", "data", "Steam")
        };
        foreach (string path in candidates)
            AddDirectory(path, roots, seen);
        return roots;
    }

    private static void AddInstallLibrary(string installPath, List<string> paths, HashSet<string> seen)
    {
        if (string.IsNullOrWhiteSpace(installPath))
            return;
        try
        {
            string full = Path.GetFullPath(installPath);
            string marker = Path.DirectorySeparatorChar + "steamapps" + Path.DirectorySeparatorChar + "common" + Path.DirectorySeparatorChar;
            int index = full.IndexOf(marker, StringComparison.Ordinal);
            if (index > 0)
                AddDirectory(full[..index], paths, seen);
        }
        catch { }
    }

    private static void AddDirectory(string path, List<string> paths, HashSet<string> seen)
    {
        try
        {
            if (Directory.Exists(path) && seen.Add(CanonicalPath(path)))
                paths.Add(Path.GetFullPath(path));
        }
        catch { }
    }

    private static SteamFossilizeLibraryCacheInfo ReadLibrary(
        string libraryRoot, string shaderCache, List<string> warnings)
    {
        string pipelineRoot = Path.Combine(shaderCache, PipelineDirectoryName);
        var rootArchives = ReadArchives(pipelineRoot, "root", warnings);
        var buckets = new List<SteamFossilizeBucketInfo>();
        if (Directory.Exists(pipelineRoot))
        {
            string[] directories;
            try { directories = Directory.GetDirectories(pipelineRoot); }
            catch (Exception ex)
            {
                warnings.Add($"Could not enumerate '{pipelineRoot}': {ex.Message}");
                directories = Array.Empty<string>();
            }

            foreach (string directory in directories.OrderBy(path => path, StringComparer.Ordinal))
            {
                var archives = ReadArchives(directory, BucketId(Path.GetFileName(directory)), warnings);
                string metadata = Path.Combine(directory, "bucket.json");
                if (archives.Count == 0 && !File.Exists(metadata))
                    continue;
                buckets.Add(ReadBucket(directory, metadata, archives, warnings));
            }
        }

        return new SteamFossilizeLibraryCacheInfo(
            Path.GetFullPath(libraryRoot), Path.GetFullPath(shaderCache),
            Path.GetFullPath(pipelineRoot), rootArchives, buckets);
    }

    private static List<SteamFossilizeArchiveInfo> ReadArchives(string directory, string bucketId, List<string> warnings)
    {
        var archives = new List<SteamFossilizeArchiveInfo>();
        if (!Directory.Exists(directory))
            return archives;
        try
        {
            foreach (string path in Directory.EnumerateFiles(directory, "*.foz").OrderBy(value => value, StringComparer.Ordinal))
            {
                try
                {
                    var file = new FileInfo(path);
                    archives.Add(new SteamFossilizeArchiveInfo(
                        file.FullName, Classify(file.Name), bucketId, file.Length, file.LastWriteTimeUtc));
                }
                catch (Exception ex) { warnings.Add($"Could not inspect '{path}': {ex.Message}"); }
            }
        }
        catch (Exception ex) { warnings.Add($"Could not enumerate '{directory}': {ex.Message}"); }
        return archives;
    }

    private static SteamFossilizeBucketInfo ReadBucket(
        string directory, string metadataPath, IReadOnlyList<SteamFossilizeArchiveInfo> archives,
        List<string> warnings)
    {
        string? engine = null;
        int? major = null, minor = null, vendor = null;
        bool? descriptorBuffer = null, descriptorHeap = null, bufferAddress = null;
        if (File.Exists(metadataPath))
        {
            try
            {
                using var json = JsonDocument.Parse(File.ReadAllText(metadataPath));
                JsonElement root = json.RootElement;
                engine = StringValue(root, "EngineName");
                major = IntValue(root, "EngineVersionMajor");
                minor = IntValue(root, "EngineVersionMinor");
                vendor = IntValue(root, "VendorID");
                descriptorBuffer = BoolValue(root, "DescriptorBuffer", "descriptorBuffer");
                descriptorHeap = BoolValue(root, "DescriptorHeap", "descriptorHeap");
                bufferAddress = BoolValue(root, "BufferDeviceAddress");
            }
            catch (Exception ex) { warnings.Add($"Could not parse '{metadataPath}': {ex.Message}"); }
        }
        return new SteamFossilizeBucketInfo(
            BucketId(Path.GetFileName(directory)), Path.GetFullPath(directory), engine,
            major, minor, vendor, descriptorBuffer, descriptorHeap, bufferAddress, archives);
    }

    private static string BucketId(string name) =>
        name.StartsWith("steamapprun_pipeline_cache.", StringComparison.OrdinalIgnoreCase)
            ? name["steamapprun_pipeline_cache.".Length..]
            : name;

    private static SteamFossilizeArchiveKind Classify(string fileName)
    {
        if (fileName.Equals("steam_pipeline_cache_whitelist.foz", StringComparison.OrdinalIgnoreCase))
            return SteamFossilizeArchiveKind.ReplayWhitelist;
        if (fileName.Equals("steamapp_pipeline_cache.foz", StringComparison.OrdinalIgnoreCase))
            return SteamFossilizeArchiveKind.ApplicationArchive;
        if (fileName.Equals("steam_pipeline_cache.foz", StringComparison.OrdinalIgnoreCase))
            return SteamFossilizeArchiveKind.PipelineArchive;
        if (fileName.StartsWith("replay_cache.", StringComparison.OrdinalIgnoreCase)
            || fileName.StartsWith("replay-cache.", StringComparison.OrdinalIgnoreCase))
            return SteamFossilizeArchiveKind.ReplayCache;
        if (Regex.IsMatch(
                fileName,
                @"^steamapprun_pipeline_cache\.[^.]+\.\d+\.foz$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            return SteamFossilizeArchiveKind.PipelineArchiveShard;
        return SteamFossilizeArchiveKind.Other;
    }

    private static void AddReplayExecutable(string path, List<string> executables)
    {
        try
        {
            if (File.Exists(path) && !executables.Contains(Path.GetFullPath(path), StringComparer.Ordinal))
                executables.Add(Path.GetFullPath(path));
        }
        catch { }
    }

    private static string? StringValue(JsonElement root, string name) =>
        TryProperty(root, name, out var value) ? value.ToString() : null;

    private static int? IntValue(JsonElement root, string name) =>
        TryProperty(root, name, out var value) && int.TryParse(value.ToString(), out int parsed) ? parsed : null;

    private static bool? BoolValue(JsonElement root, params string[] names)
    {
        foreach (string name in names)
        {
            if (!TryProperty(root, name, out var value))
                continue;
            if (value.ValueKind == JsonValueKind.True) return true;
            if (value.ValueKind == JsonValueKind.False) return false;
            if (bool.TryParse(value.ToString(), out bool parsed)) return parsed;
            if (int.TryParse(value.ToString(), out int number)) return number != 0;
        }
        return null;
    }

    private static bool TryProperty(JsonElement root, string name, out JsonElement value)
    {
        // Steam bucket metadata has appeared with fields at different object depths.
        // Search objects and arrays recursively, while keeping property matching
        // case-insensitive. This remains read-only and does not infer missing values.
        if (root.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in root.EnumerateObject())
            {
                if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }

            foreach (var property in root.EnumerateObject())
            {
                if (TryProperty(property.Value, name, out value))
                    return true;
            }
        }
        else if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in root.EnumerateArray())
            {
                if (TryProperty(item, name, out value))
                    return true;
            }
        }

        value = default;
        return false;
    }

    private static bool SamePath(string left, string right) =>
        string.Equals(CanonicalPath(left), CanonicalPath(right), StringComparison.Ordinal);

    private static string CanonicalPath(string path)
    {
        try { return AppPaths.GetCanonicalPath(path); }
        catch { return Path.GetFullPath(path); }
    }
}
