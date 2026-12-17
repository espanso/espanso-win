namespace Espanso.UI.Core.Backend.Mocks;

public sealed class MockDaemonClient : IDaemonClient
{
    private DaemonStatus _status = new(IsRunning: true, IsEnabled: true);

    public Task<DaemonStatus> GetStatusAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(_status);

    public Task SetEnabledAsync(bool enabled, CancellationToken cancellationToken = default)
    {
        _status = _status with { IsEnabled = enabled };
        return Task.CompletedTask;
    }

    public Task RestartAsync(CancellationToken cancellationToken = default)
    {
        _status = new DaemonStatus(IsRunning: true, IsEnabled: true);
        return Task.CompletedTask;
    }
}
