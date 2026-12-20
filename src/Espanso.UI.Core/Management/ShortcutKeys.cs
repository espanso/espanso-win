namespace Espanso.UI.Core.Management;

/// <summary>
/// The keys that espanso accepts in a shortcut, from espanso-detect/src/hotkey/keys.rs and
/// https://espanso.org/docs/configuration/options/#customizing-the-search-shortcut
/// </summary>
public static class ShortcutKeys
{
    // In the order in which they are written.
    private static readonly SettingChoice[] SingleModifiers =
        [new("CTRL", "Ctrl"), new("ALT", "Alt"), new("SHIFT", "Shift"), new("META", "Windows")];

    /// <summary>None, each modifier, and the combinations of two and three.</summary>
    public static IReadOnlyList<SettingChoice> Modifiers { get; } =
    [
        new("OFF", "None"),
        .. Enumerable.Range(1, (1 << SingleModifiers.Length) - 2)
            .Select(bits => SingleModifiers.Where((_, i) => (bits & (1 << i)) != 0).ToArray())
            .OrderBy(modifiers => modifiers.Length)
            .Select(modifiers => new SettingChoice(
                string.Join('+', modifiers.Select(modifier => modifier.Value)),
                string.Join(" + ", modifiers.Select(modifier => modifier.Label)))),
    ];

    /// <summary>The keys that go after the modifiers.</summary>
    public static IReadOnlyList<SettingChoice> Keys { get; } =
    [
        new("SPACE", "Space"),
        new("ENTER", "Enter"),
        new("TAB", "Tab"),
        new("INSERT", "Insert"),
        new("UP", "Up"),
        new("DOWN", "Down"),
        new("LEFT", "Left"),
        new("RIGHT", "Right"),
        new("HOME", "Home"),
        new("END", "End"),
        new("PAGEUP", "Page Up"),
        new("PAGEDOWN", "Page Down"),
        .. Enumerable.Range('A', 26).Select(letter => new SettingChoice($"{(char)letter}", $"{(char)letter}")),
        .. Enumerable.Range(0, 10).Select(number => new SettingChoice($"{number}", $"{number}")),
        .. Enumerable.Range(1, 20).Select(number => new SettingChoice($"F{number}", $"F{number}")),
        .. Enumerable.Range(0, 10).Select(number => new SettingChoice($"NUMPAD{number}", $"Numpad {number}")),
    ];

    /// <summary>Finds a shortcut in the lists. Both are -1 if it isn't there, like one with a key code.</summary>
    public static (int Modifier, int Key) Find(string shortcut)
    {
        var modifiers = new HashSet<string>();
        var key = -1;
        foreach (var token in shortcut.Split('+', StringSplitOptions.TrimEntries))
        {
            var name = token.ToUpperInvariant() switch
            {
                "OPTION" => "ALT",
                "CMD" => "META",
                var other => other,
            };
            if (SingleModifiers.Any(modifier => modifier.Value == name))
            {
                modifiers.Add(name);
                continue;
            }

            key = IndexOf(Keys, name);
            if (key < 0)
            {
                return (-1, -1);
            }
        }

        var all = string.Join('+', SingleModifiers.Select(modifier => modifier.Value).Where(modifiers.Contains));
        var index = IndexOf(Modifiers, all);
        return index < 0 || key < 0 ? (-1, -1) : (index, key);
    }

    private static int IndexOf(IReadOnlyList<SettingChoice> choices, string value)
    {
        for (var i = 0; i < choices.Count; i++)
        {
            if (choices[i].Value == value)
            {
                return i;
            }
        }

        return -1;
    }
}
