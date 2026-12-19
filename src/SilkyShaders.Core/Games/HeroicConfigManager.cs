using System.Text.Json;
using System.Text.Json.Nodes;
using SCSKiller.Linux.Core.Models;

namespace SCSKiller.Linux.Core.Games;

public static class HeroicConfigManager
{
    private const string MesaKey = "MESA_SHADER_CACHE_DIR";
    private const string BackupSuffix = ".scskiller.bak";
    private const string TempSuffix = ".scskiller.tmp";

    private const string RadvPerftestKey = "RADV_PERFTEST";
    private const string RadvExperimentalKey = "RADV_EXPERIMENTAL";
    private const string DxilSpirvConfigKey = "DXIL_SPIRV_CONFIG";
    private const string MesaCacheStatsKey = "MESA_SHADER_CACHE_SHOW_STATS";
    private const string Vkd3dConfigKey = "VKD3D_CONFIG";
    private const string ProtonVkd3dHeapKey = "PROTON_VKD3D_HEAP";
    private const string WmmaRdna3Flag = "wmma_rdna3_workaround";

    private static readonly string[] ManagedRadvFlags =
        { "aco", "nircache", "dmashaders" };
    private static readonly string[] ManagedRadvExperimentalFlags =
        { "heap" };
    private static readonly string[] ManagedVkd3dFlags =
        { "descriptor_heap", "pipeline_library_app_cache" };

    public static bool SyncMesaShaderCacheDirectory(GameInfo game, bool enabled)
    {
        if (game.Source != GameSource.Heroic || string.IsNullOrWhiteSpace(game.RawId))
            return false;

        string? configPath = FindGameConfig(game);
        if (configPath == null)
            return false;

        try
        {
            var root = JsonNode.Parse(File.ReadAllText(configPath)) as JsonObject;
            if (root == null)
                return false;

            JsonArray? options = GetEnvironmentArray(root, enabled);
            if (options == null)
                return false;

            string cacheRoot = Path.Combine(
                AppPaths.GetXdgCacheHome(), "silkshaders", "heroic-mesa");
            string targetPath = Path.Combine(cacheRoot, game.Id);

            var matches = new List<int>();
            string? currentValue = null;

            for (int i = 0; i < options.Count; i++)
            {
                if (options[i] is JsonObject entry &&
                    string.Equals(ReadString(entry["key"]), MesaKey, StringComparison.Ordinal))
                {
                    matches.Add(i);
                    currentValue ??= ReadString(entry["value"]);
                }
            }

            if (enabled)
            {
                if (string.Equals(currentValue, targetPath, StringComparison.Ordinal) &&
                    matches.Count == 1)
                    return true;

                string backupPath = configPath + BackupSuffix;
                if (!File.Exists(backupPath))
                    File.Copy(configPath, backupPath);

                SetEnvironmentValue(options, matches, targetPath);
            }
            else
            {
                if (!IsShaderlessOwnedPath(currentValue, cacheRoot))
                    return true;

                string? originalValue = ReadOriginalMesaValue(configPath + BackupSuffix);
                if (originalValue == null)
                    RemoveEnvironmentValue(options, matches);
                else
                    SetEnvironmentValue(options, matches, originalValue);
            }

            return WriteAtomically(configPath, root);
        }
        catch
        {
            return false;
        }
    }

    public static bool SyncOptimizationEnvironmentVariables(GameInfo game, AppSettings settings, bool? selectedGpuIsRdna3)
    {
        if (game.Source != GameSource.Heroic || string.IsNullOrWhiteSpace(game.RawId))
            return false;

        string? configPath = FindGameConfig(game);
        if (configPath == null)
            return false;

        try
        {
            var root = JsonNode.Parse(File.ReadAllText(configPath)) as JsonObject;
            if (root == null)
                return false;

            string backupPath = configPath + BackupSuffix;

            JsonObject? baselineRoot = File.Exists(backupPath)
                ? JsonNode.Parse(File.ReadAllText(backupPath)) as JsonObject
                : root.DeepClone() as JsonObject;

            if (baselineRoot == null)
                return false;

            JsonArray? baselineOptions = GetEnvironmentArray(baselineRoot, false);
            JsonArray? options = GetEnvironmentArray(root, true);
            if (options == null)
                return false;

            var originalRadv = ReadEnvironmentFlags(baselineOptions, RadvPerftestKey);
            var originalExperimental = ReadEnvironmentFlags(baselineOptions, RadvExperimentalKey);
            var originalVkd3d = ReadEnvironmentFlags(baselineOptions, Vkd3dConfigKey);

            var radvFlags = new List<string> { "aco" };
            if (settings.EnableRadvNirCache || originalRadv.Contains("nircache"))
                radvFlags.Add("nircache");
            if (settings.EnableRadvDmaShaders || originalRadv.Contains("dmashaders"))
                radvFlags.Add("dmashaders");

            var experimentalFlags = new List<string>();
            if (settings.EnableVkd3dDescriptorHeap || originalExperimental.Contains("heap"))
                experimentalFlags.Add("heap");

            var dxilFlags = new List<string>();
            if (settings.EnableWmmaRdna3Workaround && selectedGpuIsRdna3 == true)
                dxilFlags.Add(WmmaRdna3Flag);

            var vkd3dFlags = new List<string>();
            if (settings.EnableVkd3dDescriptorHeap || originalVkd3d.Contains("descriptor_heap"))
                vkd3dFlags.Add("descriptor_heap");
            if (settings.EnableVkd3dPipelineLibraryAppCache || originalVkd3d.Contains("pipeline_library_app_cache"))
                vkd3dFlags.Add("pipeline_library_app_cache");

            bool changed = false;

            changed |= SyncFlagEnvironmentValue(
                options, RadvPerftestKey, ManagedRadvFlags, radvFlags);

            changed |= SyncFlagEnvironmentValue(
                options, RadvExperimentalKey, ManagedRadvExperimentalFlags, experimentalFlags);

            changed |= SyncFlagEnvironmentValue(
                options, DxilSpirvConfigKey, new[] { WmmaRdna3Flag }, dxilFlags);

            changed |= SyncScalarEnvironmentValue(
                options, MesaCacheStatsKey,
                settings.EnableMesaCacheStats
                    ? "true"
                    : ReadEnvironmentValue(baselineOptions, MesaCacheStatsKey));

            changed |= SyncFlagEnvironmentValue(
                options, Vkd3dConfigKey, ManagedVkd3dFlags, vkd3dFlags);

            changed |= SyncScalarEnvironmentValue(
                options, ProtonVkd3dHeapKey,
                settings.EnableVkd3dDescriptorHeap
                    ? "1"
                    : ReadEnvironmentValue(baselineOptions, ProtonVkd3dHeapKey));

            if (!changed)
                return true;

            if (!File.Exists(backupPath))
                File.Copy(configPath, backupPath);

            return WriteAtomically(configPath, root);
        }
        catch
        {
            return false;
        }
    }

    private static HashSet<string> ReadEnvironmentFlags(JsonArray? options, string key)
    {
        var flags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (options == null)
            return flags;

        foreach (JsonNode? node in options)
        {
            if (node is not JsonObject entry ||
                !string.Equals(ReadString(entry["key"]), key, StringComparison.Ordinal))
                continue;

            string? value = ReadString(entry["value"]);
            if (string.IsNullOrWhiteSpace(value))
                continue;

            foreach (string flag in value.Split(
                ",", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                flags.Add(flag);
        }

        return flags;
    }

    private static string? ReadEnvironmentValue(JsonArray? options, string key)
    {
        if (options == null)
            return null;

        foreach (JsonNode? node in options)
        {
            if (node is JsonObject entry &&
                string.Equals(ReadString(entry["key"]), key, StringComparison.Ordinal))
                return ReadString(entry["value"]);
        }

        return null;
    }

    private static bool SyncFlagEnvironmentValue(
        JsonArray options,
        string key,
        IEnumerable<string> managedFlags,
        IEnumerable<string> enabledManagedFlags)
    {
        var matches = new List<int>();
        var managed = new HashSet<string>(managedFlags, StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var merged = new List<string>();

        for (int i = 0; i < options.Count; i++)
        {
            if (options[i] is not JsonObject entry ||
                !string.Equals(ReadString(entry["key"]), key, StringComparison.Ordinal))
                continue;

            matches.Add(i);

            string? currentValue = ReadString(entry["value"]);
            if (string.IsNullOrWhiteSpace(currentValue))
                continue;

            foreach (string flag in currentValue.Split(
                ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!managed.Contains(flag) && seen.Add(flag))
                    merged.Add(flag);
            }
        }

        foreach (string flag in enabledManagedFlags)
        {
            if (seen.Add(flag))
                merged.Add(flag);
        }

        string? targetValue = merged.Count == 0 ? null : string.Join(",", merged);
        return SetEnvironmentValue(options, key, matches, targetValue);
    }

    private static bool SyncScalarEnvironmentValue(
        JsonArray options,
        string key,
        string? targetValue)
    {
        var matches = new List<int>();

        for (int i = 0; i < options.Count; i++)
        {
            if (options[i] is JsonObject entry &&
                string.Equals(ReadString(entry["key"]), key, StringComparison.Ordinal))
                matches.Add(i);
        }

        return SetEnvironmentValue(options, key, matches, targetValue);
    }

    private static bool SetEnvironmentValue(
        JsonArray options,
        string key,
        List<int> matches,
        string? value)
    {
        if (matches.Count == 0)
        {
            if (value == null)
                return false;

            options.Add(new JsonObject
            {
                ["key"] = key,
                ["value"] = value
            });
            return true;
        }

        if (value == null)
        {
            for (int i = matches.Count - 1; i >= 0; i--)
                options.RemoveAt(matches[i]);

            return true;
        }

        bool changed = false;
        int first = matches[0];

        if (options[first] is JsonObject entry)
        {
            if (!string.Equals(ReadString(entry["value"]), value, StringComparison.Ordinal))
            {
                entry["value"] = value;
                changed = true;
            }
        }
        else
        {
            options[first] = new JsonObject
            {
                ["key"] = key,
                ["value"] = value
            };
            changed = true;
        }

        for (int i = matches.Count - 1; i >= 1; i--)
        {
            options.RemoveAt(matches[i]);
            changed = true;
        }

        return changed;
    }

    private static string? FindGameConfig(GameInfo game)
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrWhiteSpace(home))
            return null;

        string flatpak = Path.Combine(
            home, ".var", "app", "com.heroicgameslauncher.hgl", "config", "heroic");

        string[] roots = game.IsFlatpak
            ? new[]
            {
                flatpak,
                Path.Combine(AppPaths.GetXdgConfigHome(home), "heroic"),
                Path.Combine(home, ".config", "heroic")
            }
            : new[]
            {
                Path.Combine(AppPaths.GetXdgConfigHome(home), "heroic"),
                Path.Combine(home, ".config", "heroic"),
                flatpak
            };

        foreach (string directory in roots.Distinct(StringComparer.Ordinal))
        {
            string path = Path.Combine(directory, "GamesConfig", game.RawId + ".json");
            if (File.Exists(path))
                return path;
        }

        return null;
    }

    private static JsonArray? GetEnvironmentArray(JsonObject root, bool create)
    {
        if (root["enviromentOptions"] is JsonArray misspelled)
            return misspelled;

        if (root["environmentVariables"] is JsonArray alternate)
            return alternate;

        if (!create)
            return null;

        var array = new JsonArray();
        root["enviromentOptions"] = array;
        return array;
    }

    private static string? ReadString(JsonNode? node)
    {
        try { return node?.GetValue<string>(); }
        catch { return null; }
    }

    private static void SetEnvironmentValue(
        JsonArray options, List<int> matches, string value)
    {
        if (matches.Count == 0)
        {
            options.Add(new JsonObject
            {
                ["key"] = MesaKey,
                ["value"] = value
            });
            return;
        }

        int first = matches[0];
        if (options[first] is JsonObject entry)
            entry["value"] = value;

        for (int i = matches.Count - 1; i >= 1; i--)
            options.RemoveAt(matches[i]);
    }

    private static void RemoveEnvironmentValue(JsonArray options, List<int> matches)
    {
        for (int i = matches.Count - 1; i >= 0; i--)
            options.RemoveAt(matches[i]);
    }

    private static string? ReadOriginalMesaValue(string backupPath)
    {
        if (!File.Exists(backupPath))
            return null;

        try
        {
            var root = JsonNode.Parse(File.ReadAllText(backupPath)) as JsonObject;
            if (root == null)
                return null;

            JsonArray? options = GetEnvironmentArray(root, false);
            if (options == null)
                return null;

            foreach (JsonNode? node in options)
            {
                if (node is JsonObject entry &&
                    string.Equals(ReadString(entry["key"]), MesaKey, StringComparison.Ordinal))
                    return ReadString(entry["value"]);
            }
        }
        catch { }

        return null;
    }

    private static bool IsShaderlessOwnedPath(string? value, string cacheRoot)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        try
        {
            string fullValue = Path.GetFullPath(value);
            string fullRoot = Path.GetFullPath(cacheRoot)
                .TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

            if (fullValue.StartsWith(fullRoot, StringComparison.Ordinal))
                return true;

            // Recognize the pre-rebrand SilkyShaders Heroic cache location
            // (~/.cache/shaderless/heroic-mesa/<id>). After the SilkyShaders
            // cache migration this folder no longer exists, but old env vars
            // still point there; recognising it lets toggling isolation off
            // clean up the stale reference.
            string shaderlessRoot = Path.GetFullPath(Path.Combine(
                AppPaths.GetXdgCacheHome(), "shaderless", "heroic-mesa"))
                .TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (fullValue.StartsWith(shaderlessRoot, StringComparison.Ordinal))
                return true;

            // Recognize the previous SilkyShaders Heroic cache location.
            string legacyRoot = Path.GetFullPath(Path.Combine(
                AppPaths.GetXdgCacheHome(), "mesa_shader_cache", "Heroic"))
                .TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

            return fullValue.StartsWith(legacyRoot, StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    private static bool WriteAtomically(string path, JsonObject root)
    {
        string tempPath = path + TempSuffix;

        try
        {
            File.WriteAllText(tempPath, root.ToJsonString(
                new JsonSerializerOptions { WriteIndented = true }));

            File.Move(tempPath, path, true);
            return true;
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
            catch { }
        }
    }
}
