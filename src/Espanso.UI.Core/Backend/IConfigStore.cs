namespace Espanso.UI.Core.Backend;

/// <summary>Reads the options of espanso's default configuration.</summary>
public interface IConfigStore
{
    string ConfigDirectory { get; }

    /// <summary>Options set in <c>config/default.yml</c>, keyed by name, as written in the file.</summary>
    Task<IReadOnlyDictionary<string, string>> GetOptionsAsync(CancellationToken cancellationToken = default);
}
