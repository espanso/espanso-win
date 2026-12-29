using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics;
using WinRT.Interop;

namespace Espanso.UI;

/// <summary>Window management shared by the windows that espanso opens over other apps.</summary>
internal static partial class PopupWindow
{
    private const byte AltKey = 0x12;
    private const uint KeyUp = 0x0002;
    private const double DefaultDpi = 96;
    private const int MarginInDips = 12;

    /// <summary>
    /// Makes the window always on top, and moves it to the display the user is working on. Windows
    /// without a title bar are also hidden from the taskbar and Alt+Tab.
    /// </summary>
    public static void Setup(Window window, bool hasTitleBar)
    {
        var presenter = OverlappedPresenter.Create();
        presenter.SetBorderAndTitleBar(hasBorder: true, hasTitleBar);
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        window.AppWindow.SetPresenter(presenter);
        window.AppWindow.IsShownInSwitchers = hasTitleBar;
        MoveToCurrentDisplay(window);
    }

    /// <summary>
    /// Sets up a window that can stay open while the user works in other apps: it can be resized,
    /// and isn't always on top.
    /// </summary>
    public static void SetupRegular(Window window, TitleBar titleBar)
    {
        window.ExtendsContentIntoTitleBar = true;
        window.SetTitleBar(titleBar);
        titleBar.IconSource = new ImageIconSource { ImageSource = new BitmapImage(new Uri("ms-appx:///Assets/logo.png")) };
        MoveToCurrentDisplay(window);
    }

    private static void MoveToCurrentDisplay(Window window)
    {
        var display = DisplayArea.GetFromWindowId(
            Win32Interop.GetWindowIdFromWindow(GetForegroundWindow()), DisplayAreaFallback.Primary);
        window.AppWindow.Move(new PointInt32(display.WorkArea.X, display.WorkArea.Y));
    }

    /// <summary>Changes the size of the content, and centers the window in its display.</summary>
    public static void ResizeAndCenter(Window window, double widthInDips, double heightInDips)
    {
        var area = DisplayArea.GetFromWindowId(window.AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        var scale = GetDpiForWindow(WindowNative.GetWindowHandle(window)) / DefaultDpi;

        // Not ResizeClient: it adds the height of the title bar even if the content extends into it.
        var appWindow = window.AppWindow;
        var borderWidth = appWindow.Size.Width - appWindow.ClientSize.Width;
        var borderHeight = appWindow.Size.Height - appWindow.ClientSize.Height;
        var width = Math.Min((int)Math.Ceiling(widthInDips * scale) + borderWidth, area.Width);
        var height = Math.Min((int)Math.Ceiling(heightInDips * scale) + borderHeight, area.Height);
        appWindow.MoveAndResize(new RectInt32(
            area.X + ((area.Width - width) / 2),
            area.Y + ((area.Height - height) / 2),
            width,
            height));
    }

    /// <summary>Where the mouse is, in pixels.</summary>
    public static PointInt32 GetCursor()
    {
        GetCursorPos(out var point);
        return new PointInt32(point.X, point.Y);
    }

    /// <summary>
    /// Changes the size of the content, and puts the window above a point. It stays out of the taskbar,
    /// which can be on any side of the display.
    /// </summary>
    public static void ResizeNear(Window window, PointInt32 point, double widthInDips, double heightInDips)
    {
        var area = DisplayArea.GetFromPoint(point, DisplayAreaFallback.Nearest).WorkArea;
        var appWindow = window.AppWindow;
        appWindow.Move(new PointInt32(area.X, area.Y)); // The scale is the one of its display.
        var scale = GetDpiForWindow(WindowNative.GetWindowHandle(window)) / DefaultDpi;

        var borderWidth = appWindow.Size.Width - appWindow.ClientSize.Width;
        var borderHeight = appWindow.Size.Height - appWindow.ClientSize.Height;
        var margin = (int)(MarginInDips * scale);
        var width = Math.Min((int)Math.Ceiling(widthInDips * scale) + borderWidth, area.Width - (2 * margin));
        var height = Math.Min((int)Math.Ceiling(heightInDips * scale) + borderHeight, area.Height - (2 * margin));
        appWindow.MoveAndResize(new RectInt32(
            Math.Clamp(point.X - (width / 2), area.X + margin, area.X + area.Width - margin - width),
            Math.Clamp(point.Y - margin - height, area.Y + margin, area.Y + area.Height - margin - height),
            width,
            height));
    }

    /// <summary>
    /// Changes the size of the content, and puts the window under a line of text, or above it if there
    /// isn't enough room under it, like the completion list of an editor.
    /// </summary>
    /// <param name="line">The text cursor, in pixels. Its height is the one of the line.</param>
    public static void ResizeUnder(Window window, RectInt32 line, double widthInDips, double heightInDips)
    {
        var area = DisplayArea.GetFromPoint(new PointInt32(line.X, line.Y), DisplayAreaFallback.Nearest).WorkArea;
        var appWindow = window.AppWindow;
        appWindow.Move(new PointInt32(area.X, area.Y)); // The scale is the one of its display.
        var scale = GetDpiForWindow(WindowNative.GetWindowHandle(window)) / DefaultDpi;

        var gap = (int)(4 * scale);
        var width = Math.Min((int)Math.Ceiling(widthInDips * scale), area.Width);
        var height = Math.Min((int)Math.Ceiling(heightInDips * scale), area.Height);
        var below = line.Y + line.Height + gap;
        var y = below + height <= area.Y + area.Height ? below : line.Y - gap - height;
        appWindow.MoveAndResize(new RectInt32(
            Math.Clamp(line.X, area.X, area.X + area.Width - width),
            Math.Clamp(y, area.Y, area.Y + area.Height - height),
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
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out CursorPoint point);

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForWindow(nint window);

    [LibraryImport("user32.dll", EntryPoint = "keybd_event")]
    private static partial void SendKey(byte virtualKey, byte scanCode, uint flags, nuint extraInfo);

    private struct CursorPoint
    {
        public int X;
        public int Y;
    }
}
