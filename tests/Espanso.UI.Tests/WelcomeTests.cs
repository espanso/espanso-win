using Espanso.UI.Core.Providers;
using Espanso.UI.Core.Welcome;

namespace Espanso.UI.Tests;

public class WelcomeTests
{
    [Theory]
    [InlineData("""{"protocol_version": 1, "is_already_running": true, "new_field": 1}""", true)]
    [InlineData("""{"protocol_version": 1, "is_already_running": false}""", false)]
    [InlineData("{}", false)]
    public void Parses_the_request_of_the_protocol(string json, bool isAlreadyRunning)
    {
        Assert.Equal(isAlreadyRunning, ProviderInput.Parse(json, WelcomeJsonContext.Default.WelcomeRequest).IsAlreadyRunning);
    }
}
