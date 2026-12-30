using System.Numerics;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using KamiToolKit.UI.Nodes.Simplified;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Ui.Native;

/// <summary>A floor in the page of its series, and the loot of each of its versions.</summary>
internal sealed record RaidFloorLine(RaidSeries Series, RaidTile Floor, IReadOnlyList<IReadOnlyList<LootItem>> Loot);

/// <summary>Spec R-1724, R-1725: a floor on its picture (R-2250): for each version its state at the left and its loot at the right, dimmed once obtained.</summary>
internal sealed class RaidFloorNode : ListItemNode<RaidFloorLine>, IListItemNode
{
    private const int Lines = 2;
    private const float Pad = 14f;
    private const float Title = CardSizes.TitleHeight;
    private const float LineStep = 38f;
    private const float Speed = 10f;
    private const float MoreWidth = 40f;
    private const int MostIcons = 12; // on a line

    private readonly CardBackdrop back;
    private readonly TextNode title;
    private readonly (TextNode Mode, TextNode State, TextNode More)[] heads;
    private readonly List<ItemSlot> slots = [];
    private readonly uint[] duties = new uint[Lines]; // of the lines, 0 for none
    private readonly IReadOnlyList<LootItem>[] loots = [[], []]; // the icons of the lines
    private RaidFloorLine? shown;
    private float lit;
    private bool overCard;

    public RaidFloorNode()
    {
        back = new CardBackdrop(this);
        title = Write(CardSizes.TitleFont, Inks.White, AlignmentType.Left);
        heads = [.. Enumerable.Range(0, Lines).Select(i =>
        {
            var head = (Mode: Write(14, Inks.White, AlignmentType.Left), State: Write(12, Inks.Grey, AlignmentType.Left), More: Write(14, Labels.White, AlignmentType.Center, true));
            foreach (var node in (TextNode[])[head.Mode, head.State, head.More])
            {
                node.ShowClickableCursor = true;
                node.AddEvent(AtkEventType.MouseClick, () => Go(duties[i]));
                SheetHover.Watch(node, () => duties[i] != 0 ? () => Go(duties[i]) : null);
            }

            return head;
        })];
        AddEvent(AtkEventType.MouseClick, () => Go(shown?.Floor.Versions.FirstOrDefault(v => !v.Masked)?.Duty.Id ?? 0));
        SheetHover.Watch(this, () => shown?.Floor.Versions.FirstOrDefault(v => !v.Masked)?.Duty.Id is { } duty and not 0 ? () => Go(duty) : null);
        AddEvent(AtkEventType.MouseOver, () => overCard = true);
        AddEvent(AtkEventType.MouseOut, () => overCard = false);
        for (var i = 0; i < Lines * MostIcons; i++) // all from the start (R-594)
        {
            slots.Add(new ItemSlot(this));
        }
    }

    public const float Least = 112f;

    /// <summary>R-2252: chosen by the page, for three fights in the window.</summary>
    public static float Room { get; set; } = Least;

    public static float ItemHeight => Room;

    private void Go(uint duty)
    {
        if (duty != 0 && shown is { } line)
        {
            (ReferenceData as Action<InfoTarget>)?.Invoke(new InfoTarget(InfoKind.Duty, duty, line.Series.Kind));
        }
    }

    /// <summary>At every update while the page is shown.</summary>
    public void Tick(float seconds)
    {
        var before = lit;
        lit = SideContents.Ease(lit, overCard ? 1f : 0f, seconds, Speed);
        if (back.Step(shown?.Floor.Image ?? 0, seconds) || lit != before)
        {
            Paint();
        }
    }

    public void Leave() => overCard = false;

    protected override void SetNodeData(RaidFloorLine itemData)
    {
        EnableSelection = false;
        EnableHighlight = false;
        var floor = itemData.Floor;
        if (shown?.Floor.Versions[0].Duty.Id != floor.Versions[0].Duty.Id || shown.Floor.Image != floor.Image)
        {
            back.Reset(floor.Image);
        }

        shown = itemData;
        ShowClickableCursor = !floor.Masked;
        var latin = L.Language != Language.Japanese; // the narrow font has no Japanese
        title.FontType = latin ? FontType.TrumpGothic : FontType.Axis;
        title.FontSize = latin ? CardSizes.TitleFont : CardSizes.TitleFontJapanese;
        title.TextColor = floor.Done ? Inks.Green : Inks.White;
        title.String = floor.Masked ? floor.Name : Names.Capitalize(floor.Versions[0].Duty.Name) ?? floor.Name;
        var single = floor.Versions.Count == 1; // its loot takes both lines
        for (var line = 0; line < Lines; line++)
        {
            var version = single ? line == 0 ? floor.Versions[0] : null : floor.Versions.ElementAtOrDefault(line);
            var (mode, state, more) = heads[line];
            var told = version is { Masked: false } known ? RaidLooks.State(known) : null;
            mode.String = version is null ? string.Empty : version.Masked ? Spoilers.Mask : !itemData.Series.Versioned ? told ?? string.Empty : RaidLooks.Mode(itemData.Series, version.Duty);
            mode.TextColor = !itemData.Series.Versioned ? Inks.OfState(version?.State?.Status ?? RowStatus.Unknown) : Inks.White;
            state.String = !itemData.Series.Versioned ? string.Empty : told ?? string.Empty;
            state.TextColor = Inks.OfState(version?.State?.Status ?? RowStatus.Unknown);
            duties[line] = version is { Masked: false } ? version.Duty.Id : single && !floor.Masked ? floor.Versions[0].Duty.Id : 0;
            var loot = itemData.Loot[single ? 0 : line];
            var skipped = single ? line * MostIcons : 0;
            var left = loot.Skip(skipped).ToList();
            var here = left.Take(MostIcons).ToList();
            var beyond = single && line == 0 ? 0 : left.Count - here.Count;
            more.String = beyond > 0 ? $"+{beyond}" : string.Empty;
            more.TextTooltip = beyond > 0 ? L.F(Text.RaidMore, beyond) : string.Empty;
            more.IsVisible = beyond > 0;
            mode.IsVisible = state.IsVisible = version is not null;
            loots[line] = here;
        }

        Arrange();
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        Arrange();
    }

    /// <summary>The furthest that the loot goes to the left.</summary>
    private float LootAt => Width - Pad - MoreWidth - (MostIcons * ItemSlot.Pitch);

    private float LineAt(int line) => MathF.Floor((Height - Least) / 2f) + Title + 7f + (line * LineStep);

    private void Arrange()
    {
        back.Arrange();
        var wide = LootAt - Pad - 10f;
        CardBackdrop.Place(title, Pad, LineAt(0) - Title - 2f, wide, Title);
        for (var line = 0; line < Lines; line++)
        {
            var y = LineAt(line);
            CardBackdrop.Place(heads[line].Mode, Pad, y, wide, 18f);
            CardBackdrop.Place(heads[line].State, Pad, y + 17f, wide, 16f);
            CardBackdrop.Place(heads[line].More, Width - Pad - MoreWidth, y + 5f, MoreWidth, 22f);
            var end = Width - Pad - (heads[line].More.IsVisible ? MoreWidth : 0f) + ItemSlot.Pitch - ItemSlot.Side; // R-2250: against the right side
            for (var i = 0; i < MostIcons; i++)
            {
                slots[(line * MostIcons) + i].Show(loots[line].ElementAtOrDefault(i), new Vector2(end - ((loots[line].Count - i) * ItemSlot.Pitch), y), ReferenceData as Action<InfoTarget>);
            }
        }

        Paint();
    }

    private void Paint() => back.Paint(shown?.Floor.Done == true ? Inks.Green : RaidLooks.Accent(shown?.Series), 1f, lit);

    private TextNode Write(uint size, Vector4 color, AlignmentType side, bool onPicture = false)
    {
        var node = CardColours.Write(size, color, onPicture);
        node.AlignmentType = side;
        node.AttachNode(this);
        return node;
    }
}
