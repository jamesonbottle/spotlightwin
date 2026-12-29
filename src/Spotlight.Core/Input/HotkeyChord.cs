using System.Globalization;

namespace Spotlight.Core.Input;

[Flags]
public enum KeyModifiers
{
    None = 0,
    Control = 1,
    Alt = 2,
    Shift = 4,
    Win = 8,
}

/// <summary>A key with its modifiers, as written in the user's settings.</summary>
/// <param name="Modifiers">Keys held while <paramref name="Key"/> is pressed.</param>
/// <param name="Key">Windows virtual key code.</param>
public readonly record struct HotkeyChord(KeyModifiers Modifiers, int Key)
{
    private const char Separator = '+';
    private const string OtherPrefix = "Key";
    private const int FirstFunctionKey = 0x70;
    private const int FunctionKeys = 24;

    private const int LeftWinKey = 0x5B;
    private const string WinName = "Win";

    /// <summary>The Windows key on its own. Registers only where the Start menu does not claim it.</summary>
    public static readonly HotkeyChord WinAlone = new(KeyModifiers.Win, LeftWinKey);

    private static readonly (KeyModifiers Modifier, string Name)[] ModifierNames =
        [(KeyModifiers.Win, "Win"), (KeyModifiers.Control, "Ctrl"), (KeyModifiers.Alt, "Alt"), (KeyModifiers.Shift, "Shift")];

    private static readonly Dictionary<int, string> KeyNames = BuildKeyNames();

    /// <summary>
    /// Whether the chord may be taken system-wide: a key that types something needs
    /// Ctrl, Alt or Win, or it could no longer be typed anywhere.
    /// </summary>
    public bool IsAllowed =>
        this == WinAlone
        || Key > 0
        && !IsModifierKey(Key)
        && ((Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Win)) != 0
            || (Key >= FirstFunctionKey && Key < FirstFunctionKey + FunctionKeys));

    public static bool IsModifierKey(int key) => key is (>= 0x10 and <= 0x12) or 0x5B or 0x5C or (>= 0xA0 and <= 0xA5);

    public static bool TryParse(string? text, out HotkeyChord chord)
    {
        chord = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        if (text.Trim().Equals(WinName, StringComparison.OrdinalIgnoreCase))
        {
            chord = WinAlone;
            return true;
        }

        var parts = text.Trim().Split(Separator);
        var modifiers = KeyModifiers.None;
        foreach (var part in parts.AsSpan(0, parts.Length - 1))
        {
            var found = Array.FindIndex(ModifierNames, entry => entry.Name.Equals(part, StringComparison.OrdinalIgnoreCase));
            if (found < 0)
            {
                return false;
            }

            modifiers |= ModifierNames[found].Modifier;
        }

        var name = parts[^1];
        var key = KeyNames.FirstOrDefault(entry => entry.Value.Equals(name, StringComparison.OrdinalIgnoreCase)).Key;
        if (key == 0
            && (!name.StartsWith(OtherPrefix, StringComparison.OrdinalIgnoreCase)
                || !int.TryParse(name.AsSpan(OtherPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out key)))
        {
            return false;
        }

        chord = new HotkeyChord(modifiers, key);
        return true;
    }

    public override string ToString()
    {
        if (this == WinAlone)
        {
            return WinName;
        }

        var modifiers = Modifiers;
        var key = KeyNames.TryGetValue(Key, out var name)
            ? name
            : OtherPrefix + Key.ToString(CultureInfo.InvariantCulture);
        return string.Join(
            Separator,
            ModifierNames.Where(entry => (modifiers & entry.Modifier) != 0).Select(entry => entry.Name).Append(key));
    }

    private static Dictionary<int, string> BuildKeyNames()
    {
        var names = new Dictionary<int, string>
        {
            [0x08] = "Backspace",
            [0x09] = "Tab",
            [0x0D] = "Enter",
            [0x13] = "Pause",
            [0x1B] = "Esc",
            [0x20] = "Space",
            [0x21] = "PageUp",
            [0x22] = "PageDown",
            [0x23] = "End",
            [0x24] = "Home",
            [0x25] = "Left",
            [0x26] = "Up",
            [0x27] = "Right",
            [0x28] = "Down",
            [0x2D] = "Insert",
            [0x2E] = "Delete",
        };
        for (var key = '0'; key <= '9'; key++)
        {
            names[key] = key.ToString();
        }

        for (var key = 'A'; key <= 'Z'; key++)
        {
            names[key] = key.ToString();
        }

        for (var index = 0; index < FunctionKeys; index++)
        {
            names[FirstFunctionKey + index] = "F" + (index + 1).ToString(CultureInfo.InvariantCulture);
        }

        return names;
    }
}
