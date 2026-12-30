namespace Zenith.Core.Collectibles;

/// <summary>Spec R-1251: the part of a map on screen. <see cref="X"/>, <see cref="Y"/>: its corner, in shares of the whole map; <see cref="Zoom"/>: 1 for all of it.</summary>
public sealed record MapView
{
    public const double MostZoom = 6;

    public static MapView Whole { get; } = new();

    public double X { get; private init; }

    public double Y { get; private init; }

    public double Zoom { get; private init; } = 1;

    /// <summary>What is under this point, in shares of the view, stays there.</summary>
    public MapView ZoomAt(double factor, double x, double y)
    {
        if (!double.IsFinite(factor) || factor <= 0 || !double.IsFinite(x) || !double.IsFinite(y))
        {
            return this;
        }

        var zoom = Math.Clamp(Zoom * factor, 1, MostZoom);
        return At(X + (Math.Clamp(x, 0, 1) * ((1 / Zoom) - (1 / zoom))), Y + (Math.Clamp(y, 0, 1) * ((1 / Zoom) - (1 / zoom))), zoom);
    }

    /// <summary>The map follows the mouse, whose move is in shares of the view.</summary>
    public MapView Pan(double x, double y) => double.IsFinite(x) && double.IsFinite(y) ? At(X - (x / Zoom), Y - (y / Zoom), Zoom) : this;

    private static MapView At(double x, double y, double zoom) => new() { X = Math.Clamp(x, 0, 1 - (1 / zoom)), Y = Math.Clamp(y, 0, 1 - (1 / zoom)), Zoom = zoom };

    /// <summary>Where a mark goes on a view of this side, its middle on the spot, never out of it; null when the spot is not in view.</summary>
    public (float X, float Y)? Mark(QuestPlace spot, float side, float mark)
    {
        ArgumentNullException.ThrowIfNull(spot);
        var (x, y) = Share(spot);
        if (x is < 0 or > 1 || y is < 0 or > 1)
        {
            return null;
        }

        float On(double share) => (float)Math.Clamp((share * side) - (mark / 2f), 0d, Math.Max(0f, side - mark));
        return (On(x), On(y));
    }

    /// <summary>R-2360: the side of a mark: large on the whole map, smaller as it is zoomed in, by as much at each notch of the wheel.</summary>
    public float MarkSide
    {
        get
        {
            const double Large = 38, Small = 20;
            return (float)Math.Round(Large - ((Large - Small) * Math.Log(Zoom) / Math.Log(MostZoom)));
        }
    }

    /// <summary>R-2350: the middle and the radius of an area on a view of this side; null when none of it is in view. It may go out of the view.</summary>
    public (float X, float Y, float Radius)? Circle(QuestPlace area, float side)
    {
        ArgumentNullException.ThrowIfNull(area);
        var (x, y) = Share(area);
        var radius = area.RadiusShare * Zoom;
        return radius <= 0 || x + radius <= 0 || x - radius >= 1 || y + radius <= 0 || y - radius >= 1 ? null : ((float)(x * side), (float)(y * side), (float)(radius * side));
    }

    public bool Shows(QuestPlace spot)
    {
        ArgumentNullException.ThrowIfNull(spot);
        return Share(spot) is { X: >= 0 and <= 1, Y: >= 0 and <= 1 };
    }

    private (double X, double Y) Share(QuestPlace spot) => ((Math.Clamp(spot.Share.X, 0, 1) - X) * Zoom, (Math.Clamp(spot.Share.Y, 0, 1) - Y) * Zoom);
}
