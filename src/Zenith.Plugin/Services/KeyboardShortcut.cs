using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Plugin.Services;
using Zenith.Core.Overview;
using Zenith.Game;

namespace Zenith.Services;

/// <summary>Spec F229: the shortcut that opens the window. It only reads the keyboard: the game receives the keys too.</summary>
internal sealed class KeyboardShortcut : IDisposable
{
    private readonly IFramework framework;
    private readonly IKeyState keys;
    private readonly Configuration config;
    private readonly Action save;
    private readonly Func<bool> busy;
    private readonly Action open;
    private readonly IReadOnlyDictionary<string, string> actions;
    private readonly IReadOnlyList<VirtualKey> all;
    private readonly ShortcutWatch watch = new();

    /// <param name="busy">Nothing is to be opened now.</param>
    /// <param name="actions">What the game calls each of its own shortcuts.</param>
    public KeyboardShortcut(IFramework framework, IKeyState keys, Configuration config, Action save, Func<bool> busy, Action open, IReadOnlyDictionary<string, string> actions)
    {
        (this.framework, this.keys, this.config, this.save, this.busy, this.open, this.actions) = (framework, keys, config, save, busy, open, actions);
        all = [.. keys.GetValidVirtualKeys()];
        framework.Update += OnUpdate;
    }

    public KeyCombo? Combo
    {
        get => config.Shortcut;
        set
        {
            config.Shortcut = value;
            save();
        }
    }

    public string Name => Shortcuts.Name(Combo, key => ((VirtualKey)key).GetFancyName());

    /// <summary>R-2180: what the player is pressing, to choose it.</summary>
    public (KeyAnswer Answer, KeyCombo? Combo) Read()
        => Shortcuts.Read(all.Where(k => keys[k]).Select(k => (int)k), keys[VirtualKey.CONTROL], keys[VirtualKey.SHIFT], keys[VirtualKey.MENU]);

    /// <summary>R-2182: what the game does with the same keys.</summary>
    public IReadOnlyList<string> UsedBy()
        => Combo is { } combo && keys.TryGetSeVirtualKey((VirtualKey)combo.Key, out var key)
            ? [.. GameStateReader.ReadShortcuts().Where(s => s.Key == (int)key && (s.Shift, s.Ctrl, s.Alt) == (combo.Shift, combo.Ctrl, combo.Alt)).Select(s => actions.GetValueOrDefault(s.Label)).OfType<string>().Distinct()]
            : [];

    public void Dispose() => framework.Update -= OnUpdate;

    private void OnUpdate(IFramework updated)
    {
        var combo = Combo;
        var down = combo is not null && keys.IsVirtualKeyValid(combo.Key) && keys[combo.Key]
            && (keys[VirtualKey.CONTROL], keys[VirtualKey.SHIFT], keys[VirtualKey.MENU]) == (combo.Ctrl, combo.Shift, combo.Alt);
        if (watch.Pressed(combo, down, down && (busy() || GameStateReader.IsWriting() || ImGui.GetIO().WantTextInput)))
        {
            open();
        }
    }
}
