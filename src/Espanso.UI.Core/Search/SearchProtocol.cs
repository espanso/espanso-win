using System.Text.Json.Serialization;
using Espanso.UI.Core.Providers;

namespace Espanso.UI.Core.Search;

/// <summary>
/// The <c>search</c> request. See <c>docs/src/ch04-05-ui-protocol.md</c> in the espanso repo.
/// </summary>
public sealed record SearchRequest : IProtocolRequest
{
    /// <summary>Versions of espanso older than the field send the same format as version 1.</summary>
    public int ProtocolVersion { get; init; } = 1;

    public string Title { get; init; } = "espanso";

    public string? Hint { get; init; }

    public required IReadOnlyList<SearchItem> Items { get; init; }
}

public sealed record SearchItem
{
    public required string Id { get; init; }

    public required string Label { get; init; }

    public string? Trigger { get; init; }

    public IReadOnlyList<string> SearchTerms { get; init; } = [];

    /// <summary>Whether this is one of espanso's own commands.</summary>
    public bool IsBuiltin { get; init; }

    /// <summary>Path of the file that defines the match, if espanso sent it.</summary>
    public string? Source { get; init; }

    /// <summary>The label in a single line.</summary>
    [JsonIgnore]
    public string DisplayLabel =>
        string.Join(' ', Label.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [JsonIgnore]
    public string SourceName => Path.GetFileName(Source) ?? "";

    [JsonIgnore]
    public bool HasTrigger => !string.IsNullOrEmpty(Trigger);

    /// <summary>What screen readers announce for this item.</summary>
    public override string ToString() => HasTrigger ? $"{DisplayLabel}, {Trigger}" : DisplayLabel;
}

/// <summary>The answer. <see cref="Selected"/> is null if the user cancelled.</summary>
public sealed record SearchResponse(string? Selected);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(SearchRequest))]
[JsonSerializable(typeof(SearchResponse))]
public sealed partial class SearchJsonContext : JsonSerializerContext;
