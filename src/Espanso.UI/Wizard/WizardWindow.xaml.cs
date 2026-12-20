using Espanso.UI.Core.Wizard;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Espanso.UI.Wizard;

// Esc doesn't close this window, because then espanso wouldn't start.
public sealed partial class WizardWindow : Window
{
    private const int WidthInDips = 584;
    private const int HeightInDips = 540;

    public WizardWindow(WizardViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        viewModel.CloseRequested += (_, _) => Close();
        PopupWindow.SetupRegular(this, AppTitleBar);
        PopupWindow.ResizeAndCenter(this, WidthInDips, HeightInDips);
    }

    public WizardViewModel ViewModel { get; }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        FocusPage();
        PopupWindow.BringToForeground(this);
    }

    private async void OnContinueClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.ContinueAsync();
        FocusPage();
    }

    private void OnSkipClick(object sender, RoutedEventArgs e)
    {
        ViewModel.Skip();
        FocusPage();
    }

    // Disabled and hidden controls lose the focus. Also, screen readers read the new page with this.
    private void FocusPage()
    {
        if (ViewModel.IsCompleted)
        {
            return; // The window is closed.
        }

        Control control = ViewModel switch
        {
            { HasError: true } => ContinueButton,
            { IsAutoStart: true } => AutoStartBox,
            { IsAddToPath: true } => AddToPathBox,
            _ => ContinueButton,
        };
        // A page that was hidden until now needs a layout before it can have the focus.
        Content.UpdateLayout();
        control.Focus(FocusState.Programmatic);
    }
}
