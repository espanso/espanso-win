using Espanso.UI.Core.Search;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using CoreVirtualKeyStates = Windows.UI.Core.CoreVirtualKeyStates;

namespace Espanso.UI.Search;

public sealed partial class SearchWindow : Window
{
    private const int WidthInDips = 680;
    private const int HeightInDips = 480;

    private bool _wasActivated;
    private bool _isClosing;

    public SearchWindow(SearchViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        PopupWindow.Setup(this, hasTitleBar: false);
        PopupWindow.ResizeAndCenter(this, WidthInDips, HeightInDips);
        ViewModel.CloseRequested += (_, _) => CloseOnce();
        Activated += OnActivated;
        Closed += (_, _) => _isClosing = true;
    }

    public SearchViewModel ViewModel { get; }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        SearchBox.Focus(FocusState.Programmatic);
        PopupWindow.BringToForeground(this);
    }

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState != WindowActivationState.Deactivated)
        {
            _wasActivated = true;
        }
        else if (_wasActivated)
        {
            // Like modulo, losing the focus cancels the search.
            CloseOnce();
        }
    }

    // Closing the window deactivates it, which would close it again.
    private void CloseOnce()
    {
        if (!_isClosing)
        {
            _isClosing = true;
            Close();
        }
    }

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        e.Handled = true;
        switch (e.Key)
        {
            case VirtualKey.Escape:
                ViewModel.Cancel();
                break;

            case VirtualKey.Enter:
                ViewModel.Submit();
                break;

            case VirtualKey.Down:
            case VirtualKey.N when IsDown(VirtualKey.Control):
            case VirtualKey.Tab when !IsDown(VirtualKey.Shift):
                ViewModel.SelectNext();
                break;

            case VirtualKey.Up:
            case VirtualKey.P when IsDown(VirtualKey.Control):
            case VirtualKey.Tab:
                ViewModel.SelectPrevious();
                break;

            case >= VirtualKey.Number1 and <= VirtualKey.Number9
                when IsDown(VirtualKey.Menu) && !IsDown(VirtualKey.Control): // AltGr is Ctrl+Alt
                ViewModel.Submit(e.Key - VirtualKey.Number1);
                break;

            default:
                e.Handled = false;
                break;
        }
    }

    private static bool IsDown(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ResultList.SelectedItem is { } item)
        {
            ResultList.ScrollIntoView(item);
        }
    }

    private void OnResultDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        // The event also comes from the scroll bar and the empty space.
        var element = e.OriginalSource as DependencyObject;
        while (element is not null and not ListViewItem)
        {
            element = VisualTreeHelper.GetParent(element);
        }

        if (element is ListViewItem container)
        {
            ViewModel.Submit(ResultList.IndexFromContainer(container));
        }
    }
}
