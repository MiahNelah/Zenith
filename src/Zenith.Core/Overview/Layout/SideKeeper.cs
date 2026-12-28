using System.Numerics;

namespace Zenith.Core.Overview;

/// <summary>R-1934: a side of the screen, and the top of the window as a part of its height.</summary>
public readonly record struct ScreenSide(bool Right, float Top)
{
    public static ScreenSide Default => new(false, 0.4f);

    /// <summary>The window against its side, whole on the screen as far as it can be.</summary>
    public Vector2 Place(Vector2 own, Vector2 screen)
    {
        var top = float.IsFinite(Top) ? Math.Clamp(Top, 0f, 1f) : Default.Top; // the file may say anything
        return new Vector2(
            Right ? MathF.Floor(Math.Max(0f, screen.X - own.X)) : 0f,
            MathF.Floor(Math.Max(0f, Math.Min(top * screen.Y, screen.Y - own.Y))));
    }

    /// <summary>The side nearest to where the window is.</summary>
    public static ScreenSide Of(Vector2 position, Vector2 own, Vector2 screen)
        => new(position.X + (own.X / 2f) > screen.X / 2f, screen.Y <= 0f ? Default.Top : Math.Clamp(position.Y / screen.Y, 0f, 1f));
}

/// <summary>R-1934: keeps a window against a side of the screen; let go elsewhere, it joins the nearest one.</summary>
public sealed class SideKeeper(ScreenSide side)
{
    private const long Still = 300; // ms: the position on screen is that of the update before
    private const float Near = 1.5f;

    private Vector2? put; // where it was sent
    private Vector2 last;
    private long since;

    public ScreenSide Side { get; private set; } = side;

    /// <summary>At each opening.</summary>
    public Vector2 Start(Vector2 own, Vector2 screen)
    {
        since = long.MinValue;
        last = Side.Place(own, screen);
        put = last;
        return last;
    }

    /// <summary>At every update.</summary>
    /// <param name="held">The button of the mouse is down.</param>
    /// <param name="now">In milliseconds.</param>
    /// <returns>Where to send it, null to leave it there.</returns>
    public Vector2? Next(Vector2 position, Vector2 own, Vector2 screen, bool held, long now)
    {
        if (held || since == long.MinValue || !Close(position, last))
        {
            (last, since) = (position, now);
            return null;
        }

        if (now - since < Still)
        {
            return null;
        }

        if (put is not { } sent || !Close(position, sent)) // the player moved it
        {
            Side = ScreenSide.Of(position, own, screen);
        }

        var wanted = Side.Place(own, screen);
        put = wanted;
        if (Close(position, wanted))
        {
            return null;
        }

        since = now;
        return wanted;
    }

    private static bool Close(Vector2 one, Vector2 other) => Vector2.Distance(one, other) <= Near;
}
