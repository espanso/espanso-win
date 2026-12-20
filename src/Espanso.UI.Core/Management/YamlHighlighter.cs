using YamlDotNet.Core;
using YamlDotNet.Core.Tokens;

namespace Espanso.UI.Core.Management;

public enum YamlPartKind
{
    /// <summary>Punctuation, spaces, and anything else without a color.</summary>
    Plain,
    Key,
    Text,

    /// <summary>A boolean, a number or null.</summary>
    Literal,
    Comment,
}

/// <summary>A piece of a YAML text that has a single color.</summary>
public sealed record YamlPart(string Text, YamlPartKind Kind);

/// <summary>Splits a YAML text by the color of each part.</summary>
public static class YamlHighlighter
{
    /// <summary>The parts always add up to the same text, also if it isn't valid.</summary>
    public static List<YamlPart> Split(string yaml)
    {
        var parts = new List<YamlPart>();
        var position = 0;

        void Add(int end, YamlPartKind kind)
        {
            if (end > position)
            {
                parts.Add(new YamlPart(yaml[position..end], kind));
                position = end;
            }
        }

        try
        {
            var scanner = new Scanner(new StringReader(yaml), skipComments: false);
            var isKey = false;
            while (scanner.MoveNext())
            {
                var token = scanner.Current!;
                var kind = token switch
                {
                    Comment => YamlPartKind.Comment,
                    Scalar when isKey => YamlPartKind.Key,
                    Scalar { Style: ScalarStyle.Plain } scalar when IsLiteral(scalar.Value) => YamlPartKind.Literal,
                    Scalar => YamlPartKind.Text,
                    _ => YamlPartKind.Plain,
                };
                isKey = token is Key;
                if (kind == YamlPartKind.Plain)
                {
                    continue; // It is added together with what is before the next part.
                }

                var start = Math.Clamp((int)token.Start.Index, position, yaml.Length);
                var end = token is Comment ? FindLineEnd(yaml, start) : Math.Clamp((int)token.End.Index, start, yaml.Length);
                Add(start, YamlPartKind.Plain);
                Add(end, kind);
            }
        }
        catch (YamlException)
        {
            // The rest stays without colors.
        }

        Add(yaml.Length, YamlPartKind.Plain);
        return parts;
    }

    private static bool IsLiteral(string value) =>
        value is "true" or "false" or "null" or "~" || (value.Length > 0 && value.All(c => char.IsAsciiDigit(c) || c is '.' or '-'));

    private static int FindLineEnd(string text, int start)
    {
        var end = text.IndexOf('\n', start);
        return end < 0 ? text.Length : end;
    }
}
