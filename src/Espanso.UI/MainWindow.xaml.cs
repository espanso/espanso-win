using Espanso.UI.ViewModels;
using Microsoft.UI.Xaml;

namespace Espanso.UI;

public sealed partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public MainViewModel ViewModel { get; }
}
