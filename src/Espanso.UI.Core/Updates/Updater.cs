using System.ComponentModel;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Espanso.UI.Core.Backend;

namespace Espanso.UI.Core.Updates;

public interface IUpdater
{
    UpdateState State { get; }

    /// <summary>Whether this copy can be updated, and not only a development build or a portable one.</summary>
    bool IsInstalled { get; }

    /// <summary>The newer version that was found, or null. Also if the automatic checks are off.</summary>
    Release? Available { get; }

    bool IsCheckDue { get; }

    void SetEnabled(bool isEnabled);

    /// <exception cref="BackendException">The releases can't be read.</exception>
    Task CheckAsync(CancellationToken cancellationToken = default);

    /// <summary>Downloads the installer, verifies it, and starts it. The installer closes the UI.</summary>
    /// <exception cref="BackendException">The installer wasn't started.</exception>
    Task InstallAsync(Release release, IProgress<double> progress, CancellationToken cancellationToken = default);
}

/// <summary>What depends on this computer.</summary>
/// <param name="Version">The version that is running.</param>
/// <param name="Platform">x64 or ARM64, like in the name of the installers.</param>
/// <param name="IsInstalled">Whether the installer put this copy here.</param>
/// <param name="DownloadFolder">It is emptied before each download.</param>
/// <param name="GetPublisher">Who signed a file, or null if it has no valid signature.</param>
/// <param name="StartInstaller">Starts the installer, without waiting for it.</param>
public sealed record UpdateEnvironment(
    Version Version,
    string Platform,
    bool IsInstalled,
    string DownloadFolder,
    Func<string, string?> GetPublisher,
    Action<string> StartInstaller);

public sealed class Updater(UpdateStore store, HttpClient http, UpdateEnvironment environment, TimeProvider time) : IUpdater
{
    public const string LatestUrl = "https://api.github.com/repos/espanso/espanso-win/releases/latest";

    /// <summary>It signs the releases of espanso.</summary>
    public const string Publisher = "SignPath Foundation";

    private const string RepositoryUrl = "https://github.com/espanso/espanso-win/";
    private const string DigestPrefix = "sha256:";
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromHours(1);
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public UpdateState State => store.Load();

    public bool IsInstalled => environment.IsInstalled;

    public Release? Available => State.Latest is { } latest && IsNewer(latest) ? latest : null;

    public bool IsCheckDue => State is { IsEnabled: true } state
        && (state.NextCheck is not { } next
            || next <= time.GetUtcNow()
            || next > time.GetUtcNow() + Interval); // The clock was wrong.

    public void SetEnabled(bool isEnabled) => store.Change(state => state with { IsEnabled = isEnabled });

    public async Task CheckAsync(CancellationToken cancellationToken = default)
    {
        Release? latest;
        try
        {
            latest = await GetLatestAsync(cancellationToken);
        }
        catch (Exception e) when (IsDownloadError(e, cancellationToken) || e is JsonException)
        {
            store.Change(state => state with { NextCheck = time.GetUtcNow() + RetryInterval });
            throw new BackendException($"Unable to check for updates: {Describe(e)}", e);
        }

        var now = time.GetUtcNow();
        store.Change(state => state with { LastCheck = now, NextCheck = now + Interval, Latest = latest });
    }

    public async Task InstallAsync(Release release, IProgress<double> progress, CancellationToken cancellationToken = default)
    {
        if (release.DownloadUrl is null || release.Sha256 is null || !IsInstalled)
        {
            throw new BackendException("This update can't be installed from here.");
        }

        var file = Path.Combine(environment.DownloadFolder, "Espanso-Win-UI-Installer.exe");
        try
        {
            if (Directory.Exists(environment.DownloadFolder))
            {
                Directory.Delete(environment.DownloadFolder, recursive: true);
            }

            Directory.CreateDirectory(environment.DownloadFolder);
            await DownloadAsync(release, file, progress, cancellationToken);

            // Kept open until the installer starts, so that the file can't change after it is verified.
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken));
            if (!hash.Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new BackendException("The downloaded update is damaged. Try again.");
            }

            // It can take some seconds, because it checks if the certificate was revoked.
            var publisher = await Task.Run(() => environment.GetPublisher(file), cancellationToken);
            if (publisher != Publisher)
            {
                throw new BackendException("The downloaded update wasn't installed, because its signature isn't valid.");
            }

            environment.StartInstaller(file);
        }
        catch (Exception e) when (IsDownloadError(e, cancellationToken) || e is UnauthorizedAccessException or Win32Exception)
        {
            throw new BackendException($"Unable to install the update: {Describe(e)}", e);
        }
    }

    private static string Describe(Exception e) =>
        e is OperationCanceledException ? "the server didn't answer in time." : e.Message;

    private static bool IsDownloadError(Exception e, CancellationToken cancellationToken) =>
        e is HttpRequestException or IOException
        || (e is OperationCanceledException && !cancellationToken.IsCancellationRequested);

    private bool IsNewer(Release release) => Version.TryParse(release.Version, out var version) && version > environment.Version;

    private async Task<Release?> GetLatestAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        using var response = await http.GetAsync(LatestUrl, timeout.Token);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null; // There are no releases. It doesn't count drafts and previews.
        }

        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(timeout.Token);
        var release = JsonSerializer.Deserialize(json, UpdateJsonContext.Default.GitHubRelease)!;
        if (!Version.TryParse(release.TagName.TrimStart('v'), out var version) || !IsTrusted(release.HtmlUrl))
        {
            return null;
        }

        // The ones that aren't signed have another name.
        var asset = release.Assets.Find(asset => asset.Name == $"Espanso-Win-UI-Installer-{environment.Platform}.exe");
        var isUsable = asset?.Digest?.StartsWith(DigestPrefix, StringComparison.Ordinal) == true
            && IsTrusted(asset.BrowserDownloadUrl);
        return new Release(
            version.ToString(),
            release.HtmlUrl,
            isUsable ? asset!.BrowserDownloadUrl : null,
            isUsable ? asset!.Digest![DigestPrefix.Length..] : null,
            isUsable ? asset!.Size : 0);
    }

    // The page is opened by Windows, which would also run programs.
    private static bool IsTrusted(string url) => url.StartsWith(RepositoryUrl, StringComparison.Ordinal);

    private async Task DownloadAsync(Release release, string file, IProgress<double> progress, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        using var response = await http.GetAsync(release.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        response.EnsureSuccessStatusCode();
        await using var source = await response.Content.ReadAsStreamAsync(timeout.Token);
        await using var target = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None);

        var buffer = new byte[128 * 1024];
        long total = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, timeout.Token)) > 0)
        {
            total += read;
            if (total > release.Size)
            {
                throw new IOException("the file is larger than expected.");
            }

            await target.WriteAsync(buffer.AsMemory(0, read), timeout.Token);
            progress.Report((double)total / release.Size);
            timeout.CancelAfter(Timeout); // It is for each part, because the connection can be slow.
        }
    }
}
