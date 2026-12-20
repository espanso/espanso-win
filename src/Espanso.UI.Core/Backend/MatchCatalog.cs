using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Espanso.UI.Core.Backend;

/// <summary>
/// Joins the match files with <c>espanso match list --json</c>. The files say where each match is, and
/// the command says which ones espanso uses, after its imports, includes and excludes.
/// </summary>
public sealed partial class MatchCatalog(EspansoPaths paths, IEspansoCli cli) : IMatchCatalog
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public async Task<MatchList> GetMatchesAsync(CancellationToken cancellationToken = default)
    {
        var config = paths.RequireConfig();
        var files = Task.Run(() => ReadFiles(config), cancellationToken);

        List<ResolvedMatch> resolved;
        try
        {
            resolved = await GetResolvedAsync(cancellationToken);
        }
        catch (BackendException e)
        {
            return new MatchList(await files, e.Message);
        }

        return new MatchList(Join(await files, resolved));
    }

    private async Task<List<ResolvedMatch>> GetResolvedAsync(CancellationToken cancellationToken)
    {
        var result = await cli.RunAsync(["match", "list", "--json"], Timeout, cancellationToken);
        if (result.ExitCode != 0)
        {
            var error = result.Error.Trim();
            throw new BackendException(error.Length > 0 ? error : "espanso can't list its matches.");
        }

        try
        {
            return JsonSerializer.Deserialize(result.Output, ResolvedMatchJsonContext.Default.ListResolvedMatch) ?? [];
        }
        catch (JsonException e)
        {
            throw new BackendException($"Unable to understand the matches of espanso: {e.Message}", e);
        }
    }

    private List<MatchFile> ReadFiles(string config)
    {
        var matchFolder = Path.GetFullPath(Path.Combine(config, "match"));
        var packages = paths.Packages ?? Path.Combine(matchFolder, "packages");
        return
        [
            .. FindFiles(matchFolder)
                .Where(path => !IsInside(path, packages))
                .Select(path => ReadFile(path, Path.GetRelativePath(matchFolder, path), package: null)),
            .. FindFiles(packages)
                .Where(path => Path.GetFileName(path) is not ("_manifest.yml" or "_pkgsource.yml"))
                .Select(path =>
                {
                    var name = Path.GetRelativePath(packages, path);
                    var package = name.Split(Path.DirectorySeparatorChar)[0];
                    return ReadFile(path, name == Path.Combine(package, "package.yml") ? package : name, package);
                }),
        ];
    }

    private static IEnumerable<string> FindFiles(string folder)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        return Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*", options)
                .Where(path => Path.GetExtension(path).ToLowerInvariant() is ".yml" or ".yaml")
                .Order(StringComparer.OrdinalIgnoreCase)
            : [];
    }

    private static bool IsInside(string path, string folder) => path.StartsWith(
        Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private static MatchFile ReadFile(string path, string name, string? package)
    {
        try
        {
            return new MatchFile(path, name, MatchFileReader.Read(path)) { Package = package };
        }
        catch (BackendException e)
        {
            return new MatchFile(path, name, []) { Package = package, Error = e.Message };
        }
    }

    /// <summary>
    /// Finds each match of espanso in the files. The command doesn't say where they come from, so this
    /// compares what they do. Matches that aren't in the files go to a last one without a path.
    /// </summary>
    private static List<MatchFile> Join(List<MatchFile> files, List<ResolvedMatch> resolved)
    {
        // There can be more than one equal match.
        var pending = resolved.GroupBy(GetKey).ToDictionary(group => group.Key, group => group.Count());

        bool Take(string key)
        {
            if (pending.GetValueOrDefault(key) == 0)
            {
                return false;
            }

            pending[key]--;
            return true;
        }

        List<MatchFile> joined =
        [
            .. files.Select(file => file with
            {
                Matches =
                [
                    .. file.Matches.Select(match =>
                        match with { IsUsed = match.Kind != MatchKind.None && Take(GetKey(match)) }),
                ],
            }),
        ];

        List<MatchEntry> others =
        [
            .. resolved
                .Where(match => Take(GetKey(match)))
                .Select((match, index) => new MatchEntry(null, index, match.Triggers)
                {
                    Label = match.Label,
                    Content = match.Replace,
                    IsUsed = true,
                }),
        ];
        if (others.Count > 0)
        {
            joined.Add(new MatchFile(null, "Other files", others));
        }

        return joined;
    }

    private static string GetKey(ResolvedMatch match) => GetKey(match.Triggers, match.Replace, match.Label);

    private static string GetKey(MatchEntry match) => GetKey(
        match.Triggers.Count > 0 ? match.Triggers : [match.Regex ?? "(none)"],
        match.Kind == MatchKind.Form ? ResolveForm(match.Content) : match.Content,
        match.Label);

    private static string GetKey(IEnumerable<string> triggers, string replace, string? label) =>
        string.Join('\0', [.. triggers, replace.ReplaceLineEndings("\n"), label]);

    // espanso converts forms into texts with variables. See loader/yaml/mod.rs in espanso-config.
    private static string ResolveForm(string layout) =>
        FormControl().Replace(layout, "{{form1.$1}}").Replace(@"\{", "{ ").Replace(@"\}", " }");

    [GeneratedRegex(@"\[\[\s*(\w+)(\.\w+)?\s*\]\]")]
    private static partial Regex FormControl();
}

/// <summary>An item of <c>espanso match list --json</c>.</summary>
internal sealed record ResolvedMatch
{
    /// <summary>The triggers, or the regex.</summary>
    public required IReadOnlyList<string> Triggers { get; init; }

    /// <summary>The text, or the path of the image.</summary>
    public required string Replace { get; init; }

    public string? Label { get; set; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(List<ResolvedMatch>))]
internal sealed partial class ResolvedMatchJsonContext : JsonSerializerContext;
