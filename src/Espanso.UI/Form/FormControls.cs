using Espanso.UI.Core.Form;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Espanso.UI.Form;

/// <summary>Creates the control for each type of field, and keeps the field up to date with it.</summary>
internal static class FormControls
{
    private const double MinFieldWidth = 160;
    private const double MinLargeFieldWidth = 280;
    private const double LargeFieldHeight = 120;

    public static Control Create(FormField field)
    {
        Control control = field switch
        {
            TextField text => CreateText(text),
            ChoiceField choice => CreateChoice(choice),
            ListField list => CreateList(list),
            _ => throw new InvalidOperationException("unhandled field"),
        };

        control.HorizontalAlignment = HorizontalAlignment.Stretch;
        control.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(control, field.Name);
        return control;
    }

    private static TextBox CreateText(TextField field)
    {
        // AcceptsReturn goes before the text, because a single-line box cuts it at the first line.
        var box = new TextBox { AcceptsReturn = field.IsMultiline, MinWidth = MinFieldWidth };
        if (field.IsMultiline)
        {
            box.MinWidth = MinLargeFieldWidth;
            box.Height = LargeFieldHeight;
            box.TextWrapping = TextWrapping.Wrap;
            ScrollViewer.SetVerticalScrollBarVisibility(box, ScrollBarVisibility.Auto);
        }

        box.Text = field.Text;
        box.TextChanged += (_, _) => field.Text = box.Text;
        return box;
    }

    private static ComboBox CreateChoice(ChoiceField field)
    {
        var box = new ComboBox { MinWidth = MinFieldWidth };
        foreach (var value in field.Values)
        {
            box.Items.Add(value);
        }

        box.SelectedIndex = field.SelectedIndex;
        box.SelectionChanged += (_, _) => field.SelectedIndex = box.SelectedIndex;
        return box;
    }

    private static ListView CreateList(ListField field)
    {
        var list = new ListView
        {
            MinWidth = MinLargeFieldWidth,
            MaxHeight = LargeFieldHeight,
            SelectionMode = ListViewSelectionMode.Multiple,
        };

        // Explicit items, so that the index of each one is known even if some values are repeated.
        var items = field.Values.Select(value => new ListViewItem { Content = value }).ToList();
        foreach (var item in items)
        {
            list.Items.Add(item);
        }

        foreach (var index in field.SelectedIndices)
        {
            list.SelectedItems.Add(items[index]);
        }

        list.SelectionChanged += (_, e) =>
        {
            foreach (var item in e.RemovedItems)
            {
                field.SelectedIndices.Remove(items.IndexOf((ListViewItem)item));
            }

            foreach (var item in e.AddedItems)
            {
                field.SelectedIndices.Add(items.IndexOf((ListViewItem)item));
            }
        };
        return list;
    }
}
