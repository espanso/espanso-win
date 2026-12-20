using Espanso.UI.Core.TextView;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using CoreVirtualKeyStates = Windows.UI.Core.CoreVirtualKeyStates;

namespace Espanso.UI.TextView;

public sealed partial class TextViewWindow : Window
{
    private const int WidthInDips = 800;
    private const int HeightInDips = 560;

    private readonly string _text;
    private readonly TextLines _lines;

    public TextViewWindow(string title, string text)
    {
        _text = text;
        _lines = new TextLines(text);
        InitializeComponent();

        Title = title;
        AppTitleBar.Title = title;
        LineList.ItemsSource = _lines.Lines;
        PopupWindow.SetupRegular(this, AppTitleBar);
        PopupWindow.ResizeAndCenter(this, WidthInDips, HeightInDips);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        LineList.Focus(FocusState.Programmatic);
        PopupWindow.BringToForeground(this);
    }

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Escape:
                e.Handled = true;
                Close();
                break;

            case VirtualKey.C when InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control)
                .HasFlag(CoreVirtualKeyStates.Down):
                e.Handled = true;
                Copy();
                break;
        }
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var count = LineList.SelectedRanges.Sum(range => (long)range.Length);
        CopyButton.Content = count switch
        {
            0 => "Copy all",
            1 => "Copy 1 line",
            _ => $"Copy {count} lines",
        };
    }

    private void OnCopyClick(object sender, RoutedEventArgs e) => Copy();

    /// <summary>Copies the selected lines, or the whole text if there are none.</summary>
    private void Copy()
    {
        var ranges = LineList.SelectedRanges;
        var data = new DataPackage();
        data.SetText(ranges.Count == 0
            ? _text
            : _lines.Join(ranges.Select(range => (range.FirstIndex, range.LastIndex))));
        Clipboard.SetContent(data);
        Clipboard.Flush(); // Otherwise, the text is lost when the window is closed.
        CopyButton.Content = "Copied";
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
