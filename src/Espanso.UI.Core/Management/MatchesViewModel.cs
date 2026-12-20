using CommunityToolkit.Mvvm.ComponentModel;
using Espanso.UI.Core.Backend;

namespace Espanso.UI.Core.Management;

public sealed partial class MatchesViewModel(IMatchCatalog catalog) : ObservableObject
{
    private int _lastLoad;

    // The lists clear their selection when their items change. That isn't the user's choice.
    private bool _isUpdating;

    /// <summary>The first one has the matches of all the files. A list, because NativeAOT has to know the type.</summary>
    [ObservableProperty]
    public partial List<MatchFileItem> Files { get; private set; } = [];

    [ObservableProperty]
    public partial int SelectedFileIndex { get; set; } = -1;

    [ObservableProperty]
    public partial string Query { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoResults), nameof(ResultCount))]
    public partial List<MatchItem> Results { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Selected), nameof(HasSelection), nameof(HasNoSelection))]
    public partial int SelectedIndex { get; set; } = -1;

    /// <summary>What can't be read, or an empty string.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProblems))]
    public partial string Problems { get; private set; } = "";

    public MatchItem? Selected => SelectedIndex >= 0 && SelectedIndex < Results.Count ? Results[SelectedIndex] : null;

    public bool HasSelection => Selected is not null;

    public bool HasNoSelection => Selected is null;

    public bool HasNoResults => Results.Count == 0;

    public string ResultCount => Results.Count == 1 ? "1 match" : $"{Results.Count} matches";

    public bool HasProblems => Problems.Length > 0;

    /// <summary>Reads the matches again, and keeps what is selected if it still exists.</summary>
    public async Task LoadAsync()
    {
        var load = ++_lastLoad;
        MatchList list;
        string? error = null;
        try
        {
            list = await catalog.GetMatchesAsync();
        }
        catch (BackendException e)
        {
            list = new MatchList([]);
            error = e.Message;
        }

        if (load != _lastLoad)
        {
            return; // The files changed again in the meantime, so there is a newer load.
        }

        var selectedFile = SelectedFileIndex > 0 ? Files[SelectedFileIndex].Key : null;
        var files = list.Files.Select(file => new MatchFileItem(file)).ToList();

        _isUpdating = true;
        Files = [new MatchFileItem("All matches", [.. files.SelectMany(file => file.Matches)]), .. files];
        SelectedFileIndex = -1; // So that the list also gets the change when the index is the same.
        SelectedFileIndex = Math.Max(selectedFile is null ? 0 : Files.FindIndex(file => file.Key == selectedFile), 0);
        _isUpdating = false;

        Problems = error ?? string.Join(Environment.NewLine,
        [
            .. list.Files.Where(file => file.Error is not null).Select(file => $"{file.Name} can't be read. {file.Error}"),
            .. list.Problem is null ? Array.Empty<string>() : [$"We don't know which matches espanso uses. {list.Problem}"],
        ]);
        UpdateResults();
    }

    partial void OnSelectedFileIndexChanged(int value) => UpdateResults();

    partial void OnQueryChanged(string value) => UpdateResults();

    private void UpdateResults()
    {
        if (_isUpdating || Files.Count == 0)
        {
            return;
        }

        var selected = Selected?.Key;
        var keywords = Query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        Results = [.. Files[Math.Max(SelectedFileIndex, 0)].Matches.Where(match => Array.TrueForAll(keywords, match.Contains))];
        SelectedIndex = -1;
        SelectedIndex = Results.Count == 0 ? -1 : Math.Max(Results.FindIndex(match => match.Key == selected), 0);
        // The index can be the same, with another match.
        OnPropertyChanged(nameof(Selected));
    }
}

/// <summary>A file in the list. Not a record: if two items are equal, the list confuses them.</summary>
public sealed class MatchFileItem
{
    public MatchFileItem(string name, List<MatchItem> matches)
    {
        Name = name;
        Matches = matches;
    }

    public MatchFileItem(MatchFile file)
        : this(file.Name, [.. file.Matches.Select(match => new MatchItem(file, match))])
    {
        Key = file.Path ?? "";
        IsPackage = file.Package is not null;
        HasError = file.Error is not null;
    }

    /// <summary>Identifies the file after loading again. Null for the item with all the files.</summary>
    public string? Key { get; }

    public string Name { get; }

    public bool IsPackage { get; }

    public bool HasError { get; }

    public List<MatchItem> Matches { get; }

    public string Count => HasError ? "" : $"{Matches.Count}";

    /// <summary>What screen readers announce for this item.</summary>
    public override string ToString() =>
        $"{Name}{(IsPackage ? ", package" : "")}, {(HasError ? "can't be read" : Matches.Count == 1 ? "1 match" : $"{Matches.Count} matches")}";
}

/// <summary>A match, as the window shows it.</summary>
public sealed class MatchItem
{
    private readonly MatchEntry _match;

    public MatchItem(MatchFile file, MatchEntry match)
    {
        _match = match;
        Key = (match.SourceFile, match.Index);
        Triggers = match.Triggers.Count > 0 ? [.. match.Triggers] : [match.Regex ?? "(no trigger)"];
        Title = string.Join("  ", Triggers);
        KindName = match.Kind switch
        {
            MatchKind.None => "Empty",
            MatchKind.Html => "HTML",
            var kind => $"{kind}",
        };
        Subtitle = ToSingleLine(match.Label ?? match.Content);
        Source = match.Source ?? "";
        FilePath = match.SourceFile ?? "";
        Notice = match.Kind == MatchKind.None ? "It has nothing to insert, so espanso ignores it."
            : match.IsUsed == false ? "Espanso doesn't use this match in its default configuration."
            : "";
        Details = [.. GetDetails(file, match).Select(detail => new MatchDetail(detail.Name, detail.Value))];
    }

    /// <summary>Identifies the match after loading again.</summary>
    public (string? File, int Index) Key { get; }

    /// <summary>The triggers, or the regular expression. A list, because NativeAOT has to know the type.</summary>
    public List<string> Triggers { get; }

    public string Title { get; }

    public string Subtitle { get; }

    public string KindName { get; }

    public string Content => _match.Content;

    public bool HasContent => Content.Length > 0;

    /// <summary>Why it doesn't work, or an empty string.</summary>
    public string Notice { get; }

    public bool HasNotice => Notice.Length > 0;

    public List<MatchDetail> Details { get; }

    /// <summary>The YAML of the match, or an empty string if we don't know its file.</summary>
    public string Source { get; }

    public bool HasSource => Source.Length > 0;

    public string SourceOrReason => HasSource ? Source : "Espanso uses this match, but it isn't in the match folder.";

    public string FilePath { get; }

    /// <summary>What screen readers announce for this item.</summary>
    public override string ToString() => $"{Title}, {Subtitle}, {KindName}";

    public bool Contains(string keyword) =>
        _match.Triggers.Concat(_match.SearchTerms).Append(_match.Regex).Append(_match.Label).Append(_match.Content)
            .Any(text => text?.Contains(keyword, StringComparison.OrdinalIgnoreCase) == true);

    private static IEnumerable<(string Name, string Value)> GetDetails(MatchFile file, MatchEntry match)
    {
        if (match.Regex is not null)
        {
            yield return ("Regular expression", match.Regex);
        }
        else if (match.Triggers.Count > 0)
        {
            yield return (match.Triggers.Count == 1 ? "Trigger" : "Triggers", string.Join('\n', match.Triggers));
        }

        if (match.Label is not null)
        {
            yield return ("Label", match.Label);
        }

        foreach (var (name, value) in match.Options)
        {
            yield return (name, value);
        }

        foreach (var variable in match.Variables)
        {
            yield return ($"Variable {variable.Name}", $"type: {variable.Type}\n{variable.Parameters}".TrimEnd());
        }

        if (match.SearchTerms.Count > 0)
        {
            yield return ("Search terms", string.Join(", ", match.SearchTerms));
        }

        if (file.Package is not null)
        {
            yield return ("Package", file.Package);
        }

        yield return ("File", file.Path ?? "Unknown. It isn't in the match folder.");
    }

    private static string ToSingleLine(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}

public sealed class MatchDetail(string name, string value)
{
    public string Name { get; } = name;

    public string Value { get; } = value;
}
