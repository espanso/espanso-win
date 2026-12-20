using CommunityToolkit.Mvvm.ComponentModel;
using Espanso.UI.Core.Backend;

namespace Espanso.UI.Core.Management;

public sealed partial class PackagesViewModel(IPackageService service) : ObservableObject
{
    /// <summary>A list, and not an interface, because NativeAOT has to know the type.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial List<PackageItem> Packages { get; private set; } = [];

    public bool IsEmpty => Packages.Count == 0;

    /// <summary>The package to install.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInstall))]
    public partial string NewName { get; set; } = "";

    /// <summary>Whether espanso is installing or uninstalling.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle), nameof(CanInstall))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    public bool CanInstall => IsIdle && !string.IsNullOrWhiteSpace(NewName);

    /// <summary>The last thing that worked, or an empty string.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; private set; } = "";

    public bool HasMessage => Message.Length > 0;

    /// <summary>Why the last thing failed, or an empty string.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string Error { get; private set; } = "";

    public bool HasError => Error.Length > 0;

    public async Task LoadAsync()
    {
        try
        {
            Packages = [.. (await service.GetInstalledAsync()).Select(package => new PackageItem(package))];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Packages = [];
            Error = e.Message;
        }
    }

    public async Task InstallAsync()
    {
        var name = NewName.Trim();
        if (CanInstall && await RunAsync(() => service.InstallAsync(name), $"Installed {name}."))
        {
            NewName = "";
        }
    }

    public async Task UninstallAsync(PackageItem package)
    {
        if (IsIdle)
        {
            await RunAsync(() => service.UninstallAsync(package.Name), $"Uninstalled {package.Name}.");
        }
    }

    private async Task<bool> RunAsync(Func<Task> action, string message)
    {
        Message = "";
        Error = "";
        IsBusy = true;
        try
        {
            await action();
            Message = message;
            return true;
        }
        catch (BackendException e)
        {
            Error = e.Message;
            return false;
        }
        finally
        {
            await LoadAsync();
            IsBusy = false;
        }
    }
}

public sealed class PackageItem(PackageInfo package)
{
    public string Name { get; } = package.Name;

    public string Title { get; } = package.Title ?? package.Name;

    /// <summary>Its name, version, author and origin.</summary>
    public string Details { get; } = package.Version is null
        ? "Without details"
        : string.Join("  ·  ", new[]
        {
            package.Name, package.Version, package.Author is null ? null : $"by {package.Author}", package.Repository ?? "Espanso Hub",
        }.OfType<string>());

    public string Description { get; } = package.Description ?? "";

    public bool HasDescription => Description.Length > 0;

    public string UninstallName => $"Uninstall {Name}";
}
