using System.Numerics;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Outfits;
using Zenith.Core.Overview;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using KamiToolKit.UI.Nodes.Simplified;

namespace Zenith.Ui.Native;

/// <summary>
/// Columns of a list of collectibles (R-279, R-301, R-333), what the wish box does (R-280), the "open" button of
/// the wishlist (R-307, null for none), the lines with a large image and how to show it (R-356), the fashion
/// accessory a line can equip (R-337, 0 for none) and the action whose tooltip a line shows (R-355, 0 for none).
/// </summary>
internal sealed record RowLayout(
    bool Number, bool Points, bool Restoration, bool Section, Action<ItemRow, bool> ToggleWish, bool Icon = true, Action<ItemRow>? Open = null)
{
    /// <summary>R-873: room for the wish star.</summary>
    public bool Wish { get; init; } = true;

    /// <summary>R-350: measured from the shown numbers.</summary>
    public float NumberWidth { get; init; } = 28f;

    /// <summary>R-356, R-364: the large image of a line, 0 for none.</summary>
    public Func<ItemRow, uint>? PreviewIcon { get; init; }

    /// <summary>R-356: opens the preview window (image, name).</summary>
    public Action<uint, string>? ShowPreview { get; init; }

    /// <summary>R-363: updates the preview window when it is open (image, name).</summary>
    public Action<uint, string>? HoverPreview { get; init; }

    /// <summary>R-360: the menu actions of the line's kind.</summary>
    public Func<ItemRow, IReadOnlyList<ItemAction>>? KindActions { get; init; }

    /// <summary>R-565, R-680: a click shows the chain of a quest or the loot of a duty, null for the other lines.</summary>
    public Func<ItemRow, Action?>? Chain { get; init; }

    /// <summary>R-612: shows the quest that opens a duty, null for the other lines.</summary>
    public Func<ItemRow, Action?>? UnlockQuest { get; init; }

    /// <summary>R-612: the name of <see cref="UnlockQuest"/>, also run by the end button when <see cref="Open"/> does not use it; null when the list has no such quest.</summary>
    public Func<ItemRow, Text?>? QuestLabel { get; init; }

    public Func<ItemRow, uint>? Ornament { get; init; }

    public Func<ItemRow, uint>? Action { get; init; }

    /// <summary>R-1172: the name tells the state, without its column.</summary>
    public bool Coloured { get; init; }

    /// <summary>R-405: the state column, absent from the recommendations.</summary>
    public bool Status { get; init; } = true;

    /// <summary>R-568, R-670: a click on an expandable line.</summary>
    public Action<ItemRow>? Toggle { get; init; }

    /// <summary>R-1000: whether the hours of a line are now, null without hours.</summary>
    public Func<ItemRow, HoursState>? OpenNow { get; init; }

    /// <summary>R-900: the tab's own columns.</summary>
    public IReadOnlyList<ListColumn> Cells { get; init; } = [];

    public Text NameHeading { get; init; } = Text.ColumnName;

    public Text SectionHeading { get; init; } = Text.FacetType;

    /// <summary>R-1379: hidden until asked for.</summary>
    public bool SectionHidden { get; init; }

    public ListColumn SectionColumn => new(ListColumnKind.Section, SectionHeading, 110f, 0.5f) { Optional = SectionHidden };

    /// <summary>R-902: where everything is on a line of this width.</summary>
    public IReadOnlyList<PlacedColumn> Columns(float width) => ListColumns.Place(Wanted, TextStart, width - EndRoom);

    private float EndRoom => QuestLabel is null ? 0f : ItemRowNode.OpenRoom;

    /// <summary>The columns shown, from left to right.</summary>
    public IReadOnlyList<ListColumn> Wanted => [.. All()];

    /// <summary>R-1355: hidden at first, as it only tells of the copies held for a roll still missing.</summary>
    public static ListColumn FadedCopy { get; } = new(ListColumnKind.Restoration, Text.ColumnFadedCopy, 110f) { Optional = true };

    private IEnumerable<ListColumn> All()
    {
        if (Number)
        {
            yield return new ListColumn(ListColumnKind.Number, Text.ColumnNumber, NumberWidth, Right: true); // R-333, R-350
        }

        yield return new ListColumn(ListColumnKind.Name, NameHeading, 190f, 3f);
        if (Section)
        {
            yield return SectionColumn; // R-331: after the name
        }

        if (Points)
        {
            yield return new ListColumn(ListColumnKind.Points, Text.ColumnPoints, 46f, Right: true);
        }

        if (Status)
        {
            yield return new ListColumn(ListColumnKind.Status, Text.ColumnStatus, 80f);
        }

        if (Restoration)
        {
            yield return FadedCopy;
        }

        foreach (var cell in Cells)
        {
            yield return cell;
        }
    }

    /// <summary>R-301, R-873: after the star and the icon; the room stays when a line has no icon (R-331).</summary>
    public float TextStart => IconStart + (Icon ? ItemRowNode.IconRoom : 0f);

    public float IconStart => Wish ? ItemRowNode.WishRoom : 4f;
}
