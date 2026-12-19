using System.Diagnostics;

namespace SCSKiller.Linux.Core.Drivers;

public sealed record DriverPackageIdentity(
    string PackageManager,
    string PackageName,
    string PackageVersion,
    string? PackagePublisher,
    string DisplayName,
    string LibraryPath,
    bool OwnershipVerified,
    bool VersionVerified,
    string? Error = null);

public static class DriverPackageIdentityDetector
{
    private sealed record CommandResult(int ExitCode, string Output, string Error);

    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(3);

    public static async Task<DriverPackageIdentity?> DetectAsync(
        string libraryPath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(libraryPath) || !File.Exists(libraryPath))
            return null;

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(libraryPath);
            var target = new FileInfo(fullPath).ResolveLinkTarget(true);
            if (target != null)
                fullPath = Path.GetFullPath(target.FullName);
        }
        catch
        {
            return null;
        }

        if (HasCommand("pacman"))
        {
            var result = await DetectPacmanAsync(fullPath, cancellationToken);
            if (result != null) return result;
        }

        if (HasCommand("dpkg-query"))
        {
            var result = await DetectDpkgAsync(fullPath, cancellationToken);
            if (result != null) return result;
        }

        if (HasCommand("rpm"))
        {
            var result = await DetectRpmAsync(fullPath, cancellationToken);
            if (result != null) return result;
        }

        return null;
    }

    private static async Task<DriverPackageIdentity?> DetectPacmanAsync(
        string path, CancellationToken cancellationToken)
    {
        var owner = await RunAsync("pacman", new[] { "-Qqo", path }, cancellationToken);
        if (owner == null || owner.ExitCode != 0)
            return null;

        string packageName = owner.Output.Split((char)10,
            StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(packageName))
            return null;

        var versionResult = await RunAsync("pacman", new[] { "-Q", packageName }, cancellationToken);
        string version = "";
        bool versionVerified = versionResult?.ExitCode == 0;

        if (versionVerified)
        {
            string[] fields = versionResult!.Output.Trim().Split((char)32, 2,
                StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length == 2)
                version = fields[1].Trim();
            else
                versionVerified = false;
        }

        var details = await RunAsync("pacman", new[] { "-Qi", packageName }, cancellationToken);
        string? publisher = details?.ExitCode == 0
            ? ReadPacmanField(details.Output, "Packager")
            : null;

        return BuildIdentity("pacman", packageName, version, publisher,
            path, versionVerified,
            versionVerified ? null : "Package ownership confirmed, but version query failed.");
    }

    private static async Task<DriverPackageIdentity?> DetectDpkgAsync(
        string path, CancellationToken cancellationToken)
    {
        var owner = await RunAsync("dpkg-query", new[] { "-S", path }, cancellationToken);
        if (owner == null || owner.ExitCode != 0)
            return null;

        string? packageName = owner.Output.Split((char)10,
                StringSplitOptions.RemoveEmptyEntries)
            .Select(line =>
            {
                int separator = line.IndexOf(": ", StringComparison.Ordinal);
                return separator > 0 ? line[..separator].Trim() : null;
            })
            .FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));

        if (string.IsNullOrWhiteSpace(packageName))
            return null;

        const string format = "-f=${binary:Package}\t${Version}\t${Maintainer}";
        var details = await RunAsync("dpkg-query",
            new[] { "-W", format, packageName }, cancellationToken);

        string version = "";
        string? publisher = null;
        bool versionVerified = details?.ExitCode == 0;

        if (versionVerified)
        {
            string[] fields = details!.Output.Trim().Split((char)9);
            if (fields.Length >= 2)
            {
                version = fields[1].Trim();
                if (fields.Length >= 3)
                    publisher = fields[2].Trim();
            }
            else
                versionVerified = false;
        }

        return BuildIdentity("dpkg", packageName, version, publisher,
            path, versionVerified,
            versionVerified ? null : "Package ownership confirmed, but version query failed.");
    }

    private static async Task<DriverPackageIdentity?> DetectRpmAsync(
        string path, CancellationToken cancellationToken)
    {
        const string format = "%{NAME}\t%{VERSION}-%{RELEASE}\t%{VENDOR}";
        var result = await RunAsync("rpm",
            new[] { "-qf", "--qf", format, path }, cancellationToken);

        if (result == null || result.ExitCode != 0)
            return null;

        string[] fields = result.Output.Trim().Split((char)9);
        if (fields.Length < 2 || string.IsNullOrWhiteSpace(fields[0]))
            return null;

        string? publisher = fields.Length >= 3 ? fields[2].Trim() : null;
        string version = fields[1].Trim();

        return BuildIdentity("rpm", fields[0].Trim(), version, publisher,
            path, !string.IsNullOrWhiteSpace(version),
            string.IsNullOrWhiteSpace(version) ? "RPM version could not be read." : null);
    }

    private static DriverPackageIdentity BuildIdentity(
        string manager,
        string packageName,
        string version,
        string? publisher,
        string libraryPath,
        bool versionVerified,
        string? error)
    {
        string displayName = GetDisplayName(packageName, publisher);

        return new DriverPackageIdentity(
            manager, packageName, version, publisher, displayName,
            libraryPath, true, versionVerified, error);
    }

    private static string GetDisplayName(string packageName, string? publisher)
    {
        if (packageName.Contains("amdonly-gaming", StringComparison.OrdinalIgnoreCase))
            return "AMDonly Gaming";

        if (packageName.Contains("cachyos", StringComparison.OrdinalIgnoreCase) ||
            publisher?.Contains("CachyOS", StringComparison.OrdinalIgnoreCase) == true)
            return "CachyOS";

        if (packageName.StartsWith("mesa", StringComparison.OrdinalIgnoreCase) ||
            packageName.StartsWith("vulkan-radeon", StringComparison.OrdinalIgnoreCase))
            return "Mesa";

        if (!string.IsNullOrWhiteSpace(publisher) &&
            !publisher.Equals("Unknown Packager", StringComparison.OrdinalIgnoreCase))
            return publisher;

        return packageName;
    }

    private static string? ReadPacmanField(string output, string field)
    {
        string prefix = field + " :";

        foreach (string line in output.Split((char)10))
        {
            string trimmed = line.Trim();
            if (trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return trimmed[prefix.Length..].Trim();
        }

        return null;
    }

    private static bool HasCommand(string command)
    {
        string? path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(path))
            return false;

        return path.Split(Path.PathSeparator)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Any(dir => File.Exists(Path.Combine(dir, command)));
    }

    private static async Task<CommandResult?> RunAsync(
        string command,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        using var process = new Process();
        process.StartInfo = new ProcessStartInfo
        {
            FileName = command,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        foreach (string argument in arguments)
            process.StartInfo.ArgumentList.Add(argument);

        try
        {
            if (!process.Start())
                return null;

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(CommandTimeout);

            var stdoutTask = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var stderrTask = process.StandardError.ReadToEndAsync(timeout.Token);

            await process.WaitForExitAsync(timeout.Token);

            return new CommandResult(
                process.ExitCode,
                await stdoutTask,
                await stderrTask);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch { }

            if (cancellationToken.IsCancellationRequested)
                throw;

            return null;
        }
        catch
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch { }

            return null;
        }
    }
}
