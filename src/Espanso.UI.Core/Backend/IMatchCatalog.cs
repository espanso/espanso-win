namespace Espanso.UI.Core.Backend;

/// <summary>Lists the matches known to espanso.</summary>
public interface IMatchCatalog
{
    /// <exception cref="BackendException">There is no configuration.</exception>
    Task<MatchList> GetMatchesAsync(CancellationToken cancellationToken = default);
}

/// <param name="Files">The match files, sorted by name, with the ones from packages at the end.</param>
/// <param name="Problem">Why we don't know which matches espanso uses, or null if we do.</param>
public sealed record MatchList(IReadOnlyList<MatchFile> Files, string? Problem = null);

/// <param name="Path">Null for matches that espanso uses, but that aren't in any of the files we know.</param>
/// <param name="Name">Path inside of the match folder, or the name of the package.</param>
public sealed record MatchFile(string? Path, string Name, IReadOnlyList<MatchEntry> Matches)
{
    /// <summary>The package that has this file, or null if it's from the user.</summary>
    public string? Package { get; init; }

    /// <summary>Why the file can't be read, or null.</summary>
    public string? Error { get; init; }
}

public enum MatchKind
{
    Text,
    Markdown,
    Html,
    Form,
    Image,

    /// <summary>It has nothing to insert, so espanso ignores it.</summary>
    None,
}

/// <summary>
/// A match, with the options of <c>espanso-config/src/matches/group/loader/yaml/parse.rs</c>.
/// Matches have no stable ID: they are identified by file and index.
/// </summary>
public sealed record MatchEntry(string? SourceFile, int Index, IReadOnlyList<string> Triggers)
{
    public string? Regex { get; init; }

    public string? Label { get; init; }

    public MatchKind Kind { get; init; }

    /// <summary>The text, the layout of the form, or the path of the image.</summary>
    public string Content { get; init; } = "";

    /// <summary>The other options that are set, like <c>word</c>, in the order of the file.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Options { get; init; } = [];

    public IReadOnlyList<MatchVariable> Variables { get; init; } = [];

    public IReadOnlyList<string> SearchTerms { get; init; } = [];

    /// <summary>The match as written in the file, or null if we don't know the file.</summary>
    public string? Source { get; init; }

    /// <summary>Whether espanso uses it in its default configuration, or null if unknown.</summary>
    public bool? IsUsed { get; init; }
}

/// <param name="Parameters">As written in the file.</param>
public sealed record MatchVariable(string Name, string Type, string Parameters);
