using Espanso.UI.Core.Backend;
using Espanso.UI.Core.Management;
using Espanso.UI.Management;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Espanso.UI;

/// <summary>The management window.</summary>
public sealed partial class MainWindow : Window
{
    private const int WidthInDips = 1120;
    private const int HeightInDips = 720;
    private const int StatusSpacing = 8;
    private static readonly TimeSpan WatcherDelay = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan StatusInterval = TimeSpan.FromSeconds(5);

    private readonly string? _configFolder;
    private readonly DispatcherTimer _statusTimer = new() { Interval = StatusInterval };
    private ConfigWatcher? _watcher;

    // Created the first time they are shown. They keep their state while another one is shown.
    private MatchesPage? _matches;
    private PackagesPage? _packages;
    private DiagnosticsPage? _diagnostics;
    private SettingsPage? _settings;

    /// <param name="viewModel">The state of the window.</param>
    /// <param name="configFolder">The folder to watch for changes, or null if there is none.</param>
    public MainWindow(MainViewModel viewModel, string? configFolder)
    {
        ViewModel = viewModel;
        _configFolder = configFolder;
        InitializeComponent();

        PopupWindow.SetupRegular(this, AppTitleBar);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        PopupWindow.ResizeAndCenter(this, WidthInDips, HeightInDips);
        _statusTimer.Tick += async (_, _) => await ViewModel.UpdateStatusAsync();
        ViewModel.Updates.CloseRequested += (_, _) => Close();
        Closed += OnClosed;
    }

    public MainViewModel ViewModel { get; }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        PlaceStatus();
        Content.XamlRoot.Changed += (_, _) => PlaceStatus(); // The scale can change with the display.
        Navigation.SelectedItem = MatchesItem;
        _statusTimer.Start();
        if (_configFolder is not null)
        {
            // Before the first load, so that no change is lost.
            _watcher = new ConfigWatcher(
                _configFolder, () => DispatcherQueue.TryEnqueue(async () => await ViewModel.LoadConfigAsync()), WatcherDelay);
        }

        await Task.WhenAll(ViewModel.UpdateStatusAsync(), ViewModel.LoadConfigAsync(), ViewModel.Updates.CheckIfDueAsync());
    }

    /// <summary>Puts the status just before the buttons of the window.</summary>
    private void PlaceStatus() => StatusPill.Margin = new Thickness(
        0, 0, (AppWindow.TitleBar.RightInset / Content.XamlRoot.RasterizationScale) + StatusSpacing, 0);

    private void OnClosed(object sender, WindowEventArgs args)
    {
        _statusTimer.Stop();
        _watcher?.Dispose();
    }

    private async void OnStartClick(object sender, RoutedEventArgs e) => await ViewModel.StartAsync();

    private async void OnUpdateClick(object sender, RoutedEventArgs e) => await ViewModel.Updates.InstallAsync();

    private void OnOpenReleaseClick(object sender, RoutedEventArgs e) => Shell.Open(ViewModel.Updates.Available!.PageUrl);

    private void OnPaneToggleRequested(TitleBar sender, object args) =>
        Navigation.IsPaneOpen = !Navigation.IsPaneOpen;

    private void OnNavigationSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        var item = args.SelectedItemContainer;
        Navigation.Content =
            item == PackagesItem ? _packages ??= new PackagesPage(ViewModel.Packages)
            : item == DiagnosticsItem ? _diagnostics ??= new DiagnosticsPage(ViewModel.Diagnostics)
            : item == SettingsItem ? _settings ??= new SettingsPage(ViewModel.Settings, ViewModel.Updates)
            : _matches ??= new MatchesPage(ViewModel.Matches);
    }
}
