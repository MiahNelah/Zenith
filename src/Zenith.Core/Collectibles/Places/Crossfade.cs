namespace Zenith.Core.Collectibles;

/// <summary>
/// Spec R-1647: a picture that turns into another one, with two layers. A third one asked meanwhile waits for the end:
/// only a layer that is not seen changes its picture, so nothing jumps.
/// </summary>
public sealed class Crossfade
{
    private bool rising;

    /// <summary>The picture of the layer below, 0 for none.</summary>
    public uint Under { get; private set; }

    /// <summary>The picture of the layer above, 0 for none.</summary>
    public uint Over { get; private set; }

    /// <summary>0: only the one below is seen; 1: only the one above.</summary>
    public float Mix { get; private set; }

    /// <summary>Whole behind a picture, or the panel would be seen through both.</summary>
    public float UnderAlpha => Under == 0 ? 0f : Over == 0 ? 1f - Mix : Mix >= 1f ? 0f : 1f;

    public float OverAlpha => Over == 0 ? 0f : Mix;

    public void Reset(uint image) => (Under, Over, Mix, rising) = (image, 0, 0f, false);

    /// <param name="length">Of a whole change, in seconds.</param>
    /// <returns>Whether something changed.</returns>
    public bool Step(uint wanted, float seconds, float length)
    {
        if (Mix <= 0f)
        {
            if (wanted == Under)
            {
                return false;
            }

            (Over, rising) = (wanted, true);
        }
        else if (Mix >= 1f)
        {
            if (wanted == Over)
            {
                return false;
            }

            (Under, rising) = (wanted, false);
        }
        else if (wanted == Over || wanted == Under)
        {
            rising = wanted == Over;
        }

        var step = length <= 0f ? 1f : Math.Max(0f, seconds) / length;
        Mix = Math.Clamp(Mix + (rising ? step : -step), 0f, 1f);
        return true;
    }
}
