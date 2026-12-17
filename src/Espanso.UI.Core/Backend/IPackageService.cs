namespace Espanso.UI.Core.Backend;

/// <summary>Manages installed espanso packages.</summary>
public interface IPackageService
{
    Task<IReadOnlyList<PackageInfo>> GetInstalledAsync(CancellationToken cancellationToken = default);

    Task InstallAsync(string name, CancellationToken cancellationToken = default);

    Task UninstallAsync(string name, CancellationToken cancellationToken = default);
}

public sealed record PackageInfo(string Name, string Version);
