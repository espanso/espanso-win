using Espanso.UI.ViewModels;
using Microsoft.UI.Xaml;

namespace Espanso.UI;

public partial class App : Application
{
    private MainWindow? _window;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow(new MainViewModel());
        _window.Activate();
    }
}
