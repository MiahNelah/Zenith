using System.Numerics;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;

namespace Zenith.Ui.Native;

/// <summary>Spec R-620 to R-627, R-750: a heading, or a label, its value and its state. A click on a line that leads somewhere goes there; the button is for the map.</summary>
internal sealed class QuestInfoRowNode : ListItemNode<QuestInfoRow>, IListItemNode
{
    /// <summary>What a line leaves free at its left and its right.</summary>
    public const float Margins = Before + 4f;

    /// <summary>R-870: outside what the list shows.</summary>
    public static readonly Vector2 Away = new(-3000f, 0f);

    private const float Before = 8f;
    private const float LabelWidth = 126f;
    private const float StateWidth = 90f;
    private const float QuantityWidth = 46f; // "10-66x"
    private const float Side = 22f;
    private const float BesideAt = 0.54f; // of the width
    private const float BesideLabelWidth = 120f; // R-854
    private const float CountWidth = 76f; // R-2060: "100 / 100"
    private const float BarHeight = 12f;
    private const float ShortestBar = 40f;

    private readonly CategoryTextNode title;
    private readonly HorizontalLineNode line;
    private readonly TextNode label;
    private readonly IconImageNode icon;
    private readonly GlyphNode glyph; // R-1354
    private readonly CardSymbolNode symbol; // R-1357
    private readonly TextNode quantity;
    private readonly TextNode value;
    private readonly TextNode state;
    private readonly TextNode besideLabel; // R-820
    private readonly IconImageNode besideIcon;
    private readonly TextNode besideValue;
    private readonly CircleButtonNode open;
    private readonly WishStarNode wish; // R-1463
    private readonly List<(IconImageNode Icon, TextNode Text)> cells = []; // R-843, created when needed
    private readonly List<(IconImageNode Icon, TextNode Text, ItemZoneNode Zone)> tags = []; // R-1170, created when needed
    private StyledBar? bar; // R-2060, created when needed
    private LootSlotsNode? slots; // R-1931, created when needed
    private ReminderNode? reminder; // R-2113, created when needed
    private (IconImageNode Icon, ItemZoneNode Zone)? emote; // R-2120, created when needed
    private QuestInfoRow? shown; // ItemData still holds the former line while the new one is set

    public QuestInfoRowNode()
    {
        title = new CategoryTextNode { IsVisible = false };
        title.AttachNode(this);
        line = new HorizontalLineNode { IsVisible = false };
        line.AttachNode(this);
        label = Add(AlignmentType.Left);
        label.TextColor = Inks.Grey;
        icon = new IconImageNode { FitTexture = true, IsVisible = false };
        icon.AttachNode(this);
        glyph = new GlyphNode { IsVisible = false };
        glyph.AttachNode(this);
        symbol = new CardSymbolNode { IsVisible = false };
        symbol.AttachNode(this);
        quantity = Add(AlignmentType.Right); // R-707
        value = Add(AlignmentType.Left);
        state = Add(AlignmentType.Right);
        besideLabel = Add(AlignmentType.Left);
        besideLabel.TextColor = Inks.Grey;
        besideIcon = new IconImageNode { FitTexture = true, IsVisible = false };
        besideIcon.AttachNode(this);
        besideValue = Add(AlignmentType.Left);
        ItemMenu.Attach(this, () => shown is { Name: { } name } row ? new MenuTarget(row.ItemId, name, Actions: row.ItemId == 0 ? [ItemAction.CopyName] : null) : null, null, () => shown is { } row && Leads(row) ? () => Follow(row) : null); // R-630, R-750
        SheetHover.Watch(this, () => shown is { IsHeader: false, Fold: null } row && (row.Quest != 0 || row.Inside is not null || (row.State is not null && row.ItemId == 0)) ? () => Follow(row) : null); // R-2442: else its item
        open = new CircleButtonNode
        {
            Icon = CircleButtonIcon.MagnifyingGlass, // R-750
            TextTooltip = L.T(Text.InfoMap),
            IsVisible = false,
            OnClick = () =>
            {
                if (shown is { IsHeader: true, Inside: not null } heading)
                {
                    Follow(heading); // R-1296
                }
                else if (shown is { Place: { } at })
                {
                    (ReferenceData as QuestInfoActions)?.ShowOnMap(at);
                }
            },
        };
        open.AttachNode(this);
        wish = new WishStarNode
        {
            IsVisible = false,
            OnToggle = on =>
            {
                if (shown is { } row)
                {
                    (ReferenceData as QuestInfoActions)?.Wish?.Invoke(row, on);
                }
            },
        };
        wish.AttachNode(this);
    }

    /// <summary>R-866.</summary>
    public Func<string, float>? Measure { get; init; }

    public static float ItemHeight => 26f;

    /// <summary>R-750.</summary>
    private static bool Leads(QuestInfoRow row) => row.Fold is not null || (!row.IsHeader && (row.State is not null || row.Quest != 0 || row.Inside is not null));

    private void Follow(QuestInfoRow row)
    {
        if (ReferenceData is not QuestInfoActions actions)
        {
            return;
        }

        if (row.Fold is { } section)
        {
            actions.Fold?.Invoke(section);
        }
        else if (row.Quest != 0)
        {
            actions.Go(row.Quest);
        }
        else if (row.Inside is { } page)
        {
            actions.Inside?.Invoke(page);
        }
        else if (row.State is { } followed)
        {
            actions.Open(followed.Link);
        }
    }

    protected override void SetNodeData(QuestInfoRow itemData)
    {
        var header = itemData.IsHeader;
        var parts = InfoParts.Of(itemData); // R-870
        value.TextColor = Colour(itemData);
        if (parts.Icon)
        {
            icon.IconId = itemData.Icon;
            NativeLists.Shape(icon, itemData.Icon); // R-1332
        }

        glyph.Show(itemData.Glyph);
        symbol.Show(itemData.Symbol);
        besideValue.TextColor = Colour(itemData.Beside); // R-864
        if (itemData.Beside is { Icon: not 0 } beside)
        {
            besideIcon.IconId = beside.Icon;
        }

        state.TextColor = itemData.Status switch
        {
            RowStatus.Owned => Inks.Green,
            RowStatus.Available => Inks.Yellow,
            RowStatus.Missing => Inks.Red,
            _ => Inks.Grey,
        };
        if (shown is { } former && (former.ItemId, former.ActionId) != (itemData.ItemId, itemData.ActionId) && (former.ItemId | former.ActionId) != 0)
        {
            HideTooltip(); // the line changed, maybe under the cursor
        }

        var leads = Leads(itemData);
        ItemTooltip = itemData.ItemId;
        ActionTooltip = itemData.ActionId;
        TextTooltip = itemData.Tooltip is { } hint ? hint : !leads || itemData.Fold is not null || (itemData.ItemId | itemData.ActionId) != 0 ? string.Empty
            : L.T(itemData.Quest != 0 ? Text.InfoSeeQuest : itemData.Inside is not null ? Text.InfoInside : Text.OpenInTab);
        shown = itemData;
        var toPage = header && itemData.Inside is not null; // R-1296: the magnifying glass is for the map
        open.Icon = toPage ? CircleButtonIcon.RightArrow : CircleButtonIcon.MagnifyingGlass;
        open.TextTooltip = L.T(toPage ? Text.InfoInside : Text.InfoMap);
        wish.SetValueSilent(itemData.Wish == WishState.On);
        wish.TextTooltip = itemData.Wish == WishState.None ? string.Empty : L.T(itemData.Wish == WishState.On ? Text.RemoveFromWishlist : Text.AddToWishlist);
        ShowCells(itemData.Cells ?? [], header ? Inks.Grey : Inks.White);
        ShowTags(itemData);
        if (itemData.Share is { } share)
        {
            if (bar is null)
            {
                bar = new StyledBar();
                bar.AttachNode(this);
            }

            bar.Sync();
            bar.Progress = share;
        }

        if (itemData.Slots is { } items)
        {
            if (slots is null)
            {
                slots = new LootSlotsNode();
                slots.AttachNode(this);
            }

            slots.Show(items, ReferenceData as QuestInfoActions);
        }

        if (itemData.Reminder is { } due)
        {
            if (reminder is null)
            {
                reminder = new ReminderNode();
                reminder.AttachNode(this);
            }

            reminder.Show(due);
        }

        if (itemData.Emote is { } asked)
        {
            if (emote is null)
            {
                var image = new IconImageNode { FitTexture = true };
                image.AttachNode(this);
                var zone = new ItemZoneNode();
                zone.AttachNode(this);
                emote = (image, zone);
            }

            emote.Value.Icon.IconId = asked.Icon;
            emote.Value.Zone.SetTooltip(0, L.F(Text.EmotePerform, asked.Name));
            emote.Value.Zone.Click = () => (ReferenceData as QuestInfoActions)?.Perform?.Invoke(asked.Id);
        }

        EnableSelection = false; // R-778: the list gives its lines another value
        EnableHighlight = leads; // R-750
        ShowClickableCursor = leads;
        IsHovered &= leads;
        IsSelected = itemData.Chosen; // R-1370
        Arrange();
        title.String = header ? itemData.Label : string.Empty;
        Write(label, parts.Label ? itemData.Label : null);
        Write(quantity, parts.Quantity ? itemData.Quantity : null);
        Write(value, parts.Value ? itemData.Value : null);
        Write(state, parts.State ? itemData.StatusText : null);
        Write(besideLabel, parts.Beside ? itemData.Beside?.Label : null);
        Write(besideValue, parts.Beside ? itemData.Beside?.Value : null);
        for (var i = 0; i < cells.Count; i++)
        {
            Put(cells[i].Text, itemData.Cells?.ElementAtOrDefault(i)?.Text ?? string.Empty); // already cut
        }

        if (parts.Value && (itemData.ItemId | itemData.ActionId) == 0 && itemData.Tooltip is null && Cut(value, itemData.Value) != itemData.Value)
        {
            TextTooltip = itemData.Value; // R-866
        }
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        Arrange();
    }

    /// <summary>R-843.</summary>
    private void ShowCells(IReadOnlyList<InfoCell> row, Vector4 colour)
    {
        while (cells.Count < row.Count)
        {
            var image = new IconImageNode { FitTexture = true, IsVisible = false };
            image.AttachNode(this);
            var text = Add(AlignmentType.Left);
            text.TextFlags = TextFlags.None; // R-883: already cut, the game would cut it again
            cells.Add((image, text));
        }

        for (var i = 0; i < cells.Count; i++)
        {
            var cell = i < row.Count ? row[i] : null;
            cells[i].Text.TextColor = i == 0 && shown?.Tint is not null ? Colour(shown) : colour; // R-1172
            if (cell is { Icon: not 0 })
            {
                cells[i].Icon.IconId = cell.Icon;
            }
        }
    }

    /// <summary>R-1170: each part of a price has its name and its page.</summary>
    private void ShowTags(QuestInfoRow row)
    {
        PriceTag[] all = [.. (row.Cells ?? []).SelectMany(c => c.Tags)];
        while (tags.Count < all.Length)
        {
            var image = new IconImageNode { FitTexture = true, IsVisible = false };
            image.AttachNode(this);
            var text = Add(AlignmentType.Left);
            text.TextFlags = TextFlags.None;
            text.TextColor = Inks.White;
            var zone = new ItemZoneNode { IsVisible = false };
            zone.AttachNode(this);
            tags.Add((image, text, zone));
        }

        for (var i = 0; i < tags.Count; i++)
        {
            var (image, text, zone) = tags[i];
            var tag = i < all.Length ? all[i] : null;
            Put(text, tag?.Count ?? string.Empty);
            zone.SetTooltip(0, tag?.Name ?? string.Empty);
            zone.Target = tag is { Item: not 0 } ? () => new MenuTarget(tag.Item, tag.Name) : null;
            zone.Click = tag is { Item: not 0 } ? () => (ReferenceData as QuestInfoActions)?.Inside?.Invoke(new InfoTarget(InfoKind.Item, tag.Item)) : null;
            if (tag is { Icon: not 0 })
            {
                image.IconId = tag.Icon;
            }
        }
    }

    private void ArrangeTags(IReadOnlyList<InfoCell> row, float side)
    {
        var placed = row.SelectMany(c => c.Tags.Select(t => (Tag: t, At: Before + c.Left + t.Left))).ToList();
        for (var i = 0; i < tags.Count; i++)
        {
            var (image, text, zone) = tags[i];
            if (i < placed.Count)
            {
                var (tag, at) = placed[i];
                image.Position = new Vector2(at, (Height - side) / 2f);
                image.Size = new Vector2(side, side);
                text.Position = new Vector2(at + Side + 6f, 0f);
                text.Size = new Vector2(Math.Max(1f, tag.Width - Side - 4f), Height);
                zone.Position = new Vector2(at, 0f);
                zone.Size = new Vector2(tag.Width, Height);
            }

            Keep(image, i < placed.Count && placed[i].Tag.Icon != 0);
            Keep(text, i < placed.Count);
            Keep(zone, i < placed.Count);
        }
    }

    private void ArrangeCells(IReadOnlyList<InfoCell> row, float side, float top)
    {
        for (var i = 0; i < Math.Min(row.Count, cells.Count); i++)
        {
            var (at, room) = (Before + row[i].Left, row[i].Room); // R-866
            if (row[i].Icon != 0)
            {
                cells[i].Icon.Position = new Vector2(at, (Height - side) / 2f);
                cells[i].Icon.Size = new Vector2(side, side);
                at += Side + 6f;
                room -= Side + 6f;
            }

            cells[i].Text.AlignmentType = row[i].Number ? AlignmentType.Right : AlignmentType.Left; // R-867
            cells[i].Text.Position = new Vector2(at, top);
            cells[i].Text.Size = new Vector2(Math.Max(1f, room + 2f), Height - top); // the game would cut a text as wide as its node
        }
    }

    private void Arrange()
    {
        var row = shown;
        var side = Math.Min(Side, Height); // R-810
        title.Position = new Vector2(2f, 0f);
        var top = row is { IsHeader: true, Cells: not null, Label.Length: > 0 } ? InfoHeights.Row : 0f; // R-851: the headings under the title
        line.Position = new Vector2(0f, (top > 0f ? top : Height) - 5f);
        line.Size = new Vector2(Math.Max(40f, Width - 8f), 4f);
        var x = Before;
        if (!string.IsNullOrEmpty(row?.Label)) // the unlocked contents have none
        {
            label.Position = new Vector2(x, 0f);
            label.Size = new Vector2(LabelWidth, Height);
            x += LabelWidth + 4f;
        }

        if (row is { Icon: not 0 } or { Glyph: not 0 } or { Symbol: not 0 })
        {
            icon.Position = new Vector2(x, (Height - side) / 2f);
            icon.Size = new Vector2(side, side);
            glyph.Position = icon.Position;
            glyph.Size = icon.Size;
            symbol.Position = icon.Position;
            symbol.Size = icon.Size;
            x += Side + 6f;
        }

        var right = Width - 4f;
        if (InfoParts.Of(row).Place)
        {
            open.Size = new Vector2(side, side);
            open.Position = new Vector2(right - side, ((top > 0f ? top : Height) - side) / 2f);
            right -= Side + 6f;
        }

        if (emote is { } performed)
        {
            if (row?.Emote is not null)
            {
                performed.Icon.Size = new Vector2(side, side);
                performed.Icon.Position = new Vector2(right - side, (Height - side) / 2f);
                (performed.Zone.Size, performed.Zone.Position) = (performed.Icon.Size, performed.Icon.Position);
                right -= Side + 6f;
            }

            Keep(performed.Icon, row?.Emote is not null);
            Keep(performed.Zone, row?.Emote is not null);
        }

        var starred = row is { Wish: not WishState.None };
        if (starred)
        {
            wish.Size = new Vector2(Side, Height);
            wish.Position = new Vector2(right - Side, 0f);
            right -= Side + 6f;
        }

        if (row?.Status is not (null or RowStatus.Unknown))
        {
            var stateEnd = row.Cells is [.., { End: true } last] ? Before + last.Left - 8f : right; // R-1134
            state.Size = new Vector2(StateWidth, Height);
            state.Position = new Vector2(stateEnd - StateWidth, 0f);
            right -= StateWidth + 4f;
        }

        if (row?.Quantity is not null)
        {
            quantity.Position = new Vector2(x, 0f);
            quantity.Size = new Vector2(QuantityWidth, Height);
            x += QuantityWidth + 8f;
        }

        if (row?.Beside is { } second)
        {
            var at = MathF.Floor(Width * BesideAt);
            right = at - 8f;
            if (second.Label.Length > 0)
            {
                besideLabel.Position = new Vector2(at, 0f);
                besideLabel.Size = new Vector2(BesideLabelWidth, Height);
                at += BesideLabelWidth + 4f;
            }

            if (second.Icon != 0)
            {
                besideIcon.Position = new Vector2(at, (Height - side) / 2f);
                besideIcon.Size = new Vector2(side, side);
                at += Side + 6f;
            }

            besideValue.Position = new Vector2(at, 0f);
            besideValue.Size = new Vector2(Math.Max(40f, Width - 4f - at), Height);
        }

        ArrangeCells(row?.Cells ?? [], side, top);
        ArrangeTags(row?.Cells ?? [], side);
        value.Position = new Vector2(x, 0f);
        var parts = InfoParts.Of(row);
        var room = right - x - CountWidth;
        var barred = parts.Value && row?.Share is not null && room >= ShortestBar;
        value.Size = new Vector2(barred ? CountWidth : Math.Max(40f, right - x), Height);
        if (bar is not null)
        {
            Keep(bar, barred);
            if (barred)
            {
                bar.Position = new Vector2(x + CountWidth, MathF.Floor((Height - BarHeight) / 2f));
                bar.Size = new Vector2(room, BarHeight);
            }
        }

        if (slots is not null)
        {
            slots.Position = Vector2.Zero;
            slots.Size = new Vector2(Width, Height);
            Keep(slots, row?.Slots is not null);
        }

        if (reminder is not null)
        {
            reminder.Position = Vector2.Zero;
            reminder.Size = new Vector2(Width, Height);
            Keep(reminder, row?.Reminder is not null);
        }

        Keep(title, parts.Title);
        Keep(line, parts.Title);
        Keep(label, parts.Label);
        Keep(icon, parts.Icon);
        Keep(glyph, row is { Glyph: not 0, IsHeader: false, Cells: null });
        Keep(symbol, row is { Symbol: not 0, IsHeader: false, Cells: null });
        Keep(quantity, parts.Quantity);
        Keep(value, parts.Value);
        Keep(state, parts.State); // R-771
        Keep(besideLabel, parts.Beside); // R-820
        Keep(besideValue, parts.Beside);
        Keep(besideIcon, parts.BesideIcon);
        Keep(open, parts.Place);
        Keep(wish, starred);
        for (var i = 0; i < cells.Count; i++)
        {
            Keep(cells[i].Text, i < (row?.Cells?.Count ?? 0));
            Keep(cells[i].Icon, row?.Cells?.ElementAtOrDefault(i) is { Icon: not 0 });
        }
    }

    /// <summary>R-870: the game may ignore that a node is to be hidden, hence also out of sight.</summary>
    private static void Keep(NodeBase node, bool wanted)
    {
        node.IsVisible = wanted;
        if (!wanted)
        {
            node.Position = Away;
        }
    }

    private static Vector4 Colour(QuestInfoRow? row) => row switch { { Tint: { } state } => Inks.OfState(state), { Met: true } => Inks.Green, { Met: false } => Inks.Red, { Near: true } => Inks.Yellow, _ => Inks.White };

    /// <summary>R-866: cut to the room of its node, which has its size.</summary>
    private void Write(TextNode node, string? text) => Put(node, Cut(node, text ?? string.Empty));

    private string Cut(TextNode node, string text) => Measure is null ? text : InfoTable.Shorten(text, node.Width, Measure);

    /// <summary>R-863: the game cuts a text when it gets another one, hence the empty one first.</summary>
    private static void Put(TextNode node, string text)
    {
        node.String = string.Empty;
        node.String = text;
    }

    private TextNode Add(AlignmentType alignment)
    {
        var node = new TextNode { TextFlags = TextFlags.Ellipsis, AlignmentType = alignment };
        node.AttachNode(this);
        return node;
    }
}
