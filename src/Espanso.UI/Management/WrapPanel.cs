using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Espanso.UI.Management;

/// <summary>Places its children one after the other, and continues below when they don't fit.</summary>
internal sealed partial class WrapPanel : Panel
{
    private const double Spacing = 6;

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children)
        {
            child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        }

        return Place(availableSize.Width, arrange: false);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Place(finalSize.Width, arrange: true);
        return finalSize;
    }

    /// <summary>Returns the size that all the children need.</summary>
    private Size Place(double availableWidth, bool arrange)
    {
        double x = 0, y = 0, lineHeight = 0, width = 0;
        foreach (var child in Children)
        {
            var size = child.DesiredSize;
            if (x > 0 && x + size.Width > availableWidth)
            {
                x = 0;
                y += lineHeight + Spacing;
                lineHeight = 0;
            }

            if (arrange)
            {
                child.Arrange(new Rect(new Point(x, y), size));
            }

            width = Math.Max(width, x + size.Width);
            x += size.Width + Spacing;
            lineHeight = Math.Max(lineHeight, size.Height);
        }

        return new Size(width, y + lineHeight);
    }
}
