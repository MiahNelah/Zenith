using CollectionTracker.Core.Collectibles;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F152")]
public sealed class F152Tests
{
    private readonly List<string> asked = [];

    private RollSample Make() => new(r => asked.Add($"play {r}"), () => asked.Add("stop"));

    [Fact]
    [Trait("Spec", "R-1435")]
    public void A_roll_is_played_then_stopped()
    {
        var sample = Make();
        sample.Show(5);
        Assert.Empty(asked); // not without a click
        sample.Play(5);
        Assert.Equal(5u, sample.Playing);
        sample.Stop();
        Assert.Equal(0u, sample.Playing);
        Assert.Equal(["play 5", "stop"], asked);
    }

    [Fact]
    [Trait("Spec", "R-1436")]
    [Trait("Category", "Adversarial")]
    public void What_was_not_started_here_is_not_stopped()
    {
        var sample = Make();
        sample.Stop();
        sample.Show(7);
        sample.Show(0);
        Assert.Empty(asked);
    }

    [Fact]
    [Trait("Spec", "R-1436")]
    [Trait("Category", "Adversarial")]
    public void Another_page_stops_it_and_the_same_one_does_not()
    {
        var sample = Make();
        sample.Play(5);
        sample.Show(5);
        Assert.Equal(["play 5"], asked);
        sample.Show(6);
        sample.Show(6);
        Assert.Equal(["play 5", "stop"], asked);
    }

    [Theory]
    [Trait("Spec", "R-1435")]
    [Trait("Category", "Adversarial")]
    [InlineData(0u)]
    [InlineData(65536u)]
    [InlineData(uint.MaxValue)]
    public void An_impossible_roll_is_not_played(uint roll)
    {
        var sample = Make();
        sample.Play(roll);
        Assert.Empty(asked);
        Assert.Equal(0u, sample.Playing);
    }

    [Property]
    [Trait("Spec", "R-1436")]
    [Trait("Category", "Adversarial")]
    public bool Closing_leaves_nothing_playing(byte[] steps)
    {
        asked.Clear();
        var sample = Make();
        foreach (var step in steps ?? [])
        {
            if (step % 3 == 0)
            {
                sample.Play(step);
            }
            else if (step % 3 == 1)
            {
                sample.Show(step);
            }
            else
            {
                sample.Stop();
            }
        }

        sample.Stop();
        return sample.Playing == 0 && (asked.Count == 0 || asked[^1] == "stop");
    }

    [Fact]
    [Trait("Spec", "R-1435")]
    public void One_button_plays_then_stops()
    {
        var sample = Make();
        sample.Switch(5);
        Assert.Equal(5u, sample.Playing);
        sample.Switch(5);
        Assert.Equal(0u, sample.Playing);
        sample.Switch(5);
        Assert.Equal(["play 5", "stop", "play 5"], asked);
    }

    [Fact]
    [Trait("Spec", "R-1435")]
    [Trait("Category", "Adversarial")]
    public void The_button_of_another_roll_plays_that_one()
    {
        var sample = Make();
        sample.Switch(5);
        sample.Switch(6);
        Assert.Equal(6u, sample.Playing);
        sample.Switch(0); // no roll: nothing to start, and what plays is not its own
        Assert.Equal((6u, "play 6"), (sample.Playing, asked[^1]));
    }
}
