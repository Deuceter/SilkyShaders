using System.Security.Cryptography;
using System.Text;

namespace SCSKiller.Linux.Core.Drivers;

public sealed record RadvOptionScanResult(
    string Name,
    string EnvironmentVariable,
    string Description,
    bool IdentifierFound);

public sealed record RadvBinaryInventory(
    string LibraryPath,
    string Architecture,
    long SizeBytes,
    DateTime LastWriteTimeUtc,
    string Sha256,
    bool ScanSucceeded,
    string? Error,
    IReadOnlyList<RadvOptionScanResult> Options,
    DateTime ScannedAtUtc);

/// <summary>
/// Inspects an individual RADV ELF library for known upstream option identifiers.
/// A string match proves only that the identifier is present in the binary;
/// it does not prove runtime support or successful operation.
/// </summary>
public static class RadvBinaryCapabilityScanner
{
    private sealed record OptionDefinition(
        string Name,
        string EnvironmentVariable,
        string Description);

    private static readonly OptionDefinition[] Definitions =
    {
        new("nircache", "RADV_PERFTEST",
            "Cache per-stage NIR for graphics pipelines."),
        new("dmashaders", "RADV_PERFTEST",
            "Upload shaders to invisible VRAM; potentially useful without Resizable BAR."),
        new("dccmsaa", "RADV_PERFTEST",
            "Enable DCC for MSAA images."),
        new("cswave32", "RADV_PERFTEST",
            "Enable wave32 for compute shaders on supported GFX generations."),
        new("gewave32", "RADV_PERFTEST",
            "Enable wave32 for vertex, tessellation and geometry shaders on supported GFX generations."),
        new("pswave32", "RADV_PERFTEST",
            "Enable wave32 for pixel shaders on supported GFX generations."),
        new("nggc", "RADV_PERFTEST",
            "Enable NGG culling on GFX11 and newer."),
        new("sam", "RADV_PERFTEST",
            "Enable optimizations that move more driver-internal objects to VRAM."),
        new("nosam", "RADV_PERFTEST",
            "Disable optimizations enabled when all VRAM is CPU-visible."),
        new("localbos", "RADV_PERFTEST",
            "Enable local buffer objects."),
        new("lowlatencydec", "RADV_PERFTEST",
            "Enable low-latency video decoding."),
        new("lowlatencyenc", "RADV_PERFTEST",
            "Enable low-latency video encoding."),
        new("nogttspill", "RADV_PERFTEST",
            "Disable GTT spilling when allocating memory."),
        new("rtcps", "RADV_PERFTEST",
            "Enable CPS lowering mode instead of function calls for ray tracing."),
        new("rtwave64", "RADV_PERFTEST",
            "Enable wave64 for ray-tracing shaders on supported GFX generations."),

        new("llvm", "RADV_DEBUG",
            "Select the LLVM compiler backend; documented for debug builds only."),
        new("nodcc", "RADV_DEBUG",
            "Disable Delta Color Compression on images."),
        new("noheap", "RADV_DEBUG",
            "Disable VK_EXT_descriptor_heap."),
        new("nongg", "RADV_DEBUG",
            "Disable NGG on supported GFX generations."),
        new("nonggc", "RADV_DEBUG",
            "Disable NGG culling on supported GFX generations."),
        new("nocache", "RADV_DEBUG",
            "Disable the RADV shader cache."),
        new("info", "RADV_DEBUG",
            "Print GPU-related driver information."),

        new("bfloat16", "RADV_EXPERIMENTAL",
            "Enable bfloat16 cooperative matrix support on supported GFX generations."),
        new("emulate_rt", "RADV_EXPERIMENTAL",
            "Enable software ray-tracing emulation on supported hardware."),
        new("hic", "RADV_EXPERIMENTAL",
            "Enable the experimental host-image-copy implementation."),
        new("msrtss", "RADV_EXPERIMENTAL",
            "Enable experimental multisampled-render-to-single-sampled support."),
        new("sparse", "RADV_EXPERIMENTAL",
            "Enable experimental sparse binding and residency support."),
        new("transfer_queue", "RADV_EXPERIMENTAL",
            "Enable experimental transfer-queue support."),
        new("video_decode", "RADV_EXPERIMENTAL",
            "Enable experimental video decoding."),
        new("video_encode", "RADV_EXPERIMENTAL",
            "Enable experimental video encoding."),
        new("elf", "RADV_EXPERIMENTAL",
            "Use ELF internally for shader binaries; requires LLVM support.")
    };

    private static readonly HashSet<string> KnownNames =
        Definitions.Select(x => x.Name).ToHashSet(StringComparer.Ordinal);

    private static readonly HashSet<int> KnownLengths =
        Definitions.Select(x => x.Name.Length).ToHashSet();

    public static RadvBinaryInventory Scan(string libraryPath)
    {
        string fullPath;

        try
        {
            fullPath = Path.GetFullPath(libraryPath);

            var linkTarget = new FileInfo(fullPath).ResolveLinkTarget(returnFinalTarget: true);
            if (linkTarget != null)
                fullPath = Path.GetFullPath(linkTarget.FullName);
        }
        catch (Exception ex)
        {
            return Failed(libraryPath, ex);
        }

        if (!File.Exists(fullPath))
            return Failed(fullPath, new FileNotFoundException("RADV library was not found.", fullPath));

        try
        {
            var fileInfo = new FileInfo(fullPath);
            long sizeBytes = fileInfo.Length;
            DateTime lastWriteUtc = fileInfo.LastWriteTimeUtc;

            var found = new HashSet<string>(StringComparer.Ordinal);
            var segment = new StringBuilder(64);
            bool segmentOverflowed = false;
            string architecture = "Unknown";

            using var stream = new FileStream(
                fullPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete,
                bufferSize: 128 * 1024,
                options: FileOptions.SequentialScan);

            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

            byte[] buffer = new byte[128 * 1024];
            long offset = 0;
            int bytesRead;

            while ((bytesRead = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                hash.AppendData(buffer, 0, bytesRead);

                if (offset == 0)
                    architecture = DetectArchitecture(buffer, bytesRead);

                for (int i = 0; i < bytesRead; i++)
                {
                    byte value = buffer[i];

                    if (value >= 0x20 && value <= 0x7E)
                    {
                        if (!segmentOverflowed)
                        {
                            if (segment.Length < 256)
                                segment.Append((char)value);
                            else
                            {
                                segment.Clear();
                                segmentOverflowed = true;
                            }
                        }
                    }
                    else
                    {
                        RecordSegment(segment, segmentOverflowed, found);
                        segment.Clear();
                        segmentOverflowed = false;
                    }
                }

                offset += bytesRead;
            }

            RecordSegment(segment, segmentOverflowed, found);

            string sha256 = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();

            var options = Definitions
                .OrderBy(x => x.EnvironmentVariable, StringComparer.Ordinal)
                .ThenBy(x => x.Name, StringComparer.Ordinal)
                .Select(x => new RadvOptionScanResult(
                    x.Name,
                    x.EnvironmentVariable,
                    x.Description,
                    found.Contains(x.Name)))
                .ToArray();

            return new RadvBinaryInventory(
                fullPath,
                architecture,
                sizeBytes,
                lastWriteUtc,
                sha256,
                ScanSucceeded: true,
                Error: null,
                Options: options,
                ScannedAtUtc: DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            return Failed(fullPath, ex);
        }
    }

    private static void RecordSegment(
        StringBuilder segment,
        bool overflowed,
        HashSet<string> found)
    {
        if (!overflowed && KnownLengths.Contains(segment.Length))
        {
            string candidate = segment.ToString();

            if (KnownNames.Contains(candidate))
                found.Add(candidate);
        }
    }

    private static string DetectArchitecture(byte[] header, int length)
    {
        if (length < 20 ||
            header[0] != 0x7F ||
            header[1] != 0x45 ||
            header[2] != 0x4C ||
            header[3] != 0x46)
            return "Not ELF";

        bool littleEndian = header[5] == 1;
        ushort machine = littleEndian
            ? (ushort)(header[18] | (header[19] << 8))
            : (ushort)((header[18] << 8) | header[19]);

        return machine switch
        {
            3 => "x86",
            62 => "x86_64",
            40 => "ARM",
            183 => "AArch64",
            243 => "RISC-V",
            _ => header[4] switch
            {
                1 => "ELF32",
                2 => "ELF64",
                _ => "Unknown"
            }
        };
    }

    private static RadvBinaryInventory Failed(string path, Exception ex)
    {
        var options = Definitions
            .Select(x => new RadvOptionScanResult(
                x.Name,
                x.EnvironmentVariable,
                x.Description,
                IdentifierFound: false))
            .ToArray();

        return new RadvBinaryInventory(
            path,
            "Unknown",
            0,
            DateTime.MinValue,
            string.Empty,
            ScanSucceeded: false,
            Error: $"{ex.GetType().Name}: {ex.Message}",
            Options: options,
            ScannedAtUtc: DateTime.UtcNow);
    }
}
