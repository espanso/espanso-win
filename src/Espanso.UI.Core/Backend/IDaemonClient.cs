namespace Espanso.UI.Core.Backend;

/// <summary>Observes the running espanso.</summary>
public interface IDaemonClient
{
    /// <summary>
    /// Whether espanso is running. It can still be disabled: espanso doesn't tell until
    /// https://github.com/espanso/espanso/issues/2910.
    /// </summary>
    Task<bool> IsRunningAsync(CancellationToken cancellationToken = default);

    /// <summary>Starts espanso like its shortcut in the Start menu does, and waits until it runs.</summary>
    /// <exception cref="BackendException">espanso can't be started, or doesn't run in time.</exception>
    Task StartAsync(CancellationToken cancellationToken = default);

    /// <exception cref="BackendException">espanso can't be started.</exception>
    Task<string> GetVersionAsync(CancellationToken cancellationToken = default);
}
