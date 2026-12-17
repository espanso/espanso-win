namespace Espanso.UI.Core.Backend;

/// <summary>Observes and controls the running espanso daemon.</summary>
public interface IDaemonClient
{
    Task<DaemonStatus> GetStatusAsync(CancellationToken cancellationToken = default);

    Task SetEnabledAsync(bool enabled, CancellationToken cancellationToken = default);

    Task RestartAsync(CancellationToken cancellationToken = default);
}

public sealed record DaemonStatus(bool IsRunning, bool IsEnabled);
