using Zenith.Core.Collectibles;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F216")]
public sealed class F216Tests
{
    [Theory]
    [Trait("Spec", "R-2060")]
    [InlineData(0, 12, "0 / 12", 0f, null)]
    [InlineData(3, 12, "3 / 12", 0.25f, null)]
    [InlineData(12, 12, "12 / 12", 1f, true)]
    public void The_bar_says_the_same_as_the_count(int owned, int total, string value, float share, bool? met)
    {
        var row = QuestInfo.Held("Contents", owned, total);
        Assert.Equal((value, share, met), (row.Value, row.Share, row.Met));
    }

    [Fact]
    [Trait("Spec", "R-2060")]
    [Trait("Category", "Adversarial")]
    public void Nothing_to_hold_has_no_bar_and_too_much_does_not_overflow()
    {
        Assert.Null(QuestInfo.Held("Contents", 0, 0).Share);
        Assert.Equal(1f, QuestInfo.Held("Contents", 5, 4).Share);
        Assert.Null(new QuestInfoRow("Label", "3 / 12").Share);
    }
}
