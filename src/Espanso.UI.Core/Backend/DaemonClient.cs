namespace Espanso.UI.Core.Backend;

/// <param name="startTimeout">How long espanso can take to run after it's started.</param>
public sealed class DaemonClient(EspansoPaths paths, IEspansoCli cli, TimeSpan? startTimeout = null) : IDaemonClient
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan StartPollInterval = TimeSpan.FromMilliseconds(250);
    private readonly TimeSpan _startTimeout = startTimeout ?? TimeSpan.FromSeconds(20);

    /// <summary>
    /// Checks the lock of the worker, like <c>espanso service status</c>. The command also writes to the
    /// log each time, and as an error if espanso isn't running.
    /// </summary>
    public Task<bool> IsRunningAsync(CancellationToken cancellationToken = default) =>
        Task.Run(IsWorkerLocked, cancellationToken);

    /// <summary>
    /// Runs <c>espanso launcher</c>, which starts the daemon unless it's already running. The daemon then
    /// starts the worker, which takes its lock once it works.
    /// </summary>
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        cli.Launch(["launcher"]);
        var deadline = DateTime.UtcNow + _startTimeout;
        while (!await IsRunningAsync(cancellationToken))
        {
            if (DateTime.UtcNow >= deadline)
            {
                throw new BackendException(
                    $"espanso didn't start in {_startTimeout.TotalSeconds:0} seconds. Its log may say why.");
            }

            await Task.Delay(StartPollInterval, cancellationToken);
        }
    }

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
