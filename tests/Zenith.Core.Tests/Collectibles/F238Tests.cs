using Zenith.Core.Collectibles;

namespace Zenith.Core.Tests.Collectibles;

/// <summary>Spec F238: the blue quests have a blue icon.</summary>
public sealed class F238Tests
{
    [Theory]
    [Trait("Spec", "R-2270")]
    [InlineData(61411, 8, 61419)]
    [InlineData(61411, 10, 61419)]
    [InlineData(61411, 1, 61411)] // a side quest
    [InlineData(61412, 3, 61412)] // the main scenario
    [InlineData(62416, 8, 62416)] // a quest of a job keeps the icon of the job
    [InlineData(0, 8, 0)]
    [InlineData(-1, 1, 0)]
    public void Only_a_blue_quest_under_the_icon_of_the_side_quests_changes(int genre, int type, int icon)
        => Assert.Equal((uint)icon, QuestIcons.Of(genre, (uint)type));
}
