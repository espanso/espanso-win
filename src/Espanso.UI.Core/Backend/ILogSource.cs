namespace Espanso.UI.Core.Backend;

/// <summary>Reads espanso's log.</summary>
public interface ILogSource
{
    Task<IReadOnlyList<string>> ReadLinesAsync(CancellationToken cancellationToken = default);
}
