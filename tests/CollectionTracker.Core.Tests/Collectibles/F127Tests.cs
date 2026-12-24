using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F127")]
public sealed class F127Tests
{
    private static readonly UseSeller Rowena = new("Rowena", "Mor Dhona", new InfoTarget(InfoKind.Merchant, 7));

    private static ItemUse Exchange(uint item, UseSeller? seller) => new(UseKind.Exchange, item, string.Empty, 5) { Seller = seller };

    private static IReadOnlyList<QuestInfoRow> Rows(params ItemUse[] uses) => ItemUses.Rows(F63Data.Item(1), uses, id => F63Data.Item(id), Language.French);

    [Theory]
    [Trait("Spec", "R-1290")]
    [InlineData(100u, true, false)] // currency
    [InlineData(82u, false, false)] // gardening
    [InlineData(55u, false, false)] // dye
    [InlineData(58u, false, false)] // materia
    [InlineData(83u, true, false)] // demimateria
    [InlineData(57u, false, false)]
    [InlineData(64u, false, false)]
    [InlineData(73u, false, false)]
    [InlineData(76u, false, false)]
    [InlineData(78u, false, false)]
    [InlineData(79u, false, false)]
    [InlineData(95u, false, false)]
    [InlineData(62u, false, true)] // soul crystal
    [InlineData(33u, true, false)] // bait, R-1310
    [InlineData(48u, true, true)] // stone
    [InlineData(61u, true, true)] // miscellany
    public void Uses_and_spots_by_type(uint type, bool uses, bool spots)
    {
        var pages = InfoPages.Of(InfoKind.Item, type, spots: true);
        Assert.Equal((uses, spots), (pages.Contains(InfoPage.Uses), pages.Contains(InfoPage.Spots)));
    }

    [Property]
    [Trait("Spec", "R-1290")]
    [Trait("Category", "Adversarial")]
    public bool A_coffer_has_no_spots_but_a_treasure_map_keeps_them(byte type)
        => !InfoPages.Of(InfoKind.Item, type, spots: true, coffer: true).Contains(InfoPage.Spots)
           && InfoPages.Of(InfoKind.Item, type, spots: true, hunt: true, coffer: true).Contains(InfoPage.Spots);

    [Fact]
    [Trait("Spec", "R-1291")]
    public void A_seed_tells_what_it_gives()
    {
        Assert.Contains(InfoPage.Harvest, InfoPages.Of(InfoKind.Item, 82, grows: true));
        Assert.DoesNotContain(InfoPage.Harvest, InfoPages.Of(InfoKind.Item, 82));
        Assert.Equal(InfoKind.Use, InfoPages.Shown(new InfoTarget(InfoKind.Item, 5), InfoPage.Harvest).Kind);
    }

    [Fact]
    [Trait("Spec", "R-1296")]
    [Trait("Category", "Adversarial")]
    public void Each_seller_has_a_section_and_the_unknown_ones_are_last()
    {
        var rows = Rows(Exchange(2, null), Exchange(3, Rowena), Exchange(2, new UseSeller("Rowena", "Idyllée", new InfoTarget(InfoKind.Merchant, 8))), Exchange(4, Rowena));
        var titles = rows.Skip(1).Where(r => r.IsHeader).ToList();
        Assert.Equal(["Échange - Rowena (Mor Dhona)", "Échange - Rowena (Idyllée)", "Échange"], titles.Select(t => t.Label));
        Assert.Equal([7u, 8u, null], titles.Select(t => t.Inside?.Id));
        Assert.True(InfoParts.Of(titles[0]).Place);
        Assert.False(InfoParts.Of(titles[2]).Place);
    }

    [Fact]
    [Trait("Spec", "R-1294")]
    [Trait("Category", "Adversarial")]
    public void No_exchange_is_left_out_of_the_search()
    {
        var rows = Rows([.. Enumerable.Range(2, 1000).Select(i => Exchange((uint)i, Rowena))]);
        Assert.Equal(1000, rows.Count(r => r.ItemId > 1));
    }

    [Fact]
    [Trait("Spec", "R-1296")]
    [Trait("Category", "Adversarial")]
    public void A_hidden_seller_is_not_named_by_his_title()
    {
        var hidden = Spoilers.MaskedHeading(Rows(Exchange(2, Rowena))[1]);
        Assert.DoesNotContain("Rowena", hidden.Label, StringComparison.Ordinal);
        Assert.True(hidden is { Inside: null, Place: null, IsHeader: true });
    }

    [Fact]
    [Trait("Spec", "R-1297")]
    [Trait("Category", "Adversarial")]
    public void Hidden_lines_leave_with_their_title()
    {
        static QuestInfoRow Title(string text) => new(text) { IsHeader = true };
        QuestInfoRow[] rows = [Title("Carte"), Title("Quête"), new("", Spoilers.Mask), Title("Récolte"), new("", "Point"), new("", Spoilers.Mask) { Cells = [new InfoCell("Lieu")] }];
        Assert.Equal(["Carte", "Récolte"], Spoilers.WithoutMasked(rows).Where(r => r.IsHeader).Select(r => r.Label));
        Assert.Equal(2, Spoilers.WithoutMasked(rows).Count(r => !r.IsHeader));
        Assert.Equal(["Carte"], Spoilers.WithoutMasked(rows[..3]).Select(r => r.Label));
        Assert.Empty(Spoilers.WithoutMasked([]));
    }

    [Property]
    [Trait("Spec", "R-1300")]
    [Trait("Category", "Adversarial")]
    public bool A_text_keeps_all_its_letters(string? text, byte width)
    {
        static string Letters(string value) => string.Concat(value.Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c) && c is not ('\u2028' or '\u2029' or '\u0085')));
        return Letters(string.Concat(InfoTable.Wrap(text ?? string.Empty, t => t.Length * 7f, width))) == Letters(text ?? string.Empty);
    }

    [Theory]
    [Trait("Spec", "R-1300")]
    [Trait("Category", "Adversarial")]
    [InlineData("un deux trois", 8, new[] { "un deux", "trois" })]
    [InlineData("あいうえおかき", 3, new[] { "あいう", "えおか", "き" })]
    [InlineData("a\r\n\nb", 9, new[] { "a", "b" })]
    [InlineData("  ", 9, new string[0])]
    [InlineData("abc", 0, new[] { "a", "b", "c" })]
    public void A_text_is_cut_to_the_page(string text, int letters, string[] lines) => Assert.Equal(lines, InfoTable.Wrap(text, t => t.Length, letters));

    [Fact]
    [Trait("Spec", "R-1300")]
    public void A_page_shows_a_long_text_on_several_lines()
    {
        var rows = InfoTable.Fit([new QuestInfoRow("Titre") { IsHeader = true }, new QuestInfoRow("", "un deux trois") { Wraps = true }], t => t.Length * 10f, 80f);
        Assert.Equal(["", "un deux", "trois"], rows.Select(r => r.Value));
        Assert.True(rows[1].Compact);
    }
}
