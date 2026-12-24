using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;

namespace CollectionTracker.Ui.Native;

/// <summary>Spec R-1354: a symbol of the game's font, in the place of an icon.</summary>
internal sealed class GlyphNode : TextNode
{
    private uint current;

    public GlyphNode()
    {
        AlignmentType = FFXIVClientStructs.FFXIV.Component.GUI.AlignmentType.Center;
        FontSize = 16;
        Position = QuestInfoRowNode.Away;
    }

    public void Show(uint glyph)
    {
        if (glyph != 0 && glyph != current)
        {
            current = glyph;
            String = new Lumina.Text.SeStringBuilder().AppendIcon(glyph).ToReadOnlySeString();
        }
    }
}
