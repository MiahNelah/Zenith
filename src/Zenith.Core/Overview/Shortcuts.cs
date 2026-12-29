namespace Zenith.Core.Overview;

/// <summary>R-2180: keys pressed together.</summary>
/// <param name="Key">The number Windows gives to the key.</param>
public sealed record KeyCombo(int Key, bool Ctrl = false, bool Shift = false, bool Alt = false);

public enum KeyAnswer
{
    /// <summary>No key yet, or only Ctrl, Shift or Alt.</summary>
    None,
    Chosen,
    Removed,
    Cancelled,
}

/// <summary>Spec F229: the shortcut that opens the window, chosen as in the game: click, then press the keys.</summary>
public static class Shortcuts
{
    private const int Backspace = 8;
    private const int Tab = 9;
    private const int Enter = 13;
    private const int Escape = 27;
    private const int Delete = 46;

    /// <summary>The key itself: neither a button of the mouse, nor Ctrl, Shift, Alt or Windows, nor what a text field uses.</summary>
    public static bool IsKey(int key) => key is > 6 and < 255 and not (Backspace or Tab or Enter or Escape or Delete or (>= 16 and <= 18) or 91 or 92 or (>= 160 and <= 165));

    /// <summary>What the player answers with the keys that are down.</summary>
    public static (KeyAnswer Answer, KeyCombo? Combo) Read(IEnumerable<int> down, bool ctrl, bool shift, bool alt)
    {
        foreach (var key in down)
        {
            if (key == Escape)
            {
                return (KeyAnswer.Cancelled, null);
            }

            if (key is Delete or Backspace)
            {
                return (KeyAnswer.Removed, null);
            }

            if (IsKey(key))
            {
                return (KeyAnswer.Chosen, new KeyCombo(key, ctrl, shift, alt));
            }
        }

        return (KeyAnswer.None, null);
    }

    public static string Name(KeyCombo? combo, Func<int, string> nameOf)
        => combo is null ? string.Empty : $"{(combo.Ctrl ? "Ctrl + " : string.Empty)}{(combo.Alt ? "Alt + " : string.Empty)}{(combo.Shift ? "Shift + " : string.Empty)}{nameOf(combo.Key)}";
}

/// <summary>R-2181: tells once each time the shortcut is pressed.</summary>
public sealed class ShortcutWatch
{
    private KeyCombo? watched;
    private bool held;

    /// <param name="down">Exactly these keys are down.</param>
    /// <param name="busy">The player is writing, or there is nothing to open.</param>
    public bool Pressed(KeyCombo? combo, bool down, bool busy)
    {
        var before = held || combo != watched; // the keys that have just been chosen are still down
        (watched, held) = (combo, down);
        return combo is not null && down && !before && !busy;
    }
}
