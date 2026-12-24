using System.Globalization;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Search;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F153")]
public sealed class F153Tests
{
    private static readonly OtherNames English = new OtherNames(i => i == 7 ? ["Wind-up Cursor"] : [])
        .With(new Dictionary<(CollectibleKind, uint), string> { [(CollectibleKind.Minion, 1)] = "Wind-up Cursor", [(CollectibleKind.Quest, 1)] = "Close to Home" });

    private static IReadOnlyList<Collectible> Named(CollectibleKind kind, params (uint Id, string Name)[] lines)
        => CollectibleCatalogBuilder.Build(kind, [.. lines.Select(l => new RawCollectible(l.Id, l.Name, 1, (int)l.Id))]);

    private static string[] Found(string text, OtherNames others)
    {
        var view = CollectibleViewBuilder.Build(Named(CollectibleKind.Minion, (1, "Curseur mécanique"), (2, "Bébé béhémoth")), null, SourceMetadata.Empty);
        return [.. CollectibleQueryEngine.Apply(view.Entries, new CollectibleQuery(text) { Others = others }, view.Known).Select(e => e.Item.Name)];
    }

    [Theory]
    [Trait("Spec", "R-1440")]
    [InlineData("cursor", "Curseur mécanique")]
    [InlineData("  WIND-UP ", "Curseur mécanique")]
    [InlineData("behemoth", "Bébé béhémoth")]
    public void A_line_is_found_by_either_name(string text, string found) => Assert.Equal([found], Found(text, English));

    [Fact]
    [Trait("Spec", "R-1440")]
    [Trait("Category", "Adversarial")]
    public void Nothing_more_without_the_other_names()
    {
        Assert.Empty(Found("cursor", OtherNames.None));
        Assert.Equal(2, Found(" ", English).Length);
        Assert.Empty(Found("Close to Home", English)); // the same number in another tab
    }

    [Fact]
    [Trait("Spec", "R-1440")]
    public void An_outfit_is_found_by_its_pieces()
    {
        var set = new OutfitSet(6, "Tenue", [new OutfitPiece(7, "Chapeau", EquipSlot.Head, GenderRestriction.Unisex)]);
        var view = CollectionViewBuilder.Build([set], new OwnershipResolver([set]), OwnershipSnapshot.Empty, ProgressOptions.Default, SourceMetadata.Empty);
        Assert.Single(SetQueryEngine.Apply(view.Entries, new SetQuery("cursor") { Others = English }, null));
        Assert.Empty(SetQueryEngine.Apply(view.Entries, new SetQuery("cursor"), null));
    }

    [Fact]
    [Trait("Spec", "R-1440")]
    public void A_wish_an_advice_and_a_line_of_a_page()
    {
        WishLine Wish(string section, uint item) => new(new ItemRow(1, 0, "Curseur", RowStatus.Missing, string.Empty, string.Empty) { Section = section, ItemId = item }, "x");
        var all = WishColumns.All(CultureInfo.InvariantCulture);
        Assert.Single(WishColumns.Filter([Wish("Minion", 0), Wish("Mount", 0)], all, new Dictionary<string, string>(), "cursor", English));
        Assert.Single(WishColumns.Filter([Wish("OutfitPiece", 7), Wish("OutfitPiece", 8)], all, new Dictionary<string, string>(), "cursor", English));
        QuestInfoRow[] page = [new(string.Empty, "Curseur") { ItemId = 7 }, new(string.Empty, "Autre") { ItemId = 8 }, new(string.Empty, "Quête") { Quest = 1 }];
        Assert.Equal("Curseur", Assert.Single(InfoSearch.Keep(page, "cursor", Language.French, English)).Value);
        Assert.Equal("Quête", Assert.Single(InfoSearch.Keep(page, "close to", Language.French, English)).Value);
    }

    [Fact]
    [Trait("Spec", "R-1441")]
    [Trait("Category", "Adversarial")]
    public void Only_the_names_that_differ_are_kept()
    {
        Dictionary<CollectibleKind, IReadOnlyList<Collectible>> mine = new() { [CollectibleKind.Minion] = Named(CollectibleKind.Minion, (1, "Curseur"), (2, "Moogle")) };
        Dictionary<CollectibleKind, IReadOnlyList<Collectible>> theirs = new() { [CollectibleKind.Minion] = Named(CollectibleKind.Minion, (1, "Cursor"), (2, "Moogle"), (3, "Unknown here")), [CollectibleKind.Mount] = Named(CollectibleKind.Mount, (1, "Chocobo")) };
        Assert.Equal([((CollectibleKind.Minion, 1u), "Cursor")], OtherNames.Differing(mine, theirs).Select(n => (n.Key, n.Value)));
    }

    [Fact]
    [Trait("Spec", "R-1441")]
    [Trait("Category", "Adversarial")]
    public void Each_language_is_added_to_the_former_ones()
    {
        var both = English.With(new Dictionary<(CollectibleKind, uint), string> { [(CollectibleKind.Minion, 1)] = "Kursor" });
        Assert.NotEqual(English.Version, both.Version); // the lists are made again
        Assert.True(both.Has(CollectibleKind.Minion, 1, "cursor"));
        Assert.True(both.Has(CollectibleKind.Minion, 1, "kursor"));
        Assert.False(English.Has(CollectibleKind.Minion, 1, "kursor"));
        Assert.True(both.HasItem(7, "cursor"));
    }

    [Theory]
    [Trait("Spec", "R-1440")]
    [Trait("Category", "Adversarial")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("999999")]
    [InlineData("OutfitPiece")]
    public void An_unknown_tab_has_no_other_name(string? section) => Assert.False(English.Has(section, 1, "cursor"));

    [Property]
    [Trait("Spec", "R-1440")]
    [Trait("Category", "Adversarial")]
    public bool The_other_names_never_take_a_line_away(string? text) => Found(text ?? string.Empty, OtherNames.None).All(Found(text ?? string.Empty, English).Contains);
}
