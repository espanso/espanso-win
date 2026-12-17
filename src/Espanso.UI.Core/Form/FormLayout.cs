using System.Text.RegularExpressions;

namespace Espanso.UI.Core.Form;

/// <summary>A piece of a row of the layout: some text, or the place of a field.</summary>
public abstract record FormToken
{
    public sealed record Text(string Value) : FormToken;

    public sealed record Field(string Name) : FormToken;
}

public static partial class FormLayout
{
    /// <summary>Splits a layout in rows, one for each line that isn't empty.</summary>
    public static List<List<FormToken>> Parse(string layout) =>
        [.. layout.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).Select(ParseRow)];

    private static List<FormToken> ParseRow(string line)
    {
        var tokens = new List<FormToken>();
        var end = 0;
        foreach (Match match in FieldPattern().Matches(line))
        {
            AddText(line[end..match.Index]);
            tokens.Add(new FormToken.Field(match.Groups["name"].Value));
            end = match.Index + match.Length;
        }

        AddText(line[end..]);
        return tokens;

        void AddText(string text)
        {
            if (text.Length > 0)
            {
                tokens.Add(new FormToken.Text(text));
            }
        }
    }

    // [[name]], or {{name}} in the old syntax.
    [GeneratedRegex(@"\{\{(?<name>.*?)\}\}|\[\[(?<name>.*?)\]\]")]
    private static partial Regex FieldPattern();
}
