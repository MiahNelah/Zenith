using System.Numerics;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using Zenith.Core.Localization;

namespace Zenith.Ui.Native;

/// <summary>R-2471, R-2481: an answer of the question.</summary>
/// <param name="Item">The item whose tooltip the line has, 0 for none.</param>
internal sealed record ChoiceLine(Text Label, string Name, uint Icon, Action Open, uint Item = 0);

/// <summary>Spec F258, F259: what to open when the shortcut is pressed over several things at once: a piece and its glamour, a player and their mount.</summary>
internal sealed unsafe class ChoiceAddon : NativeAddon
{
    /// <summary>The most answers that a question has.</summary>
    public const int Most = 3;

    private const float Row = 46f;
    private const float Gap = 4f;
    private const float Icon = 38f;
    private const float Pad = 4f;
    private const float LabelHeight = 18f;

    private readonly List<Line> lines = [];
    private IReadOnlyList<ChoiceLine> choices = [];
    private string caption = string.Empty;

    public static Vector2 SizeOf(int count) => new(400f, (count * (Row + Gap)) - Gap + 66f);

    /// <summary>Where to put the window at its next update (screen position), once.</summary>
    public Vector2? Dock { get; set; }

    /// <param name="asked">At most <see cref="Most"/>.</param>
    public void Show(string title, IReadOnlyList<ChoiceLine> asked)
    {
        (caption, choices) = (title, asked);
        var size = SizeOf(asked.Count);
        if (!IsOpen)
        {
            Size = size; // the title waits for OnSetup: once closed, the window has lost its header, and writing there fails
        }
        else
        {
            Title = caption;
            if (size != Size)
            {
                SetWindowSize(size);
            }
        }

        Draw();
    }

    private void Draw()
    {
        foreach (var (index, line) in lines.Index())
        {
            var choice = choices.ElementAtOrDefault(index);
            line.Holder.IsVisible = choice is not null;
            if (choice is not null)
            {
                line.Icon.IconId = choice.Icon;
                line.Kind.String = L.T(choice.Label);
                line.Name.String = choice.Name;
                line.Zone.SetTooltip(choice.Item, string.Empty);
            }
        }
    }

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan)
    {
        Title = caption;
        lines.Clear();
        for (var index = 0; index < Most; index++)
        {
            Add(index);
        }

        Draw();
    }

    private void Add(int index)
    {
        var holder = new ResNode { Position = ContentStartPosition + new Vector2(0f, index * (Row + Gap)), Size = new Vector2(ContentSize.X, Row) };
        holder.AttachNode(this);
        InsetNode.Background(holder.Size).AttachNode(holder);
        var icon = new IconImageNode { FitTexture = true, Position = new Vector2(Pad, (Row - Icon) / 2f), Size = new Vector2(Icon, Icon) };
        icon.AttachNode(holder);
        var kind = Told(holder, Pad, LabelHeight);
        kind.FontSize = 12;
        kind.TextColor = Inks.Grey;
        var name = Told(holder, Pad + LabelHeight, Row - LabelHeight - (2 * Pad));
        name.TextColor = Inks.White;
        void Choose()
        {
            var chosen = choices.ElementAtOrDefault(index);
            Close();
            chosen?.Open();
        }

        var zone = new ItemZoneNode { Size = holder.Size, Click = Choose };
        zone.AttachNode(holder);
        SheetHover.Watch(zone, () => Choose); // R-2442
        lines.Add(new Line(holder, icon, kind, name, zone));
    }

    private static TextNode Told(ResNode parent, float y, float height)
    {
        const float Left = Icon + (3 * Pad);
        var node = new TextNode { Position = new Vector2(Left, y), Size = new Vector2(parent.Width - Left - Pad, height), TextFlags = TextFlags.Ellipsis, AlignmentType = AlignmentType.Left };
        node.AttachNode(parent);
        return node;
    }

    protected override void OnUpdate(AtkUnitBase* addon)
    {
        if (Dock is { } dock)
        {
            Dock = null;
            SetWindowPosition(dock);
        }
    }

    protected override void OnFinalize(AtkUnitBase* addon)
    {
        SheetHover.Forget();
        base.OnFinalize(addon);
        lines.Clear();
    }

    private sealed record Line(ResNode Holder, IconImageNode Icon, TextNode Kind, TextNode Name, ItemZoneNode Zone);
}
