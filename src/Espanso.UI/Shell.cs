using System.ComponentModel;
using System.Diagnostics;
using Windows.ApplicationModel.DataTransfer;

namespace Espanso.UI;

/// <summary>Things that the windows ask Windows to do.</summary>
internal static class Shell
{
    /// <summary>
    /// Opens a file, a folder or a URL in its app. A program doesn't inherit our stdout, which espanso
    /// reads until everyone closes it.
    /// </summary>
    public static void Open(string path, string arguments = "")
    {
        try
        {
            Process.Start(new ProcessStartInfo(path, arguments) { UseShellExecute = true })?.Dispose();
        }
        catch (Win32Exception e)
        {
            StandardError.WriteLine($"espanso-ui: unable to open '{path}': {e.Message}");
            if (File.Exists(path))
            {
                // Many computers have no app for .yml files.
                Process.Start("notepad.exe", [path]).Dispose();
            }
        }
    }

    public static void Copy(string text)
    {
        var data = new DataPackage();
        data.SetText(text);
        Clipboard.SetContent(data);
        Clipboard.Flush(); // Otherwise, the text is lost when the window is closed.
    }
}
