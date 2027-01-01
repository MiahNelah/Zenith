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
/// Spec R-273, R-279, R-280, R-331: one collectible line (wish box, icon, [number], name, [section], [points], state,
/// [faded copy], sources), recycled by the virtual list (R-275). The optional columns come from the list's <see cref="RowLayout"/>.
/// </summary>
internal sealed class ItemRowNode : ListItemNode<ItemRow>, IListItemNode
{
    public const float WishRoom = 30f;
    public const float IconRoom = 30f;
    public const float OpenRoom = OpenWidth + 8f;
    private const float OpenWidth = 24f;
    private const float AnswerPart = 24f; // in the texture
    private const float AnswerSide = 20f;
    private const float PictureGap = 4f;
    private const float DepthStep = 20f; // R-2509

    private readonly WishStarNode wish;
    private readonly IconImageNode icon;
    private readonly TextNode number;
    private readonly TextNode section;
    private readonly TextNode name;
    private readonly TextNode points;
    private readonly TextNode status;
    private readonly TextNode restoration;
    private readonly List<(TextNode Node, int Cell)> cells = []; // R-900, created when needed
    private readonly List<(SimpleImageNode Node, int Cell, Vector2 At)> answers = []; // R-915, created when needed
    private readonly List<(IconImageNode Icon, GlyphNode Glyph, CardSymbolNode Symbol, ItemZoneNode Zone, ListColumn? Column, float X, float Width)> pictures = []; // R-1352, created when needed
    private readonly CircleButtonNode open;
    private readonly CategoryTextNode category;
    private Vector4? nameColor; // R-1172: the usual one
    private Vector4? headerColor; // R-584: the game's own
    private readonly HorizontalLineNode categoryLine;
    private RowLayout? laidOut;
    private bool headerShown;
    private int depth; // R-2509

    private readonly TextNode marker;
    private readonly List<StepDotNode> dots = []; // R-536, created when needed
    private int dotsShown;
    private float? stepsX; // null without their column

    public ItemRowNode()
    {
        wish = new WishStarNode { OnToggle = OnWish };
        wish.AttachNode(this);
        marker = new TextNode // R-412: in the wish box's place, which recommendations do not have
        {
            String = Dalamud.Game.Text.SeIconCharExtensions.ToIconString(Dalamud.Game.Text.SeIconChar.Buff),
            AlignmentType = AlignmentType.Center,
            FontSize = 16,
            TextColor = Inks.Green,
            TextTooltip = L.T(Text.AdviceAdvances),
            IsVisible = false,
        };
        marker.AttachNode(this);
        icon = new IconImageNode { FitTexture = true };
        icon.AttachNode(this);
        number = AddText(Inks.Grey);
        number.AlignmentType = AlignmentType.Right; // R-350: the stars touch the name
        section = AddText(Inks.Grey); // R-916
        name = AddText(null);
        points = AddText(null);
        points.AlignmentType = AlignmentType.Right;
        status = AddText(null);
        restoration = AddText(null);
        open = new CircleButtonNode
        {
            Icon = CircleButtonIcon.RightArrow,
            TextTooltip = L.T(Text.OpenInTab),
            OnClick = () =>
            {
                if (ItemData is { } row)
                {
                    Layout?.UnlockQuest?.Invoke(row)?.Invoke(); // R-612, R-750
                }
            },
        };
        open.AttachNode(this);
        category = new CategoryTextNode { IsVisible = false }; // R-386: the game's category style
        category.AttachNode(this);
        categoryLine = new HorizontalLineNode { IsVisible = false };
        categoryLine.AttachNode(this);
        // R-345: the whole line carries the tooltip, the item menu and the hover; R-356: a click previews a frame.
        ItemMenu.Attach(
            this,
            RowTarget,
            () => ItemData is { IsHeader: false, Masked: false } row && Layout?.Open is { } go ? () => go(row) : null,
            () => ItemData is { } row ? ClickOf(row) : null);
        SheetHover.Watch(this, SheetOfRow);
        AddEvent(AtkEventType.MouseOver, () =>
        {
            if (ItemData is { IsHeader: false } row && Layout is { HoverPreview: { } hover } && IconOf(row) is var image and not 0)
            {
                hover(image, row.Name); // R-363
            }
        });
    }

    /// <summary>R-2442: the page of the line, even when a click unfolds it.</summary>
    private Action? SheetOfRow()
        => ItemData is not { IsHeader: false, Masked: false } row ? null : Layout?.Open is { } go ? () => go(row) : Layout?.Chain?.Invoke(row);

    private MenuTarget? RowTarget()
        => ItemData is { IsHeader: false, Masked: false } row
            ? new MenuTarget(row.ItemId, row.Name, Layout?.Ornament?.Invoke(row) ?? 0, PreviewOf(row), Layout?.KindActions?.Invoke(row), row.Id, Layout?.Chain?.Invoke(row), Layout?.UnlockQuest?.Invoke(row), Layout?.QuestLabel?.Invoke(row) ?? Text.MenuUnlockQuest)
            : null;

    /// <summary>What a click on the line does, null for nothing.</summary>
    private Action? ClickOf(ItemRow row)
        => row.Masked ? null // R-933
            : row.Expandable && Layout?.Toggle is { } toggle ? () => toggle(row) // R-568, R-670
            : row.IsHeader ? null
            : Layout?.Open is { } go ? () => go(row) // R-307, R-750
            : Layout?.Chain?.Invoke(row) ?? PreviewOf(row); // R-1312

    private uint IconOf(ItemRow row) => row.Masked ? 0 : Layout?.PreviewIcon?.Invoke(row) ?? 0;

    private Action? PreviewOf(ItemRow row)
        => Layout is { ShowPreview: { } show } && IconOf(row) is var image and not 0 ? () => show(image, row.Name) : null;

    public static float ItemHeight => 28f;

    private RowLayout? Layout => ReferenceData as RowLayout;

    protected override void SetNodeData(ItemRow itemData)
    {
        if (!ReferenceEquals(laidOut, Layout) || headerShown != itemData.IsHeader || depth != itemData.Depth)
        {
            depth = itemData.Depth;
            headerShown = itemData.IsHeader;
            Arrange();
        }

        var leads = ClickOf(itemData) is not null;
        EnableSelection = false; // R-778: the list gives its lines another value
        EnableHighlight = leads || (!itemData.IsHeader && !itemData.Masked && Layout?.QuestLabel?.Invoke(itemData) != Text.InfoMap); // R-568, R-778
        ShowClickableCursor = leads; // R-750
        IsHovered &= EnableHighlight;
        ShowDots(itemData.IsHeader || stepsX is null ? [] : itemData.Steps); // R-921
        ShowAnswers(itemData);
        ShowPictures(itemData);
        if (itemData.IsHeader)
        {
            category.String = itemData.Name; // R-306, R-386
            foreach (var text in (TextNode[])[number, name, section, points, status, restoration, .. cells.Select(c => c.Node)])
            {
                text.String = string.Empty; // the game may ignore that it is hidden while the line itself is (R-870)
            }

            headerColor ??= category.TextColor;
            category.TextColor = itemData.Status switch // R-584
            {
                RowStatus.Owned => Inks.Green,
                RowStatus.Available => Inks.Yellow,
                RowStatus.Missing => Inks.Red,
                _ => headerColor.Value,
            };
            ItemTooltip = 0;
            ActionTooltip = 0;
            TextTooltip = string.Empty;
            return;
        }

        if (Layout is { QuestLabel: { } labelOf })
        {
            var quest = !itemData.Masked && labelOf(itemData) is { } to && (Layout.Open is null || to == Text.InfoMap) ? to : (Text?)null; // R-750
            open.IsVisible = quest is not null; // R-612
            if (quest is { } text)
            {
                open.TextTooltip = L.T(text); // R-613
                open.Icon = text == Text.InfoMap ? CircleButtonIcon.MagnifyingGlass : CircleButtonIcon.RightArrow; // R-750
            }
        }

        wish.IsVisible = Layout?.Wish != false && itemData.Wish != WishState.None; // R-873
        marker.IsVisible = itemData.Advances; // R-412
        wish.SetValueSilent(itemData.Wish == WishState.On);
        wish.TextTooltip = itemData.Wish == WishState.None ? string.Empty : L.T(itemData.Wish == WishState.On ? Text.RemoveFromWishlist : Text.AddToWishlist);
        var frame = Layout?.PreviewIcon is not null && IconOf(itemData) == itemData.Icon;
        icon.IsVisible = Layout?.Icon != false && itemData.Icon != 0 && !frame; // R-301, R-331: no broken icon; a frame image is not an icon
        icon.IconId = itemData.Icon;
        NativeLists.Shape(icon, itemData.Icon); // R-1332
        number.String = Layout?.Number == true ? DisplayRows.NumberText(itemData) : string.Empty; // R-350
        section.String = Layout?.Section == true ? itemData.SectionLabel ?? string.Empty : string.Empty;
        name.String = itemData.Name;
        nameColor ??= name.TextColor;
        TintName(itemData);
        points.String = Layout?.Points == true ? itemData.Points ?? string.Empty : string.Empty;
        (status.String, status.TextColor) = itemData.Status switch
        {
            RowStatus.Owned => (itemData.StatusText ?? L.T(Text.Owned), Inks.Green), // R-477
            RowStatus.Missing => (itemData.StatusText ?? L.T(Text.Missing), Inks.Red),
            RowStatus.Available => (itemData.StatusText ?? L.T(Text.StatusUnlocked), Inks.Yellow),
            _ => (itemData.StatusText ?? "?", Inks.Grey), // R-652
        };
        (restoration.String, restoration.TextColor) = (Layout?.Restoration == true ? itemData.Restoration : RestorationState.None) switch
        {
            RestorationState.None => (string.Empty, Inks.White),
            var state => (Labels.Of(state), state == RestorationState.Complete ? Inks.Green : Inks.Yellow),
        };
        foreach (var (node, cell) in cells)
        {
            node.String = cell < 0 ? string.Empty : itemData.Cells.ElementAtOrDefault(cell) ?? string.Empty; // R-900
        }

        TintHours();

        var action = itemData.Masked ? 0 : Layout?.Action?.Invoke(itemData) ?? 0;
        ActionTooltip = action; // R-355: a spell
        ItemTooltip = action == 0 ? itemData.ItemId : 0; // R-345: else the item, else the line's text
        var said = Layout?.Coloured == true && !itemData.Masked ? status.String.ToString() : null; // R-1210: above the tooltip of the game
        TextTooltip = action == 0 && itemData.ItemId == 0 ? QuestTints.Hint(itemData.Tooltip, said) : said ?? string.Empty;
        if (Layout?.Status == false)
        {
            status.String = string.Empty; // R-433: never left shown by an earlier layout
        }
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        Arrange();
    }

    private void TintName(ItemRow row)
        => name.TextColor = row is { Holds: { } held, Masked: false } ? Inks.OfState(held) // R-1364, R-1430
            : Layout?.Coloured == true && !row.Masked && row.Status != RowStatus.Unknown ? Inks.OfState(row.Status) // R-1172
            : nameColor ?? Inks.White;

    /// <summary>R-1000: also called when the time changes; every cell, as a text may have been that column before.</summary>
    public void TintHours()
    {
        var hours = Layout?.OpenNow is null ? -1 : Layout.Cells.FirstOrDefault(c => c.Heading == Text.ColumnHours)?.Cell ?? -1;
        var now = hours >= 0 && ItemData is { IsHeader: false, Masked: false } row ? Layout!.OpenNow!(row) : HoursState.Closed;
        foreach (var (node, cell) in cells)
        {
            node.TextColor = cell != hours ? Inks.Grey : now switch { HoursState.Open => Inks.Green, HoursState.Soon => Inks.Yellow, _ => Inks.Grey };
        }
    }

    /// <summary>R-536: one dot per stage, in their column.</summary>
    private void ShowDots(IReadOnlyList<bool> steps)
    {
        while (dots.Count < steps.Count)
        {
            var dot = new StepDotNode();
            dot.AttachNode(this);
            dots.Add(dot);
        }

        for (var i = 0; i < dots.Count; i++)
        {
            dots[i].Show(i < steps.Count ? steps[i] : null);
        }

        dotsShown = steps.Count;
        PlaceDots();
    }

    private void PlaceDots()
    {
        if (headerShown || stepsX is not { } start)
        {
            return;
        }

        for (var i = 0; i < dotsShown; i++)
        {
            dots[i].Position = new Vector2(start + (i * StepDotNode.Pitch), 0f);
            dots[i].Size = new Vector2(StepDotNode.Pitch, Height);
        }
    }

    private TextNode AddText(Vector4? color)
    {
        var node = new TextNode { TextFlags = TextFlags.Ellipsis, AlignmentType = AlignmentType.Left };
        if (color is { } c)
        {
            node.TextColor = c;
        }

        node.AttachNode(this);
        return node;
    }

    /// <summary>Columns from left to right; the optional ones are hidden and take no room. A header only shows its name.</summary>
    private void Arrange()
    {
        var layout = Layout;
        if (layout is null)
        {
            return; // not given its layout yet: arranged when it is (a layout guessed now would show the wrong columns)
        }

        laidOut = layout;
        if (headerShown)
        {
            foreach (var node in (NodeBase[])[wish, marker, icon, number, name, section, points, status, restoration, open, .. cells.Select(c => c.Node)])
            {
                node.IsVisible = false;
            }

            category.IsVisible = true; // R-386: like the categories of the game's currency window
            category.Position = new Vector2(4f, 0f);
            categoryLine.IsVisible = true;
            categoryLine.Size = new Vector2(Math.Max(40f, Width - 8f), 4f);
            categoryLine.Position = new Vector2(2f, Height - 5f);
            return;
        }

        category.IsVisible = false;
        categoryLine.IsVisible = false;
        name.IsVisible = true;

        name.TextColor = Inks.White;
        wish.IsVisible = true;
        wish.Size = new Vector2(22f, Height);
        wish.Position = new Vector2(1f, 0f);
        marker.Size = wish.Size;
        marker.Position = wish.Position;
        marker.IsVisible = ItemData?.Advances == true; // R-412
        var side = Height - 4f;
        if (layout.Icon) // R-301
        {
            icon.Size = new Vector2(side, side);
            icon.Position = new Vector2(layout.IconStart + (depth * DepthStep), 2f);
        }
        else
        {
            icon.IsVisible = false;
        }

        foreach (var node in new NodeBase[] { number, section, points, status, restoration })
        {
            node.IsVisible = false;
        }

        var used = 0;
        var ticks = 0;
        var drawn = 0;
        stepsX = null;
        foreach (var (column, x, width) in layout.Columns(Width)) // R-902
        {
            if (column.Kind == ListColumnKind.Steps)
            {
                stepsX = x;
                continue;
            }

            if (column.Answer)
            {
                PlaceAnswer(ticks++, column.Cell, new Vector2(x + ((width - AnswerSide) / 2f), (Height - AnswerSide) / 2f));
                continue;
            }

            var node = column.Kind switch
            {
                ListColumnKind.Number => number,
                ListColumnKind.Name => name,
                ListColumnKind.Section => section,
                ListColumnKind.Points => points,
                ListColumnKind.Status => status,
                ListColumnKind.Restoration => restoration,
                _ => CellAt(used++, column),
            };
            node.IsVisible = true;
            var shift = column.Pictures is null ? 0f : side + PictureGap;
            shift += column.Kind == ListColumnKind.Name ? depth * DepthStep : 0f; // R-2509: the other columns stay in place
            if (column.Pictures is not null)
            {
                PlacePicture(drawn++, column, x, width);
            }

            node.Size = new Vector2(Math.Max(0f, width - shift), Height);
            node.Position = new Vector2(x + shift, 0f);
        }

        for (var i = drawn; i < pictures.Count; i++)
        {
            PlacePicture(i, null, 0f, 0f);
        }

        for (var i = used; i < cells.Count; i++)
        {
            cells[i].Node.IsVisible = false;
            cells[i] = (cells[i].Node, -1);
        }

        for (var i = ticks; i < answers.Count; i++)
        {
            PlaceAnswer(i, -1, QuestInfoRowNode.Away);
        }

        if (ItemData is { } shown)
        {
            ShowAnswers(shown); // the width may change after the line is filled
            ShowPictures(shown);
            TintName(shown);
        }

        PlaceDots();
        open.IsVisible = layout.QuestLabel is not null; // R-307
        open.Size = new Vector2(OpenWidth, OpenWidth);
        open.Position = new Vector2(Width - OpenWidth, (Height - OpenWidth) / 2f);
    }

    private void PlaceAnswer(int index, int cell, Vector2 at)
    {
        if (index == answers.Count)
        {
            var image = new SimpleImageNode
            {
                TexturePath = "ui/uld/ReadyCheck.tex", // the game's own tick and cross, side by side
                TextureSize = new Vector2(AnswerPart, AnswerPart),
                Size = new Vector2(AnswerSide, AnswerSide),
                WrapMode = WrapMode.Stretch,
                Position = QuestInfoRowNode.Away,
            };
            image.AttachNode(this);
            answers.Add((image, cell, at));
        }

        answers[index] = (answers[index].Node, cell, at);
    }

    /// <summary>R-915: moved away rather than hidden, which the game may ignore (R-870).</summary>
    private void ShowAnswers(ItemRow row)
    {
        foreach (var (node, cell, at) in answers)
        {
            var answer = row.IsHeader || cell < 0 ? null : row.Cells.ElementAtOrDefault(cell);
            var known = answer is ItemFilters.Yes or ItemFilters.No;
            node.Position = known ? at : QuestInfoRowNode.Away;
            if (known)
            {
                node.TextureCoordinates = new Vector2(answer == ItemFilters.Yes ? 0f : AnswerPart, 0f);
            }
        }
    }

    private void PlacePicture(int index, ListColumn? column, float x, float width)
    {
        if (index == pictures.Count)
        {
            var image = new IconImageNode { FitTexture = true, Position = QuestInfoRowNode.Away };
            image.AttachNode(this);
            var glyph = new GlyphNode(); // R-1354
            glyph.AttachNode(this);
            var symbol = new CardSymbolNode(); // R-1357
            symbol.AttachNode(this);
            var zone = new ItemZoneNode { Target = RowTarget, Click = () => (ItemData is { } row ? ClickOf(row) : null)?.Invoke(), Position = QuestInfoRowNode.Away }; // over the line, which it stands for
            SheetHover.Watch(zone, SheetOfRow);
            zone.AttachNode(this);
            pictures.Add((image, glyph, symbol, zone, column, x, width));
        }

        pictures[index] = pictures[index] with { Column = column, X = x, Width = width };
    }

    /// <summary>R-1352: the icon of a cell, and the tooltip of the game over the whole cell; moved away rather than hidden (R-870).</summary>
    private void ShowPictures(ItemRow row)
    {
        var side = Height - 4f;
        foreach (var (image, glyph, symbol, zone, column, x, width) in pictures)
        {
            var picture = row.IsHeader || row.Masked ? null : column?.Pictures?.GetValueOrDefault(row.Id);
            glyph.Show(picture?.Glyph ?? 0);
            glyph.Size = new Vector2(side, side);
            glyph.Position = picture is { Glyph: not 0 } ? new Vector2(x, 2f) : QuestInfoRowNode.Away;
            symbol.Show(picture?.Symbol ?? 0);
            symbol.Size = new Vector2(side, side);
            symbol.Position = picture is { Symbol: not 0 } ? new Vector2(x, 2f) : QuestInfoRowNode.Away;
            image.Position = picture is { Icon: not 0 } ? new Vector2(x, 2f) : QuestInfoRowNode.Away;
            if (picture is { Icon: not 0 })
            {
                image.Size = new Vector2(side, side);
                image.IconId = picture.Icon;
            }

            var action = picture?.Action ?? 0;
            var item = picture?.Item ?? 0; // R-1363
            zone.ActionTooltip = action;
            zone.ItemTooltip = item;
            zone.Position = (action | item) == 0 ? QuestInfoRowNode.Away : new Vector2(x, 0f);
            zone.Size = new Vector2(width, Height);
        }
    }

    /// <summary>R-900: the text of the n-th column of the tab.</summary>
    private TextNode CellAt(int index, ListColumn column)
    {
        if (index == cells.Count)
        {
            cells.Add((AddText(Inks.Grey), -1));
        }

        var node = cells[index].Node;
        node.AlignmentType = column.Right ? AlignmentType.Right : AlignmentType.Left;
        cells[index] = (node, column.Cell);
        return node;
    }

    private void OnWish(bool on)
    {
        if (ItemData is { } row && Layout is { } layout)
        {
            layout.ToggleWish(row, on);
        }
    }
}
