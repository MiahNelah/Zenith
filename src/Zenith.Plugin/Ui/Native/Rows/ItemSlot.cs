using System.Numerics;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Simplified;
using Zenith.Core.Collectibles;
using Zenith.Core.Overview;

namespace Zenith.Ui.Native;

/// <summary>R-1725: the icon of an item in a card or a line: a golden frame while it is missing, a green one and a dimmed picture once obtained, all red when it was missed (R-1822), a grey one when it is not followed.</summary>
internal sealed class ItemSlot
{
    public const float Side = 32f;
    public const float Pitch = 37f;

    private const float Border = 2f;
    private const float Obtained = 0.35f;

    private static readonly Vector3 Reddish = new(1f, 0.45f, 0.42f);

    private readonly ColorImageNode around = new() { Position = QuestInfoRowNode.Away };
    private readonly IconImageNode image = new() { FitTexture = true, Position = QuestInfoRowNode.Away };
    private readonly ItemZoneNode zone = new() { Position = QuestInfoRowNode.Away };

    /// <summary>With the line: a list looks for what can be clicked when it gets its rows (R-594).</summary>
    public ItemSlot(NodeBase parent)
    {
        around.AttachNode(parent);
        image.AttachNode(parent);
        zone.AttachNode(parent);
        around.Size = new Vector2(Side + (2f * Border), Side + (2f * Border));
        image.Size = zone.Size = new Vector2(Side, Side);
    }

    /// <param name="item">Null for nothing: the slot goes away.</param>
    /// <param name="open">Opens its page.</param>
    public void Show(LootItem? item, Vector2 at, Action<InfoTarget>? open) => Show(item, at, open is null ? null : one => open(one.Page));

    /// <param name="open">What a click does.</param>
    public void Show(LootItem? item, Vector2 at, Action<LootItem>? open)
    {
        var status = item?.State?.Status;
        around.DisplayedColor = status switch
        {
            RowStatus.Owned => Labels.Green with { W = 0.7f },
            RowStatus.Missing when item!.Missed => Labels.Red,
            RowStatus.Missing or RowStatus.Available => CardColours.Gold,
            _ => new Vector4(0.35f, 0.35f, 0.40f, 0.6f),
        };
        if (item is not null)
        {
            image.IconId = item.Icon;
            image.MultiplyColor = item.Missed ? Reddish : Vector3.One;
            image.Alpha = status == RowStatus.Owned ? Obtained : 1f;
        }

        var thing = item is { Kind: InfoKind.Item or InfoKind.Outfit };
        zone.SetTooltip(thing ? item!.Id : 0, item?.Hint ?? string.Empty);
        zone.Target = !thing ? null : () => new MenuTarget(item!.Id, item.Name);
        zone.Click = item is null ? null : () => open?.Invoke(item);
        var place = item is null ? QuestInfoRowNode.Away : at;
        around.Position = item is null ? place : place - new Vector2(Border, Border);
        image.Position = place;
        zone.Position = place;
    }
}
