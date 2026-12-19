using System.Diagnostics;
using System.Text;

namespace SCSKiller.Linux.Core.Drivers;

/// <summary>
/// Static capability detection for VKD3D-Proton features. Probes byte-scan the
/// actual binaries on disk — no compile, no game launch, no Proton prefix touched.
/// This is the strongest signal available without enabling verbose VKD3D logging
/// (which slows the warmer and clutters logs for a "confirmation" the user gains
/// nothing from — if the binaries contain the code, the feature activates at
/// game launch by construction).
///
/// Result is cached for 10 minutes so repeated UI refreshes don't hammer the
/// filesystem.
/// </summary>
public static class Vkd3dCapabilityProbe
{
    public record Capabilities(
        bool DescriptorHeapSupported,
        bool PipelineLibraryAppCacheSupported,
        string DescriptorHeapDetail,
        string PipelineLibraryDetail);

    private static readonly object _lock = new();
    private static Capabilities? _cached;
    private static DateTime _cachedAt = DateTime.MinValue;
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(10);

    /// <summary>Clears the cache so the next call re-probes. Use when the user clicks "Re-check capabilities".</summary>
    public static void InvalidateCache()
    {
        lock (_lock)
        {
            _cached = null;
            _cachedAt = DateTime.MinValue;
        }
    }

    /// <summary>Returns capabilities, using a 10-minute cache unless invalidated.</summary>
    public static async Task<Capabilities> ProbeAsync(CancellationToken ct = default)
    {
        lock (_lock)
        {
            if (_cached != null && DateTime.UtcNow - _cachedAt < CacheTtl)
                return _cached;
        }

        // Item 8: ProbeCore reads ~10 MB binaries (chunked since the earlier patch).
        // Real async via Task.Run so the caller's thread (SendCurrentStateAsync)
        // isn't blocked for 100-300ms on a cold probe.
        var result = await Task.Run(ProbeCore, ct).ConfigureAwait(false);

        lock (_lock)
        {
            _cached = result;
            _cachedAt = DateTime.UtcNow;
        }

        return result;
    }

    private static Capabilities ProbeCore()
    {
        string? vkd3dPath = LocateVkd3dBinary();

        bool vkd3dHasDescriptorHeap = vkd3dPath != null && FileContainsString(vkd3dPath, "descriptor_heap");
        bool vkd3dHasPipelineLibrary = vkd3dPath != null && FileContainsString(vkd3dPath, "pipeline_library_app_cache");

        string? radvPath = LocateRadvLibrary();
        bool radvHasDescriptorBuffer = radvPath != null
            && (FileContainsString(radvPath, "VK_EXT_descriptor_buffer")
                || FileContainsString(radvPath, "VK_EXT_descriptor_heap"));

        bool descriptorSupported = vkd3dHasDescriptorHeap && radvHasDescriptorBuffer;

        string descriptorDetail;
        if (vkd3dPath == null)
            descriptorDetail = "VKD3D-Proton binary not found — cannot verify";
        else if (!vkd3dHasDescriptorHeap)
            descriptorDetail = "Installed VKD3D-Proton build does not include descriptor_heap";
        else if (!radvHasDescriptorBuffer)
            descriptorDetail = "Vulkan driver does not advertise VK_EXT_descriptor_buffer";
        else
            descriptorDetail = "VKD3D and Vulkan driver both support descriptor heap — feature active when toggle is on";

        string pipelineDetail;
        if (vkd3dPath == null)
            pipelineDetail = "VKD3D-Proton binary not found — cannot verify";
        else if (!vkd3dHasPipelineLibrary)
            pipelineDetail = "Installed VKD3D-Proton build does not include pipeline_library_app_cache";
        else
            pipelineDetail = "VKD3D-Proton build includes pipeline_library_app_cache — feature active when toggle is on";

        return new Capabilities(
            DescriptorHeapSupported: descriptorSupported,
            PipelineLibraryAppCacheSupported: vkd3dHasPipelineLibrary,
            DescriptorHeapDetail: descriptorDetail,
            PipelineLibraryDetail: pipelineDetail);
    }

    private static string? LocateVkd3dBinary()
    {
        try
        {
            var protonBin = ProtonRunner.FindProtonBinary();
            if (!string.IsNullOrEmpty(protonBin))
            {
                var protonDir = Path.GetDirectoryName(protonBin);
                if (!string.IsNullOrEmpty(protonDir))
                {
                    foreach (var wineRoot in new[]
                    {
                        Path.Combine(protonDir, "files", "lib",   "wine"),
                        Path.Combine(protonDir, "files", "lib64", "wine"),
                        Path.Combine(protonDir, "dist",  "lib",   "wine"),
                        Path.Combine(protonDir, "dist",  "lib64", "wine"),
                    })
                    {
                        foreach (var sub in new[] { "vkd3d-proton", "vkd3d-low-latency" })
                        {
                            var candidate = Path.Combine(wineRoot, sub, "x86_64-windows", "d3d12core.dll");
                            if (File.Exists(candidate))
                                return candidate;
                        }
                    }
                }
            }
        }
        catch { }

        foreach (var p in new[]
        {
            "/usr/share/steam/compatibilitytools.d/proton-cachyos-native/files/lib/wine/vkd3d-proton/x86_64-windows/d3d12core.dll",
            "/usr/share/steam/compatibilitytools.d/proton-cachyos-native/files/lib64/wine/vkd3d-proton/x86_64-windows/d3d12core.dll",
        })
        {
            if (File.Exists(p)) return p;
        }

        return null;
    }

    private static string? LocateRadvLibrary()
    {
        foreach (var p in new[]
        {
            "/usr/lib/libvulkan_radeon.so",
            "/usr/lib/x86_64-linux-gnu/libvulkan_radeon.so",
            "/usr/lib64/libvulkan_radeon.so",
            "/usr/local/lib/libvulkan_radeon.so",
        })
        {
            if (File.Exists(p)) return p;
        }

        try
        {
            var psi = new ProcessStartInfo("ldconfig", "-p")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi);
            if (proc != null)
            {
                var output = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit(500);
                foreach (var line in output.Split('\n'))
                {
                    if (line.Contains("libvulkan_radeon.so", StringComparison.Ordinal))
                    {
                        var parts = line.Split("=>");
                        if (parts.Length == 2)
                        {
                            var path = parts[1].Trim();
                            if (File.Exists(path)) return path;
                        }
                    }
                }
            }
        }
        catch { }

        return null;
    }

    private static bool FileContainsString(string path, string needle)
    {
        // Chunked scan with SIMD-accelerated Span.IndexOf: identical result to
        // a whole-file ReadAllBytes + linear scan, but allocates a fixed 1 MB
        // buffer instead of the whole file (libvulkan_radeon.so can be ~40 MB)
        // and stops at the first match. Overlap of (needle.Length - 1) bytes
        // between chunks catches matches spanning a chunk boundary. Behaviour
        // on missing/truncated/unreadable files is unchanged (returns false).
        try
        {
            var target = Encoding.ASCII.GetBytes(needle);
            if (target.Length == 0) return false;

            using var fs = File.OpenRead(path);
            const int chunkSize = 1024 * 1024;
            var buffer = new byte[chunkSize + target.Length - 1];
            int carry = 0;

            while (true)
            {
                int n = fs.Read(buffer, carry, chunkSize);
                if (n <= 0) break;
                int available = carry + n;

                if (new ReadOnlySpan<byte>(buffer, 0, available).IndexOf(target) >= 0)
                    return true;

                if (n < chunkSize) break;

                int carryLen = Math.Min(target.Length - 1, available);
                if (carryLen > 0)
                    Buffer.BlockCopy(buffer, available - carryLen, buffer, 0, carryLen);
                carry = carryLen;
            }
        }
        catch { }

        return false;
    }
}
