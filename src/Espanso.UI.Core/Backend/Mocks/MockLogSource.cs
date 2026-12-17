namespace Espanso.UI.Core.Backend.Mocks;

public sealed class MockLogSource : ILogSource
{
    public Task<IReadOnlyList<string>> ReadLinesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<string>>(
        [
            "[daemon] [INFO] mock log line",
            "[worker] [WARN] another mock log line",
        ]);
}
