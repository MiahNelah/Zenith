namespace Zenith.Core.Collectibles;

/// <summary>R-2270: the icon of a quest in the lists.</summary>
public static class QuestIcons
{
    /// <summary>That of the side quests in the journal.</summary>
    public const uint Side = 61411;

    /// <summary>The same in blue, with a plus: the quests that open something.</summary>
    public const uint Unlock = 61419;

    /// <param name="genre">The icon of its journal genre, which the blue quests share with the others.</param>
    /// <param name="eventType">EventIconType row: what the game shows above the head of who gives it.</param>
    public static uint Of(int genre, uint eventType) => genre == Side && eventType is (8 or 10) ? Unlock : (uint)Math.Max(0, genre);
}
