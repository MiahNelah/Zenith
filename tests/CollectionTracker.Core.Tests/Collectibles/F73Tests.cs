using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F73")]
public sealed class F73Tests
{
    private static string[] Part(IReadOnlyList<LootGroup> groups, int? part, Func<uint, string?>? name = null)
        => [.. Loot.Rows("x", groups, name ?? (id => $"boss {id}"), id => F63Data.Item(id), Language.French, part).Select(r => r.IsHeader ? $"# {r.Label}" : r.Value)];

    [Fact]
    [Trait("Spec", "R-751")]
    public void Each_boss_has_its_category()
    {
        var groups = F63Data.Build()[4];
        Assert.Equal([0, 1, Loot.Coffers, Loot.Elsewhere], Loot.Parts(groups, id => F63Data.Item(id)));
        Assert.Equal(["Boss 1", "Boss 2", "Coffres", "Ailleurs"], Loot.Parts(groups, id => F63Data.Item(id)).Select(p => Loot.PartLabel(p, Language.French)));
        Assert.Equal(["# x", "# Récompenses", "# Boss 102", "Objet 20", "Objet 21"], Part(groups, 1));
        Assert.Equal(["# x", "# Récompenses", "Objet 30"], Part(groups, Loot.Coffers));
    }

    [Fact]
    [Trait("Spec", "R-752")]
    public void One_boss_is_one_list()
    {
        LootGroup[] groups = [new(0, [7], [1, 2]), new(Loot.Elsewhere, [], [2, 3])];
        Assert.Empty(Loot.Parts(groups, id => F63Data.Item(id)));
        Assert.Equal(["# x", "# Récompenses", "Objet 1", "Objet 2", "Objet 3"], Part(groups, null));
        Assert.Empty(Loot.Parts([new LootGroup(Loot.Elsewhere, [], [2, 3])], id => F63Data.Item(id)));
    }

    [Fact]
    [Trait("Spec", "R-751")]
    public void The_count_is_that_of_the_whole_duty()
        => Assert.Equal("1 / 2", Loot.Rows("x", [new(0, [], [1]), new(1, [], [2])], _ => null, id => F63Data.Item(id, id == 1 ? RowStatus.Owned : RowStatus.Missing), Language.French, 1)[2].Value);

    [Fact]
    [Trait("Spec", "R-752")]
    [Trait("Category", "Adversarial")]
    public void Another_boss_than_the_first_or_no_boss_keeps_the_parts()
    {
        Assert.Equal([2, Loot.Coffers], Loot.Parts([new(2, [], [1]), new(Loot.Coffers, [], [2])], id => F63Data.Item(id)));
        Assert.Equal([Loot.Coffers, Loot.Elsewhere], Loot.Parts([new(Loot.Elsewhere, [], [1]), new(Loot.Coffers, [], [2])], id => F63Data.Item(id)));
    }

    [Fact]
    [Trait("Spec", "R-751")]
    [Trait("Category", "Adversarial")]
    public void A_part_without_a_named_item_is_no_category()
    {
        LootGroup[] groups = [new(0, [], [1]), new(1, [], [9]), new(2, [], [3])];
        Assert.Equal([0, 2], Loot.Parts(groups, id => id == 9 ? null : F63Data.Item(id)));
        Assert.Empty(Loot.Parts([], id => F63Data.Item(id)));
    }

    [Property]
    [Trait("Spec", "I-750")]
    public bool Categories_keep_every_item(byte[] items)
    {
        var groups = items.Select((item, i) => (Item: (uint)item + 1, Fight: i % 4 == 3 ? Loot.Coffers : i % 4)).GroupBy(p => p.Fight).Select(g => new LootGroup(g.Key, [], [.. g.Select(p => p.Item)])).ToList();
        var parts = Loot.Parts(groups, id => F63Data.Item(id));
        IEnumerable<uint> Items(int? part) => Loot.Rows("x", groups, _ => null, id => F63Data.Item(id), Language.French, part).Where(r => r.ItemId != 0).Select(r => r.ItemId);
        var shown = parts.Count == 0 ? Items(null).ToList() : [.. parts.SelectMany(p => Items(p))];
        return shown.ToHashSet().SetEquals(items.Select(i => (uint)i + 1)) && (parts.Count != 1) && (parts.Count > 0 || shown.Count == shown.Distinct().Count());
    }

    [Theory]
    [Trait("Spec", "R-753")]
    [InlineData(57u, false)]
    [InlineData(95u, false)]
    [InlineData(55u, false)]
    [InlineData(58u, false)]
    [InlineData(83u, true)]
    [InlineData(90u, false)]
    [InlineData(101u, false)]
    [InlineData(48u, true)]
    [InlineData(47u, true)]
    public void Some_types_have_no_uses(uint type, bool uses) => Assert.Equal(uses, MiscItems.HasUses(type));

    [Fact]
    [Trait("Spec", "R-753")]
    [Trait("Category", "Adversarial")]
    public void A_use_that_cannot_be_shown_does_not_count()
    {
        Assert.False(ItemUses.Any([], id => F63Data.Item(id)));
        Assert.False(ItemUses.Any([new ItemUse(UseKind.Exchange, 5, "")], _ => null));
        Assert.False(ItemUses.Any([new ItemUse(UseKind.Company, 0, " ")], id => F63Data.Item(id)));
        Assert.True(ItemUses.Any([new ItemUse(UseKind.Exchange, 5, "")], id => F63Data.Item(id)));
    }

    private static FishCatalog Fish(params MiscRow[] others)
        => Fishing.WithOthers(Fishing.Build([new FishRow(1, 10, "carpe", 5, "Lac", 3, 0)], [], Language.French), others, id => id == 20 ? [OriginKind.Shop] : [], Language.French);

    private static MiscRow Seafood(uint id, string? name = "algue", uint icon = 4) => new(id, name, icon, MiscItems.Seafood, "Produit de la pêche", 1, 1);

    [Fact]
    [Trait("Spec", "R-755")]
    public void The_other_seafood_follows_the_fish()
    {
        var fish = Fish(Seafood(20), Seafood(21));
        Assert.Equal([1u, 1_000_020u, 1_000_021u], fish.Rows.OrderBy(r => r.Order).Select(r => r.Id));
        Assert.Equal(20u, fish.Items[1_000_020]);
        Assert.Equal((Fishing.OtherCategory, "Marchand"), (fish.Sources.For(1_000_020)[0].Category, fish.Sources.For(1_000_020)[0].Label));
        Assert.Equal([true, true, false], new uint[] { 1, 20_005, 1_000_020 }.Select(Fishing.IsLogged));
        Assert.Contains(OwnershipFilter.Untracked, StateFilters.For(CollectibleKind.Fish, false, false));
    }

    [Fact]
    [Trait("Spec", "R-755")]
    [Trait("Category", "Adversarial")]
    public void A_logged_a_nameless_or_a_repeated_item_is_not_added()
        => Assert.Equal([1u, 1_000_020u], Fish(Seafood(10), Seafood(0), Seafood(22, " "), Seafood(23, icon: 0), Seafood(20), Seafood(20)).Rows.Select(r => r.Id));

    [Fact]
    [Trait("Spec", "R-756")]
    [Trait("Category", "Adversarial")]
    public void The_former_tab_is_only_a_name()
    {
        Assert.True(Sections.IsKnown("Tackle")); // a tab again since R-1221
        Assert.False(Fates.HasState(CollectibleKind.Tackle));
        Assert.Equal((32, 33, 34, 35), ((int)CollectibleKind.Tackle, (int)CollectibleKind.Gardening, (int)CollectibleKind.Vessel, (int)CollectibleKind.Monster));
    }
}

[Trait("Feature", "F74")]
public sealed class F74Tests
{
    private static readonly QuestPlace Here = new(null, "Thanalan", 1, 0, 2, 3, 4, 100, 0, 0);

    [Fact]
    [Trait("Spec", "R-760")]
    public void One_name_is_one_line_with_everything_known()
    {
        var c = Monsters.Build(
        [
            new MonsterRow(5, "Coblyn") { Items = [7] },
            new MonsterRow(9, "coblyn") { Rank = 2, Icon = 84, Zones = [new MonsterZone("Thanalan", "Région", 0)] },
            new MonsterRow(3, "Allié"),
        ]);
        Assert.Equal(["Allié", "Coblyn"], c.Rows.OrderBy(r => r.Order).Select(r => r.Name));
        var line = c.Details[5];
        Assert.Equal((2, 84u, "Thanalan", 7u), (line.Rank, line.Icon, line.Zones[0].Name, line.Items[0]));
        Assert.Equal((5u, 5u, 3u), (c.Lines[5], c.Lines[9], c.Lines[3]));
        Assert.Equal("2.0", c.Patches[5]);
    }

    [Fact]
    [Trait("Spec", "R-761")]
    public void Each_kind_is_a_source()
    {
        var c = Monsters.Build(
        [
            new MonsterRow(1, "a") { Rank = 3, Contract = true, Log = true, Zones = [new MonsterZone("Z")] },
            new MonsterRow(2, "b") { Duties = [new MonsterDuty("Sastasha", 1, null)] },
            new MonsterRow(3, "c") { Items = [1] },
            new MonsterRow(4, "d"),
        ]);
        Assert.Equal([Monsters.HuntS, Monsters.Contract, Monsters.Log], c.Sources.For(1).Select(s => s.Category));
        Assert.Equal([Monsters.Boss, Monsters.Known, Monsters.NameOnly], new uint[] { 2, 3, 4 }.Select(i => Assert.Single(c.Sources.For(i)).Category));
        Assert.Equal(["Z", "Sastasha", "", ""], new uint[] { 1, 2, 3, 4 }.Select(i => c.Sources.For(i)[0].Label));
        Assert.Contains(Monsters.NameOnly, MiscItems.ExclusionOf(CollectibleKind.Monster));
        Assert.DoesNotContain(Monsters.NameOnly, MiscItems.ExclusionOf(CollectibleKind.Misc));
        Assert.Empty(MiscItems.ExclusionOf(CollectibleKind.Mount));
    }

    [Fact]
    [Trait("Spec", "R-762")]
    public void A_known_place_wins_over_the_zone_alone()
    {
        var c = Monsters.Build([new MonsterRow(1, "a") { Zones = [new MonsterZone("Thanalan"), new MonsterZone("Thanalan", "Région", 0, Here), new MonsterZone("Z2"), new MonsterZone("Z3"), new MonsterZone("Z4")] }]);
        Assert.Equal(["Thanalan", "Z2", "Z3", "Z4"], c.Details[1].Zones.Select(z => z.Name));
        Assert.Equal(("Thanalan, Z2, Z3…", Here), (c.Sources.For(1)[0].Label, c.Sources.For(1)[0].Place));
        Assert.Equal("Région", Assert.Single(c.Facets.Single(f => f.Id == FacetBuilder.RegionFacet).Options).Key);
    }

    [Fact]
    [Trait("Spec", "R-763")]
    public void The_page_leads_to_places_duties_and_items()
    {
        var duty = new InfoTarget(InfoKind.Duty, 4, CollectibleKind.Dungeon);
        var monster = new MonsterRow(1, "coblyn") { Rank = 1, Zones = [new MonsterZone("Thanalan", null, 0, Here)], Duties = [new MonsterDuty("Sastasha", 6, duty)], Items = [7, 8] };
        QuestInfoRow[] page = [.. Monsters.Rows(monster, id => id == 8 ? null : F63Data.Item(id), _ => null, Language.French)];
        Assert.Equal(["Type|Chasse, rang B, Boss d'instance"], Monsters.Fixed(monster, Language.French).Select(r => $"{r.Label}|{r.Value}"));
        Assert.Equal(["Coblyn", "Lieux d'apparition", "Thanalan", "Instances", "Sastasha", "Butin", "Objet 7"], page.Select(r => r.IsHeader ? r.Label : r.Value)); // R-855
        Assert.Equal((Here, duty, new InfoTarget(InfoKind.Item, 7)), (page[2].Place, page[4].Inside, page[6].Inside));
    }

    [Fact]
    [Trait("Spec", "R-763")]
    [Trait("Category", "Adversarial")]
    public void A_name_alone_has_nothing_to_show()
    {
        var monster = new MonsterRow(1, "Koana") { Items = [5] };
        Assert.Empty(Monsters.Fixed(monster, Language.French));
        Assert.Single(Monsters.Rows(monster, _ => null, _ => null, Language.French));
    }

    [Fact]
    [Trait("Spec", "R-760")]
    [Trait("Category", "Adversarial")]
    public void Row_zero_and_blank_names_are_left_out() => Assert.Empty(Monsters.Build([new MonsterRow(0, "x"), new MonsterRow(1, " "), new MonsterRow(2, null)]).Rows);

    [Fact]
    [Trait("Spec", "R-760")]
    [Trait("Category", "Adversarial")]
    public void A_monster_needs_no_icon() => Assert.Single(CollectibleCatalogBuilder.Build(CollectibleKind.Monster, [new RawCollectible(1, "x", 0, 1)]));

    [Property]
    [Trait("Spec", "I-760")]
    public bool Every_row_leads_to_the_line_of_its_name(byte[] names)
    {
        var rows = names.Select((n, i) => new MonsterRow((uint)i + 1, i % 2 == 0 ? $"M{n % 9}" : $"m{n % 9}")).ToList();
        var c = Monsters.Build(rows);
        return c.Rows.Count == names.Select(n => n % 9).Distinct().Count() && rows.All(r => string.Equals(c.Details[c.Lines[r.Id]].Name, r.Name, StringComparison.OrdinalIgnoreCase));
    }
}
