using Zenith.Core.Collectibles;

namespace Zenith.Core.Tests.Collectibles;

/// <summary>Spec F237: the unreal trials are kept from a rotation to the next.</summary>
public sealed class F237Tests
{
    private static UnrealTrial Trial(uint instance, string name, int day = 1)
        => new(instance, instance + 1, 3, 4, 100, 5, new Dictionary<string, string> { ["en"] = name, ["fr"] = "Le domaine (irréel)", ["ja"] = "幻" }, new DateOnly(2026, 12, day), "2026.12.01");

    [Fact]
    [Trait("Spec", "R-2260")]
    public void The_former_ones_stay_when_another_comes()
    {
        var first = UnrealTrials.With([], [Trial(13, "Shinryu (Unreal)")]);
        var second = UnrealTrials.With(first, [Trial(14, "Other (Unreal)", 2)]);
        Assert.Equal([13u, 14u], second.Select(t => t.Instance));
        Assert.Same(second, UnrealTrials.With(second, [])); // none for now
    }

    [Fact]
    [Trait("Spec", "R-2260")]
    public void One_already_kept_keeps_the_day_it_was_first_seen()
    {
        var known = UnrealTrials.With([], [Trial(13, "Shinryu (Unreal)")]);
        Assert.Same(known, UnrealTrials.With(known, [Trial(13, "SHINRYU (Unreal)", 9)]));
    }

    [Fact]
    [Trait("Spec", "R-2260")]
    [Trait("Category", "Adversarial")]
    public void An_instance_used_again_is_another_trial_and_a_nameless_one_is_none()
    {
        var known = UnrealTrials.With([], [Trial(13, "A (Unreal)")]);
        Assert.Equal(2, UnrealTrials.With(known, [Trial(13, "B (Unreal)")]).Count);
        Assert.Same(known, UnrealTrials.With(known, [Trial(14, ""), Trial(0, "C (Unreal)")]));
    }

    [Fact]
    [Trait("Spec", "R-2260")]
    public void The_list_comes_back_whole_from_its_file()
    {
        var text = UnrealTrials.Serialize([Trial(13, "A (Unreal)")]);
        Assert.Contains("irréel", text, StringComparison.Ordinal);
        var read = Assert.Single(UnrealTrials.TryRead(text)!);
        Assert.Equal(("A (Unreal)", "幻", new DateOnly(2026, 12, 1)), (read.EnglishName, read.Names["ja"], read.FirstSeen));
    }

    [Fact]
    [Trait("Spec", "R-2261")]
    [Trait("Category", "Adversarial")]
    public void One_completed_says_nothing_of_the_next_one_on_the_same_instance()
    {
        var done = UnrealTrials.TryReadDone(UnrealTrials.SerializeDone([Trial(13, "A (Unreal)").Key]))!;
        Assert.Contains(Trial(13, "a (Unreal)", 5).Key, done);
        Assert.DoesNotContain(Trial(13, "B (Unreal)").Key, done);
        Assert.Null(UnrealTrials.TryReadDone("[13]"));
    }

    [Theory]
    [Trait("Spec", "R-2260")]
    [Trait("Category", "Adversarial")]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[null]")]
    [InlineData("[{}]")]
    [InlineData("{\"a\":1}")]
    public void A_broken_file_is_told_apart_from_an_empty_list(string text)
    {
        Assert.Null(UnrealTrials.TryRead(text));
        Assert.Empty(UnrealTrials.TryRead("[]")!);
    }
}
