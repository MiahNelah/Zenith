using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F130")]
public sealed class F130Tests
{
    private const string Drops = "ItemId,SubmarineExplorationId,LootTier,NormalMin,NormalMax,PoorMin,PoorMax,OptimalMin,OptimalMax\n10,1,2,30,35,25,30,35,40\n11,1,1,1,1,1,1,1,1\n10,1,3,1,1,1,1,1,1\nx,1,1,1,1,1,1,1,1\n12,0,1,1,1,1,1,1,1\n";
    private const string Air = "ItemId,AirshipExplorationPointId\n20,0\n21,3\n";
    private const string Unlocks = "SubmarineExplorationId,SubmarineExplorationUnlockId,RankRequired\n1,0,1\n3,1,4\n4,4,4\n";
    private const string AirUnlocks = "AirshipExplorationPointId,AirshipExplorationPointUnlockId,SurveillanceRequired,RankRequired\n0,0,0,1\n3,1,0,7\n";

    private static readonly VoyageCatalog Catalog = Voyages.Build(
        [
            new(1000, true, "Mer de nuages - secteur 1", "Mer de nuages", 1, 180, 7), new(1, false, "Écueils (A)", "Mer des noyades", 1, 180, 5), new(3, false, "Noyades (C)", "Mer des noyades", 4, 250, 5),
            new(9, false, " ", null, 0, 0, 5), new(0, false, "zéro", null, 0, 0, 5),
        ],
        Voyages.Parse(Drops, Air, Unlocks, AirUnlocks),
        Language.French);

    private static LootItem? Item(uint id) => id == 11 ? null : new(id, $"i{id}", 1, false, null);

    [Fact]
    [Trait("Spec", "R-1330")]
    [Trait("Category", "Adversarial")]
    public void The_files_keep_what_can_be_read()
    {
        Assert.Equal([11u, 10u], Catalog.Data.Drops[1].Select(d => d.Item)); // once each, by tier
        Assert.False(Catalog.Data.Drops.ContainsKey(0));
        Assert.Equal((25, 40), (Catalog.Data.Drops[1][1].Min, Catalog.Data.Drops[1][1].Max));
        Assert.Equal([20u], Catalog.Data.Drops[1000].Select(d => d.Item)); // the first airship sector has the number 0
        Assert.Equal(new Dictionary<uint, uint> { [3] = 1, [1003] = 1001 }, Catalog.Data.From); // never itself
    }

    [Fact]
    [Trait("Spec", "R-1330")]
    [Trait("Category", "Adversarial")]
    public void Missing_files_say_nothing()
    {
        Assert.Empty(Voyages.Parse(null, "", " ", null).Drops);
        Assert.Throws<FormatException>(() => Voyages.Parse("a,b\n1,2", null, null, null)); // another format is a mistake to see
    }

    [Fact]
    [Trait("Spec", "R-1330")]
    [Trait("Category", "Adversarial")]
    public void Submersibles_come_first_and_nameless_sectors_are_left_out() => Assert.Equal([1u, 3u, 1000u], Catalog.Rows.Select(r => r.Id));

    [Fact]
    [Trait("Spec", "R-1331")]
    public void A_sector_tells_its_loot_and_what_it_opens()
    {
        var rows = Voyages.Rows(Catalog.Details[1], Catalog, Item, i => i == 10 ? 34500u : 0u, Language.French);
        Assert.Equal(["x25-40", "34500"], new[] { rows[2].Cells![1].Text, string.Concat(rows[2].Cells![2].Tags[0].Count.Where(char.IsDigit)) });
        Assert.Equal(["Écueils (A)", "Butin de palier 2", "i10", "Débloque", "Noyades (C)"], rows.Select(r => r.IsHeader ? r.Label : r.Value)); // no title for a tier without known item
        Assert.Equal(Voyages.Page(3), rows[^1].Inside);
        var top = Voyages.Fixed(Catalog.Details[3], Catalog, Language.French);
        Assert.Contains(top, r => r.Value == "4 h 10");
        Assert.Equal(Voyages.Page(1), top[^1].Inside);
    }

    [Theory]
    [InlineData("Sea of Clouds 12", "Sea of Clouds")]
    [InlineData("Mer de nuages - secteur 3", "Mer de nuages")]
    [InlineData("7", "7")]
    [Trait("Spec", "R-1330")]
    [Trait("Category", "Adversarial")]
    public void The_sea_is_the_name_without_its_number(string sector, string sea) => Assert.Equal(sea, Voyages.SeaOf(sector));
}

[Trait("Feature", "F131")]
public sealed class F131Tests
{
    private static readonly EventCalendar Calendar = EventCalendar.Parse("""
        FestivalId,Name,Start,End
        0,Starlight Celebration (2010),2010-12-15,2010-12-31
        153,Starlight Celebration (2024),2024-12-16,2024-12-31
        39,"Yo-kai Watch: Gather One, Gather All! (2020)",2020-08-19,
        39,"Yo-kai Watch: Gather One, Gather All! (2026)",2026-08-04,2026-09-01
        0,Moogle Treasure Trove: The Hunt for Law (2020),2020-05-18,2020-08-11
        0,Moogle Treasure Festival 2021 - The Hunt for Pageantry (2021),2021-05-14,2021-06-14
        9,The Rising (2026),2026-08-04,2026-09-10
        """.ReplaceLineEndings("\n"));

    private static readonly EventCatalog French = GameEvents.Build(
        Calendar,
        new Dictionary<uint, FestivalQuests> { [153] = new("Fête des étoiles", 5, [new(1, "Un marché", 15)]), [39] = new("Visiteurs", 6, [new(2, "Whisper sur la ville", 15)]) },
        _ => 99,
        Language.French);

    private static EventRow Run(string english) => French.Details.Values.Single(e => e.Period.Name == english);

    [Fact]
    [Trait("Spec", "R-1332")]
    public void Events_have_the_names_of_the_game()
    {
        Assert.Equal("Fête des étoiles (2024)", Run("Starlight Celebration (2024)").Name);
        Assert.Equal("Fête des étoiles (2010)", Run("Starlight Celebration (2010)").Name); // even without quests left
        Assert.Equal("Whisper sur la ville (2020)", Run("Yo-kai Watch: Gather One, Gather All! (2020)").Name);
        Assert.Equal("Collection Mog Mog - The Hunt for Law (2020)", Run("Moogle Treasure Trove: The Hunt for Law (2020)").Name);
        Assert.Equal("The Rising (2026)", Run("The Rising (2026)").Name); // the game says nothing of it
        Assert.All(French.Rows, r => Assert.NotEqual(0u, r.Icon));
    }

    [Fact]
    [Trait("Spec", "R-1332")]
    [Trait("Category", "Adversarial")]
    public void Two_events_of_the_same_day_are_two_lines() => Assert.Equal(7, French.Rows.Select(r => r.Id).Distinct().Count());

    [Fact]
    [Trait("Spec", "R-1334")]
    [Trait("Category", "Adversarial")]
    public void A_source_leads_to_its_run()
    {
        Assert.Equal(Run("Starlight Celebration (2024)").Id, Calendar.RunOf("The Starlight Celebration (2024)"));
        Assert.Equal(Run("Yo-kai Watch: Gather One, Gather All! (2026)").Id, Calendar.RunOf("Yo-kai Watch Collaboration - Obtain 13 Yo-kai Minions"));
        Assert.Equal(0u, Calendar.RunOf("The Starlight Celebration (2031)"));
        Assert.Equal(0u, Calendar.RunOf(null));
    }

    [Fact]
    [Trait("Spec", "R-1334")]
    [Trait("Category", "Adversarial")]
    public void Only_the_events_whose_sources_give_no_date_share_them()
    {
        uint Id(string name) => Run(name).Id;
        Assert.True(Calendar.SameEvent(Id("Yo-kai Watch: Gather One, Gather All! (2020)"), Id("Yo-kai Watch: Gather One, Gather All! (2026)")));
        Assert.True(Calendar.SameEvent(Id("Moogle Treasure Trove: The Hunt for Law (2020)"), Id("Moogle Treasure Festival 2021 - The Hunt for Pageantry (2021)")));
        Assert.False(Calendar.SameEvent(Id("Starlight Celebration (2010)"), Id("Starlight Celebration (2024)")));
        Assert.False(Calendar.SameEvent(0, 0));
    }

    [Theory]
    [InlineData("2026-08-03", "À venir")]
    [InlineData("2026-08-04", "En cours")]
    [InlineData("2026-09-10", "En cours")]
    [InlineData("2026-09-11", "Terminé")]
    [Trait("Spec", "R-1333")]
    [Trait("Category", "Adversarial")]
    public void The_first_and_last_days_count(string today, string state)
        => Assert.Equal(state, GameEvents.Fixed(Run("The Rising (2026)"), DateOnly.Parse(today, System.Globalization.CultureInfo.InvariantCulture), Language.French)[^1].Value);

    [Fact]
    [Trait("Spec", "R-1333")]
    [Trait("Category", "Adversarial")]
    public void An_unknown_end_tells_no_state()
        => Assert.Equal(["Type", "Dates"], GameEvents.Fixed(Run("Yo-kai Watch: Gather One, Gather All! (2020)"), new DateOnly(2026, 12, 23), Language.French).Select(r => r.Label));

    [Fact]
    [Trait("Spec", "R-1333")]
    public void The_page_has_the_quests_then_the_other_runs()
    {
        var rows = GameEvents.Rows(Run("Starlight Celebration (2024)"), French, [("Mascottes", [])], _ => null, Language.French);
        Assert.Equal(1u, rows[2].Quest);
        Assert.Equal(GameEvents.Page(Run("Starlight Celebration (2010)").Id), rows[^1].Inside);
        Assert.DoesNotContain(rows, r => r.Label == "Mascottes");
    }
}

[Trait("Feature", "F130")]
public sealed class SheetCleaningTests
{
    [Theory]
    [InlineData("Une imitation.\n. . . . . ", "Une imitation.")]
    [InlineData(" . . . . . ", "")]
    [InlineData("♪☆♪\r\nKweh !", "Kweh !")]
    [Trait("Spec", "R-1324")]
    [Trait("Category", "Adversarial")]
    public void Lines_without_a_word_are_left_out(string text, string kept) => Assert.Equal(kept, SheetSources.Worded(text));

    [Fact]
    [Trait("Spec", "R-1337")]
    [Trait("Category", "Adversarial")]
    public void What_is_hidden_is_left_out_unless_it_is_all_there_is()
    {
        QuestInfoRow Head(string text) => new(text) { IsHeader = true };
        QuestInfoRow Line(string text) => new(string.Empty, text);
        IReadOnlyList<QuestInfoRow> both = [Head("Sort"), Line("Le Gouffre"), Line(Spoilers.Mask)];
        IReadOnlyList<QuestInfoRow> alone = [Head("Sort"), new("Description", "texte") { Wraps = true }, Head("Instance"), Line(Spoilers.Mask)];
        Assert.Equal(["Le Gouffre"], Spoilers.WithoutSomeMasked(both).Skip(1).Select(r => r.Value));
        Assert.Same(alone, Spoilers.WithoutSomeMasked(alone));
    }

    [Fact]
    [Trait("Spec", "R-1332")]
    [Trait("Category", "Adversarial")]
    public void Only_the_emblems_are_not_square() => Assert.Equal([1f, 1f, 1f], new[] { 0u, 80100u, 80200u }.Select(GameEvents.Shape));
}

[Trait("Feature", "F132")]
public sealed class F132Tests
{
    [Theory]
    [InlineData("Mesouaidonque - 6,000 Cosmocredits", "Mesouaidonque", 6000, "Cosmocredits", false)]
    [InlineData("Zawawa - Camp Broken Glass (Garlemald) - 350 Bicolor Gemstones (Rank 3)", "Zawawa", 350, "Bicolor Gemstones", true)]
    [InlineData("Edelina - Mor Dhona - 50,000,000 Gil", "Edelina", 50000000, "Gil", false)]
    [InlineData("Resistance supplier - Zadnor - 5 Bozjan Gold Coins and 30 Bozjan Platinum Coins", "Resistance supplier", 30, "Bozjan Platinum Coins", true)]
    [Trait("Spec", "R-1336")]
    [Trait("Category", "Adversarial")]
    public void A_price_is_read_whole(string text, string seller, int count, string goods, bool noted)
    {
        var read = CommunityTexts.Read(text);
        Assert.Equal((seller, count, goods), read.Sale);
        Assert.Equal(noted, read.Noted);
    }

    [Fact]
    [Trait("Spec", "R-1336")]
    [Trait("Category", "Adversarial")]
    public void Names_are_found_in_every_form()
    {
        Assert.Equal("Trophy Crystals", CommunityTexts.Read("1,000 Trophy Crystals").Goods);
        Assert.Null(CommunityTexts.Read("PvP Series 1 - Level 5").Goods);
        Assert.Equal("Dreams Come True", CommunityTexts.Read("Quest \"Dreams Come True\" (Requires Loporrits Rank 8)").Quest);
        Assert.Equal(["Maisenta", "Roarich"], CommunityTexts.Several("Maisenta (Gridania) / Roarich (Ul'dah)"));
        Assert.Equal("Timeworn Gliderskin Map", CommunityTexts.FirstOf("Timeworn Gliderskin/Zonureskin Map"));
        Assert.Equal([("The Northern Empty", "A"), ("The Northern Empty", "M")], CommunityTexts.Sectors("Subaquatic Voyages - The Northern Empty (A/M)"));
        Assert.Equal([("Deep-sea Site", "AA"), ("Sea of Ash", "S")], CommunityTexts.Sectors("Subaquatic Voyages - Deep-sea Site (AA), Sea of Ash (S)"));
        Assert.Empty(CommunityTexts.Sectors("Diadem (Hard)"));
    }

    [Property]
    [Trait("Spec", "R-1336")]
    [Trait("Category", "Adversarial")]
    public bool Any_text_can_be_read(string? text)
    {
        var told = text ?? string.Empty;
        _ = CommunityTexts.Read(told);
        _ = CommunityTexts.Sectors(told);
        return CommunityTexts.Several(told).All(n => n.Length > 0);
    }
}

[Trait("Feature", "F133")]
public sealed class F133Tests
{
    private static readonly QuestInfoRow Title = new("Carte") { IsHeader = true };

    private static float Of(params QuestInfoRow[] rows) => InfoWidths.Of(false, [new QuestInfoRow("Rareté", "★★★")], [Title, .. rows]);

    [Fact]
    [Trait("Spec", "R-1335")]
    public void A_page_with_little_is_narrow()
        => Assert.Equal(InfoWidths.Slight, Of(new QuestInfoRow("Description", new string('a', 500)) { Wraps = true }, new QuestInfoRow("PNJ") { IsHeader = true }, new QuestInfoRow(string.Empty, "Memeroon")));

    [Fact]
    [Trait("Spec", "R-1335")]
    [Trait("Category", "Adversarial")]
    public void What_does_not_fit_keeps_the_whole_width()
    {
        Assert.Equal(InfoWidths.Whole, InfoWidths.Of(true, [], [Title]));
        Assert.Equal(InfoWidths.Whole, InfoWidths.Of(false, [new QuestInfoRow("Obtention", new string('a', 60))], [Title]));
        Assert.Equal(InfoWidths.Whole, Of(new QuestInfoRow(string.Empty, new string('a', 80))));
        Assert.Equal(InfoWidths.Whole, Of([.. Enumerable.Range(0, 9).Select(i => new QuestInfoRow(string.Empty, $"{i}"))]));
        Assert.Equal(InfoWidths.Whole, Of(new QuestInfoRow(string.Empty, "a") { Cells = [new InfoCell(new string('a', 30)), new InfoCell("b")] }, new QuestInfoRow(string.Empty, "a") { Cells = [new InfoCell("a"), new InfoCell(new string('b', 30))] }));
    }

    [Fact]
    [Trait("Spec", "R-1335")]
    [Trait("Category", "Adversarial")]
    public void Nothing_at_all_is_narrow() => Assert.Equal(InfoWidths.Slight, InfoWidths.Of(false, [], []));

    [Property]
    [Trait("Spec", "R-1335")]
    [Trait("Category", "Adversarial")]
    public bool There_are_two_widths_only(bool buttons, string? text) => Of(new QuestInfoRow(string.Empty, text ?? string.Empty)) is InfoWidths.Slight or InfoWidths.Whole && InfoWidths.Of(buttons, [], []) == (buttons ? InfoWidths.Whole : InfoWidths.Slight);
}
