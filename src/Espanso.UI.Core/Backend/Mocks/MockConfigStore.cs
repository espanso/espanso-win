namespace Espanso.UI.Core.Backend.Mocks;

public sealed class MockConfigStore : IConfigStore
{
    public ConfigOptions Options { get; set; } = new(@"C:\mock\config\default.yml",
    [
        KeyValuePair.Create("toggle_key", "ALT"),
        KeyValuePair.Create("preserve_clipboard", "false"),
        KeyValuePair.Create("max_form_width", "900"),
    ]);

    /// <summary>If it isn't null, changing an option fails with this message.</summary>
    public string? WriteError { get; set; }

    public Task<ConfigOptions> GetOptionsAsync(CancellationToken cancellationToken = default) => Task.FromResult(Options);

    public Task SetOptionAsync(string name, string value, bool isText = false, CancellationToken cancellationToken = default)
    {
        if (WriteError is not null)
        {
            throw new BackendException(WriteError);
        }

        Options = Options with
        {
            Values = [.. Options.Values.Where(option => option.Key != name), KeyValuePair.Create(name, value)],
        };
        return Task.CompletedTask;
    }
}
