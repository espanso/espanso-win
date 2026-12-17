using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Espanso.UI.Form;

/// <summary>
/// Places the text and the fields of a row one after the other, and continues below when they don't
/// fit. The fields need at least their MinWidth, and share the space that is left in their line.
/// </summary>
internal sealed partial class FormRowPanel : Panel
{
    private const double Spacing = 8;

    private readonly List<Line> _lines = [];

    protected override Size MeasureOverride(Size availableSize)
    {
        _lines.Clear();
        var line = new Line();
        foreach (var child in Children)
        {
            var width = IsField(child) ? ((FrameworkElement)child).MinWidth : double.PositiveInfinity;
            child.Measure(new Size(Math.Min(width, availableSize.Width), double.PositiveInfinity));

            var childWidth = WidthOf(child);
            if (line.Children.Count > 0 && line.Width + Spacing + childWidth > availableSize.Width)
            {
                _lines.Add(line);
                line = new Line();
            }

            line.Width += childWidth + (line.Children.Count > 0 ? Spacing : 0);
            line.Children.Add(child);
        }

        _lines.Add(line);

        foreach (var current in _lines)
        {
            var extra = ExtraWidth(current, availableSize.Width);
            foreach (var child in current.Children)
            {
                if (extra > 0 && IsField(child))
                {
                    child.Measure(new Size(WidthOf(child) + extra, double.PositiveInfinity));
                }

                current.Height = Math.Max(current.Height, child.DesiredSize.Height);
            }
        }

        // Not the width with the extra space, so that the window can be as narrow as possible.
        return new Size(_lines.Max(l => l.Width), _lines.Sum(l => l.Height) + (Spacing * (_lines.Count - 1)));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double y = 0;
        foreach (var line in _lines)
        {
            double x = 0;
            var extra = ExtraWidth(line, finalSize.Width);
            foreach (var child in line.Children)
            {
                var width = Math.Min(WidthOf(child), finalSize.Width) + (IsField(child) ? extra : 0);
                child.Arrange(new Rect(x, y, width, line.Height));
                x += width + Spacing;
            }

            y += line.Height + Spacing;
        }

        return finalSize;
    }

    private static bool IsField(UIElement child) => child is not TextBlock;

    /// <summary>The width of a child before sharing the extra space.</summary>
    private static double WidthOf(UIElement child) =>
        IsField(child) ? ((FrameworkElement)child).MinWidth : child.DesiredSize.Width;

    /// <summary>How much wider than its minimum each field of the line can be.</summary>
    private static double ExtraWidth(Line line, double width)
    {
        var fields = line.Children.Count(IsField);
        return fields > 0 && double.IsFinite(width) ? Math.Max(0, (width - line.Width) / fields) : 0;
    }

    private sealed class Line
    {
        public List<UIElement> Children { get; } = [];

        public double Width { get; set; }

        public double Height { get; set; }
    }
}
