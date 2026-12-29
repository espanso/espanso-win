using System.Runtime.InteropServices;
using Espanso.UI.Core.Suggest;
using Microsoft.UI.Xaml;
using Windows.Foundation;
using Windows.Graphics;
using WinRT.Interop;

namespace Espanso.UI.Suggest;

/// <summary>
/// Shows the matches that start with what the user types after the prefix. It never takes the focus,
/// because the user is typing in another app: while it's shown, it takes the selection keys from there.
/// </summary>
public sealed partial class SuggestWindow : Window
{
    private const int RowHeightInDips = 26;
    private const int ExtendedStyle = -20;
    private const int Owner = -8;
    private const long NoActivate = 0x08000000;
    private const long ToolWindow = 0x00000080;
    private const int OffScreen = -32000;
    private const nint TopMost = -1;
    private const uint NoMoveSizeActivate = 0x0001 | 0x0002 | 0x0010;
    private const uint ShowWindowFlag = 0x0040;
    private const int HideWindow = 0;
    private const int LowLevelKeyboardHook = 13;
    private const nint KeyDown = 0x0100;
    private const uint Tab = 0x09, Enter = 0x0D, Up = 0x26, Down = 0x28;

    /// <summary>The hook is a static function, which only this window uses.</summary>
    private static SuggestWindow? s_hooked;

    private readonly nint _handle;
    private readonly Action<string> _onSelected;
    private readonly Func<SuggestSettings> _loadSettings;
    private SuggestSettings _settings = new();
    private IReadOnlyList<SuggestItem> _items = [];
    private readonly TaskCompletionSource _ready = new();
    private bool _wasShown;
    private nint _hook;

    /// <param name="onSelected">Receives the trigger the user chose, with Tab or Enter.</param>
    /// <param name="loadSettings">Gives the size of the list, read again each time it appears.</param>
    public SuggestWindow(Action<string> onSelected, Func<SuggestSettings> loadSettings)
    {
        _onSelected = onSelected;
        _loadSettings = loadSettings;
        InitializeComponent();
        PopupWindow.Setup(this, hasTitleBar: false);
        _handle = WindowNative.GetWindowHandle(this);
        SetWindowLongPtr(_handle, ExtendedStyle, GetWindowLongPtr(_handle, ExtendedStyle) | NoActivate | ToolWindow);

        // WinUI only draws the content of a window that was activated once. The app activates it
        // off screen, where it's hidden right away: with NoActivate, it doesn't take the focus.
        AppWindow.Move(new PointInt32(OffScreen, OffScreen));
        Activated += (_, _) =>
        {
            if (!_wasShown)
            {
                ShowWindow(_handle, HideWindow);
            }

            _ready.TrySetResult();
        };
        Closed += (_, _) => SetHook(false);
    }

    /// <summary>
    /// Completes when the window has started. Before that, WinUI takes a shown window out of the front.
    /// </summary>
    public Task Ready => _ready.Task.WaitAsync(TimeSpan.FromSeconds(2)).ContinueWith(_ => { });

    /// <param name="caret">Where the user types: the list appears under it.</param>
    public void Update(SuggestRequest request, RectInt32 caret)
    {
        if (request.Items.Count == 0)
        {
            Hide();
            return;
        }

        if (!_items.SequenceEqual(request.Items))
        {
            _items = request.Items;
            // A List, and not the interface: NativeAOT only has the WinRT code for the types it can see.
            List.ItemsSource = _items.ToList();
            List.UpdateLayout();
            if (!IsWindowVisible(_handle))
            {
                _settings = _loadSettings();
            }

            // The padding of the border, and the visible rows: the others scroll.
            var height = 8 + (RowHeightInDips * Math.Min(_items.Count, _settings.Rows));
            PopupWindow.ResizeUnder(this, caret, _settings.Width, height);
            List.SelectedIndex = 0;
        }

        _wasShown = true;
        // Windows ignores TopMost for a process that can't take the foreground, which is the case
        // when espanso starts it. A window is always above its owner: own the app the user types in.
        var app = GetForegroundWindow();
        SetWindowLongPtr(_handle, Owner, app == _handle ? 0 : app);
        SetWindowPos(_handle, TopMost, 0, 0, 0, 0, NoMoveSizeActivate | ShowWindowFlag);
        if (app != _handle && GetForegroundWindow() == _handle)
        {
            SetForegroundWindow(app); // WinUI can activate it anyway: the user keeps typing in the app
        }
        SetHook(true);
    }

    private void Hide()
    {
        SetHook(false);
        ShowWindow(_handle, HideWindow);
        SetWindowLongPtr(_handle, Owner, 0); // So that the app can close without closing it
        _items = [];
    }

    /// <summary>Handles a key pressed in any app. Returns true to keep it from that app.</summary>
    private bool OnKeyDown(uint key)
    {
        var count = _items.Count;
        switch (key)
        {
            case Up or Down:
                List.SelectedIndex = (List.SelectedIndex + (key == Down ? 1 : count - 1)) % count;
                List.ScrollIntoView(List.SelectedItem);
                return true;
            case Tab or Enter:
                var trigger = _items[List.SelectedIndex].Trigger;
                Hide();
                _onSelected(trigger);
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// A low-level hook sees the keys before every app, espanso included: the keys it keeps don't
    /// change what espanso thinks the user typed.
    /// </summary>
    private unsafe void SetHook(bool install)
    {
        if (install == (_hook != 0))
        {
            return;
        }

        if (install)
        {
            s_hooked = this;
            _hook = SetWindowsHookEx(LowLevelKeyboardHook, &OnHook, GetModuleHandle(null), 0);
        }
        else
        {
            UnhookWindowsHookEx(_hook);
            _hook = 0;
            s_hooked = null;
        }
    }

    [UnmanagedCallersOnly]
    private static nint OnHook(int code, nint message, nint data)
    {
        // The first field of KBDLLHOOKSTRUCT is the virtual key.
        if (code >= 0 && message == KeyDown && s_hooked?.OnKeyDown((uint)Marshal.ReadInt32(data)) == true)
        {
            return 1;
        }

        return CallNextHookEx(0, code, message, data);
    }

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static partial long GetWindowLongPtr(nint window, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static partial long SetWindowLongPtr(nint window, int index, long value);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowsHookExW")]
    private static unsafe partial nint SetWindowsHookEx(
        int type, delegate* unmanaged<int, nint, nint, nint> callback, nint module, uint threadId);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnhookWindowsHookEx(nint hook);

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(nint window, int command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    private static partial nint CallNextHookEx(nint hook, int code, nint message, nint data);

    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint GetModuleHandle(string? name);
}
