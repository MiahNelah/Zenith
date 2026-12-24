using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F143")]
public sealed class F143Tests
{
    [Property]
    [Trait("Spec", "R-1374")]
    [Trait("Category", "Adversarial")]
    public bool What_stays_at_the_top_never_widens(string? text, uint icon)
        => InfoWidths.Of(false, [new QuestInfoRow((text ?? string.Empty) + new string('a', 90)) { IsHeader = true, Icon = icon }]) == InfoWidths.Slight;

    private static QuestInfoRow? Obtained(string key, string name, string text) => ToldRows.Obtained((key, name), new QuestInfoRow(string.Empty, text) { Quest = 7 }, Language.French);

    [Theory]
    [Trait("Spec", "R-1375")]
    [InlineData("Premium", "Boutique en ligne", "Cérémonie du lien éternel", "Boutique en ligne (Cérémonie du lien éternel)")]
    [InlineData("Premium", "Boutique en ligne", "Boutique en ligne", "Boutique en ligne")]
    [InlineData("Premium", "Boutique en ligne", " ", "Boutique en ligne")]
    [InlineData("Other", "Autre", "Cadeau", "Cadeau")]
    public void A_short_source_is_one_line_at_the_top(string key, string name, string text, string told)
    {
        var row = Obtained(key, name, text)!;
        Assert.Equal((Loc.Get(Language.French, Text.ColumnObtained), told, 7u), (row.Label, row.Value, row.Quest));
        Assert.False(row.IsHeader);
    }

    [Theory]
    [Trait("Spec", "R-1375")]
    [Trait("Category", "Adversarial")]
    [InlineData("Eschina - L'Étendue de Rhalgr - 6 cornes d'Ixion")]
    [InlineData("Une très longue phrase que personne ne saurait lire sur une seule ligne d'une fiche")]
    public void What_has_columns_or_is_a_phrase_keeps_its_section(string text) => Assert.Null(Obtained("Purchase", "Achetable", text));

    [Property]
    [Trait("Spec", "R-1375")]
    [Trait("Category", "Adversarial")]
    public bool It_always_says_something(string? text) => Obtained("Premium", "Boutique", text ?? string.Empty) is not { } row || row.Value.Trim().Length > 0;

    [Property]
    [Trait("Spec", "R-1377")]
    [Trait("Category", "Adversarial")]
    public bool Gear_has_no_places(byte type) => InfoPages.Of(InfoKind.Item, type, spots: true, worn: true).SequenceEqual(InfoPages.Of(InfoKind.Item, type, worn: true));

    [Fact]
    [Trait("Spec", "R-1377")]
    [Trait("Category", "Adversarial")]
    public void Anything_else_keeps_them() => Assert.Contains(InfoPage.Spots, InfoPages.Of(InfoKind.Item, 48, spots: true));

    [Fact]
    [Trait("Spec", "R-1379")]
    public void Gardening_starts_without_type_nor_origin()
    {
        Assert.All(RowCells.Of(CollectibleKind.Gardening), c => Assert.True(c.Column.Optional));
        Assert.Contains(RowCells.Of(CollectibleKind.Gardening), c => c.Column.Heading == Text.ColumnObtained);
        Assert.Contains(RowCells.Of(CollectibleKind.Material), c => !c.Column.Optional);
    }

    [Fact]
    [Trait("Spec", "R-1379")]
    [Trait("Category", "Adversarial")]
    public void A_saved_choice_is_kept()
    {
        var column = RowCells.Of(CollectibleKind.Gardening)[0].Column;
        Assert.True(ColumnChoices.Shown(column, new Dictionary<string, bool> { [column.Id] = true }));
        Assert.False(ColumnChoices.Shown(column, null));
    }

    [Fact]
    [Trait("Spec", "R-1379")]
    [Trait("Category", "Adversarial")]
    public void Only_gardening_hides_its_type() => Assert.Equal([CollectibleKind.Gardening], Enum.GetValues<CollectibleKind>().Where(ColumnChoices.HidesType));

    private static Core.Sources.EventPeriod Run(string name, DateOnly start, DateOnly? end = null) => new(0, name, start, end);

    private static readonly DateOnly Autumn = new(2026, 10, 28);

    [Fact]
    [Trait("Spec", "R-1380")]
    public void An_unknown_end_is_said()
    {
        Assert.Equal("28/10/2026 - fin non annoncée", GameEvents.Dates(Run("Keybound Brawler (2026)", Autumn), Language.French));
        Assert.Equal("Depuis le 07/08/2018", GameEvents.Dates(Run("The Hunt for Rathalos (2018)", new DateOnly(2018, 8, 7)), Language.French));
        Assert.Equal("28/10/2026 - 29/10/2026", GameEvents.Dates(Run("x", Autumn, Autumn.AddDays(1)), Language.French));
    }

    [Theory]
    [Trait("Spec", "R-1380")]
    [Trait("Category", "Adversarial")]
    [InlineData("Keybound Brawler (2026)", -1, Text.EventComing)]
    [InlineData("Keybound Brawler (2026)", 0, Text.EventNow)]
    [InlineData("Keybound Brawler (2026)", 60, Text.EventNow)]
    [InlineData("GARO (2022)", 60, Text.EventLasting)]
    [InlineData("GARO (2022)", -1, Text.EventComing)]
    public void Without_end_it_goes_on(string name, int days, Text expected) => Assert.Equal(expected, GameEvents.StateOf(Run(name, Autumn), Autumn.AddDays(days)));

    [Fact]
    [Trait("Spec", "R-1380")]
    [Trait("Category", "Adversarial")]
    public void Only_what_is_known_to_stay_is_permanent()
    {
        Assert.False(Core.Sources.EventCalendar.Lasts(Run("GARO (2017)", Autumn, Autumn)));
        Assert.False(Core.Sources.EventCalendar.Lasts(Run("Heavensturn (2027)", Autumn)));
        Assert.Null(GameEvents.StateOf(Run("x", Autumn, Autumn), Autumn.AddDays(1)));
    }

    [Theory]
    [Trait("Spec", "R-1381")]
    [InlineData(InfoKind.Item, default(CollectibleKind), 21800u, 21800u, "21800")]
    [InlineData(InfoKind.Fish, CollectibleKind.Fish, 5u, 5u, "5")]
    [InlineData(InfoKind.Recipe, default(CollectibleKind), 7u, 21800u, "21800")]
    [InlineData(InfoKind.Sources, CollectibleKind.Mount, 45u, 0u, "45")]
    [InlineData(InfoKind.Duty, CollectibleKind.Raid, 9u, 0u, "9")]
    public void A_page_has_its_number(InfoKind kind, CollectibleKind tab, uint id, uint item, string told) => Assert.Equal(told, InfoIds.Of(new InfoTarget(kind, id, tab), item));

    [Fact]
    [Trait("Spec", "R-1423")]
    [Trait("Category", "Adversarial")]
    public void Nothing_has_no_number() => Assert.Equal(string.Empty, InfoIds.Of(new InfoTarget(InfoKind.Item, 0)));

    [Theory]
    [Trait("Spec", "R-1423")]
    [Trait("Category", "Adversarial")]
    [InlineData(100f, 30f, 200f, 108f)]
    [InlineData(162f, 30f, 200f, 170f)]
    [InlineData(163f, 30f, 200f, null)]
    [InlineData(900f, 30f, 200f, null)]
    [InlineData(0f, 30f, 200f, 0f)]
    public void The_number_follows_the_name_when_there_is_room(float name, float number, float room, float? at) => Assert.Equal(at, InfoIds.After(name, number, room));

    [Property]
    [Trait("Spec", "R-1381")]
    [Trait("Category", "Adversarial")]
    public bool The_number_is_always_there(uint id) => id == 0 || Enum.GetValues<InfoKind>().All(k => InfoIds.Of(new InfoTarget(k, id)).Contains(id.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));

    private static Origin Sold(string seller, uint item, string currency, uint count, string? zone = null) => new(OriginKind.Exchange, "prix")
    {
        Second = seller, Third = zone, Icon = 65, Costs = [(currency, count)], Paid = [new PriceTag(item, currency, item + 1000, "0")], Seller = new InfoTarget(InfoKind.Merchant, 4),
    };

    private static IReadOnlyList<QuestInfoRow> Outfit(IReadOnlyList<Origin> ways, params KnownSource[] known) => OutfitSources.Rows([new SourcedPiece("Tunique", 1, 1, ways)], [], known, Language.French);

    [Fact]
    [Trait("Spec", "R-1382")]
    public void An_outfit_is_told_with_tables()
    {
        var rows = Outfit([Sold("Auriana", 28, "Mémoquartz", 495, "Mor Dhona")]);
        Assert.Equal((true, Loc.Get(Language.French, Text.OriginExchange)), (rows[0].IsHeader, rows[0].Label));
        Assert.Equal([Loc.Get(Language.French, Text.OriginShop), Loc.Get(Language.French, Text.ColumnPrice)], rows[0].Cells!.Select(c => c.Text));
        Assert.Equal("Auriana", rows[1].Cells![0].Text);
        Assert.Equal((28u, 1028u, "Mémoquartz", "495"), Assert.Single(rows[1].Cells![1].Tags) is var t ? (t.Item, t.Icon, t.Name, t.Count) : default);
        Assert.Contains("Mor Dhona", rows[1].Tooltip, StringComparison.Ordinal);
        Assert.DoesNotContain(rows, r => r.Value.Contains('—', StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Spec", "R-1382")]
    [Trait("Category", "Adversarial")]
    public void Gils_and_seals_have_no_name_but_their_icon()
    {
        var gils = new Origin(OriginKind.Shop, "120") { Second = "Marchande", Icon = QuestInfo.GilIcon, Costs = [(string.Empty, 120)] };
        Assert.Equal((0u, QuestInfo.GilIcon, "120"), Assert.Single(Outfit([gils])[1].Cells!.SelectMany(c => c.Tags)) is var t ? (t.Item, t.Icon, t.Count) : default);
        var seals = new Origin(OriginKind.Company, "9") { Second = "Intendant", Icon = 3, Costs = [(string.Empty, 9)], Paid = [new PriceTag(20, "Sceaux", 77, "9")] };
        Assert.Equal((20u, 77u), Assert.Single(Outfit([seals])[1].Cells!.SelectMany(c => c.Tags)) is var s ? (s.Item, s.Icon) : default);
    }

    private static KnownSource Store(string text) => new("Premium", "Boutique en ligne", text);

    [Fact]
    [Trait("Spec", "R-1383")]
    [Trait("Category", "Adversarial")]
    public void A_store_is_told_once()
    {
        var way = new Origin(OriginKind.Store, "Mog Station"); // the name of the store says nothing more
        foreach (var rows in new[] { Outfit([way], Store("Boutique en ligne")), Outfit([way]), Outfit([], Store("Boutique en ligne")) })
        {
            var row = Assert.Single(rows);
            Assert.Equal((false, Loc.Get(Language.French, Text.ColumnObtained), "Boutique en ligne"), (row.IsHeader, row.Label, row.Value));
        }
    }

    [Fact]
    [Trait("Spec", "R-1383")]
    public void An_event_leads_to_its_page()
    {
        var page = GameEvents.Page(7);
        var rows = Outfit([], new KnownSource("Event", "Événement", "Feux de la Lune (2025)") { Line = new QuestInfoRow(string.Empty, "x") { Inside = page } });
        Assert.Equal(("Événement", "Feux de la Lune (2025)", page), (rows[0].Label, rows[1].Value, rows[1].Inside));
    }

    [Fact]
    [Trait("Spec", "R-1383")]
    [Trait("Category", "Adversarial")]
    public void A_way_found_in_a_text_is_not_repeated()
    {
        var quest = new Origin(OriginKind.Quest, "Le chant") { Quest = 7 };
        Assert.Single(OutfitSources.Rows([new SourcedPiece("Tunique", 1, 1, [quest])], [quest], [], Language.French), r => !r.IsHeader);
        Assert.Single(OutfitSources.Rows([new SourcedPiece("Tunique", 1, 1, [])], [quest], [], Language.French), r => r.Quest == 7);
    }
}
