using System.Globalization;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F95")]
public sealed class F95Tests
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    private static CollectibleView View(int total, Func<uint, bool>? owned, Func<uint, bool>? tracked = null)
        => CollectibleViewBuilder.Build(
            [.. Enumerable.Range(1, total).Select(i => new Collectible(CollectibleKind.Mount, (uint)i, $"N{i}", 1, i, 0, [(uint)i]))],
            owned, new SourceMetadata(new Dictionary<uint, IReadOnlyList<SetSource>>()), isTracked: tracked);

    private static FilterShare Share(CollectibleView view, uint[] listed, Func<uint, bool>? counted = null) => DisplayRows.Share(view, counted, listed.ToHashSet(), Culture);

    private static float Area(IEnumerable<BarRect> rects) => rects.Sum(r => r.Area);

    [Fact]
    [Trait("Spec", "R-960")]
    public void The_share_is_on_the_scale_of_the_total()
        => Assert.Equal(new FilterShare(0.2f, 0.1f, "2 / 3"), Share(View(10, id => id <= 5), [4, 5, 6]));

    [Fact]
    [Trait("Spec", "R-962")]
    [Trait("Category", "Adversarial")]
    public void What_the_total_does_not_count_is_listed_but_not_drawn()
    {
        Assert.Equal(new FilterShare(0.25f, 0f, "1 / 1"), Share(View(5, id => id <= 2, id => id != 5), [1, 5]));
        Assert.Equal(new FilterShare(0f, 0.5f, "0 / 1"), Share(View(5, id => id <= 2), [1, 5], id => id >= 4));
    }

    [Fact]
    [Trait("Spec", "R-962")]
    [Trait("Category", "Adversarial")]
    public void Without_character_nothing_is_obtained() => Assert.Equal(new FilterShare(0f, 0.5f, "? / 2"), Share(View(4, null), [1, 2]));

    [Fact]
    [Trait("Spec", "R-962")]
    [Trait("Category", "Adversarial")]
    public void Nothing_listed_or_an_empty_tab()
    {
        Assert.Equal(new FilterShare(0f, 0f, "0 / 0"), Share(View(4, _ => true), []));
        Assert.Equal(new FilterShare(0f, 0f, "0 / 0"), Share(View(0, _ => true), [7])); // a line of nowhere
    }

    [Property]
    [Trait("Spec", "R-962")]
    [Trait("Category", "Adversarial")]
    public bool The_share_fits_on_both_sides_of_the_progress(byte total, byte owned, uint[] listed)
    {
        var view = View(total, id => id <= owned);
        var share = Share(view, listed);
        var ratio = DisplayRows.Progress(view.Owned, view.Total, true, Culture).Ratio;
        return share.Owned >= 0f && share.Missing >= 0f && share.Owned <= ratio + 1e-5f && share.Missing <= 1f - ratio + 1e-5f;
    }

    [Fact]
    [Trait("Spec", "R-960")]
    public void Outfits_have_a_share_too()
    {
        var view = OutfitData.View(
            OutfitData.Set(1, "A", false, OutfitData.Piece(10, PieceState.Missing, PieceCounting.ExcludedGender)), // not counted
            OutfitData.Set(3, "B", false, OutfitData.Piece(30, PieceState.Missing)),
            OutfitData.Set(4, "C", false, OutfitData.Piece(40, PieceState.InDresser)));
        Assert.Equal(new FilterShare(0.5f, 0f, "1 / 1"), OutfitRows.Share(view, true, new HashSet<uint> { 1, 4 }, Culture));
        Assert.Equal(new FilterShare(0f, 1f, "? / 2"), OutfitRows.Share(view, false, new HashSet<uint> { 3, 4 }, Culture));
    }

    [Fact]
    [Trait("Spec", "R-960")]
    public void The_part_is_on_both_sides_of_the_progress()
    {
        var part = BarShapes.Part(BarShape.Flat, 104f, 16f, 0.5f, 0.2f, 0.1f); // 100 wide inside
        Assert.Equal([new BarRect(32f, 2f, 20f, 12f)], part.Owned);
        Assert.Equal([new BarRect(52f, 2f, 10f, 12f)], part.Missing);
    }

    [Theory]
    [Trait("Spec", "R-962")]
    [Trait("Category", "Adversarial")]
    [InlineData(BarShape.Flat)]
    [InlineData(BarShape.Thin)]
    [InlineData(BarShape.Rounded)]
    public void A_tiny_part_is_still_seen(BarShape shape)
    {
        var part = BarShapes.Part(shape, 1000f, 16f, 0.5f, 0.0001f, 0.0001f);
        Assert.Equal((2f, 2f), (part.Owned.Max(r => r.Width), part.Missing.Max(r => r.Width)));
        var none = BarShapes.Part(shape, 1000f, 16f, 0.5f, 0f, 0f);
        Assert.Equal(0f, Area(none.Owned) + Area(none.Missing));
    }

    [Property]
    [Trait("Spec", "R-962")]
    [Trait("Category", "Adversarial")]
    public bool The_part_stays_in_the_bar(byte shape, ushort w, byte h, byte progress, byte owned, byte missing)
    {
        var kind = (BarShape)(shape % 5);
        float width = w % 1200, height = h % 40;
        var ratio = progress / 255f;
        var part = BarShapes.Part(kind, width, height, ratio, owned / 200f, missing / 200f); // sometimes too much
        var fill = BarShapes.Layout(kind, width, height, ratio).Fill;
        var full = BarShapes.Layout(kind, width, height, 1f).Fill;
        const float E = 0.01f;
        return part.Owned.Count == full.Count && part.Missing.Count == full.Count
               && part.Owned.Concat(part.Missing).All(r => r.Width >= 0f && r.X >= -E && r.X + r.Width <= width + E)
               && Area(part.Owned) <= Area(fill) + E && Area(part.Missing) <= Area(full) - Area(fill) + (E * 40f);
    }

    [Theory]
    [Trait("Spec", "R-962")]
    [Trait("Category", "Adversarial")]
    [InlineData(float.NaN)]
    [InlineData(-1f)]
    public void An_invalid_part_is_empty(float value)
    {
        var part = BarShapes.Part(BarShape.Flat, 100f, 16f, 0.5f, value, value);
        Assert.Equal(0f, Area(part.Owned) + Area(part.Missing));
        Assert.Single(part.Owned);
    }
}
