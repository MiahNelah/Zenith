using System.Numerics;

namespace Zenith.Core.Overview;

/// <summary>Spec R-335: where the filters window opens, next to the main window.</summary>
public static class WindowDock
{
    /// <summary>R-1312: next to the two windows together, so over neither while the screen has room.</summary>
    public static Vector2 Beyond(Vector2 mainPosition, Vector2 mainSize, Vector2 sidePosition, Vector2 sideSize, Vector2 ownSize, Vector2 screen)
    {
        var start = Vector2.Min(mainPosition, sidePosition);
        var end = Vector2.Max(mainPosition + mainSize, sidePosition + sideSize);
        return Place(start with { Y = mainPosition.Y }, end - start, ownSize, screen);
    }

    /// <summary>R-1692: a sheet alone, without the main window.</summary>
    public static Vector2 Centre(Vector2 ownSize, Vector2 screen) => Vector2.Max(Vector2.Zero, (screen - ownSize) / 2f);

    /// <summary>R-2471: its title under the mouse, so that nothing is chosen nor told before the mouse moves; always on the screen.</summary>
    public static Vector2 Under(Vector2 mouse, Vector2 ownSize, Vector2 screen) => Vector2.Max(Vector2.Zero, Vector2.Min(mouse - new Vector2(40f, 20f), screen - ownSize));

    /// <summary>Right of the main window if it fits on screen, else left, else against the right edge; always clamped to the screen.</summary>
    public static Vector2 Place(Vector2 mainPosition, Vector2 mainSize, Vector2 ownSize, Vector2 screen)
    {
        var right = mainPosition.X + mainSize.X;
        var left = mainPosition.X - ownSize.X;
        var x = right + ownSize.X <= screen.X ? right
            : left >= 0 ? left
            : screen.X - ownSize.X;
        return new Vector2(
            Math.Max(0f, Math.Min(x, screen.X - ownSize.X)),
            Math.Max(0f, Math.Min(mainPosition.Y, screen.Y - ownSize.Y)));
    }
}
