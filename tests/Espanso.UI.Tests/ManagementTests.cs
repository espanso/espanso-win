using Espanso.UI.Core.Backend;
using Espanso.UI.Core.Backend.Mocks;
using Espanso.UI.Core.Management;
using Espanso.UI.Core.Updates;

namespace Espanso.UI.Tests;

public class ManagementTests
{
    [Fact]
    public async Task Shows_the_matches_of_all_the_files_or_of_one()
    {
        var viewModel = new MatchesViewModel(new MockMatchCatalog());
        await viewModel.LoadAsync();

        Assert.Equal([("All matches", "3"), ("base.yml", "2"), ("smile", "1")], viewModel.Files.Select(file => (file.Name, file.Count)));
        Assert.Equal((0, "3 matches"), (viewModel.SelectedFileIndex, viewModel.ResultCount));
        Assert.Equal(":espanso", viewModel.Selected?.Title);

        viewModel.SelectedFileIndex = 2;
        Assert.Equal(":)", Assert.Single(viewModel.Results).Title);
        Assert.Contains(viewModel.Selected!.Details, detail => (detail.Name, detail.Value) == ("Package", "smile"));
    }

    [Theory]
    [InlineData("TODAY", ":date")]
    [InlineData("hi THERE", ":espanso")]
    [InlineData(":)", ":)")]
    public async Task Searches_every_word_in_triggers_labels_and_contents(string query, string expected)
    {
        var viewModel = new MatchesViewModel(new MockMatchCatalog());
        await viewModel.LoadAsync();

        viewModel.Query = query;

        Assert.Equal(expected, Assert.Single(viewModel.Results).Title);
    }

    [Fact]
    public async Task Without_results_there_is_no_selection()
    {
        var viewModel = new MatchesViewModel(new MockMatchCatalog());
        await viewModel.LoadAsync();

        viewModel.Query = "nothing like this";

        Assert.Equal((true, true, -1), (viewModel.HasNoResults, viewModel.HasNoSelection, viewModel.SelectedIndex));
    }

    [Fact]
    public async Task Loading_again_keeps_the_file_the_search_and_the_match()
    {
        var catalog = new MockMatchCatalog();
        var viewModel = new MatchesViewModel(catalog);
        await viewModel.LoadAsync();
        viewModel.SelectedFileIndex = 1;
        viewModel.SelectedIndex = 1;

        // Like a list does when its items change.
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(viewModel.Files))
            {
                viewModel.SelectedFileIndex = -1;
            }
            else if (e.PropertyName == nameof(viewModel.Results))
            {
                viewModel.SelectedIndex = -1;
            }
        };
        var first = new MatchFile(@"C:\mock\match\a.yml", "a.yml", []) { Error = "Line 1: bad" };
        catalog.Matches = new MatchList([first, .. catalog.Matches.Files], "No espanso.");
        await viewModel.LoadAsync();

        Assert.Equal("base.yml", viewModel.Files[viewModel.SelectedFileIndex].Name);
        Assert.Equal(":date", viewModel.Selected?.Title);
        Assert.Equal(
            ["a.yml can't be read. Line 1: bad", "We don't know which matches espanso uses. No espanso."],
            viewModel.Problems.Split(Environment.NewLine));

        // The selected file isn't there anymore.
        catalog.Matches = new MatchList([first]);
        await viewModel.LoadAsync();
        Assert.Equal((0, true), (viewModel.SelectedFileIndex, viewModel.HasNoSelection));
    }

    [Fact]
    public void Says_why_a_match_does_not_work()
    {
        static string GetNotice(MatchEntry match) => new MatchItem(new MatchFile("a.yml", "a.yml", [match]), match).Notice;
        var match = new MatchEntry("a.yml", 0, ["a"]) { Content = "b" };

        Assert.Equal("", GetNotice(match));
        Assert.Equal("", GetNotice(match with { IsUsed = true }));
        Assert.Contains("doesn't use", GetNotice(match with { IsUsed = false }));
        Assert.Contains("nothing to insert", GetNotice(match with { IsUsed = false, Kind = MatchKind.None }));
    }

    [Fact]
    public async Task Settings_show_the_defaults_and_the_unknown_options()
    {
        var viewModel = new SettingsViewModel(new MockConfigStore());
        await viewModel.LoadAsync();

        var toggleKey = FindSetting(viewModel, "toggle_key");
        Assert.Equal("Alt", toggleKey.ChoiceLabels[toggleKey.ChoiceIndex]);
        Assert.False(FindSetting(viewModel, "preserve_clipboard").IsOn);
        Assert.True(FindSetting(viewModel, "show_icon").IsOn);
        Assert.Equal(100, FindSetting(viewModel, "clipboard_threshold").Number);
        var shortcut = FindSetting(viewModel, "search_shortcut");
        Assert.Equal(("Alt", "Space"), (shortcut.ModifierLabels[shortcut.ModifierIndex], shortcut.KeyLabels[shortcut.KeyIndex]));
        Assert.Equal("", FindSetting(viewModel, "search_trigger").Text);
        Assert.Equal(("max_form_width", "900"), (Assert.Single(viewModel.Others).Title, viewModel.Others[0].Value));
    }

    [Fact]
    public async Task Settings_are_saved_when_they_change()
    {
        var store = new MockConfigStore();
        var viewModel = new SettingsViewModel(store);
        await viewModel.LoadAsync();
        var original = store.Options;

        // What the controls do while they are created, or with a text that isn't valid.
        FindSetting(viewModel, "show_icon").IsOn = true;
        FindSetting(viewModel, "toggle_key").ChoiceIndex = -1;
        FindSetting(viewModel, "toggle_key").IsOn = true;
        FindSetting(viewModel, "clipboard_threshold").Number = double.NaN;
        Assert.Same(original, store.Options);

        FindSetting(viewModel, "show_icon").IsOn = false;
        FindSetting(viewModel, "toggle_key").ChoiceIndex = 0;
        FindSetting(viewModel, "clipboard_threshold").Number = 250;

        var values = store.Options.Values.ToDictionary();
        Assert.Equal(("false", "OFF", "250"), (values["show_icon"], values["toggle_key"], values["clipboard_threshold"]));
        Assert.Equal(5, values.Count);
    }

    [Fact]
    public void The_shortcut_keys_are_the_ones_of_espanso()
    {
        Assert.Equal(15, ShortcutKeys.Modifiers.Count);
        Assert.Equal(78, ShortcutKeys.Keys.Count);
        Assert.Equal("None", ShortcutKeys.Modifiers[0].Label);
        Assert.Contains(new SettingChoice("ALT+SHIFT", "Alt + Shift"), ShortcutKeys.Modifiers);
    }

    [Theory]
    [InlineData("ALT+SPACE", "Alt", "Space")]
    [InlineData("shift + Option+f12", "Alt + Shift", "F12")]
    [InlineData("CMD+NUMPAD3", "Windows", "Numpad 3")]
    [InlineData("ALT+RAW(33)", null, null)]
    [InlineData("CTRL", null, null)]
    [InlineData("A", null, null)]
    [InlineData("", null, null)]
    public void Finds_the_keys_of_a_shortcut(string shortcut, string? modifier, string? key)
    {
        var (modifierIndex, keyIndex) = ShortcutKeys.Find(shortcut);
        Assert.Equal(modifier, modifierIndex < 0 ? null : ShortcutKeys.Modifiers[modifierIndex].Label);
        Assert.Equal(key, keyIndex < 0 ? null : ShortcutKeys.Keys[keyIndex].Label);
    }

    [Fact]
    public async Task The_shortcut_can_be_changed_and_disabled()
    {
        var store = new MockConfigStore();
        var viewModel = new SettingsViewModel(store);
        await viewModel.LoadAsync();
        var shortcut = FindSetting(viewModel, "search_shortcut");
        string Saved() => store.Options.Values.ToDictionary()["search_shortcut"];

        shortcut.KeyIndex = shortcut.KeyLabels.IndexOf("F9");
        Assert.Equal("ALT+F9", Saved());
        shortcut.ModifierIndex = shortcut.ModifierLabels.IndexOf("Ctrl + Shift");
        Assert.Equal("CTRL+SHIFT+F9", Saved());

        shortcut.ModifierIndex = 0;
        Assert.Equal(("OFF", false, "F9"), (Saved(), shortcut.HasKey, shortcut.KeyLabels[shortcut.KeyIndex]));
        shortcut.ModifierIndex = shortcut.ModifierLabels.IndexOf("Alt");
        Assert.Equal(("ALT+F9", true), (Saved(), shortcut.HasKey));

        // One that isn't in the lists is replaced only when the user chooses something.
        store.Options = store.Options with { Values = [KeyValuePair.Create("search_shortcut", "ALT+RAW(33)")] };
        await viewModel.LoadAsync();
        Assert.Equal((-1, -1, "ALT+RAW(33)"), (shortcut.ModifierIndex, shortcut.KeyIndex, Saved()));
        shortcut.KeyIndex = shortcut.KeyLabels.IndexOf("Tab");
        Assert.Equal("ALT+TAB", Saved());
    }

    [Fact]
    public async Task The_search_trigger_is_off_when_it_is_empty()
    {
        var store = new MockConfigStore();
        var viewModel = new SettingsViewModel(store);
        await viewModel.LoadAsync();
        var trigger = FindSetting(viewModel, "search_trigger");

        trigger.Text = ".search";
        Assert.Equal(".search", store.Options.Values.ToDictionary()["search_trigger"]);
        trigger.Text = " ";
        Assert.Equal(("OFF", ""), (store.Options.Values.ToDictionary()["search_trigger"], trigger.Text));
    }

    [Fact]
    public async Task A_setting_that_is_not_saved_goes_back()
    {
        var store = new MockConfigStore { WriteError = "It's read-only" };
        var viewModel = new SettingsViewModel(store);
        await viewModel.LoadAsync();
        var setting = FindSetting(viewModel, "show_icon");

        setting.IsOn = false;
        Assert.Equal((true, "It's read-only"), (setting.IsOn, viewModel.SaveError));

        store.WriteError = null;
        setting.IsOn = false;
        Assert.Equal((false, false), (setting.IsOn, viewModel.HasSaveError));
    }

    private static SettingItem FindSetting(SettingsViewModel viewModel, string key) =>
        viewModel.Groups.SelectMany(group => group.Items).Single(item => item.Key == key);

    [Fact]
    public async Task Installs_and_uninstalls_packages()
    {
        var viewModel = new PackagesViewModel(new MockPackageService());
        await viewModel.LoadAsync();
        Assert.False(viewModel.CanInstall);

        viewModel.NewName = " smile ";
        Assert.True(viewModel.CanInstall);
        await viewModel.InstallAsync();

        Assert.Equal(["basic-emojis", "smile"], viewModel.Packages.Select(package => package.Name));
        Assert.Equal(("Installed smile.", "", "", true), (viewModel.Message, viewModel.Error, viewModel.NewName, viewModel.IsIdle));

        await viewModel.UninstallAsync(viewModel.Packages[0]);
        Assert.Equal("smile", Assert.Single(viewModel.Packages).Name);
    }

    [Fact]
    public async Task Shows_why_a_package_cannot_be_installed()
    {
        var viewModel = new PackagesViewModel(new FailingPackageService()) { NewName = "nope" };

        await viewModel.InstallAsync();

        Assert.Equal(("", "not found", "nope", true), (viewModel.Message, viewModel.Error, viewModel.NewName, viewModel.IsIdle));
    }

    [Fact]
    public async Task The_report_has_both_versions_but_not_the_name_of_the_user()
    {
        var paths = new EspansoPaths(@"C:\Users\someone\AppData\Roaming\espanso", null, @"c:\users\someone\AppData\Local\espanso");
        var viewModel = new DiagnosticsViewModel(
            paths, null, new MockDaemonClient(), new MockLogSource(), "0.1.0", "2.4.1 (2c5fe2e2)", @"C:\Users\someone");
        await viewModel.LoadAsync();

        Assert.Equal(2, viewModel.LogLines.Count);
        Assert.Contains("Espanso: 2.4.1", viewModel.Report);
        Assert.Contains("Espanso UI: 0.1.0", viewModel.Report);
        Assert.Contains("Bundled espanso: 2.4.1 (2c5fe2e2)", viewModel.Report);
        Assert.Contains(@"Configuration: %USERPROFILE%\AppData\Roaming\espanso", viewModel.Report);
        Assert.DoesNotContain("someone", viewModel.Report, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("mock log line", viewModel.Report);
    }

    [Fact]
    public async Task Espanso_can_be_started_when_it_is_not_running()
    {
        var daemon = new MockDaemonClient { IsRunning = false };
        var viewModel = CreateMain(daemon);
        await viewModel.UpdateStatusAsync();
        Assert.Equal((true, true, "Not running"), (viewModel.IsStopped, viewModel.CanStart, viewModel.Status));

        await viewModel.StartAsync();

        Assert.Equal(1, daemon.Starts);
        Assert.Equal((false, false, "Running", false), (viewModel.IsStopped, viewModel.CanStart, viewModel.Status, viewModel.HasStartError));
    }

    [Fact]
    public async Task Shows_why_espanso_did_not_start()
    {
        var daemon = new MockDaemonClient { IsRunning = false, StartError = "didn't start" };
        var viewModel = CreateMain(daemon);
        await viewModel.UpdateStatusAsync();

        await viewModel.StartAsync();

        Assert.Equal((true, true, "didn't start"), (viewModel.IsStopped, viewModel.CanStart, viewModel.StartError));

        // Started some other way, like the Start menu.
        daemon.StartError = null;
        daemon.IsRunning = true;
        await viewModel.UpdateStatusAsync();
        Assert.False(viewModel.HasStartError);
    }

    [Fact]
    public async Task Espanso_is_not_started_while_it_runs()
    {
        var daemon = new MockDaemonClient();
        var viewModel = CreateMain(daemon);
        await viewModel.UpdateStatusAsync();

        await viewModel.StartAsync();

        Assert.Equal(0, daemon.Starts);
    }

    private static MainViewModel CreateMain(MockDaemonClient daemon) => new(
        daemon,
        new MatchesViewModel(new MockMatchCatalog()),
        new PackagesViewModel(new MockPackageService()),
        new DiagnosticsViewModel(
            new EspansoPaths(@"C:\config", null, @"C:\runtime"), null, daemon, new MockLogSource(), "0.1.0", "2.4.1", @"C:\Users\someone"),
        new SettingsViewModel(new MockConfigStore()),
        new UpdatesViewModel(new StubUpdater()));

    private sealed class StubUpdater : IUpdater
    {
        public UpdateState State { get; } = new();

        public bool IsInstalled => false;

        public Release? Available => null;

        public bool IsCheckDue => false;

        public void SetEnabled(bool isEnabled)
        {
        }

        public Task CheckAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task InstallAsync(Release release, IProgress<double> progress, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FailingPackageService : IPackageService
    {
        public Task<IReadOnlyList<PackageInfo>> GetInstalledAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PackageInfo>>([]);

        public Task InstallAsync(string name, CancellationToken cancellationToken = default) =>
            throw new BackendException("not found");

        public Task UninstallAsync(string name, CancellationToken cancellationToken = default) =>
            throw new BackendException("not found");
    }
}
