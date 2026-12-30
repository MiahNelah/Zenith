using System.Buffers.Binary;
using Zenith.Core.Collectibles;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F246")]
public sealed class F246Tests
{
    private static QuestPlace At(float x, float z, float radius = 0) => new(null, "Zone", x, 0, z, 1, 2) { Radius = radius };

    private static SpotZone Zone(uint icon, params QuestPlace[] places) => Assert.Single(SpotMap.Zones(SpotMap.Rows("t", places.Select(p => new MapSpot(p, "a", icon)), Core.Localization.Language.French)));

    [Fact]
    [Trait("Spec", "R-2350")]
    public void A_circle_follows_the_view()
    {
        var area = At(0, 0, 102.4f); // the middle of the map, a twentieth of its side
        var whole = MapView.Whole.Circle(area, 1000)!.Value;
        Assert.Equal((500f, 500f, 50f), (whole.X, whole.Y, MathF.Round(whole.Radius, 3)));
        Assert.Equal(100f, MapView.Whole.ZoomAt(2, 0.5, 0.5).Circle(area, 1000)!.Value.Radius, 2);
        Assert.Null(MapView.Whole.ZoomAt(4, 0, 0).Circle(area, 1000)); // elsewhere
        Assert.Null(MapView.Whole.Circle(At(0, 0), 1000)); // a point
        Assert.Equal(0.1, (area with { SizeFactor = 200 }).RadiusShare, 6);
    }

    [Fact]
    [Trait("Spec", "R-2370")]
    public void A_mark_leads_to_the_page_of_each_of_its_spots_once()
    {
        InfoTarget wolf = new(InfoKind.Monster, 1), sheep = new(InfoKind.Monster, 2);
        MapSpot[] spots =
        [
            new(At(0, 0), "Loup", 1) { Inside = wolf }, new(At(0, 0), "Loup", 1) { Inside = wolf }, new(At(0, 0), "Mouton", 1) { Inside = sheep },
            new(At(0, 0), "Rien", 1), new(At(0, 0), "Quête", 1) { Quest = 9 },
        ];
        var mark = Assert.Single(Assert.Single(SpotMap.Zones(SpotMap.Rows("t", spots, Core.Localization.Language.French))).Spots);
        Assert.Equal([new SpotPage("Loup", wolf, 0), new SpotPage("Mouton", sheep, 0), new SpotPage("Quête", null, 9)], mark.Pages);
        Assert.Empty(Assert.Single(Zone(1, At(0, 0)).Spots).Pages);
    }

    [Fact]
    [Trait("Spec", "R-2360")]
    public void The_marks_get_smaller_as_the_map_is_zoomed_in()
    {
        var sides = Enumerable.Range(0, 10).Select(i => MapView.Whole.ZoomAt(Math.Pow(1.25, i), 0.5, 0.5).MarkSide).ToList();
        Assert.Equal((38f, 20f), (sides[0], sides[^1]));
        Assert.Equal(sides.OrderDescending(), sides);
    }

    [Fact]
    [Trait("Spec", "R-2351")]
    [Trait("Spec", "R-2352")]
    public void What_has_an_extent_has_its_circle()
    {
        Assert.Equal(40f, Assert.Single(SpotMap.Areas(Zone(SpotMap.Fate, At(0, 0, 40)))).Place.Radius);
        Assert.Empty(SpotMap.Areas(Zone(SpotMap.Merchant, At(0, 0), At(10, 0))));
    }

    [Fact]
    [Trait("Spec", "R-2353")]
    public void The_spots_of_a_monster_make_an_area_when_they_are_close()
    {
        var pack = Assert.Single(SpotMap.Areas(Zone(SpotMap.Monster, At(0, 0), At(50, 0), At(100, 0), At(500, 500))));
        Assert.Equal((50f, 0f, 65f), (pack.Place.X, pack.Place.Z, pack.Place.Radius));
        Assert.Empty(SpotMap.Areas(Zone(SpotMap.Monster, At(0, 0), At(300, 0))));
    }

    [Theory]
    [InlineData(40f, 40f, 40f)]
    [InlineData(80f, 40f, 80f)]
    [InlineData(1f, 1f, null)]
    [InlineData(float.NaN, 40f, null)]
    [InlineData(1e9f, 40f, null)]
    [Trait("Spec", "R-2352")]
    public void The_size_of_an_area_is_read_in_the_zone_file(float width, float depth, float? expected)
    {
        var file = new byte[64];
        BinaryPrimitives.WriteUInt32LittleEndian(file, 49);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(4), 77);
        BinaryPrimitives.WriteSingleLittleEndian(file.AsSpan(36), width);
        BinaryPrimitives.WriteSingleLittleEndian(file.AsSpan(44), depth);
        var found = ZoneFiles.FindRadii(file, new HashSet<uint> { 77 });
        Assert.Equal(expected, found.TryGetValue(77, out var radius) ? radius : null);
        Assert.Empty(ZoneFiles.FindRadii(file.AsSpan(0, 40), new HashSet<uint> { 77 })); // cut short
    }
}
