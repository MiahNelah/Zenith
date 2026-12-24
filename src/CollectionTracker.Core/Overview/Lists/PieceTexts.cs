using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;

namespace CollectionTracker.Core.Overview;

/// <summary>Spec R-904: the state of a piece.</summary>
public static class PieceTexts
{
    public static string Of(PieceState state, Language language) => Loc.Get(language, state switch
    {
        PieceState.Registered or PieceState.InDresser or PieceState.InOtherSet => Text.PieceShortDresser,
        PieceState.InArmoire => Text.PieceInArmoire,
        PieceState.InInventory or PieceState.InSaddlebag or PieceState.InRetainer => Text.PieceShortToStore,
        _ => Text.PieceMissing,
    });
}

/// <summary>Spec R-904: the columns of the outfits and of their pieces.</summary>
public static class OutfitColumns
{
    /// <summary>R-921: without state when the outfits are not followed.</summary>
    public static IReadOnlyList<ListColumn> For(IReadOnlyList<ListColumn> columns, bool followed)
        => followed ? columns : [.. columns.Where(c => c.Heading != Text.ColumnStatus)];

    public static IReadOnlyList<ListColumn> Sets { get; } =
    [
        new(ListColumnKind.Name, Text.ColumnOutfit, 110f, 1f),
        new(ListColumnKind.Cell, Text.ColumnPieces, 46f) { Cell = 0 },
        new(ListColumnKind.Status, Text.ColumnStatus, 84f),
    ];

    public static IReadOnlyList<ListColumn> Pieces { get; } =
    [
        new(ListColumnKind.Name, Text.ColumnPiece, 100f, 3f),
        new(ListColumnKind.Cell, Text.ColumnSlot, 78f) { Cell = 0 },
        new(ListColumnKind.Status, Text.ColumnStatus, 66f),
    ];
}
