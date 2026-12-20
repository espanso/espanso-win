using System.Net;
using System.Security.Cryptography;
using Espanso.UI.Core.Backend;
using Espanso.UI.Core.Management;
using Espanso.UI.Core.Updates;

namespace Espanso.UI.Tests;

public sealed class UpdateTests : IDisposable
{
    private const string Page = "https://github.com/espanso/espanso-win/releases/tag/v0.2.0";
    private const string Installer = "https://github.com/espanso/espanso-win/releases/download/v0.2.0/Espanso-Win-UI-Installer-x64.exe";

    private static readonly byte[] Content = [.. Enumerable.Range(0, 300_000).Select(i => (byte)i)];

    private readonly string _folder = Directory.CreateTempSubdirectory("espanso-ui-tests").FullName;
    private readonly FakeServer _server = new();
    private readonly FakeTime _time = new();
    private readonly List<string> _started = [];
    private string? _publisher = Updater.Publisher;

    public UpdateTests()
    {
        _server.Responses[Updater.LatestUrl] = () => Json(Release());
        _server.Responses[Installer] = () => new(HttpStatusCode.OK) { Content = new ByteArrayContent(Content) };
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private string StateFile => Path.Combine(_folder, "runtime", "state.json");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("0.1.0", "v0.2.0", true)]
    [InlineData("0.9.0", "v0.10.0", true)]
    [InlineData("0.2.0", "v0.2.0", false)]
    [InlineData("0.3.0", "v0.2.0", false)]
    [InlineData("0.1.0", "nightly", false)]
    public async Task Offers_only_newer_versions(string current, string tag, bool isOffered)
    {
        _server.Responses[Updater.LatestUrl] = () => Json(Release(tag));
        var updater = Create(current);

        await updater.CheckAsync(Cancellation);

        Assert.Equal(isOffered, updater.Available is not null);
    }

    [Fact]
    public async Task The_result_is_kept_for_the_next_process()
    {
        await Create().CheckAsync(Cancellation);

        Assert.Equal(new Release("0.2.0", Page, Installer, Hash(Content), Content.Length), Create().Available);
        Assert.Null(Create("0.2.0").Available);
    }

    [Fact]
    public async Task Checks_once_a_day()
    {
        var updater = Create();
        Assert.True(updater.IsCheckDue);

        await updater.CheckAsync(Cancellation);
        Assert.False(updater.IsCheckDue);
        _time.Now += TimeSpan.FromHours(23);
        Assert.False(updater.IsCheckDue);
        _time.Now += TimeSpan.FromHours(1);
        Assert.True(updater.IsCheckDue);

        _time.Now -= TimeSpan.FromDays(30);
        Assert.True(updater.IsCheckDue);
    }

    [Fact]
    public async Task A_failed_check_is_repeated_sooner_and_keeps_what_was_known()
    {
        var updater = Create();
        await updater.CheckAsync(Cancellation);
        var lastCheck = updater.State.LastCheck;
        _time.Now += TimeSpan.FromDays(1);

        Func<HttpResponseMessage>[] failures =
        [
            () => new(HttpStatusCode.Forbidden),
            () => Json("not json"),
            () => Json("{}"),
            () => throw new HttpRequestException("no network"),
        ];
        foreach (var failure in failures)
        {
            _server.Responses[Updater.LatestUrl] = failure;
            await Assert.ThrowsAsync<BackendException>(() => updater.CheckAsync(Cancellation));
        }

        Assert.NotNull(updater.Available);
        Assert.Equal(lastCheck, updater.State.LastCheck);
        Assert.False(updater.IsCheckDue);
        _time.Now += TimeSpan.FromHours(1);
        Assert.True(updater.IsCheckDue);
    }

    [Fact]
    public async Task No_releases_is_not_an_error()
    {
        _server.Responses[Updater.LatestUrl] = () => new(HttpStatusCode.NotFound);
        var updater = Create();

        await updater.CheckAsync(Cancellation);

        Assert.Null(updater.Available);
        Assert.False(updater.IsCheckDue);
    }

    [Fact]
    public async Task Without_a_signed_installer_for_this_computer_only_the_page_is_offered()
    {
        string[] releases =
        [
            Release(name: "Espanso-Win-UI-Installer-x64-unsigned.exe"),
            Release(name: "Espanso-Win-UI-Installer-ARM64.exe"),
            Release(digest: "null"),
            Release(digest: "\"md5:00\""),
            Release(url: "https://example.com/Espanso-Win-UI-Installer-x64.exe"),
        ];
        foreach (var release in releases)
        {
            _server.Responses[Updater.LatestUrl] = () => Json(release);
            var updater = Create();
            await updater.CheckAsync(Cancellation);

            Assert.Equal(Page, updater.Available!.PageUrl);
            Assert.Null(updater.Available.DownloadUrl);
            await Assert.ThrowsAsync<BackendException>(() => InstallAsync(updater));
        }

        Assert.Empty(_started);
    }

    [Fact]
    public async Task Ignores_a_release_with_the_page_in_another_site()
    {
        _server.Responses[Updater.LatestUrl] = () => Json(Release(page: "file:///C:/Windows/System32/calc.exe"));
        var updater = Create();

        await updater.CheckAsync(Cancellation);

        Assert.Null(updater.Available);
    }

    [Fact]
    public async Task Installs_a_verified_update()
    {
        var updater = Create();
        await updater.CheckAsync(Cancellation);
        Directory.CreateDirectory(Path.Combine(_folder, "download"));
        File.WriteAllText(Path.Combine(_folder, "download", "old.exe"), "");

        var progress = await InstallAsync(updater);

        var file = Assert.Single(_started);
        Assert.Equal(Content, File.ReadAllBytes(file));
        Assert.Equal([file], Directory.GetFiles(Path.Combine(_folder, "download")));
        Assert.Equal(1, progress[^1]);
    }

    [Fact]
    public async Task Does_not_start_what_it_cannot_verify()
    {
        var updater = Create();
        await updater.CheckAsync(Cancellation);

        foreach (var publisher in new[] { null, "Someone Else" })
        {
            _publisher = publisher;
            var e = await Assert.ThrowsAsync<BackendException>(() => InstallAsync(updater));
            Assert.Contains("signature", e.Message);
        }

        _publisher = Updater.Publisher;
        byte[][] contents = [[.. Content[..^1], 0], Content[..^1], [.. Content, 0]]; // Changed, incomplete, and longer.
        foreach (var content in contents)
        {
            _server.Responses[Installer] = () => new(HttpStatusCode.OK) { Content = new ByteArrayContent(content) };
            await Assert.ThrowsAsync<BackendException>(() => InstallAsync(updater));
        }

        Assert.Empty(_started);
    }

    [Fact]
    public async Task The_installer_cannot_be_replaced_after_it_is_verified()
    {
        var updater = Create(start: file => Assert.Throws<IOException>(() => File.WriteAllText(file, "other")));
        await updater.CheckAsync(Cancellation);

        await InstallAsync(updater);

        Assert.Single(_started);
    }

    [Fact]
    public async Task A_copy_that_was_not_installed_is_not_updated()
    {
        var updater = Create(isInstalled: false);
        await updater.CheckAsync(Cancellation);

        Assert.False(new UpdatesViewModel(updater).CanInstall);
        await Assert.ThrowsAsync<BackendException>(() => InstallAsync(updater));
        Assert.Empty(_started);
    }

    [Fact]
    public async Task The_user_can_turn_off_the_checks_and_still_check()
    {
        var viewModel = new UpdatesViewModel(Create()) { IsEnabled = false };

        await viewModel.CheckIfDueAsync();
        Assert.Equal(0, _server.Requests);
        Assert.False(Create().IsCheckDue);
        Assert.Equal("Not checked yet.", viewModel.Status);

        await viewModel.CheckAsync();
        Assert.Equal("0.2.0", viewModel.Available?.Version);
        Assert.StartsWith("Version 0.2.0 is available.", viewModel.Status);
        Assert.False(Create().State.IsEnabled);
    }

    [Fact]
    public async Task Only_a_check_that_the_user_asked_for_shows_its_error()
    {
        _server.Responses[Updater.LatestUrl] = () => throw new HttpRequestException("no network");
        var viewModel = new UpdatesViewModel(Create());

        await viewModel.CheckIfDueAsync();
        Assert.False(viewModel.HasError);

        await viewModel.CheckAsync();
        Assert.Contains("no network", viewModel.Error);
        Assert.True(viewModel.IsIdle);
    }

    [Fact]
    public async Task The_window_closes_only_if_the_installer_started()
    {
        var viewModel = new UpdatesViewModel(Create());
        var closed = 0;
        viewModel.CloseRequested += (_, _) => closed++;
        await viewModel.CheckAsync();

        _publisher = null;
        await viewModel.InstallAsync();
        Assert.Equal((0, true, true), (closed, viewModel.HasError, viewModel.IsIdle));

        _publisher = Updater.Publisher;
        await viewModel.InstallAsync();
        Assert.Equal((1, false), (closed, viewModel.HasError));
    }

    [Fact]
    public void A_damaged_state_is_ignored()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StateFile)!);
        File.WriteAllText(StateFile, "{");
        Assert.True(Create().State.IsEnabled);

        File.WriteAllText(StateFile, "{}");
        Assert.True(Create().State.IsEnabled);
    }

    [Fact]
    public void Reads_the_publisher_only_from_a_valid_signature()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var dotnet = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "dotnet.exe");
        Assert.Equal(".NET", Authenticode.GetPublisher(dotnet));

        var changed = Path.Combine(_folder, "changed.exe");
        var bytes = File.ReadAllBytes(dotnet);
        bytes[bytes.Length / 2] ^= 1;
        File.WriteAllBytes(changed, bytes);
        Assert.Null(Authenticode.GetPublisher(changed));

        Assert.Null(Authenticode.GetPublisher(typeof(UpdateTests).Assembly.Location)); // Not signed.
        Assert.Null(Authenticode.GetPublisher(Path.Combine(_folder, "missing.exe")));
    }

    private static string Hash(byte[] content) => Convert.ToHexString(SHA256.HashData(content));

    private static HttpResponseMessage Json(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json) };

    private static string Release(
        string tag = "v0.2.0",
        string page = Page,
        string name = "Espanso-Win-UI-Installer-x64.exe",
        string url = Installer,
        string? digest = null) => $$"""
        {
          "tag_name": "{{tag}}",
          "html_url": "{{page}}",
          "body": "ignored",
          "assets": [
            {
              "name": "{{name}}",
              "browser_download_url": "{{url}}",
              "digest": {{digest ?? $"\"sha256:{Hash(Content)}\""}},
              "size": {{Content.Length}}
            }
          ]
        }
        """;

    private static async Task<List<double>> InstallAsync(Updater updater)
    {
        var progress = new ProgressList();
        await updater.InstallAsync(updater.Available!, progress, Cancellation);
        return progress.Values;
    }

    private Updater Create(string version = "0.1.0", bool isInstalled = true, Action<string>? start = null) => new(
        new UpdateStore(StateFile),
        new HttpClient(_server, disposeHandler: false),
        new UpdateEnvironment(
            Version.Parse(version),
            "x64",
            isInstalled,
            Path.Combine(_folder, "download"),
            _ => _publisher,
            file =>
            {
                start?.Invoke(file);
                _started.Add(file);
            }),
        _time);

    private sealed class ProgressList : IProgress<double>
    {
        public List<double> Values { get; } = [];

        public void Report(double value) => Values.Add(value);
    }

    private sealed class FakeTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FakeServer : HttpMessageHandler
    {
        public Dictionary<string, Func<HttpResponseMessage>> Responses { get; } = [];

        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            return Task.FromResult(Responses[request.RequestUri!.AbsoluteUri]());
        }
    }
}
