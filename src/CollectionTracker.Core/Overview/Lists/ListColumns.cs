using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;

namespace CollectionTracker.Core.Overview;

public enum ListColumnKind : byte
{
    Number,
    Name,
    Section,
    Points,
    Status,
    Restoration,

    /// <summary>One of <see cref="ItemRow.Cells"/>.</summary>
    Cell,

    /// <summary>R-536: a dot per stage of a relic.</summary>
    Steps,
}

/// <summary>Spec R-900, R-902: a column of a list. <see cref="Width"/>: its width, or its least width when it has a <see cref="Share"/> of the room left.</summary>
public sealed record ListColumn(ListColumnKind Kind, Text Heading, float Width, float Share = 0f, bool Right = false)
{
    /// <summary>Index in <see cref="ItemRow.Cells"/>.</summary>
    public int Cell { get; init; } = -1;

    /// <summary>R-903: the grouping that repeats it.</summary>
    public string? Group { get; init; }

    /// <summary>R-911: hidden until asked for.</summary>
    public bool Optional { get; init; }

    /// <summary>R-915: its cells are <see cref="ItemFilters.Yes"/>, <see cref="ItemFilters.No"/> or empty, drawn as a tick or a cross.</summary>
    public bool Answer { get; init; }

    /// <summary>R-1352: drawn before the text, by line; null for a column of texts.</summary>
    public IReadOnlyDictionary<uint, CellPicture>? Pictures { get; init; }

    /// <summary>R-911: the filter it shows.</summary>
    public string? Facet { get; init; }

    /// <summary>R-981: the statistic it shows, <see cref="ItemStat.Id"/>.</summary>
    public int? Stat { get; init; }

    /// <summary>R-980: a name of the game, instead of <see cref="Heading"/>.</summary>
    public string? Name { get; init; }

    public string Title(Language language) => Name ?? Loc.Get(language, Heading);

    /// <summary>R-912: what the choice is saved under.</summary>
    public string Id => Stat is { } stat ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"stat.{stat}") : Facet ?? Heading.ToString();
}

/// <summary>R-1352: an icon of a cell, and the action the game tells of under the cursor, 0 for none.</summary>
public sealed record CellPicture(uint Icon, uint Action = 0)
{
    /// <summary>R-1354: a symbol of the game's font instead of an icon, 0 for none.</summary>
    public uint Glyph { get; init; }

    /// <summary>R-1357: where a symbol is in the game's drawing of a card (<see cref="Cards.Symbol"/>), 0 for none.</summary>
    public uint Symbol { get; init; }

    /// <summary>R-1363: the item the game tells of under the cursor, 0 for none.</summary>
    public uint Item { get; init; }
}

public readonly record struct PlacedColumn(ListColumn Column, float X, float Width);

/// <summary>Spec R-902: the same places for the lines and for their headings.</summary>
public static class ListColumns
{
    public const float Spacing = 10f;

    public static IReadOnlyList<PlacedColumn> Place(IReadOnlyList<ListColumn> columns, float left, float right)
    {
        ArgumentNullException.ThrowIfNull(columns);
        var room = Math.Max(0f, right - left - (Spacing * (columns.Count - 1)));
        var asked = columns.Sum(c => c.Width);
        var shares = columns.Sum(c => c.Share);
        var shrink = asked > room ? room / asked : 1f;
        var more = shares > 0f ? Math.Max(0f, room - asked) / shares : 0f;
        var placed = new List<PlacedColumn>(columns.Count);
        var x = left;
        foreach (var column in columns)
        {
            var width = (column.Width * shrink) + (column.Share * more);
            placed.Add(new PlacedColumn(column, x, width));
            x += width + Spacing;
        }

        return placed;
    }
}
