using System.Text;
using Espanso.UI.Core.Backend;

namespace Espanso.UI.Tests;

public sealed class BackendTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("espanso-ui-tests").FullName;
    private readonly FakeCli _cli = new();
    private readonly EspansoPaths _paths;

    public BackendTests()
    {
        var config = Path.Combine(_folder, "espanso");
        Directory.CreateDirectory(Path.Combine(config, "match"));
        _paths = new EspansoPaths(config, Path.Combine(config, "match", "packages"), Path.Combine(_folder, "runtime"));
    }

    private string DefaultFile => Path.Combine(_paths.Config!, "config", "default.yml");

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Reads_the_options_of_a_match()
    {
        Write("match/base.yml", """
            # The matches
            matches:
              # 🙂 A date
              - triggers: [":d", ":date", ""]
                label: Today
                replace: "{{day}}"
                word: true
                vars:
                  - name: day
                    type: date
                    params:
                      format: "%Y"
                search_terms: [now, 2026]

              # The next one
              - regex: "a+"
                markdown: "**b**"
            """);

        var file = Assert.Single((await GetMatchesAsync()).Files);

        Assert.Equal(("base.yml", null, null), (file.Name, file.Package, file.Error));
        Assert.Equal(2, file.Matches.Count);
        var match = file.Matches[0];
        Assert.Equal([":d", ":date"], match.Triggers);
        Assert.Equal(("Today", MatchKind.Text, "{{day}}"), (match.Label, match.Kind, match.Content));
        Assert.Equal([KeyValuePair.Create("word", "true")], match.Options);
        Assert.Equal([new MatchVariable("day", "date", "format: \"%Y\"")], match.Variables);
        Assert.Equal(["now", "2026"], match.SearchTerms);
        Assert.Equal(("a+", MatchKind.Markdown, 1), (file.Matches[1].Regex, file.Matches[1].Kind, file.Matches[1].Index));
        Assert.Equal("regex: \"a+\"\nmarkdown: \"**b**\"", file.Matches[1].Source);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public async Task The_source_has_no_indentation_or_comments_of_the_next_match(string lineBreak)
    {
        var yaml = """
            matches:
              - trigger: ":a" # 🙂
                replace: |
                  one
                    two
                  # not a comment

              # About the next one
              - trigger: ":b"
                replace: b
            """;
        Write("match/base.yml", yaml.ReplaceLineEndings(lineBreak));

        var match = Assert.Single((await GetMatchesAsync()).Files).Matches[0];

        Assert.Equal("one\n  two\n# not a comment\n", match.Content);
        Assert.Equal("trigger: \":a\" # 🙂\nreplace: |\n  one\n    two\n  # not a comment", match.Source);
    }

    [Theory]
    [InlineData("trigger: a\nsearch_terms: [b, c]")]
    [InlineData("trigger: a\nsearch_terms: [b, [c, {d: e}] ]")]
    [InlineData("{trigger: a, replace: {b: [] }}")]
    [InlineData("trigger: a\nreplace:")]
    public async Task The_source_is_complete(string yaml)
    {
        Write("match/base.yml", $"matches:\n  - {yaml.Replace("\n", "\n    ")}\n\n  # About the next one\n  - trigger: z\n");

        Assert.Equal(yaml, Assert.Single((await GetMatchesAsync()).Files).Matches[0].Source);
    }

    [Fact]
    public async Task Says_which_matches_espanso_uses()
    {
        Write("match/base.yml", """
            matches:
              - trigger: ":same"
                replace: "1"
              - trigger: ":mail"
                form: "Hi [[ name ]] \\{x\\}"
              - trigger: ":empty"
            """);
        Write("match/_unused.yml", "matches: [{trigger: ':same', replace: '2'}]");
        _cli.Output = """
            [
              {"triggers": [":same"], "replace": "1", "label": null},
              {"triggers": [":mail"], "replace": "Hi {{form1.name}} { x }", "label": null},
              {"triggers": [":elsewhere"], "replace": "3", "label": "L"}
            ]
            """;

        var list = await GetMatchesAsync();

        Assert.Equal(["base.yml", "_unused.yml", "Other files"], list.Files.Select(file => file.Name));
        Assert.Equal([false], list.Files[1].Matches.Select(match => match.IsUsed));
        Assert.Equal([true, true, false], list.Files[0].Matches.Select(match => match.IsUsed));
        Assert.Equal(MatchKind.None, list.Files[0].Matches[2].Kind);
        var other = Assert.Single(list.Files[2].Matches);
        Assert.Equal((null, "L", "3", true), (other.SourceFile, other.Label, other.Content, other.IsUsed));
        Assert.Equal(["match", "list", "--json"], Assert.Single(_cli.Calls));
    }

    [Fact]
    public async Task An_invalid_file_does_not_hide_the_others()
    {
        Write("match/bad.yml", "matches:\n  - trigger: 'a\n    x: [");
        Write("match/empty.yml", "# nothing\n");
        Write("match/good.yml", "matches: [{trigger: a, replace: b}]");

        var files = (await GetMatchesAsync()).Files;

        Assert.StartsWith("Line ", files[0].Error);
        Assert.Equal([null, null], files.Skip(1).Select(file => file.Error));
        Assert.Single(files[2].Matches);
    }

    [Fact]
    public async Task Understands_the_unquoted_triggers_that_espanso_accepts()
    {
        Write("match/smile.yml", "matches:\n  - triggers: [:->, :-), :>hello]\n    replace: smile\n");

        var file = Assert.Single((await GetMatchesAsync()).Files);

        Assert.Null(file.Error);
        Assert.Equal([":->", ":-)", ":>hello"], Assert.Single(file.Matches).Triggers);
    }

    [Fact]
    public async Task Without_espanso_it_still_reads_the_files()
    {
        Write("match/base.yml", "matches: [{trigger: a, replace: b}]");
        _cli.ExitCode = 1;
        _cli.Error = "unable to list matches: missing default.yml\n";

        var list = await GetMatchesAsync();

        Assert.Equal("unable to list matches: missing default.yml", list.Problem);
        Assert.Null(Assert.Single(Assert.Single(list.Files).Matches).IsUsed);
    }

    [Fact]
    public async Task Reads_the_packages()
    {
        Write("match/packages/hub/_manifest.yml", "name: hub\ntitle: From hub\ndescription: D\nversion: 0.1.0\nauthor: A\n");
        Write("match/packages/hub/_pkgsource.yml", "hub");
        Write("match/packages/hub/package.yml", "matches: [{trigger: a, replace: b}]");
        Write("match/packages/hub/more/extra.yml", "matches: []");
        Write("match/packages/git/_manifest.yml", "name: git\ntitle: T\ndescription: D\nversion: 1.0.0\nauthor: A\n");
        Write("match/packages/git/_pkgsource.yml", "!git\nrepo_url: https://example.com/x\nrepo_branch: null\nuse_native_git: false\n");
        Write("match/packages/old/package.yml", "matches: []");

        var packages = await new PackageService(_paths, _cli).GetInstalledAsync(Cancellation);

        Assert.Equal(
            [
                new PackageInfo("git", "1.0.0") { Title = "T", Description = "D", Author = "A", Repository = "https://example.com/x" },
                new PackageInfo("hub", "0.1.0") { Title = "From hub", Description = "D", Author = "A" },
                new PackageInfo("old", null),
            ],
            packages);

        var files = (await GetMatchesAsync()).Files;
        Assert.Equal([@"hub\more\extra.yml", "hub", "old"], files.Select(file => file.Name));
        Assert.Equal(["hub", "hub", "old"], files.Select(file => file.Package));
    }

    [Fact]
    public async Task Installs_and_uninstalls_packages()
    {
        var service = new PackageService(_paths, _cli);
        await service.InstallAsync("smile", Cancellation);
        await service.UninstallAsync("smile", Cancellation);
        Assert.Equal([["package", "install", "smile"], ["package", "uninstall", "smile"]], _cli.Calls);

        _cli.ExitCode = 2;
        _cli.Error = "unable to install package: not found\n";
        var error = await Assert.ThrowsAsync<BackendException>(() => service.InstallAsync("nope", Cancellation));
        Assert.Equal("unable to install package: not found", error.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("--git=x")]
    [InlineData("..")]
    [InlineData(@"a\b")]
    [InlineData("a b")]
    public async Task Rejects_names_that_are_not_packages(string name)
    {
        var service = new PackageService(_paths, _cli);

        await Assert.ThrowsAsync<BackendException>(() => service.UninstallAsync(name, Cancellation));
        Assert.Empty(_cli.Calls);
    }

    [Fact]
    public async Task Reads_the_options_of_default_yml()
    {
        var store = new ConfigStore(_paths);
        await Assert.ThrowsAsync<BackendException>(() => store.GetOptionsAsync(Cancellation));

        Write("config/default.yaml", "# Options\ntoggle_key: ALT # twice\nbackend:\nsearch_trigger: 'null'\nword_separators:\n  - ' '\n  - '.'\n");
        var options = await store.GetOptionsAsync(Cancellation);

        Assert.EndsWith("default.yaml", options.Path);
        Assert.Equal(
            [
                KeyValuePair.Create("toggle_key", "ALT"),
                KeyValuePair.Create("search_trigger", "null"),
                KeyValuePair.Create("word_separators", "- ' '\n- '.'"),
            ],
            options.Values);

        Write("config/default.yml", "just a text");
        var error = await Assert.ThrowsAsync<BackendException>(() => store.GetOptionsAsync(Cancellation));
        Assert.StartsWith("Unable to read default.yml.", error.Message);
    }

    [Theory]
    [InlineData("# 🙂 Mine\r\nbackend: auto   # why\r\nother: [1,  2]\r\n", "# 🙂 Mine\r\nbackend: inject   # why\r\nother: [1,  2]\r\n")]
    [InlineData("backend: 'auto'\n", "backend: inject\n")]
    [InlineData("backend:   # nothing\na: 1\n", "backend: inject   # nothing\na: 1\n")]
    [InlineData("a: 1\nbackend:", "a: 1\nbackend: inject")]
    [InlineData("backend: ~\n", "backend: inject\n")]
    [InlineData("# backend: auto\na: 1", "# backend: auto\na: 1\nbackend: inject\n")]
    [InlineData("a: 1\r\n", "a: 1\r\nbackend: inject\r\n")]
    [InlineData("\uFEFFa: 1\n", "\uFEFFa: 1\nbackend: inject\n")]
    [InlineData("", "backend: inject\n")]
    public async Task Changes_only_one_option_of_the_file(string text, string expected)
    {
        Write("config/default.yml", text);
        await new ConfigStore(_paths).SetOptionAsync("backend", "inject", cancellationToken: Cancellation);
        Assert.Equal(Encoding.UTF8.GetBytes(expected), await File.ReadAllBytesAsync(DefaultFile, Cancellation));
    }

    [Theory]
    [InlineData("{a: 1}\n")]
    [InlineData("a: &x auto\nbackend: *x\n")]
    [InlineData("backend: &x auto\na: *x\n")]
    [InlineData("backend:\n  - auto\n")]
    [InlineData("a: 1\n...\n")]
    [InlineData("backend: [")]
    [InlineData("a text")]
    public async Task Does_not_touch_a_file_that_it_could_damage(string text)
    {
        Write("config/default.yml", text);
        var error = await Assert.ThrowsAsync<BackendException>(
            () => new ConfigStore(_paths).SetOptionAsync("backend", "inject", cancellationToken: Cancellation));
        Assert.StartsWith("Unable to change default.yml.", error.Message);
        Assert.Equal(text, await File.ReadAllTextAsync(DefaultFile, Cancellation));
    }

    [Theory]
    [InlineData(".search", "search_trigger: \".search\" # mine\n")]
    [InlineData("true", "search_trigger: \"true\" # mine\n")]
    [InlineData(" a\\b \"c\": #🙂\t", "search_trigger: \" a\\\\b \\\"c\\\": #🙂\\t\" # mine\n")]
    public async Task Writes_any_text_with_quotes(string value, string expected)
    {
        Write("config/default.yml", "search_trigger: off # mine\n");
        var store = new ConfigStore(_paths);
        await store.SetOptionAsync("search_trigger", value, isText: true, Cancellation);
        Assert.Equal(expected, await File.ReadAllTextAsync(DefaultFile, Cancellation));
        Assert.Equal(value, Assert.Single((await store.GetOptionsAsync(Cancellation)).Values).Value);
    }

    [Fact]
    public async Task Does_not_touch_a_file_that_is_not_utf8()
    {
        byte[] bytes = [.. "a: caf"u8, 0xE9, (byte)'\n'];
        Write("config/default.yml", "");
        await File.WriteAllBytesAsync(DefaultFile, bytes, Cancellation);
        await Assert.ThrowsAsync<BackendException>(
            () => new ConfigStore(_paths).SetOptionAsync("backend", "inject", cancellationToken: Cancellation));
        Assert.Equal(bytes, await File.ReadAllBytesAsync(DefaultFile, Cancellation));
    }

    [Fact]
    public async Task Keeps_all_the_changes_made_at_the_same_time()
    {
        Write("config/default.yml", "# Mine\n");
        var store = new ConfigStore(_paths);
        await Task.WhenAll(Enumerable.Range(0, 20).Select(i => store.SetOptionAsync($"option{i}", $"{i}", cancellationToken: Cancellation)));
        Assert.Equal(20, (await store.GetOptionsAsync(Cancellation)).Values.Count);
    }

    [Fact]
    public async Task Espanso_is_running_while_the_worker_has_its_lock()
    {
        var daemon = new DaemonClient(_paths, _cli);
        Assert.False(await daemon.IsRunningAsync(Cancellation));

        var path = Path.Combine(Directory.CreateDirectory(_paths.Runtime).FullName, "espanso-worker.lock");
        using (var worker = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete))
        {
            Assert.False(await daemon.IsRunningAsync(Cancellation));
#pragma warning disable CA1416 // The tests only run on Windows.
            worker.Lock(0, long.MaxValue);
#pragma warning restore CA1416
            Assert.True(await daemon.IsRunningAsync(Cancellation));
        }

        Assert.False(await daemon.IsRunningAsync(Cancellation));
    }

    [Fact]
    public async Task Starting_runs_the_launcher_and_waits_for_the_worker()
    {
        var path = Path.Combine(Directory.CreateDirectory(_paths.Runtime).FullName, "espanso-worker.lock");
        using var worker = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);
#pragma warning disable CA1416 // The tests only run on Windows.
        _cli.OnLaunch = () => Task.Delay(500).ContinueWith(_ => worker.Lock(0, long.MaxValue));
#pragma warning restore CA1416
        var daemon = new DaemonClient(_paths, _cli);

        await daemon.StartAsync(Cancellation);

        Assert.Equal(["launcher"], Assert.Single(_cli.Launches));
        Assert.True(await daemon.IsRunningAsync(Cancellation));
    }

    [Fact]
    public async Task Starting_fails_if_the_worker_does_not_run_in_time()
    {
        var daemon = new DaemonClient(_paths, _cli, TimeSpan.FromMilliseconds(300));

        var error = await Assert.ThrowsAsync<BackendException>(() => daemon.StartAsync(Cancellation));

        Assert.Contains("didn't start", error.Message);
    }

    [Fact]
    public async Task The_log_can_be_missing()
    {
        var log = new LogSource(_paths);
        Assert.Equal("", await log.ReadAsync(Cancellation));

        Directory.CreateDirectory(_paths.Runtime);
        File.WriteAllText(_paths.LogFile, "línea\n");
        Assert.Equal("línea\n", await log.ReadAsync(Cancellation));
    }

    [Fact]
    public void Finds_the_folders_like_espanso()
    {
        string exe = Path.Combine(_folder, "exe"), home = Path.Combine(_folder, "home");
        string appData = Path.Combine(_folder, "roaming"), local = Path.Combine(_folder, "local");
        var variables = new Dictionary<string, string?>();
        EspansoPaths Find() => EspansoPaths.Find(variables.GetValueOrDefault, exe, home, appData, local);

        Assert.Equal(new EspansoPaths(null, null, Path.Combine(local, "espanso")), Find());

        var config = Directory.CreateDirectory(Path.Combine(appData, "espanso")).FullName;
        Assert.Equal(new EspansoPaths(config, Path.Combine(config, @"match\packages"), Path.Combine(local, "espanso")), Find());

        Directory.CreateDirectory(Path.Combine(config, "packages"));
        Directory.CreateDirectory(Path.Combine(exe, ".espanso-runtime"));
        Assert.Equal(new EspansoPaths(config, Path.Combine(config, "packages"), Path.Combine(exe, ".espanso-runtime")), Find());

        variables["ESPANSO_CONFIG_DIR"] = _paths.Config!.Replace('\\', '/');
        variables["ESPANSO_PACKAGE_DIR"] = Path.Combine(_folder, "p");
        variables["ESPANSO_RUNTIME_DIR"] = Path.Combine(_folder, "r");
        Assert.Equal(new EspansoPaths(_paths.Config, Path.Combine(_folder, "p"), Path.Combine(_folder, "r")), Find());
    }

    [Fact]
    public void Finds_espanso_next_to_the_ui_and_then_in_the_path()
    {
        string ui = Directory.CreateDirectory(Path.Combine(_folder, "ui")).FullName;
        string installed = Directory.CreateDirectory(Path.Combine(_folder, "installed")).FullName;
        Assert.Null(EspansoCli.FindExecutable(ui, null));

        File.WriteAllText(Path.Combine(installed, "espansod.exe"), "");
        Assert.Equal(Path.Combine(installed, "espansod.exe"), EspansoCli.FindExecutable(ui, $@"relative;;{installed}"));

        File.WriteAllText(Path.Combine(ui, "espanso.exe"), "");
        Assert.Equal(Path.Combine(ui, "espanso.exe"), EspansoCli.FindExecutable(ui, installed));
    }

    [Fact]
    public async Task Runs_commands()
    {
        var cli = new EspansoCli(Environment.GetEnvironmentVariable("ComSpec"));
        var result = await cli.RunAsync(["/c", "echo out& echo err>&2& exit 3"], TimeSpan.FromSeconds(30), Cancellation);
        Assert.Equal((3, "out", "err"), (result.ExitCode, result.Output.Trim(), result.Error.Trim()));

        await Assert.ThrowsAsync<BackendException>(() => cli.RunAsync(["/c", "pause"], TimeSpan.Zero, Cancellation));
        await Assert.ThrowsAsync<BackendException>(
            () => new EspansoCli(null).RunAsync(["--version"], TimeSpan.FromSeconds(30), Cancellation));
    }

    [Fact]
    public async Task Watches_the_yaml_files()
    {
        var changes = new SemaphoreSlim(0);
        using var watcher = new ConfigWatcher(_paths.Config!, () => changes.Release(), TimeSpan.FromMilliseconds(200));

        Write("match/espanso.log", "not yaml");
        Assert.False(await changes.WaitAsync(TimeSpan.FromMilliseconds(600), Cancellation));

        Write("match/new.yml", "matches: []");
        Write("match/new.yml", "matches: [{trigger: a, replace: b}]");
        Assert.True(await changes.WaitAsync(TimeSpan.FromSeconds(30), Cancellation));
        Assert.False(await changes.WaitAsync(TimeSpan.FromMilliseconds(600), Cancellation));
    }

    private Task<MatchList> GetMatchesAsync() => new MatchCatalog(_paths, _cli).GetMatchesAsync(Cancellation);

    private void Write(string path, string text)
    {
        var full = Path.Combine(_paths.Config!, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    private sealed class FakeCli : IEspansoCli
    {
        public int ExitCode { get; set; }

        public string Output { get; set; } = "[]";

        public string Error { get; set; } = "";

        public List<IReadOnlyList<string>> Calls { get; } = [];

        public Task<CliResult> RunAsync(
            IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken = default)
        {
            Calls.Add(arguments);
            return Task.FromResult(new CliResult(ExitCode, Output, Error));
        }

        public List<IReadOnlyList<string>> Launches { get; } = [];

        /// <summary>What the launched command does.</summary>
        public Action? OnLaunch { get; set; }

        public void Launch(IReadOnlyList<string> arguments)
        {
            Launches.Add(arguments);
            OnLaunch?.Invoke();
        }
    }
}
