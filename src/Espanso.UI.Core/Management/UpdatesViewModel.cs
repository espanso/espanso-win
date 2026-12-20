using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Espanso.UI.Core.Backend;
using Espanso.UI.Core.Updates;

namespace Espanso.UI.Core.Management;

public sealed partial class UpdatesViewModel : ObservableObject
{
    private readonly IUpdater _updater;
    private bool _isEnabled;

    public UpdatesViewModel(IUpdater updater)
    {
        _updater = updater;
        _isEnabled = updater.State.IsEnabled;
        Refresh();
    }

    /// <summary>Raised when the installer started, and the window has to close.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>The version that can be installed, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAvailable), nameof(Title), nameof(Message), nameof(CanInstall))]
    public partial Release? Available { get; private set; }

    public bool IsAvailable => Available is not null;

    public string Title => $"Espanso UI {Available?.Version} is available";

    /// <summary>Whether it can be installed from here. If not, the user has to download it.</summary>
    public bool CanInstall => _updater.IsInstalled && Available?.DownloadUrl is not null;

    public string Message => CanInstall
        ? "Espanso will stop for a moment while it is installed. Your configuration is kept."
        : "Download it from the release page.";

    /// <summary>The result of the last check.</summary>
    [ObservableProperty]
    public partial string Status { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string Error { get; private set; } = "";

    public bool HasError => Error.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsChecking { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsInstalling { get; private set; }

    public bool IsIdle => !IsChecking && !IsInstalling;

    /// <summary>How much was downloaded, from 0 to 100.</summary>
    [ObservableProperty]
    public partial double Progress { get; private set; }

    /// <summary>Whether to check for updates without being asked.</summary>
    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (value == _isEnabled)
            {
                return;
            }

            try
            {
                _updater.SetEnabled(value);
                _isEnabled = value;
                Error = "";
            }
            catch (BackendException e)
            {
                Error = e.Message;
            }

            OnPropertyChanged();
            Refresh();
        }
    }

    /// <summary>Checks if it wasn't done today. It isn't important for the user if it fails.</summary>
    public async Task CheckIfDueAsync()
    {
        if (_updater.IsCheckDue)
        {
            await CheckAsync();
            Error = "";
        }
    }

    /// <summary>Checks now, also if the user turned off the automatic checks.</summary>
    public async Task CheckAsync()
    {
        if (!IsIdle)
        {
            return;
        }

        IsChecking = true;
        Status = "Checking…";
        Error = "";
        try
        {
            await _updater.CheckAsync();
        }
        catch (BackendException e)
        {
            Error = e.Message;
        }

        IsChecking = false;
        Refresh();
    }

    public async Task InstallAsync()
    {
        if (!IsIdle || Available is not { } release)
        {
            return;
        }

        IsInstalling = true;
        Progress = 0;
        Error = "";
        try
        {
            await _updater.InstallAsync(release, new Progress<double>(value => Progress = value * 100));
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
        catch (BackendException e)
        {
            Error = e.Message;
        }

        IsInstalling = false;
    }

    private void Refresh()
    {
        Available = _updater.Available;
        Status = _updater.State.LastCheck is not { } lastCheck ? "Not checked yet."
            : $"{(IsAvailable ? $"Version {Available!.Version} is available." : "You have the latest version.")} Last checked: {lastCheck.ToLocalTime().ToString("g", CultureInfo.CurrentCulture)}.";
    }
}
