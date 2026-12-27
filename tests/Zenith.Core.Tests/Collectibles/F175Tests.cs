using FsCheck.Xunit;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F175")]
public sealed class F175Tests
{
    private static readonly SupportJob[] Jobs = [new(0, "Freelance", 24), new(1, "Paladin", 6), new(2, "Berserker", 3)];

    private static SideLevelsSeen Seen(SideLevel level, int value, params (uint, int)[] jobs)
        => SideLevelsSeen.Empty.With([KeyValuePair.Create(level, value)], jobs.Select(j => KeyValuePair.Create(j.Item1, j.Item2)));

    [Theory]
    [Trait("Spec", "R-1650")]
    [InlineData(732u, SideLevel.Elemental)]
    [InlineData(827u, SideLevel.Elemental)]
    [InlineData(975u, SideLevel.Resistance)]
    [InlineData(1055u, SideLevel.Sanctuary)]
    [InlineData(1346u, SideLevel.Knowledge)]
    [InlineData(886u, null)]
    [InlineData(1237u, null)]
    [InlineData(0u, null)]
    public void Each_zone_tells_its_own_level(uint territory, SideLevel? level) => Assert.Equal(level, SideLevels.In(territory));

    [Property]
    [Trait("Spec", "I-1650")]
    [Trait("Category", "Adversarial")]
    public bool An_empty_reading_erases_nothing(byte known, int read)
    {
        var before = Seen(SideLevel.Elemental, 1 + (known % 60), (1, 3));
        var after = before.With([KeyValuePair.Create(SideLevel.Elemental, read > 0 && read <= 100 ? -read : read)], [KeyValuePair.Create(1u, 0)]);
        return ReferenceEquals(before, after);
    }

    [Fact]
    [Trait("Spec", "R-1650")]
    [Trait("Category", "Adversarial")]
    public void A_level_may_go_down()
        => Assert.Equal(41, Seen(SideLevel.Elemental, 42).With([KeyValuePair.Create(SideLevel.Elemental, 41)], []).Levels[SideLevel.Elemental]);

    [Fact]
    [Trait("Spec", "R-1650")]
    [Trait("Category", "Adversarial")]
    public void The_same_reading_changes_nothing()
    {
        var seen = Seen(SideLevel.Knowledge, 12, (0, 4), (1, 6));
        Assert.Same(seen, seen.With([KeyValuePair.Create(SideLevel.Knowledge, 12)], [KeyValuePair.Create(0u, 4), KeyValuePair.Create(2u, 0)]));
    }

    [Fact]
    [Trait("Spec", "R-1650")]
    public void What_is_saved_is_read_again()
    {
        var read = SideLevelsSeen.TryRead(Seen(SideLevel.Knowledge, 12, (0, 4), (1, 6)).Serialize())!;
        Assert.Equal(12, read.Levels[SideLevel.Knowledge]);
        Assert.Equal([(0u, 4), (1u, 6)], read.Jobs.OrderBy(j => j.Key).Select(j => (j.Key, j.Value)));
    }

    [Theory]
    [Trait("Spec", "R-1650")]
    [Trait("Category", "Adversarial")]
    [InlineData("", false)]
    [InlineData("null", false)]
    [InlineData("[1]", false)]
    [InlineData("{", false)]
    [InlineData("{}", true)]
    [InlineData("{\"Levels\":{\"Later\":5,\"3\":9,\"Elemental\":-4}}", true)]
    public void A_damaged_file_gives_no_level(string json, bool readable)
    {
        var read = SideLevelsSeen.TryRead(json);
        Assert.Equal(readable, read is not null);
        Assert.Empty(read?.Levels ?? new Dictionary<SideLevel, int>());
    }

    [Fact]
    [Trait("Spec", "R-1651")]
    public void A_card_shows_the_last_level_seen()
    {
        var rank = Assert.Single(SideLevels.Of(SideContent.Eureka, Seen(SideLevel.Elemental, 60), Jobs, Language.French));
        Assert.Equal("Niveau élémentaire  60 / 60", rank.Shown);
        Assert.True(rank.Done);
    }

    [Fact]
    [Trait("Spec", "R-1651")]
    [Trait("Category", "Adversarial")]
    public void What_was_never_seen_has_no_line()
    {
        Assert.All(Enum.GetValues<SideContent>(), c => Assert.Empty(SideLevels.Of(c, SideLevelsSeen.Empty, Jobs, Language.French)));
        Assert.Empty(SideLevels.Of(SideContent.Eureka, Seen(SideLevel.Knowledge, 5, (0, 7)), Jobs, Language.French)); // of another content
        Assert.Equal("Jobs de soutien  1 / 3", Assert.Single(SideLevels.Of(SideContent.Occult, Seen(SideLevel.Elemental, 5, (0, 7)), Jobs, Language.French)).Shown);
    }

    [Fact]
    [Trait("Spec", "R-1651")]
    [Trait("Category", "Adversarial")]
    public void A_level_without_known_maximum_is_never_done()
    {
        var rank = SideLevels.Of(SideContent.Occult, Seen(SideLevel.Knowledge, 40), Jobs, Language.French)[0];
        Assert.Equal("Niveau de savoir  40", rank.Shown);
        Assert.False(rank.Done);
    }

    [Fact]
    [Trait("Spec", "R-1651")]
    [Trait("Category", "Adversarial")]
    public void A_job_the_character_does_not_have_is_not_named()
    {
        var rank = SideLevels.Of(SideContent.Occult, Seen(SideLevel.Knowledge, 5, (0, 7), (1, 6), (99, 3)), Jobs, Language.French)[1];
        Assert.Equal((2, 3), (rank.Value, rank.Max));
        Assert.Equal("Freelance  7 / 24\nPaladin  6 / 6", rank.Tooltip);
        Assert.DoesNotContain("Berserker", rank.Tooltip);
    }
}
