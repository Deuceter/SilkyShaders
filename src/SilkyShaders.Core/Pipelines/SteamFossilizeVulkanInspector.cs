using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Silk.NET.Vulkan;
using SCSKiller.Linux.Core.Drivers;

namespace SCSKiller.Linux.Core.Pipelines;

public sealed record SteamFossilizeVulkanInspectionReport(
    bool VulkanAvailable,
    bool GpuInventoryMatched,
    bool VulkanPciMatched,
    bool CompatibilityConfirmed,
    string? SelectedPciId,
    string? VulkanPciId,
    string? DeviceName,
    int? VulkanDeviceIndex,
    string? PipelineCacheUuid,
    bool? DescriptorBufferSupported,
    bool? BufferDeviceAddressSupported,
    bool? DescriptorHeapSupported,
    SteamFossilizeGpuTarget? Target,
    IReadOnlyList<string> Diagnostics)
{
    public bool? DescriptorHeapCaptureReplaySupported { get; init; }
}

/// <summary>
/// Read-only Vulkan physical-device inspector for Steam Fossilize replay.
/// Uses the selected Linux PCI device as the authority and requires an
/// exact VK_EXT_pci_bus_info match before producing an executor target.
/// </summary>
public sealed class SteamFossilizeVulkanInspector
{
    private const uint Vulkan11 = (1u << 22) | (1u << 12);
    private const uint Vulkan12 = (1u << 22) | (2u << 12);

    public async Task<SteamFossilizeVulkanInspectionReport> InspectAsync(
        string? selectedGpuPciId,
        SteamFossilizeReplayBucketPlan bucket,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(bucket);

        var diagnostics = new List<string>();

        IReadOnlyList<GpuDeviceInfo> inventory =
            await GpuInventoryDetector.DetectAsync(cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        GpuDeviceInfo? selectedGpu;

        if (!string.IsNullOrWhiteSpace(selectedGpuPciId))
        {
            selectedGpu = inventory.SingleOrDefault(x =>
                NormalizePci(x.PciId) == NormalizePci(selectedGpuPciId));

            if (selectedGpu is null)
            {
                diagnostics.Add(
                    $"Selected PCI GPU '{selectedGpuPciId}' was not found in Linux GPU inventory.");

                return Failure(
                    false, false, selectedGpuPciId, null, null, null, null,
                    null, null, null, null, diagnostics);
            }
        }
        else
        {
            selectedGpu = inventory.FirstOrDefault(x => x.IsPreferredDefault);

            if (selectedGpu is null)
            {
                diagnostics.Add(
                    "No preferred GPU was found in Linux GPU inventory.");

                return Failure(
                    false, false, null, null, null, null, null,
                    null, null, null, null, diagnostics);
            }
        }

        string selectedPci = NormalizePci(selectedGpu.PciId);

        diagnostics.Add($"Linux GPU selected: {selectedGpu.Name}");
        diagnostics.Add($"Linux PCI identity: {selectedPci}");
        diagnostics.Add($"Linux userspace driver: {selectedGpu.UserspaceDriver}");

        return InspectVulkan(
            selectedGpu, selectedPci, bucket, diagnostics, cancellationToken);
    }

    private static unsafe SteamFossilizeVulkanInspectionReport InspectVulkan(
        GpuDeviceInfo selectedGpu,
        string selectedPci,
        SteamFossilizeReplayBucketPlan bucket,
        List<string> diagnostics,
        CancellationToken cancellationToken)
    {
        Vk? vk = null;
        Instance instance = default;

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            vk = Vk.GetApi();

            byte* appName = stackalloc byte[16];
            byte[] appBytes = Encoding.UTF8.GetBytes("SilkyShaders");
            for (int i = 0; i < appBytes.Length; i++)
                appName[i] = appBytes[i];
            appName[appBytes.Length] = 0;

            ApplicationInfo appInfo = new()
            {
                SType = FindStructureType("ApplicationInfo"),
                PApplicationName = appName,
                ApiVersion = Vulkan11
            };

            InstanceCreateInfo createInfo = new()
            {
                SType = FindStructureType("InstanceCreateInfo"),
                PApplicationInfo = &appInfo
            };

            Result result = vk.CreateInstance(
                &createInfo, null, &instance);

            if (result != Result.Success)
            {
                diagnostics.Add($"Vulkan instance creation failed: {result}");

                return Failure(
                    true, true, selectedPci, null, null, null, null,
                    null, null, null, null, diagnostics);
            }

            uint deviceCount = 0;
            result = vk.EnumeratePhysicalDevices(
                instance, &deviceCount, null);

            if (result != Result.Success || deviceCount == 0)
            {
                diagnostics.Add(
                    $"Vulkan physical-device enumeration failed: {result}; count={deviceCount}.");

                return Failure(
                    true, true, selectedPci, null, null, null, null,
                    null, null, null, null, diagnostics);
            }

            if (deviceCount > 64)
            {
                diagnostics.Add(
                    $"Unexpected Vulkan device count ({deviceCount}); refusing to continue.");

                return Failure(
                    true, true, selectedPci, null, null, null, null,
                    null, null, null, null, diagnostics);
            }

            PhysicalDevice* devices =
                stackalloc PhysicalDevice[(int)deviceCount];

            result = vk.EnumeratePhysicalDevices(
                instance, &deviceCount, devices);

            if (result != Result.Success)
            {
                diagnostics.Add($"Vulkan device enumeration failed: {result}");

                return Failure(
                    true, true, selectedPci, null, null, null, null,
                    null, null, null, null, diagnostics);
            }

            var matches = new List<MatchedDevice>();

            for (uint i = 0; i < deviceCount; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                PhysicalDevice device = devices[i];
                HashSet<string> extensions = ReadDeviceExtensions(vk, device);

                if (!extensions.Contains("VK_EXT_pci_bus_info"))
                    continue;

                PhysicalDeviceProperties2 properties2 = new()
                {
                    SType = FindStructureType("PhysicalDeviceProperties2")
                };

                PhysicalDevicePCIBusInfoPropertiesEXT pci = new()
                {
                    SType = FindStructureType("PciBusInfo")
                };

                properties2.PNext = &pci;

                vk.GetPhysicalDeviceProperties2(device, &properties2);

                uint driverId = uint.MaxValue;
                uint deviceApiVersion = properties2.Properties.ApiVersion;
                uint deviceApiMajor = (deviceApiVersion >> 22) & 0x7f;
                uint deviceApiMinor = (deviceApiVersion >> 12) & 0x3ff;

                bool driverPropertiesAvailable =
                    deviceApiMajor > 1 ||
                    (deviceApiMajor == 1 && deviceApiMinor >= 2) ||
                    extensions.Contains("VK_KHR_driver_properties");

                if (driverPropertiesAvailable)
                {
                    PhysicalDeviceProperties2 driverProperties2 = new()
                    {
                        SType = FindStructureType("PhysicalDeviceProperties2")
                    };

                    PhysicalDevicePCIBusInfoPropertiesEXT driverPci = new()
                    {
                        SType = FindStructureType("PciBusInfo")
                    };

                    PhysicalDeviceDriverPropertiesRaw driverProperties = new()
                    {
                        // VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_DRIVER_PROPERTIES
                        SType = (StructureType)1000196000
                    };

                    driverProperties.PNext = &driverPci;
                    driverProperties2.PNext = &driverProperties;

                    vk.GetPhysicalDeviceProperties2(
                        device, &driverProperties2);

                    driverId = driverProperties.DriverId;

                    // Use the PCI data from this same chained query.
                    pci = driverPci;
                }

                string pciId = NormalizePci(FormatPci(
                    pci.PciDomain,
                    pci.PciBus,
                    pci.PciDevice,
                    pci.PciFunction));

                if (pciId == selectedPci)
                {
                    matches.Add(new MatchedDevice(
                        device,
                        checked((int)i),
                        pciId,
                        properties2.Properties,
                        extensions,
                        driverId));
                }
            }

            if (matches.Count == 0)
            {
                diagnostics.Add(
                    "No Vulkan physical device reported the selected PCI identity through VK_EXT_pci_bus_info.");

                return Failure(
                    true, true, selectedPci, null, null, null, null,
                    null, null, null, null, diagnostics);
            }

            if (matches.Count != 1)
            {
                diagnostics.Add(
                    $"PCI identity matched {matches.Count} Vulkan devices; refusing ambiguous selection.");

                return Failure(
                    true, true, selectedPci, null, null, null, null,
                    null, null, null, null, diagnostics);
            }

            MatchedDevice match = matches[0];
            PhysicalDeviceProperties properties = match.Properties;

            string deviceName = ReadUtf8(properties.DeviceName, 256);
            string pipelineCacheUuid = ReadHex(properties.PipelineCacheUuid, 16);

            uint linuxVendorId = ParseHexId(selectedGpu.VendorId);
            uint linuxDeviceId = ParseHexId(selectedGpu.DeviceId);

            diagnostics.Add($"Vulkan device: {deviceName}");
            diagnostics.Add($"Vulkan device index: {match.Index}");
            diagnostics.Add($"Vulkan PCI identity: {match.PciId}");
            diagnostics.Add($"Vulkan vendor/device: 0x{properties.VendorID:x4}/0x{properties.DeviceID:x4}");
            diagnostics.Add($"Pipeline cache UUID: {pipelineCacheUuid}");

            if (properties.VendorID != linuxVendorId ||
                properties.DeviceID != linuxDeviceId)
            {
                diagnostics.Add(
                    "Vulkan vendor/device IDs do not agree with the selected Linux PCI inventory entry.");

                return Failure(
                    true, true, selectedPci, match.PciId, deviceName,
                    match.Index, pipelineCacheUuid, null, null, null,
                    null, diagnostics);
            }

            if (selectedGpu.Vendor == GpuVendor.Amd)
            {
                bool mesaRadvVerified = match.DriverId == 3;

                diagnostics.Add(
                    $"Vulkan driver identity: {(mesaRadvVerified ? "Mesa RADV verified" : match.DriverId == uint.MaxValue ? "unavailable/unverified" : $"not Mesa RADV (driver ID {match.DriverId})")}");

                if (!mesaRadvVerified)
                {
                    diagnostics.Add(
                        "The PCI-matched Vulkan device did not verify as VK_DRIVER_ID_MESA_RADV.");

                    return Failure(
                        true, true, selectedPci, match.PciId, deviceName,
                        match.Index, pipelineCacheUuid, null, null, null,
                        null, diagnostics);
                }
            }

            uint apiVersion = properties.ApiVersion;
            uint apiMajor = (apiVersion >> 22) & 0x7f;
            uint apiMinor = (apiVersion >> 12) & 0x3ff;

            bool coreBdaAvailable =
                apiMajor > 1 || (apiMajor == 1 && apiMinor >= 2);

            bool khrBdaAvailable =
                match.Extensions.Contains("VK_KHR_buffer_device_address");

            bool canQueryBda = coreBdaAvailable || khrBdaAvailable;

            bool descriptorExtensionAvailable =
                match.Extensions.Contains("VK_EXT_descriptor_buffer");

            bool descriptorHeapExtensionAvailable =
                match.Extensions.Contains("VK_EXT_descriptor_heap");

            diagnostics.Add(
                $"Vulkan API version: {apiMajor}.{apiMinor}");

            diagnostics.Add(
                $"Descriptor-buffer extension: {(descriptorExtensionAvailable ? "available" : "not available")}");

            diagnostics.Add(
                $"Descriptor-heap extension: {(descriptorHeapExtensionAvailable ? "available" : "not available")}");

            diagnostics.Add(
                $"Buffer-device-address query path: {(coreBdaAvailable ? "Vulkan core 1.2+" : khrBdaAvailable ? "VK_KHR_buffer_device_address" : "unavailable")}");

            PhysicalDeviceFeatures2 features2 = new()
            {
                SType = FindStructureType("PhysicalDeviceFeatures2")
            };

            PhysicalDeviceBufferDeviceAddressFeatures bdaFeatures = new()
            {
                SType = FindBufferDeviceAddressStructureType(coreBdaAvailable)
            };

            PhysicalDeviceDescriptorBufferFeaturesEXT descriptorFeatures = new()
            {
                SType = FindStructureType("DescriptorBufferFeatures")
            };

            PhysicalDeviceDescriptorHeapFeaturesRaw descriptorHeapFeatures = new()
            {
                // VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_DESCRIPTOR_HEAP_FEATURES_EXT
                // Official Vulkan registry value.
                SType = (StructureType)1000135009
            };

            features2.PNext = canQueryBda ? &bdaFeatures : null;

            if (descriptorExtensionAvailable)
            {
                descriptorFeatures.PNext = features2.PNext;
                features2.PNext = &descriptorFeatures;
            }

            if (descriptorHeapExtensionAvailable)
            {
                descriptorHeapFeatures.PNext = features2.PNext;
                features2.PNext = &descriptorHeapFeatures;
            }

            vk.GetPhysicalDeviceFeatures2(match.Device, &features2);

            bool? bdaSupported = canQueryBda
                ? (bool)bdaFeatures.BufferDeviceAddress
                : null;

            bool? descriptorBufferSupported = descriptorExtensionAvailable
                ? (bool)descriptorFeatures.DescriptorBuffer
                : null;

            bool? descriptorHeapSupported = descriptorHeapExtensionAvailable
                ? descriptorHeapFeatures.DescriptorHeap != 0
                : false;

            bool? descriptorHeapCaptureReplaySupported = descriptorHeapExtensionAvailable
                ? descriptorHeapFeatures.DescriptorHeapCaptureReplay != 0
                : false;

            diagnostics.Add(
                $"Buffer device address: {FormatSupport(bdaSupported)}");

            diagnostics.Add(
                $"Descriptor buffer: {FormatSupport(descriptorBufferSupported)}");

            diagnostics.Add(
                $"Descriptor heap: {FormatSupport(descriptorHeapSupported)}");

            diagnostics.Add(
                $"Descriptor heap capture/replay: {FormatSupport(descriptorHeapCaptureReplaySupported)}");

            var incompatibilities = new List<string>();

            if (bucket.VendorId.HasValue &&
                bucket.VendorId.Value != checked((int)properties.VendorID))
            {
                incompatibilities.Add(
                    $"Bucket vendor ID {bucket.VendorId.Value} does not match Vulkan vendor ID {properties.VendorID}.");
            }

            if (bucket.DescriptorBuffer == true &&
                descriptorBufferSupported != true)
            {
                incompatibilities.Add(
                    "Bucket requires descriptor buffer, but Vulkan did not confirm support.");
            }

            if (bucket.BufferDeviceAddress == true &&
                bdaSupported != true)
            {
                incompatibilities.Add(
                    "Bucket requires buffer device address, but Vulkan did not confirm support.");
            }

            if (bucket.DescriptorHeap == true &&
                descriptorHeapSupported != true)
            {
                incompatibilities.Add(
                    "Bucket requires descriptor heap, but Vulkan did not confirm support.");
            }

            if (bucket.DescriptorHeap == true &&
                descriptorHeapCaptureReplaySupported != true)
            {
                incompatibilities.Add(
                    "Bucket requires descriptor heap capture/replay, but Vulkan did not confirm support.");
            }

            foreach (string incompatibility in incompatibilities)
                diagnostics.Add($"INCOMPATIBLE: {incompatibility}");

            bool compatible = incompatibilities.Count == 0;

            string fingerprintInput = string.Join(
                "|",
                match.PciId,
                properties.VendorID,
                properties.DeviceID,
                pipelineCacheUuid,
                properties.DriverVersion,
                properties.ApiVersion);

            string fingerprint = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(fingerprintInput)))
                .ToLowerInvariant();

            SteamFossilizeGpuTarget? target = compatible
                ? new SteamFossilizeGpuTarget(
                    match.PciId,
                    fingerprint,
                    pipelineCacheUuid,
                    checked((int)properties.VendorID),
                    match.Index,
                    true,
                    descriptorBufferSupported == true,
                    descriptorHeapSupported,
                    bdaSupported == true)
                {
                    DescriptorHeapCaptureReplay =
                        descriptorHeapCaptureReplaySupported
                }
                : null;

            diagnostics.Add(
                compatible
                    ? "GPU compatibility confirmed for this bucket."
                    : "GPU compatibility rejected; no executor target was produced.");

            return new SteamFossilizeVulkanInspectionReport(
                true,
                true,
                true,
                compatible,
                selectedPci,
                match.PciId,
                deviceName,
                match.Index,
                pipelineCacheUuid,
                descriptorBufferSupported,
                bdaSupported,
                descriptorHeapSupported,
                target,
                diagnostics)
            {
                DescriptorHeapCaptureReplaySupported =
                    descriptorHeapCaptureReplaySupported
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            diagnostics.Add(
                $"Vulkan inspection failed: {ex.GetType().Name}: {ex.Message}");

            return Failure(
                vk is not null,
                true,
                selectedPci,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                diagnostics);
        }
        finally
        {
            if (vk is not null)
            {
                if (instance.Handle != 0)
                    vk.DestroyInstance(instance, null);

                vk.Dispose();
            }
        }
    }

    private static SteamFossilizeVulkanInspectionReport Failure(
        bool vulkanAvailable,
        bool inventoryMatched,
        string? selectedPci,
        string? vulkanPci,
        string? deviceName,
        int? deviceIndex,
        string? uuid,
        bool? descriptorBuffer,
        bool? bda,
        bool? descriptorHeap,
        SteamFossilizeGpuTarget? target,
        IReadOnlyList<string> diagnostics)
        => new(
            vulkanAvailable,
            inventoryMatched,
            false,
            false,
            selectedPci,
            vulkanPci,
            deviceName,
            deviceIndex,
            uuid,
            descriptorBuffer,
            bda,
            descriptorHeap,
            target,
            diagnostics);

    private static unsafe HashSet<string> ReadDeviceExtensions(
        Vk vk,
        PhysicalDevice device)
    {
        uint count = 0;

        Result result = vk.EnumerateDeviceExtensionProperties(
            device, (byte*)null, &count, null);

        if (result != Result.Success || count == 0)
            return new HashSet<string>(StringComparer.Ordinal);

        if (count > 4096)
            throw new InvalidOperationException(
                $"Unexpected Vulkan device extension count: {count}");

        ExtensionProperties* properties =
            stackalloc ExtensionProperties[(int)count];

        result = vk.EnumerateDeviceExtensionProperties(
            device, (byte*)null, &count, properties);

        if (result != Result.Success)
            throw new InvalidOperationException(
                $"Vulkan device extension enumeration failed: {result}");

        var extensions = new HashSet<string>(StringComparer.Ordinal);

        for (uint i = 0; i < count; i++)
        {
            byte* name = properties[i].ExtensionName;
            extensions.Add(ReadUtf8(name, 256));
        }

        return extensions;
    }

    private static StructureType FindStructureType(string fragment)
    {
        string? name = Enum.GetNames<StructureType>()
            .FirstOrDefault(x => x.Contains(
                fragment, StringComparison.OrdinalIgnoreCase));

        if (name is null)
            throw new InvalidOperationException(
                $"Vulkan structure type not found: {fragment}");

        return Enum.Parse<StructureType>(name);
    }

    private static StructureType FindBufferDeviceAddressStructureType(
        bool core)
    {
        string[] names = Enum.GetNames<StructureType>();

        string? name = core
            ? names.FirstOrDefault(x =>
                x.Equals(
                    "PhysicalDeviceBufferDeviceAddressFeatures",
                    StringComparison.OrdinalIgnoreCase))
            : names.FirstOrDefault(x =>
                x.Equals(
                    "PhysicalDeviceBufferDeviceAddressFeaturesKhr",
                    StringComparison.OrdinalIgnoreCase));

        if (name is null)
            throw new InvalidOperationException(
                "The required core/KHR buffer-device-address structure type is missing from Silk.NET.");

        return Enum.Parse<StructureType>(name);
    }

    private static unsafe string ReadUtf8(byte* data, int length)
    {
        int actualLength = 0;

        while (actualLength < length && data[actualLength] != 0)
            actualLength++;

        return Encoding.UTF8.GetString(data, actualLength);
    }

    private static unsafe string ReadHex(byte* data, int length)
    {
        var builder = new StringBuilder(length * 2);

        for (int i = 0; i < length; i++)
            builder.Append(data[i].ToString("x2"));

        return builder.ToString();
    }

    private static string FormatPci(
        uint domain,
        uint bus,
        uint device,
        uint function)
        => $"{domain:x4}:{bus:x2}:{device:x2}.{function:x1}";

    private static string NormalizePci(string pci)
    {
        string normalized = pci.Trim().ToLowerInvariant();

        if (!Regex.IsMatch(
            normalized,
            @"^[0-9a-f]{4}:[0-9a-f]{2}:[0-9a-f]{2}\.[0-7]$"))
        {
            throw new FormatException(
                $"Invalid PCI address: '{pci}'");
        }

        return normalized;
    }

    private static uint ParseHexId(string value)
    {
        string digits = value.StartsWith(
            "0x", StringComparison.OrdinalIgnoreCase)
            ? value[2..]
            : value;

        return Convert.ToUInt32(digits, 16);
    }

    private static string FormatSupport(bool? value) =>
        value switch
        {
            true => "SUPPORTED",
            false => "NOT SUPPORTED",
            null => "UNKNOWN"
        };

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct PhysicalDeviceDriverPropertiesRaw
    {
        public StructureType SType;
        public void* PNext;
        public uint DriverId;
        public fixed byte DriverName[256];
        public fixed byte DriverInfo[256];
        public byte ConformanceMajor;
        public byte ConformanceMinor;
        public byte ConformanceSubminor;
        public byte ConformancePatch;
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct PhysicalDeviceDescriptorHeapFeaturesRaw
    {
        public StructureType SType;
        public void* PNext;
        public uint DescriptorHeap;
        public uint DescriptorHeapCaptureReplay;
    }

    private sealed record MatchedDevice(
        PhysicalDevice Device,
        int Index,
        string PciId,
        PhysicalDeviceProperties Properties,
        HashSet<string> Extensions,
        uint DriverId);
}
