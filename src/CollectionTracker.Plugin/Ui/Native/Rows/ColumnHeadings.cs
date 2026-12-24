using System.Numerics;
using CollectionTracker.Core.Overview;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.UI.Nodes;

namespace CollectionTracker.Ui.Native;

/// <summary>Spec R-1020: the sort of a list that has none of its own, not saved.</summary>
internal sealed class LocalSort
{
    public HeadingSort Now { get; private set; } = HeadingSorts.None;

    /// <summary>Changes with every click.</summary>
    public int Version { get; private set; }

    public void Click(ListColumn column)
    {
        Now = HeadingSorts.Next(Now, column.Id, HeadingSorts.None.Column);
        Version++;
    }

    public ColumnHeadings Headings(ResNode parent, Vector2 position, float listWidth) => new(parent, position, listWidth) { OnSort = Click, Sorts = _ => true };
}

/// <summary>Spec R-902, R-903, F100: the headings above a list, at the places of its columns.</summary>
internal sealed class ColumnHeadings
{
    public const float Height = 22f;

    private const float Under = 2f; // between the headings and the list
    private const float ScrollRoom = 16f; // what a list keeps at the right of its lines

    private readonly ResNode panel;
    private readonly List<TextNode> texts = [];
    private static readonly Vector4 Title = new(0.78f, 0.78f, 0.78f, 1f);

    private IReadOnlyList<PlacedColumn> shown = [];
    private HeadingSort? shownSort;
    private IReadOnlyList<bool> shownSortable = [];

    public ColumnHeadings(ResNode parent, Vector2 position, float listWidth)
    {
        LineWidth = listWidth - ScrollRoom;
        panel = new ResNode { Position = position, Size = new Vector2(listWidth, Height) };
        panel.AttachNode(parent);
        InsetNode.Background(new Vector2(listWidth, Height - Under)).AttachNode(panel); // R-1010
    }

    /// <summary>The width of the list's lines.</summary>
    public float LineWidth { get; }

    public bool IsVisible
    {
        set => panel.IsVisible = value;
    }

    /// <summary>R-1011: a click on a column that sorts.</summary>
    public Action<ListColumn>? OnSort { get; init; }

    /// <summary>R-1014: null when no column sorts.</summary>
    public Func<ListColumn, bool>? Sorts { get; init; }

    private void Click(int index)
    {
        if (index < shown.Count && shownSortable[index])
        {
            OnSort?.Invoke(shown[index].Column);
        }
    }

    /// <param name="sort">R-1012: what sorts now, null for nothing to tell.</param>
    public void Show(IReadOnlyList<PlacedColumn> columns, HeadingSort? sort = null)
    {
        IReadOnlyList<bool> sortable = [.. columns.Select(c => Sorts?.Invoke(c.Column) == true)];
        if (sort == shownSort && columns.SequenceEqual(shown) && sortable.SequenceEqual(shownSortable))
        {
            return;
        }

        (shown, shownSort, shownSortable) = (columns, sort, sortable);
        while (texts.Count < columns.Count)
        {
            var text = new TextNode { TextFlags = TextFlags.Ellipsis };
            text.AttachNode(panel);
            if (Sorts is not null)
            {
                var index = texts.Count;
                text.AddEvent(AtkEventType.MouseClick, () => Click(index));
            }

            texts.Add(text);
        }

        for (var i = 0; i < texts.Count; i++)
        {
            texts[i].IsVisible = i < columns.Count;
            if (i >= columns.Count)
            {
                continue;
            }

            var (column, x, width) = columns[i];
            texts[i].AlignmentType = column.Answer ? AlignmentType.Center : column.Right ? AlignmentType.Right : AlignmentType.Left;
            texts[i].Position = new Vector2(x, 0f);
            texts[i].Size = new Vector2(width, Height - Under);
            texts[i].String = HeadingSorts.Title(column.Title(L.Language), column.Id, sortable[i] ? sort : null);
            texts[i].TextTooltip = column.Title(L.Language); // R-1010
            texts[i].TextColor = sortable[i] && sort?.Column == column.Id ? Labels.White : Title;
            if (Sorts is not null)
            {
                texts[i].ShowClickableCursor = sortable[i];
            }
        }
    }
}
