using System.Text;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.RepresentationModel;

namespace Espanso.UI.Core.Backend;

/// <summary>A YAML file of espanso, with access to the text of each part.</summary>
internal sealed class YamlFile
{
    private readonly string _text;
    private readonly Dictionary<int, int> _ends;

    private YamlFile(string text, YamlNode? root, Dictionary<int, int> ends)
    {
        _text = text;
        _ends = ends;
        Root = root;
    }

    /// <summary>Null if the file is empty, or only has comments.</summary>
    public YamlNode? Root { get; }

    /// <exception cref="BackendException">The file can't be read, or it isn't valid.</exception>
    public static YamlFile Read(string path)
    {
        try
        {
            return Parse(SharedFile.ReadAllText(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new BackendException(e.Message, e);
        }
    }

    /// <exception cref="BackendException">The text isn't valid.</exception>
    public static YamlFile Parse(string text)
    {
        try
        {
            var stream = new YamlStream();
            stream.Load(new StringReader(text));
            return new YamlFile(text, stream.Documents.Count > 0 ? stream.Documents[0].RootNode : null, FindEnds(text));
        }
        catch (YamlException e)
        {
            throw new BackendException($"Line {e.Start.Line}: {e.InnerException?.Message ?? e.Message}", e);
        }
    }

    /// <summary>The root as a mapping, which is what espanso expects. Null if the file is empty.</summary>
    public YamlMappingNode? GetRootMapping() => Root switch
    {
        null => null,
        YamlMappingNode mapping => mapping,
        _ => throw new BackendException("Line 1: the file doesn't start with the name of an option."),
    };

    /// <summary>The text of a node as it is in the file, without its indentation.</summary>
    public string GetSource(YamlNode node)
    {
        var start = (int)node.Start.Index;
        var end = Math.Clamp(_ends.GetValueOrDefault(start, (int)node.End.Index), start, _text.Length);
        var lines = _text[start..end].Split('\n');
        var indent = (int)node.Start.Column - 1;

        var source = new StringBuilder(lines[0].TrimEnd('\r'));
        foreach (var line in lines.Skip(1))
        {
            var spaces = line.Length - line.TrimStart(' ').Length;
            source.Append('\n').Append(line.AsSpan(Math.Min(indent, spaces)).TrimEnd('\r'));
        }

        return source.ToString().TrimEnd();
    }

    /// <summary>The value of an option: its text, or its source if it's a list or a mapping.</summary>
    public string GetValue(YamlNode node) => node is YamlScalarNode scalar ? scalar.Value ?? "" : GetSource(node);

    /// <summary>
    /// Finds where each list and mapping ends, by where it starts, because the nodes don't have it. For
    /// the parser, a block ends where the next one starts: here, it ends with the last thing it has, so
    /// it doesn't include the comments between them.
    /// </summary>
    private static Dictionary<int, int> FindEnds(string text)
    {
        var ends = new Dictionary<int, int>();
        var open = new Stack<(int Start, bool IsFlow)>();
        var last = 0;
        var parser = new Parser(new StringReader(text));
        while (parser.MoveNext())
        {
            switch (parser.Current)
            {
                case MappingStart mapping:
                    open.Push(((int)mapping.Start.Index, mapping.Style == MappingStyle.Flow));
                    break;

                case SequenceStart sequence:
                    open.Push(((int)sequence.Start.Index, sequence.Style == SequenceStyle.Flow));
                    break;

                case MappingEnd or SequenceEnd:
                    var (start, isFlow) = open.Pop();
                    last = isFlow ? (int)parser.Current.Start.Index + 1 : last; // With its bracket.
                    ends[start] = last;
                    break;

                case Scalar or AnchorAlias:
                    last = (int)parser.Current.End.Index;
                    break;
            }
        }

        return ends;
    }
}

internal static class YamlNodeExtensions
{
    public static YamlNode? Get(this YamlMappingNode mapping, string key) =>
        mapping.Children.TryGetValue(new YamlScalarNode(key), out var value) ? value : null;

    /// <summary>The value of a text, number or boolean. Null if it's missing, null, or a list or mapping.</summary>
    public static string? GetText(this YamlMappingNode mapping, string key) => mapping.Get(key).AsText();

    public static string? AsText(this YamlNode? node) => node switch
    {
        YamlScalarNode { Style: ScalarStyle.Plain, Value: null or "" or "~" or "null" or "Null" or "NULL" } => null,
        YamlScalarNode scalar => scalar.Value,
        _ => null,
    };

    public static IReadOnlyList<string> GetTexts(this YamlMappingNode mapping, string key) =>
        mapping.Get(key) is YamlSequenceNode sequence ? [.. sequence.Select(AsText).OfType<string>()] : [];
}
