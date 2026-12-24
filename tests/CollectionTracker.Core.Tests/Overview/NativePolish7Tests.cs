using System.Globalization;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F36")]
public sealed class NativePolish7Tests
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    [Fact]
    [Trait("Spec", "R-360")]
    public void Owned_minion_can_be_summoned_and_mount_called()
    {
        Assert.Equal([ItemAction.Summon], ItemMenus.KindActions(CollectibleKind.Minion, RowStatus.Owned));
        Assert.Equal([ItemAction.Ride], ItemMenus.KindActions(CollectibleKind.Mount, RowStatus.Owned));
    }

    [Fact]
    [Trait("Spec", "R-360")]
    public void Titles_lead_to_achievements_owned_or_not()
    {
        Assert.Equal([ItemAction.Achievements], ItemMenus.KindActions(CollectibleKind.Title, RowStatus.Owned));
        Assert.Equal([ItemAction.Achievements], ItemMenus.KindActions(CollectibleKind.Title, RowStatus.Missing));
    }

    [Fact]
    [Trait("Spec", "R-360")]
    public void Kind_actions_come_after_preview_and_equip()
        => Assert.Equal(
            [ItemAction.Preview, ItemAction.Equip, ItemAction.Summon, ItemAction.CopyName],
            ItemMenus.Entries(3, new ItemFacts(false, false), false, canEquip: true, canPreview: true, kindActions: [ItemAction.Summon]));

    [Fact]
    [Trait("Spec", "R-365")]
    public void Progress_of_a_known_character()
        => Assert.Equal(new BannerProgress(0.25f, "1 / 4"), DisplayRows.Progress(1, 4, true, Invariant));

    [Fact]
    [Trait("Spec", "R-365")]
    public void Progress_of_an_unknown_character()
        => Assert.Equal(new BannerProgress(0f, "? / 4"), DisplayRows.Progress(3, 4, false, Invariant));

    [Fact]
    [Trait("Spec", "R-365")]
    public void Outfit_notices_no_longer_count_completed_sets()
    {
        var view = OutfitData.View(OutfitData.Set(1, "A", false, OutfitData.Piece(10, PieceState.InDresser)));
        Assert.Empty(OutfitRows.Notices(view, true, null, Core.Localization.Language.English));
    }

    [Property]
    [Trait("Spec", "R-365")]
    public bool Ratio_stays_between_zero_and_one(int owned, int total, bool known)
    {
        var p = DisplayRows.Progress(owned, total, known, Invariant);
        return p.Ratio is >= 0f and <= 1f && !float.IsNaN(p.Ratio);
    }

    [Property]
    [Trait("Spec", "R-360")]
    public bool Missing_lines_only_offer_achievements(CollectibleKind kind)
        => ItemMenus.KindActions(kind, RowStatus.Missing).All(a => a == ItemAction.Achievements || kind == CollectibleKind.Quest); // R-565: a chain can always be seen

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-365")]
    public void Empty_total_is_an_empty_bar()
        => Assert.Equal(new BannerProgress(0f, "0 / 0"), DisplayRows.Progress(0, 0, true, Invariant));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-365")]
    public void More_owned_than_total_is_a_full_bar()
        => Assert.Equal(1f, DisplayRows.Progress(9, 4, true, Invariant).Ratio);

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-365")]
    public void Negative_counts_do_not_break_the_bar()
        => Assert.Equal(0f, DisplayRows.Progress(-3, 4, true, Invariant).Ratio);

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-360")]
    public void Unknown_state_offers_no_summon()
        => Assert.Empty(ItemMenus.KindActions(CollectibleKind.Minion, RowStatus.Unknown));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-360")]
    public void Other_kinds_offer_nothing()
        => Assert.Empty(ItemMenus.KindActions(CollectibleKind.Emote, RowStatus.Owned));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-360")]
    public void Kind_actions_without_item_still_show()
        => Assert.Equal([ItemAction.Achievements], ItemMenus.Entries(0, new ItemFacts(true, true), false, kindActions: [ItemAction.Achievements]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-365")]
    public void Large_counts_use_the_culture()
        => Assert.Equal("1,234 / 5,000", DisplayRows.Progress(1234, 5000, true, CultureInfo.GetCultureInfo("en-US")).Count);
}
