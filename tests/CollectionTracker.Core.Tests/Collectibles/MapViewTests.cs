using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F123")]
public sealed class MapViewTests
{
    private static QuestPlace At(float x, float z) => new(null, "Zone", x, 0, z, 101, 1);

    private static MapView After((byte Kind, byte A, byte B)[] moves)
        => moves.Aggregate(MapView.Whole, (v, m) => m.Kind % 2 == 0 ? v.ZoomAt(m.Kind % 4 == 0 ? 1.25 : 0.8, m.A / 255.0, m.B / 255.0) : v.Pan((m.A - 128) / 100.0, (m.B - 128) / 100.0));

    [Property]
    [Trait("Spec", "R-1251")]
    [Trait("Category", "Adversarial")]
    public bool The_view_never_leaves_the_map((byte, byte, byte)[] moves)
    {
        var view = After(moves);
        return view.Zoom is >= 1 and <= MapView.MostZoom && view.X >= 0 && view.Y >= 0 && view.X + (1 / view.Zoom) <= 1 + 1e-9 && view.Y + (1 / view.Zoom) <= 1 + 1e-9;
    }

    [Property]
    [Trait("Spec", "R-1251")]
    [Trait("Category", "Adversarial")]
    public bool What_is_under_the_mouse_stays_there((byte, byte, byte)[] moves, byte x, byte y)
    {
        var before = After(moves);
        var after = before.ZoomAt(1.25, x / 255.0, y / 255.0);
        return Math.Abs(before.X + (x / 255.0 / before.Zoom) - after.X - (x / 255.0 / after.Zoom)) < 1e-9
               && Math.Abs(before.Y + (y / 255.0 / before.Zoom) - after.Y - (y / 255.0 / after.Zoom)) < 1e-9;
    }

    [Property]
    [Trait("Spec", "R-1251")]
    [Trait("Category", "Adversarial")]
    public bool A_mark_in_view_stays_in_the_view((byte, byte, byte)[] moves, short x, short z)
        => After(moves).Mark(At(x / 20f, z / 20f), 400f, 28f) is not { } at || (at.X is >= 0 and <= 372 && at.Y is >= 0 and <= 372);

    [Theory]
    [Trait("Spec", "R-1251")]
    [Trait("Category", "Adversarial")]
    [InlineData(double.NaN, 0.5)]
    [InlineData(double.PositiveInfinity, 0.5)]
    [InlineData(0, 0.5)]
    [InlineData(-2, 0.5)]
    [InlineData(2, double.NaN)]
    public void A_senseless_move_does_nothing(double factor, double at) => Assert.Equal(MapView.Whole, MapView.Whole.ZoomAt(factor, at, at));

    [Fact]
    [Trait("Spec", "R-1251")]
    [Trait("Category", "Adversarial")]
    public void The_whole_map_does_not_move()
    {
        Assert.Equal(MapView.Whole, MapView.Whole.Pan(0.4, -0.4));
        Assert.Equal(MapView.Whole, MapView.Whole.ZoomAt(0.5, 0.2, 0.2));
    }

    [Fact]
    [Trait("Spec", "R-1251")]
    public void A_spot_out_of_the_view_has_no_mark()
    {
        var corner = MapView.Whole.ZoomAt(4, 0, 0);
        Assert.Null(corner.Mark(At(900, 900), 400f, 28f));
        Assert.NotNull(corner.Mark(At(-900, -900), 400f, 28f));
    }

    [Fact]
    [Trait("Spec", "R-1252")]
    [Trait("Category", "Adversarial")]
    public void Marks_come_apart_from_closer()
    {
        var zone = SpotMap.Zones(SpotMap.Rows("t", Enumerable.Range(0, 400).Select(i => new MapSpot(At(-1000 + (i % 20 * 100), -1000 + (i / 20 * 100)), $"n{i}", 1)), Language.English)).Single();
        Assert.True(zone.Spots.Count <= SpotMap.Most);
        Assert.Equal(400, zone.All.Count);
        var seen = SpotMap.Seen(zone, MapView.Whole.ZoomAt(MapView.MostZoom, 0.5, 0.5));
        Assert.NotEmpty(seen);
        Assert.All(seen, m => Assert.Single(m.Names));
        Assert.Same(zone.Spots, SpotMap.Seen(zone, MapView.Whole));
    }
}
