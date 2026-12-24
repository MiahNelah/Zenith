using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F116")]
public sealed class F116Tests
{
    private static readonly AreaRow[] Zones =
    [
        new(732, "Eurêka Anemos", Areas.Eureka) { Level = 70, Expansion = 2, Quest = 68614, QuestName = "Eurêka, l'île mystérieuse", Region = "???" },
        new(763, "Eurêka Pagos", Areas.Eureka), new(795, "Eurêka Pyros", Areas.Eureka),
        new(915, "Gangos", Areas.Bozja), new(920, "Front sud de Bozja", Areas.Bozja), new(975, "Hauts plateaux de Zadnor", Areas.Bozja),
    ];

    private static IEnumerable<uint> With(string group, string label) => Zones.Where(z => Areas.Has(z, new SetSource(group, label), Zones)).Select(z => z.Id);

    private static LootItem Item(uint id) => new(id, $"i{id}", 1, false, null);

    private static Shelf Shop(string name, params uint[] items) => new(name, [.. items.Select(i => new Good(Item(i), new Origin(OriginKind.Shop, "10")))]);

    [Fact]
    [Trait("Spec", "R-1180")]
    public void Every_zone_is_in_one_tab_once()
    {
        Assert.All(Areas.All, a => Assert.Contains(a.Tab, Areas.Kinds));
        Assert.Equal(Areas.All.Sum(a => a.Territories.Count), Areas.All.SelectMany(a => a.Territories).Distinct().Count());
        Assert.All(Areas.All, a => Assert.True((a.Content | a.Quest) != 0));
        Assert.All(Areas.Kinds, k => Assert.False(Fates.HasState(k)));
        Assert.All(Areas.Kinds, k => Assert.True(Sections.IsInformation(k.ToString())));
    }

    [Fact]
    [Trait("Spec", "R-1180")]
    [Trait("Category", "Adversarial")]
    public void The_Bozja_raids_stay_among_the_raids()
    {
        Assert.Equal(CollectibleKind.Raid, Duties.KindOf(29));
        Assert.DoesNotContain(Areas.All, a => a.Content is 760 or 761);
    }

    [Fact]
    [Trait("Spec", "R-1180")]
    [Trait("Category", "Adversarial")]
    public void A_saved_order_that_names_the_old_tab_has_the_new_one_once()
    {
        Assert.DoesNotContain("Diadem", Sections.All);
        var order = TabOrder.Apply(["Mount", "FieldOperation", "Diadem", "Firmament"], Sections.DefaultOrder);
        Assert.DoesNotContain("FieldOperation", order);
        Assert.DoesNotContain("Diadem", order);
        Assert.Single(order, s => s == "SideContent");
        Assert.Single(order, s => s == "Eureka");
    }

    [Fact]
    [Trait("Spec", "R-1183")]
    [Trait("Category", "Adversarial")]
    public void Lines_that_need_no_title_have_none()
        => Assert.Equal(["n", "", "b", ""], Areas.Sections("n", [("", [new QuestInfoRow("", "x")]), ("b", [new QuestInfoRow("", "y")])]).Select(r => r.Label));

    [Fact]
    [Trait("Spec", "R-1181")]
    public void The_lines_of_a_tab()
    {
        var c = Areas.Build(Zones, g => g == Areas.Eureka ? "Eurêka" : g);
        Assert.Equal(Zones.Select(z => z.Id), c.Rows.Select(r => r.Id));
        Assert.Equal(["Eurêka", "Bozja"], c.Facets[0].Options.Select(o => o.Label));
        Assert.Equal(68614u, c.Duties[732].UnlockedBy);
        var cells = RowCells.Values(RowCells.Of(CollectibleKind.Eureka), new RowFacts(c.Sources.For(732), null, x => x, s => s.Label));
        Assert.Equal(["Eurêka, l'île mystérieuse", "70", string.Empty], cells); // R-1367: the rewards, not known here
    }

    [Fact]
    [Trait("Spec", "R-1181")]
    [Trait("Category", "Adversarial")]
    public void A_zone_without_name_or_number_or_twice()
    {
        Assert.Equal([5u], Areas.Build([new(0, "a", "g"), new(4, "  ", "g"), new(5, " b ", "g"), new(5, "c", "g"), new(6, null, "g")], g => g).Rows.Select(r => r.Id));
        Assert.Empty(Areas.Build([], g => g).Rows);
    }

    [Theory]
    [Trait("Spec", "R-1184")]
    [Trait("Category", "Adversarial")]
    [InlineData(Areas.Eureka, "Coffre verrouillé d'Anemos", new uint[] { 732 })]
    [InlineData(Areas.Eureka, "Eurêka PAGOS/Pyros/Hydatos : Coffre d'argent", new uint[] { 763, 795 })]
    [InlineData(Areas.Eureka, "Coffre roussi - Eureka", new uint[] { 732, 763, 795 })]
    [InlineData(Areas.Eureka, "", new uint[] { 732, 763, 795 })]
    [InlineData(Areas.Bozja, "3 cristaux bozjiens", new uint[] { 915, 920, 975 })]
    [InlineData(Areas.Bozja, "Coffre verrouillé du Front sud de Bozja", new uint[] { 920 })]
    [InlineData("Raid", "Eurêka Anemos", new uint[0])]
    public void A_source_belongs_to_the_zones_it_names(string group, string label, uint[] zones) => Assert.Equal(zones, With(group, label));

    [Property]
    [Trait("Spec", "R-1184")]
    public bool A_source_of_a_content_is_always_somewhere(string? label) => With(Areas.Bozja, label ?? string.Empty).Any() && With(Areas.Eureka, label ?? string.Empty).Any();

    [Fact]
    [Trait("Spec", "R-1182")]
    public void What_stays_at_the_top()
    {
        var rows = Areas.Fixed(Zones[0], "Eurêka", new QuestState(RowStatus.Owned, "Terminée", new WishLink("Quest", 0, "x")), [(9, "Castrum", null), (10, "Dalriada", null)], Language.French);
        Assert.Equal(["Eurêka", "70", "Eurêka, l'île mystérieuse", "Castrum", "Dalriada"], rows.Select(r => r.Value)); // "???" is not a region
        Assert.Equal((68614u, RowStatus.Owned), (rows[2].Quest, rows[2].Status!.Value));
        Assert.Equal(new InfoTarget(InfoKind.Duty, 9, CollectibleKind.Raid), rows[3].Inside);
    }

    [Fact]
    [Trait("Spec", "R-1182")]
    [Trait("Category", "Adversarial")]
    public void Nothing_known_nothing_said() => Assert.Equal(["Bozja"], Areas.Fixed(Zones[3], "Bozja", null, [], Language.French).Select(r => r.Value));

    [Fact]
    [Trait("Spec", "R-1183")]
    [Trait("Category", "Adversarial")]
    public void The_same_shop_is_shown_once_with_all_its_keepers()
    {
        var shelves = Areas.Shelves([("A", [Shop("Armes", 1, 2), Shop("Vide")]), ("B", [Shop("Armes", 1, 2)]), ("C", [Shop("Armes", 1)]), ("A", [Shop("Armes", 1, 2), Shop("", 3)])]);
        Assert.Equal(["A, B - Armes", "C - Armes", "A"], shelves.Select(s => s.Name));
        Assert.Empty(Areas.Shelves([]));
    }

    [Fact]
    [Trait("Spec", "R-1183")]
    [Trait("Category", "Adversarial")]
    public void An_empty_section_has_no_title()
    {
        Assert.Equal(["n", "b", ""], Areas.Sections("n", [("a", []), ("b", [new QuestInfoRow("", "x")])]).Select(r => r.Label));
        Assert.False(InfoPages.Useful(Areas.Sections("n", [("a", [])])));
        Assert.Equal(7, Enum.GetValues<AreaPage>().Select(p => Areas.LabelOf(p)).Distinct().Count());
    }
}
