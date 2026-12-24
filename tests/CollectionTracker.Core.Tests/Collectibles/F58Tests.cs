using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

internal static class F58Data
{
    public static readonly QuestRow Quest = F52Data.Side(5) with
    {
        Level = 50, Company = 2, CompanyName = "Ordre", Instances = [7], InstanceNames = ["Donjon"], Region = "La Noscea",
    };

    public static readonly QuestFacts Facts = new()
    {
        Place = new QuestPlace("minfilia", "Refuge des sables", 0, 0, 0, 212, 9),
        JobName = "Combattants", ExpansionName = "A Realm Reborn", Experience = 6960, Gil = 1245,
        Gains = [new(QuestGainKind.Item, 40, "potion", 1, 2, QuestGainRule.Choice), new(QuestGainKind.Emote, 9, "Salut"), new(QuestGainKind.Item, 41, "bague")],
    };

    public static QuestProgress Progress(int level = 60, uint company = 2, bool duty = true, bool done = false) => new(_ => done, _ => level, company, _ => duty);

    public static QuestCard Card(QuestRow? quest = null, QuestFacts? facts = null, QuestProgress? progress = null, IReadOnlyList<QuestContent>? opens = null, Func<QuestGain, QuestState?>? state = null, QuestNeeds? needs = null)
        => QuestInfo.Build(quest ?? Quest, facts ?? Facts, needs ?? QuestNeeds.None, progress, opens ?? [], _ => null, state ?? (_ => null), Language.French);

    public static string[] Headers(this QuestCard card) => [.. card.Rows.Where(r => r.IsHeader).Select(r => r.Label)];

    public static QuestInfoRow Of(this QuestCard card, string label) => card.Rows.First(r => !r.IsHeader && r.Label == label);
}

[Trait("Feature", "F58")]
public sealed class F58Tests
{
    [Fact]
    [Trait("Spec", "R-620")]
    public void The_sections_come_in_the_asked_order()
        => Assert.Equal(["Contenu débloqué", "Récompenses"], F58Data.Card(opens: [new QuestContent("Raid", 1, null)]).Headers());

    [Fact]
    [Trait("Spec", "R-620")]
    public void Each_page_has_its_parts()
    {
        var card = F58Data.Card(opens: [new QuestContent("Raid", 1, null)]);
        string[] On(QuestPage page) => [.. card.On(page).Where(r => r.IsHeader).Select(r => r.Label)];
        Assert.Empty(On(QuestPage.Needs));
        Assert.NotEmpty(card.On(QuestPage.Head)); // R-1341
        Assert.DoesNotContain(card.On(QuestPage.Head), r => r.IsHeader);
        Assert.Empty(card.On(QuestPage.Chain));
        Assert.Contains(card.On(QuestPage.Head), r => r.Label == "Journal" || r.Beside is not null || r.Place is not null); // R-1351
        Assert.Equal(["Contenu débloqué", "Récompenses"], On(QuestPage.Rewards));
    }

    [Fact]
    [Trait("Spec", "R-567")]
    public void The_required_quests_are_numbered_in_order()
    {
        var needs = new QuestNeeds([new(3, "Trois", 1, RowStatus.Owned, "Terminée"), new(4, "Quatre", 1, RowStatus.Missing, null)], true, 2,
            [new(2, "Deux", 1, RowStatus.Available, "Disponible"), new(4, "Quatre", 1, RowStatus.Missing, null)]);
        var rows = F58Data.Card(needs: needs).On(QuestPage.Needs).SkipWhile(r => !r.Label.StartsWith("Quêtes", StringComparison.Ordinal)).ToList();
        Assert.Equal(["Quêtes requises (une seule suffit)", "Restantes en tout", "", "", "Ou bien"], rows.Select(r => r.Label));
        Assert.Equal([0u, 0u, 2u, 4u, 3u], rows.Select(r => r.Quest));
        Assert.Equal(["2", "1. Deux", "2. Quatre", "Trois"], rows.Skip(1).Select(r => r.Value));
    }

    [Fact]
    [Trait("Spec", "R-621")]
    public void Each_condition_is_checked()
    {
        var card = F58Data.Card(progress: F58Data.Progress(49, 1, false));
        Assert.Equal([false, false, false], new[] { "Niveau", "Grande Compagnie", "Mission à terminer" }.Select(l => card.Of(l).Met!.Value));
        card = F58Data.Card(progress: F58Data.Progress(50));
        Assert.Equal([true, true, true], new[] { "Niveau", "Grande Compagnie", "Mission à terminer" }.Select(l => card.Of(l).Met!.Value));
    }

    [Theory]
    [Trait("Spec", "R-622")]
    [InlineData(0f, 0, 100, 21.5)]
    [InlineData(-1024f, 0, 100, 1.0)]
    [InlineData(0f, 0, 200, 11.2)] // 11.25, cut
    [InlineData(100f, -100, 100, 21.5)]
    public void World_positions_become_map_coordinates(float world, int offset, int size, double expected)
        => Assert.Equal(expected, QuestPlace.Coordinate(world, offset, size), 6);

    [Fact]
    [Trait("Spec", "R-622")]
    public void The_giver_and_the_place_are_shown()
    {
        var card = F58Data.Card();
        Assert.Equal("Minfilia", card.Of("PNJ").Value);
        Assert.Equal("Refuge des sables", card.Of("Lieu").Value);
        Assert.NotNull(card.Place);
    }

    [Fact]
    [Trait("Spec", "R-623")]
    public void Choices_come_last_with_their_count()
    {
        var gains = F58Data.Card().Rows.SkipWhile(r => r.Label != "Récompenses").Skip(1).SelectMany(F80Tests.Both).Select(r => $"{r.Label}: {r.Value}");
        Assert.Equal([": 6 960", ": 1 245", "Emote: Salut", "Objet: Bague", "Au choix: Potion"], gains);
        Assert.Equal([null, "", "1x", "2x"], F58Data.Card().Rows.Where(r => r.Page == QuestPage.Rewards && !r.IsHeader).Select(r => r.Quantity)); // R-707
    }

    [Theory]
    [Trait("Spec", "R-624")]
    [InlineData(20, 11200, 50, 112000)]
    [InlineData(0, 11200, 100, 0)]
    public void Experience_follows_the_formula(int factor, int scaled, int modifier, long expected) => Assert.Equal(expected, QuestInfo.Experience(factor, scaled, modifier));

    [Property]
    [Trait("Spec", "R-620")]
    public bool No_section_is_empty(byte level, ushort experience, ushort gil, bool place, bool open, bool gains)
    {
        var rows = F58Data.Card(
            F52Data.Quest(3) with { Level = level },
            new QuestFacts { Experience = experience, Gil = gil, Place = place ? F58Data.Facts.Place : null, Gains = gains ? F58Data.Facts.Gains : [] },
            null, open ? [new QuestContent("Raid", 0, null)] : []).Rows;
        return Enum.GetValues<QuestPage>().Select(p => rows.Where(r => r.Page == p).ToList())
            .All(p => p.Count == 0 || p[0].Page == QuestPage.Head || (p[0].IsHeader && !p[^1].IsHeader && p.Zip(p.Skip(1)).All(x => !(x.First.IsHeader && x.Second.IsHeader))));
    }

    [Fact]
    [Trait("Spec", "R-623")]
    public void An_item_for_a_job_says_which()
        => Assert.Equal("Almace", F58Data.Card(facts: new QuestFacts { Gains = [new(QuestGainKind.Item, 1, "almace") { Job = "PLD" }] }).Of("PLD").Value);

    [Fact]
    [Trait("Spec", "R-630")]
    public void Only_the_rewards_have_a_menu_name_without_count()
    {
        var card = F58Data.Card(opens: [new QuestContent("Raid", 1, null)]);
        Assert.Equal(["Salut", "Bague", "Potion"], card.Rows.Select(r => r.Name).OfType<string>());
    }

    [Theory]
    [Trait("Spec", "R-630")]
    [InlineData(5u, true, new[] { ItemAction.TryOn, ItemAction.Compare, ItemAction.CopyName })]
    [InlineData(5u, false, new[] { ItemAction.TryOn, ItemAction.CopyName })] // facewear
    [InlineData(0u, true, new ItemAction[0])]
    public void Gear_can_be_compared(uint item, bool comparable, ItemAction[] expected)
        => Assert.Equal(expected, ItemMenus.Entries(item, new ItemFacts(true, false) { Comparable = comparable }, canOpen: false));

    [Fact]
    [Trait("Spec", "R-628")]
    public void Items_and_actions_have_their_own_tooltip()
    {
        QuestGain[] gains = [new(QuestGainKind.Item, 41, "bague"), new(QuestGainKind.Action, 7, "Vol"), new(QuestGainKind.Emote, 9, "Salut"), new(QuestGainKind.Other, 5, "Monture"), new(QuestGainKind.Item, 40, "potion", 1, 2, QuestGainRule.Choice)];
        var rows = F58Data.Card(facts: new QuestFacts { Gains = gains }).On(QuestPage.Rewards).Skip(1);
        Assert.Equal([(41u, 0u), (0u, 7u), (0u, 0u), (0u, 0u), (40u, 0u)], rows.Select(r => (r.ItemId, r.ActionId)));
    }

    [Fact]
    [Trait("Spec", "R-628")]
    public void Nothing_but_the_rewards_has_a_tooltip()
        => Assert.All(F58Data.Card(opens: [new QuestContent("Raid", 1, null)]).Rows.Where(r => r.Page != QuestPage.Rewards || r.Label.Length == 0), r => Assert.Equal((0u, 0u), (r.ItemId, r.ActionId)));

    [Fact]
    [Trait("Spec", "R-622")]
    public void Only_the_place_leads_to_the_map() => Assert.Equal("Lieu", Assert.Single(F58Data.Card().Rows, r => r.Place is not null).Label);

    [Fact]
    [Trait("Spec", "R-625")]
    public void The_version_of_the_character_s_company_is_shown()
    {
        var catalog = F55Tests.Build(F55Tests.Companies());
        var line = catalog.LineOf(3)!.Id;
        var variants = catalog.Variants[line];
        foreach (var variant in variants.Where(v => catalog.Raw.Rows[v].Company != 0))
        {
            Assert.Equal(variant, catalog.VariantFor(line, _ => false, catalog.Raw.Rows[variant].Company));
            Assert.Equal(variant, catalog.VariantFor(line, q => q == variant, 0));
        }
    }
}

[Trait("Feature", "F58")]
[Trait("Category", "Adversarial")]
public sealed class F58AdversarialTests
{
    [Fact]
    [Trait("Spec", "R-621")]
    public void A_completed_quest_has_no_failed_condition()
        => Assert.All(F58Data.Card(progress: F58Data.Progress(1, 1, false, true)).Rows, r => Assert.Null(r.Met));

    [Fact]
    [Trait("Spec", "R-621")]
    public void Without_character_nothing_is_judged() => Assert.All(F58Data.Card().Rows, r => Assert.Null(r.Met));

    [Fact]
    [Trait("Spec", "R-621")]
    public void A_nameless_duty_does_not_shift_the_checks()
        => Assert.Null(F58Data.Card(F58Data.Quest with { Instances = [6, 7] }, progress: F58Data.Progress()).Of("Mission à terminer").Met);

    [Fact]
    [Trait("Spec", "R-621")]
    public void No_condition_is_said()
    {
        var rows = F58Data.Card(F52Data.Quest(3), new QuestFacts()).Rows;
        Assert.DoesNotContain(rows, r => r.Label is "Conditions" or "Quêtes requises" or "Récompenses" || r.Value == "Aucune");
    }

    [Fact]
    [Trait("Spec", "R-622")]
    public void Without_a_map_there_is_no_place_to_open()
    {
        var card = F58Data.Card(facts: F58Data.Facts with { Place = new QuestPlace("x", "Zone", 0, 0, 0, 0, 0) });
        Assert.Null(card.Place);
        Assert.DoesNotContain(card.Rows, r => r.Label == "Lieu");
    }

    [Fact]
    [Trait("Spec", "R-622")]
    public void A_map_without_scale_is_harmless() => Assert.Equal(21.5, QuestPlace.Coordinate(0, 0, 0), 6);

    [Fact]
    [Trait("Spec", "R-623")]
    public void Nameless_rewards_are_left_out()
        => Assert.DoesNotContain(F58Data.Card(facts: new QuestFacts { Gains = [new(QuestGainKind.Item, 1, " ")] }).Rows, r => r.Label == "Récompenses");

    [Fact]
    [Trait("Spec", "R-582")]
    public void An_impossible_quest_is_said()
        => Assert.Contains(F58Data.Card(needs: QuestNeeds.None with { Possible = false }).On(QuestPage.Needs), r => r.Met == false && r.Value.StartsWith("Inaccessible", StringComparison.Ordinal));

    [Fact]
    [Trait("Spec", "R-567")]
    public void Without_character_the_required_quests_are_still_listed()
    {
        var needs = Quests.Needs(F52Data.Line(9), 5, null, null, Language.French);
        Assert.Equal((4u, RowStatus.Unknown), (Assert.Single(needs.Direct).Id, needs.Direct[0].Status));
        Assert.Equal(0, needs.Remaining);
    }

    [Fact]
    [Trait("Spec", "R-567")]
    public void An_unknown_quest_needs_nothing() => Assert.Empty(Quests.Needs(F52Data.Line(9), 999, F52Data.Done(), null, Language.French).Direct);

    [Fact]
    [Trait("Spec", "R-567")]
    public void Every_direct_requirement_is_listed_done_or_not()
    {
        var graph = new QuestGraph([F52Data.Quest(1), F52Data.Quest(2), F52Data.Quest(3), F52Data.Quest(9, 1, 2, 3)]);
        var needs = Quests.Needs(graph, 9, F52Data.Done(2), id => id == 1, Language.French);
        Assert.Equal([RowStatus.Available, RowStatus.Owned, RowStatus.Missing], needs.Direct.OrderBy(d => d.Id).Select(d => d.Status));
        Assert.Equal(2, needs.Remaining);
        Assert.Equal([2u, 1u, 3u], needs.Way.Select(w => w.Id)); // the one done, then those left
    }

    [Property]
    [Trait("Spec", "R-567")]
    public bool A_quest_never_comes_before_what_it_needs(byte[] links, byte[] doneOnes)
    {
        const uint Last = 12;
        var graph = new QuestGraph(Enumerable.Range(1, (int)Last).Select(i => F52Data.Quest((uint)i, [.. links.Where((_, k) => k % Last == i - 1).Select(l => (uint)(l % i))])));
        var done = doneOnes.Select(d => (uint)(d % Last)).ToHashSet();
        var needs = Quests.Needs(graph, Last, done.Contains, null, Language.French);
        var way = needs.Way.Select(w => w.Id).ToList();
        return way.Distinct().Count() == way.Count
               && way.Count(id => !done.Contains(id)) == needs.Remaining
               && needs.Direct.All(d => way.Contains(d.Id))
               && way.Where(id => !done.Contains(id)).All(id => graph.Previous(graph.Rows[id]).All(p => done.Contains(p) || way.IndexOf(p) < way.IndexOf(id)));
    }

    [Fact]
    [Trait("Spec", "R-567")]
    public void The_other_possibilities_are_not_on_the_way()
    {
        var graph = new QuestGraph([F52Data.Quest(1), F52Data.Side(2), F52Data.Quest(3, 1, 2) with { AnyPrevious = true }]);
        uint[] Way(params uint[] done) => [.. Quests.Needs(graph, 3, F52Data.Done(done), null, Language.French).Way.Select(w => w.Id)];
        Assert.Equal([1u], Way());
        Assert.Equal([2u], Way(2));
    }

    [Fact]
    [Trait("Spec", "R-567")]
    public void Without_a_way_the_direct_quests_have_no_number()
    {
        var rows = F58Data.Card(needs: Quests.Needs(F52Data.Line(9), 5, null, null, Language.French)).On(QuestPage.Needs);
        Assert.Equal(("", "Quête 4"), (rows[^1].Label, rows[^1].Value));
    }

    [Fact]
    [Trait("Spec", "R-567")]
    public void A_single_quest_left_is_not_counted_apart()
        => Assert.DoesNotContain(F58Data.Card(needs: Quests.Needs(F52Data.Line(9), 2, F52Data.Done(), null, Language.French)).Rows, r => r.Label == "Restantes en tout");

    [Fact]
    [Trait("Spec", "R-624")]
    public void Large_experience_does_not_overflow() => Assert.Equal(655_350_000L * 2, QuestInfo.Experience(65535, 20000, 100));

    [Fact]
    [Trait("Spec", "R-624")]
    public void A_repeatable_quest_says_the_level_of_its_experience()
        => Assert.Equal("6 960 (au niveau 50)", F58Data.Card(F58Data.Quest with { Repeatable = true }).Rows.Single(r => r.Icon == QuestInfo.ExperienceIcon).Value);

    [Fact]
    [Trait("Spec", "R-625")]
    public void An_unknown_quest_is_its_own_version() => Assert.Equal(999u, F55Tests.Build(F55Tests.Companies()).VariantFor(999, _ => true, 1));
}
