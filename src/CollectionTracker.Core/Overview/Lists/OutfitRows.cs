using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Overview;

/// <summary>Spec R-285: one line of the native outfit list.</summary>
public sealed record SetRow(uint SetId, uint Icon, string Name, string Pieces, int ToStore, CompletionState Completion, WishState Wish)
{
    /// <summary>R-921: false to hide its state.</summary>
    public bool Followed { get; init; } = true;

    /// <summary>R-1210: its name tells its state.</summary>
    public bool Coloured { get; init; }

    /// <summary>R-933.</summary>
    public bool Masked { get; init; }

    /// <summary>R-330: the selected set.</summary>
    public bool Selected { get; init; }

    /// <summary>R-531: a group header; only <see cref="Name"/> is shown.</summary>
    public bool IsHeader { get; init; }
}

/// <summary>Spec R-286: one piece of the selected set.</summary>
public sealed record PieceRow(uint ItemId, uint Icon, string Name, EquipSlot Slot, PieceState State, PieceCounting Counting)
{
    /// <summary>R-303.</summary>
    public WishState Wish { get; init; }

    /// <summary>R-921: false to hide its state.</summary>
    public bool Followed { get; init; } = true;
}

/// <summary>Spec R-286: header of the selected set. <see cref="ToStore"/>: null when nothing is to store.</summary>
public sealed record SetDetail(string Name, uint Icon, string Header, string? ToStore, string Sources);

/// <summary>Expansion filter (R-277) and wish box (R-303, <see cref="IsWished"/> takes piece item ids) of the outfit list.</summary>
public sealed record SetRowOptions(Func<uint, int?>? ExpansionOf = null, ExpansionChoice? Expansion = null, Func<uint, bool>? IsWished = null, uint Selected = 0);

/// <summary>Spec R-282 to R-286: what the native outfit page shows.</summary>
public static class OutfitRows
{
    /// <summary>R-285, I-273: one line per query result, filtered by expansion without changing the order.</summary>
    public static IReadOnlyList<SetRow> Sets(CollectionView view, SetQuery query, Gender? character, Func<uint, uint> icon, SetRowOptions? options)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(icon);
        var known = character is not null;
        var expansionOf = options?.ExpansionOf;
        var expansion = options?.Expansion;
        var isWished = options?.IsWished;
        var selected = options?.Selected ?? 0;
        return
        [
            .. SetQueryEngine.Apply(view.Entries, query, character)
                .Where(e => expansionOf is null || expansion is null || expansion.All || expansionOf(e.Set.SetId) == expansion.Expansion)
                .Select(e =>
                {
                    var p = e.Progress;
                    var wish = isWished is null ? WishState.None : PieceWishes.SetState(e, isWished); // R-303
                    var row = new SetRow(e.Set.SetId, icon(e.Set.SetId), e.Set.Name, PieceCount(p), known ? p.ToStore : 0, p.Completion, wish)
                    {
                        Selected = selected != 0 && selected == e.Set.SetId, // R-330
                    };
                    return e.Followed ? row : Unfollowed(row); // R-1121
                }),
        ];
    }

    /// <summary>R-283, R-277: "all", then the expansions of the listed (not excluded) sets, in the F21 order.</summary>
    public static IReadOnlyList<ExpansionChoice> ExpansionChoices(CollectionView view, Func<uint, int?> expansionOf)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(expansionOf);
        var groups = Expansions.Group(view.Entries.Where(e => !e.Excluded), e => expansionOf(e.Set.SetId));
        return [ExpansionChoice.Any, .. groups.Select(g => ExpansionChoice.Of(g.Expansion))];
    }

    /// <summary>R-283: completed sets / sets of the summary (F11).</summary>
    public static string? Summary(CollectionView view, bool known, Language language)
    {
        ArgumentNullException.ThrowIfNull(view);
        var s = view.Summary;
        return known ? null : Loc.Format(language, Text.CollectibleTotal, s.Sets); // R-357: the notice counts completed outfits
    }

    /// <summary>R-376: "obtained/total" where the pieces kept out of the total because they are in the armoire count as obtained.</summary>
    public static string PieceCount(SetProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        var stored = progress.Pieces.Count(p => p.Counting == PieceCounting.ExcludedArmoire);
        return $"{progress.Acquired + stored}/{progress.Total + stored}";
    }

    /// <summary>R-365: completed outfits.</summary>
    public static BannerProgress Progress(CollectionView view, bool known, IFormatProvider culture)
    {
        ArgumentNullException.ThrowIfNull(view);
        return DisplayRows.Progress(view.Summary.CompleteSets, view.Summary.Sets, known, culture);
    }

    /// <summary>R-960 to R-962: the same sets as the summary.</summary>
    public static FilterShare Share(CollectionView view, bool known, IReadOnlySet<uint> listed, IFormatProvider culture)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(listed);
        var kept = view.Entries.Where(e => !e.Excluded && e.Followed && e.Progress.Completion != CompletionState.NotApplicable && listed.Contains(e.Set.SetId)).ToList();
        return DisplayRows.Share(known ? kept.Count(e => e.Progress.Completion == CompletionState.Complete) : null, kept.Count, view.Summary.Sets, culture);
    }

    /// <summary>R-284. <paramref name="unread"/>: ownership sources not read yet, already named, or null.</summary>
    public static IReadOnlyList<Notice> Notices(CollectionView view, bool known, string? unread, Language language)
    {
        ArgumentNullException.ThrowIfNull(view);
        var s = view.Summary;
        var notices = new List<Notice>();
        if (known)
        {
            // R-365: the completed outfits are in the progress bar.
            if (!string.IsNullOrEmpty(unread))
            {
                notices.Add(new Notice(Loc.Format(language, Text.NotYetRead, unread), true));
            }
        }
        else
        {
            notices.Add(new Notice(Loc.Get(language, Text.NoCharacterOutfits), false));
        }

        return notices;
    }

    /// <summary>R-921: how many pieces, not how many are owned.</summary>
    public static SetRow Unfollowed(SetRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return !row.Followed ? row : row with { Followed = false, ToStore = 0, Pieces = row.Pieces[(row.Pieces.IndexOf('/', StringComparison.Ordinal) + 1)..] };
    }

    /// <summary>R-286: the selected set while it exists in the view, filtered out or not.</summary>
    public static SetEntry? Selected(CollectionView view, uint setId)
    {
        ArgumentNullException.ThrowIfNull(view);
        return setId == 0 ? null : view.Entries.FirstOrDefault(e => e.Set.SetId == setId);
    }

    /// <summary>R-286.</summary>
    public static SetDetail Detail(SetEntry entry, bool known, Func<uint, uint> icon, Func<CompletionState, string> stateLabel, Func<SetSource, string> describe, Language language)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(icon);
        ArgumentNullException.ThrowIfNull(stateLabel);
        ArgumentNullException.ThrowIfNull(describe);
        var p = entry.Progress;
        var stored = p.Pieces.Count(piece => piece.Counting == PieceCounting.ExcludedArmoire);
        var toStore = known && p.ToStore > 0 ? Loc.Format(language, Text.ToStoreCount, p.ToStore) : null;
        var sources = string.Join("; ", entry.Sources.Select(describe));
        return new SetDetail(entry.Set.Name, icon(entry.Set.SetId), Loc.Format(language, Text.SetDetail, stateLabel(p.Completion), p.Acquired + stored, p.Total + stored), toStore, sources); // R-376
    }

    /// <summary>R-286, I-273: one line per piece, in the set order.</summary>
    public static IReadOnlyList<PieceRow> Pieces(SetEntry entry, Func<uint, uint> icon, Func<uint, bool>? isWished = null)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(icon);
        return
        [
            .. entry.Progress.Pieces.Select(p => new PieceRow(p.Piece.ItemId, icon(p.Piece.ItemId), p.Piece.Name, p.Piece.Slot, p.State, p.Counting)
            {
                Wish = isWished is null ? WishState.None : PieceWishes.PieceState(p, isWished), // R-303
            }),
        ];
    }
}
