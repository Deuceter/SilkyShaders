using System.Text.Json.Serialization;

namespace SCSKiller.Linux.Core.Models;

/// <summary>Persistent user preferences stored in ~/.local/share/silkshaders/settings.json.
/// Recording and auto-compile default to ON for ease of use; cache isolation
/// options default to OFF; max shader cache size defaults to 10 GB.</summary>
public record AppSettings(
    bool AutoRecordAllGames = true,
    bool AutoCompileOnExit = false,
    IReadOnlyList<string>? DisabledAutoRecordGameIds = null,
    int MaxCacheSizeGb = AppSettings.DefaultMaxCacheSizeGb,
    bool HeroicMesaCacheIsolation = true,
    bool LutrisMesaCacheIsolation = true,
    bool SteamMesaCacheIsolation = true,
    bool MesaGlslCacheIsolation = false,
    bool Vkd3dCacheIsolation = false,
    bool DxvkCacheIsolation = false,
    bool AmdVulkanCacheIsolation = true,
    IReadOnlyList<string>? FastCompileGameIds = null
)
{
    public const int DefaultMaxCacheSizeGb = 10;
    public const int MinMaxCacheSizeGb = 5;
    public const int MaxMaxCacheSizeGb = 500;

    public static int ClampMaxCacheSizeGb(int value) =>
        value <= 0 ? DefaultMaxCacheSizeGb : Math.Clamp(value, MinMaxCacheSizeGb, MaxMaxCacheSizeGb);

    [JsonIgnore]
    public int EffectiveMaxCacheSizeGb => ClampMaxCacheSizeGb(MaxCacheSizeGb);

    [JsonIgnore]
    public long MaxCacheSizeBytes => (long)EffectiveMaxCacheSizeGb * 1024L * 1024L * 1024L;

    [JsonIgnore]
    public string MesaMaxCacheSize => $"{EffectiveMaxCacheSizeGb}G";

    public bool IsAutoRecordDisabledForGame(string gameId) =>
        DisabledAutoRecordGameIds != null && DisabledAutoRecordGameIds.Contains(gameId, StringComparer.Ordinal);

    /// <summary>How aggressively Deep Bake expands single-render-target PS templates
    /// with guessed blend variants. Values: "fast" (no blends), "balanced" (default:
    /// AlphaBlend for single-RT, full 3-blend set for multi-RT), "deep" (full 3-blend
    /// set always). Only affects compile when the game is NOT in FastCompileGameIds.</summary>
    public string DeepBakeLevel { get; init; } = "balanced";

    // RADV / VKD3D-Proton optimization settings.
    // Stable PCI address of the GPU managed by Shaderless.
    public string? SelectedGpuPciId { get; init; }

    public bool EnableWmmaRdna3Workaround { get; init; } = true;
    public bool EnableMesaCacheStats { get; init; } = false;
    public bool EnableRadvNirCache { get; init; } = false;
    public bool EnableRadvDmaShaders { get; init; } = false;
    public bool EnableVkd3dDescriptorHeap { get; init; } = false;
    public bool EnableVkd3dPipelineLibraryAppCache { get; init; } = false;

    // silky-patch: EnableLogging (default ON)
    /// <summary>Write application diagnostics to silkshaders.log in the app folder.
    /// Default ON. Critical errors are always reported regardless of this setting.</summary>
    public bool EnableLogging { get; init; } = true;

    // silky-patch: update checker
    /// <summary>UTC timestamp of the last update check; used to throttle
    /// the daily GitHub releases check.</summary>
    public DateTime? LastUpdateCheckUtc { get; init; }

    /// <summary>Per-game explicit Deep Bake mode. Key=gameId, Value="normal"|"deep".
    /// Games not in this dict resolve through GlobalDeepBakeDefault (and legacy
    /// FastCompileGameIds still wins over the default, for compatibility).</summary>
    public Dictionary<string, string>? DeepBakeModePerGame { get; init; }

    /// <summary>Global default Deep Bake mode for games not explicitly set.
    /// Values: "normal" | "deep". Defaults to "deep".</summary>
    public string GlobalDeepBakeDefault { get; init; } = "deep";

    /// <summary>Last-selected Settings tab ("basic"|"advanced"). Persisted
    /// here because WebKitGTK's localStorage context under Photino.NET is
    /// ephemeral - it survives modal close/reopen but not app restart.</summary>
    public string SettingsTab { get; init; } = "basic";

    /// <summary>Opt-in (default OFF): after a game exits and the combined compile did not run for that exit,
    /// replay only the game's structurally accepted Vulkan Fossilize archives. No D3D work is done.</summary>
    public bool AutoReplayFossilizeOnExit { get; init; } = false;

    public const string DeepBakeNormal = "normal";
    public const string DeepBakeDeep = "deep";

    /// <summary>Resolves the effective Deep Bake mode for a game.
    /// Precedence: explicit per-game choice > legacy FastCompileGameIds > global default.</summary>
    public string ResolveDeepBakeMode(string gameId)
    {
        if (DeepBakeModePerGame != null &&
            DeepBakeModePerGame.TryGetValue(gameId, out var explicitMode) &&
            (explicitMode == DeepBakeNormal || explicitMode == DeepBakeDeep))
            return explicitMode;
        if (FastCompileGameIds?.Contains(gameId, StringComparer.Ordinal) == true)
            return DeepBakeNormal;
        return GlobalDeepBakeDefault == DeepBakeNormal ? DeepBakeNormal : DeepBakeDeep;
    }

    /// <summary>True when the game should compile with the fast plan. Derives from ResolveDeepBakeMode.</summary>
    public bool IsFastCompileForGame(string gameId) =>
        ResolveDeepBakeMode(gameId) == DeepBakeNormal;

    /// <summary>Returns a copy with the game's explicit Deep Bake mode removed,
    /// so it follows the global default again.</summary>
    public AppSettings WithoutDeepBakeMode(string gameId)
    {
        if (DeepBakeModePerGame == null || !DeepBakeModePerGame.ContainsKey(gameId))
            return this;
        var dict = new Dictionary<string, string>(DeepBakeModePerGame, StringComparer.Ordinal);
        dict.Remove(gameId);
        return this with { DeepBakeModePerGame = dict };
    }

    /// <summary>Returns a copy with the game's Deep Bake mode explicitly set.</summary>
    public AppSettings WithDeepBakeMode(string gameId, string mode)
    {
        var dict = new Dictionary<string, string>(DeepBakeModePerGame ?? new(), StringComparer.Ordinal);
        dict[gameId] = (mode == DeepBakeNormal) ? DeepBakeNormal : DeepBakeDeep;
        return this with { DeepBakeModePerGame = dict };
    }

}
