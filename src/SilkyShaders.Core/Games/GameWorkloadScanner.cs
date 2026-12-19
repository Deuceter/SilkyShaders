using System.IO;
using SCSKiller.Linux.Core.Models;

namespace SCSKiller.Linux.Core.Games;

public sealed record GameWorkloadInventory(
    bool InstallPathExists,
    int FilesVisited,
    int DirectoriesVisited,
    int CandidateFileCount,
    long CandidateBytes,
    bool ScanLimitReached,
    IReadOnlyList<GameWorkloadFile> Candidates,
    IReadOnlyList<GameWorkloadExtension> Extensions,
    string? Note,
    IReadOnlyList<FossilizeArchiveReport>? FossilizeReports = null,
    FossilizeWorkloadProfile? FossilizeProfile = null
);

public sealed record GameWorkloadFile(
    string Name,
    string RelativePath,
    string Extension,
    long Bytes,
    string Format
);

public sealed record GameWorkloadExtension(
    string Extension,
    int Count,
    long Bytes
);

public sealed record FossilizeArchiveReport(
    bool Available,
    string Status,
    int Version,
    long Entries,
    long UniqueResources,
    long DuplicateEntries,
    long JsonParsed,
    long JsonUnavailable,
    FossilizeArchiveIntegrity Integrity,
    FossilizeApplicationSummary Applications,
    FossilizePipelineSummary Pipelines,
    FossilizeReferenceSummary References,
    FossilizeShaderModuleSummary ShaderModules,
    IReadOnlyList<FossilizeApplicationAttribution> ApplicationAttribution,
    IReadOnlyList<FossilizeUnresolvedApplicationLink> UnresolvedApplicationLinks,
    IReadOnlyList<FossilizeUnresolvedResourceEdge> UnresolvedResourceEdges,
    IReadOnlyList<string> PipelinesWithoutEdges,
    IReadOnlyDictionary<int, long> ResourceTagCounts,
    string EvidenceBoundary,
    string? ScanLocation = null,
    IReadOnlyList<string>? ResourceIdentities = null,
    IReadOnlyList<FossilizeDependencyEdge>? DependencyEdges = null
);

public sealed record FossilizeWorkloadScan(
    IReadOnlyList<FossilizeArchiveReport> FossilizeReports,
    FossilizeWorkloadProfile? FossilizeProfile,
    bool ScanLimitReached,
    int FilesVisited,
    int DirectoriesVisited
);

public sealed record FossilizeArchiveProbeMetadata(
    string ArchivePath,
    string ScanLocation,
    long FileLength,
    DateTime LastWriteUtc,
    long PipelineRecords,
    bool Available,
    bool Accepted,
    string Note
);

public sealed record FossilizeEstimateProbeResult(
    bool ArchiveFound,
    bool ProbeComplete,
    bool Accepted,
    long PipelineRecords,
    string? ArchivePath,
    string? ScanLocation,
    long FileLength,
    DateTime? LastWriteUtc,
    DateTime CheckedAtUtc,
    string Note,
    IReadOnlyList<FossilizeArchiveProbeMetadata>? Archives = null,
    int ArchiveCount = 0,
    long GraphicsRecords = 0,
    long ComputeRecords = 0,
    long RayTracingRecords = 0,
    int AnalysisVersion = 0
);

public sealed record FossilizeArchiveIntegrity(
    long ChecksumsVerified,
    long ChecksumMismatches,
    long EntriesWithoutChecksum,
    long DeflateValidated,
    long DeflateInvalid,
    long DeflateSkipped,
    long UncompressedSizeMismatches,
    bool Truncated,
    bool Malformed
);

public sealed record FossilizeApplicationSummary(
    long IdentityCount,
    long LinkCount,
    long ApplicationGroupCount,
    long ExactMatches,
    long CaseOnlyMatches,
    long UnresolvedLinks,
    IReadOnlyDictionary<int, long> TargetTagCounts
);

public sealed record FossilizePipelineSummary(
    long Graphics,
    long Compute,
    long RayTracing,
    long TotalRecords,
    long RecordsWithDependencyEdges,
    long EdgeComplete,
    long WithUnresolvedDependencies,
    long WithoutDependencyEdges,
    long ReferenceExact,
    long ReferenceCaseOnly,
    long ReferenceUnresolved
);

public sealed record FossilizeReferenceSummary(
    long ExactMatches,
    long CaseOnlyMatches,
    long Unresolved
);

public sealed record FossilizeShaderModuleSummary(
    long ReferencedDistinctModules,
    long UnresolvedReferencedModules,
    long ModuleRecordsFound,
    long ModuleStreamsValidated,
    long ValidatedCodeBytes,
    long GraphicsOnly,
    long ComputeOnly,
    long GraphicsAndCompute,
    long RayTracingOnly,
    long OtherPipelineCombinations,
    long NotReferencedByExtractedPipelines,
    long NotReferencedWithApplicationLinks,
    long NotReferencedWithoutApplicationLinks,
    long ApplicationLinkedHashes,
    long ApplicationLinkedStoredModules,
    long ApplicationLinkedHashesWithoutStoredModule,
    long ModulesReferencedByMultiplePipelines = 0
);

public sealed record FossilizeApplicationAttribution(
    string ApplicationHash,
    string ApplicationName,
    string? EngineName,
    long LinkCount,
    long PipelineLinkCount,
    IReadOnlyDictionary<int, long> TagCounts
);

public sealed record FossilizeUnresolvedApplicationLink(
    string ApplicationHash,
    string ApplicationName,
    string? EngineName,
    int TargetTag,
    string TargetHash
);

public sealed record FossilizeUnresolvedResourceEdge(
    int FromTag,
    string FromHash,
    int ToTag,
    string ToHash,
    string Kind
);

public sealed record FossilizeDependencyEdge(
    int FromTag,
    string FromHash,
    int ToTag,
    string ToHash,
    string Kind
);

public sealed record FossilizeWorkloadProfile(
    int ArchiveCount,
    int AvailableArchiveCount,
    int UnavailableArchiveCount,
    long ArchiveEntriesObserved,
    long UniqueResourceCountsSummedAcrossArchives,
    long DuplicateEntriesObserved,
    IReadOnlyList<FossilizeResourceTagProfile> ResourceTags,
    FossilizePipelineWorkloadProfile Pipelines,
    FossilizeDependencyGraphProfile Dependencies,
    FossilizeShaderWorkloadProfile ShaderModules,
    FossilizeApplicationWorkloadProfile Applications,
    FossilizeWorkloadEvidence Evidence
);

public sealed record FossilizeResourceTagProfile(
    int Tag,
    string Name,
    long ResourceCount,
    bool Known
);

public sealed record FossilizePipelineWorkloadProfile(
    long Graphics,
    long Compute,
    long RayTracing,
    long TotalRecords,
    long RecordsWithDependencyEdges,
    long EdgeComplete,
    long WithUnresolvedDependencies,
    long WithoutDependencyEdges
);

public sealed record FossilizeDependencyGraphProfile(
    long ExtractedEdges,
    long ExactTextMatches,
    long CaseInsensitiveMatches,
    long UnresolvedReferences,
    long PipelineEdges,
    long PipelineExactTextMatches,
    long PipelineCaseInsensitiveMatches,
    long PipelineUnresolvedReferences,
    long UnresolvedApplicationLinks,
    long UnresolvedResourceEdges
);

public sealed record FossilizeShaderWorkloadProfile(
    long ReferencedDistinctModuleCountsSummedAcrossArchives,
    long ModulesReferencedByMultiplePipelines,
    long UnresolvedReferencedModules,
    long ModuleRecordsFound,
    long ModuleStreamsValidated,
    long ValidatedCodeBytes,
    long GraphicsOnly,
    long ComputeOnly,
    long GraphicsAndCompute,
    long RayTracingOnly,
    long OtherPipelineCombinations,
    long NotReferencedByExtractedPipelines,
    long NotReferencedWithApplicationLinks,
    long NotReferencedWithoutApplicationLinks,
    long ApplicationLinkedHashes,
    long ApplicationLinkedStoredModules,
    long ApplicationLinkedHashesWithoutStoredModule
);

public sealed record FossilizeApplicationWorkloadProfile(
    long ApplicationIdentities,
    long ApplicationLinks,
    long ApplicationGroups,
    long ApplicationPipelineLinks,
    long UnresolvedApplicationLinks
);

public sealed record FossilizeWorkloadEvidence(
    bool ArchiveAnalysisComplete,
    bool ArchiveIntegrityClean,
    bool JsonCoverageComplete,
    bool DependencyCoverageComplete,
    bool ShaderModuleValidationComplete,
    bool ScanLimitReached,
    bool HasUnresolvedReferences,
    long ChecksumsVerified,
    long ChecksumMismatches,
    long EntriesWithoutChecksum,
    long DeflateValidated,
    long DeflateInvalid,
    long DeflateSkipped,
    long UncompressedSizeMismatches,
    long JsonParsed,
    long JsonUnavailable,
    int TruncatedArchives,
    int MalformedArchives
);

public static class GameWorkloadScanner
{
    private const int MaxFiles = 100_000;
    private const int MaxDirectories = 25_000;
    private const int MaxDepth = 16;
    private const int MaxDisplayedCandidates = 50;

    private sealed record ScanRoot(string Path, string Label);

    private sealed class ScanState
    {
        public int FilesVisited;
        public int DirectoriesVisited;
        public long CandidateBytes;
        public bool LimitReached;

        public readonly HashSet<string> VisitedDirectories =
            new(StringComparer.Ordinal);

        public readonly HashSet<string> VisitedFiles =
            new(StringComparer.Ordinal);

        public readonly List<GameWorkloadFile> Candidates = new();

        public readonly List<FossilizeArchiveReport> FossilizeReports = new();

        public readonly Dictionary<string, (int Count, long Bytes)> Extensions =
            new(StringComparer.OrdinalIgnoreCase);
    }

    public static Task<GameWorkloadInventory> ScanAsync(
        GameInfo game,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(
            () => Scan(game, cancellationToken),
            cancellationToken);
    }

    public static Task<FossilizeWorkloadScan> ScanFossilizeAsync(
        GameInfo game,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(
            () => ScanFossilize(game, cancellationToken),
            cancellationToken);
    }

    private static FossilizeWorkloadScan ScanFossilize(
        GameInfo game,
        CancellationToken cancellationToken)
    {
        var roots = BuildRoots(game);
        var state = new ScanState();

        foreach (var root in roots)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (state.LimitReached)
                break;

            ScanDirectory(
                root.Path,
                root.Path,
                root.Label,
                0,
                state,
                cancellationToken,
                fossilizeOnly: true);
        }

        var reports = state.FossilizeReports.ToArray();
        return new FossilizeWorkloadScan(
            reports,
            BuildFossilizeWorkloadProfile(reports, state.LimitReached),
            state.LimitReached,
            state.FilesVisited,
            state.DirectoriesVisited);
    }

    private static GameWorkloadInventory Scan(
        GameInfo game,
        CancellationToken cancellationToken)
    {
        var installExists = Directory.Exists(game.InstallPath);
        var roots = BuildRoots(game);

        // For Steam games, only scan the shader cache. The install path walk
        // on a large Steam game (War Thunder: 100 GB, tens of thousands of
        // directories) takes minutes and delays the card's Vulkan data, which
        // comes from the shader cache. The install path is only needed for the
        // modal's workload inventory, not for the card. ProbeFossilizeEstimate
        // already does this for the estimate path; Scan must match.
        var steamRoot = roots.FirstOrDefault(root => root.Label == "Steam shader cache");
        if (game.Source == GameSource.Steam && steamRoot != null)
        {
            roots = new List<ScanRoot> { steamRoot };
        }

        var state = new ScanState();

        foreach (var root in roots)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (state.LimitReached)
                break;

            ScanDirectory(
                root.Path,
                root.Path,
                root.Label,
                0,
                state,
                cancellationToken);
        }

        var extensions = state.Extensions
            .OrderByDescending(x => x.Value.Bytes)
            .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .Select(x => new GameWorkloadExtension(
                x.Key,
                x.Value.Count,
                x.Value.Bytes))
            .ToArray();

        string? note;

        if (roots.Count == 0)
        {
            note = "No existing game or cache directories were found.";
        }
        else if (state.LimitReached)
        {
            note = "Scan limit reached. Results may be incomplete.";
        }
        else if (state.Candidates.Count == 0)
        {
            note = "No files matching shader/pipeline candidate patterns were found. This does not prove that no shader cache exists.";
        }
        else
        {
            note = "Candidates are identified by filenames and extensions only. They are not confirmed shader or pipeline records.";
        }

        var fossilizeReports = state.FossilizeReports.ToArray();
        var fossilizeProfile = BuildFossilizeWorkloadProfile(
            fossilizeReports,
            state.LimitReached);

        return new GameWorkloadInventory(
            installExists,
            state.FilesVisited,
            state.DirectoriesVisited,
            state.Extensions.Values.Sum(x => x.Count),
            state.CandidateBytes,
            state.LimitReached,
            state.Candidates
                .OrderByDescending(x => x.Bytes)
                .Take(MaxDisplayedCandidates)
                .ToArray(),
            extensions,
            note,
            fossilizeReports,
            fossilizeProfile);
    }


    private static string GetFossilizeResourceTagName(int tag)
    {
        return tag switch
        {
            0 => "Application info",
            1 => "Sampler",
            2 => "Descriptor-set layout",
            3 => "Pipeline layout",
            4 => "Shader module",
            5 => "Render pass",
            6 => "Graphics pipeline",
            7 => "Compute pipeline",
            8 => "Application-blob link",
            9 => "Ray-tracing pipeline",
            10 => "Bucket info",
            _ => $"Unknown resource tag {tag}"
        };
    }

    private static FossilizeWorkloadProfile? BuildFossilizeWorkloadProfile(
        IReadOnlyList<FossilizeArchiveReport> reports,
        bool scanLimitReached)
    {
        if (reports.Count == 0)
            return null;

        var available = reports
            .Where(x => x.Available)
            .ToArray();

        long Sum(Func<FossilizeArchiveReport, long> selector) =>
            available.Sum(selector);

        var resourceTags = available
            .SelectMany(x => x.ResourceTagCounts)
            .GroupBy(x => x.Key)
            .OrderBy(x => x.Key)
            .Select(group => new FossilizeResourceTagProfile(
                Tag: group.Key,
                Name: GetFossilizeResourceTagName(group.Key),
                ResourceCount: group.Sum(x => x.Value),
                Known: group.Key is >= 0 and <= 10))
            .ToArray();

        long graphics = Sum(x => x.Pipelines.Graphics);
        long compute = Sum(x => x.Pipelines.Compute);
        long rayTracing = Sum(x => x.Pipelines.RayTracing);
        long totalPipelines = Sum(x => x.Pipelines.TotalRecords);
        long pipelineRecordsWithEdges =
            Sum(x => x.Pipelines.RecordsWithDependencyEdges);
        long pipelineEdgesComplete = Sum(x => x.Pipelines.EdgeComplete);
        long pipelinesWithUnresolvedDependencies =
            Sum(x => x.Pipelines.WithUnresolvedDependencies);
        long pipelinesWithoutEdges =
            Sum(x => x.Pipelines.WithoutDependencyEdges);

        long exactReferences = Sum(x => x.References.ExactMatches);
        long caseInsensitiveReferences =
            Sum(x => x.References.CaseOnlyMatches);
        long unresolvedReferences = Sum(x => x.References.Unresolved);

        long pipelineExact = Sum(x => x.Pipelines.ReferenceExact);
        long pipelineCaseInsensitive =
            Sum(x => x.Pipelines.ReferenceCaseOnly);
        long pipelineUnresolved =
            Sum(x => x.Pipelines.ReferenceUnresolved);

        long moduleRecords = Sum(x => x.ShaderModules.ModuleRecordsFound);
        long validatedModules =
            Sum(x => x.ShaderModules.ModuleStreamsValidated);
        long unresolvedModules =
            Sum(x => x.ShaderModules.UnresolvedReferencedModules);

        long checksumMismatches =
            Sum(x => x.Integrity.ChecksumMismatches);
        long deflateInvalid = Sum(x => x.Integrity.DeflateInvalid);
        long sizeMismatches =
            Sum(x => x.Integrity.UncompressedSizeMismatches);

        int truncatedArchives = available.Count(
            x => x.Integrity.Truncated);
        int malformedArchives = available.Count(
            x => x.Integrity.Malformed);

        bool archiveAnalysisComplete =
            available.Length == reports.Count &&
            truncatedArchives == 0 &&
            malformedArchives == 0;

        bool archiveIntegrityClean =
            checksumMismatches == 0 &&
            deflateInvalid == 0 &&
            sizeMismatches == 0 &&
            truncatedArchives == 0 &&
            malformedArchives == 0;

        bool jsonCoverageComplete =
            available.Length > 0 &&
            available.All(x => x.JsonUnavailable == 0);

        bool dependencyCoverageComplete =
            available.Length > 0 &&
            pipelineRecordsWithEdges == totalPipelines &&
            pipelinesWithUnresolvedDependencies == 0 &&
            pipelinesWithoutEdges == 0 &&
            unresolvedReferences == 0;

        bool shaderValidationComplete =
            available.Length > 0 &&
            moduleRecords == validatedModules &&
            unresolvedModules == 0;

        long applicationPipelineLinks = available.Sum(
            x => x.ApplicationAttribution.Sum(a => a.PipelineLinkCount));

        long unresolvedApplicationLinks = available.Sum(
            x => (long)x.UnresolvedApplicationLinks.Count);

        long unresolvedResourceEdges = available.Sum(
            x => (long)x.UnresolvedResourceEdges.Count);

        return new FossilizeWorkloadProfile(
            ArchiveCount: reports.Count,
            AvailableArchiveCount: available.Length,
            UnavailableArchiveCount: reports.Count - available.Length,
            ArchiveEntriesObserved: Sum(x => x.Entries),
            UniqueResourceCountsSummedAcrossArchives:
                Sum(x => x.UniqueResources),
            DuplicateEntriesObserved: Sum(x => x.DuplicateEntries),
            ResourceTags: resourceTags,
            Pipelines: new FossilizePipelineWorkloadProfile(
                Graphics: graphics,
                Compute: compute,
                RayTracing: rayTracing,
                TotalRecords: totalPipelines,
                RecordsWithDependencyEdges: pipelineRecordsWithEdges,
                EdgeComplete: pipelineEdgesComplete,
                WithUnresolvedDependencies:
                    pipelinesWithUnresolvedDependencies,
                WithoutDependencyEdges: pipelinesWithoutEdges),
            Dependencies: new FossilizeDependencyGraphProfile(
                ExtractedEdges:
                    exactReferences +
                    caseInsensitiveReferences +
                    unresolvedReferences,
                ExactTextMatches: exactReferences,
                CaseInsensitiveMatches: caseInsensitiveReferences,
                UnresolvedReferences: unresolvedReferences,
                PipelineEdges:
                    pipelineExact + pipelineCaseInsensitive + pipelineUnresolved,
                PipelineExactTextMatches: pipelineExact,
                PipelineCaseInsensitiveMatches: pipelineCaseInsensitive,
                PipelineUnresolvedReferences: pipelineUnresolved,
                UnresolvedApplicationLinks: unresolvedApplicationLinks,
                UnresolvedResourceEdges: unresolvedResourceEdges),
            ShaderModules: new FossilizeShaderWorkloadProfile(
                ReferencedDistinctModuleCountsSummedAcrossArchives:
                    Sum(x => x.ShaderModules.ReferencedDistinctModules),
                ModulesReferencedByMultiplePipelines:
                    Sum(x => x.ShaderModules.ModulesReferencedByMultiplePipelines),
                UnresolvedReferencedModules: unresolvedModules,
                ModuleRecordsFound: moduleRecords,
                ModuleStreamsValidated: validatedModules,
                ValidatedCodeBytes:
                    Sum(x => x.ShaderModules.ValidatedCodeBytes),
                GraphicsOnly: Sum(x => x.ShaderModules.GraphicsOnly),
                ComputeOnly: Sum(x => x.ShaderModules.ComputeOnly),
                GraphicsAndCompute:
                    Sum(x => x.ShaderModules.GraphicsAndCompute),
                RayTracingOnly: Sum(x => x.ShaderModules.RayTracingOnly),
                OtherPipelineCombinations:
                    Sum(x => x.ShaderModules.OtherPipelineCombinations),
                NotReferencedByExtractedPipelines:
                    Sum(x => x.ShaderModules.NotReferencedByExtractedPipelines),
                NotReferencedWithApplicationLinks:
                    Sum(x => x.ShaderModules.NotReferencedWithApplicationLinks),
                NotReferencedWithoutApplicationLinks:
                    Sum(x => x.ShaderModules.NotReferencedWithoutApplicationLinks),
                ApplicationLinkedHashes:
                    Sum(x => x.ShaderModules.ApplicationLinkedHashes),
                ApplicationLinkedStoredModules:
                    Sum(x => x.ShaderModules.ApplicationLinkedStoredModules),
                ApplicationLinkedHashesWithoutStoredModule:
                    Sum(x => x.ShaderModules.ApplicationLinkedHashesWithoutStoredModule)),
            Applications: new FossilizeApplicationWorkloadProfile(
                ApplicationIdentities:
                    available.Sum(x => x.Applications.IdentityCount),
                ApplicationLinks:
                    available.Sum(x => x.Applications.LinkCount),
                ApplicationGroups:
                    available.Sum(x => x.Applications.ApplicationGroupCount),
                ApplicationPipelineLinks: applicationPipelineLinks,
                UnresolvedApplicationLinks: unresolvedApplicationLinks),
            Evidence: new FossilizeWorkloadEvidence(
                ArchiveAnalysisComplete: archiveAnalysisComplete,
                ArchiveIntegrityClean: archiveIntegrityClean,
                JsonCoverageComplete: jsonCoverageComplete,
                DependencyCoverageComplete: dependencyCoverageComplete,
                ShaderModuleValidationComplete: shaderValidationComplete,
                ScanLimitReached: scanLimitReached,
                HasUnresolvedReferences:
                    unresolvedReferences > 0 ||
                    unresolvedApplicationLinks > 0 ||
                    unresolvedResourceEdges > 0,
                ChecksumsVerified: Sum(x => x.Integrity.ChecksumsVerified),
                ChecksumMismatches: checksumMismatches,
                EntriesWithoutChecksum:
                    Sum(x => x.Integrity.EntriesWithoutChecksum),
                DeflateValidated: Sum(x => x.Integrity.DeflateValidated),
                DeflateInvalid: deflateInvalid,
                DeflateSkipped: Sum(x => x.Integrity.DeflateSkipped),
                UncompressedSizeMismatches: sizeMismatches,
                JsonParsed: Sum(x => x.JsonParsed),
                JsonUnavailable: Sum(x => x.JsonUnavailable),
                TruncatedArchives: truncatedArchives,
                MalformedArchives: malformedArchives));
    }

    private static List<ScanRoot> BuildRoots(GameInfo game)
    {
        var roots = new List<ScanRoot>();

        AddRoot(roots, game.InstallPath, "Game installation");
        AddRoot(roots, game.PrefixPath, "Proton prefix");

        if (!string.IsNullOrWhiteSpace(game.GlCachePath))
        {
            AddRoot(
                roots,
                Path.Combine(game.GlCachePath, "GLCache"),
                "Lutris GL cache");
        }

        if (game.Source == GameSource.Steam)
        {
            AddRoot(
                roots,
                FindSteamShaderCache(game),
                "Steam shader cache");
        }

        return roots;
    }

    private static void AddRoot(
        List<ScanRoot> roots,
        string? path,
        string label)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        try
        {
            var fullPath = Path.GetFullPath(path);

            if (!Directory.Exists(fullPath))
                return;

            if (roots.Any(x => string.Equals(
                x.Path,
                fullPath,
                StringComparison.Ordinal)))
                return;

            roots.Add(new ScanRoot(fullPath, label));
        }
        catch
        {
            // Ignore invalid or inaccessible optional roots.
        }
    }

    private static string? FindSteamShaderCache(GameInfo game)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(game.InstallPath))
                return null;

            var current = new DirectoryInfo(
                Path.GetFullPath(game.InstallPath));

            while (current != null)
            {
                if (string.Equals(
                        current.Name,
                        "common",
                        StringComparison.OrdinalIgnoreCase) &&
                    current.Parent != null &&
                    string.Equals(
                        current.Parent.Name,
                        "steamapps",
                        StringComparison.OrdinalIgnoreCase))
                {
                    return Path.Combine(
                        current.Parent.FullName,
                        "shadercache",
                        game.RawId);
                }

                current = current.Parent;
            }
        }
        catch
        {
            // A missing Steam cache is not a scan failure.
        }

        return null;
    }

    private static void ScanDirectory(
        string directory,
        string root,
        string label,
        int depth,
        ScanState state,
        CancellationToken cancellationToken,
        bool fossilizeOnly = false)
    {
        if (state.LimitReached || depth > MaxDepth)
            return;

        cancellationToken.ThrowIfCancellationRequested();

        string fullDirectory;

        try
        {
            fullDirectory = Path.GetFullPath(directory);

            if (!state.VisitedDirectories.Add(fullDirectory))
                return;

            var attributes = File.GetAttributes(fullDirectory);

            if ((attributes & FileAttributes.ReparsePoint) != 0)
                return;
        }
        catch
        {
            return;
        }

        state.DirectoriesVisited++;

        if (state.DirectoriesVisited >= MaxDirectories)
        {
            state.LimitReached = true;
            return;
        }

        try
        {
            foreach (var file in Directory.EnumerateFiles(fullDirectory))
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (state.FilesVisited >= MaxFiles)
                {
                    state.LimitReached = true;
                    return;
                }

                try
                {
                    var attributes = File.GetAttributes(file);

                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                        continue;

                    var fullFile = Path.GetFullPath(file);

                    if (!state.VisitedFiles.Add(fullFile))
                        continue;

                    state.FilesVisited++;

                    var info = new FileInfo(fullFile);

                    if (fossilizeOnly)
                    {
                        if (string.Equals(
                            info.Extension,
                            ".foz",
                            StringComparison.OrdinalIgnoreCase))
                        {
                            var fossilizeRelative = Path.GetRelativePath(root, fullFile);
                            var fossilizeDisplayPath = $"{label}/{fossilizeRelative}";
                            _ = GetFormat(
                                info.Extension,
                                fossilizeDisplayPath,
                                fullFile,
                                state.FossilizeReports);
                        }

                        continue;
                    }

                    if (!IsCandidate(info.Name, info.Extension))
                        continue;

                    var extension = string.IsNullOrWhiteSpace(info.Extension)
                        ? "(no extension)"
                        : info.Extension.ToLowerInvariant();

                    var relative = Path.GetRelativePath(root, fullFile);
                    var displayPath = $"{label}/{relative}";

                    state.CandidateBytes += info.Length;

                    if (!state.Extensions.TryGetValue(
                        extension,
                        out var totals))
                    {
                        totals = (0, 0);
                    }

                    state.Extensions[extension] =
                        (totals.Count + 1, totals.Bytes + info.Length);

                    state.Candidates.Add(new GameWorkloadFile(
                        info.Name,
                        displayPath,
                        extension,
                        info.Length,
                        GetFormat(
                            extension,
                            displayPath,
                            fullFile,
                            state.FossilizeReports)));
                }
                catch
                {
                    // Skip files that disappear or cannot be read.
                }
            }

            foreach (var subdirectory in Directory.EnumerateDirectories(fullDirectory))
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (state.LimitReached)
                    return;

                ScanDirectory(
                    subdirectory,
                    root,
                    label,
                    depth + 1,
                    state,
                    cancellationToken,
                    fossilizeOnly);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            // Skip inaccessible directories and continue with other roots.
        }
    }

    private static bool IsCandidate(string name, string extension)
    {
        var ext = extension.ToLowerInvariant();

        // Game archives and executable libraries are not shader-cache candidates.
        if (ext is ".ff" or ".dll")
            return false;

        // Known shader and pipeline cache formats.
        if (ext is
            ".upipelinecache" or
            ".ushaderprecache" or
            ".foz" or
            ".pipelinecache" or
            ".psocache" or
            ".shadercache" or
            ".spv")
        {
            return true;
        }

        // Filename matching is retained for other possible cache files,
        // but .ff and .dll files are explicitly excluded above.
        var lower = name.ToLowerInvariant();

        return lower.Contains("shader") ||
               lower.Contains("pipeline") ||
               lower.Contains("vulkan_cache") ||
               lower.Contains("vulkan-cache") ||
               lower.Contains("psocache");
    }


    private static readonly string[] FossilizeResourceNames =
    {
        "application info",
        "sampler",
        "descriptor-set layout",
        "pipeline layout",
        "shader module",
        "render pass",
        "graphics pipeline",
        "compute pipeline",
        "application-blob link",
        "ray-tracing pipeline",
        "bucket info"
    };

    private const uint MaxFossilizeStoredPayloadToDecompress =
        64u * 1024u * 1024u;

    private const uint MaxFossilizeUncompressedPayload =
        256u * 1024u * 1024u;

    private static readonly uint[] FossilizeCrc32Table =
        BuildFossilizeCrc32Table();

    private static uint[] BuildFossilizeCrc32Table()
    {
        var table = new uint[256];

        for (uint i = 0; i < table.Length; i++)
        {
            uint value = i;

            for (int bit = 0; bit < 8; bit++)
            {
                value = (value & 1) != 0
                    ? 0xEDB88320u ^ (value >> 1)
                    : value >> 1;
            }

            table[i] = value;
        }

        return table;
    }

    private static uint ComputeFossilizeCrc32(
        Stream stream,
        long offset,
        uint length)
    {
        stream.Position = offset;

        uint crc = 0xFFFFFFFFu;
        byte[] buffer = new byte[64 * 1024];
        uint remaining = length;

        while (remaining > 0)
        {
            int requested = (int)Math.Min(
                (uint)buffer.Length,
                remaining);

            int read = stream.Read(buffer, 0, requested);

            if (read <= 0)
                throw new EndOfStreamException(
                    "Unexpected end of Fossilize payload.");

            for (int i = 0; i < read; i++)
            {
                uint index = (crc ^ buffer[i]) & 0xFF;
                crc = FossilizeCrc32Table[index] ^ (crc >> 8);
            }

            remaining -= (uint)read;
        }

        return ~crc;
    }

    private static bool ValidateFossilizeZlibPayload(
        byte[] storedPayload,
        uint expectedSize)
    {
        if (expectedSize > MaxFossilizeUncompressedPayload)
            return false;

        try
        {
            using var input = new MemoryStream(
                storedPayload,
                writable: false);

            using var decompressor = new System.IO.Compression.ZLibStream(
                input,
                System.IO.Compression.CompressionMode.Decompress);

            byte[] buffer = new byte[64 * 1024];
            ulong total = 0;

            while (true)
            {
                int read = decompressor.Read(
                    buffer,
                    0,
                    buffer.Length);

                if (read == 0)
                    break;

                total += (uint)read;

                if (total > expectedSize ||
                    total > MaxFossilizeUncompressedPayload)
                {
                    return false;
                }
            }

            return total == expectedSize;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
    }


    private sealed record FossilizeLink(
        string Application,
        int Tag,
        string Hash);

    private sealed record FossilizeApplicationInfo(
        string Hash,
        string? Name,
        string? Engine);

    private static string GetFossilizeApplicationLabel(
        string hash,
        IReadOnlyDictionary<string, FossilizeApplicationInfo> applicationInfos)
    {
        if (!applicationInfos.TryGetValue(hash, out var info))
            return $"unknown application [{hash}]";

        var name = string.IsNullOrWhiteSpace(info.Name)
            ? "(unnamed)"
            : info.Name;

        return $"{name} [{hash}]";
    }

    private static string? GetFossilizeApplicationEngine(
        string hash,
        IReadOnlyDictionary<string, FossilizeApplicationInfo> applicationInfos)
    {
        if (!applicationInfos.TryGetValue(hash, out var info) ||
            string.IsNullOrWhiteSpace(info.Engine))
        {
            return null;
        }

        return info.Engine;
    }

    private sealed record FossilizeEdge(
        int FromTag,
        string FromHash,
        int ToTag,
        string ToHash,
        string Kind);

    private const int MaxFossilizeJsonBytes = 16 * 1024 * 1024;

    private static bool TryDecodeFossilizePayload(
        byte[] stored,
        uint flags,
        out byte[] decoded)
    {
        decoded = Array.Empty<byte>();

        try
        {
            if (flags == 1)
            {
                decoded = stored;
                return true;
            }

            if (flags != 2)
                return false;

            using var input = new MemoryStream(stored, false);

            using var zlib = new System.IO.Compression.ZLibStream(
                input,
                System.IO.Compression.CompressionMode.Decompress);

            using var output = new MemoryStream();

            byte[] buffer = new byte[64 * 1024];

            while (true)
            {
                int read = zlib.Read(buffer, 0, buffer.Length);

                if (read == 0)
                    break;

                if (output.Length + read > MaxFossilizeUncompressedPayload)
                    return false;

                output.Write(buffer, 0, read);
            }

            decoded = output.ToArray();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryNormalizeFossilizeHash(
        string? value,
        out string hash)
    {
        hash = string.Empty;

        if (string.IsNullOrWhiteSpace(value))
            return false;

        if (value.Length != 16 ||
            !ulong.TryParse(
                value,
                System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture,
                out ulong parsed))
        {
            return false;
        }

        hash = parsed.ToString(
            "X16",
            System.Globalization.CultureInfo.InvariantCulture);

        return true;
    }

    private static bool TryReadFossilizeHash(
        System.Text.Json.JsonElement element,
        string property,
        out string hash)
    {
        hash = string.Empty;

        if (element.ValueKind !=
            System.Text.Json.JsonValueKind.Object)
            return false;

        if (!element.TryGetProperty(property, out var value) ||
            value.ValueKind !=
            System.Text.Json.JsonValueKind.String)
            return false;

        return TryNormalizeFossilizeHash(
            value.GetString(),
            out hash);
    }

    private static string? ReadFossilizeHashProperty(
        System.Text.Json.JsonElement element,
        string property)
    {
        return TryReadFossilizeHash(element, property, out var hash)
            ? hash
            : null;
    }

    private static void AddFossilizeEdge(
        List<FossilizeEdge> edges,
        int fromTag,
        string fromHash,
        int toTag,
        System.Text.Json.JsonElement owner,
        string property,
        string kind)
    {
        AddFossilizeEdge(
            edges,
            fromTag,
            fromHash,
            toTag,
            ReadFossilizeHashProperty(owner, property),
            kind);
    }

    private static void AddFossilizeEdge(
        List<FossilizeEdge> edges,
        int fromTag,
        string fromHash,
        int toTag,
        string? toHash,
        string kind)
    {
        if (!TryNormalizeFossilizeHash(toHash, out var normalized))
            return;

        if (normalized == "0000000000000000")
            return;

        edges.Add(new FossilizeEdge(
            fromTag,
            fromHash,
            toTag,
            normalized,
            kind));
    }

    private static void AddFossilizeArrayEdges(
        List<FossilizeEdge> edges,
        int fromTag,
        string fromHash,
        int toTag,
        System.Text.Json.JsonElement owner,
        string property,
        string kind)
    {
        if (owner.ValueKind !=
            System.Text.Json.JsonValueKind.Object)
            return;

        if (!owner.TryGetProperty(property, out var array) ||
            array.ValueKind !=
            System.Text.Json.JsonValueKind.Array)
            return;

        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind ==
                System.Text.Json.JsonValueKind.String)
            {
                AddFossilizeEdge(
                    edges,
                    fromTag,
                    fromHash,
                    toTag,
                    item.GetString(),
                    kind);
            }
        }
    }

    // Vulkan VK_STRUCTURE_TYPE_PIPELINE_LIBRARY_CREATE_INFO_KHR.
    // Fossilize serializes this as sType plus a "libraries" hash array.
    private const int FossilizePipelineLibraryCreateInfoSType =
        1000290000;

    private const int MaxFossilizePNextDepth = 32;

    private static void ProcessFossilizePNextChain(
        System.Text.Json.JsonElement pnext,
        int fromTag,
        string fromHash,
        int pipelineTag,
        List<FossilizeEdge> edges,
        int depth = 0)
    {
        if (depth >= MaxFossilizePNextDepth)
            return;

        if (pnext.ValueKind ==
            System.Text.Json.JsonValueKind.Array)
        {
            foreach (var node in pnext.EnumerateArray())
            {
                ProcessFossilizePNextChain(
                    node,
                    fromTag,
                    fromHash,
                    pipelineTag,
                    edges,
                    depth + 1);
            }

            return;
        }

        if (pnext.ValueKind !=
            System.Text.Json.JsonValueKind.Object)
            return;

        // Do not interpret arbitrary extension arrays as pipeline handles.
        // Only the exact Vulkan pipeline-library structure is recognized.
        if (pnext.TryGetProperty("sType", out var sType) &&
            sType.TryGetInt32(out int structureType) &&
            structureType == FossilizePipelineLibraryCreateInfoSType)
        {
            AddFossilizeArrayEdges(
                edges,
                fromTag,
                fromHash,
                pipelineTag,
                pnext,
                "libraries",
                pipelineTag == 9
                    ? "ray-tracing pipeline library"
                    : "graphics pipeline library");
        }

        // Some serialized extension structures contain their own pNext
        // chain. Traverse only that explicit chain, not arbitrary objects.
        if (pnext.TryGetProperty("pNext", out var nested))
        {
            ProcessFossilizePNextChain(
                nested,
                fromTag,
                fromHash,
                pipelineTag,
                edges,
                depth + 1);
        }
    }

    private static void ProcessFossilizePipelineMap(
        System.Text.Json.JsonElement root,
        string mapName,
        int pipelineTag,
        List<FossilizeEdge> edges,
        HashSet<string> pipelineKeys)
    {
        if (!root.TryGetProperty(mapName, out var map) ||
            map.ValueKind !=
            System.Text.Json.JsonValueKind.Object)
            return;

        foreach (var item in map.EnumerateObject())
        {
            if (!TryNormalizeFossilizeHash(
                item.Name,
                out var pipelineHash))
                continue;

            pipelineKeys.Add(
                $"{pipelineTag}:{pipelineHash}");

            var info = item.Value;

            AddFossilizeEdge(
                edges,
                pipelineTag,
                pipelineHash,
                3,
                ReadFossilizeHashProperty(info, "layout"),
                "pipeline layout");

            if (pipelineTag == 6)
            {
                AddFossilizeEdge(
                    edges,
                    pipelineTag,
                    pipelineHash,
                    5,
                    info,
                    "renderPass",
                    "render pass");

                AddFossilizeEdge(
                    edges,
                    pipelineTag,
                    pipelineHash,
                    6,
                    info,
                    "basePipelineHandle",
                    "base graphics pipeline");
            }
            else if (pipelineTag == 7)
            {
                AddFossilizeEdge(
                    edges,
                    pipelineTag,
                    pipelineHash,
                    7,
                    info,
                    "basePipelineHandle",
                    "base compute pipeline");
            }
            else if (pipelineTag == 9)
            {
                AddFossilizeEdge(
                    edges,
                    pipelineTag,
                    pipelineHash,
                    9,
                    info,
                    "basePipelineHandle",
                    "base ray-tracing pipeline");

                // Ray-tracing pipeline libraries are serialized outside
                // pNext as libraryInfo.libraries.
                if (info.TryGetProperty(
                        "libraryInfo",
                        out var libraryInfo))
                {
                    AddFossilizeArrayEdges(
                        edges,
                        pipelineTag,
                        pipelineHash,
                        9,
                        libraryInfo,
                        "libraries",
                        "ray-tracing pipeline library");
                }
            }

            if (info.ValueKind !=
                System.Text.Json.JsonValueKind.Object)
                continue;

            if (info.TryGetProperty("stages", out var stages) &&
                stages.ValueKind ==
                System.Text.Json.JsonValueKind.Array)
            {
                foreach (var stage in stages.EnumerateArray())
                {
                    AddFossilizeEdge(
                        edges,
                        pipelineTag,
                        pipelineHash,
                        4,
                        stage,
                        "module",
                        "shader module");
                }
            }

            if (info.TryGetProperty("stage", out var singleStage))
            {
                AddFossilizeEdge(
                    edges,
                    pipelineTag,
                    pipelineHash,
                    4,
                    singleStage,
                    "module",
                    "shader module");
            }

            // Fossilize serializes pNext chains as arrays of structures.
            // Extract library handles only from the recognized Vulkan
            // pipeline-library structure type.
            if (pipelineTag == 6 &&
                info.TryGetProperty("pNext", out var pnext))
            {
                ProcessFossilizePNextChain(
                    pnext,
                    pipelineTag,
                    pipelineHash,
                    pipelineTag,
                    edges);
            }
        }
    }

    private static void ProcessFossilizeLayoutMaps(
        System.Text.Json.JsonElement root,
        List<FossilizeEdge> edges)
    {
        if (root.TryGetProperty("pipelineLayouts", out var layouts) &&
            layouts.ValueKind ==
            System.Text.Json.JsonValueKind.Object)
        {
            foreach (var item in layouts.EnumerateObject())
            {
                if (!TryNormalizeFossilizeHash(
                    item.Name,
                    out var layoutHash))
                    continue;

                AddFossilizeArrayEdges(
                    edges,
                    3,
                    layoutHash,
                    2,
                    item.Value,
                    "setLayouts",
                    "descriptor-set layout");
            }
        }

        if (root.TryGetProperty("setLayouts", out var setLayouts) &&
            setLayouts.ValueKind ==
            System.Text.Json.JsonValueKind.Object)
        {
            foreach (var item in setLayouts.EnumerateObject())
            {
                if (!TryNormalizeFossilizeHash(
                    item.Name,
                    out var layoutHash))
                    continue;

                if (!item.Value.TryGetProperty(
                    "bindings",
                    out var bindings) ||
                    bindings.ValueKind !=
                    System.Text.Json.JsonValueKind.Array)
                    continue;

                foreach (var binding in bindings.EnumerateArray())
                {
                    AddFossilizeArrayEdges(
                        edges,
                        2,
                        layoutHash,
                        1,
                        binding,
                        "immutableSamplers",
                        "immutable sampler");
                }
            }
        }
    }

    private static bool ValidateFossilizeVarintSpirv(
        byte[] binary,
        int offset,
        int size,
        uint expectedCodeBytes)
    {
        if (offset < 0 ||
            size < 0 ||
            offset > binary.Length ||
            size > binary.Length - offset ||
            expectedCodeBytes == 0 ||
            expectedCodeBytes % 4 != 0)
            return false;

        ulong expectedWords = expectedCodeBytes / 4;
        ulong decodedWords = 0;
        int position = offset;
        int end = offset + size;
        uint firstWord = 0;

        while (position < end)
        {
            uint value = 0;
            int shift = 0;
            bool complete = false;

            for (int byteIndex = 0; byteIndex < 5; byteIndex++)
            {
                if (position >= end)
                    return false;

                byte current = binary[position++];

                if (byteIndex == 4 &&
                    (current & 0xF0) != 0)
                    return false;

                value |= (uint)(current & 0x7F) << shift;

                if ((current & 0x80) == 0)
                {
                    complete = true;
                    break;
                }

                shift += 7;
            }

            if (!complete)
                return false;

            if (decodedWords == 0)
                firstWord = value;

            decodedWords++;

            if (decodedWords > expectedWords)
                return false;
        }

        return decodedWords == expectedWords &&
               firstWord == 0x07230203;
    }

    private static void ValidateFossilizeShaderModules(
        System.Text.Json.JsonElement root,
        byte[] binary,
        ref long modulesFound,
        ref long modulesValid,
        ref long shaderBytes,
        HashSet<string> allShaderModules)
    {
        if (!root.TryGetProperty("shaderModules", out var modules) ||
            modules.ValueKind !=
            System.Text.Json.JsonValueKind.Object)
            return;

        foreach (var module in modules.EnumerateObject())
        {
            modulesFound++;

            if (TryNormalizeFossilizeHash(
                module.Name,
                out var moduleHash))
            {
                allShaderModules.Add(moduleHash);
            }

            var info = module.Value;

            if (!info.TryGetProperty(
                    "varintOffset",
                    out var offsetValue) ||
                !info.TryGetProperty(
                    "varintSize",
                    out var sizeValue) ||
                !info.TryGetProperty(
                    "codeSize",
                    out var codeSizeValue))
                continue;

            if (!offsetValue.TryGetInt32(out int offset) ||
                !sizeValue.TryGetInt32(out int size) ||
                !codeSizeValue.TryGetUInt32(out uint codeSize))
                continue;

            if (ValidateFossilizeVarintSpirv(
                binary,
                offset,
                size,
                codeSize))
            {
                modulesValid++;
                shaderBytes += codeSize;
            }
        }
    }

    private static bool TryParseFossilizeJson(
        byte[] payload,
        out System.Text.Json.JsonDocument? document,
        out byte[] binary)
    {
        document = null;
        binary = Array.Empty<byte>();

        int jsonLength = Array.IndexOf(payload, (byte)0);

        if (jsonLength < 0)
            jsonLength = payload.Length;
        else
            binary = payload[(jsonLength + 1)..];

        if (jsonLength == 0 ||
            jsonLength > MaxFossilizeJsonBytes)
            return false;

        try
        {
            document = System.Text.Json.JsonDocument.Parse(
                payload.AsMemory(0, jsonLength));

            return true;
        }
        catch (System.Text.Json.JsonException)
        {
            document = null;
            return false;
        }
    }

    private static FossilizeArchiveReport UnavailableFossilizeReport(
        string status)
    {
        return new FossilizeArchiveReport(
            Available: false,
            Status: status,
            Version: 0,
            Entries: 0,
            UniqueResources: 0,
            DuplicateEntries: 0,
            JsonParsed: 0,
            JsonUnavailable: 0,
            Integrity: new FossilizeArchiveIntegrity(
                0, 0, 0, 0, 0, 0, 0, false, false),
            Applications: new FossilizeApplicationSummary(
                0, 0, 0, 0, 0, 0,
                new Dictionary<int, long>()),
            Pipelines: new FossilizePipelineSummary(
                0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
            References: new FossilizeReferenceSummary(0, 0, 0),
            ShaderModules: new FossilizeShaderModuleSummary(
                0, 0, 0, 0, 0,
                0, 0, 0, 0, 0, 0, 0, 0,
                0, 0, 0),
            ApplicationAttribution:
                Array.Empty<FossilizeApplicationAttribution>(),
            UnresolvedApplicationLinks:
                Array.Empty<FossilizeUnresolvedApplicationLink>(),
            UnresolvedResourceEdges:
                Array.Empty<FossilizeUnresolvedResourceEdge>(),
            PipelinesWithoutEdges: Array.Empty<string>(),
            ResourceTagCounts: new Dictionary<int, long>(),
            EvidenceBoundary:
                "Analysis was unavailable. No archive evidence was produced.");
    }

    private static string FormatFossilizeSummary(
        FossilizeArchiveReport report)
    {
        if (!report.Available)
            return report.Status;

        return $"Steam Fossilize v{report.Version}: " +
               $"{report.Entries:N0} entries, " +
               $"{report.UniqueResources:N0} unique resources; " +
               $"graphics {report.Pipelines.Graphics:N0}, " +
               $"compute {report.Pipelines.Compute:N0}, " +
               $"ray tracing {report.Pipelines.RayTracing:N0}; " +
               $"{report.ShaderModules.ModuleStreamsValidated:N0}/" +
               $"{report.ShaderModules.ModuleRecordsFound:N0} SPIR-V streams validated.";
    }

    public static FossilizeArchiveReport AnalyzeFossilizeArchiveForNativeCrossCheck(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Archive path is required.", nameof(path));

        return AnalyzeSteamFossilizeArchive(path);
    }

    private static FossilizeArchiveReport AnalyzeSteamFossilizeArchive(
        string path,
        HashSet<string>? aggregatePipelineKeys = null,
        bool retainResolutionEvidence = false)
    {
        try
        {
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);

            using var reader = new BinaryReader(stream);

            if (stream.Length < 16)
                return UnavailableFossilizeReport("Steam Fossilize archive (header incomplete)");

            var header = reader.ReadBytes(16);

            byte[] expectedMagic =
            {
                0x81, (byte)'F', (byte)'O', (byte)'S',
                (byte)'S', (byte)'I', (byte)'L', (byte)'I',
                (byte)'Z', (byte)'E', (byte)'D', (byte)'B'
            };

            for (int i = 0; i < expectedMagic.Length; i++)
            {
                if (header[i] != expectedMagic[i])
                    return UnavailableFossilizeReport("Steam Fossilize archive (unrecognized header)");
            }

            if (header[12] != 0 ||
                header[13] != 0 ||
                header[14] != 0)
            {
                return UnavailableFossilizeReport("Steam Fossilize archive (invalid reserved header bytes)");
            }

            int version = header[15];

            if (version != 6)
                return UnavailableFossilizeReport($"Steam Fossilize archive (unsupported version {version})");

            // Keep both indexes so the audit can distinguish exact matches
            // from hashes that differ only by hexadecimal letter casing.
            var resources = new HashSet<string>(
                StringComparer.Ordinal);

            var resourcesIgnoreCase = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            var links = new List<FossilizeLink>();

            // Tag 0 application-info records are keyed by the same
            // application hash used by tag 8 application-link records.
            var applicationInfos =
                new Dictionary<string, FossilizeApplicationInfo>(
                    StringComparer.OrdinalIgnoreCase);

            var edges = new List<FossilizeEdge>();

            var pipelineKeys = new HashSet<string>(
                StringComparer.Ordinal);

            var applicationGroups = new Dictionary<string, int>(
                StringComparer.Ordinal);

            var linkTagCounts = new long[11];

            long validEntries = 0;
            long duplicateEntries = 0;
            long checksumsVerified = 0;
            long checksumMismatches = 0;
            long entriesWithoutChecksum = 0;
            long deflateValidated = 0;
            long deflateInvalid = 0;
            long deflateSkipped = 0;
            long uncompressedSizeMismatches = 0;
            long jsonParsed = 0;
            long jsonFailed = 0;

            long modulesFound = 0;
            long modulesValid = 0;
            long shaderBytes = 0;

            var allShaderModules = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            bool truncated = false;
            bool malformed = false;

            while (stream.Position < stream.Length)
            {
                if (stream.Length - stream.Position < 40)
                {
                    truncated = true;
                    break;
                }

                byte[] keyBytes = reader.ReadBytes(40);

                if (keyBytes.Length != 40)
                {
                    truncated = true;
                    break;
                }

                string key =
                    System.Text.Encoding.ASCII.GetString(keyBytes);

                if (key.Any(c => !Uri.IsHexDigit(c)))
                {
                    malformed = true;
                    break;
                }

                string tagText = key.Substring(0, 24);

                if (tagText[..16] != "0000000000000000" ||
                    !uint.TryParse(
                        tagText[16..],
                        System.Globalization.NumberStyles.HexNumber,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out uint tag) ||
                    tag > 10)
                {
                    malformed = true;
                    break;
                }

                string hashText = key.Substring(24, 16);

                if (stream.Length - stream.Position < 16)
                {
                    truncated = true;
                    break;
                }

                uint storedSize = reader.ReadUInt32();
                uint flags = reader.ReadUInt32();
                uint expectedCrc = reader.ReadUInt32();
                uint payloadSize = reader.ReadUInt32();

                if (flags != 1 && flags != 2)
                {
                    malformed = true;
                    break;
                }

                long payloadOffset = stream.Position;

                if (storedSize > stream.Length - payloadOffset)
                {
                    truncated = true;
                    break;
                }

                if (storedSize > 64u * 1024u * 1024u)
                {
                    stream.Position = payloadOffset + storedSize;
                    validEntries++;

                    var oversizedKey = $"{tag}:{hashText}";
                    if (!resources.Add(oversizedKey))
                        duplicateEntries++;

                    resourcesIgnoreCase.Add(oversizedKey);

                    deflateSkipped++;
                    continue;
                }

                byte[] stored = reader.ReadBytes(
                    checked((int)storedSize));

                if (stored.Length != (int)storedSize)
                {
                    truncated = true;
                    break;
                }

                validEntries++;

                var resourceKey = $"{tag}:{hashText}";
                if (!resources.Add(resourceKey))
                    duplicateEntries++;

                resourcesIgnoreCase.Add(resourceKey);

                if (expectedCrc == 0)
                {
                    entriesWithoutChecksum++;
                }
                else
                {
                    uint actualCrc = ComputeFossilizeCrc32(
                        new MemoryStream(stored, false),
                        0,
                        storedSize);

                    if (actualCrc == expectedCrc)
                        checksumsVerified++;
                    else
                        checksumMismatches++;
                }

                if (flags == 1 && storedSize != payloadSize)
                    uncompressedSizeMismatches++;

                if (flags == 2)
                {
                    if (ValidateFossilizeZlibPayload(
                        stored,
                        payloadSize))
                    {
                        deflateValidated++;
                    }
                    else
                    {
                        deflateInvalid++;
                    }
                }

                if (!TryDecodeFossilizePayload(
                    stored,
                    flags,
                    out var decoded))
                {
                    if (flags == 2)
                        deflateSkipped++;

                    continue;
                }

                if (!TryParseFossilizeJson(
                    decoded,
                    out var document,
                    out var binary))
                {
                    jsonFailed++;
                    continue;
                }

                using (document!)
                {
                    jsonParsed++;

                    var root = document!.RootElement;

                    // Resolve tag 8 application hashes through the archive's
                    // tag 0 application-info records. Preserve unnamed records.
                    if (tag == 0 &&
                        root.TryGetProperty(
                            "applicationInfo",
                            out var applicationInfo) &&
                        applicationInfo.ValueKind ==
                            System.Text.Json.JsonValueKind.Object &&
                        TryNormalizeFossilizeHash(
                            hashText,
                            out var applicationInfoHash))
                    {
                        string? applicationName = null;
                        string? engineName = null;

                        if (applicationInfo.TryGetProperty(
                                "applicationName",
                                out var applicationNameValue) &&
                            applicationNameValue.ValueKind ==
                                System.Text.Json.JsonValueKind.String)
                        {
                            applicationName = applicationNameValue.GetString();
                        }

                        if (applicationInfo.TryGetProperty(
                                "engineName",
                                out var engineNameValue) &&
                            engineNameValue.ValueKind ==
                                System.Text.Json.JsonValueKind.String)
                        {
                            engineName = engineNameValue.GetString();
                        }

                        applicationInfos[applicationInfoHash] =
                            new FossilizeApplicationInfo(
                                applicationInfoHash,
                                applicationName,
                                engineName);
                    }

                    if (root.TryGetProperty("link", out var link) &&
                        link.ValueKind ==
                        System.Text.Json.JsonValueKind.Object)
                    {
                        if (TryReadFossilizeHash(
                                link,
                                "application",
                                out var application) &&
                            TryReadFossilizeHash(
                                link,
                                "hash",
                                out var targetHash) &&
                            link.TryGetProperty(
                                "tag",
                                out var targetTagValue) &&
                            targetTagValue.TryGetInt32(
                                out int targetTag) &&
                            targetTag >= 0 &&
                            targetTag <= 10)
                        {
                            links.Add(new FossilizeLink(
                                application,
                                targetTag,
                                targetHash));

                            linkTagCounts[targetTag]++;

                            applicationGroups.TryGetValue(
                                application,
                                out int count);

                            applicationGroups[application] = count + 1;
                        }
                    }

                    ProcessFossilizePipelineMap(
                        root,
                        "graphicsPipelines",
                        6,
                        edges,
                        pipelineKeys);

                    ProcessFossilizePipelineMap(
                        root,
                        "computePipelines",
                        7,
                        edges,
                        pipelineKeys);

                    ProcessFossilizePipelineMap(
                        root,
                        "raytracingPipelines",
                        9,
                        edges,
                        pipelineKeys);

                    ProcessFossilizeLayoutMaps(
                        root,
                        edges);

                    if (tag == 4)
                    {
                        ValidateFossilizeShaderModules(
                            root,
                            binary,
                            ref modulesFound,
                            ref modulesValid,
                            ref shaderBytes,
                            allShaderModules);
                    }
                }
            }

            long linkResolved = 0;
            long linkCaseOnly = 0;
            long linkMissing = 0;

            foreach (var link in links)
            {
                var key = $"{link.Tag}:{link.Hash}";

                if (resources.Contains(key))
                    linkResolved++;
                else if (resourcesIgnoreCase.Contains(key))
                    linkCaseOnly++;
                else
                    linkMissing++;
            }

            long edgeResolved = 0;
            long edgeCaseOnly = 0;
            long edgeMissing = 0;

            var referencedModules = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            var unresolvedModules = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            foreach (var edge in edges)
            {
                if (edge.ToTag == 4)
                    referencedModules.Add(edge.ToHash);

                var key = $"{edge.ToTag}:{edge.ToHash}";

                if (resources.Contains(key))
                {
                    edgeResolved++;
                }
                else if (resourcesIgnoreCase.Contains(key))
                {
                    edgeCaseOnly++;
                }
                else
                {
                    edgeMissing++;

                    if (edge.ToTag == 4)
                        unresolvedModules.Add(edge.ToHash);
                }
            }

            long graphics = pipelineKeys.Count(
                x => x.StartsWith("6:", StringComparison.Ordinal));

            long compute = pipelineKeys.Count(
                x => x.StartsWith("7:", StringComparison.Ordinal));

            long rayTracing = pipelineKeys.Count(
                x => x.StartsWith("9:", StringComparison.Ordinal));

            var pipelineEdges = edges
                .Where(x => x.FromTag is 6 or 7 or 9)
                .ToArray();

            var pipelineResolved = pipelineEdges
                .LongCount(x => resources.Contains(
                    $"{x.ToTag}:{x.ToHash}"));

            var pipelineCaseOnly = pipelineEdges
                .LongCount(x =>
                    !resources.Contains($"{x.ToTag}:{x.ToHash}") &&
                    resourcesIgnoreCase.Contains($"{x.ToTag}:{x.ToHash}"));

            var pipelineMissing =
                pipelineEdges.LongLength -
                pipelineResolved -
                pipelineCaseOnly;

            var pipelineStatus = pipelineEdges
                .GroupBy(x => $"{x.FromTag}:{x.FromHash}")
                .ToDictionary(
                    x => x.Key,
                    x => x.All(e =>
                    {
                        var key = $"{e.ToTag}:{e.ToHash}";
                        return resources.Contains(key) ||
                               resourcesIgnoreCase.Contains(key);
                    }));

            long completePipelines = pipelineStatus.Values.LongCount(
                x => x);

            long incompletePipelines =
                pipelineStatus.Count - completePipelines;

            // Pipeline records with no extracted dependency edges are
            // deliberately not classified as complete.
            var pipelineKeysWithEdges = new HashSet<string>(
                pipelineStatus.Keys,
                StringComparer.Ordinal);

            long totalPipelineRecords =
                graphics + compute + rayTracing;

            long pipelinesWithoutEdges = pipelineKeys.LongCount(
                key => !pipelineKeysWithEdges.Contains(key));

            // Application links are attribution/association records.
            // They are not Vulkan dependency edges.
            var applicationPipelineLinks = links
                .Where(x => x.Tag is 6 or 7 or 9)
                .GroupBy(
                    x => x.Application,
                    StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(x => x.Count())
                .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            var applicationAttribution =
                new System.Text.StringBuilder();

            foreach (var group in links
                .GroupBy(
                    x => x.Application,
                    StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(x => x.Count())
                .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
            {
                var tagCounts = group
                    .GroupBy(x => x.Tag)
                    .OrderBy(x => x.Key)
                    .Select(x => $"{x.Key}:{x.Count():N0}");

                var pipelineLinkCount = group.Count(
                    x => x.Tag is 6 or 7 or 9);

                if (applicationAttribution.Length > 0)
                    applicationAttribution.Append("; ");

                var identity = GetFossilizeApplicationLabel(
                    group.Key,
                    applicationInfos);

                var engine = GetFossilizeApplicationEngine(
                    group.Key,
                    applicationInfos);

                applicationAttribution.Append(
                    identity);

                if (engine is not null)
                    applicationAttribution.Append($" (engine: {engine})");

                applicationAttribution.Append(
                    $" [{string.Join(", ", tagCounts)}; " +
                    $"pipeline links {pipelineLinkCount:N0}]");
            }

            var unresolvedApplicationLinks = links
                .Where(x =>
                {
                    var key = $"{x.Tag}:{x.Hash}";
                    return !resources.Contains(key) &&
                           !resourcesIgnoreCase.Contains(key);
                })
                .OrderBy(x => x.Application, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Tag)
                .ThenBy(x => x.Hash, StringComparer.Ordinal)
                .ToArray();

            var unresolvedResourceEdges = edges
                .Where(x =>
                {
                    var key = $"{x.ToTag}:{x.ToHash}";
                    return !resources.Contains(key) &&
                           !resourcesIgnoreCase.Contains(key);
                })
                .OrderBy(x => x.FromTag)
                .ThenBy(x => x.FromHash, StringComparer.Ordinal)
                .ThenBy(x => x.ToTag)
                .ThenBy(x => x.ToHash, StringComparer.Ordinal)
                .ToArray();

            // Tag 8 links to tag 4 are application associations, not
            // Vulkan pipeline dependencies. Track them independently.
            var applicationLinkedModules = new HashSet<string>(
                links
                    .Where(x => x.Tag == 4)
                    .Select(x => x.Hash),
                StringComparer.OrdinalIgnoreCase);

            long applicationLinkedModuleResources =
                applicationLinkedModules.LongCount(
                    x => allShaderModules.Contains(x));

            long applicationLinkedModuleHashes =
                applicationLinkedModules.Count;

            long applicationLinkedModuleHashesMissing =
                applicationLinkedModuleHashes -
                applicationLinkedModuleResources;

            // Classify module references by the pipeline types that
            // explicitly reference them in the recorded create-info.
            long modulesReferencedByMultiplePipelines = edges
                .Where(x => (x.FromTag is 6 or 7 or 9) && x.ToTag == 4)
                .GroupBy(
                    x => x.ToHash,
                    StringComparer.OrdinalIgnoreCase)
                .LongCount(group => group
                    .Select(x => $"{x.FromTag}:{x.FromHash}")
                    .Distinct(StringComparer.Ordinal)
                    .Skip(1)
                    .Any());

            var graphicsModules = new HashSet<string>(
                edges
                    .Where(x => x.FromTag == 6 && x.ToTag == 4)
                    .Select(x => x.ToHash),
                StringComparer.OrdinalIgnoreCase);

            var computeModules = new HashSet<string>(
                edges
                    .Where(x => x.FromTag == 7 && x.ToTag == 4)
                    .Select(x => x.ToHash),
                StringComparer.OrdinalIgnoreCase);

            var rayTracingModules = new HashSet<string>(
                edges
                    .Where(x => x.FromTag == 9 && x.ToTag == 4)
                    .Select(x => x.ToHash),
                StringComparer.OrdinalIgnoreCase);

            long graphicsOnlyModules = 0;
            long computeOnlyModules = 0;
            long graphicsAndComputeModules = 0;
            long rayTracingOnlyModules = 0;
            long otherPipelineCombinationModules = 0;
            long unreferencedModules = 0;
            long unreferencedModulesWithApplicationLinks = 0;
            long unreferencedModulesWithoutApplicationLinks = 0;

            foreach (var module in allShaderModules)
            {
                bool graphicsUse = graphicsModules.Contains(module);
                bool computeUse = computeModules.Contains(module);
                bool rayUse = rayTracingModules.Contains(module);

                if (!graphicsUse && !computeUse && !rayUse)
                {
                    unreferencedModules++;

                    if (applicationLinkedModules.Contains(module))
                        unreferencedModulesWithApplicationLinks++;
                    else
                        unreferencedModulesWithoutApplicationLinks++;
                }
                else if (graphicsUse && !computeUse && !rayUse)
                    graphicsOnlyModules++;
                else if (computeUse && !graphicsUse && !rayUse)
                    computeOnlyModules++;
                else if (graphicsUse && computeUse && !rayUse)
                    graphicsAndComputeModules++;
                else if (rayUse && !graphicsUse && !computeUse)
                    rayTracingOnlyModules++;
                else
                    otherPipelineCombinationModules++;
            }

            var linkBreakdown = new System.Text.StringBuilder();

            for (int i = 0; i < linkTagCounts.Length; i++)
            {
                if (linkTagCounts[i] == 0)
                    continue;

                if (linkBreakdown.Length > 0)
                    linkBreakdown.Append(", ");

                linkBreakdown.Append(
                    $"{i}:{linkTagCounts[i]:N0}");
            }

            var structuredApplications = links
                .GroupBy(
                    x => x.Application,
                    StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(x => x.Count())
                .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
                .Select(group =>
                {
                    var tagCounts = group
                        .GroupBy(x => x.Tag)
                        .OrderBy(x => x.Key)
                        .ToDictionary(
                            x => x.Key,
                            x => (long)x.Count());

                    return new FossilizeApplicationAttribution(
                        ApplicationHash: group.Key,
                        ApplicationName: GetFossilizeApplicationLabel(
                            group.Key, applicationInfos),
                        EngineName: GetFossilizeApplicationEngine(
                            group.Key, applicationInfos),
                        LinkCount: group.LongCount(),
                        PipelineLinkCount: group.LongCount(
                            x => x.Tag is 6 or 7 or 9),
                        TagCounts: tagCounts);
                })
                .ToArray();

            var structuredUnresolvedApplicationLinks =
                unresolvedApplicationLinks
                    .Select(link => new FossilizeUnresolvedApplicationLink(
                        ApplicationHash: link.Application,
                        ApplicationName: GetFossilizeApplicationLabel(
                            link.Application, applicationInfos),
                        EngineName: GetFossilizeApplicationEngine(
                            link.Application, applicationInfos),
                        TargetTag: link.Tag,
                        TargetHash: link.Hash))
                    .ToArray();

            var structuredUnresolvedResourceEdges =
                unresolvedResourceEdges
                    .Select(edge => new FossilizeUnresolvedResourceEdge(
                        edge.FromTag,
                        edge.FromHash,
                        edge.ToTag,
                        edge.ToHash,
                        edge.Kind))
                    .ToArray();

            var structuredPipelinesWithoutEdges = pipelineKeys
                .Where(key => !pipelineKeysWithEdges.Contains(key))
                .OrderBy(key => key, StringComparer.Ordinal)
                .ToArray();

            var resourceTagCounts = resources
                .Select(resource =>
                {
                    int separator = resource.IndexOf(':');
                    return separator > 0 &&
                           int.TryParse(resource[..separator], out int tag)
                        ? tag
                        : -1;
                })
                .Where(tag => tag >= 0)
                .GroupBy(tag => tag)
                .OrderBy(group => group.Key)
                .ToDictionary(
                    group => group.Key,
                    group => (long)group.Count());

            var targetTagCounts = Enumerable.Range(
                    0, linkTagCounts.Length)
                .Where(index => linkTagCounts[index] > 0)
                .ToDictionary(
                    index => index,
                    index => linkTagCounts[index]);

            // Merge normalized tag:hash identities into the caller's set.
            // The HashSet removes duplicate pipeline identities across archives.
            aggregatePipelineKeys?.UnionWith(pipelineKeys);

            return new FossilizeArchiveReport(
                Available: true,
                Status: "Archive analyzed.",
                Version: version,
                Entries: validEntries,
                UniqueResources: resources.Count,
                DuplicateEntries: duplicateEntries,
                JsonParsed: jsonParsed,
                JsonUnavailable: jsonFailed,
                Integrity: new FossilizeArchiveIntegrity(
                    ChecksumsVerified: checksumsVerified,
                    ChecksumMismatches: checksumMismatches,
                    EntriesWithoutChecksum: entriesWithoutChecksum,
                    DeflateValidated: deflateValidated,
                    DeflateInvalid: deflateInvalid,
                    DeflateSkipped: deflateSkipped,
                    UncompressedSizeMismatches: uncompressedSizeMismatches,
                    Truncated: truncated,
                    Malformed: malformed),
                Applications: new FossilizeApplicationSummary(
                    IdentityCount: applicationInfos.Count,
                    LinkCount: links.Count,
                    ApplicationGroupCount: applicationGroups.Count,
                    ExactMatches: linkResolved,
                    CaseOnlyMatches: linkCaseOnly,
                    UnresolvedLinks: linkMissing,
                    TargetTagCounts: targetTagCounts),
                Pipelines: new FossilizePipelineSummary(
                    Graphics: graphics,
                    Compute: compute,
                    RayTracing: rayTracing,
                    TotalRecords: totalPipelineRecords,
                    RecordsWithDependencyEdges: pipelineStatus.Count,
                    EdgeComplete: completePipelines,
                    WithUnresolvedDependencies: incompletePipelines,
                    WithoutDependencyEdges: pipelinesWithoutEdges,
                    ReferenceExact: pipelineResolved,
                    ReferenceCaseOnly: pipelineCaseOnly,
                    ReferenceUnresolved: pipelineMissing),
                References: new FossilizeReferenceSummary(
                    ExactMatches: edgeResolved,
                    CaseOnlyMatches: edgeCaseOnly,
                    Unresolved: edgeMissing),
                ShaderModules: new FossilizeShaderModuleSummary(
                    ReferencedDistinctModules: referencedModules.Count,
                    UnresolvedReferencedModules: unresolvedModules.Count,
                    ModuleRecordsFound: modulesFound,
                    ModuleStreamsValidated: modulesValid,
                    ValidatedCodeBytes: shaderBytes,
                    GraphicsOnly: graphicsOnlyModules,
                    ComputeOnly: computeOnlyModules,
                    GraphicsAndCompute: graphicsAndComputeModules,
                    RayTracingOnly: rayTracingOnlyModules,
                    OtherPipelineCombinations: otherPipelineCombinationModules,
                    NotReferencedByExtractedPipelines: unreferencedModules,
                    NotReferencedWithApplicationLinks: unreferencedModulesWithApplicationLinks,
                    NotReferencedWithoutApplicationLinks: unreferencedModulesWithoutApplicationLinks,
                    ApplicationLinkedHashes: applicationLinkedModuleHashes,
                    ApplicationLinkedStoredModules: applicationLinkedModuleResources,
                    ApplicationLinkedHashesWithoutStoredModule: applicationLinkedModuleHashesMissing,
                    ModulesReferencedByMultiplePipelines:
                        modulesReferencedByMultiplePipelines),
                ApplicationAttribution: structuredApplications,
                UnresolvedApplicationLinks: structuredUnresolvedApplicationLinks,
                UnresolvedResourceEdges: structuredUnresolvedResourceEdges,
                PipelinesWithoutEdges: structuredPipelinesWithoutEdges,
                ResourceTagCounts: resourceTagCounts,
                EvidenceBoundary:
                    "Application links are associations; dependency edges are extracted " +
                    "from recorded Vulkan create-info; SPIR-V validation establishes " +
                    "structural validity only; none of these checks proves that a driver " +
                    "compiled or executed a pipeline.",
                ResourceIdentities: retainResolutionEvidence
                    ? resources.ToArray()
                    : null,
                DependencyEdges: retainResolutionEvidence
                    ? edges.Select(edge => new FossilizeDependencyEdge(
                        edge.FromTag,
                        edge.FromHash,
                        edge.ToTag,
                        edge.ToHash,
                        edge.Kind)).ToArray()
                    : null);
        }
        catch (UnauthorizedAccessException)
        {
            return UnavailableFossilizeReport("Steam Fossilize archive (access denied during analysis)");
        }
        catch (IOException ex)
        {
            return UnavailableFossilizeReport($"Steam Fossilize archive (read error: {ex.Message})");
        }
        catch (Exception ex)
        {
            return UnavailableFossilizeReport($"Steam Fossilize archive (analysis unavailable: {ex.Message})");
        }
    }

    private static bool CanSupplyCrossArchiveResources(
        FossilizeArchiveReport report)
    {
        // Only structurally trustworthy archives may supply resource
        // identities to another archive's dependency resolution.
        // Unresolved dependencies alone do not disqualify a resource source.
        // DuplicateEntries is NOT required to be 0 here: Fossilize's
        // append-write model produces duplicate tag:hash entries in healthy
        // archives (the same resource rewritten by different application
        // sessions), and duplicates do not prevent an archive from
        // supplying its resource identities to another archive.
        return report.Available &&
               report.ResourceIdentities is not null &&
               report.Integrity.ChecksumMismatches == 0 &&
               report.Integrity.DeflateInvalid == 0 &&
               report.Integrity.UncompressedSizeMismatches == 0 &&
               !report.Integrity.Truncated &&
               !report.Integrity.Malformed &&
               report.JsonUnavailable == 0;
    }

    private static FossilizeArchiveReport ResolveCrossArchiveDependencies(
        FossilizeArchiveReport report,
        HashSet<string> resources,
        HashSet<string> resourcesIgnoreCase)
    {
        if (!report.Available || report.DependencyEdges is not { } edges)
            return report;

        bool IsResolved(FossilizeDependencyEdge edge)
        {
            var key = $"{edge.ToTag}:{edge.ToHash}";
            return resources.Contains(key) ||
                   resourcesIgnoreCase.Contains(key);
        }

        bool IsExact(FossilizeDependencyEdge edge) =>
            resources.Contains($"{edge.ToTag}:{edge.ToHash}");

        long exactReferences = edges.LongCount(IsExact);
        long caseOnlyReferences = edges.LongCount(
            edge => !IsExact(edge) && IsResolved(edge));
        long unresolvedReferences =
            (long)edges.Count - exactReferences - caseOnlyReferences;

        var pipelineEdges = edges
            .Where(edge => edge.FromTag is 6 or 7 or 9)
            .ToArray();

        long pipelineExact = pipelineEdges.LongCount(IsExact);
        long pipelineCaseOnly = pipelineEdges.LongCount(
            edge => !IsExact(edge) && IsResolved(edge));
        long pipelineUnresolved =
            pipelineEdges.LongLength - pipelineExact - pipelineCaseOnly;

        var pipelineStatus = pipelineEdges
            .GroupBy(edge => $"{edge.FromTag}:{edge.FromHash}")
            .ToDictionary(
                group => group.Key,
                group => group.All(IsResolved));

        long completePipelines = pipelineStatus.Values.LongCount(
            complete => complete);

        long incompletePipelines =
            pipelineStatus.Count - completePipelines;

        var unresolvedResourceEdges = edges
            .Where(edge => !IsResolved(edge))
            .OrderBy(edge => edge.FromTag)
            .ThenBy(edge => edge.FromHash, StringComparer.Ordinal)
            .ThenBy(edge => edge.ToTag)
            .ThenBy(edge => edge.ToHash, StringComparer.Ordinal)
            .Select(edge => new FossilizeUnresolvedResourceEdge(
                edge.FromTag,
                edge.FromHash,
                edge.ToTag,
                edge.ToHash,
                edge.Kind))
            .ToArray();

        long unresolvedModules = pipelineEdges
            .Where(edge => edge.ToTag == 4 && !IsResolved(edge))
            .Select(edge => edge.ToHash)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .LongCount();

        return report with
        {
            Pipelines = report.Pipelines with
            {
                RecordsWithDependencyEdges = pipelineStatus.Count,
                EdgeComplete = completePipelines,
                WithUnresolvedDependencies = incompletePipelines,
                ReferenceExact = pipelineExact,
                ReferenceCaseOnly = pipelineCaseOnly,
                ReferenceUnresolved = pipelineUnresolved
            },
            References = new FossilizeReferenceSummary(
                exactReferences,
                caseOnlyReferences,
                unresolvedReferences),
            ShaderModules = report.ShaderModules with
            {
                UnresolvedReferencedModules = unresolvedModules
            },
            UnresolvedResourceEdges = unresolvedResourceEdges
        };
    }

    // Automatic game-card enrichment uses bounded archive discovery.
    // The manual workload inventory remains a separate, full diagnostic.
    private const int MaxFossilizeProbeDirectoriesPerRoot = 300;
    private const int MaxFossilizeProbeDepth = 8;
    public const int FossilizeAnalysisVersion = 4;
    private const int MaxFossilizeArchivesPerGame = 32;

    public static FossilizeEstimateProbeResult ProbeFossilizeEstimate(
        GameInfo game,
        FossilizeEstimateProbeResult? cachedResult = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var roots = BuildRoots(game);

            // For Steam, use the AppID-specific shader-cache root.
            // This avoids accidentally combining other games' Steam caches.
            var steamRoot = roots.FirstOrDefault(
                root => root.Label == "Steam shader cache");

            if (game.Source == GameSource.Steam && steamRoot != null)
            {
                roots = new List<ScanRoot> { steamRoot };
            }
            else
            {
                roots = roots
                    .OrderBy(root =>
                        root.Label == "Proton prefix" ? 0 :
                        root.Label == "Game installation" ? 1 : 2)
                    .ToList();
            }

            var discovered = new List<(
                string ArchivePath,
                string ScanLocation,
                long FileLength,
                DateTime LastWriteUtc)>();

            var seenPaths = new HashSet<string>(StringComparer.Ordinal);
            bool discoveryComplete = true;

            foreach (var root in roots)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var search = FindFossilizeArchivesInRoot(
                    root,
                    cancellationToken);

                if (!search.Complete)
                    discoveryComplete = false;

                foreach (var archivePath in search.ArchivePaths)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    string fullPath;

                    try
                    {
                        fullPath = Path.GetFullPath(archivePath);
                    }
                    catch
                    {
                        discoveryComplete = false;
                        continue;
                    }

                    if (!seenPaths.Add(fullPath))
                        continue;

                    try
                    {
                        var info = new FileInfo(fullPath);
                        if (!info.Exists)
                        {
                            discoveryComplete = false;
                            continue;
                        }

                        string relative = Path.GetRelativePath(
                            root.Path,
                            fullPath).Replace(
                                Path.DirectorySeparatorChar,
                                '/');

                        discovered.Add((
                            fullPath,
                            root.Label + "/" + relative,
                            info.Length,
                            info.LastWriteTimeUtc));
                    }
                    catch
                    {
                        discoveryComplete = false;
                    }

                    if (discovered.Count > MaxFossilizeArchivesPerGame)
                    {
                        discoveryComplete = false;
                        break;
                    }
                }

                if (discovered.Count > MaxFossilizeArchivesPerGame)
                    break;
            }

            discovered = discovered
                .OrderBy(
                    archive => archive.ArchivePath,
                    StringComparer.Ordinal)
                .ToList();

            // Reuse a previous analysis only after rediscovering the full
            // archive set and confirming every path, size and timestamp.
            if (discoveryComplete &&
                cachedResult?.AnalysisVersion == FossilizeAnalysisVersion &&
                cachedResult?.ProbeComplete == true &&
                cachedResult.Archives is { } cachedArchives &&
                cachedArchives.Count == discovered.Count)
            {
                var cachedByPath = cachedArchives.ToDictionary(
                    archive => archive.ArchivePath,
                    StringComparer.Ordinal);

                bool unchanged = discovered.All(current =>
                    cachedByPath.TryGetValue(
                        current.ArchivePath,
                        out var previous) &&
                    previous.ScanLocation == current.ScanLocation &&
                    previous.FileLength == current.FileLength &&
                    previous.LastWriteUtc == current.LastWriteUtc);

                if (unchanged)
                    return cachedResult with { CheckedAtUtc = DateTime.UtcNow };
            }

            bool archiveFound = discovered.Count > 0;
            string? firstPath = discovered.FirstOrDefault().ArchivePath;
            string? combinedLocations = discovered.Count == 0
                ? null
                : string.Join(
                    " | ",
                    discovered.Select(archive => archive.ScanLocation));

            if (!discoveryComplete)
            {
                var partialMetadata = discovered
                    .Select(archive => new FossilizeArchiveProbeMetadata(
                        archive.ArchivePath,
                        archive.ScanLocation,
                        archive.FileLength,
                        archive.LastWriteUtc,
                        0,
                        false,
                        false,
                        "Archive set not analyzed because bounded discovery was incomplete."))
                    .ToArray();

                return new FossilizeEstimateProbeResult(
                    ArchiveFound: archiveFound,
                    ProbeComplete: false,
                    Accepted: false,
                    PipelineRecords: 0,
                    ArchivePath: firstPath,
                    ScanLocation: combinedLocations,
                    FileLength: discovered.Count == 1 ? discovered[0].FileLength : 0,
                    LastWriteUtc: discovered.Count == 1 ? discovered[0].LastWriteUtc : null,
                    CheckedAtUtc: DateTime.UtcNow,
                    Note: "Archive discovery reached its directory or archive limit. The partial result is not used as an estimate.",
                    Archives: partialMetadata,
                    ArchiveCount: discovered.Count);
            }

            if (discovered.Count == 0)
            {
                return new FossilizeEstimateProbeResult(
                    ArchiveFound: false,
                    ProbeComplete: true,
                    Accepted: false,
                    PipelineRecords: 0,
                    ArchivePath: null,
                    ScanLocation: null,
                    FileLength: 0,
                    LastWriteUtc: null,
                    CheckedAtUtc: DateTime.UtcNow,
                    Note: "No game-scoped Steam Fossilize v6 archives found.",
                    Archives: Array.Empty<FossilizeArchiveProbeMetadata>(),
                    ArchiveCount: 0);
            }

            // Each archive contributes its normalized tag:hash identities
            // to this shared set. Cross-archive duplicates count only once.
            var aggregatePipelineKeys = new HashSet<string>(
                StringComparer.Ordinal);

            var analyzedArchives = new Dictionary<
                string,
                (FossilizeArchiveReport Report, bool Stable)>(
                    StringComparer.Ordinal);

            foreach (var archive in discovered)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var report = AnalyzeSteamFossilizeArchive(
                    archive.ArchivePath,
                    aggregatePipelineKeys,
                    retainResolutionEvidence: true);

                bool stable = false;

                try
                {
                    var after = new FileInfo(archive.ArchivePath);
                    after.Refresh();

                    // Steam's shadercache write model is APPEND: the file grows
                    // when Steam flushes new pipeline records after a game exits.
                    // A probe that finishes reading while Steam is still appending
                    // sees after.Length > archive.FileLength, but what we read is
                    // a valid prefix of the final file. Accept growth. Reject
                    // shrink (rewrite or truncation invalidates the read) and
                    // mtime-backwards-with-growth (pathological rewrite that
                    // produces a larger file with an older mtime).
                    stable = after.Exists &&
                             after.Length >= archive.FileLength &&
                             after.LastWriteTimeUtc >= archive.LastWriteUtc;
                }
                catch { }

                analyzedArchives.Add(
                    archive.ArchivePath,
                    (report, stable));
            }

            var sharedResources = new HashSet<string>(
                StringComparer.Ordinal);

            var sharedResourcesIgnoreCase = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            foreach (var analyzed in analyzedArchives.Values)
            {
                if (!analyzed.Stable ||
                    !CanSupplyCrossArchiveResources(analyzed.Report))
                    continue;

                foreach (var identity in analyzed.Report.ResourceIdentities!)
                {
                    sharedResources.Add(identity);
                    sharedResourcesIgnoreCase.Add(identity);
                }
            }

            var archiveMetadata =
                new List<FossilizeArchiveProbeMetadata>();

            var unresolvedDiagnostics = new List<string>();

            bool allArchivesAccepted = true;
            bool allArchivesStable = true;

            foreach (var archive in discovered)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var analyzed = analyzedArchives[archive.ArchivePath];

                var report = ResolveCrossArchiveDependencies(
                    analyzed.Report,
                    sharedResources,
                    sharedResourcesIgnoreCase);

                foreach (var edge in report.UnresolvedResourceEdges)
                {
                    unresolvedDiagnostics.Add(
                        $"{archive.ArchivePath}\t"
                        + $"{edge.FromTag}:{edge.FromHash}\t"
                        + $"{edge.ToTag}:{edge.ToHash}\t"
                        + edge.Kind);
                }

                bool stable = analyzed.Stable;

                // Structural trust is a hard requirement: checksum,
                // deflate, size, truncation, malformed, JSON coverage.
                // Dependency completeness is NOT a hard requirement.
                // A Fossilize archive is allowed to reference pipeline
                // libraries and shader modules that live in another
                // archive (Steam's per-user cache, a sibling app cache,
                // or a target the game pruned later). Rejecting the
                // archive for unresolved references throws away every
                // structurally valid pipeline record it does carry.
                // Split trust from completeness: trust drives
                // acceptance; completeness drives confidence reporting.
                bool structurallyTrusted =
                    stable &&
                    report.Available &&
                    report.Integrity.ChecksumMismatches == 0 &&
                    report.Integrity.DeflateInvalid == 0 &&
                    report.Integrity.UncompressedSizeMismatches == 0 &&
                    !report.Integrity.Truncated &&
                    !report.Integrity.Malformed &&
                    report.JsonUnavailable == 0 &&
                    report.Pipelines.TotalRecords >= 0;

                bool archiveAccepted = structurallyTrusted;

                if (!stable)
                    allArchivesStable = false;

                if (!archiveAccepted)
                    allArchivesAccepted = false;

                string archiveNote;

                if (!stable)
                {
                    archiveNote = "Archive changed while being analyzed.";
                }
                else if (!report.Available)
                {
                    archiveNote = report.Status;
                }
                else if (archiveAccepted)
                {
                    archiveNote =
                        "Archive passed integrity and pipeline-reference validation.";
                }
                else
                {
                    var rejectionReasons = new List<string>();

                    if (!stable)
                        rejectionReasons.Add("archive changed while being analyzed");

                    if (!report.Available)
                        rejectionReasons.Add(report.Status);

                    if (report.Integrity.ChecksumMismatches > 0)
                        rejectionReasons.Add($"checksum mismatches: {report.Integrity.ChecksumMismatches:N0}");

                    if (report.Integrity.DeflateInvalid > 0)
                        rejectionReasons.Add($"invalid Deflate streams: {report.Integrity.DeflateInvalid:N0}");

                    if (report.Integrity.UncompressedSizeMismatches > 0)
                        rejectionReasons.Add($"uncompressed-size mismatches: {report.Integrity.UncompressedSizeMismatches:N0}");

                    if (report.Integrity.Truncated)
                        rejectionReasons.Add("archive is truncated");

                    if (report.Integrity.Malformed)
                        rejectionReasons.Add("archive is malformed");

                    if (report.JsonUnavailable > 0)
                        rejectionReasons.Add($"unavailable JSON records: {report.JsonUnavailable:N0}");

                    if (report.Pipelines.TotalRecords < 0)
                        rejectionReasons.Add("negative pipeline record count");

                    archiveNote = rejectionReasons.Count > 0
                        ? "Archive rejected: " + string.Join("; ", rejectionReasons) + "."
                        : "Archive rejected, but no individual rejection condition was identified.";
                }

                archiveMetadata.Add(new FossilizeArchiveProbeMetadata(
                    archive.ArchivePath,
                    archive.ScanLocation,
                    archive.FileLength,
                    archive.LastWriteUtc,
                    report.Available ? report.Pipelines.TotalRecords : 0,
                    report.Available,
                    archiveAccepted,
                    archiveNote));
            }

            var diagnosticPath = Path.Combine(
                Path.GetTempPath(),
                "silkyshaders-fossilize-unresolved.txt");

            var diagnosticLines = new List<string>
            {
                "Fossilize unresolved dependency edges",
                $"Generated UTC: {DateTime.UtcNow:O}",
                $"Unresolved edge count: {unresolvedDiagnostics.Count}",
                "Archive\tFrom identity\tMissing target identity\tKind"
            };

            diagnosticLines.AddRange(unresolvedDiagnostics);
            File.WriteAllLines(diagnosticPath, diagnosticLines);

            long graphics = aggregatePipelineKeys.LongCount(
                key => key.StartsWith("6:", StringComparison.Ordinal));

            long compute = aggregatePipelineKeys.LongCount(
                key => key.StartsWith("7:", StringComparison.Ordinal));

            long rayTracing = aggregatePipelineKeys.LongCount(
                key => key.StartsWith("9:", StringComparison.Ordinal));

            long distinctPipelineRecords = aggregatePipelineKeys.Count;

            bool probeComplete = discoveryComplete && allArchivesStable;

            // At least one structurally valid archive with records is enough
            // to populate the card. The prior strict rule (every archive must
            // be accepted) took War Thunder's 227k-pipeline base archive down
            // with the 7.4 MB app archive whenever Steam was mid-append to the
            // app file. Per-archive metadata still records the rejection; the
            // aggregate uses the accepted archives. The "any accepted" rule is
            // paired with distinctPipelineRecords > 0, so a game whose only
            // archive was rejected still produces accepted:false.
            bool anyArchiveAccepted = archiveMetadata.Any(m => m.Accepted);

            bool accepted =
                probeComplete &&
                anyArchiveAccepted &&
                distinctPipelineRecords > 0;

            string note = accepted
                ? $"{discovered.Count} archive(s) validated; {distinctPipelineRecords:N0} distinct pipeline identities after cross-archive deduplication."
                : !probeComplete
                    ? "One or more archives changed during analysis. Retry required."
                    : !allArchivesAccepted
                        ? "One or more archives failed validation. Aggregate is not used as an estimate."
                        : "No distinct pipeline identities were found.";

            return new FossilizeEstimateProbeResult(
                ArchiveFound: true,
                ProbeComplete: probeComplete,
                Accepted: accepted,
                PipelineRecords: distinctPipelineRecords,
                ArchivePath: discovered.Count == 1 ? discovered[0].ArchivePath : null,
                ScanLocation: combinedLocations,
                FileLength: discovered.Count == 1 ? discovered[0].FileLength : 0,
                LastWriteUtc: discovered.Count == 1 ? discovered[0].LastWriteUtc : null,
                CheckedAtUtc: DateTime.UtcNow,
                Note: note,
                Archives: archiveMetadata,
                ArchiveCount: discovered.Count,
                GraphicsRecords: graphics,
                ComputeRecords: compute,
                RayTracingRecords: rayTracing);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new FossilizeEstimateProbeResult(
                ArchiveFound: false,
                ProbeComplete: false,
                Accepted: false,
                PipelineRecords: 0,
                ArchivePath: null,
                ScanLocation: null,
                FileLength: 0,
                LastWriteUtc: null,
                CheckedAtUtc: DateTime.UtcNow,
                Note: $"Fossilize probe failed: {ex.Message}");
        }
    }

    private static (List<string> ArchivePaths, bool Complete)
        FindFossilizeArchivesInRoot(
            ScanRoot root,
            CancellationToken cancellationToken)
    {
        var archivePaths = new List<string>();
        var seenArchives = new HashSet<string>(StringComparer.Ordinal);

        var pending = new Queue<(
            string Path,
            int Depth,
            bool InsidePipelineDirectory)>();

        bool rootIsPipelineDirectory = string.Equals(
            Path.GetFileName(root.Path),
            "fozpipelinesv6",
            StringComparison.OrdinalIgnoreCase);

        pending.Enqueue((root.Path, 0, rootIsPipelineDirectory));

        int directoriesVisited = 0;
        bool complete = true;

        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (directoriesVisited >= MaxFossilizeProbeDirectoriesPerRoot)
            {
                complete = false;
                break;
            }

            var current = pending.Dequeue();
            directoriesVisited++;

            string currentPath;

            try
            {
                currentPath = Path.GetFullPath(current.Path);

                var attributes = File.GetAttributes(currentPath);

                if ((attributes & FileAttributes.ReparsePoint) != 0)
                    continue;
            }
            catch
            {
                complete = false;
                continue;
            }

            if (current.InsidePipelineDirectory)
            {
                try
                {
                    foreach (var file in Directory.EnumerateFiles(currentPath))
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        if (!string.Equals(
                            Path.GetExtension(file),
                            ".foz",
                            StringComparison.OrdinalIgnoreCase))
                            continue;

                        // Steam stores auxiliary whitelist and replay-cache
                        // files beside pipeline databases. They are not
                        // application pipeline archives for this analysis.
                        string fileName = Path.GetFileName(file);

                        if (fileName.Equals(
                                "steam_pipeline_cache_whitelist.foz",
                                StringComparison.OrdinalIgnoreCase) ||
                            fileName.StartsWith(
                                "replay_cache.",
                                StringComparison.OrdinalIgnoreCase))
                            continue;

                        string fullPath = Path.GetFullPath(file);

                        if (seenArchives.Add(fullPath))
                            archivePaths.Add(fullPath);

                        if (archivePaths.Count > MaxFossilizeArchivesPerGame)
                        {
                            complete = false;
                            break;
                        }
                    }
                }
                catch
                {
                    complete = false;
                }
            }

            if (archivePaths.Count > MaxFossilizeArchivesPerGame)
                break;

            if (current.Depth >= MaxFossilizeProbeDepth)
            {
                try
                {
                    if (Directory.EnumerateDirectories(currentPath).Any())
                        complete = false;
                }
                catch
                {
                    complete = false;
                }

                continue;
            }

            try
            {
                foreach (var child in Directory.EnumerateDirectories(currentPath))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    string name = Path.GetFileName(child);

                    if (name.Equals(".git", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("node_modules", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("WinSxS", StringComparison.OrdinalIgnoreCase))
                        continue;

                    try
                    {
                        var attributes = File.GetAttributes(child);

                        if ((attributes & FileAttributes.ReparsePoint) != 0)
                            continue;
                    }
                    catch
                    {
                        complete = false;
                        continue;
                    }

                    bool insidePipelineDirectory =
                        current.InsidePipelineDirectory ||
                        name.Equals(
                            "fozpipelinesv6",
                            StringComparison.OrdinalIgnoreCase);

                    pending.Enqueue((
                        child,
                        current.Depth + 1,
                        insidePipelineDirectory));
                }
            }
            catch
            {
                complete = false;
            }
        }

        if (pending.Count > 0)
            complete = false;

        return (
            archivePaths
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToList(),
            complete);
    }

    private static string GetFormat(
        string extension,
        string relativePath,
        string fullPath,
        List<FossilizeArchiveReport> fossilizeReports)
    {
        var ext = extension.ToLowerInvariant();

        var normalizedPath = relativePath
            .Replace(Path.DirectorySeparatorChar, '/')
            .ToLowerInvariant();

        if (ext == ".foz")
        {
            if ((normalizedPath.StartsWith("fozpipelinesv6/") ||
                 normalizedPath.Contains("/fozpipelinesv6/")) &&
                ext == ".foz")
            {
                var report = AnalyzeSteamFossilizeArchive(fullPath) with
                {
                    ScanLocation = relativePath
                };

                fossilizeReports.Add(report);
                return FormatFossilizeSummary(report);
            }

            if (normalizedPath.Contains("/mesa_shader_cache_sf/"))
            {
                if (normalizedPath.EndsWith("/foz_cache_idx.foz"))
                    return "Mesa shader cache index";

                if (normalizedPath.Contains("/navi33/") &&
                    normalizedPath.EndsWith("/foz_cache.foz"))
                {
                    return "Mesa NAVI33 shader cache database";
                }

                if (normalizedPath.Contains("/radv/") &&
                    normalizedPath.EndsWith("/foz_cache.foz"))
                {
                    return "Mesa RADV shader cache database";
                }

                if (normalizedPath.EndsWith("/foz_cache.foz"))
                    return "Mesa shader cache database";
            }

            return "Pipeline cache candidate (unclassified)";
        }

        return ext switch
        {
            ".upipelinecache" => "Unreal pipeline cache candidate",
            ".ushaderprecache" => "Unreal shader cache candidate",
            ".spv" => "SPIR-V file candidate",
            ".pipelinecache" => "Pipeline cache candidate",
            ".psocache" => "PSO cache candidate",
            ".shadercache" => "Shader cache candidate",
            _ => "Filename match (unverified)"
        };
    }
}
