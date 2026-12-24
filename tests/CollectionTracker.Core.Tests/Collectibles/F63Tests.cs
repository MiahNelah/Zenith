using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

internal static class F63Data
{
    public const string Bosses = "RowId,BNpcNameId,ContentFinderConditionId,FightNo\n1,101,4,0\n2,102,4,1\n3,103,9,0\n4,104,9,0\n";
    public const string BossChests = "RowId,ItemId,ContentFinderConditionId,Quantity,FightNo,CofferNo\n1,12,4,1,0,0\n2,11,4,1,0,1\n3,90,9,1,0,0\n";
    public const string BossDrops = "RowId,ContentFinderConditionId,FightNo,ItemId,Quantity\n1,4,1,20,1\n";
    public const string Chests = "RowId,ChestNo,ContentFinderConditionId,MapId,TerritoryTypeId,TreasureId,DungeonBossId,Position\n1,1,4,1,1,1,0,1;2;3\n2,2,4,1,1,1,2,1;2;3\n3,1,9,1,1,1,,1;2;3\n";
    public const string ChestItems = "RowId,ItemId,ChestId,Min,Max,Probability\n1,30,1,1,1,12.4\n2,21,2,1,1,5\n3,20,2,1,1,5\n4,91,3,1,1,5\n5,99,77,1,1,5\n";
    public const string Drops = "RowId,ItemId,ContentFinderConditionId\n1,40,4\n";

    public static IReadOnlyDictionary<uint, IReadOnlyList<LootGroup>> Build(string bosses = Bosses, string chestItems = ChestItems)
        => Loot.FromSupplemental(bosses, BossChests, BossDrops, Chests, chestItems, Drops);

    public static LootItem Item(uint id, RowStatus? status = null, bool equipment = false)
        => new(id, $"Objet {id}", 1, equipment, status is { } s ? new QuestState(s, "x", new WishLink("Minion", 0, $"o{id}")) : null);

    public static IReadOnlyList<QuestInfoRow> Rows(IReadOnlyList<LootGroup> groups, Func<uint, LootItem?>? item = null)
        => Loot.Rows("Sastasha", groups, id => $"boss {id}", item ?? (id => Item(id)), Language.French);

    public static string Text(this LootGroup g) => $"{g.Fight}[{string.Join(",", g.Bosses)}]{string.Join(",", g.Items)}";
}

[Trait("Feature", "F63")]
public sealed class F63Tests
{
    [Fact]
    [Trait("Spec", "R-682")]
    public void The_loot_goes_by_fight_then_coffers_then_the_rest()
        => Assert.Equal(["0[101]11,12", "1[102]20,21", "1000[]30", "1001[]40"], F63Data.Build()[4].Select(F63Data.Text));

    [Fact]
    [Trait("Spec", "R-682")]
    public void The_coffers_of_a_single_fight_are_those_of_the_boss()
        => Assert.Equal(["0[103,104]90,91"], F63Data.Build()[9].Select(F63Data.Text));

    [Fact]
    [Trait("Spec", "R-682")]
    public void The_file_keeps_everything()
    {
        var loot = F63Data.Build();
        var read = Loot.Parse(Loot.Serialize(loot));
        Assert.Equal([4u, 9u], read.Keys.Order());
        Assert.All(loot, d => Assert.Equal(d.Value.Select(F63Data.Text), read[d.Key].Select(F63Data.Text)));
    }

    [Fact]
    [Trait("Spec", "R-680")]
    public void The_window_names_the_duty_its_progress_and_each_fight()
    {
        var rows = F63Data.Rows(F63Data.Build()[4], id => F63Data.Item(id, id switch { 11 => RowStatus.Owned, 12 or 20 => RowStatus.Missing, _ => null }));
        Assert.Equal(["Sastasha", "Récompenses", "Boss 1 : Boss 101", "Boss 2 : Boss 102", "Coffres du parcours", "Ailleurs dans l'instance"], rows.Where(r => r.IsHeader).Select(r => r.Label));
        Assert.Equal(("Obtenus", "1 / 3"), (rows[2].Label, rows[2].Value)); // R-1420
    }

    [Fact]
    [Trait("Spec", "R-680")]
    public void A_single_fight_has_no_section()
        => Assert.Equal(["Sastasha", "Récompenses"], F63Data.Rows(F63Data.Build()[9]).Where(r => r.IsHeader).Select(r => r.Label));

    [Fact]
    [Trait("Spec", "R-681")]
    public void Collectibles_then_equipment_then_the_rest()
    {
        var rows = F63Data.Rows([new LootGroup(0, [], [1, 2, 3, 4])], id => id switch
        {
            1 => F63Data.Item(1),
            2 => F63Data.Item(2, RowStatus.Missing, true),
            3 => F63Data.Item(3, null, true),
            _ => F63Data.Item(4, RowStatus.Owned),
        });
        Assert.Equal([4u, 2u, 3u, 1u], rows.Where(r => r.ItemId != 0).Select(r => r.ItemId));
        Assert.All(rows.Where(r => r.ItemId != 0), r => Assert.Equal(r.Value, r.Name)); // tooltip and menu, R-630
    }

    [Fact]
    [Trait("Spec", "R-683")]
    public void Several_contents_are_gathered()
    {
        var duty = new DutyRow(4, 1, "x", 0, 1, 21, null, 0, 0) { Contents = [4, 9, 77] };
        Assert.Equal(["1001[]11,12,20,21,30,40,90,91"], Loot.Of(F63Data.Build(), duty).Select(F63Data.Text));
        Assert.Equal(4, Loot.Of(F63Data.Build(), duty with { Contents = [] }).Count);
    }

    [Property]
    [Trait("Spec", "I-680")]
    public bool Every_item_is_shown_and_no_other(byte[] items, byte[] fights)
    {
        var groups = items.Select((item, i) => (Item: (uint)item + 1, Fight: fights.Length == 0 ? 0 : fights[i % fights.Length] % 3)).GroupBy(p => p.Fight)
            .Select(g => new LootGroup(g.Key == 2 ? Loot.Coffers : g.Key, [], [.. g.Select(p => p.Item)])).ToList();
        var rows = F63Data.Rows(groups);
        return rows.Where(r => r.ItemId != 0).Select(r => r.ItemId).ToHashSet().SetEquals(groups.SelectMany(g => g.Items))
               && rows.Count(r => r.ItemId != 0) == (Loot.Parts(groups, id => F63Data.Item(id)).Count == 0 ? groups.SelectMany(g => g.Items).Distinct().Count() : groups.Sum(g => g.Items.Distinct().Count())) && (items.Length == 0 || !rows[^1].IsHeader);
    }
}

[Trait("Feature", "F63")]
[Trait("Category", "Adversarial")]
public sealed class F63AdversarialTests
{
    [Fact]
    [Trait("Spec", "R-682")]
    public void A_duty_without_data_says_so()
        => Assert.Equal(["Sastasha"], F63Data.Rows([]).Select(r => r.Label + r.Value));

    [Fact]
    [Trait("Spec", "R-681")]
    public void Nameless_items_leave_no_empty_part()
    {
        var rows = F63Data.Rows(F63Data.Build()[4], id => id == 30 ? F63Data.Item(30) : null);
        Assert.Equal(["Sastasha", "Récompenses"], rows.Where(r => r.IsHeader).Select(r => r.Label));
        Assert.DoesNotContain(rows, r => r.Label == "Obtenus"); // nothing followed
    }

    [Fact]
    [Trait("Spec", "R-680")]
    public void Without_character_nothing_is_claimed()
        => Assert.DoesNotContain(F63Data.Rows(F63Data.Build()[4], id => F63Data.Item(id, RowStatus.Unknown)), r => r.Label == "Obtenus");

    [Fact]
    [Trait("Spec", "R-680")]
    public void An_item_given_twice_counts_once()
        => Assert.Equal("1 / 1", F63Data.Rows([new LootGroup(0, [], [5, 5]), new LootGroup(1, [], [5])], id => F63Data.Item(id, RowStatus.Owned))[2].Value);

    [Theory]
    [Trait("Spec", "R-682")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{")]
    [InlineData("{\"version\":2,\"duties\":{\"4\":[[0,[],[1]]]}}")]
    [InlineData("{\"version\":1,\"duties\":{\"x\":[[0,[],[1]]]}}")]
    [InlineData("{\"version\":1,\"duties\":{\"4\":[[0,[]]]}}")]
    [InlineData("{\"version\":1,\"duties\":{\"4\":[[0,[],[-1]]]}}")]
    public void A_bad_file_gives_nothing(string? json) => Assert.Empty(Loot.Parse(json));

    [Fact]
    [Trait("Spec", "R-682")]
    public void A_changed_source_is_refused_and_a_bad_row_left_out()
    {
        Assert.Throws<FormatException>(() => F63Data.Build(bosses: "RowId,Other\n1,2"));
        Assert.Equal(["0[101]11,12", "1[102]20", "1001[]40"], F63Data.Build(chestItems: "RowId,ItemId,ChestId\n1,abc,1\n2,-5,1\n3")[4].Select(F63Data.Text));
    }

    [Fact]
    [Trait("Spec", "R-682")]
    public void The_order_of_the_columns_does_not_matter()
        => Assert.Equal("1[102]20,21", F63Data.Build(chestItems: "ChestId,ItemId\r\n2,21\r\n")[4][1].Text());

    [Fact]
    [Trait("Spec", "R-680")]
    public void A_boss_without_a_name_keeps_its_rank()
        => Assert.Equal(["x", "Récompenses", "Boss 1 : A", "Boss 3"], Loot.Rows("x", [new LootGroup(0, [6], [2]), new LootGroup(2, [7], [1])], id => id == 6 ? "a" : " ", id => F63Data.Item(id), Language.French).Where(r => r.IsHeader).Select(r => r.Label));
}
