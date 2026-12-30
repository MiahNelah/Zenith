using FsCheck.Xunit;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F182")]
public sealed class F182Tests
{
    private static DutyRow Raid(uint id, string english, string category, int expansion = 3, string? name = null, uint type = 5)
        => new(id, id, name ?? english, 0, 80, type, category, (int)id, expansion, english) { Image = id };

    private static readonly DutyRow[] Eden =
    [
        Raid(1, "Eden's Gate: Resurrection", "Normal Raids (Shadowbringers)"),
        Raid(2, "Eden's Gate: Descent", "Normal Raids (Shadowbringers)"),
        Raid(3, "Eden's Verse: Fulmination", "Normal Raids (Shadowbringers)"),
        Raid(11, "Eden's Gate: Resurrection (Savage)", "Savage Raids (Shadowbringers)"),
        Raid(12, "Eden's Gate: Descent (Savage)", "Savage Raids (Shadowbringers)"),
        Raid(21, "the Copied Factory", "Alliance Raids (Shadowbringers)"),
    ];

    private static QuestState State(RowStatus status) => new(status, status.ToString(), new WishLink("Raid", 0, null));

    private static LootItem Item(uint id, RowStatus? status, bool worn = false) => new(id, $"i{id}", 1, worn, status is { } s ? State(s) : null);

    private static RaidCard? Card(RaidSeries series, RaidMode mode = RaidMode.All, Func<uint, RowStatus>? status = null, Func<uint, bool>? hides = null, Func<uint, IEnumerable<LootItem>>? loot = null)
        => RaidCards.Card(series, "title", true, mode, d => State(status?.Invoke(d.Id) ?? RowStatus.Missing), d => hides?.Invoke(d.Id) == true, d => loot?.Invoke(d.Id) ?? [], Language.French);

    private static RaidSeries Eight => RaidCards.Build(Eden)[0];

    [Fact]
    [Trait("Spec", "R-1720")]
    public void An_expansion_has_a_series_for_eight_then_one_for_an_alliance()
    {
        var all = RaidCards.Build(Eden.Reverse());
        Assert.Equal([(3, false, 26u), (3, true, 27u)], all.Select(s => (s.Expansion, s.Alliance, s.Genre)));
        Assert.Equal([2, 1], all[0].Tiers.Select(t => t.Floors.Count));
        Assert.Equal([11u, 12u, 0u], all[0].Floors.Select(f => f.Savage?.Id ?? 0));
    }

    [Fact]
    [Trait("Spec", "R-1721")]
    public void French_names_give_the_tier_and_the_floor()
    {
        var names = RaidCards.NamesOf([["Les Limbes du Pandæmonium - Parvis", "Les Limbes du Pandæmonium - Cloaque"], ["Le Purgatoire du Pandæmonium - Cages", "Le Purgatoire du Pandæmonium - Racines"]]);
        Assert.Equal(["Les Limbes du Pandæmonium", "Le Purgatoire du Pandæmonium"], names.Select(n => n.Tier));
        Assert.Equal(["Parvis", "Cloaque"], names[0].Floors);
    }

    [Fact]
    [Trait("Spec", "R-1721")]
    public void Alexander_is_told_by_what_only_its_tier_has()
    {
        var names = RaidCards.NamesOf([["Alexander - Le Poing du Père", "Alexander - Le Bras du Père"], ["Alexander - Les Yeux du Créateur", "Alexander - L'Âme du Créateur"]]);
        Assert.Equal(["Père", "Créateur"], names.Select(n => n.Tier));
        Assert.Equal("Le Bras du Père", names[0].Floors[1]);
    }

    [Fact]
    [Trait("Spec", "R-1721")]
    public void Japanese_names_have_no_spaces()
    {
        var names = RaidCards.NamesOf([["希望の園エデン：覚醒編1", "希望の園エデン：覚醒編2"], ["希望の園エデン：共鳴編1", "希望の園エデン：共鳴編2"]]);
        Assert.Equal(["覚醒編", "共鳴編"], names.Select(n => n.Tier));
        Assert.Equal(["1", "2"], names[1].Floors);
    }

    [Fact]
    [Trait("Spec", "R-1722")]
    public void Loot_is_counted_once_without_the_gear()
    {
        var card = Card(Eight, loot: _ => [Item(1, RowStatus.Owned), Item(2, RowStatus.Missing), Item(3, RowStatus.Missing, true), Item(4, null), Item(5, RowStatus.Unknown)])!;
        Assert.Equal((1, 2, "Butin"), (card.Counts[^1].Owned, card.Counts[^1].Total, card.Counts[^1].Label));
    }

    [Theory]
    [Trait("Spec", "R-1723")]
    [InlineData(RaidMode.All, "Normal,Sadique", 5, 3)]
    [InlineData(RaidMode.Normal, "Normal", 3, 3)]
    [InlineData(RaidMode.Savage, "Sadique", 2, 2)]
    public void A_mode_shows_and_counts_only_its_versions(RaidMode mode, string labels, int versions, int tiles)
    {
        var card = Card(Eight, mode)!;
        Assert.Equal(labels, string.Join(',', card.Counts.Select(c => c.Label)));
        Assert.Equal(versions, card.Counts.Sum(c => c.Total));
        Assert.Equal(tiles, card.Tiles.Count);
    }

    [Fact]
    [Trait("Spec", "R-1723")]
    [Trait("Category", "Adversarial")]
    public void An_alliance_has_no_card_in_savage_and_an_empty_tier_no_name()
    {
        Assert.Null(Card(RaidCards.Build(Eden)[1], RaidMode.Savage));
        Assert.Equal(["Eden's Gate", string.Empty], Card(Eight, RaidMode.Savage)!.Tiers);
    }

    [Fact]
    [Trait("Spec", "R-1724")]
    public void The_first_tier_that_is_not_done_opens()
    {
        Assert.Equal(0, RaidCards.TierToShow(Card(Eight)!));
        Assert.Equal(1, RaidCards.TierToShow(Card(Eight, status: id => id == 3 ? RowStatus.Missing : RowStatus.Owned)!));
        var done = Card(Eight, status: _ => RowStatus.Owned)!;
        Assert.True(done.Done);
        Assert.Equal(1, RaidCards.TierToShow(done));
    }

    [Theory]
    [Trait("Spec", "R-2251")]
    [InlineData(CollectibleKind.Trial, 1)]
    [InlineData(CollectibleKind.Raid, 1)]
    [InlineData(CollectibleKind.AllianceRaid, 1)]
    [InlineData(CollectibleKind.Dungeon, 2)]
    public void The_card_of_a_trial_or_of_a_raid_leaves_the_gear_to_its_sheet(CollectibleKind kind, int shown)
    {
        LootItem[] loot = [Item(1, RowStatus.Missing, true), Item(2, null)];
        var told = RaidCards.OnCard(kind, loot);
        Assert.Equal(shown, told.Count);
        Assert.Contains(told, i => i.Id == 2);
    }

    [Fact]
    [Trait("Spec", "R-1725")]
    public void What_is_collected_comes_first_and_the_gear_last()
        => Assert.Equal([3u, 2u, 1u], RaidCards.Sorted([Item(1, RowStatus.Missing, true), Item(2, null), Item(3, RowStatus.Owned), Item(3, RowStatus.Owned)]).Select(i => i.Id));

    [Fact]
    [Trait("Spec", "R-1726")]
    [Trait("Category", "Adversarial")]
    public void A_raid_is_found_by_either_version_and_nothing_else_is()
    {
        var all = RaidCards.Build(Eden);
        Assert.Equal(1, RaidCards.Find(all, 3)!.Value.Tier);
        Assert.Equal(0, RaidCards.Find(all, 12)!.Value.Tier);
        Assert.True(RaidCards.Find(all, 21)!.Value.Series.Alliance);
        Assert.Null(RaidCards.Find(all, 0));
        Assert.Null(RaidCards.Find(all, 999));
    }

    [Fact]
    [Trait("Spec", "I-1720")]
    [Trait("Category", "Adversarial")]
    public void Other_contents_and_unknown_expansions_are_in_no_series()
        => Assert.Empty(RaidCards.Build([Raid(1, "Chaotic", "", type: 37), Raid(2, "x", "Normal Raids") with { Expansion = null }, Raid(3, "y", "Normal Raids") with { Public = true }]));

    [Property]
    [Trait("Spec", "I-1720")]
    [Trait("Category", "Adversarial")]
    public bool Names_of_any_form_lose_no_raid(string[] names)
    {
        var rows = names.Select((n, i) => Raid((uint)i + 1, n ?? string.Empty, "Normal Raids")).ToList();
        return RaidCards.Build(rows).SelectMany(s => s.Floors).Select(f => f.Normal.Id).Order().SequenceEqual(rows.Select(r => r.Id));
    }

    [Fact]
    [Trait("Spec", "I-1721")]
    [Trait("Category", "Adversarial")]
    public void A_hidden_floor_says_and_shows_nothing()
    {
        var some = Card(Eight, hides: id => id is 1 or 11)!;
        Assert.Equal((Spoilers.Mask, 0u), (some.Tiles[0].Name, some.Tiles[0].Image));
        Assert.Equal("title", some.Title);
        var all = Card(Eight, hides: _ => true)!;
        Assert.Equal(Spoilers.Mask, all.Title);
        Assert.All(all.Tiers, t => Assert.Equal(Spoilers.Mask, t));
        Assert.Equal(0u, all.Shown.Image);
    }

    [Property]
    [Trait("Spec", "R-1720")]
    [Trait("Category", "Adversarial")]
    public bool Pictures_stay_in_their_room(byte rows, byte columns, byte height)
    {
        var (r, c, room) = (1 + (rows % 4), 1 + (columns % 5), 150f + height);
        var (w, h) = RaidCards.Tile(r, c, 452f, room, 7f, 17f);
        return w >= 1f && h >= 1f && (c * w) + ((c - 1) * 4f) <= 452f + (c * 3f) && (r * (h + 17f)) + ((r - 1) * 7f) <= room;
    }
}
