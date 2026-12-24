using CollectionTracker.Core.Collectibles;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F68")]
[Trait("Spec", "R-725")]
public sealed class ItemTabsTests
{
    [Fact]
    public void An_item_leads_to_the_line_that_stands_for_it()
        => Assert.Equal((CollectibleKind.Minion, 7u), ItemTabs.Build([(CollectibleKind.Minion, 7, 100), (CollectibleKind.Material, 5, 5)])[100]);

    [Fact]
    public void A_followed_tab_comes_first_whatever_the_order()
        => Assert.Equal((CollectibleKind.Fish, 3u), ItemTabs.Build([(CollectibleKind.Misc, 9, 9), (CollectibleKind.Fish, 3, 9)])[9]);

    [Fact]
    [Trait("Category", "Adversarial")]
    public void A_recipe_is_not_the_tab_of_its_product()
    {
        var tabs = ItemTabs.Build([(CollectibleKind.Craft, 1, 9), (CollectibleKind.Craft, 2, 8), (CollectibleKind.Material, 9, 9)]);
        Assert.Equal((CollectibleKind.Material, 9u), Assert.Single(tabs).Value);
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void The_first_of_two_lines_wins()
        => Assert.Equal((CollectibleKind.Mount, 1u), ItemTabs.Build([(CollectibleKind.Mount, 1, 9), (CollectibleKind.Mount, 2, 9), (CollectibleKind.Minion, 3, 9)])[9]);

    [Fact]
    [Trait("Category", "Adversarial")]
    public void No_item_no_tab() => Assert.Empty(ItemTabs.Build([(CollectibleKind.Quest, 4, 0)]));

    [Property]
    public bool Every_item_has_one_tab(uint[] items)
        => ItemTabs.Build(items.Select((x, i) => (MiscItems.Kinds[i % MiscItems.Kinds.Count], x, x))).Keys.Order().SequenceEqual(items.Where(x => x != 0).Distinct().Order());
}
