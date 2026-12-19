using System.Buffers.Binary;
using SCSKiller.Core;
using SCSKiller.Core.Planning;

namespace SCSKiller.Linux.Core.Planning;

/// <summary>
/// Multiplies the plan's pipeline count by generating state variants of every graphics
/// stream-template that has a pixel shader. RADV keys its PS pipeline cache on the
/// blend state, so a game with N PS pipelines × M blend modes needs N×M distinct
/// compiled shaders. Expanding at Deep Bake time pre-compiles those variants ahead of
/// launch, trading ~4× compile time and disk for eliminating runtime blend-state
/// recompiles.
///
/// Record types handled:
///   'S'  — expanded: original + 3 blend variants (AlphaBlend, Additive, Premultiplied)
///   'P'  — duplicated: one per matching 'S' variant, so each pipeline gets the
///          original's specific rs/stages/layout with each variant's blend
///   'G'  — unchanged: recorded pipelines replay exactly as recorded (their state is
///          already what the game used, not a guess)
///   'C'  — unchanged: compute has no meaningful blend axis
///   'B'  — unchanged: shader bytes are shared across all variants
///   'N' / 'W' / 'R' / 'A' — unchanged
///
/// Result on a 29,245-pipeline game: ~117,000 pipelines, ~24 MB driver cache,
/// ~20 min compile instead of 5.
/// </summary>
public static class DeepBakeExpander
{
    public record Result(int OriginalRecords, int ExpandedRecords, int AddedRecords, double Multiplier);

    public static Result Expand(
        string recDbPath,
        string genDbPath,
        Action<string>? log = null,
        CancellationToken ct = default,
        IReadOnlySet<string>? exactTemplateKeys = null,
        string deepBakeLevel = "balanced")
    {
        log ??= _ => { };

        var records = new List<PsoDb.Rec>();
        if (File.Exists(recDbPath)) records.AddRange(PsoDb.Read(recDbPath));
        if (File.Exists(genDbPath)) records.AddRange(PsoDb.Read(genDbPath));

        int original = records.Count;
        if (original == 0)
        {
            log("[deep-bake] no records to expand");
            return new(0, 0, 0, 1.0);
        }

        // Diagnostic: tag breakdown of the input, so the log shows exactly
        // what the expander was given. Zero behaviour change.
        try
        {
            var counts = records.GroupBy(r => r.Tag).OrderBy(g => g.Key)
                .Select(g => $"{g.Key}={g.Count()}");
            log($"[deep-bake] input tags: {string.Join(' ', counts)}");
            log($"[deep-bake] input sources: recDb={(File.Exists(recDbPath) ? new FileInfo(recDbPath).Length + "B" : "absent")}, genDb={(File.Exists(genDbPath) ? new FileInfo(genDbPath).Length + "B" : "absent")}");
        }
        catch { }

        var templateVariants = new Dictionary<string, List<PsoDb.Rec>>(StringComparer.Ordinal);
        var output = new List<PsoDb.Rec>(original * 4);
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void AddUnique(PsoDb.Rec r)
        {
            if (seen.Add(r.Key)) output.Add(r);
        }

        // ── Pass 1: blobs (unchanged, shared across all variants) ──
        foreach (var r in records.Where(r => r.Tag == 'B'))
            AddUnique(r);

        // ── Pass 2: expand 'S' templates with PS blend variants ──
        int expandedTemplates = 0;
        int skippedRecordedTemplates = 0;
        foreach (var r in records.Where(r => r.Tag == 'S'))
        {
            if (templateVariants.ContainsKey(r.Key)) continue;
            ct.ThrowIfCancellationRequested();

            // The recording's 'G'/'C'/'S' records are pipelines the game actually created.
            // Their PsoDb.Parse(rec).Tuple = (Rs | stage-hashes) identifies the exact shader
            // shape the game used. If this 'S' template's tuple is in that set, the recorded
            // pipeline already carries the game's real blend state — multiplying the template
            // by guessed blends only adds wasted compiles.
            if (exactTemplateKeys != null)
            {
                try
                {
                    var pso = PsoDb.Parse(r);
                    if (exactTemplateKeys.Contains(pso.Tuple))
                    {
                        templateVariants[r.Key] = new List<PsoDb.Rec>(1) { r };
                        AddUnique(r);
                        skippedRecordedTemplates++;
                        continue;
                    }
                }
                catch { /* a record that won't parse: fall through to normal expansion */ }
            }

            var variants = TryExpandStreamTemplate(r, log, deepBakeLevel);
            templateVariants[r.Key] = variants;
            foreach (var v in variants) AddUnique(v);
            if (variants.Count > 1) expandedTemplates++;
        }

        // ── Pass 3: keep G/C/N/W/R/A and D3D11 '1'/'2' unchanged ──
        // '1' (D3D11 shader item) and '2' (D3D11 tessellation pair) are
        // self-contained: each names a 'B' blob to create once. Deep Bake's
        // blend variants don't apply to D3D11 (driver caches per shader
        // bytecode, not per pipeline state), so pass them through unchanged.
        int d3d11ItemsPassedThrough = 0;
        foreach (var r in records.Where(r => r.Tag is 'G' or 'C' or 'N' or 'W' or 'R' or 'A' or '1' or '2'))
        {
            if (r.Tag is '1' or '2') d3d11ItemsPassedThrough++;
            AddUnique(r);
        }

        // ── Pass 4: duplicate 'P' items for each template variant ──
        int expandedPlans = 0;
        int planVariantsEmitted = 0;
        foreach (var r in records.Where(r => r.Tag == 'P'))
        {
            if (r.Payload.Length < 20) { AddUnique(r); continue; }

            string templateKey = PsoDb.Hex(r.Payload.AsSpan(0, 20));
            if (!templateVariants.TryGetValue(templateKey, out var variants) || variants.Count <= 1)
            {
                AddUnique(r);
                continue;
            }

            foreach (var v in variants)
            {
                if (v.Key == templateKey)
                {
                    AddUnique(r);   // original points at original template
                }
                else
                {
                    var payload = (byte[])r.Payload.Clone();
                    Convert.FromHexString(v.Key).CopyTo(payload, 0);
                    AddUnique(new PsoDb.Rec('P', payload));
                    planVariantsEmitted++;
                }
            }
            expandedPlans++;
        }

        // ── Pass 5: write back (blobs first, then everything else) ──
        string tmp = recDbPath + ".deepbake.tmp";
        try
        {
            using (var fs = File.Create(tmp))
            using (var bs = new BufferedStream(fs, 1 << 20))
            {
                foreach (var r in output)
                    PsoDb.Write(bs, r.Tag, r.Payload);
            }
            File.Move(tmp, recDbPath, overwrite: true);
            if (File.Exists(genDbPath)) File.Delete(genDbPath);
        }
        finally
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
        }

        int expanded = output.Count;
        double mult = (double)expanded / original;

        log($"[deep-bake] {original} → {expanded} records ({mult:F2}×)");
        log($"[deep-bake] {expandedTemplates} 'S' templates expanded");
        if (skippedRecordedTemplates > 0)
            log($"[deep-bake] {skippedRecordedTemplates} 'S' templates skipped (game already used this exact shader shape)");
        log($"[deep-bake] {expandedPlans} 'P' items duplicated ({planVariantsEmitted} new variant records)");
        if (d3d11ItemsPassedThrough > 0)
            log($"[deep-bake] {d3d11ItemsPassedThrough} D3D11 items ('1'/'2') passed through unchanged");
        if (expandedTemplates == 0 && planVariantsEmitted == 0)
        {
            if (d3d11ItemsPassedThrough > 0)
                log("[deep-bake] this is a D3D11 plan — Deep Bake has nothing to expand (D3D11 shaders are cached per-bytecode; blend variants don't apply)");
            else
                log("[deep-bake] no expansion occurred (no expandable 'S' templates in the plan)");
        }
        else
        {
            log($"[deep-bake] this compile will take ~{mult:F1}× longer and use ~{mult:F1}× more disk");
        }

        return new(original, expanded, expanded - original, mult);
    }

    private static List<PsoDb.Rec> TryExpandStreamTemplate(PsoDb.Rec s, Action<string> log, string deepBakeLevel)
    {
        PsoDb.PsoState? state;
        try
        {
            state = PsoDb.ParseState(s);
        }
        catch (Exception ex)
        {
            log($"[deep-bake] skip {s.Key[..8]}…: parse failed ({ex.Message})");
            return new() { s };
        }

        if (state == null)
        {
            return new() { s };
        }

        // Only expand graphics pipelines with a pixel shader — blend is a PS/OM concern.
        if (!state.Stages.ContainsKey((int)Stage.Pixel))
        {
            return new() { s };
        }

        // Need at least one render target or depth attachment to make a valid pipeline.
        if (state.RtFormats.Length == 0 && state.Dsv == 0)
        {
            return new() { s };
        }

        var result = new List<PsoDb.Rec>(4) { s };
        var keys = new HashSet<string>(StringComparer.Ordinal) { s.Key };

        void AddVariant(uint srcColor, uint dstColor, uint srcAlpha, uint dstAlpha, string label)
        {
            try
            {
                var blend = BuildBlendDesc(srcColor, dstColor, srcAlpha, dstAlpha);
                var payload = PsoDb.Stream(
                    state.Rs,
                    state.Stages,
                    state.Layout,
                    state.Topology,
                    state.RtFormats,
                    state.Dsv,
                    blend: blend);
                var rec = new PsoDb.Rec('S', payload);
                if (keys.Add(rec.Key))
                {
                    result.Add(rec);
                }
            }
            catch (Exception ex)
            {
                log($"[deep-bake] {label} variant for {s.Key[..8]}… failed: {ex.Message}");
            }
        }

        // D3D12_BLEND values: ZERO=1, ONE=2, SRC_ALPHA=5, INV_SRC_ALPHA=6
        // D3D12_BLEND_OP: ADD=1
        //
        // Level heuristic (AppSettings.DeepBakeLevel): single-RT PS templates
        // overwhelmingly use Opaque or AlphaBlend in real games. Multi-RT
        // templates (deferred GBuffer) can use independent blend per target,
        // where Additive / Premultiplied become worth guessing.
        bool singleRt = state.RtFormats.Length <= 1;
        bool emitAlpha = deepBakeLevel != "fast";
        bool emitMore = deepBakeLevel == "deep" || (deepBakeLevel != "fast" && !singleRt);

        if (emitAlpha)
            AddVariant(srcColor: 5, dstColor: 6, srcAlpha: 2, dstAlpha: 6, "AlphaBlend");
        if (emitMore)
        {
            AddVariant(srcColor: 5, dstColor: 2, srcAlpha: 2, dstAlpha: 2, "Additive");
            AddVariant(srcColor: 2, dstColor: 6, srcAlpha: 2, dstAlpha: 6, "Premultiplied");
        }

        return result;
    }

    private static byte[] BuildBlendDesc(uint srcColor, uint dstColor, uint srcAlpha, uint dstAlpha)
    {
        // Canonical D3D12_BLEND_DESC: 8-byte header + 8 × D3D12_RENDER_TARGET_BLEND_DESC (40 bytes each) = 328
        var bytes = new byte[PsoDb.BlendDescSize];

        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0, 4), 0); // AlphaToCoverageEnable = FALSE
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4, 4), 0); // IndependentBlendEnable = FALSE

        for (int rt = 0; rt < 8; rt++)
        {
            int o = 8 + rt * 40;
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(o +  0, 4), 1);         // BlendEnable = TRUE
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(o +  4, 4), 0);         // LogicOpEnable = FALSE
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(o +  8, 4), srcColor);  // SrcBlend
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(o + 12, 4), dstColor);  // DestBlend
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(o + 16, 4), 1);         // BlendOp = ADD
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(o + 20, 4), srcAlpha);  // SrcBlendAlpha
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(o + 24, 4), dstAlpha);  // DestBlendAlpha
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(o + 28, 4), 1);         // BlendOpAlpha = ADD
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(o + 32, 4), 4);         // LogicOp = NOOP
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(o + 36, 4), 0xF);       // RenderTargetWriteMask = ALL
        }

        return bytes;
    }
}
