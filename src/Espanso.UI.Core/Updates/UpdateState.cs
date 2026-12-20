using System.Text.Json;
using System.Text.Json.Serialization;
using Espanso.UI.Core.Backend;

namespace Espanso.UI.Core.Updates;

/// <param name="Version">Version of the UI, like 0.2.0.</param>
/// <param name="PageUrl">The page of the release.</param>
/// <param name="DownloadUrl">The signed installer for this computer, or null if the release has none.</param>
/// <param name="Sha256">Hash of the installer.</param>
/// <param name="Size">Size of the installer, in bytes.</param>
public sealed record Release(string Version, string PageUrl, string? DownloadUrl, string? Sha256, long Size);

/// <summary>What is remembered between processes, because the UI doesn't run in the background.</summary>
public sealed record UpdateState
{
    // Not "init": the JSON source generator would ignore the default values.
    public bool IsEnabled { get; set; } = true;

    public DateTimeOffset? LastCheck { get; set; }

    public DateTimeOffset? NextCheck { get; set; }

    /// <summary>The last release that was found, which can be the installed one.</summary>
    public Release? Latest { get; set; }
}

public sealed class UpdateStore(string path)
{
    /// <summary>A missing or damaged file is the same as a new one.</summary>
    public UpdateState Load()
    {
        try
        {
            return JsonSerializer.Deserialize(SharedFile.ReadAllText(path), UpdateJsonContext.Default.UpdateState) ?? new();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    public UpdateState Change(Func<UpdateState, UpdateState> change)
    {
        var state = change(Load());
        var temporary = $"{path}.{Environment.ProcessId}.tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(temporary, JsonSerializer.Serialize(state, UpdateJsonContext.Default.UpdateState));
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new BackendException($"Unable to save the state of the updates: {e.Message}", e);
        }

        return state;
    }
}

/// <summary>The part that we use of https://docs.github.com/rest/releases/releases.</summary>
internal sealed record GitHubRelease(string TagName, string HtmlUrl, List<GitHubAsset> Assets);

internal sealed record GitHubAsset(string Name, string BrowserDownloadUrl, string? Digest, long Size);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower, RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(UpdateState))]
[JsonSerializable(typeof(GitHubRelease))]
internal sealed partial class UpdateJsonContext : JsonSerializerContext;
