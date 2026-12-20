using System.Text.Json;
using System.Text.Json.Serialization;
using Espanso.UI.Core.Providers;

namespace Espanso.UI.Core.Tray;

/// <summary>
/// The <c>tray</c> request. See <c>docs/src/ch04-05-ui-protocol.md</c> in the espanso repo.
/// </summary>
public sealed record TrayRequest : IProtocolRequest
{
    public int ProtocolVersion { get; set; } = 1;

    /// <summary>Version of espanso.</summary>
    public string Version { get; set; } = "";

    /// <summary>Whether espanso expands what the user types.</summary>
    public required bool Enabled { get; init; }
}

/// <summary>What the flyout asks espanso to do. There is no reply.</summary>
public sealed record TrayAction(string Action)
{
    public static readonly TrayAction Enable = new("enable");
    public static readonly TrayAction Disable = new("disable");
    public static readonly TrayAction OpenSearch = new("open_search");
    public static readonly TrayAction OpenConfigFolder = new("open_config_folder");
    public static readonly TrayAction ShowLogs = new("show_logs");
    public static readonly TrayAction Restart = new("restart");
    public static readonly TrayAction Exit = new("exit");

    /// <summary>Writes the action as a line of JSON.</summary>
    public void Write(TextWriter output)
    {
        try
        {
            output.Write(JsonSerializer.Serialize(this, TrayJsonContext.Default.TrayAction) + "\n");
            output.Flush();
        }
        catch (IOException)
        {
            // espanso was restarted or closed while the flyout was open.
        }
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(TrayRequest))]
[JsonSerializable(typeof(TrayAction))]
public sealed partial class TrayJsonContext : JsonSerializerContext;
