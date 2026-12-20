using Espanso.UI.Core.Providers;
using Espanso.UI.Core.Wizard;

namespace Espanso.UI.Tests;

public class WizardTests
{
    private const string AllPages = """["welcome", "auto_start", "add_to_path"]""";
    private const string Ok = """{"ok":true}""";

    private readonly StringWriter _output = new();
    private bool _isCloseRequested;

    private string[] Sent => _output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);

    [Fact]
    public async Task Follows_the_conversation_of_the_protocol()
    {
        var viewModel = Create(AllPages, Ok, Ok);
        Assert.Equal((WizardPage.Welcome, "(version 2.4.1)", "Get started"), (viewModel.Page, viewModel.Version, viewModel.ContinueText));

        await viewModel.ContinueAsync();
        Assert.Equal((WizardPage.AutoStart, "Continue"), (viewModel.Page, viewModel.ContinueText));
        Assert.Empty(Sent);

        await viewModel.ContinueAsync();
        Assert.Equal((WizardPage.AddToPath, "Finish"), (viewModel.Page, viewModel.ContinueText));
        Assert.False(viewModel.IsCompleted);

        await viewModel.ContinueAsync();
        Assert.True(viewModel.IsCompleted);
        Assert.True(_isCloseRequested);
        Assert.Equal(["""{"action":"set_auto_start","enabled":true}""", """{"action":"add_to_path"}"""], Sent);
    }

    [Fact]
    public async Task Sends_only_the_choice_of_auto_start_if_the_user_says_no()
    {
        var viewModel = Create("""["auto_start", "add_to_path"]""", Ok);
        viewModel.AutoStart = false;
        viewModel.AddToPath = false;

        await viewModel.ContinueAsync();
        await viewModel.ContinueAsync();

        Assert.True(viewModel.IsCompleted);
        Assert.Equal(["""{"action":"set_auto_start","enabled":false}"""], Sent);
    }

    [Fact]
    public async Task A_failed_action_can_be_retried()
    {
        var viewModel = Create("""["add_to_path"]""", """{"ok":false,"error":"denied"}""", Ok);

        await viewModel.ContinueAsync();
        Assert.Equal(("denied", "Try again"), (viewModel.Error, viewModel.ContinueText));
        Assert.False(viewModel.IsCompleted);

        await viewModel.ContinueAsync();
        Assert.False(viewModel.HasError);
        Assert.True(viewModel.IsCompleted);
        Assert.Equal(2, Sent.Length);
    }

    [Fact]
    public async Task A_failed_action_can_be_skipped()
    {
        var viewModel = Create("""["auto_start", "add_to_path"]""", """{"ok":false}""");
        viewModel.Skip();
        Assert.Equal(WizardPage.AutoStart, viewModel.Page);

        await viewModel.ContinueAsync();
        Assert.True(viewModel.HasError);
        viewModel.Skip();

        Assert.Equal(WizardPage.AddToPath, viewModel.Page);
        Assert.False(viewModel.HasError);
    }

    [Fact]
    public async Task Changing_the_choice_clears_the_error()
    {
        var viewModel = Create("""["add_to_path"]""", """{"ok":false,"error":"denied"}""");
        await viewModel.ContinueAsync();

        viewModel.AddToPath = false;

        Assert.Equal((false, "Finish"), (viewModel.HasError, viewModel.ContinueText));
    }

    [Theory]
    [InlineData]
    [InlineData("not json")]
    [InlineData("null")]
    public async Task A_broken_conversation_is_an_error(params string[] replies)
    {
        var viewModel = Create("""["add_to_path"]""", replies);

        await viewModel.ContinueAsync();

        Assert.True(viewModel.HasError);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task Ignores_clicks_while_an_action_is_running()
    {
        var reply = new TaskCompletionSource<WizardReply>();
        var runs = 0;
        var viewModel = new WizardViewModel(new WizardRequest { Pages = ["add_to_path"] }, _ =>
        {
            runs++;
            return reply.Task;
        });

        var running = viewModel.ContinueAsync();
        Assert.True(viewModel.IsBusy);
        await viewModel.ContinueAsync();
        reply.SetResult(new WizardReply { Ok = true });
        await running;

        Assert.Equal(1, runs);
        Assert.True(viewModel.IsCompleted);
    }

    [Fact]
    public void Skips_unknown_pages()
    {
        Assert.Equal(WizardPage.AddToPath, Create("""["accessibility", "new_page", "add_to_path"]""").Page);
        Assert.Throws<ProviderException>(() => Create("""["new_page"]"""));
    }

    [Fact]
    public void An_input_without_a_request_is_an_error()
    {
        Assert.Throws<ProviderException>(() => new WizardConnection(new StringReader(""), _output).ReadRequest());
    }

    [Fact]
    public void Complete_is_sent_as_a_line()
    {
        new WizardConnection(TextReader.Null, _output).Send(WizardAction.Complete);
        Assert.Equal("{\"action\":\"complete\"}\n", _output.ToString());
    }

    private WizardViewModel Create(string pages, params string[] replies)
    {
        var request = $$"""{"protocol_version": 1, "version": "2.4.1", "pages": {{pages}}, "detected_session": null, "new_field": 1}""";
        var connection = new WizardConnection(new StringReader(string.Join('\n', [request, .. replies])), _output);
        var viewModel = new WizardViewModel(connection.ReadRequest(), connection.RunAsync);
        viewModel.CloseRequested += (_, _) => _isCloseRequested = true;
        return viewModel;
    }
}
