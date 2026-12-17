using CommunityToolkit.Mvvm.ComponentModel;

namespace Espanso.UI.Core.Search;

public sealed partial class SearchViewModel : ObservableObject
{
    private readonly IReadOnlyList<SearchItem> _items;

    public SearchViewModel(SearchRequest request)
    {
        Title = request.Title;
        Hint = request.Hint ?? "Search";
        // espanso sends the items in no particular order.
        _items = [.. request.Items.OrderBy(item => item.Label, StringComparer.Ordinal)];
        Results = [];
        UpdateResults();
    }

    /// <summary>Raised when the window has to close, after setting <see cref="SelectedId"/>.</summary>
    public event EventHandler? CloseRequested;

    public string Title { get; }

    public string Hint { get; }

    /// <summary>The answer for espanso: the chosen item, or null if the user cancelled.</summary>
    public string? SelectedId { get; private set; }

    [ObservableProperty]
    public partial string Query { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoResults), nameof(ResultCount))]
    public partial IReadOnlyList<SearchItem> Results { get; private set; }

    /// <summary>Index of the highlighted item in <see cref="Results"/>, or -1 if there is none.</summary>
    [ObservableProperty]
    public partial int SelectedIndex { get; set; } = -1;

    public bool HasNoResults => Results.Count == 0;

    public string ResultCount => Results.Count == 1 ? "1 result" : $"{Results.Count} results";

    public void SelectNext() => MoveSelection(1);

    public void SelectPrevious() => MoveSelection(-1);

    /// <summary>Chooses the highlighted item.</summary>
    public void Submit() => Submit(SelectedIndex);

    /// <summary>Chooses the item at <paramref name="index"/>. Does nothing if there isn't one.</summary>
    public void Submit(int index)
    {
        if (index >= 0 && index < Results.Count)
        {
            SelectedId = Results[index].Id;
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Cancel() => CloseRequested?.Invoke(this, EventArgs.Empty);

    partial void OnQueryChanged(string value) => UpdateResults();

    private void UpdateResults()
    {
        Results = SearchFilter.Apply(_items, Query);
        SelectedIndex = Results.Count > 0 ? 0 : -1;
    }

    private void MoveSelection(int offset)
    {
        if (Results.Count > 0)
        {
            SelectedIndex = (Math.Max(SelectedIndex, 0) + offset + Results.Count) % Results.Count;
        }
    }
}
