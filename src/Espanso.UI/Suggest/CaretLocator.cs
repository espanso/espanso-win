using System.Runtime.InteropServices;
using Windows.Graphics;

namespace Espanso.UI.Suggest;

/// <summary>
/// Finds the text cursor of the app the user is typing in, to show the suggestions next to it. Call it
/// from a background thread: UI Automation asks the app, which can be slow.
/// </summary>
internal static unsafe partial class CaretLocator
{
    private const int TextPatternId = 10014;
    private const int CharacterUnit = 0;

    private static readonly Guid CUIAutomation = new("ff48dba4-60ef-4201-aa87-54103eef594e");
    private static readonly Guid IUIAutomation = new("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee");
    private static readonly Guid IUIAutomationTextPattern = new("32eba289-3583-42c9-9c59-3b6d9a1e9b6a");

    /// <summary>
    /// The system caret (classic Win32 apps), else the one of UI Automation (VS Code, browsers,
    /// terminals), else the mouse if it's on the app, else the center of the app.
    /// </summary>
    /// <returns>The caret, in pixels. Its height is the one of the line, or a guess for the mouse.</returns>
    public static RectInt32 Find()
    {
        const int MouseHeight = 20;
        var info = new GuiThreadInfo { Size = sizeof(GuiThreadInfo) };
        if (!GetGUIThreadInfo(0, ref info) || !GetWindowRect(info.Active, out var app))
        {
            GetCursorPos(out var mouse);
            return new RectInt32(mouse.X, mouse.Y, 1, MouseHeight);
        }

        var caret = new Point { X = info.CaretLeft, Y = info.CaretTop };
        if (info.Caret != 0 && ClientToScreen(info.Caret, ref caret) && app.Contains(caret))
        {
            return new RectInt32(caret.X, caret.Y, 1, Math.Max(info.CaretBottom - info.CaretTop, 1));
        }

        if (FromUIAutomation() is { } line && app.Contains(new Point { X = line.X, Y = line.Y }))
        {
            return line;
        }

        GetCursorPos(out var cursor);
        return app.Contains(cursor)
            ? new RectInt32(cursor.X, cursor.Y, 1, MouseHeight)
            : new RectInt32((app.Left + app.Right) / 2, (app.Top + app.Bottom) / 2, 1, MouseHeight);
    }

    /// <summary>
    /// The start of the selection of the focused element, through raw COM calls: the interfaces are
    /// large, and only five methods are needed. The slots are the ones of UIAutomationClient.h.
    /// </summary>
    private static RectInt32? FromUIAutomation()
    {
        nint automation = 0, element = 0, pattern = 0, ranges = 0, range = 0;
        try
        {
            CoInitializeEx(0, 0); // MTA, as the threads of the thread pool are
            var clsid = CUIAutomation;
            var iid = IUIAutomation;
            var patternIid = IUIAutomationTextPattern;
            if (CoCreateInstance(&clsid, 0, 1, &iid, &automation) < 0
                || Call(automation, 8, &element) < 0 || element == 0 // GetFocusedElement
                || ((delegate* unmanaged<nint, int, Guid*, nint*, int>)VTable(element, 14))( // GetCurrentPatternAs
                    element, TextPatternId, &patternIid, &pattern) < 0 || pattern == 0)
            {
                return null;
            }

            int length;
            if (Call(pattern, 5, &ranges) < 0 || ranges == 0 // GetSelection
                || ((delegate* unmanaged<nint, int*, int>)VTable(ranges, 3))(ranges, &length) < 0 || length == 0
                || CallInt(ranges, 4, 0, &range) < 0 || range == 0) // GetElement(0)
            {
                return null;
            }

            // An empty selection has no rectangle: measure the character after it.
            return Rectangle(range) ?? (((delegate* unmanaged<nint, int, int>)VTable(range, 6))(range, CharacterUnit) >= 0
                ? Rectangle(range)
                : null);
        }
        catch (Exception e) when (e is COMException or SEHException)
        {
            return null;
        }
        finally
        {
            foreach (var pointer in (ReadOnlySpan<nint>)[range, ranges, pattern, element, automation])
            {
                if (pointer != 0)
                {
                    Marshal.Release(pointer);
                }
            }
        }
    }

    /// <summary>The first rectangle of the range.</summary>
    private static RectInt32? Rectangle(nint range)
    {
        nint array = 0;
        if (Call(range, 10, &array) < 0 || array == 0) // GetBoundingRectangles: left, top, width, height
        {
            return null;
        }

        try
        {
            if (SafeArrayGetUBound(array, 1, out var upper) < 0 || upper < 3
                || SafeArrayAccessData(array, out var data) < 0)
            {
                return null;
            }

            var values = (double*)data;
            var rect = new RectInt32((int)values[0], (int)values[1], (int)values[2], (int)values[3]);
            SafeArrayUnaccessData(array);
            return rect;
        }
        finally
        {
            SafeArrayDestroy(array);
        }
    }

    private static nint VTable(nint instance, int slot) => (*(nint**)instance)[slot];

    private static int Call(nint instance, int slot, nint* result) =>
        ((delegate* unmanaged<nint, nint*, int>)VTable(instance, slot))(instance, result);

    private static int CallInt(nint instance, int slot, int argument, nint* result) =>
        ((delegate* unmanaged<nint, int, nint*, int>)VTable(instance, slot))(instance, argument, result);

    [LibraryImport("ole32.dll")]
    private static partial int CoInitializeEx(nint reserved, uint model);

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(Guid* clsid, nint outer, uint context, Guid* iid, nint* instance);

    [LibraryImport("oleaut32.dll")]
    private static partial int SafeArrayGetUBound(nint array, uint dimension, out int bound);

    [LibraryImport("oleaut32.dll")]
    private static partial int SafeArrayAccessData(nint array, out nint data);

    [LibraryImport("oleaut32.dll")]
    private static partial int SafeArrayUnaccessData(nint array);

    [LibraryImport("oleaut32.dll")]
    private static partial int SafeArrayDestroy(nint array);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetGUIThreadInfo(uint threadId, ref GuiThreadInfo info);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ClientToScreen(nint window, ref Point point);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint window, out Rect rect);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out Point point);

    private struct Point
    {
        public int X;
        public int Y;
    }

    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public readonly bool Contains(Point point) =>
            point.X >= Left && point.X < Right && point.Y >= Top && point.Y < Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GuiThreadInfo
    {
        public int Size;
        public int Flags;
        public nint Active;
        public nint Focus;
        public nint Capture;
        public nint MenuOwner;
        public nint MoveSize;
        public nint Caret;
        public int CaretLeft;
        public int CaretTop;
        public int CaretRight;
        public int CaretBottom;
    }
}
