namespace Espanso.UI.Core.Backend;

/// <summary>Reads the same file as <c>espanso log</c>, which only prints it.</summary>
public sealed class LogSource(EspansoPaths paths) : ILogSource
{
    public async Task<string> ReadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await Task.Run(() => SharedFile.ReadAllText(paths.LogFile), cancellationToken);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return ""; // espanso creates it when it starts.
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new BackendException($"Unable to read the log: {e.Message}", e);
        }
    }
}
