using System.Numerics;

namespace Zenith.Core.Notifications;

/// <summary>Spec R-1682: a part of the card at a moment. The colours are those of the game: 1 keeps the picture as it is, 0 adds nothing.</summary>
public readonly record struct CardFrame(Vector2 Position, Vector2 Scale, float Alpha, Vector3 Multiply, Vector3 Add);

/// <summary>One of the moving parts of the card, with its key frames.</summary>
public sealed class CardTrack
{
    private readonly (float Time, Vector2 Value)[] position;
    private readonly (float Time, Vector2 Value)[] scale;
    private readonly (float Time, float Value)[] alpha;
    private readonly (float Time, float Multiply, Vector3 Add)[] tint;

    internal CardTrack((float, Vector2)[] position, (float, Vector2)[] scale, (float, float)[] alpha, (float, float, Vector3)[] tint)
        => (this.position, this.scale, this.alpha, this.tint) = (position, scale, alpha, tint);

    public CardFrame At(float frame)
    {
        var (first, second, share) = Between(tint, t => t.Time, frame);
        return new CardFrame(
            Mix(position, frame),
            Mix(scale, frame),
            Between(alpha, a => a.Time, frame) is var (a, b, part) ? Math.Clamp(float.Lerp(a.Value, b.Value, part) / 255f, 0f, 1f) : 0f,
            new Vector3(float.Lerp(first.Multiply, second.Multiply, share) / 100f),
            Vector3.Lerp(first.Add, second.Add, share) / 255f);
    }

    private static Vector2 Mix((float Time, Vector2 Value)[] keys, float frame)
    {
        var (a, b, share) = Between(keys, k => k.Time, frame);
        return Vector2.Lerp(a.Value, b.Value, share);
    }

    /// <summary>The keys around a moment; the first one before all, the last one after all.</summary>
    private static (T From, T To, float Share) Between<T>(T[] keys, Func<T, float> timeOf, float frame)
    {
        var next = Array.FindIndex(keys, k => timeOf(k) > frame);
        if (next <= 0)
        {
            var only = next == 0 ? keys[0] : keys[^1];
            return (only, only, 0f);
        }

        var (from, to) = (keys[next - 1], keys[next]);
        return (from, to, (frame - timeOf(from)) / (timeOf(to) - timeOf(from)));
    }
}

/// <summary>Spec R-1682: the animation of the game's own notice (ui/uld/TextRelicAtma.uld), as its file describes it.</summary>
public static class CardMotion
{
    /// <summary>R-1684: seconds before the sound of a card.</summary>
    public const double SoundDelay = 0.1;

    public const float FramesPerSecond = 30f;

    private const float First = 109f;
    private const float Last = 221f;

    private static readonly Vector2 Rest = new(52f, 13f);
    private static readonly Vector2 Normal = Vector2.One;
    private static readonly Vector2 Large = new(1.4f, 1.4f);
    private static readonly Vector3 Gold = new(220f, 160f, 96f);
    private static readonly Vector3 White = new(255f, 255f, 255f);

    public static double Seconds => (Last - First) / FramesPerSecond;

    /// <summary>The frame of the file after some time.</summary>
    public static float FrameAt(double seconds) => (float)Math.Clamp(First + (Math.Max(0.0, seconds) * FramesPerSecond), First, Last);

    /// <summary>The beige panel: it comes from below, grows, then goes down as it fades.</summary>
    public static CardTrack Panel { get; } = new(
        [(110f, new Vector2(52f, 300f)), (115f, Rest), (213f, Rest), (221f, new Vector2(52f, 30f))],
        [(110f, new Vector2(1.06f, 1.06f)), (115f, Normal), (117f, Large)],
        [(110f, 0f), (115f, 127f), (117f, 255f), (213f, 255f), (221f, 0f)],
        [(110f, 100f, Vector3.Zero)]);

    /// <summary>A second panel, from above: the golden halo, and the white trace at the end.</summary>
    public static CardTrack Halo { get; } = new(
        [(110f, new Vector2(52f, -300f)), (115f, Rest), (213f, Rest), (221f, new Vector2(52f, -3f))],
        [(110f, new Vector2(1.06f, 1.06f)), (115f, Normal), (117f, Large), (119f, new Vector2(1.5f, 1.5f)), (121f, new Vector2(1.5f, 1.6f)), (138f, Large)],
        [(110f, 0f), (115f, 76f), (119f, 76f), (121f, 51f), (138f, 0f), (212f, 0f), (213f, 255f), (221f, 0f)],
        [(110f, 100f, Vector3.Zero), (115f, 100f, Vector3.Zero), (117f, 30f, White), (119f, 50f, Gold), (138f, 50f, Gold), (139f, 100f, Vector3.Zero), (213f, 100f, Vector3.Zero), (221f, 100f, new Vector3(128f, 128f, 128f))]);

    /// <summary>A third one: the white flash when the two meet.</summary>
    public static CardTrack Flash { get; } = new(
        [(110f, Rest)],
        [(110f, new Vector2(3f, 3f)), (115f, Normal), (117f, Large), (119f, Normal)],
        [(110f, 0f), (115f, 0f), (117f, 255f), (119f, 76f), (121f, 0f)],
        [(110f, 100f, Vector3.Zero), (115f, 100f, Vector3.Zero), (117f, 70f, White), (119f, 50f, Gold), (121f, 100f, Vector3.Zero)]);

    /// <summary>The glow that opens behind the title.</summary>
    public static CardTrack Glow { get; } = new(
        [(116f, new Vector2(0f, 8f))],
        [(116f, new Vector2(0.2f, 1f)), (119f, new Vector2(0.8f, 1f)), (121f, new Vector2(1.6f, 1.8f)), (138f, new Vector2(1.1f, 1.4f))],
        [(116f, 0f), (119f, 127f), (121f, 204f), (138f, 0f)],
        [(116f, 100f, new Vector3(218f, 134f, 44f))]);

    /// <summary>The title, the icon and the name.</summary>
    public static CardTrack Content { get; } = new(
        [(116f, Vector2.Zero)],
        [(116f, Normal)],
        [(116f, 0f), (123f, 255f), (211f, 255f), (219f, 0f)],
        [(116f, 100f, Vector3.Zero)]);
}
