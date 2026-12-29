using System.Text.Json;
using System.Text.Json.Serialization;
using Espanso.UI.Core.Providers;

namespace Espanso.UI.Core.Suggest;

/// <summary>
/// One line of the <c>suggest</c> conversation. See <c>docs/src/ch04-05-ui-protocol.md</c> in the espanso repo.
/// </summary>
public sealed record SuggestRequest : IProtocolRequest
{
    public int ProtocolVersion { get; set; } = 1;

    /// <summary>The matches to show, sorted by trigger. Empty to hide the window.</summary>
    public required IReadOnlyList<SuggestItem> Items { get; init; }
}

public sealed record SuggestItem(string Trigger, string Label);

/// <summary>The trigger the user chose. espanso deletes what was typed, and expands it.</summary>
public sealed record SuggestAnswer(string Selected)
{
    /// <summary>Writes the answer as a line of JSON.</summary>
    public void Write(TextWriter output)
    {
        try
        {
            output.Write(JsonSerializer.Serialize(this, SuggestJsonContext.Default.SuggestAnswer) + "\n");
            output.Flush();
        }
        catch (IOException)
        {
            // espanso was restarted or closed.
        }
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(SuggestRequest))]
[JsonSerializable(typeof(SuggestAnswer))]
public sealed partial class SuggestJsonContext : JsonSerializerContext;
