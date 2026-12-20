using Espanso.UI.Core.Management;

namespace Espanso.UI.Tests;

public class YamlHighlighterTests
{
    [Fact]
    public void Finds_the_color_of_each_part()
    {
        const string Yaml = """
            # 🙂 Start
            trigger: ":a" # why
            word: true
            replace: |
              one # not a comment
              key: no
            vars:
              - name: x
                params: {offset: -86400, "quoted": 'it'}
            """;

        var parts = YamlHighlighter.Split(Yaml);

        Assert.Equal(Yaml, string.Concat(parts.Select(part => part.Text)));
        string[] Get(YamlPartKind kind) => [.. parts.Where(part => part.Kind == kind).Select(part => part.Text.TrimEnd())];
        Assert.Equal(["# 🙂 Start", "# why"], Get(YamlPartKind.Comment));
        Assert.Equal(
            ["trigger", "word", "replace", "vars", "name", "params", "offset", "\"quoted\""], Get(YamlPartKind.Key));
        Assert.Equal(["true", "-86400"], Get(YamlPartKind.Literal));
        Assert.Equal(["\":a\"", "|\n  one # not a comment\n  key: no", "x", "'it'"], Get(YamlPartKind.Text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("trigger: 'a\nx: [")]
    [InlineData("a: b\n\t- @bad")]
    [InlineData("triggers: [:->, :-)] # ok\nreplace: *x")]
    public void Never_loses_text(string yaml) =>
        Assert.Equal(yaml, string.Concat(YamlHighlighter.Split(yaml).Select(part => part.Text)));
}
