using YamlDotNet.RepresentationModel;

namespace Espanso.UI.Core.Backend;

public sealed class PackageService(EspansoPaths paths, IEspansoCli cli) : IPackageService
{
    // espanso can have to download the index of the hub, and then the package.
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(5);

    // Not with "espanso package list": it doesn't say the title or the description, and each time it
    // also writes the list to the log.
    public Task<IReadOnlyList<PackageInfo>> GetInstalledAsync(CancellationToken cancellationToken = default) =>
        Task.Run<IReadOnlyList<PackageInfo>>(ReadAll, cancellationToken);

    public Task InstallAsync(string name, CancellationToken cancellationToken = default) =>
        RunAsync("install", name, cancellationToken);

    public Task UninstallAsync(string name, CancellationToken cancellationToken = default) =>
        RunAsync("uninstall", name, cancellationToken);

    private async Task RunAsync(string command, string name, CancellationToken cancellationToken)
    {
        // It must not be another option of the command, or a path.
        if (name.Length == 0 || name.StartsWith('-') || name.StartsWith('.') || name.AsSpan().ContainsAny(@" /\:"))
        {
            throw new BackendException($"'{name}' isn't the name of a package.");
        }

        var result = await cli.RunAsync(["package", command, name], Timeout, cancellationToken);
        if (result.ExitCode != 0)
        {
            var error = result.Error.Trim();
            throw new BackendException(error.Length > 0 ? error : $"espanso can't {command} '{name}'.");
        }
    }

    private List<PackageInfo> ReadAll() => Directory.Exists(paths.Packages)
        ? [.. Directory.EnumerateDirectories(paths.Packages).Order(StringComparer.OrdinalIgnoreCase).Select(Read)]
        : [];

    private static PackageInfo Read(string folder)
    {
        var name = Path.GetFileName(folder);
        if (ReadYaml(folder, "_manifest.yml") is not YamlMappingNode manifest)
        {
            return new PackageInfo(name, null);
        }

        // The source is "hub", or a "git" mapping that can be written as a tag or as a key.
        var source = ReadYaml(folder, "_pkgsource.yml") as YamlMappingNode;
        return new PackageInfo(name, manifest.GetText("version"))
        {
            Title = manifest.GetText("title"),
            Description = manifest.GetText("description"),
            Author = manifest.GetText("author"),
            Repository = (source?.Get("git") as YamlMappingNode ?? source)?.GetText("repo_url"),
        };
    }

    private static YamlNode? ReadYaml(string folder, string file)
    {
        try
        {
            return YamlFile.Read(Path.Combine(folder, file)).Root;
        }
        catch (BackendException)
        {
            return null; // It can still be uninstalled.
        }
    }
}
