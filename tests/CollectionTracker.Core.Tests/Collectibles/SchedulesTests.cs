using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F119")]
public sealed class SchedulesTests
{
    private static readonly WeatherChance[] Zone = [new(1, 30), new(2, 50), new(3, 20)];
    private static readonly DateTimeOffset Start = DateTimeOffset.FromUnixTimeSeconds(1400L * 1_000_000);

    private static readonly FishNames Names = new(i => new LootItem(i, $"i{i}", 1, false, null), _ => false, w => $"w{w}", _ => null);

    private static DateTimeOffset At(int seconds) => Start.AddSeconds(seconds);

    [Theory]
    [Trait("Spec", "R-1212")]
    [InlineData(1_000_000_000L)]
    [InlineData(1_400_000_000L)]
    [InlineData(1_766_500_000L)]
    public void The_draw_follows_the_published_method(long seconds)
    {
        // The usual writing of the community, with other operations.
        var bell = seconds / 175;
        var increment = (bell + 8 - (bell % 8)) % 24;
        var seed = (((seconds / 4200) * 100) + increment) & 0xFFFFFFFFL;
        var first = ((seed << 11) ^ seed) & 0xFFFFFFFFL;
        Assert.Equal((int)((((first >> 8) ^ first) & 0xFFFFFFFFL) % 100), EorzeaWeather.Draw(DateTimeOffset.FromUnixTimeSeconds(seconds)));
    }

    [Property]
    [Trait("Spec", "R-1212")]
    [Trait("Category", "Adversarial")]
    public bool One_weather_for_a_whole_period(ushort period, ushort second)
    {
        var from = Start.AddSeconds(period * (long)EorzeaWeather.Period);
        return EorzeaWeather.At(Zone, from) is 1 or 2 or 3 && EorzeaWeather.At(Zone, from) == EorzeaWeather.At(Zone, from.AddSeconds(second % EorzeaWeather.Period));
    }

    [Property]
    [Trait("Spec", "R-1212")]
    [Trait("Category", "Adversarial")]
    public bool Soon_only_when_it_comes_within_the_notice(ushort period, ushort second, byte notice)
    {
        var now = Start.AddSeconds((period * (long)EorzeaWeather.Period) + (second % EorzeaWeather.Period));
        var minutes = notice % 23; // less than a period: only the next one counts
        var next = now.AddSeconds(EorzeaWeather.Period - (now.ToUnixTimeSeconds() % EorzeaWeather.Period));
        var expected = EorzeaWeather.At(Zone, now) == 2 ? HoursState.Open : EorzeaWeather.At(Zone, next) == 2 && (next - now).TotalMinutes < minutes ? HoursState.Soon : HoursState.Closed;
        return EorzeaWeather.StateAt(Zone, [2], now, minutes) == expected;
    }

    [Fact]
    [Trait("Spec", "R-1212")]
    [Trait("Category", "Adversarial")]
    public void A_zone_without_weather_says_nothing()
    {
        Assert.Equal(0u, EorzeaWeather.At([], Start));
        Assert.Equal(HoursState.Closed, EorzeaWeather.StateAt([], [1, 2, 3], Start, 1000));
        Assert.Equal(HoursState.Closed, EorzeaWeather.StateAt(Zone, [], Start, 1000));
        Assert.Equal(HoursState.Closed, new FishSky(Start, 10, []).Weather([1]));
        Assert.Equal(HoursState.Closed, EorzeaWeather.Best([]));
    }

    [Fact]
    [Trait("Spec", "R-1212")]
    [Trait("Category", "Adversarial")]
    public void The_weather_before_is_the_one_of_the_period_before()
    {
        var before = EorzeaWeather.At(Zone, At(0));
        Assert.Equal(HoursState.Open, EorzeaWeather.StateAt(Zone, [before], At(EorzeaWeather.Period), 0, 1));
        Assert.Equal(EorzeaWeather.At(Zone, At(EorzeaWeather.Period)) == before, EorzeaWeather.StateAt(Zone, [before], At(EorzeaWeather.Period), 0) == HoursState.Open);
    }

    [Theory]
    [Trait("Spec", "R-1211")]
    [Trait("Category", "Adversarial")]
    [InlineData(1200, 10, HoursState.Open)] // the last minute is included
    [InlineData(1201, 10, HoursState.Closed)]
    [InlineData(1050, 10, HoursState.Soon)] // 30 minutes there: a minute and a half here
    [InlineData(1050, 1, HoursState.Closed)]
    public void A_vista_is_told_before_it_opens(int minute, double notice, HoursState expected)
        => Assert.Equal(expected, Vistas.StateOf([new SetSource("x", "y") { Facts = new SourceFacts { Open = (1080, 1200) } }], minute, notice));

    [Fact]
    [Trait("Spec", "R-1211")]
    [Trait("Category", "Adversarial")]
    public void The_conditions_of_a_fish_have_their_colours()
    {
        var guide = new FishGuide { Hours = (0, 1439), Weather = [1, 2, 3], WeatherBefore = [9] };
        var fish = new FishFacts(new LootItem(1, "Perche", 1, false, null), guide);
        QuestInfoRow Line(FishSky? sky, Text label) => FishInfo.Rows(fish, Names, Language.French, sky).Single(r => r.Label == Loc.Get(Language.French, label));
        var sky = new FishSky(Start, 10, [Zone]);
        Assert.True(Line(sky, Text.FishHours).Met);
        Assert.True(Line(sky, Text.FishWeather).Met);
        Assert.Null(Line(sky, Text.FishWeatherBefore).Met);
        Assert.Null(Line(null, Text.FishHours).Met); // nothing known, nothing told
        Assert.NotEqual(sky.Key(guide), sky.Key(guide with { Weather = [9] }));
    }
}
