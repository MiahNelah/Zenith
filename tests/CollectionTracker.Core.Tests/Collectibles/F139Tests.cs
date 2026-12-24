using System.Globalization;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Search;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F139")]
public sealed class F139Tests
{
    private static ListColumn Column(CollectibleKind kind, Facet facet, uint line)
        => Assert.Single(ColumnChoices.Optional(kind, [], new OptionalFacts([facet], _ => null, _ => null, _ => null, CultureInfo.InvariantCulture), [line])).Column;

    [Fact]
    [Trait("Spec", "R-1357")]
    public void The_type_of_a_card_has_its_symbol()
    {
        var types = Cards.Types([new CardFacts(1, 1, 1, 1, 1, 2, "Héros"), new CardFacts(2, 1, 1, 1, 1), new CardFacts(3, 1, 1, 1, 1, 9, "Nouveau")], "Normale");
        Assert.Equal(60u, types.Pictures![1].Symbol);
        Assert.Equal([1u], types.Pictures.Keys); // neither the normal ones nor a type that the drawing does not have
        Assert.Same(types.Pictures, Column(CollectibleKind.TripleTriadCard, types, 1).Pictures);
    }

    [Theory]
    [InlineData(0u, 5u, 3, true)] // Scruter
    [InlineData(9u, 5u, 3, false)] // bought
    [InlineData(0u, 0u, 3, false)] // standing up again
    [InlineData(0u, 5u, 0, false)] // out of the list of the game
    [Trait("Spec", "R-1358")]
    [Trait("Category", "Adversarial")]
    public void A_base_emote_is_in_the_list_of_the_game(uint link, uint command, int order, bool expected) => Assert.Equal(expected, Emotes.IsBase(link, command, order));

    [Fact]
    [Trait("Spec", "R-1358")]
    [Trait("Category", "Adversarial")]
    public void What_was_listed_still_is()
    {
        Assert.True(Emotes.IsListed(9, 5, 0));
        Assert.True(Emotes.IsListed(0, 5, 3));
        Assert.False(Emotes.IsListed(9, 0, 3));
    }

    [Fact]
    [Trait("Spec", "R-1358")]
    [Trait("Category", "Adversarial")]
    public void A_known_source_is_kept()
    {
        var known = new SourceMetadata(new Dictionary<uint, IReadOnlyList<SetSource>> { [1] = [new SetSource("Quest", "a")], [7] = [new SetSource("Event", "b")] });
        var told = Emotes.WithBase(known, [1, 2, 2]);
        Assert.Equal("Quest", Assert.Single(told.For(1)).Category);
        Assert.Equal(Emotes.Base, Assert.Single(told.For(2)).Category);
        Assert.Equal("Event", Assert.Single(told.For(7)).Category);
        Assert.Empty(known.For(2));
    }

    [Fact]
    [Trait("Spec", "R-1360")]
    [Trait("Category", "Adversarial")]
    public void What_is_worn_is_never_reduced()
    {
        const uint Sword = 2; // ItemUICategory
        Assert.DoesNotContain(InfoPage.Reduction, InfoPages.Of(InfoKind.Item, Sword, worn: true));
        Assert.Contains(InfoPage.Desynthesis, InfoPages.Of(InfoKind.Item, Sword, worn: true));
        Assert.DoesNotContain(InfoPage.Reduction, InfoPages.Of(InfoKind.Item, Sword, spots: true, worn: true)); // the other branch
        Assert.Contains(InfoPage.Reduction, InfoPages.Of(InfoKind.Item, 48)); // a stone
        Assert.Contains(InfoPage.Reduction, InfoPages.Of(InfoKind.Fish));
    }

    [Theory]
    [InlineData(5214u, 1u, true)]
    [InlineData(12971u, 19u, false)] // Origan: marked, without any result
    [InlineData(5214u, 0u, false)] // a result, but not marked
    [InlineData(7u, 1u, false)] // an empty list
    [Trait("Spec", "R-1361")]
    [Trait("Category", "Adversarial")]
    public void Reducible_only_with_a_result(uint item, uint mark, bool expected)
    {
        var salvage = new Salvage { Reduction = new Dictionary<uint, IReadOnlyList<SalvageResult>> { [5214] = [new SalvageResult(8, 1000, 1, 62)], [7] = [] } };
        Assert.Equal(expected, salvage.Reduces(item, mark));
        Assert.False(Salvage.Empty.Reduces(item, mark));
    }

    private static Origin Traded(params (uint Item, string Name, uint Count)[] price) => new(OriginKind.Exchange, "prix")
    {
        Second = "Auriana",
        Icon = 65,
        Costs = [.. price.Select(p => (p.Name, p.Count))],
        Paid = [.. price.Select(p => new PriceTag(p.Item, p.Name, p.Item + 1000, "0"))],
        Seller = new InfoTarget(InfoKind.Merchant, 4),
    };

    private static QuestInfoRow Outfit(params Origin[] pieces) => Assert.Single(OutfitSources.Rows([.. pieces.Select((o, i) => new SourcedPiece($"p{i}", (uint)i + 1, 1, [o]))], [], Language.French));

    [Fact]
    [Trait("Spec", "R-1362")]
    public void Each_currency_of_an_outfit_leads_to_its_page()
    {
        var row = Outfit(Traded((28, "Mémoquartz", 495)), Traded((28, "Mémoquartz", 825)));
        Assert.Equal(("Auriana", 0u, 4u), (row.Value, row.Icon, row.Inside!.Id));
        var tag = Assert.Single(row.Paid);
        Assert.Equal((28u, 1028u, "Mémoquartz"), (tag.Item, tag.Icon, tag.Name));
        Assert.Equal($"{QuestInfo.Number(1320, Language.French)}x Mémoquartz", tag.Count);
    }

    [Fact]
    [Trait("Spec", "R-1362")]
    [Trait("Category", "Adversarial")]
    public void Without_seller_there_is_only_the_price()
    {
        var row = Outfit(Traded((28, "Mémoquartz", 495)) with { SellerUnknown = true });
        Assert.Equal(string.Empty, row.Value);
        Assert.Single(row.Paid);
    }

    [Fact]
    [Trait("Spec", "R-1362")]
    [Trait("Category", "Adversarial")]
    public void A_price_that_is_not_all_known_stays_a_text()
    {
        var row = Outfit(Traded((28, "Mémoquartz", 495)) with { Costs = [("Mémoquartz", 495), ("Gils", 3)] });
        Assert.Empty(row.Paid);
        Assert.Equal("Auriana — 495x Mémoquartz + 3x Gils", row.Value);
        Assert.Empty(Outfit(Traded((1, "a", 1), (2, "b", 1), (3, "c", 1))).Paid); // R-994
    }

    [Property]
    [Trait("Spec", "R-1362")]
    [Trait("Category", "Adversarial")]
    public bool Nothing_paid_is_lost(ushort first, ushort second)
        => Outfit(Traded((28, "a", first + 1u)), Traded((29, "b", 5), (28, "a", second + 1u))).Paid is { Count: 2 } paid
           && paid.Single(p => p.Item == 28).Count == $"{QuestInfo.Number(first + second + 2, Language.French)}x a";

    [Fact]
    [Trait("Spec", "R-1362")]
    [Trait("Category", "Adversarial")]
    public void Tags_follow_each_other_without_covering()
    {
        var tags = InfoTable.Aligned([new PriceTag(1, "a", 2, "12x a"), new PriceTag(2, "b", 0, "3x b")], t => t.Length * 7f, 40f);
        Assert.Equal(40f, tags[0].Left);
        Assert.True(tags[1].Left >= tags[0].Left + tags[0].Width);
        Assert.All(tags, t => Assert.True(t.Width > t.Count.Length * 7f));
    }

    private static readonly Dictionary<uint, IReadOnlyList<uint>> Garden = new() { [1] = [50], [2] = [50, 51], [3] = [99], [4] = [] };

    private static Facet Harvest() => Gardens.Harvest([1, 2, 3, 4, 5], Garden, i => i switch { 50 => ("Oignon", 500u), 51 => ("Ail", 510u), _ => null });

    [Fact]
    [Trait("Spec", "R-1363")]
    public void A_seed_has_what_it_gives()
    {
        var facet = Harvest();
        Assert.Equal((500u, 50u), (facet.Pictures![1].Icon, facet.Pictures[1].Item));
        Assert.Equal(["Ail", "Oignon"], facet.Options.Select(o => o.Label));
        var column = Column(CollectibleKind.Gardening, facet, 1);
        Assert.False(column.Optional);
        Assert.True(ColumnChoices.Preset(CollectibleKind.Gardening)); // else it is not shown until a column is chosen
    }

    [Fact]
    [Trait("Spec", "R-1363")]
    [Trait("Category", "Adversarial")]
    public void A_seed_of_several_things_has_no_icon_and_the_others_have_nothing()
    {
        var facet = Harvest();
        Assert.Equal(2, facet.Of(2).Count);
        Assert.Equal([1u], facet.Pictures!.Keys);
        Assert.All(new uint[] { 3, 4, 5 }, id => Assert.Empty(facet.Of(id)));
    }

    [Theory]
    [InlineData(3, 3, true)]
    [InlineData(2, 3, false)]
    [InlineData(0, 0, false)] // nothing is followed
    [Trait("Spec", "R-1364")]
    [Trait("Category", "Adversarial")]
    public void Whole_when_all_is_obtained(int owned, int total, bool expected)
    {
        Assert.Equal(expected, CraftRecipes.IsWhole((owned, total)));
        Assert.False(CraftRecipes.IsWhole(null));
    }

    [Fact]
    [Trait("Spec", "R-1364")]
    [Trait("Category", "Adversarial")]
    public void A_whole_line_is_another_line_and_keeps_no_state()
    {
        var catalog = CollectibleCatalogBuilder.Build(CollectibleKind.Coffer, [new RawCollectible(1, "Coffre", 1, 1), new RawCollectible(2, "Sac", 1, 2)]);
        var view = CollectibleViewBuilder.Build(catalog, null, SourceMetadata.Empty, isTracked: _ => false);
        var rows = DisplayRows.Items(view, new CollectibleQuery(), s => s.Label, Language.French, new ItemRowOptions { Complete = id => id == 1 });
        Assert.Equal([true, false], rows.Select(r => r.Complete));
        Assert.All(rows, r => Assert.Equal(RowStatus.Unknown, r.Status));
        Assert.NotEqual(rows[0], rows[0] with { Complete = false }); // else the list keeps the old colour
    }
}

[Trait("Feature", "F140")]
public sealed class F140Tests
{
    [Fact]
    [Trait("Spec", "R-1366")]
    [Trait("Category", "Adversarial")]
    public void Side_contents_are_above_without_being_followed()
    {
        Assert.All(Areas.Kinds, k => Assert.False(Sections.IsBelow(k.ToString())));
        Assert.All(Areas.Kinds, k => Assert.True(Sections.IsInformation(k.ToString())));
        Assert.All(Areas.Kinds, k => Assert.False(Tracking.Follows(k.ToString(), false, null)));
    }

    [Fact]
    [Trait("Spec", "R-1366")]
    [Trait("Category", "Adversarial")]
    public void The_others_did_not_move()
        => Assert.All(Sections.DefaultOrder.Where(s => !Areas.Kinds.Any(k => k.ToString() == s)), s => Assert.Equal(Sections.IsInformation(s), Sections.IsBelow(s)));

    [Fact]
    [Trait("Spec", "R-1366")]
    [Trait("Category", "Adversarial")]
    public void An_order_saved_before_puts_them_above_too()
    {
        var order = TabOrder.Grouped(TabOrder.Apply(["Mount", "Fate", "Eureka", "SideContent", "Title"], Sections.DefaultOrder), Sections.IsBelow).ToList();
        Assert.True(order.IndexOf("Eureka") < order.IndexOf("Fate"));
        Assert.True(order.IndexOf("SideContent") < order.IndexOf("Voyage"));
        Assert.Equal(Sections.DefaultOrder.Count, order.Count);
    }

    [Fact]
    [Trait("Spec", "R-1366")]
    [Trait("Category", "Adversarial")]
    public void Their_group_is_whole() => Assert.Equal(Areas.Kinds.Select(k => k.ToString()), Sections.DefaultOrder.Where(s => SubTabs.LeaderOf(s) == nameof(CollectibleKind.SideContent) && !Sections.IsBelow(s)));

    private static ListCell Rewards => RowCells.Of(CollectibleKind.Eureka).Single(c => c.Column.Heading == Text.InfoRewards);

    private static RowFacts Line(string? extra) => new([], extra, x => x, s => s.Label);

    [Fact]
    [Trait("Spec", "R-1367")]
    public void A_zone_tells_its_rewards()
    {
        Assert.Equal("3 / 12", Rewards.Value(Line("3 / 12")));
        Assert.All(Areas.Kinds, k => Assert.Contains(RowCells.Of(k), c => c.Column.Heading == Text.InfoRewards && !c.Column.Optional));
    }

    [Theory]
    [InlineData("10 / 12", "3 / 4", 1)] // not the letters
    [InlineData("2 / 4", "1 / 2", 0)]
    [InlineData("0 / 9", "1 / 90", -1)]
    [Trait("Spec", "R-1367")]
    [Trait("Category", "Adversarial")]
    public void Sorted_by_the_share(string a, string b, int expected)
        => Assert.Equal(expected, Math.Sign(Rewards.Order!(Line(a))!.Value.CompareTo(Rewards.Order!(Line(b))!.Value)));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("? / 3")]
    [InlineData("0 / 0")]
    [Trait("Spec", "R-1367")]
    [Trait("Category", "Adversarial")]
    public void Nothing_known_is_not_sorted(string? extra) => Assert.Null(Rewards.Order!(Line(extra)));
}

[Trait("Feature", "F141")]
public sealed class F141Tests
{
    private static readonly EventCalendar Calendar = EventCalendar.Parse("""
        FestivalId,Name,Start,End
        0,Starlight Celebration (2010),2010-12-15,2010-12-31
        0,Heavensturn (2011),2010-12-31,2011-01-17
        3,The Rising (2013),2013-08-27,2013-09-02
        9,Rising (2026),2026-08-04,2026-09-10
        153,Starlight Celebration (2024),2024-12-16,2024-12-31
        160,Starlight Celebration (2025),2025-12-16,2025-12-31
        0,Moogle Treasure Trove: The Hunt for Law (2020),2020-05-18,2020-08-11
        0,Moogle Treasure Festival 2021 - The Hunt for Pageantry (2021),2021-05-14,2021-06-14
        0,Moogle Treasure Trove: The Hunt for Lore (2021),2021-10-19,2021-12-02
        """.ReplaceLineEndings("\n"));

    private static EventCatalog Build(EventCalendar calendar, Language language = Language.French) => GameEvents.Build(
        calendar, new Dictionary<uint, FestivalQuests> { [153] = new("Fête des étoiles", 5, [new(1, "Un marché", 15)]), [9] = new("Le Lever", 6, []) }, _ => 99, language);

    private static readonly EventCatalog French = Build(Calendar);

    private static EventLine Line(string name) => French.Lines.Values.Single(l => l.Name == name);

    [Fact]
    [Trait("Spec", "R-1368")]
    public void One_line_for_all_the_runs()
    {
        Assert.Equal(["Le Lever", "Fête des étoiles", "Collection Mog Mog", "Heavensturn"], French.Rows.Select(r => r.Name)); // the last run decides the order
        Assert.Equal([2025, 2024, 2010], Line("Fête des étoiles").Runs.Select(r => r.Period.Start.Year));
        Assert.Equal(3, Line("Collection Mog Mog").Runs.Count);
        Assert.Equal(2, Line("Le Lever").Runs.Count); // "The Rising" and "Rising"
    }

    [Fact]
    [Trait("Spec", "R-1368")]
    [Trait("Category", "Adversarial")]
    public void Another_run_keeps_the_number()
    {
        var more = Build(EventCalendar.Parse("a\n0,Starlight Celebration (2010),2010-12-15,2010-12-31\n153,Starlight Celebration (2024),2024-12-16,2024-12-31\n0,Starlight Celebration (2027),2027-12-16,"));
        Assert.Equal(Line("Fête des étoiles").Id, more.Lines.Values.Single().Id);
    }

    [Fact]
    [Trait("Spec", "R-1368")]
    [Trait("Category", "Adversarial")]
    public void No_run_is_lost_in_any_language()
        => Assert.All(Enum.GetValues<Language>(), l => Assert.Equal(Calendar.Periods.Count, Build(Calendar, l).Lines.Values.Sum(e => e.Runs.Count)));

    [Theory]
    [InlineData(new int[0], "")]
    [InlineData(new[] { 2010 }, "2010")]
    [InlineData(new[] { 2010, 2013, 2014, 2015, 2014 }, "2013-2015, 2010")]
    [InlineData(new[] { 2024, 2023 }, "2023-2024")]
    [Trait("Spec", "R-1369")]
    [Trait("Category", "Adversarial")]
    public void Years_in_a_row_are_a_range(int[] years, string expected) => Assert.Equal(expected, GameEvents.Years(years));

    [Fact]
    [Trait("Spec", "R-1369")]
    [Trait("Category", "Adversarial")]
    public void A_line_is_found_by_each_of_its_years()
    {
        var years = French.Facets.Single(f => f.Id == GameEvents.YearFacet);
        Assert.Equal(["2025", "2024", "2010"], years.Of(Line("Fête des étoiles").Id));
        Assert.Equal(["2011"], years.Of(Line("Heavensturn").Id)); // it starts on the last day of 2010
        Assert.Equal(["2021", "2020"], years.Of(Line("Collection Mog Mog").Id));
        Assert.Equal(years.Options.Select(o => o.Key).OrderDescending(), years.Options.Select(o => o.Key));
    }

    [Fact]
    [Trait("Spec", "R-1369")]
    public void Years_have_their_column()
    {
        var cells = RowCells.Of(CollectibleKind.Event);
        Assert.Equal([Text.FacetType, Text.EventYear, Text.EventDates], cells.Select(c => c.Column.Heading));
        RowFacts Facts(string name) => new(French.Sources.For(Line(name).Id), null, x => x, s => s.Label);
        Assert.Equal(["Seasonal", "2024-2025, 2010", "16/12/2025 - 31/12/2025"], RowCells.Values(cells, Facts("Fête des étoiles")));
        Assert.True(cells[1].Order!(Facts("Fête des étoiles")) > cells[1].Order!(Facts("Collection Mog Mog")));
        var own = ColumnChoices.Optional(CollectibleKind.Event, cells, new OptionalFacts(French.Facets, _ => null, _ => null, _ => null, CultureInfo.InvariantCulture), [.. French.Lines.Keys]);
        Assert.Empty(own); // not twice
    }

    private static IReadOnlyList<QuestInfoRow> Fixed(string name, int run, string today)
        => GameEvents.Fixed(Line(name), Line(name).Runs[run], DateOnly.Parse(today, CultureInfo.InvariantCulture), Language.French);

    [Fact]
    [Trait("Spec", "R-1370")]
    public void Every_run_is_listed_and_one_is_chosen()
    {
        var rows = Fixed("Fête des étoiles", 1, "2026-01-01");
        Assert.Equal("Type", rows[0].Label);
        Assert.False(rows[0].Scrolls);
        var runs = rows.Skip(1).ToList();
        Assert.Equal(["2025", "2024", "2010"], runs.Select(r => r.Label));
        Assert.Equal([false, true, false], runs.Select(r => r.Chosen));
        Assert.All(runs, r => Assert.True(r.Scrolls));
        Assert.Equal(Line("Fête des étoiles").Runs.Select(r => (int?)r.Id), runs.Select(r => r.Inside!.Part));
        Assert.Contains("The Hunt for Lore", Fixed("Collection Mog Mog", 0, "2026-01-01")[1].Value, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("2026-08-03", RowStatus.Available)]
    [InlineData("2026-08-04", RowStatus.Owned)]
    [InlineData("2026-09-10", RowStatus.Owned)]
    [InlineData("2026-09-11", null)]
    [Trait("Spec", "R-1370")]
    [Trait("Category", "Adversarial")]
    public void The_first_and_last_days_count(string today, RowStatus? expected) => Assert.Equal(expected, Fixed("Le Lever", 0, today)[1].Status);

    [Fact]
    [Trait("Spec", "R-1370")]
    [Trait("Category", "Adversarial")]
    public void An_unknown_end_goes_on_once_started() // R-1380
    {
        var line = Build(EventCalendar.Parse("a\n0,Starlight Celebration (2027),2027-12-16,")).Lines.Values.Single();
        Assert.Equal(RowStatus.Owned, GameEvents.Fixed(line, line.Runs[0], new DateOnly(2027, 12, 20), Language.French)[1].Status);
        Assert.Equal(RowStatus.Available, GameEvents.Fixed(line, line.Runs[0], new DateOnly(2027, 12, 1), Language.French)[1].Status);
    }

    [Fact]
    [Trait("Spec", "R-1370")]
    [Trait("Category", "Adversarial")]
    public void A_page_shows_the_run_it_names_else_the_last()
    {
        var line = Line("Fête des étoiles");
        Assert.Equal(line.Runs[0], French.Shown(GameEvents.Page(line.Id))!.Value.Run);
        Assert.Equal(line.Runs[0], French.Shown(GameEvents.Page(line.Id) with { Part = 12 })!.Value.Run); // of no line
        Assert.Null(French.Shown(GameEvents.Page(5)));
        Assert.Null(French.PageOf(0));
        Assert.All(line.Runs, r => Assert.Equal((line, r), French.Shown(French.PageOf(r.Id)!)));
        Assert.All(line.Runs, r => Assert.Equal(line.Id, French.PageOf(r.Id)!.Id));
    }

    [Fact]
    [Trait("Spec", "R-1370")]
    [Trait("Category", "Adversarial")]
    public void Below_is_the_run_that_is_chosen()
    {
        var line = Line("Fête des étoiles");
        IReadOnlyList<QuestInfoRow> Rows(int run) => GameEvents.Rows(line, line.Runs[run], French, [("Mascottes", [])], _ => null, Language.French);
        Assert.Contains(Rows(1), r => r.Quest == 1);
        Assert.DoesNotContain(Rows(1), r => r.Label == "Mascottes");
        Assert.Equal("Fête des étoiles", Rows(2)[0].Label);
        Assert.Equal(Loc.Get(Language.French, Text.NoDetails), Assert.Single(Rows(2).Skip(1)).Value); // nothing is known of 2010
    }
}
