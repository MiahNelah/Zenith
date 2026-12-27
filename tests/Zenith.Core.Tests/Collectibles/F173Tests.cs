using FsCheck.Xunit;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F173")]
public sealed class F173Tests
{
    private static readonly PortraitPart[] Parts = Enum.GetValues<PortraitPart>();

    [Fact]
    [Trait("Spec", "R-1630")]
    public void The_page_of_the_item_has_all_it_unlocks()
    {
        PortraitGift[] trainer = [new(PortraitPart.PlateDecoration, 726, "Dresseur"), new(PortraitPart.Accent, 382, "Dresseur"), new(PortraitPart.Background, 429, "Dresseur (dynamique)"), new(PortraitPart.Frame, 344, "Dresseur")];
        var rows = PortraitKits.Rows(trainer, Language.French);
        Assert.Equal(["Cadre", "Arrière-plan", "Décoration", "Carte : décor"], rows.Select(r => r.Label));
        Assert.Equal([344u, 100429u, 200382u, 400726u], rows.Select(r => r.Inside!.Id));
        Assert.All(rows, r => Assert.False(r.Scrolls));
    }

    [Fact]
    [Trait("Spec", "R-1630")]
    [Trait("Category", "Adversarial")]
    public void A_kind_is_named_once_and_a_long_list_scrolls()
    {
        var rows = PortraitKits.Rows(Enumerable.Range(172, 12).Select(i => new PortraitGift(PortraitPart.Accent, (uint)i, $"Mythe {i}")), Language.French);
        Assert.Equal(12, rows.Count);
        Assert.Equal("Décoration", rows[0].Label);
        Assert.All(rows.Skip(1), r => Assert.Equal(" ", r.Label));
        Assert.All(rows, r => Assert.True(r.Scrolls));
    }

    [Fact]
    [Trait("Spec", "R-1630")]
    [Trait("Category", "Adversarial")]
    public void The_same_number_in_three_sheets_is_three_things()
    {
        PortraitGift[] plate = [new(PortraitPart.Plate, 77, "Yok Huy"), new(PortraitPart.PlateDecoration, 77, "Yok Huy"), new(PortraitPart.PlateHeader, 77, "Yok Huy")];
        Assert.Equal([300077u, 400077u, 500077u], PortraitKits.Rows(plate, Language.French).Select(r => r.Inside!.Id));
    }

    [Fact]
    [Trait("Spec", "R-1630")]
    [Trait("Category", "Adversarial")]
    public void What_has_no_name_has_no_line_and_twice_the_same_has_one()
        => Assert.Single(PortraitKits.Rows([new(PortraitPart.Frame, 1, " "), new(PortraitPart.Frame, 2, "a"), new(PortraitPart.Frame, 2, "a")], Language.French));

    [Fact]
    [Trait("Spec", "R-1631")]
    [Trait("Category", "Adversarial")]
    public void Only_the_images_of_the_plates_have_their_own_size()
    {
        Assert.Null(PortraitKits.SizeOf(0));
        Assert.Null(PortraitKits.SizeOf(190970));
        Assert.Null(PortraitKits.SizeOf(192999));
        Assert.Equal((1480f, 840f), PortraitKits.SizeOf(193000));
        Assert.Equal((1920f, 256f), PortraitKits.SizeOf(196001));
        Assert.Null(PortraitKits.SizeOf(200000));
    }

    [Fact]
    [Trait("Spec", "R-1632")]
    [Trait("Category", "Adversarial")]
    public void The_items_are_under_the_portraits_and_no_longer_with_the_others()
    {
        Assert.Equal(nameof(CollectibleKind.PortraitFrame), SubTabs.LeaderOf(nameof(CollectibleKind.PortraitKit)));
        var tabs = MiscItems.BuildAll([new MiscRow(46767, "Yok Huy", 1, 61, "Divers", 1, 1) { Tab = CollectibleKind.PortraitKit }, new MiscRow(2, "b", 1, 61, "Divers", 1, 1)], new HashSet<uint>(), _ => [], Language.French);
        Assert.Equal([46767u], tabs[CollectibleKind.PortraitKit].Rows.Select(r => r.Id));
        Assert.Equal([2u], tabs[CollectibleKind.Misc].Rows.Select(r => r.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Spec", "R-1633")]
    [Trait("Category", "Adversarial")]
    public void These_items_are_neither_desynthesized_nor_reduced(bool spots)
    {
        InfoPage[] gone = [InfoPage.Desynthesis, InfoPage.Reduction];
        Assert.Empty(InfoPages.Of(InfoKind.Item, 61, spots, kit: true).Intersect(gone));
        Assert.Equal(InfoPages.Of(InfoKind.Item, 61, spots).Except(gone), InfoPages.Of(InfoKind.Item, 61, spots, kit: true)); // nothing else goes
    }

    [Theory]
    [InlineData(true, true, RowStatus.Owned)]
    [InlineData(false, true, RowStatus.Missing)]
    [InlineData(null, true, null)]
    [InlineData(true, false, null)]
    [InlineData(false, false, null)]
    [Trait("Spec", "R-1634")]
    [Trait("Category", "Adversarial")]
    public void An_item_is_told_used_only_when_that_is_known_and_followed(bool? used, bool followed, RowStatus? told) => Assert.Equal(told, PortraitKits.StateOf(used, followed));

    [Property]
    [Trait("Spec", "I-1630")]
    [Trait("Category", "Adversarial")]
    public bool Each_thing_has_one_line_that_leads_back_to_it(ushort[] numbers)
    {
        var gifts = (numbers ?? []).Select((n, i) => new PortraitGift(Parts[i % Parts.Length], n, "x")).ToList();
        var back = PortraitKits.Rows(gifts, Language.French).Select(r => PortraitKits.PartOf(r.Inside!.Id)).ToList();
        return back.Count == back.Distinct().Count() && back.ToHashSet().SetEquals(gifts.Select(g => (g.Part, g.Id)));
    }
}
