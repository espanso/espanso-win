namespace Espanso.UI.Core.Backend;

/// <summary>Reads espanso's log.</summary>
public interface ILogSource
{
    /// <summary>The whole log, or an empty text if there is none.</summary>
    /// <exception cref="BackendException">The file can't be read.</exception>
    Task<string> ReadAsync(CancellationToken cancellationToken = default);
}
