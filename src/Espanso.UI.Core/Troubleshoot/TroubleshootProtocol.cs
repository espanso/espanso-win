using System.Text.Json.Serialization;
using Espanso.UI.Core.Providers;

namespace Espanso.UI.Core.Troubleshoot;

/// <summary>
/// The <c>troubleshoot</c> request. See <c>docs/src/ch04-05-ui-protocol.md</c> in the espanso repo.
/// </summary>
public sealed record TroubleshootRequest : IProtocolRequest
{
    public int ProtocolVersion { get; set; } = 1;

    /// <summary>Whether espanso can't work until the problem is fixed.</summary>
    public bool IsFatalError { get; set; }

    public required IReadOnlyList<ErrorSet> ErrorSets { get; init; }
}

/// <summary>The problems of a file.</summary>
public sealed record ErrorSet
{
    /// <summary>Path of the file, or null if the problems aren't in a specific one.</summary>
    public string? File { get; set; }

    public required IReadOnlyList<ConfigError> Errors { get; init; }

    [JsonIgnore]
    public bool HasFile => !string.IsNullOrEmpty(File);

    /// <summary>False if the problem is that the file is missing.</summary>
    [JsonIgnore]
    public bool CanOpen => System.IO.File.Exists(File);
}

public sealed record ConfigError
{
    /// <summary><c>error</c> or <c>warning</c>.</summary>
    public string Level { get; set; } = "error";

    public required string Message { get; init; }

    [JsonIgnore]
    public bool IsWarning => Level == "warning";

    [JsonIgnore]
    public bool IsError => !IsWarning;

    [JsonIgnore]
    public string LevelName => IsWarning ? "Warning" : "Error";

    [JsonIgnore]
    public string DisplayMessage => Message.Trim();
}

/// <summary>What the window writes each time the user changes the option.</summary>
public sealed record TroubleshootAnswer(bool DontShowAgain);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(TroubleshootRequest))]
[JsonSerializable(typeof(TroubleshootAnswer))]
public sealed partial class TroubleshootJsonContext : JsonSerializerContext;
