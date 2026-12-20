using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Espanso.UI.Core.Management;

public enum SettingKind
{
    /// <summary>Any text, or OFF.</summary>
    Text,

    /// <summary>Modifiers and a key, or OFF.</summary>
    Shortcut,
    Toggle,
    Choice,
    Number,
}

/// <param name="Value">How it is written in the file.</param>
/// <param name="Label">How it is shown.</param>
public sealed record SettingChoice(string Value, string Label);

public sealed class SettingGroup(string title, List<SettingItem> items)
{
    public string Title { get; } = title;

    public List<SettingItem> Items { get; } = items;
}

/// <summary>An option of espanso, with a control to change it.</summary>
public sealed class SettingItem(
    string key, string icon, string title, string description, string defaultValue, SettingKind kind, SettingChoice[]? choices = null)
    : ObservableObject
{
    private readonly SettingChoice[] _choices = choices ?? [];
    private string _value = defaultValue;
    private int _lastKey = Math.Max(0, ShortcutKeys.Find(defaultValue).Key);

    /// <summary>The user changed the value with one of the controls.</summary>
    public event Action<SettingItem>? Changed;

    /// <summary>The name of the option in the file.</summary>
    public string Key { get; } = key;

    public string Icon { get; } = icon;

    public string Title { get; } = title;

    public string Description { get; } = description;

    /// <summary>What espanso uses if the file doesn't have it.</summary>
    public string DefaultValue { get; } = defaultValue;

    public bool IsText { get; } = kind == SettingKind.Text;

    public bool IsShortcut { get; } = kind == SettingKind.Shortcut;

    public bool IsToggle { get; } = kind == SettingKind.Toggle;

    public bool IsChoice { get; } = kind == SettingKind.Choice;

    public bool IsNumber { get; } = kind == SettingKind.Number;

    /// <summary>A list, and not an interface, because NativeAOT has to know the type.</summary>
    public List<string> ChoiceLabels { get; } = [.. (choices ?? []).Select(choice => choice.Label)];

    /// <summary>The value as it is written in the file. Setting it doesn't raise <see cref="Changed"/>.</summary>
    public string Value
    {
        get => _value;
        set
        {
            if (SetProperty(ref _value, value))
            {
                if (IsShortcut && ShortcutKeys.Find(value).Key is >= 0 and var key)
                {
                    _lastKey = key;
                }

                OnPropertyChanged(nameof(Text));
                OnPropertyChanged(nameof(ModifierIndex));
                OnPropertyChanged(nameof(KeyIndex));
                OnPropertyChanged(nameof(HasKey));
                OnPropertyChanged(nameof(IsOn));
                OnPropertyChanged(nameof(ChoiceIndex));
                OnPropertyChanged(nameof(Number));
            }
        }
    }

    /// <summary>OFF for espanso, which only accepts it in these two ways.</summary>
    public bool IsOff => Value is "OFF" or "off";

    /// <summary>Empty if it's off.</summary>
    public string Text
    {
        get => IsOff ? "" : Value;
        set
        {
            if (IsText && value != Text)
            {
                Change(string.IsNullOrWhiteSpace(value) ? "OFF" : value);
                OnPropertyChanged(); // The control can have spaces, or OFF.
            }
        }
    }

    public List<string> ModifierLabels { get; } =
        kind == SettingKind.Shortcut ? [.. ShortcutKeys.Modifiers.Select(choice => choice.Label)] : [];

    public List<string> KeyLabels { get; } =
        kind == SettingKind.Shortcut ? [.. ShortcutKeys.Keys.Select(choice => choice.Label)] : [];

    /// <summary>For screen readers, because there are two controls.</summary>
    public string ModifierName => $"{Title}: modifier";

    public string KeyName => $"{Title}: key";

    /// <summary>0 if it's off, and -1 if the file has something else.</summary>
    public int ModifierIndex
    {
        get => IsOff ? 0 : ShortcutKeys.Find(Value).Modifier;
        set
        {
            if (IsShortcut && value >= 0 && value != ModifierIndex)
            {
                Change(value == 0 ? "OFF" : $"{ShortcutKeys.Modifiers[value].Value}+{ShortcutKeys.Keys[_lastKey].Value}");
            }
        }
    }

    /// <summary>While it's off, the last one. -1 if the file has something else.</summary>
    public int KeyIndex
    {
        get => IsOff ? _lastKey : ShortcutKeys.Find(Value).Key;
        set
        {
            if (IsShortcut && HasKey && value >= 0 && value != KeyIndex)
            {
                var modifier = ModifierIndex > 0 ? ShortcutKeys.Modifiers[ModifierIndex].Value : "ALT";
                Change($"{modifier}+{ShortcutKeys.Keys[value].Value}");
            }
        }
    }

    public bool HasKey => !IsOff;

    public bool IsOn
    {
        get => Value.Equals("true", StringComparison.OrdinalIgnoreCase);
        set
        {
            if (IsToggle && value != IsOn)
            {
                Change(value ? "true" : "false");
            }
        }
    }

    /// <summary>-1 if the file has something else.</summary>
    public int ChoiceIndex
    {
        get => Array.FindIndex(_choices, choice => choice.Value.Equals(Value, StringComparison.OrdinalIgnoreCase));
        set
        {
            // The control sets -1 when it doesn't have the list.
            if (IsChoice && value >= 0 && value != ChoiceIndex)
            {
                Change(_choices[value].Value);
            }
        }
    }

    /// <summary>NaN if the file has something else.</summary>
    public double Number
    {
        get => long.TryParse(Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : double.NaN;
        set
        {
            if (!IsNumber || value.Equals(Number))
            {
                return;
            }

            if (value is >= 0 and <= int.MaxValue)
            {
                Change(((long)value).ToString(CultureInfo.InvariantCulture));
            }

            OnPropertyChanged(); // The control can have a text that isn't valid, or decimals.
        }
    }

    private void Change(string value)
    {
        Value = value;
        Changed?.Invoke(this);
    }
}
