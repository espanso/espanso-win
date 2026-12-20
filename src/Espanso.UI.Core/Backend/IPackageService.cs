namespace Espanso.UI.Core.Backend;

/// <summary>Manages installed espanso packages.</summary>
public interface IPackageService
{
    Task<IReadOnlyList<PackageInfo>> GetInstalledAsync(CancellationToken cancellationToken = default);

    /// <exception cref="BackendException">espanso can't install it.</exception>
    Task InstallAsync(string name, CancellationToken cancellationToken = default);

    /// <exception cref="BackendException">espanso can't uninstall it.</exception>
    Task UninstallAsync(string name, CancellationToken cancellationToken = default);
}

/// <param name="Name">The name of its folder, which is what espanso uses to uninstall it.</param>
/// <param name="Version">Null for packages of old versions of espanso, which have no details.</param>
public sealed record PackageInfo(string Name, string? Version)
{
    public string? Title { get; init; }

    public string? Description { get; init; }

    public string? Author { get; init; }

    /// <summary>URL of its repository, or null if it's from the hub.</summary>
    public string? Repository { get; init; }
}
