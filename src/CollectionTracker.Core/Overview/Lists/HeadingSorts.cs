using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;

namespace CollectionTracker.Core.Overview;

/// <summary>What sorts a list: <see cref="ListColumn.Id"/>, or something that has no column.</summary>
public sealed record HeadingSort(string Column, bool Descending);

/// <summary>Spec F100.</summary>
public static class HeadingSorts
{
    /// <summary>F101: no column sorts.</summary>
    public static HeadingSort None { get; } = new(string.Empty, false);

    /// <summary>R-1014: what a saved sort means with or without the state of the outfits.</summary>
    public static SetSortOrder Effective(SetSortOrder sort, bool followed) => sort switch
    {
        SetSortOrder.Progress when !followed => SetSortOrder.Pieces,
        SetSortOrder.State when !followed => SetSortOrder.SetId,
        SetSortOrder.Pieces when followed => SetSortOrder.Progress,
        _ => sort,
    };

    /// <summary>R-1011: after a click. <paramref name="natural"/>: the order of the game, without sort.</summary>
    public static HeadingSort Next(HeadingSort now, string column, string natural)
    {
        ArgumentNullException.ThrowIfNull(now);
        return now.Column != column ? new HeadingSort(column, false) : now.Descending ? new HeadingSort(natural, false) : now with { Descending = true };
    }

    /// <summary>R-1012: the mark comes first, a title may be cut.</summary>
    public static string Title(string title, string column, HeadingSort? now) => now?.Column != column ? title : $"{(now.Descending ? '▼' : '▲')} {title}";

    /// <summary>R-1013, R-1014: null for a column that does not sort.</summary>
    public static SetSortOrder? OutfitSort(ListColumn column, bool followed)
    {
        ArgumentNullException.ThrowIfNull(column);
        return column.Heading switch
        {
            Text.ColumnOutfit => SetSortOrder.Name,
            Text.ColumnPieces => followed ? SetSortOrder.Progress : SetSortOrder.Pieces,
            Text.ColumnStatus when followed => SetSortOrder.State,
            _ => null,
        };
    }
}
