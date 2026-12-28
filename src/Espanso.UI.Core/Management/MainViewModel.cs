using CommunityToolkit.Mvvm.ComponentModel;
using Espanso.UI.Core.Backend;
using Espanso.UI.Core.Suggest;
using Espanso.UI.Core.Updates;

namespace Espanso.UI.Core.Management;

/// <summary>The management window, with the view models of its pages.</summary>
public sealed partial class MainViewModel(
    IDaemonClient daemon,
    MatchesViewModel matches,
    PackagesViewModel packages,
    DiagnosticsViewModel diagnostics,
    SettingsViewModel settings,
    UpdatesViewModel updates) : ObservableObject
{
    public MatchesViewModel Matches { get; } = matches;

    public PackagesViewModel Packages { get; } = packages;

    public DiagnosticsViewModel Diagnostics { get; } = diagnostics;

    public SettingsViewModel Settings { get; } = settings;

    public UpdatesViewModel Updates { get; } = updates;

    /// <summary>Null until the first check.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status), nameof(IsStopped), nameof(HasStatus), nameof(CanStart))]
    public partial bool? IsRunning { get; private set; }

    public bool HasStatus => IsRunning is not null;

    public bool IsStopped => IsRunning == false;

    public string Status => IsStarting ? "Starting" : IsRunning == true ? "Running" : "Not running";

    /// <summary>Whether espanso was asked to start and doesn't run yet.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status), nameof(CanStart))]
    public partial bool IsStarting { get; private set; }

    public bool CanStart => IsStopped && !IsStarting;

    /// <summary>Why espanso didn't start the last time, or an empty string.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStartError))]
    public partial string StartError { get; private set; } = "";

    public bool HasStartError => StartError.Length > 0;

    public async Task UpdateStatusAsync()
    {
        IsRunning = await daemon.IsRunningAsync();
        if (IsRunning == true)
        {
            StartError = ""; // It was started some other way.
        }
    }

    public async Task StartAsync()
    {
        if (!CanStart)
        {
            return;
        }

        StartError = "";
        IsStarting = true;
        try
        {
            await daemon.StartAsync();
        }
        catch (BackendException e)
        {
            StartError = e.Message;
        }
        finally
        {
            IsStarting = false;
            await UpdateStatusAsync();
        }
    }

    /// <summary>Reads again everything that comes from the configuration files.</summary>
    public Task LoadConfigAsync() => Task.WhenAll(Matches.LoadAsync(), Packages.LoadAsync(), Settings.LoadAsync());

    /// <summary>Creates the view models for the espanso of this computer.</summary>
    /// <param name="uiFolder">Folder of the executable of the UI.</param>
    /// <param name="uiVersion">Version of the UI.</param>
    /// <param name="bundledEspanso">Version of the espanso that the installer of this UI includes.</param>
    /// <param name="createUpdater">Creates the updater, which saves its state in the folders of that espanso.</param>
    /// <param name="paths">The folders of that espanso.</param>
    public static MainViewModel Create(
        string uiFolder, string uiVersion, string bundledEspanso, Func<EspansoPaths, IUpdater> createUpdater, out EspansoPaths paths)
    {
        var executable = EspansoCli.FindExecutable(uiFolder, Environment.GetEnvironmentVariable("PATH"));
        paths = EspansoPaths.Find(Path.GetDirectoryName(executable) ?? uiFolder);
        var cli = new EspansoCli(executable);
        var daemon = new DaemonClient(paths, cli);
        return new MainViewModel(
            daemon,
            new MatchesViewModel(new MatchCatalog(paths, cli)),
            new PackagesViewModel(new PackageService(paths, cli)),
            new DiagnosticsViewModel(
                paths,
                executable,
                daemon,
                new LogSource(paths),
                uiVersion,
                bundledEspanso,
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)),
            new SettingsViewModel(new ConfigStore(paths), SuggestSettingsStore.For(paths)),
            new UpdatesViewModel(createUpdater(paths)));
    }
}
