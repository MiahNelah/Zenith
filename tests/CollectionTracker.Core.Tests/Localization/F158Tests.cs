using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Localization;

[Trait("Feature", "F158")]
public sealed class F158Tests
{
    private static readonly LanguageNames Cursor = new("Wind-up Cursor", "curseur mécanique", "Aufzieh-Zeiger", "カーソル");

    private static NameTable Make(params NameLine[] lines) => new(Language.French, lines);

    private static NameLine Line(string sheet, uint id, string? french, string? english) => new(new NameKey(sheet, id), new LanguageNames(english, french, null, null));

    [Theory]
    [Trait("Spec", "R-1480")]
    [InlineData(Language.English, "Wind-up Cursor")]
    [InlineData(Language.French, "curseur mécanique")]
    [InlineData(Language.German, "Aufzieh-Zeiger")]
    [InlineData(Language.Japanese, "カーソル")]
    public void A_number_gives_the_name_in_each_language(Language language, string name)
        => Assert.Equal(name, Make(new NameLine(new NameKey("Companion", 1), Cursor)).Of(new NameKey("Companion", 1), language));

    [Fact]
    [Trait("Spec", "R-1480")]
    [Trait("Category", "Adversarial")]
    public void The_same_number_elsewhere_is_something_else()
    {
        var table = Make(Line("Item", 1234, "Épée", "Sword"), Line("Quest", 1234, "Départ", "Departure"));
        Assert.Equal(("Sword", "Departure"), (table.Of(new NameKey("Item", 1234), Language.English), table.Of(new NameKey("Quest", 1234), Language.English)));
        Assert.Null(table.Of(new NameKey("Fate", 1234), Language.English));
        Assert.Null(table.Of(new NameKey("Item", 1234, 1), Language.English));
        Assert.Null(table.Of(new NameKey("Item", 1234), Language.German)); // no name in it
    }

    [Fact]
    [Trait("Spec", "R-1482")]
    [Trait("Category", "Adversarial")]
    public void Two_lines_of_a_tab_with_the_same_name_are_not_mixed_up()
    {
        var table = Make(Line("ENpcResident", 1, "soldat", "Private"), Line("ENpcResident", 2, "soldat", "storm soldier"));
        Assert.Equal(("Private", "Storm soldier"), (table.Line(CollectibleKind.Npc, 1, "Soldat", Language.English), table.Line(CollectibleKind.Npc, 2, "Soldat", Language.English)));
    }

    [Fact]
    [Trait("Spec", "R-1482")]
    [Trait("Category", "Adversarial")]
    public void A_number_that_is_not_that_of_the_sheet_gives_nothing_wrong()
    {
        var table = Make(Line("ContentFinderCondition", 5, "Sastasha", "Sastasha Seagrot"), Line("PlaceName", 9, "Le Val", "The Vale"));
        Assert.Equal("The Vale", table.Line(CollectibleKind.Dungeon, 5, "Le Val", Language.English)); // the line 5 of the tab is another one: by its name
        Assert.Null(table.Line(CollectibleKind.Dungeon, 5, "Inconnu", Language.English));
        Assert.Null(table.Line(CollectibleKind.Voyage, 5, "Sastasha seule", Language.English));
    }

    [Fact]
    [Trait("Spec", "R-1480")]
    [Trait("Category", "Adversarial")]
    public void Nothing_without_a_name_of_the_client()
    {
        var table = Make(Line("Item", 1, null, "Hidden"), Line("Item", 2, " ", "Blank"), Line("Item", 3, "Vu", "Seen"), Line("Item", 3, "Encore", "Again"));
        Assert.Equal(1, table.Count);
        Assert.Equal("Seen", table.Of(new NameKey("Item", 3), Language.English)); // the first
        Assert.Equal(0, Make().Count);
    }

    [Fact]
    [Trait("Spec", "R-1482")]
    [Trait("Category", "Adversarial")]
    public void A_recipe_has_the_name_of_its_item()
    {
        var table = new NameTable(Language.French, [Line("Item", 9, "Épée", "Sword"), Line("Recipe", 3, "Autre", "Other")],
            [(new NameKey("Recipe", 1), new NameKey("Item", 9)), (new NameKey("Recipe", 2), new NameKey("Item", 404)), (new NameKey("Recipe", 3), new NameKey("Item", 9))]);
        Assert.Equal("Sword", table.Line(CollectibleKind.Craft, 1, "Épée", Language.English));
        Assert.Null(table.Of(new NameKey("Recipe", 2), Language.English)); // an unknown item
        Assert.Equal("Other", table.Of(new NameKey("Recipe", 3), Language.English)); // its own name stays
    }

    [Fact]
    [Trait("Spec", "R-1481")]
    [Trait("Category", "Adversarial")]
    public void Every_tab_and_page_may_be_asked()
    {
        foreach (var kind in Enum.GetValues<CollectibleKind>())
        {
            Assert.Null(NameKeys.Of(kind, 0));
            Assert.All([NameKeys.Of(kind, 7)], k => Assert.True(k is null or { Row: 7, Sheet.Length: > 0, Column: 0 }));
        }

        foreach (var kind in Enum.GetValues<InfoKind>())
        {
            Assert.Null(NameKeys.Of(new InfoTarget(kind, 0)));
            Assert.True(NameKeys.Of(new InfoTarget(kind, 7)) is null or { Row: 7 });
        }

        Assert.Null(NameKeys.Of((InfoTarget?)null));
        Assert.Equal(new NameKey("Companion", 7), NameKeys.Of(new InfoTarget(InfoKind.Sources, 7, CollectibleKind.Minion)));
    }

    [Property]
    [Trait("Spec", "R-1480")]
    [Trait("Category", "Adversarial")]
    public bool Each_number_keeps_its_own_name(string[] names)
    {
        var lines = (names ?? []).Select((n, i) => Line("Item", (uint)i + 1, "nom", n)).ToArray(); // all the same for the client
        var table = Make(lines);
        return lines.All(l => table.Of(l.Key, Language.English) == (NameTable.Clean(l.Names.English) is { Length: > 0 } name ? name : null));
    }
}
