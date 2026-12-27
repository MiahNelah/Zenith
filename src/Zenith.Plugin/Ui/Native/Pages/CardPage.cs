using System.Numerics;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using Zenith.Core.Localization;

namespace Zenith.Ui.Native;

/// <summary>R-1727: the cards of a tab that also has a list.</summary>
internal abstract class CardPage : NativePage
{
    private const float Longest = 0.1f; // s: after a pause of the game, the movement goes on from where it was

    private long last;

    /// <summary>R-1724: back to all the cards.</summary>
    public abstract void Home();

    /// <summary>R-1726: shows a line of the tab; false when no card has it.</summary>
    public abstract bool Reveal(uint id);

    protected override void OnHidden() => last = 0;

    /// <summary>The seconds since the last update.</summary>
    protected float Elapsed()
    {
        var time = Environment.TickCount64;
        var seconds = last == 0 ? 0f : Math.Min(Longest, (time - last) / 1000f);
        last = time;
        return seconds;
    }

    protected static CircleButtonNode Button(ResNode root, CircleButtonIcon icon, Text tooltip, Action click)
    {
        var button = new CircleButtonNode { Size = new Vector2(Bar, Bar), Icon = icon, TextTooltip = L.T(tooltip), OnClick = click };
        button.AttachNode(root);
        return button;
    }
}
