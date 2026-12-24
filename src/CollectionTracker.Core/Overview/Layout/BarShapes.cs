using CollectionTracker.Core.Localization;

namespace CollectionTracker.Core.Overview;

/// <summary>R-491; saved by number.</summary>
public enum BarShape : byte
{
    Flat,
    Rounded,
    Beveled,
    Segmented,
    Thin,
}

public readonly record struct BarRect(float X, float Y, float Width, float Height)
{
    public float Area => Width * Height;
}

/// <summary>R-491: the plain rectangles of a bar, background then filling.</summary>
public sealed record BarLayout(IReadOnlyList<BarRect> Track, IReadOnlyList<BarRect> Fill);

/// <summary>R-960: the filtered part, obtained then missing.</summary>
public sealed record BarPart(IReadOnlyList<BarRect> Owned, IReadOnlyList<BarRect> Missing);

/// <summary>Spec F46.</summary>
public static class BarShapes
{
    private const int Segments = 10;
    private const float SegmentGap = 3f;
    private const float ThinHeight = 6f;

    public static Text Label(BarShape shape) => shape switch
    {
        BarShape.Rounded => Text.BarShapeRounded,
        BarShape.Beveled => Text.BarShapeBeveled,
        BarShape.Segmented => Text.BarShapeSegmented,
        BarShape.Thin => Text.BarShapeThin,
        _ => Text.BarShapeFlat,
    };

    /// <summary>R-491, I-490.</summary>
    public static BarLayout Layout(BarShape shape, float width, float height, float progress)
    {
        var (track, full, inner) = Whole(shape, width, height);
        var end = inner.X + (inner.Width * Ratio(progress));
        return new BarLayout(track, [.. full.Select(r => Clip(r, end))]);
    }

    private static float Ratio(float value) => float.IsNaN(value) ? 0f : Math.Clamp(value, 0f, 1f);

    /// <summary>The background, the filling of a full bar, and the box of that filling.</summary>
    private static (IReadOnlyList<BarRect> Track, IReadOnlyList<BarRect> Full, BarRect Inner) Whole(BarShape shape, float width, float height)
    {
        var w = float.IsFinite(width) ? MathF.Max(0f, width) : 0f;
        var h = float.IsFinite(height) ? MathF.Max(0f, height) : 0f;
        if (shape == BarShape.Thin && h > ThinHeight)
        {
            var line = new BarRect(0f, MathF.Floor((h - ThinHeight) / 2f), w, ThinHeight);
            return ([line], [line], line);
        }

        var pad = h >= 8f && w >= 8f && shape != BarShape.Thin ? 2f : 0f; // the background frames the filling
        var inner = new BarRect(pad, pad, w - (2f * pad), h - (2f * pad));
        IReadOnlyList<BarRect> track;
        IReadOnlyList<BarRect> full;
        switch (shape)
        {
            case BarShape.Rounded or BarShape.Beveled:
                track = Slices(new BarRect(0f, 0f, w, h), shape);
                full = Slices(inner, shape);
                break;
            case BarShape.Segmented when w > Segments * (SegmentGap + 5f):
                var size = (w - ((Segments - 1) * SegmentGap)) / Segments;
                track = [.. Enumerable.Range(0, Segments).Select(i => new BarRect(i * (size + SegmentGap), 0f, size, h))];
                full = [.. track.Select(s => new BarRect(s.X + pad, pad, size - (2f * pad), inner.Height))];
                break;
            default:
                track = [new BarRect(0f, 0f, w, h)];
                full = [inner];
                break;
        }

        return (track, full, inner);
    }

    /// <summary>R-960, R-962: <paramref name="owned"/> ends where the progress does, <paramref name="missing"/> starts there; both are shares of the whole bar.</summary>
    public static BarPart Part(BarShape shape, float width, float height, float progress, float owned, float missing)
    {
        const float Least = 2f;
        var (_, full, inner) = Whole(shape, width, height);
        var middle = inner.X + (inner.Width * Ratio(progress));
        float Length(float share) => Ratio(share) is > 0f and var some ? MathF.Max(Least, inner.Width * some) : 0f;
        IReadOnlyList<BarRect> Between(float start, float end) => [.. full.Select(r =>
        {
            var x = Math.Clamp(start, r.X, r.X + r.Width);
            return r with { X = x, Width = Math.Clamp(end - x, 0f, r.X + r.Width - x) };
        })];
        return new BarPart(Between(middle - Length(owned), middle), Between(middle, middle + Length(missing)));
    }

    /// <summary>The part of a rectangle left of <paramref name="end"/>.</summary>
    private static BarRect Clip(BarRect rect, float end) => rect with { Width = Math.Clamp(end - rect.X, 0f, rect.Width) };

    /// <summary>One rectangle per run of pixel rows with the same inset, symmetric from top to bottom.</summary>
    private static List<BarRect> Slices(BarRect box, BarShape shape)
    {
        var rows = (int)MathF.Floor(box.Height);
        if (rows < 4 || box.Width < box.Height)
        {
            return [box];
        }

        var radius = box.Height / 2f;
        float Inset(int row)
        {
            var distance = MathF.Abs(radius - row - 0.5f);
            return MathF.Round(shape == BarShape.Rounded ? radius - MathF.Sqrt(MathF.Max(0f, (radius * radius) - (distance * distance))) : distance / 2f);
        }

        var result = new List<BarRect>();
        for (var start = 0; start < rows;)
        {
            var inset = Inset(start);
            var next = start + 1;
            while (next < rows && Inset(next) == inset)
            {
                next++;
            }

            var bottom = next == rows ? box.Height : next;
            result.Add(new BarRect(box.X + inset, box.Y + start, box.Width - (2f * inset), bottom - start));
            start = next;
        }

        return result;
    }
}
