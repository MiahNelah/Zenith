namespace Zenith.Core.Overview;

/// <summary>Spec F204: the measures of the condensed cards, all of one height.</summary>
public static class CardSizes
{
    /// <summary>The least height that holds the title, three bars, a last line, and three lines of icons.</summary>
    public const float Least = 124f;

    public const float Emblem = 36f;
    public const float EmblemTop = 6f;
    public const float TitleTop = 2f;
    public const float TitleHeight = 28f;
    public const uint TitleFont = 28;
    public const uint TitleFontJapanese = 18;
    public const float SubtitleTop = 30f;
    public const float SubtitleHeight = 14f;
    public const float BarsTop = 47f;
    public const float BarStep = 20f;
    public const float BarHeight = 17f;

    /// <summary>The last line, from the bottom.</summary>
    public const float Foot = 21f;

    public const float FootHeight = 18f;

    /// <summary>R-1940: the height for which whole cards fill the room, as many as it can hold. The lists of the toolkit count a gap after the last card too.</summary>
    /// <param name="least">That of a card.</param>
    public static float Fit(float room, float gap, float least = Least)
    {
        var count = Math.Max(1f, MathF.Floor(room / (least + gap)));
        return Math.Max(least, MathF.Floor(room / count) - gap);
    }

    /// <summary>R-2252: the height for which this many cards fill the room, never under the least.</summary>
    public static float Share(float room, float gap, int count, float least) => Math.Max(least, MathF.Floor(room / count) - gap);

    /// <summary>R-1942: how many icons to show, and what the place after them says is left.</summary>
    /// <param name="loot">The items.</param>
    /// <param name="more">What is known to be left besides the most that a card shows.</param>
    public static (int Icons, int Left) Icons(int loot, int more, int most)
    {
        var icons = Math.Min(loot, most);
        if (more <= 0)
        {
            return (icons, 0);
        }

        var shown = Math.Min(icons, most - 1);
        return (shown, more + icons - shown);
    }
}
