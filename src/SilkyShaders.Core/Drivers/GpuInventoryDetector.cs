using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SCSKiller.Linux.Core.Drivers;

public sealed record GpuDeviceInfo(
    string PciId,
    string VendorId,
    string DeviceId,
    string Name,
    GpuVendor Vendor,
    string KernelDriver,
    string UserspaceDriver,
    string? DriverLibraryPath,
    DriverPackageIdentity? Package,
    RadvBinaryInventory? RadvInventory,
    bool IsPreferredDefault,
    int? GfxTargetVersion)
{
    public bool? IsRdna3 => GfxTargetVersion.HasValue
        ? GfxTargetVersion.Value / 10000 == 11
        : null;
}

public static class GpuInventoryDetector
{
    private const string PciRoot = "/sys/bus/pci/devices";
    private const string RadeonIcd = "/usr/share/vulkan/icd.d/radeon_icd.x86_64.json";

    public static async Task<IReadOnlyList<GpuDeviceInfo>> DetectAsync(
        CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(PciRoot))
            return Array.Empty<GpuDeviceInfo>();

        var devices = new List<GpuDeviceInfo>();

        foreach (string path in Directory.EnumerateDirectories(PciRoot).OrderBy(x => x))
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                string deviceClass = Read(path, "class");
                if (!deviceClass.StartsWith("0x03", StringComparison.OrdinalIgnoreCase))
                    continue;

                string vendorId = Read(path, "vendor");
                string deviceId = Read(path, "device");
                GpuVendor vendor = vendorId.ToLowerInvariant() switch
                {
                    "0x1002" => GpuVendor.Amd,
                    "0x10de" => GpuVendor.Nvidia,
                    "0x8086" => GpuVendor.Intel,
                    _ => GpuVendor.Unknown
                };

                string pciId = Path.GetFileName(path);
                string kernelDriver = ResolveDriver(path);
                string name = await GetDeviceNameAsync(pciId, vendor, deviceId, cancellationToken);

                string userspaceDriver = kernelDriver;
                string? libraryPath = null;
                DriverPackageIdentity? package = null;
                RadvBinaryInventory? radv = null;

                if (vendor == GpuVendor.Amd &&
                    kernelDriver.Equals("amdgpu", StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(RadeonIcd))
                {
                    using var json = JsonDocument.Parse(await File.ReadAllTextAsync(RadeonIcd, cancellationToken));
                    if (json.RootElement.TryGetProperty("ICD", out var icd) &&
                        icd.TryGetProperty("library_path", out var library) &&
                        library.ValueKind == JsonValueKind.String)
                    {
                        string candidate = library.GetString()!;
                        if (!Path.IsPathRooted(candidate))
                            candidate = Path.GetFullPath(candidate, "/usr/lib");

                        if (File.Exists(candidate) &&
                            Path.GetFileName(candidate).Contains("vulkan_radeon", StringComparison.OrdinalIgnoreCase))
                        {
                            libraryPath = candidate;
                            userspaceDriver = "Mesa RADV";
                            package = await DriverPackageIdentityDetector.DetectAsync(candidate, cancellationToken);
                            radv = RadvBinaryCapabilityScanner.Scan(candidate);
                        }
                    }
                }
                else if (vendor == GpuVendor.Nvidia && kernelDriver == "nvidia")
                    userspaceDriver = "NVIDIA proprietary";
                else if (vendor == GpuVendor.Intel)
                    userspaceDriver = "Intel Vulkan (ANV not yet verified)";

                // Compatibility fallback for distributions whose Radeon ICD
                // manifest does not use the Arch architecture-specific name.
                if (vendor == GpuVendor.Amd &&
                    kernelDriver.Equals("amdgpu", StringComparison.OrdinalIgnoreCase) &&
                    libraryPath is null)
                {
                    string? fallback = await FindRadvLibraryPathAsync(cancellationToken);
                    if (fallback is not null)
                    {
                        libraryPath = fallback;
                        userspaceDriver = "Mesa RADV";
                        package = await DriverPackageIdentityDetector.DetectAsync(
                            fallback, cancellationToken);
                        radv = RadvBinaryCapabilityScanner.Scan(fallback);
                    }
                }

                int? gfxTargetVersion = vendor == GpuVendor.Amd
                    ? ReadGfxTargetVersion(path)
                    : null;

                devices.Add(new GpuDeviceInfo(
                    pciId, vendorId, deviceId, name, vendor, kernelDriver,
                    userspaceDriver, libraryPath, package, radv, false,
                    gfxTargetVersion));
            }
            catch (OperationCanceledException) { throw; }
            catch
            {
                // A device disappearing during enumeration must not abort the inventory.
            }
        }

        int preferred = devices.FindIndex(x =>
            x.Vendor == GpuVendor.Amd &&
            x.UserspaceDriver == "Mesa RADV");
        if (preferred < 0)
            preferred = devices.FindIndex(x => x.Vendor == GpuVendor.Amd);
        if (preferred < 0)
            preferred = devices.FindIndex(x =>
                x.Vendor == GpuVendor.Intel &&
                x.UserspaceDriver.StartsWith("Intel Vulkan", StringComparison.Ordinal));

        if (preferred >= 0)
            devices[preferred] = devices[preferred] with { IsPreferredDefault = true };

        return devices;
    }

    private static int? ReadGfxTargetVersion(string pciDevicePath)
    {
        // First: DRM sysfs, matched to this exact PCI device.
        try
        {
            string pciTarget = new DirectoryInfo(pciDevicePath)
                .ResolveLinkTarget(true)?.FullName ?? Path.GetFullPath(pciDevicePath);

            foreach (string cardPath in Directory.EnumerateDirectories("/sys/class/drm"))
            {
                if (!Regex.IsMatch(Path.GetFileName(cardPath), @"^card\d+$"))
                    continue;

                try
                {
                    string devicePath = Path.Combine(cardPath, "device");
                    string? target = new DirectoryInfo(devicePath)
                        .ResolveLinkTarget(true)?.FullName;

                    if (target == null ||
                        !string.Equals(
                            Path.GetFullPath(target).TrimEnd('/'),
                            pciTarget.TrimEnd('/'),
                            StringComparison.Ordinal))
                        continue;

                    string versionPath = Path.Combine(devicePath, "gfx_target_version");
                    if (int.TryParse(File.ReadAllText(versionPath).Trim(), out int version)
                        && version > 0)
                        return version;
                }
                catch { }
            }
        }
        catch { }

        // Second: KFD topology. Match domain + PCI location, never node order.
        try
        {
            string pciName = Path.GetFileName(pciDevicePath.TrimEnd('/'));
            Match match = Regex.Match(
                pciName,
                @"^(?<domain>[0-9a-fA-F]{4}):(?<bus>[0-9a-fA-F]{2}):(?<device>[0-9a-fA-F]{2})\.(?<function>[0-7])$");

            if (!match.Success)
                return null;

            int domain = Convert.ToInt32(match.Groups["domain"].Value, 16);
            int bus = Convert.ToInt32(match.Groups["bus"].Value, 16);
            int device = Convert.ToInt32(match.Groups["device"].Value, 16);
            int function = Convert.ToInt32(match.Groups["function"].Value, 16);
            int locationId = (bus << 8) | (device << 3) | function;

            const string kfdNodes = "/sys/class/kfd/kfd/topology/nodes";

            foreach (string node in Directory.EnumerateDirectories(kfdNodes))
            {
                string propertiesPath = Path.Combine(node, "properties");
                if (!File.Exists(propertiesPath))
                    continue;

                try
                {
                    var properties = new Dictionary<string, string>(
                        StringComparer.Ordinal);

                    foreach (string line in File.ReadLines(propertiesPath))
                    {
                        string[] parts = line.Split(
                            (char[]?)null,
                            StringSplitOptions.RemoveEmptyEntries);

                        if (parts.Length >= 2)
                            properties[parts[0]] = parts[1];
                    }

                    if (!properties.TryGetValue("domain", out string? nodeDomain) ||
                        !properties.TryGetValue("location_id", out string? nodeLocation) ||
                        !properties.TryGetValue("gfx_target_version", out string? nodeVersion))
                        continue;

                    if (!int.TryParse(nodeDomain, out int parsedDomain) ||
                        !int.TryParse(nodeLocation, out int parsedLocation) ||
                        !int.TryParse(nodeVersion, out int version))
                        continue;

                    if (parsedDomain == domain &&
                        parsedLocation == locationId &&
                        version > 0)
                        return version;
                }
                catch { }
            }
        }
        catch { }

        return null;
    }

    private static async Task<string?> FindRadvLibraryPathAsync(
        CancellationToken cancellationToken)
    {
        string[] directories =
        {
            "/usr/share/vulkan/icd.d",
            "/etc/vulkan/icd.d",
            "/usr/local/share/vulkan/icd.d"
        };

        foreach (string directory in directories)
        {
            if (!Directory.Exists(directory))
                continue;

            foreach (string manifest in Directory.EnumerateFiles(
                directory, "radeon_icd*.json").OrderBy(x => x))
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    using var json = JsonDocument.Parse(
                        await File.ReadAllTextAsync(manifest, cancellationToken));

                    if (!json.RootElement.TryGetProperty("ICD", out var icd) ||
                        !icd.TryGetProperty("library_path", out var library) ||
                        library.ValueKind != JsonValueKind.String)
                        continue;

                    string candidate = library.GetString()!;

                    if (Path.IsPathRooted(candidate))
                    {
                        string? resolved = ResolveRadvLibrary(candidate);
                        if (resolved is not null)
                            return resolved;
                    }
                    else
                    {
                        string? resolved = await ResolveRadvLibraryFromLdconfigAsync(
                            Path.GetFileName(candidate), cancellationToken);

                        if (resolved is not null)
                            return resolved;
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch
                {
                    // Ignore an invalid manifest and continue searching.
                }
            }
        }

        return null;
    }

    private static string? ResolveRadvLibrary(string candidate)
    {
        try
        {
            if (!File.Exists(candidate) ||
                !Path.GetFileName(candidate).Contains(
                    "vulkan_radeon", StringComparison.OrdinalIgnoreCase))
                return null;

            return new FileInfo(candidate)
                .ResolveLinkTarget(true)?.FullName ?? Path.GetFullPath(candidate);
        }
        catch
        {
            return null;
        }
    }

    private static async Task<string?> ResolveRadvLibraryFromLdconfigAsync(
        string libraryName,
        CancellationToken cancellationToken)
    {
        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "ldconfig",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                }
            };

            process.StartInfo.ArgumentList.Add("-p");
            process.Start();

            string output = await process.StandardOutput.ReadToEndAsync(
                cancellationToken);
            await process.WaitForExitAsync(cancellationToken);

            if (process.ExitCode != 0)
                return null;

            foreach (string line in output.Split('\n'))
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!line.Contains(libraryName, StringComparison.Ordinal))
                    continue;

                int arrow = line.IndexOf("=>", StringComparison.Ordinal);
                if (arrow < 0)
                    continue;

                string candidate = line[(arrow + 2)..].Trim();
                string? resolved = ResolveRadvLibrary(candidate);

                if (resolved is not null)
                    return resolved;
            }
        }
        catch (OperationCanceledException) { throw; }
        catch { }

        return null;
    }

    private static string Read(string devicePath, string file) =>
        File.ReadAllText(Path.Combine(devicePath, file)).Trim();

    private static string ResolveDriver(string devicePath)
    {
        string? target = new DirectoryInfo(Path.Combine(devicePath, "driver"))
            .ResolveLinkTarget(true)?.Name;
        return target ?? "unbound";
    }

    private static async Task<string> GetDeviceNameAsync(
        string pciId, GpuVendor vendor, string deviceId, CancellationToken ct)
    {
        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "lspci",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                }
            };
            process.StartInfo.ArgumentList.Add("-Dnn");
            process.StartInfo.ArgumentList.Add("-s");
            process.StartInfo.ArgumentList.Add(pciId);
            process.Start();
            string output = await process.StandardOutput.ReadToEndAsync(ct);
            await process.WaitForExitAsync(ct);

            if (process.ExitCode == 0 && !string.IsNullOrWhiteSpace(output))
            {
                string name = Regex.Replace(output.Trim(), @"^[^:]+:\s*", "");
                name = Regex.Replace(name, @"\s*\[[^\]]+\]\s*$", "");
                return name;
            }
        }
        catch (OperationCanceledException) { throw; }
        catch { }

        string vendorName = vendor switch
        {
            GpuVendor.Amd => "AMD",
            GpuVendor.Nvidia => "NVIDIA",
            GpuVendor.Intel => "Intel",
            _ => "Unknown"
        };
        return $"{vendorName} GPU ({deviceId})";
    }
}
