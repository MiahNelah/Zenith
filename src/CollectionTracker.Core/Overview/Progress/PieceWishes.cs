using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Overview;

/// <summary>Spec R-307: where the "open" button of a wishlist line leads. <see cref="SetId"/>: set to select; <see cref="Search"/>: search text.</summary>
public sealed record WishLink(string Section, uint SetId, string? Search)
{
    /// <summary>R-725: the details window already shows the item, no other window takes its place.</summary>
    public bool KeepsDetails { get; init; }

    /// <summary>R-1040: the very element, 0 when only its name is known.</summary>
    public uint Item { get; init; }

    /// <summary>R-1040: the only lines to show, empty when none is the one.</summary>
    public IReadOnlySet<uint> Among(IEnumerable<(uint Id, string Name)> lines) 
    {
        ArgumentNullException.ThrowIfNull(lines);
        var all = lines.ToList();
        return Item != 0 && all.Exists(l => l.Id == Item) ? new HashSet<uint> { Item }
            : string.IsNullOrEmpty(Search) ? new HashSet<uint>()
            : all.Where(l => l.Name == Search).Select(l => l.Id).ToHashSet();
    }

    public static WishLink? Of(ItemRow row, CollectionView outfits)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(outfits);
        if (row.IsHeader || !Sections.IsKnown(row.Section))
        {
            return null;
        }

        return row.Section switch
        {
            Sections.OutfitPiece => PieceWishes.FirstSet(outfits, row.Id) is { } entry ? new WishLink(Sections.Outfit, entry.Set.SetId, null) : null,
            Sections.Outfit => new WishLink(Sections.Outfit, row.Id, null),
            var section => new WishLink(section!, 0, row.Name) { Item = row.Id },
        };
    }
}

/// <summary>Spec R-303 to R-305: wishes of outfit pieces.</summary>
public static class PieceWishes
{
    /// <summary>R-303: counted pieces found nowhere, in the set order.</summary>
    public static IReadOnlyList<uint> Missing(SetEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return [.. entry.Progress.Pieces.Where(IsMissing).Select(p => p.Piece.ItemId)];
    }

    /// <summary>R-303: the set's box.</summary>
    public static WishState SetState(SetEntry entry, Func<uint, bool> isWished)
    {
        ArgumentNullException.ThrowIfNull(isWished);
        var missing = Missing(entry);
        return missing.Count == 0 ? WishState.None : missing.All(isWished) ? WishState.On : WishState.Off;
    }

    /// <summary>R-303: a piece's box; a wished piece can always be removed.</summary>
    public static WishState PieceState(PieceProgress piece, Func<uint, bool> isWished)
    {
        ArgumentNullException.ThrowIfNull(piece);
        ArgumentNullException.ThrowIfNull(isWished);
        return isWished(piece.Piece.ItemId) ? WishState.On : IsMissing(piece) ? WishState.Off : WishState.None;
    }

    /// <summary>R-303: returns true when the set's missing pieces are now wished.</summary>
    public static bool ToggleSet(ISet<string> wishlist, SetEntry entry)
    {
        ArgumentNullException.ThrowIfNull(wishlist);
        var missing = Missing(entry);
        if (missing.Count == 0 || missing.All(id => wishlist.Contains(Key(id))))
        {
            foreach (var piece in entry.Progress.Pieces)
            {
                wishlist.Remove(Key(piece.Piece.ItemId));
            }

            return false;
        }

        foreach (var id in missing)
        {
            wishlist.Add(Key(id));
        }

        return true;
    }

    /// <summary>R-304: wished sets become their missing pieces once ownership is known; returns whether the list changed.</summary>
    public static bool Migrate(ISet<string> wishlist, CollectionView view, bool known)
    {
        ArgumentNullException.ThrowIfNull(wishlist);
        ArgumentNullException.ThrowIfNull(view);
        if (!known)
        {
            return false;
        }

        var sets = wishlist.Select(k => (Key: k, Entry: Wishlist.Parse(k))).Where(k => k.Entry?.Section == Sections.Outfit).ToList();
        foreach (var (key, parsed) in sets)
        {
            wishlist.Remove(key);
            if (view.Entries.FirstOrDefault(e => e.Set.SetId == parsed!.Value.Id) is { } entry)
            {
                foreach (var id in Missing(entry))
                {
                    wishlist.Add(Key(id));
                }
            }
        }

        return sets.Count > 0;
    }

    /// <summary>R-303: obtained once no longer missing in its first set; a piece of no set never is.</summary>
    public static bool IsObtained(CollectionView view, uint itemId)
        => FirstSet(view, itemId)?.Progress.Pieces.First(p => p.Piece.ItemId == itemId).State is { } state && state != Outfits.PieceState.Missing;

    /// <summary>R-305: one line per wished piece, in catalog order, from its first set.</summary>
    public static IReadOnlyList<ItemRow> Rows(
        CollectionView view, IReadOnlySet<uint> ids, bool known, Func<uint, uint> icon, Func<SetSource, string> describe, Language language, Func<uint, bool> isWished)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(icon);
        ArgumentNullException.ThrowIfNull(describe);
        ArgumentNullException.ThrowIfNull(isWished);
        var seen = new HashSet<uint>();
        var rows = new List<ItemRow>();
        foreach (var entry in view.Entries)
        {
            foreach (var piece in entry.Progress.Pieces)
            {
                var id = piece.Piece.ItemId;
                if (!ids.Contains(id) || !seen.Add(id))
                {
                    continue;
                }

                var missing = piece.State == Outfits.PieceState.Missing;
                rows.Add(new ItemRow(
                    id,
                    icon(id),
                    piece.Piece.Name,
                    !known ? RowStatus.Unknown : missing ? RowStatus.Missing : RowStatus.Owned,
                    string.Join("; ", entry.Sources.Select(describe)),
                    entry.Set.Name)
                {
                    Section = Sections.OutfitPiece,
                    SectionLabel = entry.Set.Name,
                    ItemId = id,
                    SourceList = entry.Sources,
                    Wish = isWished(id) ? WishState.On : known && !missing ? WishState.None : WishState.Off,
                });
            }
        }

        return rows;
    }

    internal static SetEntry? FirstSet(CollectionView view, uint itemId)
    {
        ArgumentNullException.ThrowIfNull(view);
        return view.Entries.FirstOrDefault(e => e.Progress.Pieces.Any(p => p.Piece.ItemId == itemId));
    }

    private static string Key(uint itemId) => Wishlist.Key(Sections.OutfitPiece, itemId);

    private static bool IsMissing(PieceProgress p) => p.Counting == PieceCounting.Counted && p.State == Outfits.PieceState.Missing;
}
