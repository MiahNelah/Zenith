using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Sources;

[Trait("Feature", "F129")]
[Trait("Category", "Adversarial")]
public sealed class F129Tests
{
    [Fact]
    [Trait("Spec", "R-1321")]
    public void A_fate_is_read_with_who_is_there()
    {
        var text = CommunityTexts.Read("Lv 12 Ruffled Dodo - FATE: \"Don't Drink the Water\" - Lower La Noscea (21,34)");
        Assert.Equal((12, "Don't Drink the Water"), (text.Level, text.Fate));
        Assert.Equal(("Ruffled Dodo", "Lower La Noscea"), text.Cuts[1]);
    }

    [Theory]
    [Trait("Spec", "R-1321")]
    [InlineData("Lv 50 - Monarch Ogrefly - B Rank Hunt - South Shroud", "Monarch Ogrefly", "South Shroud")]
    [InlineData("Lv 50 Croque-Mitaine - S-Rank Hunt - Middle La Noscea", "Croque-Mitaine", "Middle La Noscea")]
    [InlineData("The Mudman (A Rank) - Il Mheg", "The Mudman", "Il Mheg")]
    [InlineData(" Lv 30 Apkallu  -  Eastern La Noscea (30, 34) ", "Apkallu", "Eastern La Noscea")]
    public void A_monster_and_its_zone_are_read_however_they_are_written(string written, string monster, string zone)
        => Assert.Equal((monster, zone), CommunityTexts.Read(written).Cuts[1]);

    [Fact]
    [Trait("Spec", "R-1321")]
    public void A_name_with_a_dash_can_still_be_found()
        => Assert.Equal(["Rafflesia - The Second Coil of Bahamut - Turn 1", "The Second Coil of Bahamut - Turn 1", "Turn 1"], CommunityTexts.Read("Lv 50 Rafflesia - The Second Coil of Bahamut - Turn 1").Cuts.Select(c => c.After));

    [Fact]
    [Trait("Spec", "R-1321")]
    public void What_is_given_to_someone_is_read()
        => Assert.Equal(("Kornago Merchant", 20, "Faded Remnants of Resilience"), CommunityTexts.Read("Kornago Merchant - Bentbranch Meadows - 20 Faded Remnants of Resilience").Sale);

    [Theory]
    [Trait("Spec", "R-1321")]
    [InlineData("The Binding Coil of Bahamut T1", "the Binding Coil of Bahamut - Turn 1")]
    [InlineData("The Dragon’s Neck", "the Dragon's Neck")]
    public void Names_are_compared_whatever_their_writing(string community, string game) => Assert.Equal(CommunityTexts.Key(game), CommunityTexts.Key(community));

    [Property]
    [Trait("Spec", "R-1321")]
    public bool Any_text_can_be_read(string? text) => CommunityTexts.Read(text ?? string.Empty) is { Level: >= 0 and < 1000, Cuts.Count: > 0 };

    [Fact]
    [Trait("Spec", "R-1322")]
    public void The_same_way_is_told_once()
    {
        var duty = new Origin(OriginKind.Duty, "Sastasha") { Inside = new InfoTarget(InfoKind.Duty, 4, CollectibleKind.Dungeon) };
        Assert.True(SheetSources.Same(duty, duty with { Text = "autre" }));
        Assert.False(SheetSources.Same(duty, duty with { Inside = new InfoTarget(InfoKind.Duty, 5) }));
        Assert.False(SheetSources.Same(duty, duty with { Kind = OriginKind.Fate }));
        Assert.False(SheetSources.Same(new Origin(OriginKind.Quest, "a") { Quest = 1 }, new Origin(OriginKind.Quest, "a") { Quest = 2 }));
    }

    [Fact]
    [Trait("Spec", "R-1320")]
    public void What_a_line_does_not_have_is_no_choice()
    {
        var facet = FacetBuilder.Named("company", Text.InfoCompany, [(1, 0, "Sans allégeance"), (2, 3, "Les Immortels"), (3, 1, "Le Maelstrom"), (4, 2, " "), (5, 1, "Le Maelstrom")]);
        Assert.Equal(["Le Maelstrom", "Les Immortels"], facet.Options.Select(o => o.Label));
        Assert.Empty(facet.Of(1));
        Assert.Empty(facet.Of(4));
        Assert.Equal(["1"], facet.Of(5));
    }

    [Property]
    [Trait("Spec", "R-1327")]
    public bool Every_item_of_a_loot_leads_somewhere(uint id, bool followed)
    {
        var line = Loot.Line(new LootItem(id, "x", 1, false, followed ? new QuestState(RowStatus.Missing, "", new WishLink("a", 0, "x")) : null));
        return line.Inside == new InfoTarget(InfoKind.Item, id);
    }

    [Fact]
    [Trait("Spec", "R-1327")]
    public void A_coffer_still_leads_to_its_contents()
        => Assert.Equal(InfoKind.Container, Loot.Line(new LootItem(1, "x", 1, false, null) { Contents = [new LootItem(2, "y", 1, false, null)] }).Inside?.Kind);
}
