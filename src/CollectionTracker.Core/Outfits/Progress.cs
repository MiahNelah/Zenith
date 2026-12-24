namespace CollectionTracker.Core.Outfits;

public enum ArmoirePolicy : byte
{
    CountAsAcquired,
    Exclude,
}

public enum OppositeGenderPolicy : byte
{
    Include,
    Exclude,
}

public sealed record ProgressOptions(
    ArmoirePolicy Armoire = ArmoirePolicy.CountAsAcquired,
    OppositeGenderPolicy OppositeGender = OppositeGenderPolicy.Include,
    Gender? Character = null)
{
    public static ProgressOptions Default { get; } = new();
}

public enum PieceCounting : byte
{
    Counted,
    ExcludedArmoire,
    ExcludedGender,
}

public enum CompletionState : byte
{
    NotStarted,
    InProgress,
    Complete,
    NotApplicable,
}

public sealed record PieceProgress(OutfitPiece Piece, PieceState State, PieceCounting Counting, bool IsAcquired);

public sealed record SetProgress(
    OutfitSet Set,
    IReadOnlyList<PieceProgress> Pieces,
    int Total,
    int Acquired,
    int Owned,
    CompletionState Completion)
{
    /// <summary>acquired / total in [0, 1]; 1 for a complete set without counted pieces, 0 when not applicable.</summary>
    public double Ratio => Total > 0 ? (double)Acquired / Total : Completion == CompletionState.Complete ? 1 : 0;

    /// <summary>R-36: counted pieces owned but not yet in the glamour dresser or armoire.</summary>
    public int ToStore => Pieces.Count(p => p.Counting == PieceCounting.Counted
                                            && p.State is PieceState.InInventory or PieceState.InSaddlebag or PieceState.InRetainer);
}

/// <summary>Spec F4, F5, F6 (piece level).</summary>
public static class SetProgressCalculator
{
    public static SetProgress Compute(OutfitSet set, OwnershipResolver resolver, OwnershipSnapshot ownership, ProgressOptions options)
    {
        ArgumentNullException.ThrowIfNull(set);
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(ownership);
        ArgumentNullException.ThrowIfNull(options);

        var pieces = new List<PieceProgress>(set.Pieces.Count);
        int total = 0, acquired = 0, owned = 0;
        var anyArmoireExcluded = false;

        foreach (var piece in set.Pieces)
        {
            var state = resolver.Resolve(set, piece, ownership);
            var counting = Counting(piece, state, options);
            var isAcquired = state is PieceState.Registered or PieceState.InDresser or PieceState.InOtherSet // R-35, R-320
                || (state == PieceState.InArmoire && options.Armoire == ArmoirePolicy.CountAsAcquired);

            if (counting == PieceCounting.Counted)
            {
                total++;
                acquired += isAcquired ? 1 : 0;
                owned += state != PieceState.Missing ? 1 : 0;
            }
            else
            {
                anyArmoireExcluded |= counting == PieceCounting.ExcludedArmoire;
            }

            pieces.Add(new PieceProgress(piece, state, counting, isAcquired));
        }

        var completion = total == 0
            ? anyArmoireExcluded ? CompletionState.Complete : CompletionState.NotApplicable // R-31, R-32
            : acquired == total ? CompletionState.Complete                                    // R-30
            : owned == 0 ? CompletionState.NotStarted                                         // R-33
            : CompletionState.InProgress;                                                     // R-34

        return new SetProgress(set, pieces, total, acquired, owned, completion);
    }

    private static PieceCounting Counting(OutfitPiece piece, PieceState state, ProgressOptions options)
    {
        if (options.OppositeGender == OppositeGenderPolicy.Exclude && GenderRules.IsOppositeGender(piece.Restriction, options.Character))
        {
            return PieceCounting.ExcludedGender; // R-51 (wins over armoire)
        }

        return state == PieceState.InArmoire && options.Armoire == ArmoirePolicy.Exclude
            ? PieceCounting.ExcludedArmoire // R-41
            : PieceCounting.Counted;
    }
}
