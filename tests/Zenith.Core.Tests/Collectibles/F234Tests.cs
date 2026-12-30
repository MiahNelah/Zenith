using Zenith.Core.Collectibles;

namespace Zenith.Core.Tests.Collectibles;

/// <summary>Spec F234: the logbook can be turned off, everywhere or in the duties.</summary>
public sealed class F234Tests
{
    [Theory]
    [Trait("Spec", "R-2230")]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Turned_off_it_is_nowhere_even_when_asked(bool inDuties, bool duty)
    {
        var presence = new LogbookPresence();
        presence.Ask(true);
        Assert.False(presence.Allowed(false, inDuties, duty));
    }

    [Theory]
    [Trait("Spec", "R-2231")]
    [InlineData(true, true, true)]
    [InlineData(true, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void It_may_be_kept_out_of_the_duties(bool inDuties, bool duty, bool allowed)
        => Assert.Equal(allowed, new LogbookPresence().Allowed(true, inDuties, duty));

    [Fact]
    [Trait("Spec", "R-2231")]
    public void Asked_for_in_a_duty_it_stays_until_the_end()
    {
        var presence = new LogbookPresence();
        presence.Ask(true);
        Assert.True(presence.Allowed(true, false, true));
        Assert.True(presence.Allowed(true, false, true));
        Assert.True(presence.Allowed(true, false, false));
        Assert.False(presence.Allowed(true, false, true)); // another duty
    }

    [Fact]
    [Trait("Spec", "R-2231")]
    [Trait("Category", "Adversarial")]
    public void Asked_for_in_a_zone_it_does_not_follow_into_a_duty()
    {
        var presence = new LogbookPresence();
        presence.Ask(true);
        Assert.True(presence.Allowed(true, false, false));
        Assert.False(presence.Allowed(true, false, true));
        presence.Ask(true);
        presence.Ask(false);
        Assert.False(presence.Allowed(true, false, true));
    }
}
