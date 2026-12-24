using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F99")]
public sealed class F99Tests
{
    private static bool Open(int min, int max, int hour, int minute)
        => Vistas.IsOpen(Vistas.Build([new VistaRow(1, "A", 0, "Lieu", "Région", null, min, max, 0)], Language.French).Sources.For(1), (hour * 60) + minute);

    [Theory]
    [Trait("Spec", "R-1000")]
    [InlineData(8, 0, true)]
    [InlineData(11, 59, true)]
    [InlineData(12, 0, false)]
    [InlineData(7, 59, false)]
    public void Green_within_the_hours_both_ends_included(int hour, int minute, bool expected) => Assert.Equal(expected, Open(800, 1159, hour, minute));

    [Theory]
    [Trait("Spec", "R-1000")]
    [Trait("Category", "Adversarial")]
    [InlineData(18, 0, true)]
    [InlineData(23, 59, true)]
    [InlineData(0, 0, true)]
    [InlineData(4, 59, true)]
    [InlineData(5, 0, false)]
    [InlineData(17, 59, false)]
    public void Hours_may_pass_midnight(int hour, int minute, bool expected) => Assert.Equal(expected, Open(1800, 459, hour, minute));

    [Theory]
    [Trait("Spec", "R-1000")]
    [Trait("Category", "Adversarial")]
    [InlineData(0, 0)]
    [InlineData(2500, 100)]
    [InlineData(800, 1175)]
    public void Without_hours_nothing_is_green(int min, int max) => Assert.False(Open(min, max, 8, 30));

    [Theory]
    [Trait("Spec", "R-1001")]
    [InlineData(0, 0)]
    [InlineData(175, 60)]
    [InlineData(4199, 1439)]
    [InlineData(4200, 0)]
    [InlineData(1_440_000_000, 205)]
    public void An_eorzean_day_lasts_seventy_minutes(long seconds, int minute) => Assert.Equal(minute, EorzeaClock.Minute(DateTimeOffset.FromUnixTimeSeconds(seconds)));

    [Property]
    [Trait("Spec", "R-1001")]
    [Trait("Category", "Adversarial")]
    public bool Always_a_minute_of_the_day_that_comes_back(int seconds)
    {
        var at = DateTimeOffset.FromUnixTimeSeconds(seconds); // before 1970 too
        return EorzeaClock.Minute(at) is >= 0 and < 1440 and var minute && EorzeaClock.Minute(at.AddMinutes(70)) == minute;
    }
}
