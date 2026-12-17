namespace Espanso.UI.Core.Search;

/// <summary>Finds items like modulo does, so that searches give the same results.</summary>
public static class SearchFilter
{
    private const char CommandPrefix = '>';

    /// <summary>
    /// Returns the items that contain every word of the query, ignoring case. espanso's own
    /// commands are only found by queries that start with <c>&gt;</c>, which find nothing else.
    /// </summary>
    public static List<SearchItem> Apply(IEnumerable<SearchItem> items, string query)
    {
        var wantsCommands = query.StartsWith(CommandPrefix);
        var keywords = query.TrimStart(CommandPrefix)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        return [.. items.Where(item =>
            item.IsBuiltin == wantsCommands && Array.TrueForAll(keywords, keyword => Contains(item, keyword)))];
    }

    private static bool Contains(SearchItem item, string keyword) =>
        item.Label.Contains(keyword, StringComparison.OrdinalIgnoreCase)
        || (item.Trigger?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false)
        || item.SearchTerms.Any(term => term.Contains(keyword, StringComparison.OrdinalIgnoreCase));
}
