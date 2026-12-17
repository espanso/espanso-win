using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using WinRT.Interop;

namespace Espanso.UI;

/// <summary>Window management shared by the windows that espanso opens over other apps.</summary>
internal static partial class PopupWindow
{
    private const byte AltKey = 0x12;
    private const uint KeyUp = 0x0002;
    private const double DefaultDpi = 96;

    /// <summary>
    /// Makes the window borderless and always on top, in the center of the display the user is
    /// working on.
    /// </summary>
    public static void Setup(Window window, int widthInDips, int heightInDips)
    {
        var presenter = OverlappedPresenter.Create();
        presenter.SetBorderAndTitleBar(hasBorder: true, hasTitleBar: false);
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        window.AppWindow.SetPresenter(presenter);
        window.AppWindow.IsShownInSwitchers = false;

        var display = DisplayArea.GetFromWindowId(
            Win32Interop.GetWindowIdFromWindow(GetForegroundWindow()), DisplayAreaFallback.Primary);
        var area = display.WorkArea;

        // Windows reports the DPI of the display the window is in, so move it there first.
        window.AppWindow.Move(new PointInt32(area.X, area.Y));
        var scale = GetDpiForWindow(WindowNative.GetWindowHandle(window)) / DefaultDpi;
        var width = Math.Min((int)(widthInDips * scale), area.Width);
        var height = Math.Min((int)(heightInDips * scale), area.Height);
        window.AppWindow.MoveAndResize(new RectInt32(
            area.X + ((area.Width - width) / 2),
            area.Y + ((area.Height - height) / 2),
            width,
            height));
    }

    /// <summary>
    /// Gives the window the keyboard focus. Windows doesn't let background processes take it, unless
    /// the last input came from them: modulo also presses Alt because of this.
    /// </summary>
    public static void BringToForeground(Window window)
    {
        var handle = WindowNative.GetWindowHandle(window);
        if (GetForegroundWindow() == handle)
        {
            return;
        }

        SendKey(AltKey, 0, 0, 0);
        SendKey(AltKey, 0, KeyUp, 0);
        SetForegroundWindow(handle);
    }

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForWindow(nint window);

    [LibraryImport("user32.dll", EntryPoint = "keybd_event")]
    private static partial void SendKey(byte virtualKey, byte scanCode, uint flags, nuint extraInfo);
}
