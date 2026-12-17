using System.Runtime.InteropServices;

namespace Espanso.UI;

/// <summary>
/// Writes to stderr from a GUI executable. Windows only gives it a stderr when the parent
/// redirects one (as espanso core does); from a terminal, we attach to its console instead.
/// </summary>
internal static partial class StandardError
{
    private const int StdErrorHandle = -12;
    private const uint AttachParentProcess = uint.MaxValue;

    public static void WriteLine(string message)
    {
        if (GetStdHandle(StdErrorHandle) is not (0 or -1))
        {
            Console.Error.WriteLine(message);
            return;
        }

        if (!AttachConsole(AttachParentProcess))
        {
            return; // No redirection and no console: nobody to tell.
        }

        using var console = new StreamWriter(new FileStream("CONOUT$", FileMode.Open, FileAccess.Write, FileShare.ReadWrite));
        console.WriteLine(message);
    }

    [LibraryImport("kernel32.dll")]
    private static partial nint GetStdHandle(int handle);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AttachConsole(uint processId);
}
