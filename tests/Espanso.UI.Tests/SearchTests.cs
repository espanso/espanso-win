using System.Text.Json;
using Espanso.UI.Core.Providers;
using Espanso.UI.Core.Search;

namespace Espanso.UI.Tests;

public class SearchTests
{
    private static readonly SearchItem Signature = new()
    {
        Id = "1",
        Label = "Work signature",
        Trigger = ":sig",
        SearchTerms = ["Regards"],
    };

    private static readonly SearchItem Date = new() { Id = "2", Label = "Date", Trigger = ":date" };
    private static readonly SearchItem NoTrigger = new() { Id = "3", Label = "address\n  of work" };
    private static readonly SearchItem Command = new() { Id = "4", Label = "Open date settings", IsBuiltin = true };

    [Fact]
    public void Parses_a_request_with_optional_and_unknown_fields()
    {
        var request = Parse("""
            {
              "protocol_version": 1, "title": "espanso", "hint": "Type here", "new_field": 1,
              "items": [{
                "id": "12", "label": "Work signature", "trigger": ":sig", "search_terms": ["signature"],
                "is_builtin": false, "kind": "text", "is_regex": false, "preview": "Best regards",
                "source": "C:\\Users\\user\\espanso\\match\\base.yml"
              }]
            }
            """);

        Assert.Equal("Type here", request.Hint);
        var item = Assert.Single(request.Items);
        Assert.Equal(("12", "Work signature", ":sig"), (item.Id, item.Label, item.Trigger));
        Assert.Equal(["signature"], item.SearchTerms);
        Assert.Equal("base.yml", item.SourceName);
    }

    [Fact]
    public void Parses_a_request_from_before_the_protocol_had_versions()
    {
        var request = Parse("""
            {"title": "espanso", "hint": null, "items": [
              {"id": "1", "label": "a", "trigger": null, "search_terms": [], "is_builtin": true}]}
            """);

        Assert.Null(request.Hint);
        Assert.True(Assert.Single(request.Items).IsBuiltin);
    }

    [Fact]
    public void Works_without_the_optional_fields()
    {
        var request = Parse("""{"items": [{"id": "1", "label": "a"}]}""");

        Assert.Equal("espanso", request.Title);
        Assert.Empty(SearchFilter.Apply(request.Items, "b"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"protocol_version": 2, "items": []}""")]
    public void Rejects_invalid_requests(string json)
    {
        Assert.Throws<ProviderException>(() => Parse(json));
    }

    [Theory]
    [InlineData("12", """{"selected":"12"}""")]
    [InlineData(null, """{"selected":null}""")]
    public void Writes_the_answer(string? selected, string json)
    {
        Assert.Equal(json, JsonSerializer.Serialize(new SearchResponse(selected), SearchJsonContext.Default.SearchResponse));
    }

    [Theory]
    [InlineData("", "1", "2", "3")]
    [InlineData("   ", "1", "2", "3")]
    [InlineData("SIG", "1")]
    [InlineData("regards", "1")]
    [InlineData("work", "1", "3")]
    [InlineData("signature  work", "1")]
    [InlineData("signature date")]
    [InlineData(":date", "2")]
    [InlineData(">", "4")]
    [InlineData("> DATE", "4")]
    [InlineData(">work")]
    public void Filters_items(string query, params string[] ids)
    {
        var results = SearchFilter.Apply([Signature, Date, NoTrigger, Command], query);

        Assert.Equal(ids, results.Select(item => item.Id));
    }

    [Fact]
    public void Shows_labels_in_a_single_line()
    {
        Assert.Equal("address of work", NoTrigger.DisplayLabel);
    }

    [Fact]
    public void Starts_sorted_by_label_with_the_first_item_selected()
    {
        var viewModel = CreateViewModel();

        Assert.Equal(["2", "1", "3"], viewModel.Results.Select(item => item.Id));
        Assert.Equal(0, viewModel.SelectedIndex);
    }

    [Fact]
    public void Selection_wraps_around()
    {
        var viewModel = CreateViewModel();

        viewModel.SelectPrevious();
        Assert.Equal(2, viewModel.SelectedIndex);
        viewModel.SelectNext();
        Assert.Equal(0, viewModel.SelectedIndex);
    }

    [Fact]
    public void Changing_the_query_selects_the_first_result()
    {
        var viewModel = CreateViewModel();
        viewModel.SelectNext();

        viewModel.Query = "work";
        Assert.Equal(0, viewModel.SelectedIndex);

        viewModel.Query = "nothing";
        Assert.True(viewModel.HasNoResults);
        Assert.Equal(-1, viewModel.SelectedIndex);
    }

    [Fact]
    public void Submit_answers_with_the_selected_item_and_closes()
    {
        var viewModel = CreateViewModel();
        var closed = 0;
        viewModel.CloseRequested += (_, _) => closed++;

        viewModel.SelectNext();
        viewModel.Submit();

        Assert.Equal("1", viewModel.SelectedId);
        Assert.Equal(1, closed);
    }

    [Fact]
    public void Submit_does_nothing_without_an_item()
    {
        var viewModel = CreateViewModel();
        viewModel.CloseRequested += (_, _) => Assert.Fail("should stay open");

        viewModel.Submit(8);
        viewModel.Query = "nothing";
        viewModel.SelectNext();
        viewModel.Submit();

        Assert.Null(viewModel.SelectedId);
    }

    [Fact]
    public void Cancel_closes_without_an_answer()
    {
        var viewModel = CreateViewModel();
        var closed = 0;
        viewModel.CloseRequested += (_, _) => closed++;

        viewModel.Cancel();

        Assert.Null(viewModel.SelectedId);
        Assert.Equal(1, closed);
    }

    private static SearchRequest Parse(string json) =>
        ProviderInput.Parse(json, SearchJsonContext.Default.SearchRequest);

    private static SearchViewModel CreateViewModel() =>
        new(new SearchRequest { Items = [Signature, NoTrigger, Command, Date] });
}
