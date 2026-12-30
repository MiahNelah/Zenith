using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Outfits;
using Zenith.Core.Overview;
using FsCheck.Xunit;

namespace Zenith.Core.Tests.Overview;

[Trait("Feature", "F156")]
public sealed class F156Tests
{
    private static readonly PieceProgress[] Mixed =
    [
        OutfitData.Piece(10, PieceState.InDresser), OutfitData.Piece(11, PieceState.InInventory), OutfitData.Piece(12, PieceState.Missing),
        OutfitData.Piece(13, PieceState.InOtherSet), OutfitData.Piece(14, PieceState.Missing, PieceCounting.ExcludedGender),
    ];

    private static IReadOnlyList<QuestInfoRow> Rows(SetEntry entry, bool known = true, Func<uint, bool>? wished = null, Language language = Language.French)
        => OutfitSheet.Pieces(entry.Set.Name, OutfitRows.Pieces(entry, OutfitData.Icon, wished), known, language);

    private static IReadOnlyList<QuestInfoRow> Top(SetEntry entry, bool known = true) => OutfitSheet.Fixed(entry, known, OutfitData.State, Language.French);

    [Fact]
    [Trait("Spec", "R-1463")]
    public void The_pieces_are_a_table()
    {
        var rows = Rows(OutfitData.Set(1, "Tenue", false, Mixed));
        Assert.Equal(("Tenue", true), (rows[0].Label, rows[0].IsHeader));
        Assert.Equal(["Pièce", "Emplacement", "État"], rows[1].Cells!.Select(c => c.Text));
        Assert.Equal(["Piece10", "Piece11", "Piece12", "Piece13", "Piece14"], rows.Skip(2).Select(r => r.Cells![0].Text));
        Assert.Equal(["Coiffeuse", "Coiffeuse"], [rows[2].Cells![2].Text, rows[5].Cells![2].Text]);
        Assert.All(rows.Skip(2), r => Assert.Equal((new InfoTarget(InfoKind.Item, r.ItemId), r.Value), (r.Inside, r.Name)));
    }

    [Fact]
    [Trait("Spec", "R-1463")]
    [Trait("Category", "Adversarial")]
    public void Only_what_counts_has_a_colour()
        => Assert.Equal([RowStatus.Owned, RowStatus.Available, RowStatus.Missing, RowStatus.Available, null], Rows(OutfitData.Set(1, "Tenue", false, Mixed)).Skip(2).Select(r => r.Tint));

    [Fact]
    [Trait("Spec", "R-1463")]
    [Trait("Category", "Adversarial")]
    public void Without_character_nothing_is_said_of_the_pieces()
    {
        var rows = Rows(OutfitData.Set(1, "Tenue", false, Mixed), false);
        Assert.All(rows.Skip(2), r => Assert.Null(r.Tint));
        Assert.All(rows.Skip(1), r => Assert.Equal(2, r.Cells!.Count)); // no empty column
        Assert.Empty(Top(OutfitData.Set(1, "Tenue", false, Mixed), false));
    }

    [Fact]
    [Trait("Spec", "R-1463")]
    [Trait("Category", "Adversarial")]
    public void A_star_only_for_what_is_missing_or_wished()
    {
        var entry = OutfitData.Set(1, "Tenue", false, Mixed[..3]);
        Assert.Equal([WishState.On, WishState.Off], Rows(entry, true, id => id == 10).Skip(2).Select(r => r.Wish).Where(w => w != WishState.None).Take(2));
        Assert.All(Rows(entry), r => Assert.Equal(WishState.None, r.Wish)); // no list
    }

    [Fact]
    [Trait("Spec", "R-1463")]
    [Trait("Category", "Adversarial")]
    public void An_outfit_without_piece_has_no_table() => Assert.Single(Rows(OutfitData.Set(1, "Vide")));

    [Fact]
    [Trait("Spec", "R-1463")]
    [Trait("Category", "Adversarial")]
    public void The_star_takes_its_place_from_the_columns()
    {
        var entry = OutfitData.Set(1, "Tenue", false, Mixed[..3]);
        static float End(IReadOnlyList<QuestInfoRow> rows) => InfoTable.Fit(rows, t => t.Length * 7f, 400f).Where(r => r.Cells is not null).Max(r => r.Cells![^1].Left + r.Cells[^1].Room);
        Assert.True(End(Rows(entry, true, _ => false)) <= 400f - 28f);
        Assert.True(End(Rows(entry)) > 400f - 28f);
    }

    [Fact]
    [Trait("Spec", "R-1461")]
    public void The_top_says_the_state_the_pieces_and_what_is_to_store()
    {
        var entry = OutfitData.Set(1, "Tenue", false, Mixed);
        var rows = Top(entry);
        Assert.Equal(("InProgress", RowStatus.Available, "1/4"), (rows[0].Value, rows[0].Tint, rows[0].Beside!.Value));
        Assert.Equal(("À ranger", "1", true), (rows[1].Label, rows[1].Value, rows[1].Near));
    }

    [Fact]
    [Trait("Spec", "R-1461")]
    [Trait("Category", "Adversarial")]
    public void An_outfit_left_out_has_no_state()
    {
        var row = Top(OutfitData.Set(1, "Tenue", false, Mixed) with { Rules = TrackingRule.NewExpansion })[0];
        Assert.Equal(("Non suivi", null), (row.Value, row.Tint));
    }

    [Fact]
    [Trait("Spec", "R-1460")]
    [Trait("Category", "Adversarial")]
    public void The_new_kind_of_page_moves_no_other_one()
    {
        Assert.Equal(25, (int)InfoKind.Outfit); // the map pages keep a kind as a number: a new one goes last
        Assert.Equal(InfoKind.Node, Enum.GetValues<InfoKind>().Max()); // R-2454
        Assert.Equal("4242", InfoIds.Of(new InfoTarget(InfoKind.Outfit, 4242), 4242));
    }

    [Property]
    [Trait("Spec", "R-1463")]
    [Trait("Category", "Adversarial")]
    public bool Every_piece_once_in_its_order(byte[] states, bool known)
    {
        var pieces = (states ?? []).Take(11).Select((s, i) => OutfitData.Piece((uint)i + 1, (PieceState)(s % 8), (PieceCounting)(s % 3), (EquipSlot)(s % 11))).ToArray();
        var entry = OutfitData.Set(1, "Tenue", false, pieces);
        return Enum.GetValues<Language>().All(l => Rows(entry, known, null, l).Where(r => !r.IsHeader).Select(r => r.ItemId).SequenceEqual(pieces.Select(p => p.Piece.ItemId)));
    }
}
