using System.ComponentModel;
using System.Diagnostics;
using Espanso.UI.Core.Troubleshoot;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Espanso.UI.Troubleshoot;

// Esc doesn't close this window, because that can also stop espanso.
public sealed partial class TroubleshootWindow : Window
{
    private const int WidthInDips = 760;
    private const int HeightInDips = 520;

    public TroubleshootWindow(TroubleshootViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        PopupWindow.SetupRegular(this, AppTitleBar);
        PopupWindow.ResizeAndCenter(this, WidthInDips, HeightInDips);
    }

    public TroubleshootViewModel ViewModel { get; }

    private void OnLoaded(object sender, RoutedEventArgs e) => PopupWindow.BringToForeground(this);

    private void OnOpenFileClick(object sender, RoutedEventArgs e) => Open((string)((Button)sender).Tag);

    private void OnOpenFolderClick(object sender, RoutedEventArgs e) => Open(ViewModel.ConfigFolder!);

    private void OnDontShowAgainClick(object sender, RoutedEventArgs e) =>
        ViewModel.DontShowAgain = ((CheckBox)sender).IsChecked == true;

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private static void Open(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
        }
        catch (Win32Exception e)
        {
            StandardError.WriteLine($"espanso-ui: unable to open '{path}': {e.Message}");
            if (File.Exists(path))
            {
                // Many computers have no app for .yml files.
                Process.Start("notepad.exe", [path]).Dispose();
            }
        }
    }
}
