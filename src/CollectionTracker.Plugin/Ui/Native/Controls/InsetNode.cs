using System.Numerics;
using CollectionTracker.Core.Collectibles;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Simplified;

namespace CollectionTracker.Ui.Native;

/// <summary>R-1324: a text on several lines, on the dark inset of the column headings.</summary>
internal sealed class InsetNode : ResNode
{
    private const float Side = 10f;
    private const float Edge = 7f; // above and below the text
    private const float Line = 18f;
    private const float Title = 22f; // its label, as those of the rows
    private const float Before = 8f;

    private readonly SimpleNineGridNode back;
    private readonly TextNode title;
    private readonly ScrollingText text;
    private readonly TextNode ruler;

    public InsetNode()
    {
        back = Background(new Vector2(Side, Line));
        back.AttachNode(this);
        title = new TextNode { AlignmentType = AlignmentType.Left, TextColor = Labels.Grey, Position = new Vector2(Before, 0f), Size = new Vector2(200f, Title) };
        title.AttachNode(this);
        text = new ScrollingText();
        text.AttachNode(this);
        ruler = new TextNode { TextFlags = TextFlags.None, IsVisible = false };
        ruler.AttachNode(this);
    }

    /// <summary>R-1010: the dark inset of the game, in its theme.</summary>
    public static SimpleNineGridNode Background(Vector2 size) => new()
    {
        TexturePath = "ui/uld/BgParts.tex",
        TextureCoordinates = new Vector2(35f, 39f),
        TextureSize = new Vector2(24f, 24f),
        TopOffset = 6f,
        BottomOffset = 6f,
        LeftOffset = 6f,
        RightOffset = 6f,
        Size = size,
    };

    /// <summary>The height it takes, 0 without text.</summary>
    /// <param name="most">The most lines in sight; the others are scrolled to (R-1344).</param>
    public float Show(string label, string? told, float width, int most)
    {
        IReadOnlyList<string> Lines(float room) => string.IsNullOrWhiteSpace(told) ? [] : InfoTable.Wrap(told, t => ruler.GetTextDrawSize(t, false).X, room);
        var lines = Lines(width - (2 * Side));
        IsVisible = lines.Count > 0;
        if (lines.Count == 0)
        {
            Position = QuestInfoRowNode.Away; // R-870
            return 0f;
        }

        if (lines.Count > most)
        {
            lines = Lines(width - (2 * Side) - ScrollingText.BarRoom);
        }

        var shown = Math.Min(lines.Count, most) * Line;
        var height = shown + (2 * Edge);
        Size = new Vector2(width, Title + height);
        title.String = label;
        back.Position = new Vector2(0f, Title);
        back.Size = new Vector2(width, height);
        text.Position = new Vector2(Side, Title + Edge);
        text.Show(string.Join('\n', lines), new Vector2(width - Side - 4f, shown), lines.Count * Line);
        return Title + height;
    }

    /// <summary>At every update.</summary>
    public void Tick()
    {
        if (IsVisible)
        {
            text.Tick();
        }
    }

    /// <summary>R-1344: a text that moves behind its window.</summary>
    private sealed class ScrollingText : ScrollingNode<ResNode>
    {
        public const float BarRoom = 12f;

        private readonly TextNode text;
        private float tall;
        private string? told;

        public ScrollingText()
        {
            AutoHideScrollBar = true;
            ScrollSpeed = (int)Line;
            text = new TextNode { TextFlags = TextFlags.MultiLine, AlignmentType = AlignmentType.TopLeft, LineSpacing = (uint)Line, TextColor = Labels.White };
            text.AttachNode(ContentNode);
        }

        public void Show(string value, Vector2 size, float height)
        {
            tall = height;
            text.Size = new Vector2(size.X, height);
            Size = size;
            OnSizeChanged(); // the text may have changed, not the size
            if (told == value)
            {
                return;
            }

            told = value;
            text.String = string.Empty; // R-863
            text.String = value;
            ScrollToStart();
        }

        public void Tick() => NativeLists.EnlargeThumb(ScrollBarNode, (int)Height, (int)tall);

        protected override void OnSizeChanged()
        {
            var before = ScrollBarNode.ScrollPosition;
            base.OnSizeChanged(); // it makes the content as high as its window
            ContentNode.Height = tall; // R-865
            ScrollBarNode.UpdateScrollParams();
            ScrollBarNode.ScrollPosition = Math.Clamp(before, 0f, Math.Max(0f, tall - Height));
        }
    }
}
