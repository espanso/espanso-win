namespace Espanso.UI.Core.Backend;

/// <summary>Reads and changes the options of espanso's default configuration.</summary>
public interface IConfigStore
{
    /// <summary>The options set in <c>config/default.yml</c>.</summary>
    /// <exception cref="BackendException">The file is missing or isn't valid.</exception>
    Task<ConfigOptions> GetOptionsAsync(CancellationToken cancellationToken = default);

    /// <summary>Changes an option in the file, or adds it. The rest of the file stays the same.</summary>
    /// <param name="name">The name of the option.</param>
    /// <param name="value">The value.</param>
    /// <param name="isText">Whether it can be any text, which needs quotes: without them, true isn't a text.</param>
    /// <param name="cancellationToken">Cancels it, if it hasn't started.</param>
    /// <exception cref="BackendException">The file can't be changed.</exception>
    Task SetOptionAsync(string name, string value, bool isText = false, CancellationToken cancellationToken = default);
}

/// <param name="Path">The file that has them.</param>
/// <param name="Values">The options by name, in the order of the file, as written there.</param>
public sealed record ConfigOptions(string Path, IReadOnlyList<KeyValuePair<string, string>> Values);
