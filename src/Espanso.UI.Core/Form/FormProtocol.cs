using System.Text.Json.Serialization;
using Espanso.UI.Core.Providers;

namespace Espanso.UI.Core.Form;

/// <summary>
/// The <c>form</c> request. See <c>docs/src/ch04-05-ui-protocol.md</c> in the espanso repo. The
/// answer is an object with the value of every field, or an empty one if the user cancelled.
/// </summary>
public sealed record FormRequest : IProtocolRequest
{
    /// <summary>Versions of espanso older than the field send the same format as version 1.</summary>
    public int ProtocolVersion { get; set; } = 1;

    public string Title { get; set; } = "espanso";

    public required string Layout { get; init; }

    /// <summary>Options of the fields, by name. The ones that are missing are plain text fields.</summary>
    public IReadOnlyDictionary<string, FieldOptions> Fields { get; set; } = new Dictionary<string, FieldOptions>();

    public int MaxFormWidth { get; set; } = 700;

    public int MaxFormHeight { get; set; } = 500;
}

public sealed record FieldOptions
{
    public string Type { get; set; } = "text";

    public string? Default { get; set; }

    public bool Multiline { get; set; }

    public IReadOnlyList<string> Values { get; set; } = [];

    public string Separator { get; set; } = ", ";
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(FormRequest))]
[JsonSerializable(typeof(Dictionary<string, string>))]
public sealed partial class FormJsonContext : JsonSerializerContext;
