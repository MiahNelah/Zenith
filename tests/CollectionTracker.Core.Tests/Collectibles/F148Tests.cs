using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F148")]
public sealed class F148Tests
{
    private static readonly KeyItemRow Letter = new(2000100, "Lettre", 5, 700, "Le facteur", 2, "Quêtes annexes", 1);
    private static readonly KeyItemRow Hairpin = new(2000021, "Épingle", 6);

    private static KeyItemCatalog Of(params KeyItemRow[] rows) => KeyItems.Build(rows, Language.French);

    [Fact]
    [Trait("Spec", "R-1410")]
    public void A_line_says_its_section_and_its_quest()
    {
        var catalog = Of(Letter);
        var source = Assert.Single(catalog.Sources.For(2000100));
        Assert.Equal(("Quêtes annexes", "Le facteur"), (source.Category, source.Label));
        Assert.Equal("3.0", catalog.Patches[2000100]);
        Assert.Equal(700u, catalog.Quests[2000100]);
    }

    [Fact]
    [Trait("Spec", "R-1410")]
    [Trait("Category", "Adversarial")]
    public void Without_quest_it_comes_last_and_says_so()
    {
        var catalog = Of(Hairpin, Letter, Letter with { Id = 2000200, Name = "Autre", Section = 1, SectionName = "Épopée" });
        Assert.Equal([2000200u, 2000100u, 2000021u], catalog.Rows.Select(r => r.Id));
        Assert.Equal("Sans quête", catalog.Sources.For(2000021)[0].Category);
        Assert.False(catalog.Quests.ContainsKey(2000021));
        Assert.False(catalog.Patches.ContainsKey(2000021));
    }

    [Fact]
    [Trait("Spec", "R-1410")]
    [Trait("Category", "Adversarial")]
    public void The_same_name_for_the_same_quest_is_one_line()
        => Assert.Equal([2000100u, 2000102u], Of(Letter, Letter with { Id = 2000101, Name = " Lettre " }, Letter with { Id = 2000102, Quest = 701 }).Rows.Select(r => r.Id));

    [Fact]
    [Trait("Spec", "R-1410")]
    [Trait("Category", "Adversarial")]
    public void Nameless_rows_are_left_out() => Assert.Empty(Of(Letter with { Name = " " }, Letter with { Name = null }, Letter with { Id = 0 }).Rows);

    [Fact]
    [Trait("Spec", "R-1412")]
    [Trait("Category", "Adversarial")]
    public void A_quest_out_of_the_journal_is_not_told()
    {
        var catalog = Of(Letter with { Quest = 0 }); // its name is still known
        Assert.Equal(("Sans quête", string.Empty), (catalog.Sources.For(2000100)[0].Category, catalog.Sources.For(2000100)[0].Label));
        Assert.Empty(catalog.Quests);
    }

    [Fact]
    [Trait("Spec", "R-1410")]
    [Trait("Category", "Adversarial")]
    public void Nothing_to_follow()
    {
        Assert.False(Fates.HasState(CollectibleKind.KeyItem));
        Assert.True(Sections.IsInformation(nameof(CollectibleKind.KeyItem)));
        Assert.True(Sections.IsBelow(nameof(CollectibleKind.KeyItem)));
    }

    [Property]
    [Trait("Spec", "R-1410")]
    [Trait("Category", "Adversarial")]
    public bool Nothing_is_lost(byte[] quests)
    {
        KeyItemRow[] rows = [.. (quests ?? []).Select((q, i) => Letter with { Id = 2000000u + (uint)i, Name = $"n{i % 4}", Quest = q % 5u, Section = q % 3u })];
        var catalog = Of(rows);
        return catalog.Rows.Select(r => (r.Name, catalog.Quests.GetValueOrDefault(r.Id))).ToHashSet().SetEquals(rows.Select(r => (r.Name, r.Quest))) && catalog.Rows.Select(r => r.Order).SequenceEqual(Enumerable.Range(1, catalog.Rows.Count));
    }
}
