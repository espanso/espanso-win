using Espanso.UI.Core.Providers;

namespace Espanso.UI.Core.Form;

/// <summary>A field of the form, with what the user has entered so far.</summary>
public abstract class FormField(string name)
{
    public string Name { get; } = name;

    /// <summary>The value for espanso. It is empty if the user left the field empty.</summary>
    public abstract string Value { get; }

    public static FormField Create(string name, FieldOptions options) => options.Type switch
    {
        "text" => new TextField(name, options),
        "choice" => new ChoiceField(name, options),
        "list" => new ListField(name, options),
        _ => throw new ProviderException($"invalid request: field '{name}' has an unknown type '{options.Type}'"),
    };

    private protected static int IndexOfDefault(FieldOptions options)
    {
        for (var i = 0; i < options.Values.Count; i++)
        {
            if (options.Values[i] == options.Default)
            {
                return i;
            }
        }

        return -1;
    }
}

public sealed class TextField(string name, FieldOptions options) : FormField(name)
{
    public string Text { get; set; } = options.Default ?? "";

    /// <summary>A default with several lines needs it too: a single-line text box would cut it.</summary>
    public bool IsMultiline { get; } = options.Multiline || (options.Default?.Contains('\n') ?? false);

    /// <summary>The text, with the line breaks that espanso expects. WinUI uses <c>\r</c>.</summary>
    public override string Value => Text.Replace("\r\n", "\n").Replace('\r', '\n');
}

public sealed class ChoiceField(string name, FieldOptions options) : FormField(name)
{
    public IReadOnlyList<string> Values { get; } = options.Values;

    /// <summary>Index of the chosen value, or -1 if there is none.</summary>
    public int SelectedIndex { get; set; } = IndexOfDefault(options);

    public override string Value => SelectedIndex >= 0 ? Values[SelectedIndex] : "";
}

public sealed class ListField : FormField
{
    private readonly string _separator;

    public ListField(string name, FieldOptions options)
        : base(name)
    {
        _separator = options.Separator;
        Values = options.Values;
        if (IndexOfDefault(options) is >= 0 and var index)
        {
            SelectedIndices.Add(index);
        }
    }

    public IReadOnlyList<string> Values { get; }

    public SortedSet<int> SelectedIndices { get; } = [];

    /// <summary>The chosen values, in the order of the list and not the one they were chosen in.</summary>
    public override string Value => string.Join(_separator, SelectedIndices.Select(index => Values[index]));
}
