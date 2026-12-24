using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F105")]
public sealed class F105Tests
{
    private static readonly ItemFacts Plain = new(false, false);

    [Fact]
    [Trait("Spec", "R-1070")]
    public void The_entries_of_the_game()
        => Assert.Equal(
            [ItemAction.Recipe, ItemAction.Related, ItemAction.Materials, ItemAction.Gather, ItemAction.Owned, ItemAction.Link, ItemAction.CopyName],
            ItemMenus.Entries(5, new ItemFacts(false, true) { Known = true, Material = true, Gathered = true, Recipe = 7 }, false));

    [Fact]
    [Trait("Spec", "R-1071")]
    [Trait("Category", "Adversarial")]
    public void Nothing_that_leads_nowhere()
    {
        Assert.Equal([ItemAction.CopyName], ItemMenus.Entries(5, Plain, false));
        Assert.Equal([ItemAction.Owned, ItemAction.Link, ItemAction.CopyName], ItemMenus.Entries(5, Plain with { Known = true }, false));
        Assert.Empty(ItemMenus.Entries(0, new ItemFacts(true, true) { Known = true, Material = true, Gathered = true, Recipe = 7 }, false));
    }

    [Property]
    [Trait("Spec", "R-1071")]
    [Trait("Category", "Adversarial")]
    public bool Each_entry_once(bool known, bool material, bool gathered, byte recipe, bool open)
    {
        var entries = ItemMenus.Entries(5, new ItemFacts(true, true) { Known = known, Material = material, Gathered = gathered, Recipe = recipe }, open);
        return entries.Distinct().Count() == entries.Count
               && entries.Contains(ItemAction.Related) == material && entries.Contains(ItemAction.Gather) == gathered
               && entries.Contains(ItemAction.Materials) == (recipe != 0)
               && entries.Contains(ItemAction.Owned) == known && entries.Contains(ItemAction.Link) == known;
    }

    [Theory]
    [Trait("Spec", "R-1071")]
    [Trait("Category", "Adversarial")]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    [InlineData(true, true, true)]
    public void The_materials_need_a_recipe(bool known, bool material, bool gathered)
        => Assert.DoesNotContain(ItemAction.Materials, ItemMenus.Entries(5, Plain with { Known = known, Material = material, Gathered = gathered }, false));
}
