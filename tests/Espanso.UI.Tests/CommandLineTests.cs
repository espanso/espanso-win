using Espanso.UI.Core.Cli;

namespace Espanso.UI.Tests;

public class CommandLineTests
{
    [Fact]
    public void No_arguments_selects_app_mode()
    {
        Assert.IsType<LaunchMode.App>(CommandLine.Parse([]));
    }

    // The exact arguments core passes today (espanso/src/gui/modulo/*.rs).
    [Theory]
    [InlineData("search", ProviderKind.Search)]
    [InlineData("form", ProviderKind.Form)]
    public void Parses_json_providers(string subcommand, ProviderKind kind)
    {
        Assert.Equal(
            new ProviderRequest(kind) { IsJson = true, Input = ProviderRequest.Stdin },
            ParseProvider(subcommand, "-j", "-i", "-"));
    }

    [Theory]
    [InlineData("Espanso logs", "-")]
    [InlineData("--title", @"C:\some dir\espanso.log")]
    public void Parses_textview(string title, string input)
    {
        Assert.Equal(
            new ProviderRequest(ProviderKind.TextView) { Title = title, Input = input },
            ParseProvider("textview", "--title", title, "-i", input));
    }

    [Fact]
    public void Parses_providers_without_input()
    {
        Assert.Equal(new ProviderRequest(ProviderKind.Troubleshoot), ParseProvider("troubleshoot"));
        Assert.Equal(new ProviderRequest(ProviderKind.Welcome), ParseProvider("welcome"));
        Assert.Equal(
            new ProviderRequest(ProviderKind.Welcome) { AlreadyRunning = true },
            ParseProvider("welcome", "--already-running"));
    }

    [Theory]
    [InlineData("unknown subcommand 'nope'", "nope")]
    [InlineData("unknown subcommand '-j'", "-j")]
    [InlineData("unexpected argument '--nope' for 'search'", "search", "--nope")]
    [InlineData("unexpected argument '--title' for 'search'", "search", "--title", "x")]
    [InlineData("missing value for '-i'", "search", "-j", "-i")]
    [InlineData("missing value for '--title'", "textview", "--title")]
    [InlineData("'form' requires '-i <file|->'", "form", "-j")]
    [InlineData("'textview' requires '--title <title>'", "textview", "-i", "-")]
    public void Rejects_invalid_arguments(string error, params string[] args)
    {
        Assert.Equal(new LaunchMode.Invalid(error), CommandLine.Parse(args));
    }

    private static ProviderRequest ParseProvider(params string[] args) =>
        Assert.IsType<LaunchMode.Provider>(CommandLine.Parse(args)).Request;
}
