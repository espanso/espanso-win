using Espanso.UI.Core.Troubleshoot;

namespace Espanso.UI.Core.Backend;

/// <summary>
/// The folders of espanso. Not taken from <c>espanso path</c>, because it fails when the configuration
/// can't be loaded, which is when the diagnostics are most useful.
/// </summary>
/// <param name="Config">Null if there is no configuration yet.</param>
public sealed record EspansoPaths(string? Config, string? Packages, string Runtime)
{
    public string LogFile => Path.Combine(Runtime, "espanso.log");

    public string RequireConfig() => Config ?? throw new BackendException(
        "The configuration folder of espanso wasn't found. Start espanso once to create it.");

    /// <param name="espansoFolder">Folder of espanso's executable, for the portable mode.</param>
    public static EspansoPaths Find(string espansoFolder) => Find(
        Environment.GetEnvironmentVariable,
        espansoFolder,
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    /// <summary>Looks in the same places as <c>espanso/src/path/mod.rs</c>.</summary>
    public static EspansoPaths Find(
        Func<string, string?> getVariable, string espansoFolder, string home, string appData, string localAppData)
    {
        var config = ConfigFolder.Find(getVariable("ESPANSO_CONFIG_DIR"), espansoFolder, home, appData);

        var runtime = getVariable("ESPANSO_RUNTIME_DIR");
        if (string.IsNullOrEmpty(runtime))
        {
            var portable = Path.Combine(espansoFolder, ".espanso-runtime");
            runtime = Directory.Exists(portable) ? portable : Path.Combine(localAppData, "espanso");
        }

        var packages = getVariable("ESPANSO_PACKAGE_DIR");
        if (string.IsNullOrEmpty(packages) && config is not null)
        {
            string[] candidates =
            [
                Path.Combine(config, "match", "packages"),
                Path.Combine(config, "packages"), // The other two are from old versions.
                Path.Combine(runtime, "packages"),
            ];
            packages = candidates.FirstOrDefault(Directory.Exists) ?? candidates[0];
        }

        return new EspansoPaths(
            config,
            string.IsNullOrEmpty(packages) ? null : Path.GetFullPath(packages),
            Path.GetFullPath(runtime));
    }
}
