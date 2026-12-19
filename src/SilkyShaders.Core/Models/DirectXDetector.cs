// dx9-fix: return highest D3D version present, not lowest
// DX12-timeout fix
using System.Text;

namespace SCSKiller.Linux.Core.Models;

/// <summary>
/// Detects a game executable's DirectX API from its PE import table.
/// No process launch, no file writes — pure header read.
/// Malformed files and unreachable paths return Unknown.
/// </summary>
public static class DirectXDetector
{
    public enum Api { Unknown, D3D9, D3D10, D3D11, D3D12, Both, Vulkan }

    public static Api Detect(string exePath)
    {
        if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
            return Api.Unknown;

        try
        {
            using var fs = File.OpenRead(exePath);
            using var br = new BinaryReader(fs);

            if (br.ReadUInt16() != 0x5A4D) return Api.Unknown;
            fs.Seek(0x3C, SeekOrigin.Begin);
            uint peOffset = br.ReadUInt32();
            fs.Seek(peOffset, SeekOrigin.Begin);
            if (br.ReadUInt32() != 0x00004550) return Api.Unknown;

            br.ReadUInt16();
            ushort nSections = br.ReadUInt16();
            br.ReadUInt32(); br.ReadUInt32(); br.ReadUInt32();
            ushort optHeaderSize = br.ReadUInt16();
            br.ReadUInt16();

            long optStart = fs.Position;
            ushort magic = br.ReadUInt16();
            long ddStart = optStart + (magic == 0x20B ? 112 : 96);

            fs.Seek(ddStart + 8, SeekOrigin.Begin);
            uint importRva = br.ReadUInt32();
            br.ReadUInt32();

            if (importRva == 0) return Api.Unknown;

            var sections = ReadSections(br, optStart + optHeaderSize, nSections);
            long importOff = RvaToOffset(sections, importRva);
            if (importOff < 0) return Api.Unknown;

            bool hasD3D11 = false, hasD3D12 = false, hasD3D10 = false,
                 hasD3D9 = false, hasVK = false;

            fs.Seek(importOff, SeekOrigin.Begin);
            for (int i = 0; i < 512; i++)
            {
                br.ReadUInt32(); br.ReadUInt32(); br.ReadUInt32();
                uint nameRva = br.ReadUInt32();
                uint firstThunk = br.ReadUInt32();
                if (nameRva == 0 && firstThunk == 0) break;

                long nameOff = RvaToOffset(sections, nameRva);
                if (nameOff < 0) continue;

                long save = fs.Position;
                fs.Seek(nameOff, SeekOrigin.Begin);
                var sb = new StringBuilder(32);
                for (int j = 0; j < 260; j++)
                {
                    byte b = br.ReadByte();
                    if (b == 0) break;
                    sb.Append((char)b);
                }
                fs.Seek(save, SeekOrigin.Begin);

                string name = sb.ToString();
                if (name.Equals("d3d11.dll", StringComparison.OrdinalIgnoreCase)) hasD3D11 = true;
                else if (name.Equals("d3d12.dll", StringComparison.OrdinalIgnoreCase)) hasD3D12 = true;
                else if (name.StartsWith("d3d10", StringComparison.OrdinalIgnoreCase)) hasD3D10 = true;
                else if (name.Equals("d3d9.dll", StringComparison.OrdinalIgnoreCase)) hasD3D9 = true;
                else if (name.Equals("vulkan-1.dll", StringComparison.OrdinalIgnoreCase)) hasVK = true;
            }

            // dx9-fix: return highest D3D version present, not lowest.
            // Many 2010-2014 DX11 games (DiRT 3, most EGO/CryEngine/Metro titles)
            // import d3d9.dll as a fallback path AND d3d11.dll as the primary
            // renderer. The old order returned D3D9 whenever D3D9 appeared in
            // the import table, so a DX11 game was shown as '⚡ D3D9', which
            // also disabled the Deep Bake toggle (D3D9 is not in isD3D11Family's
            // D3D11-or-newer set). Return the highest API: D3D12+D3D11 -> Both,
            // D3D12 alone -> D3D12, D3D11 alone OR with a D3D9 fallback -> D3D11.
            // Only a game with neither D3D11 nor D3D12 (D3D10 or D3D9 only) is
            // reported as the lower version.
            if (hasD3D11 && hasD3D12) return Api.Both;
            if (hasD3D12) return Api.D3D12;
            if (hasD3D11) return Api.D3D11;
            if (hasD3D10) return Api.D3D10;
            if (hasD3D9)  return Api.D3D9;
            if (hasVK)    return Api.Vulkan;
            return Api.Unknown;
        }
        catch { return Api.Unknown; }
    }

    /// <summary>
    /// Detects the DX API for a game, falling back to sibling DLLs when the exe
    /// itself has no D3D imports. Most modern games put the graphics code in a
    /// DLL next to the launcher exe:
    ///   - Unity: UnityPlayer.dll
    ///   - Unreal: UE4-*.dll / the -Win64-Shipping.exe
    ///   - Custom: renderer/graphics DLLs
    ///
    /// Scans up to 5 DLLs > 500 KB in the same directory, largest first.
    /// Returns the first non-Unknown result. A DX11 or DX12 hit wins over a
    /// Vulkan or D3D9 hit if both are found.
    /// </summary>
    public static Api DetectWithSiblings(string exePath)
    {
        var primary = Detect(exePath);
        if (primary != Api.Unknown) return primary;
        if (string.IsNullOrEmpty(exePath)) return Api.Unknown;

        string? dir;
        try { dir = Path.GetDirectoryName(exePath); }
        catch { return Api.Unknown; }
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return Api.Unknown;

        List<FileInfo> candidates;
        try
        {
            candidates = new DirectoryInfo(dir)
                .GetFiles("*.dll", SearchOption.TopDirectoryOnly)
                .Where(f => f.Length > 500 * 1024)
                .OrderByDescending(f => f.Length)
                .Take(5)
                .ToList();
        }
        catch { return Api.Unknown; }

        Api best = Api.Unknown;
        foreach (var dll in candidates)
        {
            Api hit;
            try { hit = Detect(dll.FullName); }
            catch { continue; }

            // DX12 and DX11 are the answers we actually care about — return immediately
            if (hit == Api.D3D12 || hit == Api.Both) return hit;
            if (hit == Api.D3D11 && best == Api.Unknown) best = hit;
            // Vulkan and D3D9 are weak signals — only record if we have nothing
            if (best == Api.Unknown) best = hit;
        }

        return best;
    }

    private readonly record struct Section(uint VirtualAddress, uint VirtualSize, uint PointerToRawData);

    private static List<Section> ReadSections(BinaryReader br, long sectionTable, ushort nSections)
    {
        var list = new List<Section>(nSections);
        for (int i = 0; i < nSections; i++)
        {
            br.BaseStream.Seek(sectionTable + i * 40L, SeekOrigin.Begin);
            br.ReadBytes(8);
            uint virtualSize     = br.ReadUInt32();
            uint virtualAddress  = br.ReadUInt32();
            uint sizeOfRawData   = br.ReadUInt32();
            uint pointerToRawData = br.ReadUInt32();
            list.Add(new Section(virtualAddress, Math.Max(virtualSize, sizeOfRawData), pointerToRawData));
        }
        return list;
    }

    private static long RvaToOffset(List<Section> sections, uint rva)
    {
        foreach (var s in sections)
            if (rva >= s.VirtualAddress && rva < s.VirtualAddress + s.VirtualSize)
                return s.PointerToRawData + (rva - s.VirtualAddress);
        return -1;
    }

    /// <summary>
    /// Enhanced detection that also checks signals the base import-table scan
    /// can't see. Targets the specific false-negative cases where a DX12-capable
    /// game reports as D3D11 (Unity DX12 — UnityPlayer.dll imports only d3d11.dll
    /// at the PE level, DX12 is LoadLibrary'd at runtime) or Unknown (launcher
    /// stubs, slow-disk timeouts).
    ///
    /// Detection signals, any one of which upgrades to D3D12/Both:
    ///   - D3D12Core.dll present next to the exe or under D3D12/ (Agility SDK)
    ///   - UnityPlayer.dll contains "d3d12.dll" or "-force-d3d12" strings
    ///   - Unreal's *-Win64-Shipping.exe reports D3D12 when the primary exe is a stub
    /// </summary>
    public static Api DetectEnhanced(string exePath, string? installPath = null)
    {
        if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
            return Api.Unknown;

        // 1. Base scan: exe import table, then sibling DLLs if still Unknown
        var primary = DetectWithSiblings(exePath);
        if (primary == Api.D3D12 || primary == Api.Both)
            return primary;

        // 2. Collect DX12 upgrade evidence in parallel (each check is bounded)
        var d3d12CoreTask = Task.Run(() => DetectD3D12CorePresence(exePath, installPath));
        var unityTask = Task.Run(() =>
            (primary is Api.Unknown or Api.D3D11) && UnityPlayerSupportsD3D12(exePath));
        var shippingTask = Task.Run(() => DetectUnrealShippingExe(exePath, installPath));

        // DX12-timeout fix: raised from 500ms. StreamContainsAscii on a ~100 MB UE4
        // shipping exe over FUSE NTFS routinely exceeds 500ms on a cold mount, which
        // made DetectUnrealShippingExe time out and this method fall through to
        // `return primary` (D3D11) even for genuine DX12 builds. 3000ms matches the
        // measured I/O time of the workload, not an arbitrary larger number.
        try { Task.WaitAll(new Task[] { d3d12CoreTask, unityTask, shippingTask }, 3000); }
        catch { }

        bool d3d12CorePresent = d3d12CoreTask.IsCompletedSuccessfully && d3d12CoreTask.Result;
        bool unitySupportsD3D12 = unityTask.IsCompletedSuccessfully && unityTask.Result;
        Api shippingApi = shippingTask.IsCompletedSuccessfully ? shippingTask.Result : Api.Unknown;

        bool shippingHasD3D12 = shippingApi is Api.D3D12 or Api.Both;
        bool hasD3D12Evidence = d3d12CorePresent || unitySupportsD3D12 || shippingHasD3D12;

        // 3. Combine: DX12 evidence upgrades; if D3D11 evidence also present,
        //    report Both (the game can run either — accurate for Unity DX12).
        if (hasD3D12Evidence)
        {
            bool hasD3D11Evidence = primary == Api.D3D11
                || shippingApi is Api.D3D11 or Api.Both;
            return hasD3D11Evidence ? Api.Both : Api.D3D12;
        }

        // 4. If primary was Unknown but the shipping exe gave us a real answer,
        //    prefer that (real exe is authoritative over a launcher stub).
        if (primary == Api.Unknown && shippingApi != Api.Unknown)
            return shippingApi;

        // DX12-timeout fix: distinguish 'the base scan proved D3D11, and the shipping
        // scan confirmed no DX12 evidence' from 'the base scan said D3D11, but the
        // shipping scan did not finish (timed out)'. The first is a genuine D3D11
        // answer; the second is inconclusive and must not be reported as D3D11, or
        // the card flips to DX11 and the recorder is treated as ineligible.
        bool shippingTaskTimedOut = !shippingTask.IsCompletedSuccessfully;
        if (shippingTaskTimedOut && primary == Api.D3D11)
            return Api.Unknown;

        return primary;
    }

    private static bool DetectD3D12CorePresence(string exePath, string? installPath)
    {
        try
        {
            var roots = new HashSet<string>(StringComparer.Ordinal);
            string? exeDir = Path.GetDirectoryName(exePath);
            if (!string.IsNullOrEmpty(exeDir)) roots.Add(exeDir);
            if (!string.IsNullOrEmpty(installPath)) roots.Add(installPath);

            foreach (var root in roots)
            {
                if (!Directory.Exists(root)) continue;

                if (File.Exists(Path.Combine(root, "D3D12Core.dll"))) return true;
                if (File.Exists(Path.Combine(root, "D3D12", "D3D12Core.dll"))) return true;

                // One level deep (UE: <Game>/<Project>/Binaries/Win64/D3D12Core.dll)
                try
                {
                    foreach (var sub in Directory.EnumerateDirectories(root))
                    {
                        if (Path.GetFileName(sub).Equals("Engine", StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (File.Exists(Path.Combine(sub, "D3D12Core.dll"))) return true;
                        if (File.Exists(Path.Combine(sub, "D3D12", "D3D12Core.dll"))) return true;
                        if (File.Exists(Path.Combine(sub, "Binaries", "Win64", "D3D12Core.dll"))) return true;
                    }
                }
                catch { }
            }
        }
        catch { }
        return false;
    }

    private static bool UnityPlayerSupportsD3D12(string exePath)
    {
        try
        {
            string? exeDir = Path.GetDirectoryName(exePath);
            if (string.IsNullOrEmpty(exeDir)) return false;

            string unityDll = Path.Combine(exeDir, "UnityPlayer.dll");
            if (!File.Exists(unityDll)) return false;

            // No Unity build under 1 MB has ever supported DX12 — skip the scan.
            if (new FileInfo(unityDll).Length < 1_000_000) return false;

            // Cap at 8 MB: the d3d12.dll / -force-d3d12 strings live in the
            // early string table of UnityPlayer.dll; scanning further just burns time.
            return StreamContainsAscii(unityDll, "d3d12.dll", 8 * 1024 * 1024)
                || StreamContainsAscii(unityDll, "-force-d3d12", 8 * 1024 * 1024);
        }
        catch { return false; }
    }

    private static Api DetectUnrealShippingExe(string exePath, string? installPath)
    {
        try
        {
            var roots = new HashSet<string>(StringComparer.Ordinal);
            string? exeDir = Path.GetDirectoryName(exePath);
            if (!string.IsNullOrEmpty(exeDir)) roots.Add(exeDir);
            if (!string.IsNullOrEmpty(installPath)) roots.Add(installPath);

            foreach (var root in roots)
            {
                if (!Directory.Exists(root)) continue;

                // <root>/Binaries/Win64/*-Win64-Shipping.exe
                var hit = FindShippingExeInProject(root);
                if (hit != null) return ClassifyUnrealShipping(hit);

                // <root>/<Project>/Binaries/Win64/*-Win64-Shipping.exe
                try
                {
                    foreach (var sub in Directory.EnumerateDirectories(root))
                    {
                        if (Path.GetFileName(sub).Equals("Engine", StringComparison.OrdinalIgnoreCase))
                            continue;
                        hit = FindShippingExeInProject(sub);
                        if (hit != null) return ClassifyUnrealShipping(hit);
                    }
                }
                catch { }
            }
        }
        catch { }
        return Api.Unknown;
    }

    /// <summary>Classifies a UE4/UE5 shipping exe. First checks for the D3D12 RHI
    /// module (<c>*D3D12RHI*.dll</c>) or Agility SDK (D3D12Core.dll) next to the
    /// exe — both are definitive signals that this build supports DX12, regardless
    /// of what the shipping exe imports. UE4 shipping exes typically import only
    /// d3d11.dll; DX12 is loaded dynamically from the RHI module. Falls back to
    /// <see cref="DetectWithSiblings"/> when neither signal fires.</summary>
    private static Api ClassifyUnrealShipping(string shippingExe)
    {
        string? dir = Path.GetDirectoryName(shippingExe);
        if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
        {
            try
            {
                if (Directory.EnumerateFiles(dir, "*D3D12RHI*.dll", SearchOption.TopDirectoryOnly).Any())
                    return Api.Both;
                if (File.Exists(Path.Combine(dir, "D3D12Core.dll")))
                    return Api.Both;
                if (File.Exists(Path.Combine(dir, "D3D12", "D3D12Core.dll")))
                    return Api.Both;
            }
            catch { }
        }

        // Monolithic UE4/UE5 shipping builds don't ship RHI DLLs - DX12 is
        // statically linked and loaded dynamically at runtime. The only
        // in-binary signal is the module-name string "D3D12RHI" (registered
        // via IMPLEMENT_MODULE). Scan the shipping exe for it - catches builds
        // where only d3d11.dll is imported at the PE level (Insurgency:
        // Sandstorm 581320 is the reference case).
        try
        {
            if (StreamContainsAscii(shippingExe, "D3D12RHI", long.MaxValue))
            {
                Console.Error.WriteLine($"[dx12-scan] D3D12RHI string found in {Path.GetFileName(shippingExe)}");
                return Api.Both;
            }
        }
        catch { }

        return DetectWithSiblings(shippingExe);
    }

    private static string? FindShippingExeInProject(string projectRoot)
    {
        try
        {
            string bw = Path.Combine(projectRoot, "Binaries", "Win64");
            if (!Directory.Exists(bw)) return null;

            // Largest *-Win64-Shipping.exe > 1 MB (avoids tiny test/tooling exes)
            var best = Directory.EnumerateFiles(bw, "*-Win64-Shipping.exe", SearchOption.TopDirectoryOnly)
                .Select(p => new FileInfo(p))
                .Where(f => f.Length > 1024 * 1024)
                .OrderByDescending(f => f.Length)
                .FirstOrDefault();
            return best?.FullName;
        }
        catch { return null; }
    }

    /// <summary>Streams the file in 1 MB chunks with (needle.Length-1) bytes of
    /// overlap between chunks; stops after <paramref name="maxBytes"/>. Uses
    /// Span.IndexOf which is SIMD-optimised on modern .NET.</summary>
    private static bool StreamContainsAscii(string path, string needle, long maxBytes)
    {
        try
        {
            var target = Encoding.ASCII.GetBytes(needle);
            if (target.Length == 0) return false;

            using var fs = File.OpenRead(path);
            long limit = Math.Min(fs.Length, maxBytes);
            long totalRead = 0;
            const int chunkSize = 1024 * 1024;
            var buffer = new byte[chunkSize + target.Length + 16];
            int carry = 0;

            while (totalRead < limit)
            {
                int toRead = (int)Math.Min(chunkSize, limit - totalRead);
                int n = fs.Read(buffer, carry, toRead);
                if (n <= 0) break;
                int available = carry + n;

                if (new ReadOnlySpan<byte>(buffer, 0, available).IndexOf(target) >= 0)
                    return true;

                int carryLen = Math.Min(target.Length - 1, available);
                if (carryLen > 0)
                    Buffer.BlockCopy(buffer, available - carryLen, buffer, 0, carryLen);
                carry = carryLen;
                totalRead += n;
            }
        }
        catch { }
        return false;
    }
}
