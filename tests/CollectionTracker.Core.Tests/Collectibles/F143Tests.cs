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
    [InlineData(InfoKind.Item, default(CollectibleKind), 21800u, 21800u, "Item 21800")]
    [InlineData(InfoKind.Fish, CollectibleKind.Fish, 5u, 5u, "Item 5")]
    [InlineData(InfoKind.Recipe, default(CollectibleKind), 7u, 21800u, "Recipe 7, Item 21800")]
    [InlineData(InfoKind.Sources, CollectibleKind.Mount, 45u, 0u, "Mount 45")]
    [InlineData(InfoKind.Duty, CollectibleKind.Raid, 9u, 0u, "Duty 9")]
    public void A_page_has_its_number(InfoKind kind, CollectibleKind tab, uint id, uint item, string told) => Assert.Equal(told, InfoIds.Of(new InfoTarget(kind, id, tab), item));

    [Fact]
    [Trait("Spec", "R-1381")]
    [Trait("Category", "Adversarial")]
    public void It_is_only_told_while_a_key_is_held()
    {
        Assert.Equal("Baudrier", InfoIds.Name("Baudrier", "Item 5", false));
        Assert.Equal("Baudrier  [Item 5]", InfoIds.Name("Baudrier", "Item 5", true));
        Assert.Equal("Baudrier", InfoIds.Name("Baudrier", string.Empty, true));
        Assert.Equal(string.Empty, InfoIds.Name(null, "Item 5", false));
    }

    [Property]
    [Trait("Spec", "R-1381")]
    [Trait("Category", "Adversarial")]
    public bool The_number_is_always_there(uint id) => Enum.GetValues<InfoKind>().All(k => InfoIds.Of(new InfoTarget(k, id)).Contains(id.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));
}
