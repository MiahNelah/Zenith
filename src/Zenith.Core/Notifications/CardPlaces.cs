using System.Numerics;

namespace Zenith.Core.Notifications;

/// <summary>R-1685: where the card is shown.</summary>
public enum CardPlace : byte
{
    /// <summary>As the atmas.</summary>
    Atma,

    /// <summary>Where the player put the notices of the game.</summary>
    Notices,
}

/// <summary>Spec R-1682, R-1685.</summary>
public static class CardPlaces
{
    /// <summary>The upper left corner of the card, whole on the screen as far as it can be.</summary>
    /// <param name="notices">Where the notices of the game are, null when that is not known.</param>
    public static Vector2 At(CardPlace place, Vector2 card, Vector2 screen, (Vector2 Position, Vector2 Size)? notices)
    {
        var centre = place == CardPlace.Notices && notices is { } known ? known.Position + (known.Size / 2f) : new Vector2(screen.X / 2f, screen.Y * 0.7f);
        return Vector2.Max(Vector2.Zero, Vector2.Min(centre - (card / 2f), screen - card));
    }
}
