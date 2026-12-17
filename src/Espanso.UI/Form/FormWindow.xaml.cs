using Espanso.UI.Core.Form;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using Windows.System;
using CoreVirtualKeyStates = Windows.UI.Core.CoreVirtualKeyStates;

namespace Espanso.UI.Form;

public sealed partial class FormWindow : Window
{
    private const double MinWindowWidth = 360;

    private readonly double _width;
    private Control? _firstField;

    public FormWindow(FormViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(DragArea);
        PopupWindow.Setup(this, hasTitleBar: true);

        foreach (var row in ViewModel.Rows)
        {
            RowList.Children.Add(CreateRow(row));
        }

        // The width has to be final before the first layout. When it changes later, WinUI doesn't
        // show the text that follows a field. The height needs the controls to be loaded.
        RowList.Measure(new Size(ViewModel.MaxWidth, double.PositiveInfinity));
        _width = Math.Min(Math.Max(Math.Ceiling(RowList.DesiredSize.Width), MinWindowWidth), ViewModel.MaxWidth);
        PopupWindow.ResizeAndCenter(this, _width, ViewModel.MaxHeight);

        UpdateHelpText(isMultiline: false);
        Root.GotFocus += (_, e) => UpdateHelpText(e.OriginalSource is TextBox { AcceptsReturn: true });
        ViewModel.CloseRequested += (_, _) => Close();
    }

    public FormViewModel ViewModel { get; }

    private FormRowPanel CreateRow(IReadOnlyList<FormToken> row)
    {
        var panel = new FormRowPanel();
        foreach (var token in row)
        {
            switch (token)
            {
                case FormToken.Text text:
                    panel.Children.Add(new TextBlock
                    {
                        Text = text.Value.Trim(),
                        TextWrapping = TextWrapping.Wrap,
                        VerticalAlignment = VerticalAlignment.Center,
                    });
                    break;

                case FormToken.Field field:
                    var control = FormControls.Create(ViewModel.GetField(field.Name));
                    _firstField ??= control;
                    panel.Children.Add(control);
                    break;
            }
        }

        return panel;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // One more pixel, so that rounding doesn't make the scroll bar appear.
        Root.Measure(new Size(_width, double.PositiveInfinity));
        PopupWindow.ResizeAndCenter(this, _width, Math.Min(Root.DesiredSize.Height + 1, ViewModel.MaxHeight));
        Root.InvalidateMeasure();
        _firstField?.Focus(FocusState.Programmatic);
        (_firstField as TextBox)?.SelectAll();
        PopupWindow.BringToForeground(this);
    }

    private void OnSubmitClick(object sender, RoutedEventArgs e) => ViewModel.Submit();

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var focused = FocusManager.GetFocusedElement(Root.XamlRoot);
        if (focused is ComboBoxItem or ComboBox { IsDropDownOpen: true })
        {
            return; // The keys are for the open drop-down.
        }

        switch (e.Key)
        {
            case VirtualKey.Escape:
                e.Handled = true;
                ViewModel.Cancel();
                break;

            case VirtualKey.Enter when focused is not TextBox { AcceptsReturn: true } || IsControlDown():
                e.Handled = true;
                // The Enter that chose the match in the search window could still be down.
                if (!e.KeyStatus.WasKeyDown)
                {
                    ViewModel.Submit();
                }

                break;
        }
    }

    private static bool IsControlDown() =>
        InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down);

    private void UpdateHelpText(bool isMultiline) =>
        HelpText.Text = isMultiline ? "Ctrl+Enter Submit    Esc Cancel" : "Enter Submit    Esc Cancel";
}
