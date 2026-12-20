using Microsoft.UI.Xaml;

namespace Espanso.UI;

public partial class App : Application
{
    private readonly Func<Window> _createWindow;
    private Window? _window;

    public App(Func<Window> createWindow)
    {
        _createWindow = createWindow;
        InitializeComponent();
        UnhandledException += (_, e) => StandardError.WriteLine($"espanso-ui: {e.Exception}");
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = _createWindow();
        _window.AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "logo.ico"));
        _window.Activate();
    }
}
