namespace Espanso.UI.Core.Backend.Mocks;

public sealed class MockLogSource : ILogSource
{
    public Task<string> ReadAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult("[daemon] [INFO] mock log line\n[worker] [WARN] another mock log line\n");
}
