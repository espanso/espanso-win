using YamlDotNet.RepresentationModel;

namespace Espanso.UI.Core.Backend;

/// <summary>Reads the matches of a file, with the same rules as espanso.</summary>
internal static class MatchFileReader
{
    // The keys that have their own property in MatchEntry.
    private static readonly HashSet<string> MainKeys =
    [
        "trigger", "triggers", "regex", "label", "replace", "markdown", "html", "form", "image_path", "vars",
        "search_terms",
    ];

    // If a match has more than one, espanso uses the first in this order.
    private static readonly (string Key, MatchKind Kind)[] Contents =
    [
        ("replace", MatchKind.Text),
        ("markdown", MatchKind.Markdown),
        ("html", MatchKind.Html),
        ("form", MatchKind.Form),
        ("image_path", MatchKind.Image),
    ];

    /// <exception cref="BackendException">The file can't be read, or it isn't valid.</exception>
    public static List<MatchEntry> Read(string path)
    {
        var file = YamlFile.Read(path);
        return file.GetRootMapping()?.Get("matches") is YamlSequenceNode matches
            ? [.. matches.Select((node, index) => ReadMatch(file, path, index, node))]
            : [];
    }

    private static MatchEntry ReadMatch(YamlFile file, string path, int index, YamlNode node)
    {
        if (node is not YamlMappingNode match)
        {
            throw new BackendException($"Line {node.Start.Line}: this isn't a match.");
        }

        IReadOnlyList<string> triggers =
            match.GetText("trigger") is { } trigger ? [trigger] : match.GetTexts("triggers");
        triggers = [.. triggers.Where(text => !string.IsNullOrWhiteSpace(text))];
        var content = Array.Find(Contents, content => match.GetText(content.Key) is not null);

        return new MatchEntry(path, index, triggers)
        {
            Regex = triggers.Count == 0 ? match.GetText("regex") : null,
            Label = match.GetText("label"),
            Kind = content.Key is null ? MatchKind.None : content.Kind,
            Content = content.Key is null ? "" : match.GetText(content.Key)!,
            Options =
            [
                .. match.Children
                    .Where(child => child.Key.AsText() is { } key && !MainKeys.Contains(key))
                    .Select(child => KeyValuePair.Create(child.Key.AsText()!, file.GetValue(child.Value))),
            ],
            Variables = match.Get("vars") is YamlSequenceNode variables
                ? [.. variables.OfType<YamlMappingNode>().Select(variable => ReadVariable(file, variable))]
                : [],
            SearchTerms = match.GetTexts("search_terms"),
            Source = file.GetSource(match),
        };
    }

    private static MatchVariable ReadVariable(YamlFile file, YamlMappingNode variable) => new(
        variable.GetText("name") ?? "",
        variable.GetText("type") ?? "",
        variable.Get("params") is { } parameters ? file.GetSource(parameters) : "");
}
