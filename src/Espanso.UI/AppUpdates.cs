using System.Diagnostics;
using System.Net.Http.Headers;
using System.Reflection;
using System.Runtime.InteropServices;
using Espanso.UI.Core.Backend;
using Espanso.UI.Core.Updates;
using Microsoft.Win32;

namespace Espanso.UI;

/// <summary>The updater, for the copy that is running.</summary>
internal static class AppUpdates
{
    // From installer/espanso.iss.
    private const string UninstallKey =
        @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{8C0F5B6E-3D52-4B0B-9A57-6E1D0C7B42F9}_is1";

    /// <summary>The version and the commit, like 0.1.0+e74c65d.</summary>
    public static string InformationalVersion { get; } =
        typeof(AppUpdates).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

    public static Updater CreateUpdater(EspansoPaths paths)
    {
        var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan }; // The updater has its own timeouts.
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("espanso-ui", null)); // GitHub requires it.
        return new Updater(
            new UpdateStore(Path.Combine(paths.Runtime, "espanso-ui-updates.json")),
            http,
            new UpdateEnvironment(
                Version.Parse(InformationalVersion.Split('+', '-')[0]),
                RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "ARM64" : "x64",
                IsInstalled(),
                Path.Combine(Path.GetTempPath(), "espanso-ui-update"),
                Authenticode.GetPublisher,
                StartInstaller),
            TimeProvider.System);
    }

    private static bool IsInstalled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(UninstallKey);
        return key?.GetValue("InstallLocation") is string folder
            && string.Equals(
                Path.TrimEndingDirectorySeparator(folder),
                Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),
                StringComparison.OrdinalIgnoreCase);
    }

    // Shows its progress and its errors, but doesn't ask anything. Then it opens the UI again.
    private static void StartInstaller(string file) =>
        Process.Start(new ProcessStartInfo(file, ["/SILENT", "/NORESTART", "/OPENUI=1"]) { UseShellExecute = false })?.Dispose();
}
