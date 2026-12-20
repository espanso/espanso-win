using Espanso.UI.Core.Tray;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using Windows.Graphics;
using Windows.System;

namespace Espanso.UI.Tray;

/// <summary>The menu of the tray icon, which belongs to espanso.</summary>
public sealed partial class TrayWindow : Window
{
    private const int WidthInDips = 300;
    private const int InitialHeightInDips = 340;

    private readonly PointInt32 _cursor;
    private bool _wasActivated;
    private bool _isClosing;

    /// <param name="viewModel">The state of the flyout.</param>
    /// <param name="cursor">Where the user clicked the icon.</param>
    public TrayWindow(TrayViewModel viewModel, PointInt32 cursor)
    {
        ViewModel = viewModel;
        _cursor = cursor;
        InitializeComponent();

        PopupWindow.Setup(this, hasTitleBar: false);
        PopupWindow.ResizeNear(this, cursor, WidthInDips, InitialHeightInDips);
        ViewModel.CloseRequested += (_, _) => CloseOnce();
        Activated += OnActivated;
        Closed += (_, _) => _isClosing = true;
    }

    public TrayViewModel ViewModel { get; }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // The height depends on the text size of the user.
        Root.Measure(new Size(WidthInDips, double.PositiveInfinity));
        PopupWindow.ResizeNear(this, _cursor, WidthInDips, Root.DesiredSize.Height);
        Root.InvalidateMeasure();
        EnabledSwitch.Focus(FocusState.Programmatic);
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
        FocusNavigationDirection? direction = e.Key switch
        {
            VirtualKey.Down => FocusNavigationDirection.Next,
            VirtualKey.Up => FocusNavigationDirection.Previous,
            _ => null,
        };

        if (direction is { } next)
        {
            e.Handled = true;
            FocusManager.TryMoveFocus(next, new FindNextElementOptions { SearchRoot = Root });
        }
        else if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            CloseOnce();
        }
    }

    private void OnOpenAppClick(object sender, RoutedEventArgs e)
    {
        // Before closing, because only the active app can open a window in front of the others.
        Shell.Open(Environment.ProcessPath!);
        CloseOnce();
    }
}
