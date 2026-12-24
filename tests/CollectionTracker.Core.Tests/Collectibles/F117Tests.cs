using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F117")]
public sealed class F117Tests
{
    private static QuestPlace Spot(uint map, float x, float z, int size = 100, int offset = 0) => new(null, $"Zone {map}", x, 0, z, map + 100, map, size, offset, offset);

    [Fact]
    [Trait("Spec", "R-1190")]
    public void The_spots_by_zone()
    {
        var rows = TreasureMaps.Rows("Carte", [Spot(1, 0, 0), Spot(2, 10, 10), Spot(1, 100, 100), Spot(1, 0, 0)], Language.French);
        Assert.Equal(["Carte", "Zone 1", "", "", "Zone 2", ""], rows.Select(r => r.Label));
        Assert.Equal("X : 21,5   Y : 21,5", rows[2].Value);
        Assert.Equal([(1u, 2), (2u, 1)], TreasureMaps.Zones(rows).Select(z => (z.Map, z.Spots.Count)));
    }

    [Fact]
    [Trait("Spec", "R-1191")]
    [Trait("Category", "Adversarial")]
    public void A_zone_whose_place_is_hidden_is_not_there()
    {
        var rows = TreasureMaps.Rows("Carte", [Spot(1, 0, 0), Spot(2, 10, 10)], Language.English).Select(r => r.Place?.Map == 1 ? r with { Place = null } : r);
        Assert.Equal([2u], TreasureMaps.Zones(rows).Select(z => z.Map));
        Assert.Empty(TreasureMaps.Zones([]));
    }

    [Fact]
    [Trait("Spec", "R-1190")]
    [Trait("Category", "Adversarial")]
    public void Without_a_map_there_is_no_spot() => Assert.False(InfoPages.Useful(TreasureMaps.Rows("Carte", [Spot(0, 5, 5)], Language.French)));

    [Theory]
    [Trait("Spec", "R-1191")]
    [Trait("Category", "Adversarial")]
    [InlineData("f1f1/00", "ui/map/f1f1/00/f1f100_m.tex")]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("f1f1", null)]
    [InlineData("/00", null)]
    [InlineData("../00", null)]
    [InlineData("a/b/c", null)]
    public void The_image_of_a_map(string? id, string? path) => Assert.Equal(path, TreasureMaps.Image(id));

    [Fact]
    [Trait("Spec", "R-1191")]
    public void The_middle_of_the_world_is_the_middle_of_the_image()
    {
        Assert.Equal((186f, 186f), TreasureMaps.Mark(Spot(1, 0, 0), 400f, 28f));
        var (x, _) = TreasureMaps.Mark(Spot(1, 512, 0), 400f, 28f);
        Assert.Equal(286f, x);
    }

    [Property]
    [Trait("Spec", "R-1191")]
    [Trait("Category", "Adversarial")]
    public bool A_mark_never_leaves_the_image(short x, short z, byte size, short offset, byte side)
    {
        var (a, b) = TreasureMaps.Mark(Spot(1, x, z, size, offset), side, 28f);
        var most = Math.Max(0f, side - 28f);
        return a >= 0 && b >= 0 && a <= most && b <= most;
    }

    [Property]
    [Trait("Spec", "R-1191")]
    public bool The_share_and_the_coordinates_agree(short x, byte size)
    {
        var place = Spot(1, x / 32f, 0, 50 + size);
        var scale = (50 + size) / 100.0;
        return Math.Abs(Math.Floor(((41.0 / scale * place.Share.X) + 1.0) * 10.0) / 10.0 - place.Coordinates.X) < 0.11;
    }

    [Fact]
    [Trait("Spec", "R-1190")]
    [Trait("Category", "Adversarial")]
    public void Only_what_has_known_spots_has_the_button()
    {
        Assert.Equal([InfoPage.Sources, InfoPage.Spots, InfoPage.Uses, InfoPage.Desynthesis, InfoPage.Reduction], InfoPages.Of(InfoKind.Item, 0, true));
        Assert.DoesNotContain(InfoPage.Spots, InfoPages.Of(InfoKind.Item));
        Assert.Equal([InfoPage.Sources, InfoPage.Rewards, InfoPage.Spots], InfoPages.Of(InfoKind.Item, 0, true, true)); // R-1242, R-1270
        Assert.Equal([InfoPage.Sources, InfoPage.Rewards], InfoPages.Of(InfoKind.Item, 0, false, true));
        Assert.Equal(InfoKind.Hunt, InfoPages.Shown(new InfoTarget(InfoKind.Item, 5), InfoPage.Rewards).Kind);
        Assert.Equal(InfoPage.Spots, InfoPages.Of(InfoKind.Fish, 0, true)[0]); // R-1231
        Assert.DoesNotContain(InfoPage.Spots, InfoPages.Of(InfoKind.Fish));
        Assert.Equal(InfoKind.Spots, InfoPages.Shown(new InfoTarget(InfoKind.Item, 5), InfoPage.Spots).Kind);
    }
}
