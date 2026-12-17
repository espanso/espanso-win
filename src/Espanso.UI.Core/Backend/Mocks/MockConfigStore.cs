namespace Espanso.UI.Core.Backend.Mocks;

public sealed class MockConfigStore : IConfigStore
{
    public string ConfigDirectory => @"C:\mock\espanso";

    public Task<IReadOnlyDictionary<string, string>> GetOptionsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>
        {
            ["backend"] = "auto",
            ["preserve_clipboard"] = "true",
            ["toggle_key"] = "ALT",
        });
}
