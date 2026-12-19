using System;
using System.Collections.Generic;
using System.Linq;

namespace SCSKiller.Linux.Core.Pipelines;

/// <summary>
/// Describes how complete a discovered Steam bucket is for further input validation.
/// This is not a replay-execution status.
/// </summary>
public enum SteamFossilizeReplayPlanState
{
    MissingPipelineArchive,
    AmbiguousPipelineArchive,
    CandidateForInputValidation
}

/// <summary>
/// A bucket-scoped, read-only replay planning record.
/// Archive paths are kept in their original bucket and are never merged here.
/// </summary>
public sealed record SteamFossilizeReplayBucketPlan(
    string LibraryPath,
    string BucketId,
    string BucketDirectoryPath,
    string? EngineName,
    int? EngineVersionMajor,
    int? EngineVersionMinor,
    int? VendorId,
    bool? DescriptorBuffer,
    bool? DescriptorHeap,
    bool? BufferDeviceAddress,
    IReadOnlyList<string> PipelineArchives,
    IReadOnlyList<string> PipelineArchiveShards,
    IReadOnlyList<string> ApplicationArchives,
    IReadOnlyList<string> ReplayWhitelists,
    IReadOnlyList<string> ReplayCaches,
    IReadOnlyList<string> OtherArchives,
    IReadOnlyList<string> Warnings)
{
    public SteamFossilizeReplayPlanState State =>
        PipelineArchives.Count == 0
            ? SteamFossilizeReplayPlanState.MissingPipelineArchive
            : PipelineArchives.Count > 1
                ? SteamFossilizeReplayPlanState.AmbiguousPipelineArchive
                : SteamFossilizeReplayPlanState.CandidateForInputValidation;

    /// <summary>
    /// A candidate for further validation is not permission to execute a replay.
    /// Steam command-line input mapping and GPU/driver compatibility remain unvalidated.
    /// </summary>
    public bool IsExecutionReady => false;
}

/// <summary>
/// Archives found directly under a library's fozpipelinesv6 directory.
/// They remain unassigned to any engine bucket.
/// </summary>
public sealed record SteamFossilizeUnbucketedArchive(
    string LibraryPath,
    SteamFossilizeArchiveInfo Archive);

/// <summary>
/// A read-only plan derived solely from a SteamFossilizeInventory snapshot.
/// It performs no filesystem writes and launches no processes.
/// </summary>
public sealed record SteamFossilizeReplayPlan(
    string AppId,
    bool Eligible,
    string EligibilityNote,
    IReadOnlyList<string> ReplayExecutableCandidates,
    IReadOnlyList<SteamFossilizeReplayBucketPlan> Buckets,
    IReadOnlyList<SteamFossilizeUnbucketedArchive> UnbucketedArchives,
    IReadOnlyList<string> Warnings)
{
    /// <summary>
    /// Execution is deliberately disabled in this planning stage.
    /// </summary>
    public bool IsExecutionEnabled => false;
}

/// <summary>
/// Converts the existing read-only Steam inventory into bucket-preserving replay plans.
/// Does not select a replay executable, construct command-line arguments, or execute replay.
/// </summary>
public sealed class SteamFossilizeReplayPlanner
{
    public SteamFossilizeReplayPlan BuildPlan(SteamFossilizeInventory inventory)
    {
        ArgumentNullException.ThrowIfNull(inventory);

        var bucketPlans = new List<SteamFossilizeReplayBucketPlan>();
        var unbucketedArchives = new List<SteamFossilizeUnbucketedArchive>();
        var warnings = new List<string>(inventory.Warnings);

        if (!inventory.Eligible)
        {
            warnings.Add($"Replay planning unavailable: {inventory.EligibilityNote}");
            return new SteamFossilizeReplayPlan(
                inventory.AppId,
                false,
                inventory.EligibilityNote,
                inventory.ReplayExecutables.ToArray(),
                bucketPlans,
                unbucketedArchives,
                warnings.Distinct(StringComparer.Ordinal).ToArray());
        }

        if (inventory.ReplayExecutables.Count == 0)
            warnings.Add("No Steam replay executable candidate was discovered; execution cannot be considered.");

        foreach (var library in inventory.Libraries)
        {
            foreach (var archive in library.RootArchives)
                unbucketedArchives.Add(new SteamFossilizeUnbucketedArchive(library.LibraryPath, archive));

            foreach (var bucket in library.Buckets)
            {
                string[] pipelineArchives = PathsOf(bucket, SteamFossilizeArchiveKind.PipelineArchive);
                string[] pipelineShards = PathsOf(bucket, SteamFossilizeArchiveKind.PipelineArchiveShard);
                string[] applicationArchives = PathsOf(bucket, SteamFossilizeArchiveKind.ApplicationArchive);
                string[] replayWhitelists = PathsOf(bucket, SteamFossilizeArchiveKind.ReplayWhitelist);
                string[] replayCaches = PathsOf(bucket, SteamFossilizeArchiveKind.ReplayCache);
                string[] otherArchives = bucket.Archives
                    .Where(archive => archive.Kind is SteamFossilizeArchiveKind.Other
                        or SteamFossilizeArchiveKind.Unknown)
                    .Select(archive => archive.Path)
                    .OrderBy(path => path, StringComparer.Ordinal)
                    .ToArray();

                var bucketWarnings = new List<string>();

                if (pipelineArchives.Length == 0)
                {
                    bucketWarnings.Add(
                        $"Bucket '{bucket.BucketId}' in '{library.LibraryPath}' has no base pipeline archive.");
                }
                else if (pipelineArchives.Length > 1)
                {
                    bucketWarnings.Add(
                        $"Bucket '{bucket.BucketId}' in '{library.LibraryPath}' has multiple base pipeline archives; input selection is ambiguous.");
                }

                if (otherArchives.Length > 0)
                {
                    bucketWarnings.Add(
                        $"Bucket '{bucket.BucketId}' contains {otherArchives.Length} unclassified archive(s); they were not assigned an input role.");
                }

                bucketPlans.Add(new SteamFossilizeReplayBucketPlan(
                    library.LibraryPath,
                    bucket.BucketId,
                    bucket.DirectoryPath,
                    bucket.EngineName,
                    bucket.EngineVersionMajor,
                    bucket.EngineVersionMinor,
                    bucket.VendorId,
                    bucket.DescriptorBuffer,
                    bucket.DescriptorHeap,
                    bucket.BufferDeviceAddress,
                    pipelineArchives,
                    pipelineShards,
                    applicationArchives,
                    replayWhitelists,
                    replayCaches,
                    otherArchives,
                    bucketWarnings));
            }
        }

        // Steam has two shadercache layouts under fozpipelinesv6/:
        //   A. Bucketed (Insurgency, VKD3D, DXVK): one subdirectory per
        //      engine bucket, each holding steam_pipeline_cache.foz plus
        //      shards. Those buckets were already added above.
        //   B. Flat-root (War Thunder, some native-Vulkan Steam games):
        //      steam_pipeline_cache.foz and steamapp_pipeline_cache.foz
        //      sit directly in fozpipelinesv6/ with no per-engine
        //      subdirectory. The discovery service correctly classifies
        //      them, but they land in RootArchives and were never
        //      surfaced as a bucket, so the backend saw
        //      plan.Buckets.Count == 0 and fell through to Backend A.
        //      The synthetic bucket below fixes that without bypassing
        //      any downstream preflight: the backend still requires
        //      exactly one base pipeline archive, no duplicate bucket IDs,
        //      and a passing validator.
        foreach (var library in inventory.Libraries)
        {
            var synthetic = TryBuildFlatRootBucket(library);
            if (synthetic == null)
                continue;

            // Only synthesize when there are root .foz files to claim.
            // If RootArchives is empty (the normal bucketed case), this
            // loop is a no-op and bucketed plans are untouched.
            bucketPlans.Add(synthetic);

            // Remove the archives we claimed from UnbucketedArchives so
            // the backend's "hasUnusableBucketData" check does not see
            // them as structurally ambiguous alongside the synthetic
            // bucket. A root archive that was not claimed (an
            // unclassified 'Other' file, for example) stays unbucketed
            // and will be flagged by the backend as before.
            var claimed = new HashSet<string>(
                synthetic.PipelineArchives
                    .Concat(synthetic.PipelineArchiveShards)
                    .Concat(synthetic.ApplicationArchives)
                    .Concat(synthetic.ReplayWhitelists)
                    .Concat(synthetic.ReplayCaches),
                StringComparer.Ordinal);
            for (int i = unbucketedArchives.Count - 1; i >= 0; i--)
            {
                if (string.Equals(unbucketedArchives[i].LibraryPath, library.LibraryPath, StringComparison.Ordinal)
                    && claimed.Contains(unbucketedArchives[i].Archive.Path))
                {
                    unbucketedArchives.RemoveAt(i);
                }
            }
        }

        return new SteamFossilizeReplayPlan(
            inventory.AppId,
            true,
            inventory.EligibilityNote,
            inventory.ReplayExecutables.ToArray(),
            bucketPlans,
            unbucketedArchives,
            warnings.Distinct(StringComparer.Ordinal).ToArray());
    }

    private static string[] PathsOf(
        SteamFossilizeBucketInfo bucket,
        SteamFossilizeArchiveKind kind) =>
        bucket.Archives
            .Where(archive => archive.Kind == kind)
            .Select(archive => archive.Path)
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();

    /// <summary>
    /// Builds a synthetic bucket from a flat-root fozpipelinesv6/ directory.
    /// Returns null unless the layout is exactly the single-base-archive
    /// shape: exactly one PipelineArchive, plus zero or more shards, plus
    /// optional ApplicationArchive / ReplayWhitelist / ReplayCache files.
    /// Multiple PipelineArchives at the root stay unbucketed (ambiguous by
    /// construction: no way to know which base pairs with which shards).
    /// Zero PipelineArchives also return null (bucketed libraries
    /// normally have no root archives at all).
    ///
    /// The synthetic bucket is a first-class SteamFossilizeReplayBucketPlan:
    /// the backend's existing preflight validates it exactly like a real
    /// bucket. The bucket ID is derived from the canonical library path so
    /// it is deterministic and cannot collide with Steam's hex bucket IDs.
    /// </summary>
    private static SteamFossilizeReplayBucketPlan? TryBuildFlatRootBucket(SteamFossilizeLibraryCacheInfo library)
    {
        if (library.RootArchives.Count == 0)
            return null;

        string[] pipelineArchives = library.RootArchives
            .Where(a => a.Kind == SteamFossilizeArchiveKind.PipelineArchive)
            .Select(a => a.Path)
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToArray();
        if (pipelineArchives.Length != 1)
            return null;

        string[] pipelineShards = library.RootArchives
            .Where(a => a.Kind == SteamFossilizeArchiveKind.PipelineArchiveShard)
            .Select(a => a.Path)
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToArray();
        string[] applicationArchives = library.RootArchives
            .Where(a => a.Kind == SteamFossilizeArchiveKind.ApplicationArchive)
            .Select(a => a.Path)
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToArray();
        string[] replayWhitelists = library.RootArchives
            .Where(a => a.Kind == SteamFossilizeArchiveKind.ReplayWhitelist)
            .Select(a => a.Path)
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToArray();
        string[] replayCaches = library.RootArchives
            .Where(a => a.Kind == SteamFossilizeArchiveKind.ReplayCache)
            .Select(a => a.Path)
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToArray();
        string[] otherArchives = library.RootArchives
            .Where(a => a.Kind is SteamFossilizeArchiveKind.Other or SteamFossilizeArchiveKind.Unknown)
            .Select(a => a.Path)
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToArray();

        string bucketId = CreateFlatRootBucketId(library.LibraryPath);

        var bucketWarnings = new List<string>
        {
            "Synthetic bucket from a flat fozpipelinesv6/ layout (no per-engine subdirectory). " +
            "Steam wrote the base pipeline archive directly at the root; this is the shape used by " +
            "some native-Vulkan Steam games."
        };
        if (otherArchives.Length > 0)
        {
            bucketWarnings.Add(
                $"Synthetic bucket contains {otherArchives.Length} unclassified root archive(s); " +
                "they were not assigned an input role.");
        }

        // Metadata for a flat-root bucket is whatever Steam recorded in the
        // base pipeline archive itself; the discovery service cannot read
        // it here (bucket.json is a subdirectory concept). The replay
        // executor does not consult engine/vendor hints for its positional
        // database ordering, so nulls are safe. Downstream preflight
        // re-derives everything it needs from the archive files.
        return new SteamFossilizeReplayBucketPlan(
            library.LibraryPath,
            bucketId,
            library.PipelineCachePath,
            EngineName: null,
            EngineVersionMajor: null,
            EngineVersionMinor: null,
            VendorId: null,
            DescriptorBuffer: null,
            DescriptorHeap: null,
            BufferDeviceAddress: null,
            PipelineArchives: pipelineArchives,
            PipelineArchiveShards: pipelineShards,
            ApplicationArchives: applicationArchives,
            ReplayWhitelists: replayWhitelists,
            ReplayCaches: replayCaches,
            OtherArchives: otherArchives,
            Warnings: bucketWarnings);
    }

    /// <summary>
    /// Deterministic FNV-1a hash suffix for a library path.
    /// The x8 format specifies a minimum width, not a fixed maximum length.
    /// </summary>
    internal static string CreateFlatRootBucketId(string libraryPath) =>
        "flat-root-" + ShortHash(libraryPath);

    private static string ShortHash(string value)
    {
        unchecked
        {
            ulong hash = 14695981039346656037UL;
            foreach (char c in value)
            {
                hash ^= (byte)c;
                hash *= 1099511628211UL;
            }
            return hash.ToString("x8");
        }
    }
}
