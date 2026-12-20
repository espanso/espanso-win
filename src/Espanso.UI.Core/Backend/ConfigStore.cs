using System.Text;
using YamlDotNet.RepresentationModel;

namespace Espanso.UI.Core.Backend;

public sealed class ConfigStore(EspansoPaths paths) : IConfigStore
{
    private static readonly byte[] ByteOrderMark = [0xEF, 0xBB, 0xBF];

    // So that two changes made quickly don't overwrite each other.
    private readonly Lock _writing = new();

    public Task<ConfigOptions> GetOptionsAsync(CancellationToken cancellationToken = default) =>
        Task.Run(Read, cancellationToken);

    public Task SetOptionAsync(
        string name, string value, bool isText = false, CancellationToken cancellationToken = default) =>
        Task.Run(() => Write(name, value, isText), cancellationToken);

    /// <summary>Changes the value of an option, or adds it at the end. The rest of the text stays the same.</summary>
    /// <exception cref="BackendException">The text isn't valid, or this can't change it safely.</exception>
    private static string SetOption(string text, string name, string value, bool isText)
    {
        var file = YamlFile.Parse(text);
        var before = GetValues(file);
        var option = (file.GetRootMapping() ?? []).FirstOrDefault(option => option.Key.AsText() == name);

        var source = isText ? Quote(value) : value;
        string result;
        if (option.Key is null)
        {
            var newLine = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            var separator = text.Length == 0 || text.EndsWith('\n') ? "" : newLine;
            result = $"{text}{separator}{name}: {source}{newLine}";
        }
        else
        {
            var start = (int)option.Value.Start.Index;
            var end = (int)option.Value.End.Index;
            if (start == end)
            {
                // "name:" without a value: the position of the value can be in another line.
                start = end = text.IndexOf(':', (int)option.Key.End.Index) + 1;
                source = $" {source}";
            }

            // An alias has the position of what it refers to, which is before.
            result = start < (int)option.Key.End.Index ? text : $"{text[..start]}{source}{text[end..]}";
        }

        // YAML has many ways to write the same. Instead of knowing all of them, check the result.
        before.RemoveAll(option => option.Key == name);
        List<KeyValuePair<string, string>>? after = null;
        try
        {
            after = GetValues(YamlFile.Parse(result));
        }
        catch (BackendException)
        {
            // Reported below.
        }

        if (after?.RemoveAll(option => option.Key == name && option.Value == value) != 1 || !after.SequenceEqual(before))
        {
            throw new BackendException($"{name} is written in a way that this app can't change. Edit the file instead.");
        }

        return result;
    }

    private ConfigOptions Read()
    {
        var path = FindFile();
        try
        {
            return new ConfigOptions(path, GetValues(YamlFile.Read(path)));
        }
        catch (BackendException e)
        {
            throw new BackendException($"Unable to read {Path.GetFileName(path)}. {e.Message}", e);
        }
    }

    private void Write(string name, string value, bool isText)
    {
        lock (_writing)
        {
            var path = FindFile();
            try
            {
                using var content = new MemoryStream();
                using (var file = SharedFile.Open(path))
                {
                    file.CopyTo(content);
                }

                // Strict, because replacing invalid characters would damage the file.
                var bytes = content.ToArray();
                var mark = bytes.AsSpan().StartsWith(ByteOrderMark) ? ByteOrderMark : [];
                var text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes.AsSpan(mark.Length));

                // Not a new file that replaces it, because it can be a link to a folder with dotfiles.
                File.WriteAllBytes(path, [.. mark, .. Encoding.UTF8.GetBytes(SetOption(text, name, value, isText))]);
            }
            catch (Exception e) when (e is BackendException or IOException or UnauthorizedAccessException or DecoderFallbackException)
            {
                throw new BackendException($"Unable to change {Path.GetFileName(path)}. {e.Message}", e);
            }
        }
    }

    private string FindFile()
    {
        var folder = Path.Combine(paths.RequireConfig(), "config");
        string[] candidates = [Path.Combine(folder, "default.yml"), Path.Combine(folder, "default.yaml")];
        return Array.Find(candidates, File.Exists)
            ?? throw new BackendException($"There is no default.yml in {folder}");
    }

    private static string Quote(string value)
    {
        var escaped = value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal);
        return $"\"{escaped}\"";
    }

    private static List<KeyValuePair<string, string>> GetValues(YamlFile file) =>
    [
        .. (file.GetRootMapping() ?? [])
            .Where(option => option.Key.AsText() is not null && !IsNull(option.Value))
            .Select(option => KeyValuePair.Create(option.Key.AsText()!, file.GetValue(option.Value))),
    ];

    // For espanso, this is the same as not having the option.
    private static bool IsNull(YamlNode value) => value is YamlScalarNode && value.AsText() is null;
}
