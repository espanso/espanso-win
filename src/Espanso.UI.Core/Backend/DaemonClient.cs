namespace Espanso.UI.Core.Backend;

public sealed class DaemonClient(EspansoPaths paths, IEspansoCli cli) : IDaemonClient
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Checks the lock of the worker, like <c>espanso service status</c>. The command also writes to the
    /// log each time, and as an error if espanso isn't running.
    /// </summary>
    public Task<bool> IsRunningAsync(CancellationToken cancellationToken = default) =>
        Task.Run(IsWorkerLocked, cancellationToken);

    public async Task<string> GetVersionAsync(CancellationToken cancellationToken = default) =>
        (await cli.RunAsync(["--version"], Timeout, cancellationToken)).Output.Trim();

    private bool IsWorkerLocked()
    {
        if (OperatingSystem.IsMacOS())
        {
            throw new PlatformNotSupportedException();
        }

        try
        {
            using var file = SharedFile.Open(Path.Combine(paths.Runtime, "espanso-worker.lock"));
            file.Lock(0, long.MaxValue); // Closing the file releases it.
            return false;
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException)
        {
            return false;
        }
        catch (IOException)
        {
            return true;
        }
    }
}
