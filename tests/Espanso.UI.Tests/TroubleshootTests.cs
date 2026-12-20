using System.Text.Json;
using Espanso.UI.Core.Providers;
using Espanso.UI.Core.Troubleshoot;

namespace Espanso.UI.Tests;

public sealed class TroubleshootTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("espanso-ui-tests").FullName;
    private readonly List<TroubleshootAnswer> _answers = [];

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Parses_the_request_of_the_protocol()
    {
        var file = Path.Combine(_folder, "base.yml");
        File.WriteAllText(file, "");
        var viewModel = Create($$"""
            {
              "protocol_version": 1, "is_fatal_error": false, "new_field": 1,
              "error_sets": [{
                "file": {{JsonSerializer.Serialize(file)}},
                "errors": [
                  { "level": "error", "message": "unable to parse match\n\nCaused by: x\n" },
                  { "level": "warning", "message": "odd match" }
                ]
              }]
            }
            """);

        var group = Assert.Single(viewModel.Groups);
        Assert.Equal((file, true, true), (group.File, group.HasFile, group.CanOpen));
        Assert.Equal(["Error", "Warning"], group.Errors.Select(error => error.LevelName));
        Assert.Equal("unable to parse match\n\nCaused by: x", group.Errors[0].DisplayMessage);
        Assert.True(viewModel.CanHide);
    }

    [Fact]
    public void A_missing_file_is_shown_but_cannot_be_opened()
    {
        var file = JsonSerializer.Serialize(Path.Combine(_folder, "default.yml"));
        var viewModel = Create($$"""{"is_fatal_error": true, "error_sets": [{"file": {{file}}, "errors": [{"message": "x"}]}]}""");

        var group = Assert.Single(viewModel.Groups);
        Assert.Equal((true, false), (group.HasFile, group.CanOpen));
        Assert.False(viewModel.CanHide);
    }

    [Fact]
    public void Works_without_a_file()
    {
        var viewModel = Create("""{"is_fatal_error": true, "error_sets": [{"file": null, "errors": [{"message": "x"}]}]}""");

        var group = Assert.Single(viewModel.Groups);
        Assert.Equal((false, false), (group.HasFile, group.CanOpen));
        Assert.True(group.Errors[0].IsError);
    }

    [Fact]
    public void Answers_each_time_the_option_changes()
    {
        var viewModel = Create("""{"error_sets": []}""");
        Assert.Empty(_answers);

        viewModel.DontShowAgain = true;
        viewModel.DontShowAgain = true;
        viewModel.DontShowAgain = false;

        Assert.Equal(
            ["""{"dont_show_again":true}""", """{"dont_show_again":false}"""],
            _answers.Select(answer => JsonSerializer.Serialize(answer, TroubleshootJsonContext.Default.TroubleshootAnswer)));
    }

    [Fact]
    public void Finds_the_config_folder_in_the_order_of_espanso()
    {
        string exe = MakeFolder("exe"), home = MakeFolder("home"), appData = MakeFolder("appdata");
        Assert.Null(ConfigFolder.Find(null, exe, home, appData));

        string[] folders = [@"appdata\espanso", @"home\.config\espanso", @"home\.espanso", @"exe\.espanso"];
        foreach (var folder in folders)
        {
            var expected = MakeFolder(folder);
            Assert.Equal(expected, ConfigFolder.Find(null, exe, home, appData));
        }

        var custom = MakeFolder("custom");
        Assert.Equal(custom, ConfigFolder.Find(custom.Replace('\\', '/'), exe, home, appData));
        Assert.Null(ConfigFolder.Find(custom + "-missing", exe, home, appData));
    }

    private string MakeFolder(string name) => Directory.CreateDirectory(Path.Combine(_folder, name)).FullName;

    private TroubleshootViewModel Create(string json) => new(
        ProviderInput.Parse(json, TroubleshootJsonContext.Default.TroubleshootRequest), configFolder: null, _answers.Add);
}
