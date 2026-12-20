using Espanso.UI.Core.Management;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;

namespace Espanso.UI.Management;

public sealed partial class MatchesPage : UserControl
{
    public MatchesPage(MatchesViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(viewModel.Selected))
            {
                UpdateSource();
            }
        };
        UpdateSource();
    }

    public MatchesViewModel ViewModel { get; }

    private void OnMatchSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (MatchList.SelectedItem is { } item)
        {
            MatchList.ScrollIntoView(item);
        }
    }

    private void OnActualThemeChanged(FrameworkElement sender, object args) => UpdateSource();

    /// <summary>Writes the YAML of the selected match with its colors.</summary>
    private void UpdateSource()
    {
        SourceText.Inlines.Clear();
        if (ViewModel.Selected is not { } match)
        {
            return;
        }

        if (!match.HasSource)
        {
            SourceText.Text = match.SourceOrReason;
            return;
        }

        foreach (var part in YamlHighlighter.Split(match.Source))
        {
            var run = new Run { Text = part.Text };
            var color = part.Kind switch
            {
                YamlPartKind.Key => KeyColor,
                YamlPartKind.Text => TextColor,
                YamlPartKind.Literal => LiteralColor,
                YamlPartKind.Comment => CommentColor,
                _ => null,
            };
            if (color is not null)
            {
                run.Foreground = color.Foreground;
            }

            SourceText.Inlines.Add(run);
        }
    }

    private void OnModeChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        var showSource = sender.SelectedItem == SourceMode;
        SourceView.Visibility = showSource ? Visibility.Visible : Visibility.Collapsed;
        DetailsView.Visibility = showSource ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnOpenFileClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.Selected is { HasSource: true } match)
        {
            Shell.Open(match.FilePath);
        }
    }
}
