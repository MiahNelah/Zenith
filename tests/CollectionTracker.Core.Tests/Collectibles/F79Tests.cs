using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F79")]
public sealed class F79Tests
{
    /// <summary># a heading, . a row, - a compact row.</summary>
    private static InfoPlan Plan(string shape) => InfoHeights.Plan([.. shape.Select(c => new QuestInfoRow("x") { IsHeader = c == '#', Compact = c == '-' })]);

    [Fact]
    [Trait("Spec", "R-811")]
    public void A_small_space_is_left_before_a_section() => Assert.Equal([0f, 26f, 60f, 86f], Plan("..#.").Tops);

    [Fact]
    [Trait("Spec", "R-810")]
    public void Compact_rows_are_closer() => Assert.Equal([0f, 18f, 36f, 70f], Plan("--.#").Tops);

    [Theory]
    [Trait("Spec", "R-811")]
    [Trait("Category", "Adversarial")]
    [InlineData("", 0f)]
    [InlineData("#", 26f)]
    [InlineData("##.", 78f)]
    [InlineData("...", 78f)]
    public void No_space_at_the_top_nor_between_headings(string shape, float total) => Assert.Equal(total, Plan(shape).Total);

    [Fact]
    [Trait("Spec", "R-812")]
    public void Only_whole_rows_are_shown()
    {
        Assert.Equal((0, 2), InfoHeights.Window(Plan("....."), 0f, 77f));
        Assert.Equal((1, 2), InfoHeights.Window(Plan("....."), 5f, 77f));
    }

    [Fact]
    [Trait("Spec", "R-812")]
    [Trait("Category", "Adversarial")]
    public void Nothing_to_show_is_no_row() => Assert.Equal((0, 0), InfoHeights.Window(Plan(""), 50f, 100f));

    [Fact]
    [Trait("Spec", "R-812")]
    [Trait("Category", "Adversarial")]
    public void Past_the_end_the_last_row_is_shown() => Assert.Equal((2, 1), InfoHeights.Window(Plan("..."), 9999f, 100f));

    [Fact]
    [Trait("Spec", "R-812")]
    [Trait("Category", "Adversarial")]
    public void A_list_lower_than_a_row_shows_one() => Assert.Equal((0, 1), InfoHeights.Window(Plan("..."), 0f, 10f));

    [Property]
    [Trait("Spec", "R-812")]
    public bool Every_row_can_be_reached(byte[] kinds, byte extra)
    {
        var plan = Plan(string.Concat(kinds.Select(k => "#.-"[k % 3])));
        var height = 60f + extra;
        var end = Math.Max(0f, plan.Total - height);
        var seen = new HashSet<int>();
        for (var scroll = 0f; ; scroll = Math.Min(end, scroll + 1f))
        {
            var (first, count) = InfoHeights.Window(plan, scroll, height);
            if (count > 0 && plan.Tops[first + count - 1] + plan.Heights[first + count - 1] - plan.Tops[first] > height)
            {
                return false;
            }

            seen.UnionWith(Enumerable.Range(first, count));
            if (scroll >= end)
            {
                return seen.Count == kinds.Length && (kinds.Length == 0 || first + count == kinds.Length);
            }
        }
    }

    [Fact]
    [Trait("Spec", "R-810")]
    public void Only_the_top_of_a_recipe_is_compact()
    {
        var rows = RecipeInfo.Rows(new RecipeFacts(F63Data.Item(1), 1, "Forgeron", [new(F63Data.Item(2), 2, false)]) { Durability = 80 }, null, Language.French);
        Assert.Equal([false, true, true, false, false], rows.Select(r => r.Compact));
    }
}
