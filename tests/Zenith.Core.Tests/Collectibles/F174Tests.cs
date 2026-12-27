using FsCheck.Xunit;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F174")]
public sealed class F174Tests
{
    private static readonly SideSource Bozja = Source(SideContent.Bozja);

    private static SideSource Source(SideContent id) => SideContents.All.Single(s => s.Id == id);

    private static SideZone Zone(uint id, bool? open, bool masked = false, int level = 0) => new(new AreaRow(id, $"z{id}", "g") { Quest = id * 10, QuestName = $"q{id}", Image = id, Level = level, Expansion = 4 }, CollectibleKind.Bozja, open, masked);

    private static SideCard? Card(SideSource source, IReadOnlyList<SideZone> zones, IReadOnlyList<SideQuest> quests, Func<uint, bool>? done, Func<uint, bool>? hides = null, (int, int)? rewards = null)
        => SideContents.Card(source, "title", zones, c => c == source.Story ? quests : [], done, hides ?? (_ => false), rewards, [], Language.French);

    [Fact]
    [Trait("Spec", "I-1640")]
    public void Every_zone_is_in_one_card()
    {
        Assert.Equal(Enum.GetValues<SideContent>(), SideContents.All.Select(s => s.Id));
        Assert.Equal(Areas.All.Select(a => a.Group).Distinct().Order(), SideContents.All.SelectMany(s => s.Groups).Order());
    }

    [Property]
    [Trait("Spec", "I-1640")]
    [Trait("Category", "Adversarial")]
    public bool A_quest_is_counted_once(byte genre, ushort order)
        => SideContents.All.SelectMany(s => s.Story is { } story ? s.Others.Prepend(story) : s.Others).Count(c => c.Has(85u + (genre % 30u), order)) <= 1;

    [Theory]
    [Trait("Spec", "R-1641")]
    [InlineData(1, true, false)]
    [InlineData(50, false, true)]
    [InlineData(101, true, false)]
    [InlineData(111, true, false)]
    [InlineData(150, false, true)]
    [InlineData(201, true, false)]
    [InlineData(213, false, false)]
    [InlineData(307, true, false)]
    [InlineData(355, false, true)]
    public void The_journal_parts_the_story_of_Bozja_from_its_weapons(int order, bool story, bool weapon)
    {
        Assert.Equal(story, Bozja.Story!.Has(91, order));
        Assert.Equal(weapon, Bozja.Others[0].Has(91, order));
        Assert.False(Bozja.Story.Has(90, order));
    }

    [Fact]
    [Trait("Spec", "R-1641")]
    public void The_next_quest_is_the_first_one_missing_in_the_order_of_the_journal()
    {
        var card = Card(Bozja, [Zone(1, true)], [new(7, "c", 201), new(5, "a", 1), new(6, "b", 2)], id => id == 5)!;
        Assert.Equal((1, 3, "Histoire"), (card.Main.Owned, card.Main.Total, card.Main.Label));
        Assert.Equal(new SideNext(6, "b"), card.Next);
        Assert.False(card.Done);
    }

    [Fact]
    [Trait("Spec", "R-1641")]
    public void Eureka_counts_its_zones()
    {
        var card = Card(Source(SideContent.Eureka), [Zone(1, true), Zone(2, false)], [], id => id == 10)!;
        Assert.Equal((1, 2, "Zones débloquées"), (card.Main.Owned, card.Main.Total, card.Main.Label));
        Assert.Equal(new SideNext(20, "q2"), card.Next);
    }

    [Fact]
    [Trait("Spec", "R-1641")]
    [Trait("Category", "Adversarial")]
    public void Without_character_nothing_is_told()
    {
        var card = Card(Bozja, [Zone(1, null), Zone(2, null)], [new(5, "a", 1)], null)!;
        Assert.False(card.Known);
        Assert.Null(card.Next);
        Assert.False(card.Done);
        Assert.Equal((0, 1), (card.Main.Owned, card.Main.Total));
        Assert.Equal(1u, card.Shown.Area.Id);
    }

    [Fact]
    [Trait("Spec", "R-1642")]
    public void The_picture_is_that_of_the_most_advanced_zone()
    {
        Assert.Equal(2u, Card(Bozja, [Zone(1, true), Zone(2, true), Zone(3, false)], [], _ => false)!.Shown.Area.Id);
        Assert.Equal(1u, Card(Bozja, [Zone(1, false), Zone(2, false)], [], _ => false)!.Shown.Area.Id);
    }

    [Fact]
    [Trait("Spec", "R-1644")]
    [Trait("Category", "Adversarial")]
    public void What_is_hidden_is_neither_named_nor_pictured()
    {
        var card = Card(Bozja, [Zone(1, true), Zone(2, true, true)], [new(5, "secret", 1)], _ => false, _ => true)!;
        Assert.Equal(new SideNext(0, Spoilers.Mask), card.Next);
        Assert.Equal((Spoilers.Mask, 0u), (card.Zones[1].Name, card.Zones[1].Image));
        Assert.Equal(1u, card.Shown.Area.Id);
        Assert.Equal("title", card.Title);
        Assert.Equal(Spoilers.Mask, Card(Bozja, [Zone(1, false, true)], [], _ => false)!.Title);
    }

    [Fact]
    [Trait("Spec", "R-1645")]
    [Trait("Category", "Adversarial")]
    public void A_missing_reward_is_enough_not_to_be_golden()
    {
        SideQuest[] story = [new(5, "a", 1)];
        Assert.True(Card(Bozja, [Zone(1, true)], story, _ => true, null, (300, 300))!.Done);
        Assert.False(Card(Bozja, [Zone(1, true)], story, _ => true, null, (299, 300))!.Done);
        Assert.True(Card(Bozja, [Zone(1, true)], story, _ => true)!.Done); // nothing followed
        Assert.False(Card(Bozja, [Zone(1, true)], [], _ => true)!.Done); // no quest read: nothing is finished
    }

    [Fact]
    [Trait("Spec", "R-1640")]
    [Trait("Category", "Adversarial")]
    public void A_content_without_zone_has_no_card() => Assert.Null(Card(Bozja, [], [new(5, "a", 1)], _ => true));

    [Theory]
    [Trait("Spec", "R-1642")]
    [Trait("Category", "Adversarial")]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(9)]
    public void The_pictures_of_the_zones_stay_in_the_card(int zones)
    {
        var (width, height) = SideContents.Tile(zones, 170f, 4f);
        Assert.True((zones * height) + (Math.Max(0, zones - 1) * 4f) <= 170f);
        Assert.InRange(width / height, 2.9f, 3.4f);
    }

    [Property]
    [Trait("Spec", "R-1643")]
    [Trait("Category", "Adversarial")]
    public bool A_movement_never_goes_too_far_and_ends(byte from, byte to, byte ms)
    {
        var (now, target) = (from / 255f, to / 255f);
        for (var i = 0; i < 5000; i++)
        {
            var next = SideContents.Ease(now, target, (1 + ms) / 1000f, 5f);
            if (Math.Abs(target - next) > Math.Abs(target - now))
            {
                return false;
            }

            now = next;
        }

        return now == target;
    }

    [Fact]
    [Trait("Spec", "R-1643")]
    [Trait("Category", "Adversarial")]
    public void A_clock_that_goes_back_moves_nothing() => Assert.Equal(0.5f, SideContents.Ease(0.5f, 1f, -3f, 5f));

    [Fact]
    [Trait("Spec", "R-1647")]
    public void The_background_turns_into_the_picture_under_the_mouse_and_back()
    {
        var fade = new Crossfade();
        fade.Reset(1);
        Assert.False(fade.Step(1, 0.1f, 0.25f));
        Assert.True(fade.Step(2, 0.1f, 0.25f));
        Assert.Equal((1u, 2u, 1f), (fade.Under, fade.Over, fade.UnderAlpha));
        fade.Step(2, 1f, 0.25f);
        Assert.Equal((0f, 1f), (fade.UnderAlpha, fade.OverAlpha));
        fade.Step(1, 1f, 0.25f);
        Assert.Equal((1f, 0f), (fade.UnderAlpha, fade.OverAlpha));
        Assert.False(fade.Step(1, 1f, 0.25f));
    }

    [Property]
    [Trait("Spec", "I-1647")]
    [Trait("Category", "Adversarial")]
    public bool A_picture_that_is_seen_is_never_replaced_and_the_last_one_asked_comes(byte[] asked)
    {
        var fade = new Crossfade();
        fade.Reset(1);
        foreach (var ask in asked ?? [])
        {
            var (under, over, underAlpha, overAlpha, mix) = (fade.Under, fade.Over, fade.UnderAlpha, fade.OverAlpha, fade.Mix);
            fade.Step((uint)(ask % 5), 0.02f + (ask / 2000f), 0.25f);
            var hidden = overAlpha >= 1f; // the one above covers the one below
            if ((fade.Under != under && underAlpha > 0f && !hidden) || (fade.Over != over && overAlpha > 0f) || Math.Abs(fade.Mix - mix) > 0.7f)
            {
                return false;
            }
        }

        for (var i = 0; i < 40; i++)
        {
            fade.Step(3, 0.02f, 0.25f);
        }

        return (fade.OverAlpha >= 1f ? fade.Over : fade.Under) == 3;
    }

    [Fact]
    [Trait("Spec", "R-1647")]
    [Trait("Category", "Adversarial")]
    public void Without_picture_the_other_one_fades_away()
    {
        var fade = new Crossfade();
        fade.Reset(1);
        fade.Step(0, 0.125f, 0.25f);
        Assert.Equal((0.5f, 0f), (fade.UnderAlpha, fade.OverAlpha));
        fade.Step(0, -5f, 0.25f);
        Assert.Equal(0.5f, fade.UnderAlpha);
    }

    [Fact]
    [Trait("Spec", "R-1646")]
    [Trait("Category", "Adversarial")]
    public void The_old_tabs_lead_to_the_cards()
    {
        var shown = SubTabs.Tree(Sections.DefaultOrder).Select(t => t.Section).ToList();
        Assert.Contains("SideContent", shown);
        foreach (var old in new[] { "Eureka", "Bozja", "OccultCrescent", "CosmicExploration" })
        {
            Assert.DoesNotContain(old, shown);
            Assert.Equal("SideContent", SubTabs.PageOf(old));
            Assert.Equal("SideContent", SubTabs.EntryOf(old, new HashSet<string>()));
        }

        Assert.Equal("SideContent", SubTabs.PageOf("SideContent"));
        Assert.Equal("Raid", SubTabs.PageOf("Raid"));
        Assert.False(SubTabs.Folds("SideContent"));
        Assert.True(SubTabs.Folds("Instance"));
        Assert.False(SubTabs.Folds("Raid"));
    }
}
