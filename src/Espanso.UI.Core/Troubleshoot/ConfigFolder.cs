namespace Espanso.UI.Core.Troubleshoot;

/// <summary>Finds the configuration folder, because the requests of espanso don't have it.</summary>
public static class ConfigFolder
{
    /// <summary>Looks in the same places as <c>espanso/src/path/mod.rs</c>. Returns null if there is none.</summary>
    public static string? Find() => Find(
        Environment.GetEnvironmentVariable("ESPANSO_CONFIG_DIR"),
        AppContext.BaseDirectory,
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));

    public static string? Find(string? fromEnvironment, string exeFolder, string home, string appData)
    {
        // espanso also passes its --config_dir argument in the variable.
        string[] candidates = string.IsNullOrEmpty(fromEnvironment)
            ?
            [
                Path.Combine(exeFolder, ".espanso"), // Portable mode
                Path.Combine(home, ".espanso"),
                Path.Combine(home, ".config", "espanso"),
                Path.Combine(appData, "espanso"),
            ]
            : [fromEnvironment];

        // Explorer doesn't understand the "/" that the variable can have.
        return candidates.Where(Directory.Exists).Select(Path.GetFullPath).FirstOrDefault();
    }
}
