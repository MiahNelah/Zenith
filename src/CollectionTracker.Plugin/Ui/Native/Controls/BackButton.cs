using System.Numerics;
using CollectionTracker.Core.Localization;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;

namespace CollectionTracker.Ui.Native;

/// <summary>R-1141: the way back shared by the side windows.</summary>
internal sealed record Navigation(Func<bool> CanGoBack, Action GoBack);

/// <summary>R-1141: the button in the title bar of a side window, hidden when there is nothing before.</summary>
internal sealed class BackButton
{
    private const float Side = 28f;

    private readonly CircleButtonNode button;
    private readonly Navigation navigation;

    private BackButton(CircleButtonNode button, Navigation navigation) => (this.button, this.navigation) = (button, navigation);

    /// <param name="frame">The node of the window's border.</param>
    /// <param name="width">That of the window.</param>
    public static BackButton In(NativeAddon addon, NodeBase? frame, float width, Navigation navigation)
    {
        var button = new CircleButtonNode
        {
            Position = At(width), // as the gear of the main window
            Size = new Vector2(Side, Side),
            Icon = CircleButtonIcon.Undo,
            TextTooltip = L.T(Text.InfoBack),
            IsVisible = navigation.CanGoBack(),
            OnClick = navigation.GoBack,
        };
        if (frame is WindowNode window)
        {
            button.AttachNode(window.HeaderContainerNode);
        }
        else
        {
            button.AttachNode(addon);
        }

        return new BackButton(button, navigation);
    }

    private static Vector2 At(float width) => new(width - 33f - Side - 4f, 5f);

    /// <summary>R-1335.</summary>
    public void Place(float width) => button.Position = At(width);

    public void Refresh()
    {
        if (button.IsVisible != navigation.CanGoBack())
        {
            button.IsVisible = navigation.CanGoBack();
        }
    }
}
