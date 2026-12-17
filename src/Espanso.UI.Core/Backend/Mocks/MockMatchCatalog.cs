namespace Espanso.UI.Core.Backend.Mocks;

public sealed class MockMatchCatalog : IMatchCatalog
{
    public Task<IReadOnlyList<MatchEntry>> GetMatchesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<MatchEntry>>(
        [
            new MatchEntry(@"match\base.yml", 0, [":espanso"]) { Replace = "Hi there!" },
            new MatchEntry(@"match\base.yml", 1, [":date"]) { Label = "Today's date", Replace = "{{mydate}}" },
        ]);
}
