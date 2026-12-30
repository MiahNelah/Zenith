using System.Numerics;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces.Nodes;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes.Layout;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using Zenith.Core.Collectibles;
using Zenith.Core.Overview;

namespace Zenith.Ui.Native;

/// <summary>Spec F174: a large card for each side content.</summary>
internal sealed class SideContentPage(NativeSources sources, PreviewLinks preview) : NativePage
{
    private const float Longest = 0.1f; // s: after a pause of the game, the movement goes on from where it was

    private ListNode<SideCard, SideCardNode>? list;
    private (int Version, int Spoilers, BarLook Bars, int Hidden)? shown;
    private long last;

    protected override void Build(ResNode root, Vector2 size)
    {
        SideCardNode.Room = CardSizes.Fit(size.Y, Gap); // before the list, which asks for it
        list = new ListNode<SideCard, SideCardNode>
        {
            Size = size,
            ItemSpacing = Gap,
            EnableSelection = false,
            AutoResetScroll = false,
            NodeReferenceData = new SideLinks(
                zone => preview.Details(new InfoTarget(InfoKind.Area, zone.Area.Id, zone.Tab)),
                preview.Chain,
                sources.ExpansionName),
        };
        list.AttachNode(root);
    }

    protected override void ReleaseNodes()
    {
        list = null;
        shown = null;
    }

    /// <summary>R-1643: the cards come in again the next time.</summary>
    protected override void OnHidden()
    {
        foreach (var card in list?.OptionNodes ?? [])
        {
            card.Restart();
        }

        last = 0;
    }

    public override void Refresh()
    {
        if (list is null)
        {
            return;
        }

        var now = (sources.SideVersion(), sources.Spoilers.Version, NativeBars.Current, sources.Ui.TabOrderVersion);
        if (shown != now)
        {
            shown = now;
            var listed = SideContents.Listed(sources.Ui.Config.HiddenTabs); // R-2286
            NativeLists.Show(list, [.. sources.SideContents().Where(c => listed.Contains(c.Id))], false);
        }

        var time = Environment.TickCount64;
        var seconds = last == 0 ? 0f : Math.Min(Longest, (time - last) / 1000f);
        last = time;
        foreach (var card in list.OptionNodes.Where(c => c.IsVisible))
        {
            card.Tick(seconds);
        }
    }
}
