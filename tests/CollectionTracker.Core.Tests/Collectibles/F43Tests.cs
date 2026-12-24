using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

internal static class F43Data
{
    public static FishRow Fish(uint id, string? place = "Le Tillac", int level = 4, int? expansion = 0, string? name = null, uint icon = 29063)
        => new(id, 4000 + id, name ?? $"fish{id}", icon, place, level, expansion);

    public static VistaRow Vista(uint id, int? expansion, string? region = "Noscea", int min = 800, int max = 1159, string? name = null)
        => new(id, name ?? $"vista{id}", 81500 + id, "Limsa Lominsa", region, "Scruter", min, max, expansion);
}

[Trait("Feature", "F43")]
public sealed class FishingTests
{
    [Fact]
    [Trait("Spec", "R-461")]
    public void Rod_and_spear_fish_are_kept_with_their_items()
    {
        var catalog = Fishing.Build([F43Data.Fish(1), F43Data.Fish(2)], [F43Data.Fish(20000, level: 61)], Language.French);
        Assert.Equal([1u, 2u, 20000u], catalog.Rows.Select(r => r.Id));
        Assert.Equal(4001u, catalog.Items[1]);
        Assert.Equal(24000u, catalog.Items[20000]);
    }

    [Fact]
    [Trait("Spec", "R-461")]
    public void Rod_fish_come_before_spear_fish()
    {
        var catalog = Fishing.Build([F43Data.Fish(1500)], [F43Data.Fish(20001)], Language.French);
        var rows = catalog.Rows.OrderBy(r => r.Order).Select(r => r.Id);
        Assert.Equal([1500u, 20001u], rows);
    }

    [Fact]
    [Trait("Spec", "R-462")]
    public void A_fish_source_names_the_kind_place_and_level()
    {
        var catalog = Fishing.Build([F43Data.Fish(1)], [F43Data.Fish(20000, place: "Batteries de Rubis", level: 61)], Language.French);
        Assert.Equal(new Core.Sources.SetSource(Fishing.RodCategory, "Le Tillac, Niv. 4"), catalog.Sources.For(1).Single());
        Assert.Equal(new Core.Sources.SetSource(Fishing.SpearCategory, "Batteries de Rubis, Niv. 61"), catalog.Sources.For(20000).Single());
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(50, 0)]
    [InlineData(51, 1)]
    [InlineData(60, 1)]
    [InlineData(61, 2)]
    [InlineData(90, 4)]
    [InlineData(100, 5)]
    [Trait("Spec", "R-463")]
    public void The_level_gives_the_expansion(int level, int expansion) => Assert.Equal(expansion, Fishing.ExpansionOfLevel(level));

    [Fact]
    [Trait("Spec", "R-463")]
    public void The_zone_expansion_wins_over_the_level()
    {
        var catalog = Fishing.Build([F43Data.Fish(1, level: 30, expansion: 3), F43Data.Fish(2, level: 65, expansion: null)], [], Language.French);
        Assert.Equal("5.0", catalog.Patches[1]);
        Assert.Equal("4.0", catalog.Patches[2]);
        Assert.Equal(3, Expansions.FromPatch(catalog.Patches[1]));
    }

    [Property]
    [Trait("Spec", "R-461")]
    public bool Ids_say_which_log_they_belong_to(uint id)
        => Fishing.IsSpearfish(id) == (id >= Fishing.SpearfishBase);
}

[Trait("Feature", "F43")]
public sealed class VistaTests
{
    [Fact]
    [Trait("Spec", "R-465")]
    public void Vistas_are_numbered_within_their_expansion()
    {
        var catalog = Vistas.Build([F43Data.Vista(1, 0), F43Data.Vista(2, 0), F43Data.Vista(3, 1), F43Data.Vista(4, 1)], Language.French);
        var orders = catalog.Rows.ToDictionary(r => r.Id, r => r.Order);
        Assert.Equal(["001", "002", "001", "002"], new[] { 1u, 2u, 3u, 4u }.Select(id => Vistas.Number(orders[id])));
    }

    [Fact]
    [Trait("Spec", "R-465")]
    public void Game_order_is_expansion_then_rank()
    {
        var catalog = Vistas.Build([F43Data.Vista(1, 1), F43Data.Vista(2, 0), F43Data.Vista(3, 1)], Language.French);
        Assert.Equal([2u, 1u, 3u], catalog.Rows.OrderBy(r => r.Order).Select(r => r.Id));
    }

    [Fact]
    [Trait("Spec", "R-465")]
    public void A_vista_source_is_its_region_with_place_emote_and_time()
    {
        var catalog = Vistas.Build([F43Data.Vista(1, 0)], Language.French);
        Assert.Equal(new Core.Sources.SetSource("Noscea", "Limsa Lominsa, Scruter, 8:00–11:59"), catalog.Sources.For(1).Single());
        Assert.Equal("2.0", catalog.Patches[1]);
    }

    [Theory]
    [InlineData(800, 1159, "8:00–11:59")]
    [InlineData(1800, 459, "18:00–4:59")]
    [InlineData(0, 0, null)]
    [Trait("Spec", "R-465")]
    public void Time_windows_are_in_eorzea_hours(int min, int max, string? expected) => Assert.Equal(expected, Vistas.TimeWindow(min, max));

    [Property]
    [Trait("Spec", "R-465")]
    public bool Numbers_have_three_digits(byte expansion, ushort rank)
        => Vistas.Number((expansion % 10 * 1000) + 1 + (rank % 999)).Length == 3;
}

[Trait("Feature", "F43")]
public sealed class F43LabelTests
{
    [Fact]
    [Trait("Spec", "R-460")]
    public void The_tabs_have_french_titles()
    {
        Assert.Equal("Pêche", Loc.Get(Language.French, Text.TabFish));
        Assert.Equal("Carnet d'exploration", Loc.Get(Language.French, Text.TabVistas));
        Assert.Equal("Pêche à la ligne", Loc.Get(Language.French, Text.CategoryFishing));
        Assert.Equal("Chasse sous-marine", Loc.Get(Language.French, Text.CategorySpearfishing));
    }

    [Fact]
    [Trait("Spec", "R-460")]
    public void The_new_kinds_are_appended()
    {
        Assert.Equal(13, (int)CollectibleKind.Fish);
        Assert.Equal(14, (int)CollectibleKind.Vista);
        Assert.Contains("Fish", Sections.All);
        Assert.Contains("Vista", Sections.All);
    }
}

[Trait("Feature", "F43")]
[Trait("Category", "Adversarial")]
public sealed class F43AdversarialTests
{
    [Fact]
    [Trait("Spec", "R-461")]
    public void Ids_outside_their_range_are_dropped()
    {
        var catalog = Fishing.Build([F43Data.Fish(0), F43Data.Fish(20000)], [F43Data.Fish(19999), F43Data.Fish(30000)], Language.French);
        Assert.Empty(catalog.Rows);
    }

    [Fact]
    [Trait("Spec", "R-461")]
    public void A_fish_without_item_is_dropped()
    {
        var catalog = Fishing.Build([new FishRow(5, 0, "x", 1, null, 1, 0)], [], Language.French);
        Assert.Empty(catalog.Rows);
    }

    [Fact]
    [Trait("Spec", "R-462")]
    public void Missing_place_or_level_leaves_the_other()
    {
        var catalog = Fishing.Build([F43Data.Fish(1, place: null, level: 7), F43Data.Fish(2, place: "  ", level: 0), F43Data.Fish(3, place: "Veine", level: 0)], [], Language.French);
        Assert.Equal("Niv. 7", catalog.Sources.For(1).Single().Label);
        Assert.Equal(string.Empty, catalog.Sources.For(2).Single().Label);
        Assert.Equal("Veine", catalog.Sources.For(3).Single().Label);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [Trait("Spec", "R-463")]
    public void A_level_below_one_is_a_realm_reborn(int level) => Assert.Equal(0, Fishing.ExpansionOfLevel(level));

    [Theory]
    [InlineData(2400, 100)]
    [InlineData(860, 1100)]
    [InlineData(-1, 300)]
    [Trait("Spec", "R-465")]
    public void Invalid_hours_give_no_window(int min, int max) => Assert.Null(Vistas.TimeWindow(min, max));

    [Fact]
    [Trait("Spec", "R-465")]
    public void A_vista_without_region_or_expansion_still_counts()
    {
        var catalog = Vistas.Build([F43Data.Vista(1, null, region: null, min: 0, max: 0)], Language.French);
        var source = catalog.Sources.For(1).Single();
        Assert.Equal(Core.Sources.SourceCategories.Unknown, source.Category);
        Assert.Equal("Limsa Lominsa, Scruter", source.Label);
        Assert.False(catalog.Patches.ContainsKey(1));
        Assert.Equal("001", Vistas.Number(catalog.Rows.Single().Order));
    }

    [Fact]
    [Trait("Spec", "R-465")]
    public void Duplicate_ids_keep_the_first()
    {
        var catalog = Vistas.Build([F43Data.Vista(1, 0, name: "a"), F43Data.Vista(1, 0, name: "b")], Language.French);
        Assert.Equal("a", catalog.Rows.Single().Name);
    }

    [Fact]
    [Trait("Spec", "R-461")]
    public void Null_inputs_throw()
    {
        Assert.Throws<ArgumentNullException>(() => Fishing.Build(null!, [], Language.French));
        Assert.Throws<ArgumentNullException>(() => Vistas.Build(null!, Language.French));
    }
}
