using Espanso.UI.Core.Management;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Espanso.UI.Management;

public sealed partial class DiagnosticsPage : UserControl
{
    public DiagnosticsPage(DiagnosticsViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public DiagnosticsViewModel ViewModel { get; }

    // Each time that the page is shown.
    private async void OnLoaded(object sender, RoutedEventArgs e) => await LoadAsync();

    private async void OnRefreshClick(object sender, RoutedEventArgs e) => await LoadAsync();

    private async Task LoadAsync()
    {
        await ViewModel.LoadAsync();
        if (ViewModel.LogLines.Count > 0)
        {
            // The last lines are the interesting ones.
            LogList.UpdateLayout();
            LogList.ScrollIntoView(ViewModel.LogLines[^1]);
        }
    }

    private void OnOpenFolderClick(object sender, RoutedEventArgs e) => Shell.Open(ViewModel.ConfigFolder!);

    private async void OnCopyClick(object sender, RoutedEventArgs e)
    {
        Shell.Copy(ViewModel.Report);
        CopyButton.Content = "Copied";
        await Task.Delay(TimeSpan.FromSeconds(2));
        CopyButton.Content = "Copy diagnostics";
    }
}
