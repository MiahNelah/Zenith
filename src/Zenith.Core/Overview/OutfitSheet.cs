using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Outfits;

namespace Zenith.Core.Overview;

/// <summary>R-1462: the pages of the sheet of an outfit.</summary>
public enum OutfitPart
{
    Pieces,
    Sources,
}

/// <summary>Spec F156: the sheet of an outfit.</summary>
public static class OutfitSheet
{
    /// <summary>R-1461.</summary>
    /// <param name="known">With a character, and outfits that are followed.</param>
    /// <param name="state">What its completion is called.</param>
    public static IReadOnlyList<QuestInfoRow> Fixed(SetEntry entry, bool known, Func<CompletionState, string> state, Language language)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(state);
        if (!known)
        {
            return [];
        }

        var progress = entry.Progress;
        var pieces = new QuestInfoRow(Loc.Get(language, Text.ColumnPieces), OutfitRows.PieceCount(progress));
        var label = Loc.Get(language, Text.ColumnStatus);
        return
        [
            entry.Followed
                ? new QuestInfoRow(label, state(progress.Completion)) { Tint = TintOf(progress.Completion), Beside = pieces }
                : new QuestInfoRow(label, Loc.Get(language, Text.CraftUntracked)) { Beside = pieces }, // R-1121
            .. progress.ToStore > 0
                ? (QuestInfoRow[])[new QuestInfoRow(Loc.Get(language, Text.PieceShortToStore), progress.ToStore.ToString(System.Globalization.CultureInfo.InvariantCulture)) { Near = true, Tooltip = Loc.Format(language, Text.ToStoreTooltip, progress.ToStore) }]
                : [],
        ];
    }

    /// <summary>R-1463; the title first.</summary>
    /// <param name="known">As for <see cref="Fixed"/>.</param>
    public static IReadOnlyList<QuestInfoRow> Pieces(string name, IReadOnlyList<PieceRow> pieces, bool known, Language language)
    {
        ArgumentNullException.ThrowIfNull(pieces);
        return
        [
            new QuestInfoRow(name) { IsHeader = true },
            .. pieces.Count == 0 ? [] : InfoTable.Section(
                string.Empty,
                [new(Text.ColumnPiece, 0f, true), new(Text.ColumnSlot, 0.45f), new(Text.InfoLevel, 0.6f), new(Text.ColumnItemLevel, 0.68f), new(Text.ColumnDyes, 0.76f), new(Text.ColumnStatus, 0.84f)] /* R-1664 */,
                [.. pieces.Select(p => (new QuestInfoRow(string.Empty, p.Name)
                {
                    Name = p.Name,
                    Icon = p.Icon,
                    ItemId = p.ItemId,
                    Inside = new InfoTarget(InfoKind.Item, p.ItemId),
                    Wish = p.Wish,
                    Tint = known && p.Counting == PieceCounting.Counted ? TintOf(p.State) : null,
                }, (IReadOnlyList<InfoCell>)[new InfoCell(p.Name, p.Icon), new InfoCell(Loc.Get(language, Armours.SlotLabel(p.Slot))), Number(p.Item?.Wear), Number(p.Item?.Level), Number(p.Item is { } dyed ? DyesOf(dyed.Traits) : 0), new InfoCell(known ? PieceTexts.Of(p.State, language) : string.Empty)]))],
                language),
        ];
    }

    private static InfoCell Number(int? value) => new(value is > 0 and var known ? known.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty);

    private static int DyesOf(ItemTraits traits) => traits.HasFlag(ItemTraits.TwoDyes) ? 2 : traits.HasFlag(ItemTraits.Dye) ? 1 : 0;

    private static RowStatus? TintOf(CompletionState state) => state switch
    {
        CompletionState.Complete => RowStatus.Owned,
        CompletionState.InProgress => RowStatus.Available,
        CompletionState.NotStarted => RowStatus.Missing,
        _ => null,
    };

    private static RowStatus TintOf(PieceState state) => state switch
    {
        PieceState.Registered or PieceState.InDresser or PieceState.InArmoire => RowStatus.Owned,
        PieceState.Missing => RowStatus.Missing,
        _ => RowStatus.Available,
    };
}
