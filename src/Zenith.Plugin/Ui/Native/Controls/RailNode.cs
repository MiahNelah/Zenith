using System.Numerics;
using Dalamud.Interface.Textures.TextureWraps;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Layout;
using KamiToolKit.UI.Nodes.Simplified;

namespace Zenith.Ui.Native;

/// <summary>R-1920: an entry of the rail, a page or a family.</summary>
/// <param name="Finished">R-1924: written on the icon.</param>
/// <param name="Own">R-2390: with the icon of the plugin, once it is read.</param>
internal sealed record RailEntry(string Id, string Title, uint Icon, bool Current, bool Finished = false, bool Own = false);

/// <summary>R-1920: the column of icons.</summary>
internal sealed class RailNode : ResNode
{
    private const float Side = 44f;
    private const float MostStep = 52f;
    private const string Done = "100 %";
    private const float MarkHeight = 16f;
    private const float Apart = 10f; // between the pages and the families

    private readonly List<(IconImageNode Icon, ColorImageNode Back, TextNode Mark)> slots = [];
    private readonly SimpleImageNode chosen = Glow();
    private readonly SimpleImageNode hover = Glow();
    private readonly Action<string> pick;
    private readonly ImGuiImageNode own = new() { FitTexture = true, IsVisible = false };
    private Task<IDalamudTextureWrap>? loading;
    private bool loaded;
    private int pages;
    private IReadOnlyList<RailEntry> shown = [];

    /// <param name="most">How many entries there can be.</param>
    /// <param name="ownIcon">Null without one.</param>
    public RailNode(int most, Task<IDalamudTextureWrap>? ownIcon, Action<string> pick)
    {
        this.pick = pick;
        loading = ownIcon;
        for (var i = 0; i < most; i++)
        {
            Add(i);
        }

        own.AttachNode(this);
        foreach (var node in (NodeBase[])[hover, chosen]) // over every slot
        {
            node.AttachNode(this);
        }

        hover.Alpha = 0.5f;
    }

    /// <param name="above">The pages, over the families.</param>
    public void Show(IReadOnlyList<RailEntry> above, IReadOnlyList<RailEntry> below)
    {
        shown = [.. above, .. below];
        pages = above.Count;
        hover.IsVisible = chosen.IsVisible = own.IsVisible = false;
        var step = MathF.Floor(Math.Min(MostStep, (Height - Apart) / Math.Max(1, shown.Count)));
        var left = MathF.Floor((Width - Side) / 2f);
        for (var i = 0; i < slots.Count; i++)
        {
            var (icon, back, mark) = slots[i];
            icon.IsVisible = i < shown.Count;
            back.IsVisible = mark.IsVisible = i < shown.Count && shown[i].Finished;
            if (i >= shown.Count)
            {
                continue;
            }

            var entry = shown[i];
            var top = (i * step) + 2f + (above.Count > 0 && i >= above.Count ? Apart : 0f);
            icon.IconId = entry.Icon;
            icon.TextTooltip = entry.Title;
            CardBackdrop.Place(icon, left, top, Side, Side);
            icon.Alpha = 1f;
            if (entry.Own && loaded)
            {
                CardBackdrop.Place(own, left, top, Side, Side);
                own.IsVisible = true;
                icon.Alpha = 0f; // it keeps the mouse; its corners would be seen
            }

            var wide = MathF.Min(Side - 4f, MathF.Ceiling(mark.GetTextDrawSize(Done, false).X) + 6f);
            CardBackdrop.Place(back, left + Side - 2f - wide, top + Side - 2f - MarkHeight, wide, MarkHeight);
            CardBackdrop.Place(mark, left + Side - 2f - wide, top + Side - 2f - MarkHeight, wide, MarkHeight);
            if (entry.Current)
            {
                Around(chosen, i);
            }
        }
    }

    /// <summary>At every update: the image is read apart from the game's thread.</summary>
    public void Tick()
    {
        if (loading is not { IsCompleted: true } done)
        {
            return;
        }

        loading = null;
        if (done.IsCompletedSuccessfully)
        {
            var texture = done.Result;
            own.LoadTexture(texture); // the node disposes of it
            own.TextureSize = texture.Size;
            loaded = true;
            Show([.. shown.Take(pages)], [.. shown.Skip(pages)]);
        }
    }

    protected override void Dispose(bool isNativeDestructor)
    {
        if (!IsDisposed)
        {
            _ = loading?.ContinueWith(t => t.Result.Dispose(), CancellationToken.None, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default); // too late
            loading = null;
        }

        base.Dispose(isNativeDestructor);
    }

    private void Add(int index)
    {
        var icon = new IconImageNode { FitTexture = true, ShowClickableCursor = true };
        var back = new ColorImageNode { DisplayedColor = new Vector4(0.05f, 0.05f, 0.06f, 0.85f) }; // the icons are as light as the text
        var mark = new TextNode { String = Done, TextColor = Labels.Green, FontSize = 12, AlignmentType = AlignmentType.Center, TextFlags = TextFlags.Edge, TextOutlineColor = new Vector4(0f, 0f, 0f, 1f) };
        icon.AttachNode(this);
        back.AttachNode(this);
        mark.AttachNode(this);
        icon.AddEvent(AtkEventType.MouseClick, () =>
        {
            if (index < shown.Count)
            {
                pick(shown[index].Id);
            }
        });
        icon.AddEvent(AtkEventType.MouseOver, () =>
        {
            if (index < shown.Count && !shown[index].Current)
            {
                Around(hover, index);
            }
        });
        icon.AddEvent(AtkEventType.MouseOut, () => hover.IsVisible = false);
        slots.Add((icon, back, mark));
    }

    private void Around(SimpleImageNode glow, int index)
    {
        const float Beyond = 13f;
        var at = slots[index].Icon.Position;
        CardBackdrop.Place(glow, at.X - Beyond, at.Y - Beyond, Side + (2f * Beyond), Side + (2f * Beyond));
        glow.IsVisible = true;
    }

    /// <summary>What the game puts around the slot under the mouse.</summary>
    private static SimpleImageNode Glow()
        => new() { TexturePath = "ui/uld/IconA_Frame.tex", TextureCoordinates = new Vector2(240f, 0f), TextureSize = new Vector2(72f, 72f), WrapMode = WrapMode.Stretch };
}
