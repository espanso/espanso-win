using Espanso.UI.Core.TextView;

namespace Espanso.UI.Tests;

public class TextLinesTests
{
    [Theory]
    [InlineData("")]
    [InlineData("one", "one")]
    [InlineData("one\r\ntwo\n", "one", "two")]
    [InlineData("\none\n\n", "", "one", "")]
    public void Splits_the_text(string text, params string[] lines)
    {
        Assert.Equal(lines, new TextLines(text).Lines.Select(line => line.Text));
    }

    [Fact]
    public void Lines_with_the_same_text_are_different_items()
    {
        var lines = new TextLines("a\na").Lines;

        Assert.NotEqual(lines[0], lines[1]);
    }

    [Fact]
    public void Joins_the_selected_lines_in_the_order_of_the_text()
    {
        var text = new TextLines("a\nb\nc\nd\ne");

        Assert.Equal(string.Join(Environment.NewLine, "a", "b", "e"), text.Join([(4, 4), (0, 1)]));
        Assert.Equal("", text.Join([]));
    }
}
