using FsCheck.Xunit;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F205")]
public sealed class F205Tests
{
    private static LootItem Item(uint id, bool gear, RowStatus? status)
        => new(id, $"Item {id}", 1, gear, status is { } known ? new QuestState(known, string.Empty, new WishLink(string.Empty, 0, null)) : null);

    // 1-9: gear, odd ones owned; 10-19: collected, odd ones owned; 20-29: not followed; 99: hidden
    private static LootItem? ItemOf(uint id) => id == 99 ? null : Item(id, id < 10, id >= 20 ? null : id % 2 == 1 ? RowStatus.Owned : RowStatus.Missing);

    [Theory]
    [Trait("Spec", "R-1950")]
    [InlineData(283u, 732u, 732u)] // Eureka
    [InlineData(0u, 827u, 827u)] // the content is not told
    [InlineData(735u, 920u, 920u)] // Bozja
    [InlineData(0u, 1252u, 1252u)] // the Occult Crescent
    [InlineData(0u, 915u, 0u)] // Gangos
    [InlineData(0u, 1269u, 0u)]
    [InlineData(0u, 939u, 0u)] // the Diadem
    [InlineData(0u, 1055u, 0u)] // the island
    [InlineData(4u, 1036u, 0u)] // a dungeon
    [InlineData(0u, 0u, 0u)]
    public void A_field_operation_is_known_by_its_territory(uint content, uint territory, uint field)
    {
        var here = DutyLoots.Here(content, territory);
        Assert.Equal(field, DutyLoots.FieldOf(here));
        Assert.True(field != 0 || here == content);
    }

    [Fact]
    [Trait("Spec", "R-1951")]
    public void What_is_collected_comes_first_and_once()
    {
        var outfit = Item(5, false, RowStatus.Missing) with { Kind = InfoKind.Outfit };
        var line = Item(10, false, RowStatus.Owned) with { Kind = InfoKind.Sources, Line = new InfoTarget(InfoKind.Sources, 10, CollectibleKind.Emote) };
        var sections = DutyLoots.Field([outfit, line, Item(12, false, RowStatus.Missing), Item(25, false, null)], [new("Raid", [1, 2]), new("ALÉAs", [12, 10, 20, 99]), new("Coffres", [21]), new("Coffres", [20, 21]), new("Vide", [12])], ItemOf, Language.French);
        Assert.Equal(["À collectionner", "Raid", "ALÉAs", "Coffres", "Autre butin"], sections.Select(s => s.Title));
        Assert.Equal([5u, 10u, 12u, 10u], sections[0].Items.Select(i => i.Id)); // the same number, two things
        Assert.Equal([2u, 1u], sections[1].Items.Select(i => i.Id));
        Assert.Equal([20u], sections[2].Items.Select(i => i.Id));
        Assert.Equal([20u, 21u], sections[3].Items.Select(i => i.Id));
        Assert.Equal([25u], sections[4].Items.Select(i => i.Id));
    }

    [Fact]
    [Trait("Spec", "R-1950")]
    [Trait("Category", "Adversarial")]
    public void What_is_not_followed_does_not_open_the_window()
    {
        var sections = DutyLoots.Field([Item(25, false, null)], [new("ALÉAs", [2])], ItemOf, Language.French);
        Assert.False(DutyLoots.Opens(LootWindowMode.Missing, sections));
        Assert.True(DutyLoots.Opens(LootWindowMode.Always, sections));
        Assert.Empty(DutyLoots.Field([], [], ItemOf, Language.French));
    }

    [Property]
    [Trait("Spec", "R-1951")]
    [Trait("Category", "Adversarial")]
    public bool No_item_is_lost(byte[] collected, byte[] given)
    {
        LootItem Of(byte i) => ItemOf((uint)(i % 30) + 1)!;
        var sections = DutyLoots.Field([.. collected.Select(Of)], [new("a", [.. given.Select(i => Of(i).Id)])], ItemOf, Language.English);
        var all = sections.SelectMany(s => s.Items).Select(i => i.Id).ToList();
        return all.Order().SequenceEqual(collected.Concat(given).Select(i => Of(i).Id).Distinct().Order());
    }
}
