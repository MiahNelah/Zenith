using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Overview;

[Trait("Feature", "F201")]
[Trait("Spec", "R-1910")]
public sealed class F201Tests
{
    [Fact]
    public void Each_step_once_after_the_pause()
    {
        var warm = new WarmUp(2, 100);
        Assert.Null(warm.Next(7, 1000));
        Assert.Null(warm.Next(7, 1099));
        Assert.Equal([0, 1, null, null], new[] { 1100L, 1101, 1102, 9999 }.Select(t => warm.Next(7, t)));
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void Again_for_another_character_and_never_without_one()
    {
        var warm = new WarmUp(2, 0);
        Assert.Null(warm.Next(0, 5));
        Assert.Equal(0, warm.Next(7, 5));
        Assert.Null(warm.Next(0, 6)); // in the middle of it
        Assert.Equal(0, warm.Next(7, 7));
        Assert.Equal(0, warm.Next(8, 8));
        Assert.Equal(1, warm.Next(8, 9));
        Assert.Null(new WarmUp(0, 0).Next(7, 5));
    }
}
