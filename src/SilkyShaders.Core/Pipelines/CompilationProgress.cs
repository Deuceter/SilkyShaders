namespace SCSKiller.Linux.Core.Pipelines;

public sealed record FossilizeProgressData(
    string Stage,
    string Message,
    int ProcessedWorkItems = 0,
    int TotalWorkItems = 0,
    double Percentage = 0,
    bool? Success = null,
    int CompiledGraphics = 0,
    int CompiledCompute = 0,
    int CompiledRayTracing = 0,
    int SkippedGraphics = 0,
    int SkippedCompute = 0,
    int SkippedRayTracing = 0,
    int ValidationFailures = 0,
    int MissingModules = 0,
    int CleanCrashes = 0,
    int DirtyCrashes = 0,
    string? Error = null,
    string? ScannerCrossCheckNote = null);

public record CompilationProgress(
    string GameId,
    string GameName,
    int ProcessedShaders,
    int TotalShaders,
    double Percentage,
    string CurrentAction,
    bool IsComplete,
    bool Failed,
    string? ErrorMessage,
    int FailedShaders = 0,
    bool CacheVerified = false,
    string ProgressKind = "shader",
    FossilizeProgressData? Fossilize = null
);
