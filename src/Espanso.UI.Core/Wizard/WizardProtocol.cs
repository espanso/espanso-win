using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Espanso.UI.Core.Providers;

namespace Espanso.UI.Core.Wizard;

/// <summary>
/// The first line of the <c>wizard</c> conversation. See <c>docs/src/ch04-05-ui-protocol.md</c> in
/// the espanso repo.
/// </summary>
public sealed record WizardRequest : IProtocolRequest
{
    public int ProtocolVersion { get; set; } = 1;

    /// <summary>Version of espanso.</summary>
    public string Version { get; set; } = "";

    /// <summary>The pages to show, in order. They are strings, because there can be unknown ones.</summary>
    public required IReadOnlyList<string> Pages { get; init; }
}

/// <summary>What the wizard asks espanso to do.</summary>
public sealed record WizardAction(string Action)
{
    public static readonly WizardAction AddToPath = new("add_to_path");

    /// <summary>The user finished the last page. It is the only action without a reply.</summary>
    public static readonly WizardAction Complete = new("complete");

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Enabled { get; init; }

    public static WizardAction SetAutoStart(bool enabled) => new("set_auto_start") { Enabled = enabled };
}

/// <summary>The result of an action.</summary>
public sealed record WizardReply
{
    public required bool Ok { get; init; }

    public string? Error { get; set; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(WizardRequest))]
[JsonSerializable(typeof(WizardAction))]
[JsonSerializable(typeof(WizardReply))]
public sealed partial class WizardJsonContext : JsonSerializerContext;

/// <summary>The conversation with espanso: one line of JSON per message.</summary>
public sealed class WizardConnection(TextReader input, TextWriter output)
{
    public WizardRequest ReadRequest()
    {
        try
        {
            return ProviderInput.Parse(ReadLine(), WizardJsonContext.Default.WizardRequest);
        }
        catch (IOException e)
        {
            throw new ProviderException($"unable to read the input: {e.Message}", e);
        }
    }

    /// <summary>
    /// Sends an action and waits for its reply. It can take long, because Windows may ask the user
    /// for confirmation. A broken conversation is also a failed action.
    /// </summary>
    public Task<WizardReply> RunAsync(WizardAction action) => Task.Run(() =>
    {
        try
        {
            Send(action);
            return Parse(ReadLine(), WizardJsonContext.Default.WizardReply);
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
            return new WizardReply { Ok = false, Error = e.Message };
        }
    });

    /// <summary>Sends an action without waiting for a reply.</summary>
    public void Send(WizardAction action)
    {
        output.Write(JsonSerializer.Serialize(action, WizardJsonContext.Default.WizardAction) + "\n");
        output.Flush();
    }

    private string ReadLine() => input.ReadLine() ?? throw new EndOfStreamException("espanso closed the connection");

    private static T Parse<T>(string json, JsonTypeInfo<T> type) =>
        JsonSerializer.Deserialize(json, type) ?? throw new JsonException("the reply is null");
}
