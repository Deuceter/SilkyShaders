// native Linux (Stage 1+2): platform, api, gpu backend
namespace SCSKiller.Linux.Core.Models;

public enum GameSource
{
    Steam,
    Heroic,
    Lutris,
    Bottles,
    Manual
}

public enum GameEngine
{
    Unknown,
    UnrealEngine4,
    UnrealEngine5,
    Unity,
    RedEngine,
    FromSoftware,
    ReEngine,
    Northlight,
    DirectX12,
    DirectX11,
    Dagor,
    IWEngine9
}

public enum CacheState
{
    NeedsCompilation,
    Cached,
    Outdated,
    Compiling
}

// native Linux (Stage 1+2): independent dimensions. Platform is orthogonal to
// GraphicsApi (a native Linux game can use OpenGL), and both are orthogonal to
// the GPU backend, which describes the driver the app is configured to manage.
// Defaults are Windows / Unknown / Unknown so existing sources and call sites
// compile unchanged; only explicitly-detected native games set the new fields.
public enum GamePlatform
{
    Windows,
    NativeLinux
}

public enum GraphicsApi
{
    Unknown,
    Vulkan,
    OpenGL
}

public enum GpuBackend
{
    Unknown,
    AmdRadV,
    IntelAnv,
    Nvidia
}

public record GameInfo(
    string Id,
    string Name,
    GameSource Source,
    string InstallPath,
    string ExecutablePath,
    string? PrefixPath,
    string? BannerPath,
    GameEngine Engine,
    CacheState State,
    int TotalShadersEstimated,
    int CompiledShadersCount,
    DateTime? LastCompiledAt,
    long CacheSizeBytes = 0,
    int CachedFilesCount = 0,
    bool RecorderInstalled = false,
    int RecordedPsos = 0,
    string? GlCachePath = null,   // Lutris: the folder its __GL_SHADER_DISK_CACHE_PATH points to for this game (the driver adds /GLCache)
    bool IsFlatpak = false,
    string? StaleReason = null,
    int NewRecordedPsos = 0,
    string? CompileNote = null,  // e.g. a DX12 compile made without a recording: "Partial: ... ● Record ... Re-Compile"
    // native Linux (Stage 1+2): populated only when GameEngineDetector finds a
    // native ELF binary or a known native-only marker under the install directory.
    // All three default to the current Windows/Unknown behavior so no existing
    // call site (Heroic, Lutris, Steam-for-Windows) needs updating.
    GamePlatform Platform = GamePlatform.Windows,
    GraphicsApi GraphicsApi = GraphicsApi.Unknown,
    GpuBackend GpuBackend = GpuBackend.Unknown
)
{
    public string RawId => Id.StartsWith("flatpak_", StringComparison.OrdinalIgnoreCase) ? Id["flatpak_".Length..] : Id;
    public string SourceLabel => IsFlatpak ? $"{Source} (Flatpak)" : Source.ToString();
}

public sealed record RecordingSnapshot(
    int UniquePipelines,
    int NewCreationEvents,
    int KnownCreationEvents,
    long DatabaseBytes,
    long CsvBytes);
