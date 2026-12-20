using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using Espanso.UI.Core.Backend;
using Espanso.UI.Core.TextView;

namespace Espanso.UI.Core.Management;

public sealed partial class DiagnosticsViewModel(
    EspansoPaths paths, string? executable, IDaemonClient daemon, ILogSource log, string uiVersion,
    string bundledEspanso, string home) : ObservableObject
{
    /// <summary>A list, and not an interface, because NativeAOT has to know the type.</summary>
    [ObservableProperty]
    public partial List<MatchDetail> Details { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoLog))]
    public partial List<TextLine> LogLines { get; private set; } = [];

    public bool HasNoLog => LogLines.Count == 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string Error { get; private set; } = "";

    public bool HasError => Error.Length > 0;

    public string? ConfigFolder => paths.Config;

    public bool HasConfigFolder => ConfigFolder is not null;

    /// <summary>
    /// The details, to paste them in an issue. Without the log, which can have private data, and without
    /// the name of the user, which is in the paths.
    /// </summary>
    public string Report => string.Join(Environment.NewLine, Details.Select(detail =>
        $"{detail.Name}: {detail.Value.Replace(home, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase)}"));

    public async Task LoadAsync()
    {
        string version;
        try
        {
            version = await daemon.GetVersionAsync();
        }
        catch (BackendException e)
        {
            version = $"Unknown. {e.Message}";
        }

        var isRunning = await daemon.IsRunningAsync();
        Details =
        [
            new("Espanso", version),
            new("Espanso UI", uiVersion),
            new("Bundled espanso", bundledEspanso),
            new("Status", isRunning ? "Running" : "Not running"),
            new("Windows", $"{Environment.OSVersion.Version} ({RuntimeInformation.OSArchitecture})"),
            new("Executable", executable ?? "Not found"),
            new("Configuration", paths.Config ?? "Not found"),
            new("Packages", paths.Packages ?? "Not found"),
            new("Log", paths.LogFile),
        ];

        try
        {
            var text = await log.ReadAsync();
            LogLines = text.Length == 0 ? [] : new TextLines(text).Lines;
            Error = "";
        }
        catch (BackendException e)
        {
            LogLines = [];
            Error = e.Message;
        }
    }
}
