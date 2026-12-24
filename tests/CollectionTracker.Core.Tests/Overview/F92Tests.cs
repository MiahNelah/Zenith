using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F92")]
public sealed class F92Tests
{
    private static readonly StoryProgress Story = new(2, 65);
    private static readonly SpoilerRules All = new() { Expansions = true, Quests = true, Duties = true, Levels = true, Maps = true };

    private static readonly SpoilerRules None = new() { Expansions = false, Quests = false, Duties = false, Levels = false, Maps = false, Remove = false };

    private static ItemRow Line(uint id, string name = "Name") => new(id, 5, name, RowStatus.Missing, "Shop", "Tip")
    {
        ItemId = 9, Cells = ["a", "b"], SectionLabel = "Type", Expandable = true, Wish = WishState.Off, Number = "3", Stars = "x",
    };

    private static QuestRow Quest(uint id, int? expansion, uint section = 1) => new(id, "Q", 0, 0, 1, expansion) { Section = section, SectionKey = "Main", Category = 3 };

    [Fact]
    [Trait("Spec", "R-937")]
    public void Everything_is_on_by_default() => Assert.Equal(All with { Remove = true }, new SpoilerRules());

    [Fact]
    [Trait("Spec", "R-937")]
    public void The_former_default_becomes_the_new_one() => Assert.Equal(new SpoilerRules(), None.Upgraded());

    [Theory]
    [Trait("Spec", "R-937")]
    [Trait("Category", "Adversarial")]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void A_choice_of_the_player_is_kept(bool maps, bool remove)
    {
        var chosen = None with { Maps = maps, Remove = remove };
        Assert.Equal(chosen, chosen.Upgraded());
    }

    [Fact]
    [Trait("Spec", "R-931")]
    public void The_story_tells_the_expansion_reached()
    {
        QuestRow[] quests = [Quest(1, 0), Quest(2, 1), Quest(3, 2), Quest(4, 5, 3)];
        Assert.Equal(1, Spoilers.Reached(quests, id => id == 1, id => id == 2));
        Assert.Equal(0, Spoilers.Reached(quests, _ => false, _ => false));
        Assert.Equal(2, Spoilers.Reached(quests, _ => true, _ => false)); // the fourth is not the main story
    }

    [Fact]
    [Trait("Spec", "R-931")]
    [Trait("Category", "Adversarial")]
    public void Quests_out_of_the_journal_or_without_expansion_do_not_count()
        => Assert.Equal(0, Spoilers.Reached([Quest(1, 5) with { SectionKey = null }, Quest(2, null)], _ => true, _ => true));

    [Theory]
    [Trait("Spec", "R-930")]
    [InlineData(CollectibleKind.Mount, false, 3, 0, true)]
    [InlineData(CollectibleKind.Mount, false, 2, 0, false)]
    [InlineData(CollectibleKind.Quest, true, 1, 0, true)]
    [InlineData(CollectibleKind.Dungeon, true, 1, 0, true)]
    [InlineData(CollectibleKind.Mount, true, 1, 0, false)]
    [InlineData(CollectibleKind.Weapon, false, 1, 66, true)]
    [InlineData(CollectibleKind.Weapon, false, 1, 65, false)]
    public void Each_rule(CollectibleKind kind, bool locked, int expansion, int level, bool hidden)
    {
        var subject = new SpoilerSubject(kind, false, locked, expansion, level);
        Assert.Equal(hidden, Spoilers.Hidden(All, Story, subject));
        Assert.False(Spoilers.Hidden(None with { Remove = true }, Story, subject));
    }

    [Property]
    [Trait("Spec", "R-932")]
    [Trait("Category", "Adversarial")]
    public bool What_is_obtained_or_unknown_stays(bool locked, int expansion, int level)
        => !Spoilers.Hidden(All, Story, new SpoilerSubject(CollectibleKind.Quest, true, locked, expansion, level))
           && !Spoilers.Hidden(All, null, new SpoilerSubject(CollectibleKind.Quest, false, locked, expansion, level))
           && !Spoilers.Hidden(All, Story, new SpoilerSubject(null));

    [Theory]
    [Trait("Spec", "R-930")]
    [Trait("Category", "Adversarial")]
    [InlineData(1, true, false)]
    [InlineData(1, false, true)]
    [InlineData(1, null, false)]
    [InlineData(3, null, true)]
    [InlineData(3, true, false)]
    [InlineData(null, null, false)]
    public void A_zone_visited_is_known(int? expansion, bool? visited, bool hidden) => Assert.Equal(hidden, Spoilers.PlaceHidden(All, Story, expansion, visited));

    [Fact]
    [Trait("Spec", "R-933")]
    public void A_masked_line_tells_nothing()
    {
        var row = Spoilers.Masked(Line(7));
        Assert.True(row.Masked);
        Assert.Equal((7u, 0u, "???", RowStatus.Missing), (row.Id, row.Icon, row.Name, row.Status));
        Assert.Equal((0u, string.Empty, string.Empty, WishState.None, false), (row.ItemId, row.Tooltip, row.Sources, row.Wish, row.Expandable));
        Assert.Equal(["", ""], row.Cells);
        Assert.Null(row.Stars);
        Assert.True(string.IsNullOrEmpty(row.SectionLabel));
        Assert.Empty(row.SourceList);
    }

    [Fact]
    [Trait("Spec", "R-933")]
    [Trait("Category", "Adversarial")]
    public void A_group_all_hidden_loses_its_title()
    {
        ItemRow[] rows = [Groupings.Header("Known"), Line(1), Line(2), Groupings.Header("Secret"), Line(3), Groupings.Header("Empty")];
        Assert.Equal(["Known", "Name", "???", "???", "???", "Empty"], Spoilers.Apply(rows, id => id >= 2, false).Select(r => r.Name));
        Assert.Equal(["Known", "Name", "Empty"], Spoilers.Apply(rows, id => id >= 2, true).Select(r => r.Name));
    }

    [Property]
    [Trait("Spec", "R-933")]
    public bool Masking_keeps_every_line(uint[] ids, uint limit)
    {
        ItemRow[] rows = [.. ids.Select(i => Line(i, $"N{i}"))];
        var masked = Spoilers.Apply(rows, i => i > limit, false);
        return masked.Select(r => r.Id).SequenceEqual(ids) && masked.All(r => r.Masked == (r.Id > limit)) && Spoilers.Apply(rows, i => i > limit, true).All(r => r.Id <= limit);
    }

    [Fact]
    [Trait("Spec", "R-933")]
    [Trait("Category", "Adversarial")]
    public void Masked_groups_fold_apart()
    {
        ItemRow[] rows = [Groupings.Header("Secret (1)"), Line(3), Groupings.Header("Other (1)"), Line(4)];
        var open = new HashSet<string>();
        var folded = GroupFolds.Apply(Spoilers.Apply(rows, _ => true, false), open, false, false);
        Assert.Equal(["+ ??? (1)", "+ ??? (1)"], folded.Select(r => r.Name));
        GroupFolds.Switch(open, folded[1]);
        Assert.Equal(["Other"], open);
        Assert.Equal(3, GroupFolds.Apply(Spoilers.Apply(rows, _ => true, false), open, false, false).Count);
    }

    [Fact]
    [Trait("Spec", "R-934")]
    public void Outfits_are_masked_too()
    {
        SetRow[] rows = [new(1, 5, "Known", "1/5", 0, default, WishState.Off), new(2, 5, "Secret", "0/5", 0, default, WishState.Off)];
        var masked = Spoilers.Apply(rows, id => id == 2, false);
        Assert.Equal(("???", 0u, WishState.None, true), (masked[1].Name, masked[1].Icon, masked[1].Wish, masked[1].Masked));
        Assert.Equal(["Known"], Spoilers.Apply(rows, id => id == 2, true).Select(r => r.Name));
    }

    [Fact]
    [Trait("Spec", "R-934")]
    public void A_line_of_a_page_keeps_its_shape()
    {
        var row = Spoilers.Masked(new QuestInfoRow("Label", "Sword")
        {
            Icon = 4, Quantity = "2x", ItemId = 8, Name = "Sword", Quest = 3, Inside = new InfoTarget(InfoKind.Item, 8), Tooltip = "Sword",
            Cells = [new InfoCell("Sword", 4), new InfoCell("90") { Number = true }], Status = RowStatus.Owned, StatusText = "x",
        });
        Assert.Equal(("Label", "???", "2x", 0u, 0u, 0u), (row.Label, row.Value, row.Quantity, row.Icon, row.ItemId, row.Quest));
        Assert.Null(row.Name);
        Assert.Null(row.Inside);
        Assert.Null(row.Tooltip);
        Assert.Null(row.Status);
        Assert.Equal(["???", ""], row.Cells!.Select(c => c.Text));
        Assert.All(row.Cells!, c => Assert.Equal(0u, c.Icon));
    }

    [Fact]
    [Trait("Spec", "R-934")]
    [Trait("Category", "Adversarial")]
    public void A_line_without_value_does_not_get_one()
    {
        var row = Spoilers.Masked(new QuestInfoRow(string.Empty) { Cells = [new InfoCell("Sword")] });
        Assert.Equal(string.Empty, row.Value);
    }

    [Fact]
    [Trait("Spec", "R-935")]
    public void A_hidden_place_loses_its_name_everywhere()
    {
        var row = Spoilers.WithoutPlace(new QuestInfoRow("In Kugane", "Shop (Kugane)") { Place = new QuestPlace("Giver", "Kugane", 1, 0, 1, 2, 3), Tooltip = "Kugane", Cells = [new InfoCell("Bob"), new InfoCell("Kugane")] });
        Assert.Equal(("In ???", "Shop (???)", "???"), (row.Label, row.Value, row.Tooltip));
        Assert.Null(row.Place);
        Assert.Equal(["Bob", "???"], row.Cells!.Select(c => c.Text));
    }

    [Theory]
    [Trait("Spec", "R-935")]
    [Trait("Category", "Adversarial")]
    [InlineData(null)]
    [InlineData("")]
    public void A_place_without_name(string? zone)
        => Assert.Equal("Shop", Spoilers.WithoutPlace(new QuestInfoRow(string.Empty, "Shop") { Place = new QuestPlace(null, zone, 1, 0, 1, 2, 3) }).Value);

    [Fact]
    [Trait("Spec", "R-934")]
    public void The_chain_hides_what_comes_next()
    {
        ChainRow Row(uint id) => new(id, 4, $"Q{id}", "Kugane", "then Q9", RowStatus.Missing, "Locked", id == 1, id == 2);
        var view = Spoilers.Chain(new ChainView([Row(1), Row(2)]), id => id == 2, true);
        Assert.Equal(["Q1", "???"], view.Rows.Select(r => r.Name));
        Assert.Equal((0u, string.Empty, "Locked", true), (view.Rows[1].Icon, view.Rows[1].Detail, view.Rows[1].StatusText, view.Rows[1].Masked));
        Assert.All(view.Rows, r => Assert.Equal(string.Empty, r.Tooltip));
        Assert.Equal("then Q9", Spoilers.Chain(new ChainView([Row(1)]), _ => false, false).Rows[0].Tooltip);
    }

    private const string Csv = "StartItemId,EndItemId,PatchNo\n1,10,2.0\n11,20,2.55\n21,30,3.0\n40,50,3.1\n51,60,2.1\n";

    [Fact]
    [Trait("Spec", "R-936")]
    public void Items_have_the_expansion_of_their_range()
    {
        var ranges = ExpansionRanges.Parse(ExpansionRanges.FromPatches(Csv).Serialize());
        Assert.Equal([0, 0, 1, null, 1, 0, null, null], new uint[] { 1, 20, 30, 35, 40, 60, 61, 0 }.Select(ranges.Of));
        Assert.Equal(4, ranges.Count);
    }

    [Theory]
    [Trait("Spec", "R-936")]
    [Trait("Category", "Adversarial")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("{\"version\":2,\"ranges\":[[1,2,3]]}")]
    [InlineData("{\"version\":1,\"ranges\":[[1],[5,2,1],\"x\"]}")]
    public void A_broken_resource_knows_nothing(string? json) => Assert.Null(ExpansionRanges.Parse(json).Of(1));
}
