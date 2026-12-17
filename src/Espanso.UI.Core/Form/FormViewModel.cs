namespace Espanso.UI.Core.Form;

public sealed class FormViewModel
{
    private readonly Dictionary<string, FormField> _fields = [];

    public FormViewModel(FormRequest request)
    {
        Title = request.Title;
        MaxWidth = request.MaxFormWidth;
        MaxHeight = request.MaxFormHeight;
        Rows = FormLayout.Parse(request.Layout);

        foreach (var token in Rows.SelectMany(row => row).OfType<FormToken.Field>())
        {
            if (!_fields.ContainsKey(token.Name))
            {
                var options = request.Fields.GetValueOrDefault(token.Name) ?? new FieldOptions();
                _fields.Add(token.Name, FormField.Create(token.Name, options));
            }
        }
    }

    /// <summary>Raised when the window has to close, after setting <see cref="Answer"/>.</summary>
    public event EventHandler? CloseRequested;

    public string Title { get; }

    public int MaxWidth { get; }

    public int MaxHeight { get; }

    public IReadOnlyList<IReadOnlyList<FormToken>> Rows { get; }

    /// <summary>The answer for espanso. It stays empty if the user cancels.</summary>
    public Dictionary<string, string> Answer { get; private set; } = [];

    public FormField GetField(string name) => _fields[name];

    public void Submit()
    {
        Answer = _fields.ToDictionary(field => field.Key, field => field.Value.Value);
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    public void Cancel() => CloseRequested?.Invoke(this, EventArgs.Empty);
}
