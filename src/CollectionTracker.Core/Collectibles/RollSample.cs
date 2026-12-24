namespace CollectionTracker.Core.Collectibles;

/// <summary>Spec F152: the roll that is played from its page. Only what was started here is stopped.</summary>
public sealed class RollSample(Action<ushort> play, Action stop)
{
    /// <summary>0 for none.</summary>
    public uint Playing { get; private set; }

    public void Play(uint roll)
    {
        if (roll is not 0 and <= ushort.MaxValue)
        {
            Playing = roll;
            play((ushort)roll);
        }
    }

    /// <summary>R-1435: the only button of a page.</summary>
    public void Switch(uint roll)
    {
        if (roll != 0 && roll == Playing)
        {
            Stop();
        }
        else
        {
            Play(roll);
        }
    }

    public void Stop()
    {
        if (Playing != 0)
        {
            Playing = 0;
            stop();
        }
    }

    /// <summary>R-1436: another page is shown, 0 for one that is not a roll.</summary>
    public void Show(uint roll)
    {
        if (roll != Playing)
        {
            Stop();
        }
    }
}
