namespace Espanso.UI.Core.Backend.Mocks;

public sealed class MockPackageService : IPackageService
{
    private readonly List<PackageInfo> _installed = [new("basic-emojis", "0.1.0")];

    public Task<IReadOnlyList<PackageInfo>> GetInstalledAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PackageInfo>>([.. _installed]);

    public Task InstallAsync(string name, CancellationToken cancellationToken = default)
    {
        if (!_installed.Exists(package => package.Name == name))
        {
            _installed.Add(new PackageInfo(name, "0.1.0"));
        }

        return Task.CompletedTask;
    }

    public Task UninstallAsync(string name, CancellationToken cancellationToken = default)
    {
        _installed.RemoveAll(package => package.Name == name);
        return Task.CompletedTask;
    }
}
