using System.Globalization;
using Zenith.Core.Localization;
using Zenith.Core.Collectibles;

namespace Zenith.Core.Overview;

/// <summary>Spec F176: the columns of the list of the outfits.</summary>
public static class OutfitCells
{
    /// <summary>R-1660: those shown at first, then how it is obtained, hidden.</summary>
    /// <param name="classOf">Who wears it, as the game says it.</param>
    /// <param name="whole">See <see cref="OutfitFacets.Whole"/>.</param>
    public static IReadOnlyList<ListCell> Own(Func<uint, string?> classOf, Func<uint, ItemProperties?> whole)
    {
        ArgumentNullException.ThrowIfNull(classOf);
        ArgumentNullException.ThrowIfNull(whole);
        ListCell Number(Text heading, float width, string? group, Func<ItemProperties, int> value)
            => new(new ListColumn(ListColumnKind.Cell, heading, width, Right: true) { Group = group }, f => whole(f.Id) is { } known && value(known) > 0 ? value(known).ToString(CultureInfo.InvariantCulture) : string.Empty)
            {
                Order = f => whole(f.Id) is { } known ? RowSorts.Positive(value(known)) : null,
            };
        var (source, detail) = (RowCells.Generic[0], RowCells.Generic[1]);
        return
        [
            source with { Column = source.Column with { Group = OutfitFacets.SourceFacet } },
            new(new ListColumn(ListColumnKind.Cell, Text.ColumnClass, 110f, 1f) { Group = FacetBuilder.JobFacet }, f => classOf(f.Id)?.Trim() ?? string.Empty),
            Number(Text.InfoLevel, 50f, Weapons.LevelFacet, p => p.Wear),
            Number(Text.ColumnItemLevel, 72f, ItemFilters.ItemLevel, p => p.Level),
            detail with { Column = detail.Column with { Optional = true } },
        ];
    }

    /// <summary>R-1663: the name, the pieces and the state around the cells; without what the grouping repeats.</summary>
    /// <param name="cells">The chosen ones.</param>
    /// <param name="state">Whether a column tells the state (R-921, R-1210).</param>
    public static IReadOnlyList<ListColumn> Columns(IReadOnlyList<ListCell> cells, IReadOnlyDictionary<string, bool>? saved, bool state, string grouping)
    {
        ArgumentNullException.ThrowIfNull(cells);
        var (name, pieces, status) = (OutfitColumns.Sets[0], OutfitColumns.Sets[1], OutfitColumns.Sets[2]);
        return
        [
            name,
            .. ColumnChoices.Shown(pieces, saved) ? [pieces] : (ListColumn[])[],
            .. cells.Select(c => c.Column).Where(c => c.Group is null || c.Group != grouping),
            .. state && grouping != Groupings.State && ColumnChoices.Shown(status, saved) ? [status] : (ListColumn[])[],
        ];
    }
}
