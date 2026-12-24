using System.Numerics;
using CollectionTracker.Core.Collectibles;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;

namespace CollectionTracker.Ui.Native;

/// <summary>Spec R-1423: the number of a page after its name, small and grey, while a key is held.</summary>
internal sealed class IdNode : TextNode
{
    private const float Line = 16f;

    public IdNode()
    {
        FontSize = 11;
        TextFlags = TextFlags.None;
        TextColor = Labels.Grey;
        AlignmentType = AlignmentType.Left;
        IsVisible = false;
        Position = QuestInfoRowNode.Away;
    }

    /// <param name="name">Already written, with its place and its size.</param>
    public void Show(TextNode? name, string number, bool held)
    {
        IsVisible = held && number.Length > 0 && name is not null;
        if (!IsVisible)
        {
            Position = QuestInfoRowNode.Away; // R-870
            return;
        }

        String = number;
        var width = GetTextDrawSize(number, false).X;
        var after = InfoIds.After(name!.GetTextDrawSize(name.String.ToString(), false).X, width, name.Width);
        Size = new Vector2(width + 2f, after is null ? Line : name.Height);
        Position = name.Position + (after is { } at ? new Vector2(at, 1f) : new Vector2(MathF.Max(0f, name.Width - width - 2f), name.Height - Line + 4f));
    }
}
