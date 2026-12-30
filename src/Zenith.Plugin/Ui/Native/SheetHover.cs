using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Primitives;

namespace Zenith.Ui.Native;

/// <summary>Spec R-2442: the line or the card of Zenith under the mouse, and the sheet it opens. Game's thread only.</summary>
internal static class SheetHover
{
    private static (NodeBase Node, Func<Action?> Sheet)? under;

    /// <param name="sheet">What opens the sheet of what the node shows now, null for none.</param>
    public static void Watch(NodeBase node, Func<Action?> sheet)
    {
        node.AddEvent(AtkEventType.MouseOver, () => under = (node, sheet));
        node.AddEvent(AtkEventType.MouseOut, () =>
        {
            if (ReferenceEquals(under?.Node, node))
            {
                under = null;
            }
        });
    }

    public static Action? Now => under?.Sheet();

    /// <summary>A window of Zenith closes: its nodes no longer tell that the mouse leaves them.</summary>
    public static void Forget() => under = null;
}
