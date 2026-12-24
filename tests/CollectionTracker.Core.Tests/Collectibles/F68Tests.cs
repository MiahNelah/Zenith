using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F68")]
public sealed class F68Tests
{
    private static MiscRow Row(uint id, uint type = 1, string? typeName = "Pierre", int order = 1, int level = 1, string? name = "objet", uint icon = 5) => new(id, name is null ? null : $"{name} {id}", icon, type, typeName, order, level);

    private static MiscCatalog Build(IEnumerable<MiscRow> rows, IEnumerable<uint>? taken = null, Func<uint, IEnumerable<OriginKind>>? kinds = null)
        => MiscItems.Build(rows, (taken ?? []).ToHashSet(), kinds ?? (_ => []), Language.French);

    [Fact]
    [Trait("Spec", "R-720")]
    public void What_another_tab_has_is_left_out() => Assert.Equal([1u, 3u], Build([Row(1), Row(2), Row(3)], [2]).Rows.Select(r => r.Id));

    [Fact]
    [Trait("Spec", "R-720")]
    public void The_tab_is_the_last_one() => Assert.Equal("Misc", SubTabs.Leaders(Sections.DefaultOrder)[^1]);

    [Fact]
    [Trait("Spec", "R-721")]
    public void They_have_no_state()
    {
        Assert.Equal(20, MiscItems.Kinds.Count);
        Assert.All(MiscItems.Kinds, k => Assert.False(Fates.HasState(k)));
        Assert.False(Fates.HasState(CollectibleKind.Fate));
        Assert.True(Fates.HasState(CollectibleKind.Craft));
    }

    [Fact]
    [Trait("Spec", "R-721")]
    public void Types_follow_the_order_of_the_game()
    {
        var c = Build([Row(1, 9, "Bois", 2), Row(2, 4, "Pierre", 1), Row(3, 9, "Bois", 2)]);
        Assert.Equal(["Pierre", "Bois"], c.Facets.Single(f => f.Id == FacetBuilder.TypeFacet).Options.Select(o => o.Label));
        Assert.Equal("Bois", c.Types[3]);
        Assert.Equal([2u, 1u, 3u], c.Rows.OrderBy(r => r.Order).Select(r => r.Id));
    }

    [Fact]
    [Trait("Spec", "R-721")]
    public void A_line_says_how_to_get_it()
    {
        var c = Build([Row(1), Row(2)], kinds: id => id == 1 ? [OriginKind.Shop, OriginKind.Gathering, OriginKind.Shop] : []);
        Assert.Equal(["Récolte, Marchand", ""], new uint[] { 1, 2 }.Select(id => Assert.Single(c.Sources.For(id)).Label));
        Assert.Contains(c.Facets, f => f.Id == Origins.OriginFacet);
    }

    [Fact]
    [Trait("Spec", "R-723")]
    public void Obsolete_items_have_their_own_source()
    {
        var c = Build([Row(1, 4), Row(2, MiscItems.ObsoleteType, "Objet désuet"), Row(3, 4) with { Retired = true }]);
        Assert.Equal([MiscItems.Item, MiscItems.Obsolete, MiscItems.Obsolete], new uint[] { 1, 2, 3 }.Select(id => Assert.Single(c.Sources.For(id)).Category));
    }

    [Theory]
    [Trait("Spec", "R-723")]
    [InlineData(new string[0], new string[0], 0)]
    [InlineData(new[] { "Obsolete" }, new[] { "obsolete" }, 0)]
    [InlineData(new string[0], new[] { "Obsolete" }, 1)]
    [InlineData(new[] { "Obsolete", "Item" }, new[] { "Obsolete" }, 1)]
    [InlineData(new[] { "Item" }, new[] { "Obsolete" }, 2)]
    public void A_filter_is_active_when_it_differs_from_its_default(string[] excluded, string[] byDefault, int changes)
        => Assert.Equal(changes, FilterChoices.Changed(excluded.ToHashSet(StringComparer.OrdinalIgnoreCase), byDefault.ToHashSet(StringComparer.OrdinalIgnoreCase)));

    [Theory]
    [Trait("Spec", "R-720")]
    [InlineData(48u, CollectibleKind.Material)]
    [InlineData(45u, CollectibleKind.Material)]
    [InlineData(46u, CollectibleKind.Consumable)]
    [InlineData(57u, CollectibleKind.Furnishing)]
    [InlineData(95u, CollectibleKind.Painting)]
    [InlineData(64u, CollectibleKind.HouseExterior)]
    [InlineData(72u, CollectibleKind.HouseExterior)]
    [InlineData(73u, CollectibleKind.HouseInterior)]
    [InlineData(76u, CollectibleKind.OutdoorFurnishing)]
    [InlineData(77u, CollectibleKind.Furnishing)]
    [InlineData(78u, CollectibleKind.Tabletop)]
    [InlineData(79u, CollectibleKind.WallMounted)]
    [InlineData(80u, CollectibleKind.Furnishing)]
    [InlineData(58u, CollectibleKind.Materia)]
    [InlineData(55u, CollectibleKind.Dye)]
    [InlineData(33u, CollectibleKind.Tackle)]
    [InlineData(62u, CollectibleKind.Misc)] // R-1292
    [InlineData(63u, CollectibleKind.OtherMisc)]
    [InlineData(94u, CollectibleKind.FadedRoll)]
    [InlineData(100u, CollectibleKind.Currency)]
    [InlineData(47u, CollectibleKind.Fish)]
    [InlineData(82u, CollectibleKind.Gardening)]
    [InlineData(104u, CollectibleKind.Vessel)]
    [InlineData(39u, CollectibleKind.Misc)]
    [InlineData(61u, CollectibleKind.Misc)]
    [InlineData(9999u, CollectibleKind.Misc)]
    public void Each_type_has_its_tab(uint type, CollectibleKind kind) => Assert.Equal(kind, MiscItems.KindOf(type));

    [Property]
    [Trait("Spec", "I-720")]
    public bool Each_item_is_in_exactly_one_tab(byte[] types)
    {
        var tabs = MiscItems.BuildAll(types.Select((t, i) => Row((uint)i + 1, t)), new HashSet<uint>(), _ => [], Language.French);
        return tabs.Count == MiscItems.Kinds.Count && tabs.SelectMany(t => t.Value.Rows).Select(r => r.Id).Order().SequenceEqual(types.Select((t, i) => (Type: (uint)t, Id: (uint)i + 1)).Where(i => i.Type != MiscItems.Seafood).Select(i => i.Id));
    }

    [Property]
    [Trait("Spec", "I-724")]
    public bool Groups_keep_every_tab_in_order(byte[] tabs)
    {
        var order = tabs.Distinct().Select(t => $"{t}").ToList();
        bool Second(string id) => id.Length == 2;
        var grouped = TabOrder.Grouped(order, Second);
        return grouped.SequenceEqual([.. order.Where(t => !Second(t)), .. order.Where(Second)]);
    }

    [Fact]
    [Trait("Spec", "R-724")]
    public void Information_tabs_close_the_default_order()
        => Assert.Equal(
            ["SideContent", "Voyage", "Event", "Fate", "Monster", "Npc", "KeyItem", "Material", "Consumable", "Furnishing", "Materia", "Dye", "Gardening", "Vessel", "Misc"],
            SubTabs.Leaders(Sections.DefaultOrder).SkipWhile(s => !Sections.IsInformation(s)));

    [Fact]
    [Trait("Spec", "R-723")]
    [Trait("Category", "Adversarial")]
    public void Obsolete_is_a_source_and_not_a_type_to_choose()
    {
        var types = Build([Row(1, 4), Row(2, 5, "Autre"), Row(3, MiscItems.ObsoleteType, "Objet désuet")]).Facets.Single(f => f.Id == FacetBuilder.TypeFacet);
        Assert.Equal(["4", "5"], types.Options.Select(o => o.Key).Order());
    }

    [Fact]
    [Trait("Spec", "R-721")]
    [Trait("Category", "Adversarial")]
    public void A_single_type_is_no_filter() => Assert.DoesNotContain(Build([Row(1), Row(2)]).Facets, f => f.Id == FacetBuilder.TypeFacet);

    [Property]
    [Trait("Spec", "I-720")]
    public bool An_item_is_here_or_elsewhere(byte[] ids, byte[] taken)
    {
        var elsewhere = taken.Select(t => (uint)t).ToHashSet();
        var here = Build(ids.Select(i => Row(i)), elsewhere).Rows.Select(r => r.Id).ToList();
        return !here.Any(elsewhere.Contains) && here.Count == here.Distinct().Count() && ids.All(i => i == 0 || elsewhere.Contains(i) || here.Contains(i));
    }

    [Theory]
    [Trait("Spec", "R-720")]
    [Trait("Category", "Adversarial")]
    [InlineData(0u, "x", 5u)]
    [InlineData(1u, null, 5u)]
    [InlineData(1u, "x", 0u)]
    public void Empty_rows_are_not_items(uint id, string? name, uint icon) => Assert.Empty(Build([Row(id, name: name, icon: icon)]).Rows);

    [Fact]
    [Trait("Spec", "R-720")]
    [Trait("Category", "Adversarial")]
    public void A_blank_name_is_not_an_item() => Assert.Empty(Build([Row(1) with { Name = "  " }]).Rows);

    [Fact]
    [Trait("Spec", "R-721")]
    [Trait("Category", "Adversarial")]
    public void A_nameless_type_is_no_option()
    {
        var c = Build([Row(1, 0, " "), Row(2, 3, null)]);
        Assert.Equal(2, c.Rows.Count);
        Assert.DoesNotContain(c.Facets, f => f.Id == FacetBuilder.TypeFacet);
        Assert.Empty(c.Types);
    }

    [Fact]
    [Trait("Spec", "R-721")]
    [Trait("Category", "Adversarial")]
    public void Two_types_of_the_same_name_stay_apart() => Assert.Equal(2, Build([Row(1, 1, "Divers"), Row(2, 2, "Divers")]).Facets.Single(f => f.Id == FacetBuilder.TypeFacet).Options.Count);

    [Fact]
    [Trait("Spec", "R-720")]
    [Trait("Category", "Adversarial")]
    public void Nothing_at_all_is_an_empty_tab() => Assert.Empty(Build([]).Rows);
}
