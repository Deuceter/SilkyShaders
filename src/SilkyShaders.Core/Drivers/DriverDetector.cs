namespace SCSKiller.Linux.Core.Drivers;

public static class DriverDetector
{
    // Automatic selection: prefer verified AMD/RADV, not whichever vendor tool responds first.
    public static Task<IDriverBackend> DetectActiveBackendAsync(
        CancellationToken cancellationToken = default) =>
        DetectActiveBackendAsync(null, cancellationToken);

    // A saved PCI ID is authoritative. Never silently substitute another GPU.
    public static async Task<IDriverBackend> DetectActiveBackendAsync(
        string? selectedGpuPciId,
        CancellationToken cancellationToken = default)
    {
        var devices = await GpuInventoryDetector.DetectAsync(cancellationToken);

        if (devices.Count == 0)
            throw new InvalidOperationException(
                "Shaderless could not find a PCI graphics device. Check that the GPU is visible to the system.");

        GpuDeviceInfo? selected;

        if (!string.IsNullOrWhiteSpace(selectedGpuPciId))
        {
            selected = devices.FirstOrDefault(x =>
                string.Equals(x.PciId, selectedGpuPciId, StringComparison.OrdinalIgnoreCase));

            if (selected == null)
                throw new InvalidOperationException(
                    $"The saved GPU selection ({selectedGpuPciId}) is no longer present. " +
                    "Open Settings and select an available GPU.");
        }
        else
        {
            selected = devices.FirstOrDefault(x => x.IsPreferredDefault)
                ?? devices.FirstOrDefault(x => x.Vendor == GpuVendor.Amd)
                ?? devices.FirstOrDefault(x => x.Vendor == GpuVendor.Intel)
                ?? devices.FirstOrDefault(x => x.Vendor == GpuVendor.Nvidia)
                ?? devices[0];
        }

        return selected.Vendor switch
        {
            GpuVendor.Amd when selected.UserspaceDriver == "Mesa RADV" =>
                new MesaBackend(GpuVendor.Amd, selected.Package),

            GpuVendor.Nvidia when selected.KernelDriver == "nvidia" =>
                new NvidiaBackend(),

            GpuVendor.Amd => throw new InvalidOperationException(
                $"Selected AMD GPU {selected.Name} ({selected.PciId}), but a verified Mesa RADV userspace driver was not found. " +
                $"Detected: {selected.UserspaceDriver}. Shaderless will not misidentify this driver as RADV."),

            GpuVendor.Intel => throw new InvalidOperationException(
                $"Selected Intel GPU {selected.Name} ({selected.PciId}), but ANV userspace support has not yet been verified."),

            _ => throw new InvalidOperationException(
                $"Selected GPU {selected.Name} ({selected.PciId}) has no supported Shaderless driver backend.")
        };
    }
}
