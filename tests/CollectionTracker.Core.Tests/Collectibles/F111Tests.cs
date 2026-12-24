using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F111")]
public sealed class F111Tests
{
    private static NpcRow Npc(uint id, string name, string? zone = null, NpcBody? body = null) => new(id, name) { Zone = zone, Body = body };

    private static NpcBody Human(bool proper, string look, string people = "1 0 2") => new(proper, 0, people, look);

    private static NpcCatalog Build(params NpcRow[] people) => Npcs.Build(people, Language.French);

    private static LootItem Item(uint id) => new(id, $"o{id}", id + 500, false, null);

    [Fact]
    [Trait("Spec", "R-1130")]
    public void A_proper_name_is_one_person_whatever_he_wears()
    {
        var c = Build(Npc(1, "Alphinaud", "A", Human(true, "x")), Npc(2, "alphinaud ", "B", Human(true, "y")), Npc(3, "Alphinaud", null, Human(true, "z", "5 1 9")));
        Assert.Equal([1u, 3u], c.Details.Keys.Order());
        Assert.Equal(["A", "B"], c.Details[1].Places.Select(p => p.Zone));
    }

    [Fact]
    [Trait("Spec", "R-1130")]
    [Trait("Category", "Adversarial")]
    public void Never_the_name_alone()
    {
        Assert.Equal(2, Build(Npc(1, "domestique", "A", Human(false, "x")), Npc(2, "domestique", "A", Human(false, "y"))).Details.Count);
        Assert.Single(Build(Npc(1, "domestique", "A", Human(false, "x")), Npc(2, "domestique", "B", Human(false, "x"))).Details);
        Assert.Equal(2, Build(Npc(1, "mog", "A", new NpcBody(false, 7, null, null)), Npc(2, "mog", "B", new NpcBody(false, 7, null, null))).Details.Count);
        Assert.Equal(2, Build(Npc(1, "???", "A", Human(true, "x")), Npc(2, "???", "B", Human(true, "y"))).Details.Count);
    }

    [Fact]
    [Trait("Spec", "R-1131")]
    public void Everything_is_put_together()
    {
        var body = Human(true, "x");
        var c = Build(
            Npc(1, "Gerolt", "Mor Dhona", body) with { Expansion = 0, Region = "MD", Title = "Forgeron", Quests = [new(8, "q", 1)], Sells = true, Roles = NpcRoles.Quests },
            Npc(2, "Gerolt", "Azys Lla", body) with { Expansion = 1, Region = "AS", Title = "forgeron", Quests = [new(8, "q", 1), new(9, "r", 2)], Exchanges = true, Cards = [4], Roles = NpcRoles.Cards },
            Npc(3, "Gerolt", "Azys Lla", body) with { Expansion = 1, Region = "AS" });
        var one = Assert.Single(c.Details).Value;
        Assert.Equal(("Forgeron", 0, NpcRoles.Quests | NpcRoles.Cards, true, true), (one.Title, one.Expansion, one.Roles, one.Sells, one.Exchanges));
        Assert.Equal([8u, 9u], one.Quests.Select(q => q.Id));
        Assert.Equal(["AS", "MD"], c.Facets.First(f => f.Id == FacetBuilder.RegionFacet).Of(1).Order());
        Assert.Equal("Mor Dhona (+1)", c.Sources.For(1)[0].Facts!.Place);
        Assert.Equal(2, Npcs.Fixed(one, Language.French).Count(r => r.Scrolls));
    }

    [Fact]
    [Trait("Spec", "R-1132")]
    public void Four_answers()
    {
        var c = Build(Npc(1, "a", "A") with { Sells = true, Cards = [3] }, Npc(2, "b", "A"));
        IEnumerable<string> Of(uint id) => Npcs.Columns.Select(f => c.Facets.First(x => x.Id == f).Of(id).Single());
        Assert.Equal([ItemFilters.Yes, ItemFilters.No, ItemFilters.No, ItemFilters.Yes, ItemFilters.No], Of(1));
        Assert.All(Of(2), v => Assert.Equal(ItemFilters.No, v));
        var cells = ColumnChoices.Optional(CollectibleKind.Npc, RowCells.Of(CollectibleKind.Npc), new OptionalFacts(c.Facets, _ => null, _ => null, _ => null, System.Globalization.CultureInfo.InvariantCulture), [1, 2]);
        Assert.Equal([Text.NpcGoods, Text.NpcCards], cells.Where(x => x.Column.Answer).Select(x => x.Column.Heading));
        Assert.All(cells.Where(x => x.Column.Answer), x => Assert.False(x.Column.Optional));
    }

    [Fact]
    [Trait("Spec", "R-1133")]
    [Trait("Category", "Adversarial")]
    public void The_quests_have_no_title_but_an_icon_and_a_state()
    {
        var npc = Npc(1, "a") with { Quests = [new(9, "Tard", 50, 71221), new(8, "Tôt", 5, 71201)] };
        var state = new QuestState(RowStatus.Owned, "Terminée", new WishLink("Quest", 0, "x"));
        var rows = Npcs.Quests("a", npc, Language.French, id => id == 8 ? state : null);
        Assert.Equal(string.Empty, rows[1].Label);
        Assert.True(rows[1].IsHeader);
        Assert.Equal([(71201u, (RowStatus?)RowStatus.Owned), (71221u, null)], rows.Skip(2).Select(r => (r.Cells![0].Icon, r.Status)));
        Assert.Equal(InfoHeights.Row + InfoHeights.Headings, InfoHeights.Plan([.. rows.Take(2)]).Total);
        Assert.False(InfoParts.Of(rows[1]).Title);
        Assert.Single(Npcs.Quests("a", Npc(1, "a"), Language.French));
    }

    [Fact]
    [Trait("Spec", "R-1134")]
    [Trait("Category", "Adversarial")]
    public void The_prices_end_at_the_right()
    {
        var goods = new[] { 5u, 60000u }.Select(p => new Good(Item(p), new Origin(OriginKind.Shop, $"{p}") { Icon = 1 })).ToList();
        var rows = InfoTable.Fit(Merchants.Rows("m", [new Shelf("", goods)], Language.French), t => t.Length * 7f, 500f);
        var price = rows.Where(r => r.Cells is not null).Select(r => r.Cells![^1]).ToList();
        Assert.All(price, c => Assert.True(c.Number && Math.Abs(c.Left + c.Room - 500f) < 0.5f, $"{c.Left} {c.Room}"));
    }

    [Fact]
    [Trait("Spec", "R-1135")]
    public void How_to_play()
    {
        var npc = Npc(1, "a", "Gridania") with { Cards = [3], Matches = [new CardMatch(10, ["Toutes sur table"], true) { Quests = [new(7, "Q", 1)] }] };
        var rows = Npcs.Cards("a", npc, Item, Language.French);
        Assert.Equal(["Gridania", "Toutes sur table, Règles régionales", "10", "À toute heure", "Q", "o3"], rows.Where(r => !r.IsHeader).Select(r => r.Value));
        Assert.All(rows.Where(r => !r.IsHeader && r.ItemId == 0), r => Assert.True(r.Compact && r.Beside is null));
        Assert.Equal(("À toute heure", null, false), (rows[4].Value, rows[4].Met, rows[4].Near));
        Assert.True(Npcs.Cards("a", npc, Item, Language.French, null, 0)[4].Met);
    }

    [Theory]
    [Trait("Spec", "R-1137")]
    [Trait("Category", "Adversarial")]
    [InlineData(1080, true, false)]
    [InlineData(0, true, false)]
    [InlineData(179, true, false)]
    [InlineData(180, null, false)]
    [InlineData(874, null, false)] // 206 minutes of Eorzea: just over 10 on Earth
    [InlineData(875, null, true)]
    [InlineData(1079, null, true)]
    public void The_hours_at_a_time_of_the_day(int minute, bool? met, bool near)
    {
        var npc = Npc(1, "a") with { Cards = [3], Matches = [new CardMatch(10, [], false, 1080, 180)] };
        var hours = Npcs.Cards("a", npc, Item, Language.French, null, minute).Single(r => r.Label == Loc.Get(Language.French, Text.CardHours));
        Assert.Equal(("18:00 – 03:00", met, near), (hours.Value, hours.Met, hours.Near));
    }

    [Property]
    [Trait("Spec", "R-1134")]
    [Trait("Category", "Adversarial")]
    public bool The_state_has_its_room_before_the_price(byte name, byte price, bool state)
    {
        const float State = 94f;
        var good = new Good(new LootItem(1, new string('n', name + 1), 5, false, state ? new QuestState(RowStatus.Missing, "Manquant", new WishLink("Quest", 0, "x")) : null), new Origin(OriginKind.Shop, new string('9', price + 1)) { Icon = 1 });
        var cells = InfoTable.Fit(Merchants.Rows("m", [new Shelf("", [good])], Language.French), t => t.Length * 7f, 500f)[^1].Cells!;
        return cells[0].Left + cells[0].Room + (state ? State : 0f) <= cells[1].Left + 0.01f && cells[1].Left + cells[1].Room <= 500.01f && cells[1].Room > 0f;
    }

    [Fact]
    [Trait("Spec", "R-1136")]
    public void The_category_is_hidden_at_first()
    {
        var own = RowCells.Of(CollectibleKind.Npc);
        Assert.Equal([Text.NpcTitle, Text.InfoPlace], ColumnChoices.Chosen(own, null).Select(c => c.Column.Heading));
        Assert.True(ColumnChoices.Preset(CollectibleKind.Npc));
        Assert.False(ColumnChoices.Preset(CollectibleKind.Mount));
    }

    [Property]
    [Trait("Spec", "I-1100")]
    [Trait("Category", "Adversarial")]
    public bool Every_number_is_in_one_line(byte[] seeds)
    {
        NpcRow[] people = [.. (seeds ?? []).Select((s, i) => Npc((uint)i + 1, $"n{s % 3}", (s / 3 % 3) switch { 0 => null, var z => $"z{z}" },
            (s / 9 % 4) switch { 0 => null, 1 => Human(s > 128, $"{s % 5}"), 2 => new NpcBody(s > 128, 7, null, null), _ => new NpcBody(false, 0, null, null) }))];
        var c = Build(people);
        return c.Details.Values.SelectMany(d => d.Ids).Order().SequenceEqual(people.Select(p => p.Id)) && c.Rows.Count == c.Details.Count
               && c.Details.Values.All(d => d.Ids.Select(i => people[i - 1].Name).Distinct().Count() == 1);
    }

    [Theory]
    [Trait("Spec", "R-1130")]
    [Trait("Category", "Adversarial")]
    [InlineData(0, false)]
    [InlineData(2, true)]
    public void Without_place_nor_body_only_those_who_do_nothing_are_together(int roles, bool apart)
        => Assert.Equal(apart ? 2 : 1, Build(Npc(1, "x") with { Roles = (NpcRoles)roles }, Npc(2, "x") with { Roles = (NpcRoles)roles }).Details.Count);
}
