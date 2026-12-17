namespace Espanso.UI.Core.Backend;

/// <summary>Lists the matches known to espanso.</summary>
public interface IMatchCatalog
{
    Task<IReadOnlyList<MatchEntry>> GetMatchesAsync(CancellationToken cancellationToken = default);
}

/// <summary>A match. Matches have no stable ID: they are identified by file and index.</summary>
public sealed record MatchEntry(string SourceFile, int Index, IReadOnlyList<string> Triggers)
{
    public string? Label { get; init; }

    public string? Replace { get; init; }
}
