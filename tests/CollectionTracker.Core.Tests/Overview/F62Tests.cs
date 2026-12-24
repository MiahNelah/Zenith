using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Tests.Collectibles;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

internal static class F62Data
{
    public static IReadOnlyList<ItemRow> Stages(ArmourCatalog c, IReadOnlySet<uint>? owned, int line = 0, CollectibleQuery? query = null, Func<uint, bool>? wished = null)
    {
        var view = F44Data.View(CollectibleKind.Armour, c.Rows, c.Sources, owned);
        var rows = DisplayRows.Items(view, query ?? CollectibleQuery.Neutral, s => s.Label, Language.French, new ItemRowOptions(IsWished: wished, ItemOf: id => id));
        return RelicRows.Stages(view, c.Lines[line], rows, "Armures d'Eurêka", Language.French);
    }
}

[Trait("Feature", "F62")]
public sealed class F62Tests
{
    [Fact]
    [Trait("Spec", "R-670")]
    public void The_window_lists_every_stage_with_its_state_and_rank()
    {
        var rows = F62Data.Stages(F61Data.Build(), new HashSet<uint> { 11, 21 });
        Assert.Equal(["Armures d'Eurêka, P11 (2 / 3)", "P11", "P21", "P31"], rows.Select(r => r.Name));
        Assert.True(rows[0].IsHeader);
        Assert.Equal([RowStatus.Owned, RowStatus.Owned, RowStatus.Missing], rows.Skip(1).Select(r => r.Status));
        Assert.Equal(["étape 1/3", "étape 2/3", "étape 3/3"], rows.Skip(1).Select(r => r.Sources));
    }

    [Fact]
    [Trait("Spec", "R-670")]
    public void A_weapon_line_is_titled_by_its_job()
    {
        var c = F47Data.Catalog();
        var view = F44Data.View(CollectibleKind.Weapon, c.Rows, c.Sources, new HashSet<uint>());
        var rows = DisplayRows.Items(view, CollectibleQuery.Neutral, s => s.Label, Language.French);
        Assert.Equal(["Anima, moine (0 / 3)", "Relic 12", "Relic 22", "Relic 32"], RelicRows.Stages(view, c.Lines[1], rows, "Anima", Language.French).Select(r => r.Name));
    }

    [Property]
    [Trait("Spec", "I-670")]
    public bool One_row_per_line_and_every_stage_in_its_window(uint[] owned)
    {
        var c = F61Data.Build();
        var set = owned.Select(i => i % 40).ToHashSet();
        var rows = F61Data.Lines(c, set);
        return rows.Count(r => !r.IsHeader) == c.Lines.Count
               && c.Lines.Select((l, i) => F62Data.Stages(c, set, i).Skip(1).Select(r => r.Id).SequenceEqual(l.Stages)).All(x => x);
    }
}

[Trait("Feature", "F62")]
[Trait("Category", "Adversarial")]
public sealed class F62AdversarialTests
{
    [Fact]
    [Trait("Spec", "R-670")]
    public void Without_character_nothing_is_claimed()
    {
        var rows = F62Data.Stages(F61Data.Build(), null);
        Assert.Equal("Armures d'Eurêka, P11 (? / 3)", rows[0].Name);
        Assert.All(rows.Skip(1), r => Assert.Equal(RowStatus.Unknown, r.Status));
    }

    [Fact]
    [Trait("Spec", "R-670")]
    public void The_order_is_that_of_the_stages_not_of_the_list()
        => Assert.Equal([11u, 21u, 31u], F62Data.Stages(F61Data.Build(), new HashSet<uint>(), query: new CollectibleQuery(Sort: CollectibleSort.Id, Descending: true)).Skip(1).Select(r => r.Id));

    [Fact]
    [Trait("Spec", "R-670")]
    public void The_stages_of_other_pieces_never_slip_in()
        => Assert.DoesNotContain(F62Data.Stages(F61Data.Build(), new HashSet<uint> { 12 }), r => r.Id is 12 or 22 or 32 or 1);

    [Fact]
    [Trait("Spec", "R-670")]
    public void A_stage_keeps_its_wish_and_its_item()
    {
        var rows = F62Data.Stages(F61Data.Build(), new HashSet<uint>(), wished: id => id == 21);
        Assert.Equal([WishState.Off, WishState.On, WishState.Off], rows.Skip(1).Select(r => r.Wish));
        Assert.Equal([11u, 21u, 31u], rows.Skip(1).Select(r => r.ItemId));
    }

    [Fact]
    [Trait("Spec", "R-670")]
    public void Missing_rows_do_not_change_the_rank_or_the_count()
    {
        var rows = F62Data.Stages(F61Data.Build(), new HashSet<uint> { 11 }, query: new CollectibleQuery(Text: "p31"));
        Assert.Equal(["Armures d'Eurêka, P11 (1 / 3)", "P31"], rows.Select(r => r.Name));
        Assert.Equal("étape 3/3", rows[1].Sources);
    }

    [Theory]
    [Trait("Spec", "R-672")]
    [InlineData(true)]
    [InlineData(false)]
    public void A_single_stage_relic_is_its_own_stage(bool wished)
    {
        var c = F61Data.Build(new RelicSeries("Blade's Armor", 3, 1, [11], [0]));
        var view = F44Data.View(CollectibleKind.Armour, c.Rows, c.Sources, new HashSet<uint>());
        var rows = DisplayRows.Items(view, CollectibleQuery.Neutral, s => s.Label, Language.French, new ItemRowOptions(IsWished: _ => wished, ItemOf: id => id));
        var row = RelicRows.Build(view, c.Lines, rows, s => s, Language.French)[1];
        Assert.Equal((11u, false, wished ? WishState.On : WishState.Off), (row.Id, row.Expandable, row.Wish));
    }

    [Fact]
    [Trait("Spec", "R-672")]
    public void A_relic_with_several_stages_leaves_the_wishes_to_its_window()
    {
        var c = F61Data.Build();
        var view = F44Data.View(CollectibleKind.Armour, c.Rows, c.Sources, new HashSet<uint>());
        var rows = DisplayRows.Items(view, CollectibleQuery.Neutral, s => s.Label, Language.French, new ItemRowOptions(IsWished: _ => true, ItemOf: id => id));
        Assert.All(RelicRows.Build(view, c.Lines, rows, s => s, Language.French).Where(r => !r.IsHeader), r => Assert.Equal((true, WishState.None), (r.Expandable, r.Wish)));
    }

    [Fact]
    [Trait("Spec", "R-505")]
    public void A_line_has_no_fold_mark_and_can_be_clicked()
        => Assert.All(F61Data.Lines(F61Data.Build(), new HashSet<uint> { 11 }).Where(r => !r.IsHeader), r => Assert.True(r.Expandable && r.Name[0] is not ('+' or '-')));
}
