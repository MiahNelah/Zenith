using System.Globalization;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

internal static class PolishData
{
    public static string Key(uint item) => Wishlist.Key(Sections.OutfitPiece, item);

    public static string SetKey(uint set) => Wishlist.Key(Sections.Outfit, set);

    /// <summary>Set 1: 10 owned, 11 and 12 missing, 13 missing but not counted. Set 2: 12 (shared) and 20 missing.</summary>
    public static CollectionView View() => OutfitData.View(
        OutfitData.Set(1, "A", false,
            OutfitData.Piece(10, PieceState.InDresser), OutfitData.Piece(11, PieceState.Missing), OutfitData.Piece(12, PieceState.Missing),
            OutfitData.Piece(13, PieceState.Missing, PieceCounting.ExcludedGender)),
        OutfitData.Set(2, "B", false, OutfitData.Piece(12, PieceState.Missing), OutfitData.Piece(20, PieceState.Missing)),
        OutfitData.Set(3, "C", false, OutfitData.Piece(30, PieceState.Registered)));

    public static SetEntry Entry(CollectionView view, uint id) => view.Entries.Single(e => e.Set.SetId == id);

    public static ItemRow Row(uint id, string section, params SetSource[] sources)
        => new(id, 0, $"Item{id}", RowStatus.Missing, string.Empty, string.Empty) { Section = section, SourceList = sources };
}

[Trait("Feature", "F30")]
public sealed class NativePolishTests
{
    [Theory]
    [InlineData("the Hero", "The Hero")]
    [InlineData("épée de cristal", "Épée de cristal")]
    [InlineData("Already", "Already")]
    [InlineData("2nd lieutenant", "2nd lieutenant")]
    [InlineData("", "")]
    [InlineData("ずっと", "ずっと")]
    [Trait("Spec", "R-300")]
    public void Capitalize_only_a_leading_lowercase_letter(string text, string expected)
        => Assert.Equal(expected, Names.Capitalize(text));

    [Fact]
    [Trait("Spec", "R-300")]
    public void Catalogs_capitalize_names()
    {
        var catalog = CollectibleCatalogBuilder.Build(CollectibleKind.Emote, [new RawCollectible(1, "  dance", 5, 1)]);
        Assert.Equal("Dance", Assert.Single(catalog).Name);
        Assert.Equal("The Hero / The Heroine", Titles.Name("the Hero", "the Heroine"));
    }

    [Fact]
    [Trait("Spec", "R-300")]
    public void Outfit_catalog_capitalizes_set_and_piece_names()
    {
        var items = new Dictionary<uint, ItemInfo>
        {
            [100] = new(100, "set of the sky", true, true, true),
            [1] = new(1, "hat of the sky", true, true, true),
        };
        var slots = new uint[EquipSlots.Count];
        slots[0] = 1;
        var set = Assert.Single(OutfitCatalogBuilder.Build([new RawSetRow(100, slots)], id => items.GetValueOrDefault(id)));
        Assert.Equal("Set of the sky", set.Name);
        Assert.Equal("Hat of the sky", Assert.Single(set.Pieces).Name);
    }

    [Fact]
    [Trait("Spec", "R-301")]
    public void Only_portrait_frames_and_titles_hide_icons() // R-295 added titles
        => Assert.Equal([CollectibleKind.PortraitFrame, CollectibleKind.Title], Enum.GetValues<CollectibleKind>().Where(k => !DisplayRows.ShowsIcon(k)));

    [Fact]
    [Trait("Spec", "R-302")]
    public void Item_unlocks_map_each_action_to_its_collectible()
    {
        var map = ItemUnlocks.Build(
            [
                new ItemUnlockRow(500, 853, 7, 0),
                new ItemUnlockRow(501, 1322, 8, 0),
                new ItemUnlockRow(502, 3357, 0, 9),
                new ItemUnlockRow(503, 25183, 0, 10),
                new ItemUnlockRow(504, 20086, 11, 0),
                new ItemUnlockRow(505, 2633, 12, 0),
            ],
            new Dictionary<uint, IReadOnlyList<uint>> { [12] = [40, 41] },
            new Dictionary<uint, uint> { [506] = 13 });
        Assert.Equal(
            new Dictionary<(CollectibleKind, uint), uint>
            {
                [(CollectibleKind.Minion, 7)] = 500,
                [(CollectibleKind.Mount, 8)] = 501,
                [(CollectibleKind.TripleTriadCard, 9)] = 502,
                [(CollectibleKind.Orchestrion, 10)] = 503,
                [(CollectibleKind.FashionAccessory, 11)] = 504,
                [(CollectibleKind.Hairstyle, 12)] = 505,
                [(CollectibleKind.Emote, 40)] = 505,
                [(CollectibleKind.Emote, 41)] = 505,
                [(CollectibleKind.Facewear, 13)] = 506,
            },
            map);
    }

    [Fact]
    [Trait("Spec", "R-302")]
    public void Rows_carry_the_unlocking_item()
    {
        var view = DisplayData.View(true, DisplayData.Entry(1, false), DisplayData.Entry(2, false));
        var rows = DisplayRows.Items(view, CollectibleQuery.Neutral, DisplayData.Describe, Language.English, new ItemRowOptions(ItemOf: id => id == 1 ? 900u : 0u));
        Assert.Equal([900u, 0u], rows.Select(r => r.ItemId));
    }

    [Fact]
    [Trait("Spec", "R-303")]
    public void Set_box_follows_its_missing_pieces()
    {
        var view = PolishData.View();
        Assert.Equal([11u, 12u], PieceWishes.Missing(PolishData.Entry(view, 1)));
        Assert.Equal(WishState.Off, PieceWishes.SetState(PolishData.Entry(view, 1), id => id == 11));
        Assert.Equal(WishState.On, PieceWishes.SetState(PolishData.Entry(view, 1), id => id is 11 or 12));
        Assert.Equal(WishState.None, PieceWishes.SetState(PolishData.Entry(view, 3), _ => true));
    }

    [Fact]
    [Trait("Spec", "R-303")]
    public void Checking_a_set_wishes_its_missing_pieces_and_unchecking_removes_all_its_pieces()
    {
        var view = PolishData.View();
        var list = new HashSet<string> { PolishData.Key(10) };
        Assert.True(PieceWishes.ToggleSet(list, PolishData.Entry(view, 1)));
        Assert.Equal(new HashSet<string> { PolishData.Key(10), PolishData.Key(11), PolishData.Key(12) }, list);
        Assert.False(PieceWishes.ToggleSet(list, PolishData.Entry(view, 1)));
        Assert.Empty(list);
    }

    [Fact]
    [Trait("Spec", "R-304")]
    public void Wished_sets_become_their_missing_pieces()
    {
        var view = PolishData.View();
        var list = new HashSet<string> { PolishData.SetKey(1), PolishData.SetKey(3), PolishData.SetKey(77), "Minion:5" };
        Assert.True(PieceWishes.Migrate(list, view, known: true));
        Assert.Equal(new HashSet<string> { PolishData.Key(11), PolishData.Key(12), "Minion:5" }, list);
    }

    [Fact]
    [Trait("Spec", "R-305")]
    public void Wished_pieces_come_as_rows_of_their_first_set()
    {
        var view = PolishData.View();
        var rows = PieceWishes.Rows(view, new HashSet<uint> { 20, 12 }, true, OutfitData.Icon, DisplayData.Describe, Language.English, _ => true);
        Assert.Equal([12u, 20u], rows.Select(r => r.Id));
        Assert.Equal(["A", "B"], rows.Select(r => r.SectionLabel));
        Assert.Equal(["", "Quest:q2"], rows.Select(r => r.Sources));
        Assert.All(rows, r => Assert.True(r is { Section: Sections.OutfitPiece, Status: RowStatus.Missing, Wish: WishState.On }));
        Assert.Equal([12u, 20u], rows.Select(r => r.ItemId));
        Assert.Equal([1012u, 1020u], rows.Select(r => r.Icon));
    }

    [Fact]
    [Trait("Spec", "R-306")]
    public void Grouping_by_source_repeats_multi_source_items()
    {
        var shop = new SetSource("Shop", "s");
        var quest = new SetSource("Quest", "q");
        var rows = DisplayRows.GroupBySource(
            [PolishData.Row(1, "Emote", shop, quest), PolishData.Row(2, "Emote"), PolishData.Row(3, "Mount", shop)],
            DisplayData.Describe, Language.English, CultureInfo.InvariantCulture);
        Assert.Equal(
            ["Quest:q (1)", "Item1", "Shop:s (2)", "Item1", "Item3", "Unknown source (1)", "Item2"],
            rows.Select(r => r.Name));
        Assert.Equal([true, false, true, false, false, true, false], rows.Select(r => r.IsHeader));
    }

    [Fact]
    [Trait("Spec", "R-307")]
    public void Open_target_of_a_piece_is_its_first_set_and_of_a_collectible_its_name()
    {
        var view = PolishData.View();
        Assert.Equal(new WishLink(Sections.Outfit, 1, null), WishLink.Of(PolishData.Row(12, Sections.OutfitPiece), view));
        Assert.Equal(new WishLink("Emote", 0, "Item5") { Item = 5 }, WishLink.Of(PolishData.Row(5, "Emote"), view));
    }

    [Property]
    [Trait("Spec", "R-300")]
    public bool Capitalize_changes_at_most_the_first_code_point(string? text)
    {
        var result = Names.Capitalize(text);
        if (text is null)
        {
            return result is null;
        }

        var head = text.Length > 1 && char.IsSurrogatePair(text, 0) ? 2 : Math.Min(1, text.Length);
        return result!.EndsWith(text[head..], StringComparison.Ordinal)
               && result.Length - (text.Length - head) <= 2
               && Names.Capitalize(result) == result;
    }

    [Property]
    [Trait("Spec", "R-304")]
    public bool Migration_is_idempotent_and_leaves_no_set_key(byte[] sets)
    {
        var view = PolishData.View();
        var list = sets.Select(b => PolishData.SetKey((uint)(b % 5) + 1)).ToHashSet();
        PieceWishes.Migrate(list, view, known: true);
        var once = list.ToHashSet();
        var changed = PieceWishes.Migrate(list, view, known: true);
        return !changed && list.SetEquals(once) && list.All(k => Wishlist.Parse(k)?.Section == Sections.OutfitPiece);
    }
}

[Trait("Feature", "F30")]
[Trait("Category", "Adversarial")]
public sealed class NativePolishAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-300")]
    public void Capitalize_handles_null_and_astral_letters()
    {
        Assert.Null(Names.Capitalize(null));
        Assert.Equal("\U00010400x", Names.Capitalize("\U00010428x")); // Deseret small letter → capital
        Assert.Equal(" leading space", Names.Capitalize(" leading space"));
    }

    [Fact]
    [Trait("Spec", "R-302")]
    public void Smallest_item_wins_and_zero_ids_are_ignored()
    {
        var map = ItemUnlocks.Build(
            [new ItemUnlockRow(600, 853, 7, 0), new ItemUnlockRow(550, 853, 7, 0), new ItemUnlockRow(0, 853, 8, 0), new ItemUnlockRow(551, 853, 0, 0), new ItemUnlockRow(552, 999, 9, 9)],
            new Dictionary<uint, IReadOnlyList<uint>>(),
            new Dictionary<uint, uint> { [0] = 3, [700] = 0 });
        Assert.Equal(new Dictionary<(CollectibleKind, uint), uint> { [(CollectibleKind.Minion, 7)] = 550 }, map);
    }

    [Fact]
    [Trait("Spec", "R-303")]
    public void Owned_pieces_are_not_wished_and_shared_pieces_follow_their_first_set()
    {
        var view = PolishData.View();
        Assert.False(PieceWishes.IsObtained(view, 12));
        Assert.True(PieceWishes.IsObtained(view, 10));
        Assert.False(PieceWishes.IsObtained(view, 999)); // in no set: never obtained
        Assert.Equal(WishState.None, PieceWishes.PieceState(PolishData.Entry(view, 1).Progress.Pieces[0], _ => false));
        Assert.Equal(WishState.Off, PieceWishes.PieceState(PolishData.Entry(view, 1).Progress.Pieces[1], _ => false));
        Assert.Equal(WishState.None, PieceWishes.PieceState(PolishData.Entry(view, 1).Progress.Pieces[3], _ => false)); // not counted
    }

    [Fact]
    [Trait("Spec", "R-304")]
    public void Nothing_is_converted_while_ownership_is_unknown()
    {
        var list = new HashSet<string> { PolishData.SetKey(1), PolishData.SetKey(77) };
        Assert.False(PieceWishes.Migrate(list, PolishData.View(), known: false));
        Assert.Equal(new HashSet<string> { PolishData.SetKey(1), PolishData.SetKey(77) }, list);
    }

    [Fact]
    [Trait("Spec", "R-303")]
    public void Unchecking_a_set_also_removes_wished_pieces_that_are_no_longer_missing()
    {
        var view = PolishData.View();
        var list = new HashSet<string> { PolishData.Key(10), PolishData.Key(11), PolishData.Key(12), PolishData.Key(20) };
        Assert.False(PieceWishes.ToggleSet(list, PolishData.Entry(view, 1)));
        Assert.Equal(new HashSet<string> { PolishData.Key(20) }, list);
    }

    [Fact]
    [Trait("Spec", "R-305")]
    public void Unknown_ownership_and_unknown_pieces()
    {
        var view = PolishData.View();
        var row = Assert.Single(PieceWishes.Rows(view, new HashSet<uint> { 30, 999 }, false, OutfitData.Icon, DisplayData.Describe, Language.English, _ => true));
        Assert.Equal(RowStatus.Unknown, row.Status);
    }

    [Fact]
    [Trait("Spec", "R-306")]
    public void Duplicate_sources_give_one_line_and_groups_ignore_case()
    {
        var a = new SetSource("Quest", "b");
        var rows = DisplayRows.GroupBySource(
            [PolishData.Row(1, "Emote", a, a), PolishData.Row(2, "Emote", new SetSource("quest", "a"))],
            DisplayData.Describe, Language.English, CultureInfo.InvariantCulture);
        Assert.Equal(["quest:a (1)", "Item2", "Quest:b (1)", "Item1"], rows.Select(r => r.Name));
    }

    [Fact]
    [Trait("Spec", "R-306")]
    public void Grouping_nothing_gives_nothing()
        => Assert.Empty(DisplayRows.GroupBySource([], DisplayData.Describe, Language.English, CultureInfo.InvariantCulture));

    [Fact]
    [Trait("Spec", "R-307")]
    public void Piece_in_no_set_and_header_rows_have_no_target()
    {
        var view = PolishData.View();
        Assert.Null(WishLink.Of(PolishData.Row(999, Sections.OutfitPiece), view));
        Assert.Null(WishLink.Of(PolishData.Row(5, "Emote") with { IsHeader = true }, view));
        Assert.Null(WishLink.Of(PolishData.Row(5, "Nope"), view));
    }

    [Fact]
    [Trait("Spec", "R-294")]
    public void Titles_without_icon_stay_in_the_catalog()
    {
        var catalog = CollectibleCatalogBuilder.Build(CollectibleKind.Title, [new RawCollectible(1, "the Hero", 0, 1)]);
        Assert.Equal(0u, Assert.Single(catalog).Icon);
        Assert.Empty(CollectibleCatalogBuilder.Build(CollectibleKind.Emote, [new RawCollectible(1, "dance", 0, 1)]));
    }
}
