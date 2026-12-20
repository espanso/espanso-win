namespace Espanso.UI.Core.Backend;

/// <summary>Observes the running espanso.</summary>
public interface IDaemonClient
{
    /// <summary>
    /// Whether espanso is running. It can still be disabled: espanso doesn't tell until
    /// https://github.com/espanso/espanso/issues/2910.
    /// </summary>
    Task<bool> IsRunningAsync(CancellationToken cancellationToken = default);

    /// <exception cref="BackendException">espanso can't be started.</exception>
    Task<string> GetVersionAsync(CancellationToken cancellationToken = default);
}
