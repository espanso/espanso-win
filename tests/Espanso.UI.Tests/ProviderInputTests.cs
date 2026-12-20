using Espanso.UI.Core.Cli;
using Espanso.UI.Core.Providers;

namespace Espanso.UI.Tests;

public sealed class ProviderInputTests : IDisposable
{
    private readonly string _path = Path.GetTempFileName();

    public void Dispose() => File.Delete(_path);

    [Fact]
    public void Reads_a_file_that_is_being_written()
    {
        // Like espanso does with its log.
        using var log = new FileStream(_path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        log.Write("línea 1\n"u8);
        log.Flush();

        Assert.Equal("línea 1\n", ProviderInput.Read(new ProviderRequest(ProviderKind.TextView) { Input = _path }));
    }

    [Fact]
    public void Fails_if_the_file_does_not_exist()
    {
        var request = new ProviderRequest(ProviderKind.TextView) { Input = _path + ".missing" };

        Assert.Throws<ProviderException>(() => ProviderInput.Read(request));
    }
}
