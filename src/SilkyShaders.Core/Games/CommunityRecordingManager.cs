using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SCSKiller.Core.App;
using SCSKiller.Core.Planning;
using SCSKiller.Linux.Core.Drivers;
using SCSKiller.Linux.Core.Models;

namespace SCSKiller.Linux.Core.Games;

/// <summary>Manifest inside a .silkyshaders community bundle (legacy .shaderless also
/// accepted). Format is fixed; unknown fields rejected at import
/// (UnmappedMemberHandling.Disallow).</summary>
public record CommunityManifest(
    string Format,
    string GameRawId,
    string GameName,
    string GameSource,
    string Engine,
    string DriverVendor,
    string DriverName,
    string DriverVersion,
    int PipelineCount,
    string RecordingDbSha512,
    string ExportedAtUtc,
    string? Contributor = null,
    string? Notes = null);

public record ValidationResult(
    bool Ok,
    string? Error,
    CommunityManifest? Manifest,
    string? BundleSha512,
    long RecordingDbBytes,
    int RecordCount,
    int ExecutableCount,
    string? MatchedGameId,
    string? MatchedGameName,
    IReadOnlyList<string> Warnings);

public record ImportResult(
    bool Ok,
    string? Error,
    int AddedCount,
    int RecordCountInBundle,
    string? ExtractedDbPath);

/// <summary>Community recording bundles: export the current game's recording.db as a
/// shareable .silkyshaders zip (manifest.json + recording.db + .sha512 sidecar;
/// legacy .shaderless bundles also accepted on import);
/// import one back into the same game's recording.db via Recordings.Merge.
///
/// Security model (Phase 1, public bundles):
///   - SHA-512 inner hash (manifest.recordingDbSha512) verifies recording.db integrity
///   - SHA-512 outer sidecar (&lt;bundle&gt;.sha512) verifies the whole zip
///   - Strict JSON schema (unknown fields rejected)
///   - Zip-bomb caps: whole bundle 500 MB, inner db 300 MB, ratio 200x, entry count 6
///   - Path traversal / symlink entries rejected
///   - Record-count cap 2M, per-record payload cap 50 MB, tag whitelist
///   - Running-game rejection (no recording.db write contention)
///   - Audit log at games/&lt;id&gt;/community-history.log
///
/// NO encryption in Phase 1: bundles are public by design. Encryption detects
/// modification, SHA-512 does that better. Confidentiality (private 1:1 sharing)
/// is a Phase 2 concern (AES-256-GCM + scrypt KDF).</summary>
public static class CommunityRecordingManager
{
    public const string FormatV1 = "shaderless-community-v1";

    public const long MaxBundleBytes      = 500_000_000;
    public const long MaxRecordDbBytes    = 300_000_000;
    public const int  MaxEntryCount       = 6;
    public const int  MaxCompressionRatio = 200;
    public const int  MaxRecordCount      = 2_000_000;
    public const long MaxPerRecordBytes   = 50_000_000;

    // Tags permitted in a shared recording.db (proxy recorder + merger outputs).
    // Excludes plan-only Y/H: the recorder never emits those, only the planner does.
    private static readonly HashSet<char> AllowedTags = new()
    { 'B', 'G', 'C', 'S', 'P', '1', '2', 'R', 'A', 'N', 'W', 'L' };

    // Tags that represent an item a warm operation would create (matches
    // RecorderManager.CountExecutableItems semantics).
    private static readonly HashSet<char> ExecutableTags = new()
    { 'G', 'C', 'S', 'P', '1', '2', 'R', 'A' };

    private static readonly JsonSerializerOptions ManifestWriteOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    private static readonly JsonSerializerOptions ManifestStrictOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static string ExportRoot => Path.Combine(SCSKiller.Linux.Core.AppPaths.DataDir, "community", "exports");
    public static string ImportRoot => Path.Combine(SCSKiller.Linux.Core.AppPaths.DataDir, "community", "imports");

    // ─────────────────────────────────────────────────────────────────
    // EXPORT
    // ─────────────────────────────────────────────────────────────────

    public static (string BundlePath, string SidecarPath) Export(
        GameInfo game,
        DriverInfo? driver,
        string? contributor,
        string? notes,
        CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(game.RawId))
            throw new InvalidOperationException($"{game.Name}: missing RawId, cannot build a game-matched bundle");

        string recDb = RecorderManager.RecordingPath(game.Id);
        if (!File.Exists(recDb) || new FileInfo(recDb).Length == 0)
            throw new InvalidOperationException($"{game.Name}: no recording.db found (record a session first)");

        var (recCount, execCount) = ValidateRecordingDbStructural(recDb, ct);
        if (execCount == 0)
            throw new InvalidOperationException($"{game.Name}: recording.db has no executable pipelines to share");

        ct.ThrowIfCancellationRequested();
        string innerHash = Sha512HexFile(recDb);
        long recBytes = new FileInfo(recDb).Length;

        string safeContributor = SanitizeIdentifier(contributor, "anonymous");
        string safeName = SanitizeIdentifier(game.Name, "game");
        string safeGameId = SanitizeIdentifier(game.Id, "game");

        var manifest = new CommunityManifest(
            Format: FormatV1,
            GameRawId: game.RawId ?? "",
            GameName: game.Name ?? "",
            GameSource: game.Source.ToString(),
            Engine: game.Engine.ToString(),
            DriverVendor: driver?.Vendor.ToString() ?? "Unknown",
            DriverName: driver?.DriverName ?? "Unknown",
            DriverVersion: driver?.DriverVersion ?? "Unknown",
            PipelineCount: execCount,
            RecordingDbSha512: innerHash,
            ExportedAtUtc: DateTime.UtcNow.ToString("o"),
            Contributor: string.IsNullOrWhiteSpace(contributor) ? null : safeContributor,
            Notes: string.IsNullOrWhiteSpace(notes) ? null : Truncate(notes!.Trim(), 2000));

        string outDir = Path.Combine(ExportRoot, safeGameId);
        Directory.CreateDirectory(outDir);
        string stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        string bundlePath = Path.Combine(outDir, $"{safeName}-{safeContributor}-{stamp}.silkyshaders");
        string sidecarPath = bundlePath + ".sha512";

        string tmpZip = bundlePath + ".tmp." + Guid.NewGuid().ToString("N");
        try
        {
            using (var fs = new FileStream(tmpZip, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                var manEntry = zip.CreateEntry("manifest.json", CompressionLevel.Optimal);
                using (var es = manEntry.Open())
                {
                    byte[] manBytes = JsonSerializer.SerializeToUtf8Bytes(manifest, ManifestWriteOpts);
                    es.Write(manBytes, 0, manBytes.Length);
                }
                var dbEntry = zip.CreateEntry("recording.db", CompressionLevel.NoCompression);
                using (var dbs = dbEntry.Open())
                using (var src = File.OpenRead(recDb))
                    src.CopyTo(dbs);
            }

            ct.ThrowIfCancellationRequested();
            string outerHash = Sha512HexFile(tmpZip);
            File.WriteAllText(sidecarPath + ".tmp", outerHash);

            File.Move(tmpZip, bundlePath, overwrite: true);
            File.Move(sidecarPath + ".tmp", sidecarPath, overwrite: true);
        }
        finally
        {
            try { if (File.Exists(tmpZip)) File.Delete(tmpZip); } catch { }
            try { if (File.Exists(sidecarPath + ".tmp")) File.Delete(sidecarPath + ".tmp"); } catch { }
        }

        AppendAudit(game.Id, $"EXPORT ok bundle={bundlePath} hash={Sha512HexFile(bundlePath)} records={recCount} executable={execCount}");
        return (bundlePath, sidecarPath);
    }

    // ─────────────────────────────────────────────────────────────────
    // INSPECT (read-only validation, no side effects)
    // ─────────────────────────────────────────────────────────────────

    public static ValidationResult Inspect(string bundlePath, IReadOnlyList<GameInfo> games, CancellationToken ct = default)
    {
        var warnings = new List<string>();
        if (string.IsNullOrWhiteSpace(bundlePath) || !File.Exists(bundlePath))
            return Fail("bundle not found: " + bundlePath, warnings);

        long size;
        try { size = new FileInfo(bundlePath).Length; }
        catch (Exception ex) { return Fail($"stat failed: {ex.Message}", warnings); }
        if (size > MaxBundleBytes)
            return Fail($"bundle too large: {size:N0} B > {MaxBundleBytes:N0} B", warnings);

        string sidecar = bundlePath + ".sha512";
        string? bundleHash = null;
        if (File.Exists(sidecar))
        {
            try
            {
                bundleHash = Sha512HexFile(bundlePath);
                string expected = File.ReadAllText(sidecar).Trim().ToLowerInvariant();
                if (!string.Equals(bundleHash, expected, StringComparison.OrdinalIgnoreCase))
                    return Fail("outer SHA-512 sidecar mismatch — bundle modified since it was shared", warnings);
            }
            catch (Exception ex) { return Fail($"sidecar check failed: {ex.Message}", warnings); }
        }
        else warnings.Add("no .sha512 sidecar — only inner integrity (recording.db) is verified");

        ct.ThrowIfCancellationRequested();

        using var fs = new FileStream(bundlePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Read);

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        ZipArchiveEntry? manifestEntry = null;
        ZipArchiveEntry? dbEntry = null;
        int entryCount = 0;
        foreach (var e in zip.Entries)
        {
            entryCount++;
            if (entryCount > MaxEntryCount) return Fail($"too many zip entries ({entryCount} > {MaxEntryCount})", warnings);

            string name = e.FullName ?? "";
            if (string.IsNullOrEmpty(name)) return Fail("empty zip entry name", warnings);
            if (name.Contains("..") || name.StartsWith("/") || name.StartsWith("\\") || name.Contains('\\'))
                return Fail($"unsafe entry path: {name}", warnings);
            if (!seen.Add(name)) return Fail($"duplicate zip entry: {name}", warnings);

            int mode = (e.ExternalAttributes >> 16) & 0xFFFF;
            if ((mode & 0xF000) == 0xA000) return Fail($"symlink entry rejected: {name}", warnings);
            if (e.CompressedLength > 0 && e.Length / Math.Max(1L, e.CompressedLength) > MaxCompressionRatio)
                return Fail($"compression ratio {e.Length / Math.Max(1L, e.CompressedLength)}x exceeds {MaxCompressionRatio}x for {name}", warnings);
            if (e.Length > MaxRecordDbBytes)
                return Fail($"entry {name} size {e.Length:N0} > cap {MaxRecordDbBytes:N0}", warnings);

            if (name.Equals("manifest.json", StringComparison.Ordinal)) manifestEntry = e;
            else if (name.Equals("recording.db", StringComparison.Ordinal)) dbEntry = e;
            else return Fail($"unexpected entry: {name} (only manifest.json and recording.db allowed)", warnings);
        }

        if (manifestEntry == null) return Fail("missing manifest.json", warnings);
        if (dbEntry == null) return Fail("missing recording.db", warnings);

        CommunityManifest? manifest;
        try
        {
            using var ms = manifestEntry.Open();
            byte[] manBytes;
            using (var buf = new MemoryStream())
            {
                ms.CopyTo(buf);
                manBytes = buf.ToArray();
            }
            if (manBytes.Length > 1_000_000) return Fail("manifest >1 MB rejected", warnings);
            manifest = JsonSerializer.Deserialize<CommunityManifest>(manBytes, ManifestStrictOpts);
        }
        catch (Exception ex) { return Fail($"manifest parse failed: {ex.Message}", warnings); }

        if (manifest == null) return Fail("manifest is null", warnings);
        if (!string.Equals(manifest.Format, FormatV1, StringComparison.Ordinal))
            return Fail($"unsupported format: {manifest.Format} (expected {FormatV1})", warnings);
        if (string.IsNullOrEmpty(manifest.RecordingDbSha512) || manifest.RecordingDbSha512.Length != 128)
            return Fail("manifest.recordingDbSha512 missing or wrong length", warnings);
        if (string.IsNullOrEmpty(manifest.GameRawId))
            return Fail("manifest.gameRawId empty", warnings);

        ct.ThrowIfCancellationRequested();

        string tmpExtract = Path.Combine(Path.GetTempPath(), "silky-inspect-" + Guid.NewGuid().ToString("N"));
        string tmpDb = Path.Combine(tmpExtract, "recording.db");
        try
        {
            Directory.CreateDirectory(tmpExtract);
            using (var es = dbEntry.Open())
            using (var os = new FileStream(tmpDb, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                es.CopyTo(os);

            if (!File.Exists(tmpDb) || new FileInfo(tmpDb).Length == 0)
                return Fail("extracted recording.db is empty", warnings);
            if (new FileInfo(tmpDb).Length > MaxRecordDbBytes)
                return Fail($"recording.db > {MaxRecordDbBytes:N0} B", warnings);

            ct.ThrowIfCancellationRequested();
            string actualDbHash = Sha512HexFile(tmpDb);
            if (!string.Equals(actualDbHash, manifest.RecordingDbSha512.Trim().ToLowerInvariant(), StringComparison.OrdinalIgnoreCase))
                return Fail("inner SHA-512 mismatch — recording.db was modified", warnings);

            var (recCount, execCount) = ValidateRecordingDbStructural(tmpDb, ct);
            if (execCount == 0)
                return Fail("recording.db contains no executable pipelines", warnings);

            GameInfo? matched = null;
            string manifestRaw = ProtonRunner.GetRawGameId(manifest.GameRawId);
            foreach (var g in games)
            {
                string raw = ProtonRunner.GetRawGameId(g.RawId ?? "");
                if (string.Equals(raw, manifestRaw, StringComparison.OrdinalIgnoreCase)) { matched = g; break; }
            }
            if (matched == null)
            {
                return new ValidationResult(
                    Ok: false, Error: $"bundle is for game rawId '{manifest.GameRawId}' ({manifest.GameName}), which is not in your library",
                    Manifest: manifest, BundleSha512: bundleHash,
                    RecordingDbBytes: new FileInfo(tmpDb).Length,
                    RecordCount: recCount, ExecutableCount: execCount,
                    MatchedGameId: null, MatchedGameName: manifest.GameName,
                    Warnings: warnings);
            }

            return new ValidationResult(
                Ok: true, Error: null, Manifest: manifest, BundleSha512: bundleHash,
                RecordingDbBytes: new FileInfo(tmpDb).Length,
                RecordCount: recCount, ExecutableCount: execCount,
                MatchedGameId: matched.Id, MatchedGameName: matched.Name,
                Warnings: warnings);
        }
        catch (Exception ex)
        {
            return Fail($"validation failed: {ex.Message}", warnings);
        }
        finally
        {
            try { if (Directory.Exists(tmpExtract)) Directory.Delete(tmpExtract, recursive: true); } catch { }
        }
    }

    // ─────────────────────────────────────────────────────────────────
    // IMPORT (re-validate, extract, hash-verify, merge under lock)
    // ─────────────────────────────────────────────────────────────────

    public static ImportResult Import(
        GameInfo game,
        string bundlePath,
        IReadOnlyList<GameInfo> games,
        bool dryRun,
        CancellationToken ct = default)
    {
        bool running = false;
        try { running = ProtonRunner.IsGameRunning(game); } catch { }
        if (running)
            return new ImportResult(false, $"cannot import while {game.Name} is running", 0, 0, null);

        var v = Inspect(bundlePath, games, ct);
        if (!v.Ok)
            return new ImportResult(false, v.Error, 0, v.RecordCount, null);

        if (!string.Equals(v.MatchedGameId, game.Id, StringComparison.Ordinal))
            return new ImportResult(false,
                $"bundle matches {v.MatchedGameName} ({v.MatchedGameId}), not {game.Name} ({game.Id})",
                0, v.RecordCount, null);

        ct.ThrowIfCancellationRequested();

        Directory.CreateDirectory(ImportRoot);
        string safeGame = SanitizeIdentifier(game.Id, "game");
        string hash8 = (v.BundleSha512 ?? Guid.NewGuid().ToString("N")).Substring(0, 8);
        string extractDir = Path.Combine(ImportRoot, safeGame, hash8);
        string extractedDb = Path.Combine(extractDir, "recording.db");

        if (!File.Exists(extractedDb))
        {
            Directory.CreateDirectory(extractDir);
            using var fs = new FileStream(bundlePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var zip = new ZipArchive(fs, ZipArchiveMode.Read);
            var dbEntry = zip.GetEntry("recording.db")
                ?? throw new InvalidOperationException("recording.db missing after inspection");
            using (var es = dbEntry.Open())
            using (var os = new FileStream(extractedDb, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                es.CopyTo(os);

            if (!string.Equals(Sha512HexFile(extractedDb), v.Manifest!.RecordingDbSha512, StringComparison.OrdinalIgnoreCase))
                return new ImportResult(false, "extraction hash mismatch — file changed during import", 0, v.RecordCount, null);
        }

        if (dryRun)
            return new ImportResult(true, null, 0, v.RecordCount, extractedDb);

        ct.ThrowIfCancellationRequested();

        string userDb = RecorderManager.RecordingPath(game.Id);
        Directory.CreateDirectory(Path.GetDirectoryName(userDb)!);
        int added;
        // Merge writes compact and dedups by record key. Passing null for `shipped`
        // keeps every shader blob from the bundle (safest for cross-version imports).
        using (Recordings.Lock(userDb))
        {
            added = Recordings.Merge(userDb, extractedDb, null).Count;
        }

        AppendAudit(game.Id,
            $"IMPORT ok bundle={bundlePath} hash={v.BundleSha512} records={v.RecordCount} executable={v.ExecutableCount} merged_added={added}");
        try { RecordImport(game.Id, added); } catch { }
        return new ImportResult(true, null, added, v.RecordCount, extractedDb);
    }

    // ─────────────────────────────────────────────────────────────────
    // INTERNAL — structural validation of a recording.db
    // ─────────────────────────────────────────────────────────────────

    private static (int Total, int Executable) ValidateRecordingDbStructural(string path, CancellationToken ct)
    {
        var fi = new FileInfo(path);
        if (!fi.Exists) throw new InvalidDataException("db missing");
        if (fi.Length > MaxRecordDbBytes) throw new InvalidDataException($"db > {MaxRecordDbBytes} bytes");

        int total = 0, exec = 0;
        foreach (var rec in PsoDb.Read(path))
        {
            ct.ThrowIfCancellationRequested();
            total++;
            if (total > MaxRecordCount) throw new InvalidDataException($"more than {MaxRecordCount} records");
            if (!AllowedTags.Contains(rec.Tag)) throw new InvalidDataException($"illegal tag '{rec.Tag}' at record {total}");
            if (rec.Payload.Length > MaxPerRecordBytes) throw new InvalidDataException($"record {total} payload {rec.Payload.Length} > cap");
            if (ExecutableTags.Contains(rec.Tag)) exec++;
        }
        return (total, exec);
    }

    // ─────────────────────────────────────────────────────────────────
    // UTILITIES
    // ─────────────────────────────────────────────────────────────────

    private static ValidationResult Fail(string error, List<string> warnings) =>
        new(false, error, null, null, 0, 0, 0, null, null, warnings);

    private static string Sha512HexFile(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var sha = SHA512.Create();
        return Convert.ToHexStringLower(sha.ComputeHash(fs));
    }

    private static string SanitizeIdentifier(string? input, string fallback)
    {
        if (string.IsNullOrWhiteSpace(input)) return fallback;
        var sb = new StringBuilder(input.Length);
        foreach (var c in input)
        {
            if (char.IsLetterOrDigit(c) || c == '_' || c == '-') sb.Append(c);
            else sb.Append('_');
            if (sb.Length >= 32) break;
        }
        var result = sb.ToString().Trim('_', '-');
        return string.IsNullOrEmpty(result) ? fallback : result;
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];

    public record ImportRecord(string AtUtc, int Added);

    private static readonly JsonSerializerOptions ImportJsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    /// <summary>Append an import event to the per-game log. Returns the new total
    /// (number of import events for this game, across all sessions). Safe on any
    /// failure — silent no-op if the file can't be read or written.</summary>
    public static int RecordImport(string gameId, int added)
    {
        try
        {
            string dir = RecorderManager.GameDir(gameId);
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "community-imports.json");
            var records = new List<ImportRecord>();
            if (File.Exists(path))
            {
                try
                {
                    var json = File.ReadAllText(path);
                    var arr = JsonSerializer.Deserialize<List<ImportRecord>>(json, ImportJsonOpts);
                    if (arr != null) records = arr;
                }
                catch { }
            }
            records.Add(new ImportRecord(DateTime.UtcNow.ToString("o"), added));
            File.WriteAllText(path, JsonSerializer.Serialize(records, ImportJsonOpts));
            return records.Count;
        }
        catch { return 0; }
    }

    /// <summary>Read the per-game import log. Returns (count, lastAtUtc).
    /// (0, null) if no imports yet or file is unreadable.</summary>
    public static (int Count, DateTime? LastAtUtc) ReadImports(string gameId)
    {
        try
        {
            string path = Path.Combine(RecorderManager.GameDir(gameId), "community-imports.json");
            if (!File.Exists(path)) return (0, null);
            var json = File.ReadAllText(path);
            var arr = JsonSerializer.Deserialize<List<ImportRecord>>(json, ImportJsonOpts);
            if (arr == null || arr.Count == 0) return (0, null);
            DateTime? last = null;
            foreach (var r in arr)
                if (DateTime.TryParse(r.AtUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var dt))
                    if (last == null || dt > last.Value) last = dt;
            return (arr.Count, last);
        }
        catch { return (0, null); }
    }

    private static void AppendAudit(string gameId, string line)
    {
        try
        {
            string dir = RecorderManager.GameDir(gameId);
            Directory.CreateDirectory(dir);
            File.AppendAllText(
                Path.Combine(dir, "community-history.log"),
                $"{DateTime.UtcNow:o} {line}\n");
        }
        catch { }
    }
}
