namespace Espanso.UI.Core.Backend.Mocks;

public sealed class MockDaemonClient : IDaemonClient
{
    public bool IsRunning { get; set; } = true;

    public Task<bool> IsRunningAsync(CancellationToken cancellationToken = default) => Task.FromResult(IsRunning);

    /// <summary>Why starting fails, or null if it works.</summary>
    public string? StartError { get; set; }

    public int Starts { get; private set; }

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        Starts++;
        if (StartError is not null)
        {
            throw new BackendException(StartError);
        }

        IsRunning = true;
        return Task.CompletedTask;
    }

    public Task<string> GetVersionAsync(CancellationToken cancellationToken = default) => Task.FromResult("2.4.1");
}
