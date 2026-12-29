using Espanso.UI.Core.Providers;
using Espanso.UI.Core.Suggest;

namespace Espanso.UI.Tests;

public class SuggestTests
{
    [Fact]
    public void Parses_a_line_of_the_protocol()
    {
        var request = Parse("""{"protocol_version":1,"items":[{"trigger":":sig","label":"Signature"}],"new_field":1}""");

        Assert.Equal([new SuggestItem(":sig", "Signature")], request.Items);
    }

    [Fact]
    public void Empty_items_hide_the_window() =>
        Assert.Empty(Parse("""{"protocol_version":1,"items":[]}""").Items);

    [Fact]
    public void Rejects_newer_versions() =>
        Assert.Throws<ProviderException>(() => Parse("""{"protocol_version":2,"items":[]}"""));

    [Fact]
    public void Writes_the_answer_as_a_line()
    {
        var output = new StringWriter();
        new SuggestAnswer(":sig").Write(output);
        Assert.Equal("{\"selected\":\":sig\"}\n", output.ToString());
    }

    [Fact]
    public void Saves_the_size_and_replaces_invalid_values()
    {
        var path = Path.Combine(Path.GetTempPath(), $"suggest-{Guid.NewGuid()}.json");
        var store = new SuggestSettingsStore(path);
        Assert.Equal(new SuggestSettings(), store.Load()); // No file yet

        store.Save(new SuggestSettings { Width = 250, Rows = 3 });
        Assert.Equal(new SuggestSettings { Width = 250, Rows = 3 }, store.Load());

        File.WriteAllText(path, """{"width": 5, "rows": 99}""");
        Assert.Equal(new SuggestSettings(), store.Load());
        File.Delete(path);
    }

    private static SuggestRequest Parse(string line) =>
        ProviderInput.Parse(line, SuggestJsonContext.Default.SuggestRequest);
}
