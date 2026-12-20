namespace Espanso.UI.Core.Backend.Mocks;

public sealed class MockDaemonClient : IDaemonClient
{
    public bool IsRunning { get; set; } = true;

    public Task<bool> IsRunningAsync(CancellationToken cancellationToken = default) => Task.FromResult(IsRunning);

    public Task<string> GetVersionAsync(CancellationToken cancellationToken = default) => Task.FromResult("2.4.1");
}
