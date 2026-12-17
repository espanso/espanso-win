using System.Text.Json;
using Espanso.UI.Core.Form;
using Espanso.UI.Core.Providers;

namespace Espanso.UI.Tests;

public class FormTests
{
    [Fact]
    public void Parses_the_request_of_the_protocol()
    {
        var request = Parse("""
            {
              "protocol_version": 1, "title": "espanso", "new_field": 1,
              "layout": "Hi [[name]],\nthis is about [[topic]]",
              "fields": { "topic": { "type": "choice", "default": "Billing", "values": ["Billing", "Support"] } },
              "max_form_width": 600, "max_form_height": 400
            }
            """);
        var viewModel = new FormViewModel(request);

        Assert.Equal((600, 400), (viewModel.MaxWidth, viewModel.MaxHeight));
        Assert.Equal("", Assert.IsType<TextField>(viewModel.GetField("name")).Text);
        Assert.Equal("Billing", Assert.IsType<ChoiceField>(viewModel.GetField("topic")).Value);
    }

    [Fact]
    public void Only_the_layout_is_required()
    {
        var request = Parse("""{"layout": "[[name]]"}""");

        Assert.Equal((700, 500), (request.MaxFormWidth, request.MaxFormHeight));
        Assert.Throws<ProviderException>(() => Parse("{}"));
    }

    [Fact]
    public void Works_without_the_options_of_a_field()
    {
        var request = Parse("""{"layout": "[[a]] [[b]]", "fields": {"a": {}, "b": {"type": "list", "values": ["x", "y"]}}}""");
        var viewModel = new FormViewModel(request);

        Assert.IsType<TextField>(viewModel.GetField("a"));
        var list = Assert.IsType<ListField>(viewModel.GetField("b"));
        list.SelectedIndices.UnionWith([0, 1]);
        Assert.Equal("x, y", list.Value);
    }

    [Theory]
    [InlineData("Hey [[name]],\r\nHow are you?\n  \nCheers", "T:Hey |F:name|T:,", "T:How are you?", "T:Cheers")]
    [InlineData("Hey [[name]] [[surname]]", "T:Hey |F:name|T: |F:surname")]
    [InlineData("Hey {{name}},", "T:Hey |F:name|T:,")]
    [InlineData("a [b] {c}", "T:a [b] {c}")]
    [InlineData("\n")]
    public void Splits_the_layout(string layout, params string[] rows)
    {
        var parsed = FormLayout.Parse(layout).Select(row => string.Join('|', row.Select(token => token switch
        {
            FormToken.Text text => "T:" + text.Value,
            FormToken.Field field => "F:" + field.Name,
            _ => "?",
        })));

        Assert.Equal(rows, parsed);
    }

    [Fact]
    public void Rejects_unknown_field_types()
    {
        var request = new FormRequest { Layout = "[[a]]", Fields = Options("a", new FieldOptions { Type = "date" }) };

        Assert.Throws<ProviderException>(() => new FormViewModel(request));
    }

    [Theory]
    [InlineData("one\rtwo", "one\ntwo")]
    [InlineData("one\r\ntwo\nthree", "one\ntwo\nthree")]
    public void Text_uses_the_line_breaks_of_espanso(string text, string value)
    {
        Assert.Equal(value, new TextField("a", new FieldOptions { Multiline = true }) { Text = text }.Value);
    }

    [Theory]
    [InlineData(false, "one", false)]
    [InlineData(true, null, true)]
    [InlineData(false, "one\ntwo", true)]
    public void Text_is_multiline_if_it_has_to_be(bool option, string? defaultText, bool expected)
    {
        Assert.Equal(expected, new TextField("a", new FieldOptions { Multiline = option, Default = defaultText }).IsMultiline);
    }

    [Theory]
    [InlineData("b", "b")]
    [InlineData("other", "")]
    [InlineData(null, "")]
    public void Choice_starts_with_the_default(string? defaultValue, string value)
    {
        Assert.Equal(value, new ChoiceField("a", new FieldOptions { Values = ["a", "b"], Default = defaultValue }).Value);
    }

    [Fact]
    public void List_joins_the_values_in_their_order()
    {
        var field = new ListField("a", new FieldOptions { Values = ["x", "y", "z"], Default = "z", Separator = " + " });
        Assert.Equal("z", field.Value);

        field.SelectedIndices.Add(0);
        Assert.Equal("x + z", field.Value);

        field.SelectedIndices.Clear();
        Assert.Equal("", field.Value);
    }

    [Fact]
    public void Submit_answers_with_every_field_in_the_layout()
    {
        var viewModel = new FormViewModel(new FormRequest
        {
            Layout = "[[a]] [[b]] [[a]]",
            Fields = Options("unused", new FieldOptions()),
        });
        var closed = 0;
        viewModel.CloseRequested += (_, _) => closed++;
        ((TextField)viewModel.GetField("a")).Text = "ñ";

        viewModel.Submit();

        Assert.Equal(1, closed);
        Assert.Equal(new Dictionary<string, string> { ["a"] = "ñ", ["b"] = "" }, viewModel.Answer);
    }

    [Fact]
    public void Cancel_answers_with_an_empty_object()
    {
        var viewModel = new FormViewModel(new FormRequest { Layout = "[[a]]" });

        viewModel.Cancel();

        Assert.Equal("{}", JsonSerializer.Serialize(viewModel.Answer, FormJsonContext.Default.DictionaryStringString));
    }

    private static FormRequest Parse(string json) =>
        ProviderInput.Parse(json, FormJsonContext.Default.FormRequest);

    private static Dictionary<string, FieldOptions> Options(string name, FieldOptions options) => new() { [name] = options };
}
