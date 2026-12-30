using System.Numerics;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Dalamud.Interface.Textures.TextureWraps;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace Zenith.Ui.Native;

/// <summary>Spec R-1191, R-1192: a zone to choose, its map as the game draws it, and a mark on each spot.</summary>
internal sealed class SpotMapNode : ResNode
{
    private const float Bar = 28f;
    private const float Gap = 6f;
    private const float Mark = 28f; // until the first drawing, then R-2360
    private const int Marks = SpotMap.Most; // made at once: the window looks only once for what can be clicked
    private const uint CofferIcon = 60354;

    private readonly NativeSources sources;
    private readonly DropDownNode<int> choice;
    private readonly TextNode only;
    private readonly ImGuiImageNode image;
    private readonly List<(IconImageNode Icon, ItemZoneNode Zone)> marks = [];
    private const uint DiscIcon = 60496; // the one the game uses on its own map
    private readonly ResNode clip; // R-2350: what goes out of the map is not drawn
    private readonly List<IconImageNode> areas = [];
    private IReadOnlyList<SpotArea> extents = [];
    private SpotZone? measured;
    private const int MostAetherytes = 8; // of a map
    private readonly List<(IconImageNode Icon, ItemZoneNode Zone)> aetherytes = []; // R-2340: under the marks
    private IReadOnlyDictionary<uint, uint> fares = new Dictionary<uint, uint>();
    private readonly ZoneReading from = new(); // R-2381
    private IReadOnlyList<SpotZone> zones = [];
    private Task<IDalamudTextureWrap>? loading;
    private uint shownMap;
    private uint loadedMap; // whose image the node has
    private int chosen;

    private const float Step = 1.25f; // of a notch of the wheel
    private readonly Func<float> scale;
    private readonly CollisionNode ground; // R-1251: the wheel and the drag
    private readonly CircleButtonNode help; // R-1262: only its tooltip
    private readonly ItemMenu.Drag drag;
    private MapView view = MapView.Whole;
    private Vector2 textureSize;

    private readonly Action<SpotPage> open; // R-2370

    /// <param name="scale">The scale of the window.</param>
    public SpotMapNode(NativeSources sources, Func<float> scale, Action<SpotPage> open)
    {
        this.sources = sources;
        this.open = open;
        this.scale = scale;
        image = new ImGuiImageNode { WrapMode = WrapMode.Stretch, IsVisible = false };
        image.AttachNode(this);
        ground = new CollisionNode { Position = QuestInfoRowNode.Away };
        ItemMenu.OnWheel(ground, Wheel);
        drag = new ItemMenu.Drag(ground);
        ground.AttachNode(this);
        clip = new ResNode { Position = QuestInfoRowNode.Away };
        clip.AddNodeFlags(NodeFlags.Clip);
        clip.AttachNode(this);
        for (var i = 0; i < Marks; i++)
        {
            var disc = new IconImageNode { FitTexture = true, IconId = DiscIcon, Position = QuestInfoRowNode.Away, Alpha = 0.7f /* already nearly clear in its middle */, IsVisible = false };
            disc.AttachNode(clip);
            areas.Add(disc);
        }

        for (var i = 0; i < MostAetherytes; i++)
        {
            aetherytes.Add(MakeMark(SpotMap.Aetheryte));
        }

        for (var i = 0; i < Marks; i++)
        {
            marks.Add(MakeMark(CofferIcon));
        }

        choice = new DropDownNode<int> { Size = new Vector2(200f, Bar), MaxListOptions = 12, Options = [], GetLabelFunction = i => i >= 0 && i < zones.Count ? $"{zones[i].Name} ({zones[i].Spots.Count})" : string.Empty, OnOptionSelected = Choose };
        only = new TextNode { Size = new Vector2(200f, Bar), FontSize = 14, AlignmentType = AlignmentType.Left, TextFlags = TextFlags.Ellipsis, Position = QuestInfoRowNode.Away };
        only.AttachNode(this);
        help = new CircleButtonNode { Size = new Vector2(Bar, Bar), Icon = CircleButtonIcon.QuestionMark, TextTooltip = L.T(Text.MapZoom) };
        help.AttachNode(this);
        choice.AttachNode(this); // last: its list is over the map
    }

    private (IconImageNode Icon, ItemZoneNode Zone) MakeMark(uint iconId)
    {
        var icon = new IconImageNode { Size = new Vector2(Mark, Mark), FitTexture = true, IconId = iconId, Position = QuestInfoRowNode.Away };
        icon.AttachNode(this);
        var zone = new ItemZoneNode { Size = new Vector2(Mark, Mark), Position = QuestInfoRowNode.Away };
        ItemMenu.OnWheel(zone, Wheel);
        zone.AttachNode(this);
        return (icon, zone);
    }

    /// <summary>R-2341: not at every drawing, the game counts them again each time.</summary>
    private void ReadFares()
    {
        from.Read(sources.Territory(), sources.Settled());
        fares = sources.Fares();
    }

    /// <param name="another">Another page: its first zone.</param>
    public void Show(IReadOnlyList<SpotZone> shown, bool another)
    {
        zones = shown;
        if (another)
        {
            view = MapView.Whole;
        }

        chosen = another ? 0 : Math.Clamp(chosen, 0, Math.Max(0, zones.Count - 1));
        choice.Options = [.. Enumerable.Range(0, zones.Count)];
        if (zones.Count > 0)
        {
            choice.SetValueSilent(chosen);
        }

        // R-1191: nothing to choose in a single zone, its name is enough.
        var single = zones.Count == 1;
        choice.IsVisible = zones.Count > 1;
        choice.Position = choice.IsVisible ? Vector2.Zero : QuestInfoRowNode.Away; // R-870
        only.IsVisible = single;
        only.Position = single ? Vector2.Zero : QuestInfoRowNode.Away;
        only.String = single ? $"{zones[0].Name} ({zones[0].Spots.Count})" : string.Empty;

        ReadFares();
        Draw();
    }

    private void Choose(int zone)
    {
        chosen = zone;
        view = MapView.Whole;
        ReadFares();
        Draw();
    }

    private void Look(MapView next)
    {
        if (next != view)
        {
            view = next;
            Draw();
        }
    }

    /// <summary>R-1251: around the mouse.</summary>
    private void Wheel(Vector2 mouse, bool up)
    {
        var side = image.Width * scale();
        if (side <= 0f)
        {
            return;
        }

        var at = (mouse - image.ScreenPosition) / side;
        Look(view.ZoomAt(up ? Step : 1f / Step, at.X, at.Y));
    }

    /// <summary>R-1251: until the button is released, even out of the map.</summary>
    private void Move()
    {
        var side = image.Width * scale();
        if (drag.Take() is var way && way != Vector2.Zero && side > 0f)
        {
            Look(view.Pan(way.X / side, way.Y / side));
        }
    }

    /// <summary>The part of the image in view.</summary>
    private void Crop()
    {
        if (textureSize.X > 0f)
        {
            image.TextureCoordinates = new Vector2((float)view.X, (float)view.Y) * textureSize;
            image.TextureSize = textureSize / (float)view.Zoom;
        }
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        var room = Math.Max(40f, Width - Bar - Gap);
        choice?.Size = new Vector2(room, Bar);
        only?.Size = new Vector2(room, Bar);
        help?.Position = new Vector2(room + Gap, 0f);
        Draw();
    }

    private void Draw()
    {
        if (marks.Count < Marks || choice is null)
        {
            return; // being made
        }

        var zone = zones.ElementAtOrDefault(chosen);
        var side = Math.Max(0f, Math.Min(Width, Height - Bar - Gap));
        var origin = new Vector2(MathF.Floor((Width - side) / 2f), Bar + Gap);
        image.Position = origin;
        image.Size = new Vector2(side, side);
        ground.Position = zone is null ? QuestInfoRowNode.Away : origin;
        ground.Size = image.Size;
        Crop();
        var mark = view.MarkSide; // R-2360
        var seen = zone is null ? [] : SpotMap.Seen(zone, view);
        for (var i = 0; i < marks.Count; i++)
        {
            var (icon, area) = marks[i];
            if (seen.ElementAtOrDefault(i) is not { } spot || side <= 0f || view.Mark(spot.Place, side, mark) is not { } place)
            {
                icon.Position = area.Position = QuestInfoRowNode.Away; // R-870
                area.Click = area.RightClick = null;
                continue;
            }

            icon.IconId = spot.Icon == 0 ? CofferIcon : spot.Icon;
            var (x, y) = place;
            icon.Size = area.Size = new Vector2(mark, mark);
            icon.Position = area.Position = origin + new Vector2(x, y);
            area.SetTooltip(0, $"{SpotMap.Describe(spot, L.Language)}\n{L.T(Text.SpotOpenMap)}\n{L.T(spot.Pages.Count > 0 ? Text.SpotShareOrOpen : Text.SpotShare)}");
            area.Click = () => sources.ShowOnMap(spot.Place);
            area.RightClick = () => ItemMenu.Choose(area, [(L.T(Text.MenuShare), () => ItemMenu.Share(spot.Place)), .. PagesOf(spot)]); // R-2330
        }

        DrawAreas(zone, side, origin);
        DrawAetherytes(zone, side, origin);
        if (zone is null || zone.Map == shownMap)
        {
            image.IsVisible = zone is not null && loadedMap == zone.Map;
            return;
        }

        Forget();
        shownMap = zone.Map;
        image.IsVisible = false; // not the map of the zone before
        loading = sources.MapImage(zone.Map);
    }

    /// <summary>R-2370: named when there are several.</summary>
    private IEnumerable<(string Label, Action Run)> PagesOf(SpotMark spot)
    {
        const int Most = 12; // from closer, the marks come apart
        return spot.Pages.Take(Most).Select(p => (spot.Pages.Count == 1 || p.Name.Length == 0 ? L.T(Text.MenuSheet) : L.F(Text.MenuSheetOf, p.Name), (Action)(() => open(p))));
    }

    /// <summary>R-2350: under everything else, and nothing of them reacts to the mouse.</summary>
    private void DrawAreas(SpotZone? zone, float side, Vector2 origin)
    {
        if (!ReferenceEquals(zone, measured))
        {
            measured = zone;
            extents = zone is null ? [] : SpotMap.Areas(zone);
        }

        clip.Position = zone is null ? QuestInfoRowNode.Away : origin;
        clip.Size = new Vector2(side, side);
        for (var i = 0; i < areas.Count; i++)
        {
            var disc = areas[i];
            if (extents.ElementAtOrDefault(i) is not { } area || side <= 0f || view.Circle(area.Place, side) is not { } circle)
            {
                disc.IsVisible = false;
                continue;
            }

            disc.IsVisible = true;
            disc.Position = new Vector2(circle.X - circle.Radius, circle.Y - circle.Radius);
            disc.Size = new Vector2(2f * circle.Radius, 2f * circle.Radius);
            disc.MultiplyColor = area.Icon switch
            {
                SpotMap.Fate => new Vector3(0.65f, 0.35f, 0.9f),
                SpotMap.Monster => new Vector3(0.9f, 0.3f, 0.25f),
                _ => new Vector3(0.2f, 0.45f, 0.85f),
            };
        }
    }

    /// <summary>R-2340 to R-2342.</summary>
    private void DrawAetherytes(SpotZone? zone, float side, Vector2 origin)
    {
        const float Dim = 0.5f;
        var mark = view.MarkSide; // R-2360
        var there = zone is null ? [] : sources.AetherytesOf(zone.Map);
        for (var i = 0; i < aetherytes.Count; i++)
        {
            var (icon, area) = aetherytes[i];
            if (there.ElementAtOrDefault(i) is not { } aetheryte || side <= 0f || view.Mark(aetheryte.Place, side, mark) is not { } place)
            {
                icon.Position = area.Position = QuestInfoRowNode.Away; // R-870
                area.Click = area.RightClick = null;
                continue;
            }

            uint? fare = fares.TryGetValue(aetheryte.Id, out var gil) ? gil : null;
            icon.Alpha = fare is null ? Dim : 1f;
            icon.Size = area.Size = new Vector2(mark, mark);
            icon.Position = area.Position = origin + new Vector2(place.X, place.Y);
            area.SetTooltip(0, SpotMap.Describe(aetheryte, fare, L.Language));
            area.Click = fare is null ? null : () => ItemMenu.TravelTo(aetheryte.Id);
            area.RightClick = () => ItemMenu.Choose(area, [(L.T(Text.MenuShare), () => ItemMenu.Share(aetheryte.Place))]); // R-2330
        }
    }

    /// <summary>At every update: the image is read apart from the game's thread.</summary>
    public void Tick()
    {
        Move();
        if (zones.Count > 0 && from.Due(sources.Territory(), sources.Settled()))
        {
            ReadFares(); // the prices are from where the player is
            Draw();
        }

        if (loading is not { IsCompleted: true } done)
        {
            return;
        }

        loading = null;
        if (done.IsCompletedSuccessfully)
        {
            var texture = done.Result;
            image.LoadTexture(texture); // the node disposes of it
            textureSize = texture.Size;
            Crop();
            loadedMap = shownMap;
            image.IsVisible = true;
        }
    }

    /// <summary>An image that comes too late is let go.</summary>
    private void Forget()
    {
        _ = loading?.ContinueWith(t => t.Result.Dispose(), CancellationToken.None, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
        loading = null;
    }

    protected override void Dispose(bool isNativeDestructor)
    {
        if (!IsDisposed)
        {
            Forget();
            drag.Dispose();
        }

        base.Dispose(isNativeDestructor);
    }
}
