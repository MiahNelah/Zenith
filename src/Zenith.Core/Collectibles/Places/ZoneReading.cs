namespace Zenith.Core.Collectibles;

/// <summary>R-2381: when to read again what depends on the zone of the player. During a loading screen the game knows nothing.</summary>
public sealed class ZoneReading
{
    private uint? read; // null: it was not read in a settled zone

    public void Read(uint zone, bool settled) => read = settled ? zone : null;

    public bool Due(uint zone, bool settled) => settled && read != zone;
}
