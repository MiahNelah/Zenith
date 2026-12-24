using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

internal static class OutfitData
{
    public static uint Icon(uint id) => 1000 + id;

    public static PieceProgress Piece(uint item, PieceState state, PieceCounting counting = PieceCounting.Counted, EquipSlot slot = EquipSlot.Body)
        => new(new OutfitPiece(item, $"Piece{item}", slot, GenderRestriction.Unisex), state, counting,
            counting == PieceCounting.Counted && state is PieceState.Registered or PieceState.InDresser or PieceState.InArmoire);

    /// <summary>A set whose completion follows its counted pieces; ids 3, 6… have no known expansion.</summary>
    public static SetEntry Set(uint id, string name, bool excluded = false, params PieceProgress[] pieces)
    {
        var counted = pieces.Where(p => p.Counting == PieceCounting.Counted).ToList();
        var acquired = counted.Count(p => p.IsAcquired);
        var completion = counted.Count == 0 ? CompletionState.NotApplicable
            : acquired == counted.Count ? CompletionState.Complete
            : acquired == 0 ? CompletionState.NotStarted
            : CompletionState.InProgress;
        var set = new OutfitSet(id, name, [.. pieces.Select(p => p.Piece)]);
        return new SetEntry(new SetProgress(set, pieces, counted.Count, acquired, acquired, completion), SetGender.Unisex,
            id % 2 == 0 ? [new SetSource("Quest", $"q{id}")] : [], excluded);
    }

    public static CollectionView View(params SetEntry[] entries)
    {
        var counted = entries.Where(e => !e.Excluded && e.Progress.Completion != CompletionState.NotApplicable).ToList();
        return new CollectionView(entries,
            new CollectionSummary(counted.Count, counted.Count(e => e.Progress.Completion == CompletionState.Complete), counted.Sum(e => e.Progress.Total), counted.Sum(e => e.Progress.Acquired)),
            ["Quest"], entries.Count(e => e.Excluded));
    }

    public static int? ExpansionOf(uint setId) => setId % 3 == 0 ? null : (int)(setId % 3);

    public static IReadOnlyList<SetRow> Rows(CollectionView view, Gender? character, SetRowOptions? options = null)
        => OutfitRows.Sets(view, SetQuery.Neutral, character, Icon, options);

    public static string State(CompletionState state) => state.ToString();
}

[Trait("Feature", "F28")]
public sealed class NativeOutfitsTests
{
    [Fact]
    [Trait("Spec", "R-285")]
    public void Set_rows_show_pieces_to_store_state_and_wish()
    {
        var view = OutfitData.View(
            OutfitData.Set(1, "A", false, OutfitData.Piece(10, PieceState.InDresser), OutfitData.Piece(11, PieceState.InInventory), OutfitData.Piece(12, PieceState.Missing)),
            OutfitData.Set(2, "B", false, OutfitData.Piece(20, PieceState.Registered)));
        var rows = OutfitData.Rows(view, Gender.Female, new SetRowOptions(IsWished: id => id == 12)); // R-303: wishes are pieces
        Assert.Equal(
            [
                new SetRow(1, 1001, "A", "1/3", 1, CompletionState.InProgress, WishState.On),
                new SetRow(2, 1002, "B", "1/1", 0, CompletionState.Complete, WishState.None),
            ],
            rows);
    }

    [Fact]
    [Trait("Spec", "R-283")]
    public void Summary_counts_completed_sets()
    {
        var view = OutfitData.View(OutfitData.Set(1, "A", false, OutfitData.Piece(10, PieceState.Missing)), OutfitData.Set(2, "B", false, OutfitData.Piece(20, PieceState.InDresser)));
        Assert.Null(OutfitRows.Summary(view, known: true, Language.English)); // R-357: the "completed outfits" notice says it
        Assert.Equal("2 in total", OutfitRows.Summary(view, known: false, Language.English));
    }

    [Fact]
    [Trait("Spec", "R-284")]
    public void Banner_with_character()
    {
        var view = OutfitData.View(OutfitData.Set(1, "A", false, OutfitData.Piece(10, PieceState.InDresser)), OutfitData.Set(2, "B", true, OutfitData.Piece(20, PieceState.Missing)));
        Assert.Equal(
            [
                // R-365: the completed outfits are in the progress bar, no longer a notice.
                new Notice(Loc.Format(Language.English, Text.NotYetRead, "Armoire"), true),
            ],
            OutfitRows.Notices(view, known: true, "Armoire", Language.English));
    }

    [Fact]
    [Trait("Spec", "R-286")]
    public void Detail_and_pieces_of_the_selected_set()
    {
        var entry = OutfitData.Set(2, "B", false,
            OutfitData.Piece(20, PieceState.InDresser, slot: EquipSlot.Head),
            OutfitData.Piece(21, PieceState.InSaddlebag, slot: EquipSlot.Legs),
            OutfitData.Piece(22, PieceState.Missing, PieceCounting.ExcludedGender, EquipSlot.Feet));
        var view = OutfitData.View(OutfitData.Set(1, "A", false, OutfitData.Piece(10, PieceState.Missing)), entry);

        var selected = OutfitRows.Selected(view, 2);
        Assert.Same(entry, selected);
        var detail = OutfitRows.Detail(selected!, true, OutfitData.Icon, OutfitData.State, DisplayData.Describe, Language.English);
        Assert.Equal(new SetDetail("B", 1002, Loc.Format(Language.English, Text.SetDetail, "InProgress", 1, 2), Loc.Format(Language.English, Text.ToStoreCount, 1), "Quest:q2"), detail);
        Assert.Equal(
            [
                new PieceRow(20, 1020, "Piece20", EquipSlot.Head, PieceState.InDresser, PieceCounting.Counted),
                new PieceRow(21, 1021, "Piece21", EquipSlot.Legs, PieceState.InSaddlebag, PieceCounting.Counted),
                new PieceRow(22, 1022, "Piece22", EquipSlot.Feet, PieceState.Missing, PieceCounting.ExcludedGender),
            ],
            OutfitRows.Pieces(selected!, OutfitData.Icon));
    }

    [Property]
    [Trait("Spec", "I-273")]
    public bool Set_rows_match_the_query_and_the_expansion(byte[] seeds, bool known, byte filter)
    {
        var entries = (seeds ?? []).Select((b, i) => OutfitData.Set((uint)i + 1, $"s{b % 5}", b % 7 == 0,
            [.. Enumerable.Range(0, (b % 3) + 1).Select(k => OutfitData.Piece((uint)((i * 10) + k), (PieceState)((b + k) % 8)))])).ToArray();
        var view = OutfitData.View(entries);
        var character = known ? Gender.Male : (Gender?)null;
        var query = new SetQuery(filter % 2 == 0 ? "s1" : null, Sort: (SetSortOrder)(filter % 3), Descending: filter % 5 == 0);
        var choice = filter % 4 == 0 ? ExpansionChoice.Any : ExpansionChoice.Of(filter % 4 == 3 ? null : filter % 4);
        var rows = OutfitRows.Sets(view, query, character, OutfitData.Icon, new SetRowOptions(OutfitData.ExpansionOf, choice));
        var expected = SetQueryEngine.Apply(view.Entries, query, character)
            .Where(e => choice.All || OutfitData.ExpansionOf(e.Set.SetId) == choice.Expansion);
        return rows.Select(r => r.SetId).SequenceEqual(expected.Select(e => e.Set.SetId))
               && view.Entries.All(e => OutfitRows.Pieces(e, OutfitData.Icon).Select(p => p.ItemId).SequenceEqual(e.Set.Pieces.Select(p => p.ItemId)));
    }
}

[Trait("Feature", "F28")]
[Trait("Category", "Adversarial")]
public sealed class NativeOutfitsAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-285")]
    public void Without_character_nothing_is_to_store_and_no_set_is_obtained()
    {
        var view = OutfitData.View(OutfitData.Set(1, "A", false, OutfitData.Piece(10, PieceState.InDresser), OutfitData.Piece(11, PieceState.InRetainer)),
            OutfitData.Set(2, "B", false, OutfitData.Piece(20, PieceState.InDresser)));
        var rows = OutfitData.Rows(view, null, new SetRowOptions(IsWished: _ => false));
        Assert.All(rows, r => Assert.Equal(0, r.ToStore));
        Assert.All(rows, r => Assert.Equal(WishState.None, r.Wish)); // R-303: no missing piece, no box
    }

    [Fact]
    [Trait("Spec", "R-286")]
    public void A_selection_filtered_out_stays_but_an_unknown_one_is_none()
    {
        var view = OutfitData.View(OutfitData.Set(1, "A", false, OutfitData.Piece(10, PieceState.Missing)));
        Assert.Empty(OutfitRows.Sets(view, new SetQuery("zzz"), Gender.Male, OutfitData.Icon, null));
        Assert.NotNull(OutfitRows.Selected(view, 1));
        Assert.Null(OutfitRows.Selected(view, 0));
        Assert.Null(OutfitRows.Selected(view, 99));
    }

    [Fact]
    [Trait("Spec", "R-286")]
    public void No_store_line_without_character_or_without_pieces_to_store()
    {
        var entry = OutfitData.Set(1, "A", false, OutfitData.Piece(10, PieceState.InInventory));
        Assert.Null(OutfitRows.Detail(entry, false, OutfitData.Icon, OutfitData.State, DisplayData.Describe, Language.English).ToStore);
        var stored = OutfitData.Set(3, "C", false, OutfitData.Piece(30, PieceState.InDresser));
        Assert.Null(OutfitRows.Detail(stored, true, OutfitData.Icon, OutfitData.State, DisplayData.Describe, Language.English).ToStore);
    }

    [Fact]
    [Trait("Spec", "R-286")]
    public void Excluded_pieces_are_not_to_store()
    {
        var entry = OutfitData.Set(1, "A", false, OutfitData.Piece(10, PieceState.InInventory, PieceCounting.ExcludedArmoire), OutfitData.Piece(11, PieceState.Missing));
        Assert.Null(OutfitRows.Detail(entry, true, OutfitData.Icon, OutfitData.State, DisplayData.Describe, Language.English).ToStore);
        Assert.Equal(0, Assert.Single(OutfitData.Rows(OutfitData.View(entry), Gender.Male)).ToStore);
    }

    [Fact]
    [Trait("Spec", "R-284")]
    public void Without_character_the_banner_says_so_and_ignores_unread_sources()
    {
        var view = OutfitData.View(OutfitData.Set(1, "A", false, OutfitData.Piece(10, PieceState.Missing)));
        Assert.Equal([new Notice(Loc.Get(Language.French, Text.NoCharacterOutfits), false)], OutfitRows.Notices(view, known: false, "Bahut", Language.French));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [Trait("Spec", "R-284")]
    public void No_unread_sources_no_warning(string? unread)
    {
        var view = OutfitData.View(OutfitData.Set(1, "A", false, OutfitData.Piece(10, PieceState.Missing)));
        Assert.DoesNotContain(OutfitRows.Notices(view, known: true, unread, Language.English), n => n.Warning);
    }

    [Fact]
    [Trait("Spec", "R-283")]
    public void Not_applicable_and_excluded_sets_are_not_listed_nor_counted()
    {
        var view = OutfitData.View(
            OutfitData.Set(1, "A", false, OutfitData.Piece(10, PieceState.Missing, PieceCounting.ExcludedGender)),
            OutfitData.Set(2, "B", true, OutfitData.Piece(20, PieceState.InDresser)),
            OutfitData.Set(4, "C", false, OutfitData.Piece(40, PieceState.InDresser)));
        Assert.Equal(new BannerProgress(1f, "1 / 1"), OutfitRows.Progress(view, true, System.Globalization.CultureInfo.InvariantCulture)); // R-365
        Assert.DoesNotContain(OutfitData.Rows(view, Gender.Male), r => r.SetId == 2);
    }

    [Fact]
    [Trait("Spec", "R-285")]
    public void Expansion_choices_follow_the_listed_sets()
    {
        var view = OutfitData.View(
            OutfitData.Set(3, "A", false, OutfitData.Piece(30, PieceState.Missing)),
            OutfitData.Set(2, "B", false, OutfitData.Piece(20, PieceState.Missing)),
            OutfitData.Set(1, "C", true, OutfitData.Piece(10, PieceState.Missing)));
        Assert.Equal([ExpansionChoice.Any, ExpansionChoice.Of(2), ExpansionChoice.Of(null)], OutfitRows.ExpansionChoices(view, OutfitData.ExpansionOf));
    }
}
