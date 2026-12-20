using CommunityToolkit.Mvvm.ComponentModel;
using Espanso.UI.Core.Backend;

namespace Espanso.UI.Core.Management;

public sealed partial class SettingsViewModel : ObservableObject
{
    private static readonly SettingChoice[] ToggleKeys =
    [
        new("OFF", "None"),
        new("CTRL", "Ctrl"),
        new("ALT", "Alt"),
        new("SHIFT", "Shift"),
        new("META", "Windows"),
        new("LEFT_CTRL", "Left Ctrl"),
        new("LEFT_ALT", "Left Alt"),
        new("LEFT_SHIFT", "Left Shift"),
        new("LEFT_META", "Left Windows"),
        new("RIGHT_CTRL", "Right Ctrl"),
        new("RIGHT_ALT", "Right Alt"),
        new("RIGHT_SHIFT", "Right Shift"),
        new("RIGHT_META", "Right Windows"),
    ];

    private static readonly SettingChoice[] Backends =
    [
        new("auto", "Auto (recommended)"),
        new("clipboard", "Clipboard"),
        new("inject", "Key presses"),
    ];

    private readonly IConfigStore _store;
    private readonly Dictionary<string, SettingItem> _known;

    // To ignore what was read before the last change.
    private int _changes;
    private int _pendingChanges;

    public SettingsViewModel(IConfigStore store)
    {
        _store = store;
        _known = Groups.SelectMany(group => group.Items).ToDictionary(item => item.Key);
        foreach (var item in _known.Values)
        {
            item.Changed += async item => await SaveAsync(item);
        }
    }

    /// <summary>
    /// Always the same items, so that the controls keep the focus when the file changes. The defaults
    /// are from espanso-config/src/config/resolve.rs, on Windows. The icons are from Segoe Fluent
    /// Icons, and exist in Segoe MDL2 Assets too, for Windows 10.
    /// </summary>
    public List<SettingGroup> Groups { get; } =
    [
        new("General",
        [
            new("auto_restart", "\uE72C", "Reload on changes", "Use the new configuration when its files change.", "true", SettingKind.Toggle),
            new("show_icon", "\uE890", "Tray icon", "Show the icon of espanso next to the clock.", "true", SettingKind.Toggle),
            new("show_notifications", "\uEA8F", "Notifications", "Tell when espanso is enabled, disabled or reloaded.", "true", SettingKind.Toggle),
        ]),
        new("Shortcuts",
        [
            new("toggle_key", "\uE765", "Toggle key", "Press it twice to disable or enable espanso.", "OFF", SettingKind.Choice, ToggleKeys),
            new("search_shortcut", "\uE721", "Search shortcut", "Opens the search window.", "ALT+SPACE", SettingKind.Shortcut),
            new("search_trigger", "\uE70F", "Search trigger", "Type it to open the search window. Leave it empty to turn it off.", "OFF", SettingKind.Text),
        ]),
        new("Insertion",
        [
            new("backend", "\uE8AC", "Backend", "How espanso inserts the text.", "auto", SettingKind.Choice, Backends),
            new("clipboard_threshold", "\uE8E9", "Clipboard threshold", "With the auto backend, longer texts use the clipboard.", "100", SettingKind.Number),
            new("preserve_clipboard", "\uE77F", "Preserve the clipboard", "Restore what you had copied after using the clipboard.", "true", SettingKind.Toggle),
            new("undo_backspace", "\uE7A7", "Undo with Backspace", "Press it after an insertion to get the trigger back.", "true", SettingKind.Toggle),
        ]),
    ];

    /// <summary>The options in the file that aren't in any group.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOthers))]
    public partial List<SettingItem> Others { get; private set; } = [];

    /// <summary>The file with the options, or an empty string if it can't be read.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFile))]
    public partial string FilePath { get; private set; } = "";

    /// <summary>Why the file can't be read.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string Error { get; private set; } = "";

    /// <summary>Why the last change wasn't saved.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSaveError))]
    public partial string SaveError { get; private set; } = "";

    public bool HasOthers => Others.Count > 0;

    public bool HasFile => FilePath.Length > 0;

    public bool HasError => Error.Length > 0;

    public bool HasSaveError => SaveError.Length > 0;

    public async Task LoadAsync()
    {
        var changes = _changes;
        ConfigOptions options;
        try
        {
            options = await _store.GetOptionsAsync();
        }
        catch (BackendException e)
        {
            // Not the defaults, because espanso doesn't use them in this case.
            Others = [];
            FilePath = "";
            Error = e.Message;
            return;
        }

        if (_pendingChanges > 0 || changes != _changes)
        {
            return; // It can be old. The window loads it again when the change is in the file.
        }

        Error = "";
        FilePath = options.Path;
        var values = options.Values.ToDictionary();
        foreach (var item in _known.Values)
        {
            item.Value = values.GetValueOrDefault(item.Key, item.DefaultValue);
        }

        Others =
        [
            .. options.Values
                .Where(option => !_known.ContainsKey(option.Key))
                .Select(option => new SettingItem(option.Key, "", option.Key, "", option.Value, SettingKind.Text)),
        ];
    }

    private async Task SaveAsync(SettingItem item)
    {
        _changes++;
        _pendingChanges++;
        var error = "";
        try
        {
            await _store.SetOptionAsync(item.Key, item.Value, isText: item.IsText && !item.IsOff);
        }
        catch (BackendException e)
        {
            error = e.Message;
        }

        _pendingChanges--;
        SaveError = error;
        if (error.Length > 0)
        {
            await LoadAsync(); // Show again what the file has.
        }
    }
}
