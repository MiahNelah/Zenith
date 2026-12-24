namespace CollectionTracker.Core.Overview;

/// <summary>R-646: lengths to give to a scroll bar so that its thumb has a minimum size.</summary>
/// <param name="Bar">Bar length to declare.</param>
/// <param name="Content">Content length to declare.</param>
/// <param name="Thumb">Thumb length to draw.</param>
public sealed record ScrollThumb(int Bar, int Content, int Thumb)
{
    public const int Minimum = 32;

    /// <summary>What the scroll bar leaves free for its thumb to travel, as KamiToolKit computes it.</summary>
    public static int Travel(int bar, int content) => Math.Max(bar - (int)((float)bar / content * bar), 0);

    /// <summary>Null when the thumb is already large enough, or the bar too short.</summary>
    public static ScrollThumb? Fit(int bar, int content)
    {
        if (bar < Minimum * 2 || content <= bar || bar - Travel(bar, content) >= Minimum)
        {
            return null;
        }

        // The same range to scroll, on a shorter bar: its travel grows with it, up to what the larger thumb leaves.
        var range = content - bar;
        var shorter = bar - Minimum;
        while (shorter < bar && Travel(shorter, range + shorter) < bar - Minimum)
        {
            shorter++;
        }

        return new ScrollThumb(shorter, range + shorter, Minimum);
    }
}
