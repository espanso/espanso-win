namespace Espanso.UI.Core.Backend.Mocks;

public sealed class MockMatchCatalog : IMatchCatalog
{
    public MatchList Matches { get; set; } = new(
    [
        new MatchFile(@"C:\mock\match\base.yml", "base.yml",
        [
            new MatchEntry(@"C:\mock\match\base.yml", 0, [":espanso"]) { Content = "Hi there!", IsUsed = true },
            new MatchEntry(@"C:\mock\match\base.yml", 1, [":date"])
            {
                Label = "Today's date",
                Content = "{{mydate}}",
                Variables = [new MatchVariable("mydate", "date", "format: \"%m/%d/%Y\"")],
                IsUsed = true,
            },
        ]),
        new MatchFile(@"C:\mock\match\packages\smile\package.yml", "smile",
        [
            new MatchEntry(@"C:\mock\match\packages\smile\package.yml", 0, [":)"]) { Content = "🙂", IsUsed = true },
        ])
        {
            Package = "smile",
        },
    ]);

    public Task<MatchList> GetMatchesAsync(CancellationToken cancellationToken = default) => Task.FromResult(Matches);
}
