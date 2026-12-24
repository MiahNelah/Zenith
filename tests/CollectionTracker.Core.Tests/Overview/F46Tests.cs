using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F46")]
public sealed class F46Tests
{
    private static float Area(IEnumerable<BarRect> rects) => rects.Sum(r => r.Area);

    [Property]
    [Trait("Spec", "I-490")]
    public bool Filling_stays_inside_and_grows(byte shape, ushort w, byte h, byte p, byte q)
    {
        var kind = (BarShape)(shape % 5);
        float width = w % 1200, height = h % 40;
        float low = Math.Min(p, q) / 255f, high = Math.Max(p, q) / 255f;
        var a = BarShapes.Layout(kind, width, height, low);
        var b = BarShapes.Layout(kind, width, height, high);
        const float E = 0.01f;
        return a.Fill.Count == b.Fill.Count && a.Track.SequenceEqual(b.Track)
               && b.Fill.Concat(b.Track).All(r => r.X >= -E && r.Y >= -E && r.Width >= 0 && r.Height >= 0 && r.X + r.Width <= width + E && r.Y + r.Height <= height + E)
               && Area(a.Fill) <= Area(b.Fill) + E
               && Area(b.Fill) <= Area(BarShapes.Layout(kind, width, height, 1f).Fill) + E
               && Area(BarShapes.Layout(kind, width, height, 0f).Fill) == 0f;
    }

    [Theory]
    [InlineData(BarShape.Flat)]
    [InlineData(BarShape.Rounded)]
    [InlineData(BarShape.Beveled)]
    [InlineData(BarShape.Segmented)]
    [InlineData(BarShape.Thin)]
    [Trait("Spec", "R-491")]
    public void Half_is_about_half_and_shapes_stay_light(BarShape shape)
    {
        var full = BarShapes.Layout(shape, 600f, 16f, 1f);
        Assert.InRange(Area(BarShapes.Layout(shape, 600f, 16f, 0.5f).Fill) / Area(full.Fill), 0.48f, 0.52f);
        Assert.InRange(full.Fill.Count + full.Track.Count, 2, 24);
    }

    [Fact]
    [Trait("Spec", "R-493")]
    public void Flat_is_the_default_shape() => Assert.Equal(BarShape.Flat, default(BarShape));
}

[Trait("Feature", "F46")]
[Trait("Category", "Adversarial")]
public sealed class F46AdversarialTests
{
    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.NegativeInfinity)]
    [InlineData(-3f)]
    [Trait("Spec", "I-490")]
    public void Invalid_progress_is_empty(float progress) => Assert.All(BarShapes.Layout(BarShape.Rounded, 100f, 16f, progress).Fill, r => Assert.Equal(0f, r.Area));

    [Fact]
    [Trait("Spec", "I-490")]
    public void Too_much_is_full() => Assert.Equal(BarShapes.Layout(BarShape.Flat, 100f, 16f, 1f).Fill, BarShapes.Layout(BarShape.Flat, 100f, 16f, 9f).Fill);

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(-5f, 16f)]
    [InlineData(float.NaN, 16f)]
    [InlineData(1f, 1f)]
    [Trait("Spec", "I-490")]
    public void Degenerate_sizes_never_give_negative_rectangles(float w, float h)
    {
        foreach (var shape in Enum.GetValues<BarShape>())
        {
            var layout = BarShapes.Layout(shape, w, h, 1f);
            Assert.All(layout.Fill.Concat(layout.Track), r => Assert.True(r.Width >= 0 && r.Height >= 0));
        }
    }

    [Fact]
    [Trait("Spec", "R-491")]
    public void Unknown_saved_shape_is_flat() => Assert.Equal(BarShapes.Layout(BarShape.Flat, 100f, 16f, 0.5f).Fill, BarShapes.Layout((BarShape)200, 100f, 16f, 0.5f).Fill);

    [Fact]
    [Trait("Spec", "R-491")]
    public void Rounded_ends_are_narrower_than_the_middle()
    {
        var track = BarShapes.Layout(BarShape.Rounded, 100f, 16f, 1f).Track;
        Assert.True(track[0].Width < track[track.Count / 2].Width);
    }

    [Fact]
    [Trait("Spec", "R-491")]
    public void Segments_do_not_overlap()
    {
        var track = BarShapes.Layout(BarShape.Segmented, 300f, 16f, 1f).Track;
        Assert.All(track.Zip(track.Skip(1)), p => Assert.True(p.First.X + p.First.Width < p.Second.X));
    }
}
