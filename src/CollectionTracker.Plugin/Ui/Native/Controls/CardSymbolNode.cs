using System.Numerics;
using KamiToolKit.UI.Nodes.Simplified;

namespace CollectionTracker.Ui.Native;

/// <summary>Spec R-1357: the type of a card as the game draws it, in the place of an icon.</summary>
internal sealed class CardSymbolNode : SimpleImageNode
{
    private const float Top = 128f; // in the texture
    private const float Part = 22f;

    private uint current;

    public CardSymbolNode()
    {
        TexturePath = "ui/uld/CardTripleTriad.tex";
        TextureSize = new Vector2(Part, Part);
        Size = new Vector2(Part, Part);
        WrapMode = KamiToolKit.Core.Enums.WrapMode.Stretch;
        Position = QuestInfoRowNode.Away;
    }

    /// <param name="symbol">Its place, 0 for none.</param>
    public void Show(uint symbol)
    {
        if (symbol != 0 && symbol != current)
        {
            current = symbol;
            TextureCoordinates = new Vector2(symbol, Top);
        }
    }
}
