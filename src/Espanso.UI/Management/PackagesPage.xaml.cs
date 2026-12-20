using Espanso.UI.Core.Management;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Espanso.UI.Management;

public sealed partial class PackagesPage : UserControl
{
    public PackagesPage(PackagesViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public PackagesViewModel ViewModel { get; }

    private async void OnInstallClick(object sender, RoutedEventArgs e) => await ViewModel.InstallAsync();

    private async void OnNameKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            await ViewModel.InstallAsync();
        }
    }

    private async void OnUninstallClick(object sender, RoutedEventArgs e)
    {
        var package = (PackageItem)((Button)sender).Tag;
        if (!ViewModel.IsIdle)
        {
            return;
        }

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"Uninstall {package.Title}?",
            Content = "Its matches will stop working, and any change that you made to its files will be lost.",
            PrimaryButtonText = "Uninstall",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            await ViewModel.UninstallAsync(package);
        }
    }
}
