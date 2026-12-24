using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F108")]
public sealed class F108Tests
{
    private static NpcRow Npc(uint id, string? name, string? zone = null, NpcRoles roles = NpcRoles.None, string? title = null) => new(id, name) { Zone = zone, Roles = roles, Title = title };

    private static NpcCatalog Build(params NpcRow[] people) => Npcs.Build(people, Language.French);

    [Fact]
    [Trait("Spec", "R-1100")]
    [Trait("Category", "Adversarial")]
    public void No_name_no_line_and_a_repeated_number_counts_once()
    {
        Assert.Empty(Build(Npc(1, null), Npc(2, "  "), Npc(0, "x")).Rows);
        Assert.Equal([1u], Assert.Single(Build(Npc(1, "a"), Npc(1, "b"))
            .Details).Value.Ids);
        Assert.Empty(Build().Facets.SelectMany(f => f.Values));
    }

    [Fact]
    [Trait("Spec", "R-1101")]
    public void The_sources()
    {
        var c = Build(Npc(1, "a", "Gridania", NpcRoles.Quests | NpcRoles.Merchant, "Tavernière") with { Expansion = 0, Region = "Sombrelinceul" }, Npc(2, "b", "Gridania"), Npc(3, "c"));
        Assert.Equal(["Marchand", "Donne des quêtes"], c.Sources.For(1).Select(s => Loc.Get(Language.French, Npcs.Labels[s.Category])));
        Assert.Equal((Npcs.Known, Npcs.NameOnly), (c.Sources.For(2)[0].Category, c.Sources.For(3)[0].Category));
        Assert.Equal(("Gridania", "Tavernière"), (c.Sources.For(1)[0].Facts!.Place, c.Sources.For(1)[0].Facts!.Type));
        Assert.Equal([1u], c.Patches.Keys);
    }

    [Fact]
    [Trait("Spec", "R-1101")]
    [Trait("Category", "Adversarial")]
    public void A_tab_without_state_that_hides_the_names_alone()
    {
        Assert.False(Fates.HasState(CollectibleKind.Npc));
        Assert.Equal([Npcs.NameOnly], MiscItems.ExclusionOf(CollectibleKind.Npc));
        Assert.True(Sections.IsKnown("Npc"));
        Assert.Single(CollectibleCatalogBuilder.Build(CollectibleKind.Npc, Build(Npc(5, "a")).Rows, CollectibleVariants.For(CollectibleKind.Npc))); // without icon
        Assert.Equal([ItemAction.UnlockQuest], ItemMenus.KindActions(CollectibleKind.Npc, RowStatus.Unknown, hasQuest: true));
    }

    [Fact]
    [Trait("Spec", "R-1102")]
    public void His_page()
    {
        var npc = Npc(1, "a", "Gridania", NpcRoles.Quests, "Tavernière") with { People = "Élézéenne", Quests = [new(9, "Tard", 50), new(8, "Tôt", 5)], Cards = [3, 9, 4] };
        Assert.Equal(["Tavernière", "Élézéenne", "Donne des quêtes", "Gridania"], Npcs.Fixed(npc, Language.French).Select(r => r.Value));
        Assert.Equal([8u, 9u], Npcs.Quests("a", npc, Language.French).Where(r => !r.IsHeader).Select(r => r.Quest));
        Assert.Equal([3u, 4u], Npcs.Cards("a", npc, id => id == 9 ? null : new LootItem(id, $"c{id}", 1, false, null), Language.French).Where(r => !r.IsHeader).Select(r => r.Inside!.Id));
    }

    [Fact]
    [Trait("Spec", "R-1102")]
    [Trait("Category", "Adversarial")]
    public void Nothing_to_say_says_nothing()
    {
        Assert.Empty(Npcs.Fixed(Npc(1, "a"), Language.French));
        Assert.False(InfoPages.Useful(Npcs.Quests("a", Npc(1, "a"), Language.French)));
        Assert.False(InfoPages.Useful(Npcs.Cards("a", Npc(1, "a"), _ => null, Language.French)));
    }

    [Property]
    [Trait("Spec", "I-1100")]
    [Trait("Category", "Adversarial")]
    public bool Every_number_is_in_one_line(byte[] seeds)
    {
        NpcRow[] people = [.. (seeds ?? []).Select((s, i) => Npc((uint)i + 1, $"n{s % 3}", (s / 3 % 3) switch { 0 => null, var z => $"z{z}" }, (NpcRoles)(s / 9 % 4), s > 128 ? "t" : null))];
        var c = Build(people);
        return c.Details.Values.SelectMany(d => d.Ids).Order().SequenceEqual(people.Select(p => p.Id)) && c.Lines.All(l => c.Details[l.Value].Ids.Contains(l.Key)) && c.Rows.Count == c.Details.Count;
    }
}
