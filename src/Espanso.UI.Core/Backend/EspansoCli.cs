using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Espanso.UI.Core.Backend;

public sealed record CliResult(int ExitCode, string Output, string Error);

/// <summary>Runs commands of espanso.</summary>
public interface IEspansoCli
{
    /// <exception cref="BackendException">espanso can't be started, or doesn't end in time.</exception>
    Task<CliResult> RunAsync(
        IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken = default);

    /// <summary>Starts a command that keeps running, without waiting for it.</summary>
    /// <exception cref="BackendException">espanso can't be started.</exception>
    void Launch(IReadOnlyList<string> arguments);
}

/// <param name="executable">Path of espanso's executable, or null if it wasn't found.</param>
public sealed class EspansoCli(string? executable) : IEspansoCli
{
    // The installed one is espansod.exe: there, "espanso" is a .cmd file.
    private static readonly string[] FileNames = ["espansod.exe", "espanso.exe"];

    /// <summary>Looks for espanso next to the UI, which is where core needs it, and then in the PATH.</summary>
    public static string? FindExecutable(string uiFolder, string? path) =>
        (path ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(Path.IsPathFullyQualified)
            .Prepend(uiFolder)
            .SelectMany(folder => FileNames.Select(name => Path.Combine(folder, name)))
            .FirstOrDefault(File.Exists);

    public async Task<CliResult> RunAsync(
        IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        if (executable is null)
        {
            throw new BackendException("The espanso executable wasn't found.");
        }

        var info = new ProcessStartInfo(executable, arguments)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cancellation.CancelAfter(timeout);
        using var process = new Process { StartInfo = info };
        try
        {
            process.Start();
        }
        catch (Win32Exception e)
        {
            throw new BackendException($"Unable to start espanso: {e.Message}", e);
        }

        try
        {
            process.StandardInput.Close();
            var output = process.StandardOutput.ReadToEndAsync(cancellation.Token);
            var error = process.StandardError.ReadToEndAsync(cancellation.Token);
            await Task.WhenAll(output, error);
            await process.WaitForExitAsync(cancellation.Token);
            return new CliResult(process.ExitCode, await output, await error);
        }
        catch (OperationCanceledException e)
        {
            process.Kill(entireProcessTree: true);
            cancellationToken.ThrowIfCancellationRequested();
            throw new BackendException($"espanso didn't answer in {timeout.TotalSeconds:0} seconds.", e);
        }
    }

    public void Launch(IReadOnlyList<string> arguments)
    {
        if (executable is null)
        {
            throw new BackendException("The espanso executable wasn't found.");
        }

        // Through the shell, so that espanso doesn't inherit the handles of the UI: core may be reading its
        // output until the end, which would never come while espanso holds it open.
        var info = new ProcessStartInfo(executable, arguments)
        {
            UseShellExecute = true,
            WorkingDirectory = Path.GetDirectoryName(executable),
        };

        try
        {
            Process.Start(info)?.Dispose();
        }
        catch (Win32Exception e)
        {
            throw new BackendException($"Unable to start espanso: {e.Message}", e);
        }
    }
}
