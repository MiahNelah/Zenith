using System.Numerics;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.UI.Nodes;
using Zenith.Core.Collectibles;

namespace Zenith.Ui.Native;

/// <summary>Spec R-2113: an icon, a name with its state at the right, and under them a thin bar.</summary>
internal sealed class ReminderNode : ResNode
{
    private const float IconSide = 28f;
    private const float Start = 8f;
    private const float TextStart = Start + IconSide + 8f;
    private const float StateWidth = 130f;
    private const float TextHeight = 18f;
    private const float BarHeight = 5f;
    private const float End = 8f;

    private readonly IconImageNode icon = new() { FitTexture = true };
    private readonly TextNode name = Text(AlignmentType.Left);
    private readonly TextNode state = Text(AlignmentType.Right);
    private readonly StyledBar bar = new();

    public ReminderNode()
    {
        icon.AttachNode(this);
        name.AttachNode(this);
        state.AttachNode(this);
        bar.AttachNode(this);
        name.TextColor = Labels.White;
    }

    private static TextNode Text(AlignmentType side) => new() { FontSize = 13, AlignmentType = side, TextFlags = TextFlags.Ellipsis };

    public void Show(RowReminder shown)
    {
        icon.IconId = shown.Icon;
        name.String = shown.Name;
        state.String = shown.State;
        state.TextColor = shown.Ready ? Labels.Green : Labels.Grey;
        bar.IsVisible = shown.Share is not null;
        bar.Sync();
        bar.Progress = shown.Share ?? 0f;
        Arrange();
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        Arrange();
    }

    private void Arrange()
    {
        var room = Math.Max(StateWidth + 40f, Width - TextStart - End);
        var top = bar.IsVisible ? 3f : MathF.Floor((Height - TextHeight) / 2f); // alone, the text is in the middle
        icon.Position = new Vector2(Start, MathF.Floor((Height - IconSide) / 2f));
        icon.Size = new Vector2(IconSide, IconSide);
        name.Position = new Vector2(TextStart, top);
        name.Size = new Vector2(room - StateWidth - 4f, TextHeight);
        state.Position = new Vector2(TextStart + room - StateWidth, top);
        state.Size = new Vector2(StateWidth, TextHeight);
        bar.Position = new Vector2(TextStart, top + TextHeight + 2f);
        bar.Size = new Vector2(room, BarHeight);
    }
}
