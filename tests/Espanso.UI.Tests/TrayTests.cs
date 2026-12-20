using Espanso.UI.Core.Providers;
using Espanso.UI.Core.Tray;

namespace Espanso.UI.Tests;

public class TrayTests
{
    private readonly List<TrayAction> _sent = [];

    [Fact]
    public void Parses_the_request_of_the_protocol()
    {
        var viewModel = Create("""{"protocol_version": 1, "version": "2.4.1", "enabled": false, "new_field": 1}""");

        Assert.False(viewModel.IsEnabled);
        Assert.Equal("Espanso is disabled", viewModel.Status);
        Assert.Equal("Version 2.4.1", viewModel.Version);
    }

    [Fact]
    public void The_version_is_optional() => Assert.False(Create("""{"enabled": true}""").HasVersion);

    [Fact]
    public void The_state_is_required() =>
        Assert.Throws<ProviderException>(() => Create("""{"protocol_version": 1}"""));

    [Fact]
    public void Toggling_sends_the_new_state_and_keeps_the_flyout_open()
    {
        var viewModel = Create("""{"enabled": true}""");
        viewModel.CloseRequested += (_, _) => Assert.Fail("closed");

        viewModel.IsEnabled = true; // The control also sets it when it loads.
        viewModel.IsEnabled = false;
        viewModel.IsEnabled = true;

        Assert.Equal([TrayAction.Disable, TrayAction.Enable], _sent);
        Assert.Null(viewModel.FinalAction);
    }

    [Fact]
    public void Other_actions_close_the_flyout_and_are_sent_later()
    {
        (Action<TrayViewModel> Choose, string Json)[] cases =
        [
            (viewModel => viewModel.OpenSearch(), """{"action":"open_search"}"""),
            (viewModel => viewModel.OpenConfigFolder(), """{"action":"open_config_folder"}"""),
            (viewModel => viewModel.ShowLogs(), """{"action":"show_logs"}"""),
            (viewModel => viewModel.Restart(), """{"action":"restart"}"""),
            (viewModel => viewModel.Exit(), """{"action":"exit"}"""),
        ];

        foreach (var (choose, json) in cases)
        {
            var viewModel = Create("""{"enabled": true}""");
            var closed = 0;
            viewModel.CloseRequested += (_, _) => closed++;

            choose(viewModel);

            using var output = new StringWriter();
            viewModel.FinalAction!.Write(output);
            Assert.Equal(json + "\n", output.ToString());
            Assert.Equal(1, closed);
        }

        Assert.Empty(_sent);
    }

    [Fact]
    public void Ignores_that_espanso_closed_the_connection()
    {
        var output = new StreamWriter(new BrokenStream()); // Disposing it would also fail.

        TrayAction.Exit.Write(output);
    }

    private TrayViewModel Create(string json) =>
        new(ProviderInput.Parse(json, TrayJsonContext.Default.TrayRequest), _sent.Add);

    private sealed class BrokenStream : MemoryStream
    {
        public override void Write(byte[] buffer, int offset, int count) => throw new IOException("broken pipe");

        public override void Write(ReadOnlySpan<byte> buffer) => throw new IOException("broken pipe");

        public override void Flush() => throw new IOException("broken pipe");
    }
}
