using System.Numerics;

namespace Zenith.Core.Overview;

/// <summary>Spec R-2220, R-2222: whether a text can be read on its background (WCAG 2 formulas).</summary>
public static class Contrasts
{
    /// <summary>What a small text needs.</summary>
    public const float Readable = 4.5f;

    /// <summary>R-2223: what a state needs: darker, its hue would no longer be seen.</summary>
    public const float Vivid = 3f;

    /// <summary>R-2223: the states on a light window. A dark yellow is brown, as the text around it: orange instead.</summary>
    public static readonly Vector4 Green = new(0f, 0.50f, 0.12f, 1f);
    public static readonly Vector4 Orange = new(0.72f, 0.31f, 0f, 1f);
    public static readonly Vector4 Red = new(0.82f, 0f, 0.13f, 1f);

    private const float Step = 0.95f;

    /// <summary>From 0, black, to 1, white; the opacity does not count.</summary>
    public static float Luminance(Vector4 color)
    {
        static float Linear(float part)
        {
            var c = Math.Clamp(part, 0f, 1f);
            return c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
        }

        return (0.2126f * Linear(color.X)) + (0.7152f * Linear(color.Y)) + (0.0722f * Linear(color.Z));
    }

    /// <summary>From 1, the same, to 21.</summary>
    public static float Between(Vector4 one, Vector4 other)
    {
        var (a, b) = (Luminance(one), Luminance(other));
        return (MathF.Max(a, b) + 0.05f) / (MathF.Min(a, b) + 0.05f);
    }

    /// <summary>A theme whose texts are dark has light windows.</summary>
    public static bool IsLightTheme(Vector4 text) => Luminance(text) < 0.18f;

    /// <summary>The windows of the light themes, measured on a capture for the first, in the game's textures for the others: cream, grey, pink; known by their main text.</summary>
    public static Vector4 LightWindow(Vector4 text)
        => Luminance(text) < 0.01f ? new Vector4(0.71f, 0.71f, 0.74f, 1f)
            : text.Z > text.Y * 1.5f ? new Vector4(1f, 0.70f, 0.90f, 1f)
            : new Vector4(1f, 0.925f, 0.85f, 1f);

    /// <summary>R-2240: the ground of a card: its window, a little lighter; white would dazzle.</summary>
    public static Vector4 Paper(Vector4 text) => Vector4.Lerp(LightWindow(text), Vector4.One, 0.35f);

    /// <summary>The same hue, as dark as needed to be read on a light background; unchanged when it already is.</summary>
    public static Vector4 Darken(Vector4 color, Vector4 background, float least = Readable)
    {
        var shown = color;
        while (Between(shown, background) < least && Luminance(shown) > 0.001f)
        {
            shown = new Vector4(shown.X * Step, shown.Y * Step, shown.Z * Step, shown.W);
        }

        return shown;
    }
}
