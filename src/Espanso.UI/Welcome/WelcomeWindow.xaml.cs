using Espanso.UI.Core.Welcome;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using Windows.System;

namespace Espanso.UI.Welcome;

public sealed partial class WelcomeWindow : Window
{
    private const int WidthInDips = 460;
    private const int InitialHeightInDips = 500;

    public WelcomeWindow(WelcomeRequest request)
    {
        InitializeComponent();

        Heading.Text = request.IsAlreadyRunning ? "Espanso is already running!" : "Espanso is running!";
        PopupWindow.SetupRegular(this, AppTitleBar);
        PopupWindow.ResizeAndCenter(this, WidthInDips, InitialHeightInDips);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // The height depends on the text size of the user.
        Root.Measure(new Size(WidthInDips, double.PositiveInfinity));
        PopupWindow.ResizeAndCenter(this, WidthInDips, Root.DesiredSize.Height + 1);
        Root.InvalidateMeasure();
        TryBox.Focus(FocusState.Programmatic);
        PopupWindow.BringToForeground(this);
    }

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
