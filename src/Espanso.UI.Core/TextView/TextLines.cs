namespace Espanso.UI.Core.TextView;

/// <summary>
/// A line of the text. Not a string or a record: if two items are equal, the list confuses them, and
/// hangs when a screen reader goes through it.
/// </summary>
public sealed class TextLine(string text)
{
    public string Text { get; } = text;

    /// <summary>What screen readers announce for this item.</summary>
    public override string ToString() => Text;
}

/// <summary>A text as a list of lines, so that the window only has to create the visible ones.</summary>
public sealed class TextLines
{
    public TextLines(string text)
    {
        Lines = [.. text.Split('\n').Select(line => new TextLine(line.TrimEnd('\r')))];
        if (Lines[^1].Text.Length == 0)
        {
            Lines.RemoveAt(Lines.Count - 1); // What follows the last line break isn't a line.
        }
    }

    /// <summary>A list, and not an interface, because NativeAOT has to know the type.</summary>
    public List<TextLine> Lines { get; }

    /// <summary>Joins the lines in some ranges, in the order of the text. Both ends are included.</summary>
    public string Join(IEnumerable<(int First, int Last)> ranges) => string.Join(
        Environment.NewLine,
        ranges.OrderBy(range => range.First).SelectMany(range => Lines[range.First..(range.Last + 1)]).Select(line => line.Text));
}
