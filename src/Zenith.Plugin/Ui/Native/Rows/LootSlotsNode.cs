using System.Numerics;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.UI.Nodes;
using Zenith.Core.Collectibles;

namespace Zenith.Ui.Native;

/// <summary>Spec R-1931: a line of icons, a star on what is wished.</summary>
internal sealed class LootSlotsNode : ResNode
{
    public const int Icons = 9;
    private const float Start = 4f;
    private const float StarSide = 16f;

    private readonly List<ItemSlot> slots = [];
    private readonly List<TextNode> stars = [];

    public LootSlotsNode()
    {
        for (var i = 0; i < Icons; i++) // all from the start (R-594)
        {
            slots.Add(new ItemSlot(this));
        }

        for (var i = 0; i < Icons; i++)
        {
            var star = new TextNode
            {
                String = "★", FontSize = 14, TextColor = Labels.Yellow, TextOutlineColor = new Vector4(0f, 0f, 0f, 1f), TextFlags = TextFlags.Edge, AlignmentType = AlignmentType.Center,
                Position = SlotAt(i) + new Vector2(ItemSlot.Side - StarSide + 2f, -2f), Size = new Vector2(StarSide, StarSide), IsVisible = false,
            };
            star.AttachNode(this);
            stars.Add(star);
        }
    }

    private static Vector2 SlotAt(int index) => new(Start + (index * ItemSlot.Pitch), 3f);

    public void Show(IReadOnlyList<LootItem> items, QuestInfoActions? actions)
    {
        for (var i = 0; i < Icons; i++)
        {
            var item = items.ElementAtOrDefault(i);
            slots[i].Show(item, SlotAt(i), actions?.Inside);
            stars[i].IsVisible = item is not null && actions?.IsWished?.Invoke(item) == true;
        }
    }
}
