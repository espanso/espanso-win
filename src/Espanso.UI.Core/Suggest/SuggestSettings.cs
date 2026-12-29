using System.Text.Json;
using System.Text.Json.Serialization;
using Espanso.UI.Core.Backend;

namespace Espanso.UI.Core.Suggest;

/// <summary>
/// The size of the suggestion window. They belong to this UI, not to espanso, whose configuration
/// doesn't accept unknown options.
/// </summary>
public sealed record SuggestSettings
{
    public const int DefaultWidth = 300;
    public const int DefaultRows = 5;

    /// <summary>Width of the window, in pixels at 100% scale.</summary>
    public int Width { get; set; } = DefaultWidth;

    /// <summary>How many suggestions are visible without scrolling.</summary>
    public int Rows { get; set; } = DefaultRows;

    /// <summary>The settings, with the values out of range replaced by the defaults.</summary>
    public SuggestSettings Valid() => new()
    {
        Width = Width is >= 150 and <= 2000 ? Width : DefaultWidth,
        Rows = Rows is >= 1 and <= 20 ? Rows : DefaultRows,
    };
}

/// <summary>Saves the settings in a JSON file. A missing or invalid file gives the defaults.</summary>
public sealed class SuggestSettingsStore(string path)
{
    public SuggestSettings Load()
    {
        try
        {
            return (JsonSerializer.Deserialize(SharedFile.ReadAllText(path), SuggestSettingsJsonContext.Default.SuggestSettings)
                ?? new()).Valid();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    public void Save(SuggestSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(settings, SuggestSettingsJsonContext.Default.SuggestSettings));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new BackendException($"unable to save {path}: {e.Message}", e);
        }
    }

    /// <summary>Where the UI keeps them, next to its other state.</summary>
    public static SuggestSettingsStore For(EspansoPaths paths) =>
        new(Path.Combine(paths.Runtime, "espanso-ui-suggest.json"));
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(SuggestSettings))]
internal sealed partial class SuggestSettingsJsonContext : JsonSerializerContext;
