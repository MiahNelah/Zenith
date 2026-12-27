using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;

namespace Zenith.Ui.Native;

/// <summary>Spec R-1522: controls that may take more room than their window, and then scroll.</summary>
internal sealed class TallArea : ScrollingNode<ResNode>
{
    public TallArea() => AutoHideScrollBar = true;

    /// <summary>The height of the whole content; to be set before the size.</summary>
    public float Tall { get; set; }

    /// <summary>At every update.</summary>
    public void Tick() => NativeLists.EnlargeThumb(ScrollBarNode, (int)Height, (int)Tall);

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged(); // it makes the content as high as its window: nothing would scroll
        ContentNode.Height = Tall; // R-865
        ScrollBarNode.UpdateScrollParams();
    }
}
