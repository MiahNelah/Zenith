using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F37")]
public sealed class NativePolish8Tests
{
    [Fact]
    [Trait("Spec", "R-371")]
    public void Cards_plan_four_digits_and_five_stars()
    {
        Assert.Equal("0000 ★★★★★", DisplayRows.WidestNumber(CollectibleKind.TripleTriadCard));
        Assert.Equal("0000", DisplayRows.WidestNumber(CollectibleKind.BlueMagic));
    }

    [Fact]
    [Trait("Spec", "R-371")]
    public void Estimate_sums_the_glyphs()
        => Assert.Equal((4 * 8) + 4 + (5 * 14) + 6, DisplayRows.EstimateWidth("0000 ★★★★★"));

    [Fact]
    [Trait("Spec", "R-372")]
    public void Warnings_come_first_in_their_order()
    {
        Notice[] notices = [new("a", false), new("b", true), new("c", false), new("d", true)];
        Assert.Equal(["b", "d", "a", "c"], DisplayRows.BannerNotices(notices).Select(n => n.Text));
    }

    [Fact]
    [Trait("Spec", "R-376")]
    public void Armoire_pieces_count_as_obtained_in_the_display()
    {
        var entry = OutfitData.Set(1, "A", false,
            OutfitData.Piece(10, PieceState.InArmoire, PieceCounting.ExcludedArmoire),
            OutfitData.Piece(11, PieceState.InArmoire, PieceCounting.ExcludedArmoire));
        Assert.Equal("2/2", OutfitRows.PieceCount(entry.Progress));
    }

    [Fact]
    [Trait("Spec", "R-376")]
    public void Set_rows_use_the_display_count()
    {
        var view = OutfitData.View(OutfitData.Set(1, "A", false,
            OutfitData.Piece(10, PieceState.InArmoire, PieceCounting.ExcludedArmoire),
            OutfitData.Piece(11, PieceState.Missing)));
        Assert.Equal("1/2", Assert.Single(OutfitData.Rows(view, Gender.Female)).Pieces);
    }

    [Property]
    [Trait("Spec", "R-372")]
    public bool Banner_notices_keep_every_notice(bool[] warnings)
    {
        var notices = warnings.Select((w, i) => new Notice(i.ToString(System.Globalization.CultureInfo.InvariantCulture), w)).ToList();
        var shown = DisplayRows.BannerNotices(notices);
        return shown.Count == notices.Count && shown.ToHashSet().SetEquals(notices)
               && shown.SkipWhile(n => n.Warning).All(n => !n.Warning);
    }

    [Property]
    [Trait("Spec", "R-371")]
    public bool Estimate_grows_with_the_text(string text)
        => DisplayRows.EstimateWidth((text ?? string.Empty) + "0") > DisplayRows.EstimateWidth(text ?? string.Empty);

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-376")]
    public void Gender_excluded_pieces_stay_out_of_the_count()
    {
        var entry = OutfitData.Set(1, "A", false,
            OutfitData.Piece(10, PieceState.InDresser),
            OutfitData.Piece(11, PieceState.Missing, PieceCounting.ExcludedGender));
        Assert.Equal("1/1", OutfitRows.PieceCount(entry.Progress));
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-376")]
    public void Counted_pieces_are_unchanged()
    {
        var entry = OutfitData.Set(1, "A", false, OutfitData.Piece(10, PieceState.InDresser), OutfitData.Piece(11, PieceState.Missing));
        Assert.Equal("1/2", OutfitRows.PieceCount(entry.Progress));
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-376")]
    public void No_piece_is_zero_over_zero()
        => Assert.Equal("0/0", OutfitRows.PieceCount(OutfitData.Set(1, "A", false).Progress));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-372")]
    public void No_notice_no_line()
        => Assert.Empty(DisplayRows.BannerNotices([]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-371")]
    public void Empty_text_is_only_the_padding()
        => Assert.Equal(6, DisplayRows.EstimateWidth(string.Empty));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-371")]
    public void Every_kind_has_room_for_four_digits()
    {
        foreach (var kind in Enum.GetValues<CollectibleKind>())
        {
            Assert.StartsWith("0000", DisplayRows.WidestNumber(kind), StringComparison.Ordinal);
        }
    }
}
