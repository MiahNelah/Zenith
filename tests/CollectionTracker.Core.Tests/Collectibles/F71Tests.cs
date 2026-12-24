using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F71")]
public sealed class F71Tests
{
    private const string Source = """
        public static partial class Fish
        {
            // data.Apply(999, Patch.Old).Bait(data, 1);
            private static void ApplyX(this GameData data)
            {
                data.Apply     (100, Patch.X) // Small fry; not a bait
                    .Bait      (data, 1)
                    .Bite      (data, HookSet.Precise, BiteType.Weak);
                data.Apply     (101, Patch.X) // Middle
                    .Mooch     (data, 100)
                    .Bite      (data, HookSet.Powerful, BiteType.Strong);
                data.Apply     (102, Patch.X) // Big
                    .Mooch     (data, 101)
                    .Bite      (data, HookSet.Powerful, BiteType.Legendary)
                    .Time      (1140, 240)
                    .Predators (data, 350, (100, 3), (101, 1))
                    .Snag      (data, Snagging.Required)
                    .Lure      (Enums.Lure.Ambitious)
                    .Slap      ( data, 103)
                    .Transition(data, 1, 2)
                    .Weather   (data, 7, 8);
                data.Apply(103, Patch.X)
                    .Mooch(data, 2, 100, 101)
                    .Snag(data, Snagging.None)
                    .Ocean(OceanTime.Sunset, OceanTime.Night);
                data.Apply(104, Patch.X)
                    .Spear(data, SpearfishSize.Large, SpearfishSpeed.HyperFast)
                    .Predators(data, 20, (105, 7), (106, 2))
                    .Comment("Catch 2 Herrings in one node.");
                data.Apply(107, Patch.X)
                    .Bait(data)
                    .Mission(data, 451);
                data.Apply(108, Patch.X).Bait(data).Bite(data, HookSet.Unknown, BiteType.Unknown);
            }
        }
        """;

    private static readonly IReadOnlyDictionary<uint, FishGuide> Guides = FishGuides.FromGatherBuddy([Source]);

    private static FishGuide Of(uint id) => Guides.TryGetValue(id, out var guide) ? guide : new FishGuide();

    [Fact]
    [Trait("Spec", "R-734")]
    public void Every_condition_is_read()
    {
        var big = Of(102);
        Assert.Equal((FishHook.Powerful, FishBite.Legendary, (1140, 240), 350), (big.Hook, big.Bite, big.Hours ?? default, big.Intuition));
        Assert.Equal([new FishBefore(100, 3), new FishBefore(101, 1)], big.Before);
        Assert.Equal([7u, 8u], big.Weather);
        Assert.Equal([1u, 2u], big.WeatherBefore);
        Assert.Equal((true, 37594u, 103u), (big.Snagging, big.Lure, big.Slap));
        Assert.Equal(VoyageTimes.Sunset | VoyageTimes.Night, Of(103).Voyage);
        Assert.False(Of(103).Snagging);
    }

    [Fact]
    [Trait("Spec", "R-732")]
    public void A_chain_goes_back_to_its_bait()
    {
        Assert.Equal(1u, Of(102).Bait);
        Assert.Equal([100u, 101u], Of(102).Mooches);
        Assert.Equal(2u, Of(103).Bait);
        Assert.Equal([100u, 101u], Of(103).Mooches);
    }

    [Fact]
    [Trait("Spec", "R-733")]
    public void A_spearfish_has_a_size_a_speed_and_fish_of_one_spot()
    {
        Assert.Equal((3, 5), (Of(104).Size, Of(104).Speed));
        Assert.Equal([new FishBefore(105, 7), new FishBefore(106, 2, true)], Of(104).Before);
    }

    [Fact]
    [Trait("Spec", "R-734")]
    [Trait("Category", "Adversarial")]
    public void Comments_and_cosmic_missions_are_left_out() => Assert.Equal([100u, 101u, 102u, 103u, 104u, 108u], Guides.Keys.Order());

    [Fact]
    [Trait("Spec", "I-730")]
    [Trait("Category", "Adversarial")]
    public void A_loop_of_mooches_ends()
    {
        var loop = FishGuides.FromGatherBuddy(["data.Apply(1, P.X).Mooch(data, 2); data.Apply(2, P.X).Mooch(data, 1); data.Apply(3, P.X).Mooch(data, 3);"]);
        Assert.Equal(3, loop.Count);
        Assert.All(loop, g => Assert.DoesNotContain(g.Key, g.Value.Mooches));
        Assert.All(loop.Values, g => Assert.Equal(g.Mooches.Count, g.Mooches.Distinct().Count()));
    }

    [Fact]
    [Trait("Spec", "R-734")]
    [Trait("Category", "Adversarial")]
    public void A_later_file_completes_an_earlier_one()
    {
        var both = FishGuides.FromGatherBuddy(["data.Apply(5, P.X).Bait(data, 1).Bite(data, HookSet.Precise, BiteType.Weak);", "data.Apply(5, P.Y).Bait(data, 2);"]);
        Assert.True(both.TryGetValue(5, out var fish));
        Assert.Equal((2u, FishHook.Precise), (fish.Bait, fish.Hook));
    }

    [Fact]
    [Trait("Spec", "R-734")]
    public void The_file_is_read_back()
    {
        var json = FishGuides.Serialize(Guides);
        Assert.Equal(6, FishGuides.Parse(json).Count);
        Assert.Equal(json, FishGuides.Serialize(FishGuides.Parse(json)));
        Assert.Equal((1140, 240), FishGuides.Parse(json)[102].Hours);
    }

    [Theory]
    [Trait("Spec", "R-734")]
    [Trait("Category", "Adversarial")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("{\"version\":2,\"fish\":{\"1\":{\"bait\":2}}}")]
    [InlineData("{\"version\":1,\"fish\":{\"x\":{}}}")]
    [InlineData("{\"version\":1,\"fish\":{\"1\":{\"hours\":[1]}}}")]
    public void An_unreadable_file_gives_nothing(string? json) => Assert.Empty(FishGuides.Parse(json));

    [Property]
    [Trait("Spec", "I-730")]
    public bool Any_mooches_end(byte[] next)
    {
        var text = string.Concat(next.Select((n, i) => $"data.Apply({i + 1}, P.X).Mooch(data, {(n % (next.Length + 1)) + 1});"));
        var read = FishGuides.FromGatherBuddy([text]);
        return read.Count == next.Length && read.All(g => !g.Value.Mooches.Contains(g.Key) && g.Value.Mooches.Distinct().Count() == g.Value.Mooches.Count);
    }

    private static LootItem? Item(uint id) => id == 999 ? null : new LootItem(id, $"Objet {id}", id, false, null);

    private static readonly Origin[] Spots = [new(OriginKind.Fishing, "Lac") { Place = new QuestPlace(null, "Lac", 1, 0, 2, 3, 4, 100, 0, 0) }, new(OriginKind.Fishing, "Lac"), new(OriginKind.Fishing, " ")];

    private static string[] Page(FishGuide? guide, RecipeNeed? book = null)
        => [.. Rows(guide, book).Select(r => r.IsHeader ? $"# {r.Label}" : $"{r.Label}: {r.Quantity}{(r.Quantity is null ? string.Empty : " ")}{r.Value}")];

    private static IReadOnlyList<QuestInfoRow> Rows(FishGuide? guide, RecipeNeed? book = null)
        => FishInfo.Rows(
            new FishFacts(Item(102)!, guide) { Book = book, Spots = Spots },
            new FishNames(Item, i => i == 100, w => w == 99 ? null : $"météo {w}", a => ($"action {a}", a)) { Intuition = "Instinct du pêcheur" },
            Language.French);

    [Fact]
    [Trait("Spec", "R-730")]
    public void The_page_says_everything_in_order()
        => Assert.Equal(
            [
                "# Objet 102",
                "Appât: Objet 1", "Pêche au vif: Objet 100", "Pêche au vif: Objet 101", "Touche: Forte (!!!)", "Ferrage: action 4103",
                "Technique: action 37594", "Technique: action 4100", "Technique: action 4595 (Objet 103)",
                "# Conditions", "Livre requis: Légendes", "Heures: 19:00–4:00", "Météo: météo 7, météo 8", "Météo précédente: météo 1, météo 2",
                "# À pêcher avant (Instinct du pêcheur 5:50)", ": 3x Objet 100", ": 1x Objet 101",
                "# Lieux de pêche", ": Lac",
            ],
            Page(Of(102), new RecipeNeed("Légendes", 50, true)));

    [Fact]
    [Trait("Spec", "R-732")]
    public void A_spearfish_page()
        => Assert.Equal(
            ["# Objet 102", "Taille: Grande", "Vitesse: Très rapide", "# À pêcher avant (Instinct du pêcheur 0:20)", ": 7x Objet 105", ": 2x Objet 106 (au même point)",
             "# Lieux de pêche", ": Lac"],
            Page(Of(104)));

    [Fact]
    [Trait("Spec", "R-802")]
    public void Only_the_places_scroll_and_they_are_last()
    {
        var rows = Rows(Of(102), new RecipeNeed("Légendes", 50, true));
        Assert.Equal(["Lac"], rows.Where(r => r.Scrolls).Select(r => r.Value));
        Assert.True(rows[^1].Scrolls);
    }

    [Fact]
    [Trait("Spec", "R-733")]
    public void Arrows_lead_to_fish_items_and_the_book()
    {
        var rows = Rows(Of(102), new RecipeNeed("Légendes", 50, false));
        Assert.DoesNotContain(rows, r => r.Value == "Objet 102"); // R-738
        var book = rows.Single(r => r.Value == "Légendes");
        Assert.Equal((false, new InfoTarget(InfoKind.Item, 50)), (book.Met, book.Inside));
        Assert.Equal(new InfoTarget(InfoKind.Item, 1), rows.Single(r => r.Value == "Objet 1").Inside);
        Assert.All(rows.Where(r => r.Value == "Objet 100"), r => Assert.Equal(new InfoTarget(InfoKind.Fish, 100, CollectibleKind.Fish), r.Inside));
        Assert.All(rows.Where(r => r.Value == "Objet 101"), r => Assert.Equal(new InfoTarget(InfoKind.Item, 101), r.Inside)); // not in the log
        Assert.Equal(4103u, rows.Single(r => r.Label == "Ferrage").ActionId);
    }

    [Fact]
    [Trait("Spec", "R-732")]
    [Trait("Category", "Adversarial")]
    public void A_fish_without_guide_only_has_its_spots()
        => Assert.Equal(["# Objet 102", "# Lieux de pêche", ": Lac"], Page(null));

    [Fact]
    [Trait("Spec", "R-731")]
    [Trait("Category", "Adversarial")]
    public void Unknown_rows_of_the_game_are_left_out()
    {
        var page = Page(new FishGuide { Bait = 999, Weather = [99], Before = [new FishBefore(999, 2)], Intuition = 10, Voyage = VoyageTimes.All });
        Assert.Equal(["# Objet 102", "# Lieux de pêche", ": Lac"], page);
    }

    [Theory]
    [Trait("Spec", "R-735")]
    [InlineData(InfoKind.Fish, InfoPage.Sources, InfoKind.Item)]
    [InlineData(InfoKind.Fish, InfoPage.Uses, InfoKind.Use)]
    [InlineData(InfoKind.Item, InfoPage.Sources, InfoKind.Item)]
    [InlineData(InfoKind.Item, InfoPage.Uses, InfoKind.Use)]
    [InlineData(InfoKind.Recipe, InfoPage.Uses, InfoKind.Recipe)]
    [InlineData(InfoKind.Duty, InfoPage.Sources, InfoKind.Duty)]
    public void A_button_shows_its_page(InfoKind kind, InfoPage chosen, InfoKind shown)
        => Assert.Equal((shown, 5u), (InfoPages.Shown(new InfoTarget(kind, 5), chosen).Kind, InfoPages.Shown(new InfoTarget(kind, 5), chosen).Id));

    [Fact]
    [Trait("Spec", "R-736")]
    [Trait("Category", "Adversarial")]
    public void Only_a_fish_of_the_log_has_the_fish_page()
    {
        Assert.Equal(new InfoTarget(InfoKind.Fish, 5, CollectibleKind.Fish), InfoPages.Of(5, i => i == 5));
        Assert.Equal(new InfoTarget(InfoKind.Item, 6), InfoPages.Of(6, i => i == 5));
        Assert.Equal(new InfoTarget(InfoKind.Item, 0), InfoPages.Of(0, _ => true));
    }

    [Fact]
    [Trait("Spec", "R-737")]
    public void A_fish_says_what_it_catches_and_where_it_lives()
        => Assert.Equal(
            ["# Appât pour", " Objet 101", "# À pêcher avant", "3x Objet 102", "# Artisanat", " Objet 7", "# Aquarium", " Eau douce | S"],
            ItemUses.Rows(
                Item(100)!,
                [
                    new ItemUse(UseKind.Aquarium, 0, "Eau douce") { Second = "S" }, new ItemUse(UseKind.Craft, 7, string.Empty),
                    new ItemUse(UseKind.Before, 102, string.Empty, 3), new ItemUse(UseKind.Bait, 101, string.Empty),
                ],
                Item,
                Language.French).Skip(1).Select(r => r.IsHeader ? $"# {r.Label}" : $"{r.Quantity} {F64Data.Said(r)}"));

    [Fact]
    [Trait("Spec", "R-737")]
    public void Each_step_of_a_chain_is_the_bait_of_the_next_one()
    {
        var baits = FishGuides.BaitOf(Guides);
        Assert.Equal([100u], baits[1].Order());
        Assert.Equal([101u], baits[100].Order());
        Assert.Equal([102u, 103u], baits[101].Order());
        Assert.False(baits.Contains(102));
        Assert.False(baits.Contains(0)); // no bait known
        Assert.Empty(baits[2]); // 103 is caught with 101, not with the bait of 100
    }

    [Property]
    [Trait("Spec", "R-737")]
    public bool Every_fish_has_one_direct_bait_at_most(byte[] next)
    {
        var text = string.Concat(next.Select((n, i) => $"data.Apply({i + 1}, P.X).Bait(data, {n});"));
        var baits = FishGuides.BaitOf(FishGuides.FromGatherBuddy([text]));
        return baits.SelectMany(b => b).GroupBy(f => f).All(f => f.Count() == 1) && baits.All(b => b.All(f => f != b.Key));
    }

    [Fact]
    [Trait("Spec", "R-731")]
    public void A_voyage_says_when() => Assert.Contains("Moment du voyage: Crépuscule, Nuit", Page(Of(103)));
}
