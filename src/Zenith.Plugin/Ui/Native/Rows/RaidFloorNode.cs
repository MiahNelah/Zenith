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

/// <summary>Spec R-1724, R-1725: a floor: its picture, and for each version its state and its loot, dimmed once obtained.</summary>
internal sealed class RaidFloorNode : ListItemNode<RaidFloorLine>, IListItemNode
{
    private const int Lines = 2;
    private const float Pad = 10f;
    private const float PictureHeight = 88f;
    private const float Title = 24f;
    private const float LabelWidth = 78f;
    private const float Icon = 32f;
    private const float Pitch = 37f;
    private const float Border = 2f;
    private const float MoreWidth = 40f;
    private const int MostIcons = 12; // on a line
    private const float Obtained = 0.35f;

    private readonly ColorImageNode panel = new() { DisplayedColor = new Vector4(0.055f, 0.060f, 0.085f, 0.85f) };
    private readonly ColorImageNode band = new();
    private readonly RaidTileNode picture;
    private readonly TextNode title;
    private readonly (TextNode Mode, TextNode State, TextNode More)[] heads;
    private readonly List<(ColorImageNode Around, IconImageNode Image, ItemZoneNode Zone)> slots = [];
    private readonly uint[] duties = new uint[Lines]; // of the lines, 0 for none
    private RaidFloorLine? shown;

    public RaidFloorNode()
    {
        panel.AttachNode(this);
        band.AttachNode(this);
        picture = new RaidTileNode { Open = _ => Go(shown?.Floor.Versions.FirstOrDefault(v => !v.Masked)?.Duty.Id ?? 0) };
        picture.AttachNode(this);
        title = Write(16, Labels.White, AlignmentType.Left);
        heads = [.. Enumerable.Range(0, Lines).Select(i =>
        {
            var head = (Mode: Write(14, Labels.White, AlignmentType.Left), State: Write(12, Labels.Grey, AlignmentType.Left), More: Write(14, Labels.Grey, AlignmentType.Center));
            foreach (var node in (TextNode[])[head.Mode, head.State, head.More])
            {
                node.ShowClickableCursor = true;
                node.AddEvent(AtkEventType.MouseClick, () => Go(duties[i]));
            }

            return head;
        })];
        for (var i = 0; i < Lines * MostIcons; i++) // all from the start (R-594)
        {
            var around = new ColorImageNode { Position = QuestInfoRowNode.Away };
            around.AttachNode(this);
            var image = new IconImageNode { FitTexture = true, Position = QuestInfoRowNode.Away };
            image.AttachNode(this);
            var zone = new ItemZoneNode { Position = QuestInfoRowNode.Away };
            zone.AttachNode(this);
            slots.Add((around, image, zone));
        }
    }

    public static float ItemHeight => 124f;

    private void Go(uint duty)
    {
        if (duty != 0)
        {
            (ReferenceData as Action<InfoTarget>)?.Invoke(new InfoTarget(InfoKind.Duty, duty, CollectibleKind.Raid));
        }
    }

    /// <summary>At every update while the page is shown.</summary>
    public void Tick(float seconds) => picture.Tick(seconds, 10f);

    public void Leave() => picture.Leave();

    protected override void SetNodeData(RaidFloorLine itemData)
    {
        EnableSelection = false;
        EnableHighlight = false;
        shown = itemData;
        var floor = itemData.Floor;
        band.DisplayedColor = floor.Done ? Labels.Green : RaidColours.Accent(itemData.Series);
        picture.Show(itemData.Series, floor);
        title.String = floor.Masked ? floor.Name : Names.Capitalize(floor.Versions[0].Duty.Name) ?? floor.Name;
        var single = floor.Versions.Count == 1; // its loot takes both lines
        for (var line = 0; line < Lines; line++)
        {
            var version = single ? line == 0 ? floor.Versions[0] : null : floor.Versions.ElementAtOrDefault(line);
            var (mode, state, more) = heads[line];
            var told = version is { Masked: false } known ? RaidColours.State(known) : null;
            mode.String = version is null ? string.Empty : version.Masked ? Spoilers.Mask : itemData.Series.Alliance ? told ?? string.Empty : RaidColours.Mode(itemData.Series, version.Duty);
            mode.TextColor = itemData.Series.Alliance ? RaidColours.Of(version?.State?.Status) : Labels.White;
            state.String = itemData.Series.Alliance ? string.Empty : told ?? string.Empty;
            state.TextColor = RaidColours.Of(version?.State?.Status);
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
            for (var i = 0; i < MostIcons; i++)
            {
                Fill((line * MostIcons) + i, here.ElementAtOrDefault(i));
            }
        }

        Arrange();
    }

    /// <summary>R-1725: what is missing has a bright frame, what is obtained a green one and a dimmed picture; the rest has none.</summary>
    private void Fill(int index, LootItem? item)
    {
        var (around, image, zone) = slots[index];
        var status = item?.State?.Status;
        around.DisplayedColor = status switch
        {
            RowStatus.Owned => Labels.Green with { W = 0.7f },
            RowStatus.Missing or RowStatus.Available => RaidColours.Gold,
            _ => new Vector4(0.35f, 0.35f, 0.40f, 0.6f),
        };
        if (item is not null)
        {
            image.IconId = item.Icon;
            image.Alpha = status == RowStatus.Owned ? Obtained : 1f;
        }

        zone.SetTooltip(item?.Id ?? 0, string.Empty);
        zone.Target = item is null ? null : () => new MenuTarget(item.Id, item.Name);
        zone.Click = item is null ? null : () => (ReferenceData as Action<InfoTarget>)?.Invoke(new InfoTarget(InfoKind.Item, item.Id));
        var at = item is null ? QuestInfoRowNode.Away : SlotAt(index);
        around.Position = item is null ? at : at - new Vector2(Border, Border);
        around.Size = new Vector2(Icon + (2f * Border), Icon + (2f * Border));
        image.Position = at;
        zone.Position = at;
        image.Size = zone.Size = new Vector2(Icon, Icon);
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        Arrange();
    }

    private static float Beside => Pad + MathF.Floor(PictureHeight * SideContents.PictureRatio) + 14f;

    private static float LineAt(int line) => Title + 10f + (line * 42f);

    private static Vector2 SlotAt(int index) => new(Beside + LabelWidth + (index % MostIcons * Pitch), LineAt(index / MostIcons) + 2f);

    private void Arrange()
    {
        CardBackdrop.Place(panel, 0f, 0f, Width, Height);
        CardBackdrop.Place(band, 0f, 0f, 3f, Height);
        CardBackdrop.Place(picture, Pad, (Height - PictureHeight) / 2f, MathF.Floor(PictureHeight * SideContents.PictureRatio), PictureHeight);
        CardBackdrop.Place(title, Beside, 5f, Width - Beside - Pad, Title);
        for (var line = 0; line < Lines; line++)
        {
            var y = LineAt(line);
            CardBackdrop.Place(heads[line].Mode, Beside, y, LabelWidth - 4f, 18f);
            CardBackdrop.Place(heads[line].State, Beside, y + 18f, LabelWidth - 4f, 16f);
            CardBackdrop.Place(heads[line].More, Beside + LabelWidth + (MostIcons * Pitch), y + 6f, MoreWidth, 22f);
        }
    }

    private TextNode Write(uint size, Vector4 color, AlignmentType side)
    {
        var node = new TextNode { FontSize = size, TextColor = color, TextOutlineColor = new Vector4(0f, 0f, 0f, 1f), TextFlags = TextFlags.Ellipsis | TextFlags.Edge, AlignmentType = side };
        node.AttachNode(this);
        return node;
    }
}
