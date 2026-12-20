using Espanso.UI.Core.Management;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Espanso.UI.Management;

public sealed partial class SettingsPage : UserControl
{
    public SettingsPage(SettingsViewModel viewModel, UpdatesViewModel updates)
    {
        ViewModel = viewModel;
        Updates = updates;
        InitializeComponent();
    }

    public SettingsViewModel ViewModel { get; }

    public UpdatesViewModel Updates { get; }

    private void OnTextKeyDown(object sender, KeyRoutedEventArgs e)
    {
        // It's also saved when the box loses the focus.
        if (e.Key == VirtualKey.Enter && sender is TextBox { Tag: SettingItem item } box)
        {
            item.Text = box.Text;
            e.Handled = true;
        }
    }

    private async void OnCheckUpdatesClick(object sender, RoutedEventArgs e) => await Updates.CheckAsync();

    private void OnOpenFileClick(object sender, RoutedEventArgs e) => Shell.Open(ViewModel.FilePath);
}
