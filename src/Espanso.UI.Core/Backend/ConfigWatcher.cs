namespace Espanso.UI.Core.Backend;

/// <summary>Tells when the YAML files of a folder change, once for each group of changes.</summary>
public sealed class ConfigWatcher : IDisposable
{
    private readonly FileSystemWatcher _watcher;
    private readonly Timer _timer;
    private readonly TimeSpan _delay;

    /// <param name="folder">The configuration folder.</param>
    /// <param name="onChanged">Called from another thread.</param>
    /// <param name="delay">How long to wait for more changes. Editors save in more than one step.</param>
    public ConfigWatcher(string folder, Action onChanged, TimeSpan delay)
    {
        _delay = delay;
        _timer = new Timer(_ => onChanged());
        _watcher = new FileSystemWatcher(folder)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite,
        };
        _watcher.Changed += OnEvent;
        _watcher.Created += OnEvent;
        _watcher.Deleted += OnEvent;
        _watcher.Renamed += OnEvent;
        _watcher.Error += (_, _) => Restart(); // Too many changes at once, so some were lost.
        _watcher.EnableRaisingEvents = true;
    }

    public void Dispose()
    {
        _watcher.Dispose();
        _timer.Dispose();
    }

    private void OnEvent(object sender, FileSystemEventArgs e)
    {
        if (IsRelevant(e.FullPath) || (e is RenamedEventArgs renamed && IsRelevant(renamed.OldFullPath)))
        {
            Restart();
        }
    }

    // The log of espanso can also be in this folder. Names without an extension can be folders: moving
    // one is a single event, without any for its files.
    private static bool IsRelevant(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".yml" or ".yaml" or "";

    private void Restart()
    {
        try
        {
            _timer.Change(_delay, Timeout.InfiniteTimeSpan);
        }
        catch (ObjectDisposedException)
        {
            // An event that arrived while closing.
        }
    }
}
