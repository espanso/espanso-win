using System.Text.Json.Serialization;
using Espanso.UI.Core.Providers;

namespace Espanso.UI.Core.Welcome;

/// <summary>
/// The <c>welcome</c> request. See <c>docs/src/ch04-05-ui-protocol.md</c> in the espanso repo. It has
/// no answer.
/// </summary>
public sealed record WelcomeRequest : IProtocolRequest
{
    public int ProtocolVersion { get; set; } = 1;

    /// <summary>Whether the user tried to start espanso, but it was already running.</summary>
    public bool IsAlreadyRunning { get; set; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(WelcomeRequest))]
public sealed partial class WelcomeJsonContext : JsonSerializerContext;
