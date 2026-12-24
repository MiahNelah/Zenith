using System.Buffers.Binary;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

internal static class F64Data
{
    public const string Given = "ItemId,SourceItemId,ItemSupplementSource,Min,Max,Probability\n10,1,3,1,1,100\n11,1,3,,,\n10,2,7,1,1,5\n99,3,1,1,1,5\n20,4,2,1,1,5\n21,5,4,1,1,5\n12,6,999,1,1,5\n";
    public const string Drop = "ItemId,BNpcNameId\n30,7\n31,8\n";
    public const string Spawn = "BNpcBaseId,BNpcNameId,TerritoryTypeId,Position,Subtype\n1,7,140,10;10;0,0\n1,7,140,12;12.04;0,0\n1,7,140,20;20;0,0\n1,7,141,5;6;1,0\n1,9,140,1;1;1,0\n1,7,142,x;1;1,0\n";
    public const string FateItems = "ItemId,FateId,Min,Max,Probability\n40,500,,,\n41,500,,,\n";
    public const string Sold = "ItemId,FittingShopItemSetId,PriceCentsUSD,StoreId,StoreUrl\n50,0,300,35,https://x\n";
    public const string Gone = "ItemId\n60\n";

    public static Supplement Build(string given = Given, string spawn = Spawn) => Supplement.FromCsv(given, Drop, spawn, FateItems, Sold, Gone);

    public static Origin Way(OriginKind kind, string text = "x") => new(kind, text);

    /// <summary>A line, its columns with bars.</summary>
    public static string Said(QuestInfoRow row) => row.Cells is { } cells ? string.Join(" | ", cells.Select(c => c.Text)) : row.Value;

    public static IReadOnlyList<QuestInfoRow> Rows(params Origin[] origins) => Origins.Rows(F63Data.Item(1), origins, _ => null, Language.French);

    public static FateRow Fate(uint id, int level = 5, string? zone = "Noscea", int? expansion = 0, params uint[] items)
        => new(id, $"aléa {id}", 1, level, zone, zone is null ? null : "La Noscea", expansion, 12, 34.56, [.. items.Select(i => (i, $"Objet {i}"))]);

    /// <summary>One instance: type, id, name offset, x, y, z.</summary>
    public static byte[] Instance(uint type, uint id, float x, float z)
    {
        var bytes = new byte[24];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, type);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), id);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(12), x);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(20), z);
        return bytes;
    }
}

[Trait("Feature", "F64")]
public sealed class F64Tests
{
    [Fact]
    [Trait("Spec", "R-705")]
    [Trait("Category", "Adversarial")]
    public void Of_two_same_lines_the_one_on_the_map_is_kept()
    {
        var at = new QuestPlace(null, "Zone", 1, 0, 2, 134, 15);
        Assert.Equal(at, F64Data.Rows(F64Data.Way(OriginKind.Monster, "Loup"), F64Data.Way(OriginKind.Monster, "Loup") with { Place = at })[^1].Place);
    }

    [Fact]
    [Trait("Spec", "R-690")]
    public void Each_kind_of_supply_is_kept_apart()
    {
        var s = F64Data.Build();
        Assert.Equal([1u, 2u], s.Containers.Keys.Order()); // neither desynthesis nor unknown
        Assert.Equal([10u, 11u], s.Containers[1]);
        Assert.Equal([21u], s.Garden[5]);
        Assert.Equal([40u, 41u], s.Fates[500]);
        Assert.Equal((50u, 60u), (Assert.Single(s.Store), Assert.Single(s.Retired)));
    }

    [Fact]
    [Trait("Spec", "R-803")]
    public void A_monster_without_known_loot_is_placed_too() => Assert.Equal([new MonsterPlace(140, 1, 1)], F64Data.Build().Monsters[9]);

    [Fact]
    [Trait("Spec", "R-692")]
    public void A_monster_is_placed_on_a_real_spawn_of_each_zone()
        => Assert.Equal([new MonsterPlace(140, 12, 12), new MonsterPlace(141, 5, 6)], F64Data.Build().Monsters[7]);

    [Fact]
    [Trait("Spec", "R-690")]
    public void The_file_keeps_everything()
    {
        var s = F64Data.Build();
        var json = s.Serialize();
        Assert.Equal(json, Supplement.Parse(json).Serialize());
        Assert.Equal(s.Monsters[7], Supplement.Parse(json).Monsters[7]);
    }

    [Fact]
    [Trait("Spec", "R-691")]
    public void The_filter_offers_the_origins_in_use()
    {
        var facet = Origins.Facet([1, 2, 3], id => id switch { 1 => [OriginKind.Coffer, OriginKind.Duty, OriginKind.Duty], 2 => [OriginKind.Craft], _ => [] }, Language.French);
        Assert.Equal(["Instance", "Coffre à ouvrir", "Artisanat", "Provenance inconnue"], facet.Options.Select(o => o.Label));
        Assert.Equal(["Duty", "Coffer"], facet.Values[1]);
        Assert.Equal([Origins.Unknown], facet.Values[3]);
        Assert.True(facet.FilterOnly);
    }

    [Fact]
    [Trait("Spec", "R-694")]
    public void An_item_shows_each_way_to_get_it()
    {
        var rows = F64Data.Rows(F64Data.Way(OriginKind.Shop, "12 gils"), F64Data.Way(OriginKind.Duty, "Sastasha") with { Inside = new InfoTarget(InfoKind.Duty, 4) }, F64Data.Way(OriginKind.Shop, "12 gils"));
        Assert.Equal(["Objet 1", "Instance", "", "Marchand", ""], rows.Select(r => r.Label));
        Assert.Equal(["Sastasha", "12 gils"], rows.Where(r => !r.IsHeader).Select(r => r.Value));
        Assert.Equal(4u, rows[2].Inside!.Id);
    }

    [Fact]
    [Trait("Spec", "R-695")]
    public void A_recipe_is_a_list_that_leads_to_each_ingredient()
    {
        var rows = RecipeInfo.Rows(new RecipeFacts(F63Data.Item(1), 3, "Forgeron, niv. 12",
        [
            new(F63Data.Item(9), 5, true),
            new(F63Data.Item(2), 2, false),
            new(F63Data.Item(3), 1, false),
        ]), null, Language.French).Where(r => r.Value != "?").ToList();
        Assert.Equal(["Objet 1", "Job", "Ingrédients", "", "", ""], rows.Select(r => r.Label));
        Assert.Equal(["", "Forgeron, niv. 12", "", "Objet 2", "Objet 3", "Objet 9"], rows.Select(r => r.Value));
        Assert.Equal([null, null, null, "2x", "1x", "5x"], rows.Select(r => r.Quantity)); // R-707
        Assert.Equal([2u, 3u, 9u], rows.Skip(3).Select(r => r.Inside is { Kind: InfoKind.Item } page ? page.Id : 0));
    }

    [Fact]
    [Trait("Spec", "R-698")]
    public void A_coffer_in_the_loot_gives_its_progress()
    {
        LootItem Coffer(params LootItem[] content) => F63Data.Item(5) with { Contents = content };
        var rows = F63Data.Rows([new LootGroup(0, [], [5, 6])], id => id == 5 ? Coffer(F63Data.Item(6, RowStatus.Owned), F63Data.Item(7, RowStatus.Missing), F63Data.Item(8)) : F63Data.Item(6, RowStatus.Owned));
        var coffer = rows.Single(r => r.ItemId == 5);
        Assert.Equal((RowStatus.Available, "1 / 2", InfoKind.Container), (coffer.Status, coffer.StatusText, coffer.Inside!.Kind));
        Assert.Equal("1 / 2", rows[1].Value); // item 6 is not counted twice
        Assert.Equal(["Objet 5", "Obtenus", "", "", ""], Loot.Contents(Coffer(F63Data.Item(6, RowStatus.Owned), F63Data.Item(7), F63Data.Item(8)), Language.French).Select(r => r.Label));
    }

    [Property]
    [Trait("Spec", "I-690")]
    public bool Every_origin_is_shown_or_counted(byte[] kinds)
    {
        var origins = kinds.Select((k, i) => F64Data.Way((OriginKind)(k % Enum.GetValues<OriginKind>().Length), $"{i}")).ToArray();
        var rows = F64Data.Rows(origins).Skip(1).Where(r => !r.IsHeader).ToList();
        var shown = rows.Count(r => int.TryParse(r.Value, out _));
        var more = rows.Where(r => r.Value.StartsWith("et ", StringComparison.Ordinal)).Sum(r => int.Parse(r.Value.Split(' ')[1], System.Globalization.CultureInfo.InvariantCulture));
        return shown + more == origins.Length;
    }
}

[Trait("Feature", "F64")]
[Trait("Category", "Adversarial")]
public sealed class F64AdversarialTests
{
    [Theory]
    [Trait("Spec", "R-690")]
    [InlineData(null)]
    [InlineData("nope")]
    [InlineData("{}")]
    [InlineData("{\"version\":2}")]
    [InlineData("{\"version\":1,\"containers\":{\"a\":[1]}}")]
    public void A_bad_file_gives_nothing(string? json) => Assert.Empty(Supplement.Parse(json).Containers);

    [Fact]
    [Trait("Spec", "R-690")]
    public void A_changed_source_is_refused() => Assert.Throws<FormatException>(() => F64Data.Build(given: "ItemId,Other\n1,2"));

    [Fact]
    [Trait("Spec", "R-694")]
    public void Nothing_known_is_not_said() => Assert.Single(F64Data.Rows(F64Data.Way(OriginKind.Shop, " ")));

    [Fact]
    [Trait("Spec", "R-694")]
    public void A_long_list_is_cut_but_never_for_one_line()
    {
        Origin[] Many(int n) => [.. Enumerable.Range(0, n).Select(i => F64Data.Way(OriginKind.Exchange, $"{i}"))];
        Assert.Equal("15", F64Data.Rows(Many(16))[^1].Value);
        Assert.Equal("et 5 autres", F64Data.Rows(Many(20))[^1].Value);
    }

    [Fact]
    [Trait("Spec", "R-695")]
    public void A_recipe_without_known_ingredient_says_so()
        => Assert.DoesNotContain(RecipeInfo.Rows(new RecipeFacts(F63Data.Item(1), 1, "", [new(F63Data.Item(2), 0, false)]), null, Language.French), r => r.Label == "Ingrédients");

    [Fact]
    [Trait("Spec", "R-698")]
    public void A_coffer_of_untracked_things_has_no_state_but_opens()
    {
        var row = Loot.Line(F63Data.Item(5) with { Contents = [F63Data.Item(6)] });
        Assert.Null(row.Status);
        Assert.NotNull(row.Inside);
        Assert.Equal(RowStatus.Unknown, Loot.Line(F63Data.Item(5) with { Contents = [F63Data.Item(6, RowStatus.Unknown)] }).Status);
    }
}

[Trait("Feature", "F64")]
public sealed class PatchRangesTests
{
    private const string Csv = "StartItemId,EndItemId,PatchNo\n0,10,2.0\n11,20,3.55b\n21,21,7.05\n22,x,1\n";

    [Fact]
    [Trait("Spec", "R-201")]
    public void An_outfit_has_the_patch_of_its_latest_piece()
    {
        var patches = PatchRanges.Parse(Csv);
        Assert.Equal("3.55", patches.Latest([10, 11]));
        Assert.Equal("7.05", patches.Latest([21, 0, 15]));
    }

    [Fact]
    [Trait("Spec", "R-201")]
    [Trait("Category", "Adversarial")]
    public void An_unknown_piece_gives_no_patch()
    {
        var patches = PatchRanges.Parse(Csv);
        Assert.Null(patches.Latest([10, 22]));
        Assert.Null(patches.Latest([]));
        Assert.Throws<FormatException>(() => PatchRanges.Parse("a,b\n1,2"));
    }
}

[Trait("Feature", "F64")]
public sealed class MapPlaceTests
{
    private static readonly QuestPlace Somewhere = new(null, "Zone", 1, 0, 2, 134, 15);

    [Fact]
    [Trait("Spec", "R-699")]
    public void What_has_a_place_leads_to_the_map()
    {
        var way = F64Data.Way(OriginKind.Monster, "Loup") with { Place = Somewhere };
        Assert.Equal(Somewhere, F64Data.Rows(way)[^1].Place);
        Assert.Equal(Somewhere, Fates.Rows(F64Data.Fate(3, items: 7) with { Place = Somewhere }, [], Language.French).Single(r => r.Label == "Lieu").Place);
    }

    [Fact]
    [Trait("Spec", "R-699")]
    public void The_menu_offers_the_map_only_with_a_place()
        => Assert.All([CollectibleKind.Fate, CollectibleKind.Fish, CollectibleKind.Vista, CollectibleKind.Leve], kind =>
        {
            Assert.Contains(ItemAction.UnlockQuest, ItemMenus.KindActions(kind, RowStatus.Missing, hasQuest: true));
            Assert.DoesNotContain(ItemAction.UnlockQuest, ItemMenus.KindActions(kind, RowStatus.Missing));
        });

    [Theory]
    [Trait("Spec", "R-699")]
    [InlineData(1024, 0, 100, 0)]
    [InlineData(2048, 0, 200, 512)]
    [InlineData(1024, 30, 100, -30)]
    public void A_point_of_the_map_is_a_place_in_the_world(double pixel, int offset, int size, float world) => Assert.Equal(world, QuestPlace.WorldOfPixel(pixel, offset, size), 3);

    [Property]
    [Trait("Spec", "I-699")]
    public bool A_coordinate_survives_the_way_back(ushort tenths, short offset, byte size)
    {
        var (read, factor) = (1.0 + (tenths % 400 / 10.0), 50 + size);
        return Math.Abs(QuestPlace.Coordinate(QuestPlace.World(read, offset % 1000, factor), offset % 1000, factor) - read) < 0.11;
    }

    [Fact]
    [Trait("Spec", "R-699")]
    [Trait("Category", "Adversarial")]
    public void A_map_without_scale_and_an_unknown_place_are_harmless()
    {
        Assert.Equal(0f, QuestPlace.World(21.5, 0, 0), 3);
        Assert.Null(F64Data.Rows(F64Data.Way(OriginKind.Monster))[^1].Place);
        Assert.Null(Fates.Rows(F64Data.Fate(3), [], Language.French).Single(r => r.Label == "Lieu").Place);
    }
}

[Trait("Feature", "F65")]
public sealed class F65Tests
{
    [Fact]
    [Trait("Spec", "R-696")]
    public void The_fates_go_by_expansion_zone_and_level()
    {
        var c = Fates.Build([F64Data.Fate(1, 50, "Z", 1, 7), F64Data.Fate(2, 9, "B", 0, 7), F64Data.Fate(3, 5, "B", 0, 8), F64Data.Fate(4, 5, null, 0, 7)], Language.French);
        Assert.Equal([3u, 2u, 4u, 1u], c.Rows.OrderBy(r => r.Order).Select(r => r.Id));
        Assert.Equal("Niv. 5, B", c.Sources.For(3).Single().Label);
        Assert.Equal("Niv. 5", c.Sources.For(4).Single().Label);
        Assert.Equal(["Objet 7", "Objet 8"], c.Facets.Single(f => f.Id == Fates.LootFacet).Options.Select(o => o.Label));
    }

    [Fact]
    [Trait("Spec", "R-697")]
    public void A_fate_shows_its_level_its_place_and_its_loot()
    {
        var rows = Fates.Rows(F64Data.Fate(3, items: 7), [F63Data.Item(7)], Language.French);
        Assert.Equal(["Aléa 3", "Niveau", "Lieu", "Butin", ""], rows.Select(r => r.Label));
        Assert.Equal("Noscea", rows[2].Value);
        Assert.Equal([false, true, true, false, false], rows.Select(r => r.Compact)); // R-842
        Assert.Equal(["Aléa 4"], Fates.Rows(F64Data.Fate(4, 0, null), [], Language.French).Select(r => r.Label));
    }

    [Fact]
    [Trait("Spec", "R-697")]
    public void A_fate_has_no_state()
    {
        Assert.Equal([OwnershipFilter.All], StateFilters.For(CollectibleKind.Fate, false, false));
        Assert.False(Fates.HasState(CollectibleKind.Fate));
        Assert.True(Fates.HasState(CollectibleKind.Craft));
        Assert.Contains("Fate", Sections.DefaultOrder);
        Assert.DoesNotContain(Groupings.State, Groupings.For([], false, false));
    }

    [Fact]
    [Trait("Spec", "R-696")]
    public void A_place_is_read_from_a_zone_file()
    {
        byte[] file = [.. new byte[8], .. F64Data.Instance(49, 77, 1.5f, -2f), .. F64Data.Instance(49, 78, 3f, 4f)];
        Assert.Equal((1.5f, -2f), Assert.Single(ZoneFiles.FindPlaces(file, new HashSet<uint> { 77 }, ZoneObject.Area)).Value);
    }
}

[Trait("Feature", "F65")]
[Trait("Category", "Adversarial")]
public sealed class F65AdversarialTests
{
    [Fact]
    [Trait("Spec", "R-694")]
    public void A_person_is_found_by_its_row_not_by_its_own_id()
    {
        byte[] file = [.. F64Data.Instance(8, 5, 1.5f, -2f), .. new byte[24], 77, 0, 0, 0];
        Assert.Equal((1.5f, -2f), Assert.Single(ZoneFiles.FindPlaces(file, new HashSet<uint> { 77 }, ZoneObject.Person)).Value);
        Assert.Empty(ZoneFiles.FindPlaces(file, new HashSet<uint> { 5 }, ZoneObject.Person));
        Assert.Empty(ZoneFiles.FindPlaces(file.AsSpan(0, 50), new HashSet<uint> { 77 }, ZoneObject.Person)); // cut short
    }

    [Fact]
    [Trait("Spec", "R-696")]
    public void Nameless_or_lootless_fates_are_left_out()
        => Assert.Empty(Fates.Build([F64Data.Fate(1), F64Data.Fate(2, items: 7) with { Name = " " }, F64Data.Fate(0, items: 7)], Language.French).Rows);

    [Fact]
    [Trait("Spec", "R-696")]
    public void Another_type_or_an_absurd_place_is_ignored()
    {
        var wanted = new HashSet<uint> { 77 };
        Assert.Empty(ZoneFiles.FindPlaces(F64Data.Instance(6, 77, 1, 1), wanted, ZoneObject.Area));
        Assert.Empty(ZoneFiles.FindPlaces(F64Data.Instance(49, 77, float.NaN, 1), wanted, ZoneObject.Area));
        Assert.Empty(ZoneFiles.FindPlaces(F64Data.Instance(49, 77, 1, 1e9f), wanted, ZoneObject.Area));
    }

    [Property]
    [Trait("Spec", "R-696")]
    public bool Any_file_can_be_read(byte[] file) => ZoneFiles.FindPlaces(file, new HashSet<uint> { 1 }, ZoneObject.Area).Count <= 1;
}
