using System.Globalization;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F96")]
public sealed class F96Tests
{
    private static GlobalEffects Effects(int excluded) => GlobalEffects.None with { Excluded = excluded };

    [Theory]
    [Trait("Spec", "R-970")]
    [Trait("Category", "Adversarial")]
    [InlineData(0, 3, "Filter: 0")]
    [InlineData(1234, 0, "Filter: 1,234")]
    public void Without_following_only_how_many_are_listed(int listed, int excluded, string expected)
    {
        var footer = DisplayRows.Footer(DisplayRows.Listed(listed, CultureInfo.InvariantCulture), Effects(excluded), Language.English);
        Assert.Equal(expected, footer.Filter);
        Assert.Equal(excluded > 0, footer.Excluded.Length > 0);
    }

    [Fact]
    [Trait("Spec", "R-970")]
    public void Filter_on_the_left_exclusions_on_the_right()
        => Assert.Equal(new ListFooter("Filtre : 3 / 8", "12 exclus par les paramètres généraux"), DisplayRows.Footer(new FilterShare(0f, 0f, "3 / 8"), Effects(12), Language.French));

    [Theory]
    [Trait("Spec", "R-970")]
    [Trait("Category", "Adversarial")]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void Nothing_excluded_says_nothing(int excluded) => Assert.Equal(new ListFooter(string.Empty, string.Empty), DisplayRows.Footer(null, Effects(excluded), Language.English));

    [Fact]
    [Trait("Spec", "R-970")]
    [Trait("Category", "Adversarial")]
    public void An_empty_filter_is_still_told() => Assert.Equal("Filter: 0 / 0", DisplayRows.Footer(new FilterShare(0f, 0f, "0 / 0"), Effects(0), Language.English).Filter);

    [Fact]
    [Trait("Spec", "R-970")]
    [Trait("Category", "Adversarial")]
    public void The_header_of_a_tab_no_longer_tells_the_exclusions()
        => Assert.Empty(DisplayRows.HeaderNotices(DisplayRows.Notices(new CollectibleView([], true, 0, 0, [], false, 7), listLoaded: false, Language.French)));

    [Fact]
    [Trait("Spec", "R-971")]
    [Trait("Category", "Adversarial")]
    public void The_header_of_the_outfits_neither()
        => Assert.Empty(OutfitRows.Notices(OutfitData.View(OutfitData.Set(2, "B", true, OutfitData.Piece(20, PieceState.Missing))), known: true, null, Language.French));

    [Fact]
    [Trait("Spec", "R-970")]
    [Trait("Category", "Adversarial")]
    public void Without_character_the_header_only_tells_that()
        => Assert.Equal([new Notice(Loc.Get(Language.French, Text.NoCharacterCollectibles), false)],
            DisplayRows.Notices(new CollectibleView([], false, 0, 0, [], false, 7), listLoaded: null, Language.French));

    [Property]
    [Trait("Spec", "R-970")]
    [Trait("Category", "Adversarial")]
    public bool Every_language_tells_every_number(byte owned, byte total, ushort excluded)
        => Enum.GetValues<Language>().All(l =>
        {
            var footer = DisplayRows.Footer(new FilterShare(0f, 0f, $"{owned} / {total}"), Effects(excluded), l);
            return footer.Filter.Contains($"{owned} / {total}", StringComparison.Ordinal)
                   && (excluded == 0 ? footer.Excluded.Length == 0 : footer.Excluded.Contains($"{excluded}", StringComparison.Ordinal));
        });
}
