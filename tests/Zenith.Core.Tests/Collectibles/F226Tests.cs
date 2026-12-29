using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Sources;

namespace Zenith.Core.Tests.Collectibles;

/// <summary>Spec F226: the weather the game shows, and what a vista still needs.</summary>
public sealed class F226Tests
{
    private const uint Limsa = 129;
    private const uint Clear = 1;
    private const uint Rain = 7;
    private const long Period = EorzeaWeather.Period;

    private static readonly DateTimeOffset Midnight = DateTimeOffset.FromUnixTimeSeconds(4200L * 400_000); // 0:00 in Eorzea

    /// <summary>From 18:00 to 4:59 under a clear sky, which the forecast always announces.</summary>
    private static readonly IReadOnlyList<SetSource> Astalicia = Vistas.Build(
        [new VistaRow(2, "Astalicia", 5, "Limsa", "La Noscea", null, 1800, 459, 0) { Weathers = [Clear], Weather = "Clear", Sky = [new WeatherChance(Clear, 100)], SkyZone = Limsa }], Language.English).Sources.For(2);

    [Fact]
    [Trait("Spec", "R-2131")]
    public void What_the_game_shows_comes_before_the_forecast()
    {
        Assert.True(Vistas.IsOpen(Astalicia, Midnight));
        Assert.False(Vistas.IsOpen(Astalicia, Midnight, new SeenWeather(Limsa, Rain, Midnight)));
        Assert.True(Vistas.IsOpen(Astalicia, Midnight, new SeenWeather(Limsa, Clear, Midnight)));
        Assert.Equal(HoursState.Closed, Vistas.WeatherOf(Astalicia, Midnight, 0, new SeenWeather(Limsa, Rain, Midnight)));
    }

    [Fact]
    [Trait("Spec", "R-2131")]
    public void It_only_counts_there_and_then()
    {
        Assert.True(Vistas.IsOpen(Astalicia, Midnight, new SeenWeather(130, Rain, Midnight)));
        Assert.True(Vistas.IsOpen(Astalicia, Midnight, new SeenWeather(Limsa, 0, Midnight)));
        Assert.True(Vistas.IsOpen(Astalicia, Midnight, new SeenWeather(Limsa, Rain, Midnight.AddSeconds(-1))));
        Assert.Null(new SeenWeather(0, Rain, Midnight).In(0, Midnight));
        Assert.Equal(Rain, new SeenWeather(Limsa, Rain, Midnight).In(Limsa, Midnight.AddSeconds(Period - 1)));
    }

    [Fact]
    [Trait("Spec", "R-2131")]
    public void The_forecast_tells_what_comes_next()
    {
        IReadOnlyList<WeatherChance> sky = [new WeatherChance(Clear, 100)];
        Assert.Equal(HoursState.Soon, EorzeaWeather.StateAt(sky, [Clear], Midnight, 30, shown: Rain));
        Assert.Equal(HoursState.Closed, EorzeaWeather.StateAt(sky, [Clear], Midnight, 10, shown: Rain));
        Assert.Equal(HoursState.Open, EorzeaWeather.StateAt(sky, [Clear], Midnight, 10, 1, Rain)); // the weather before is not the one shown
    }

    [Fact]
    [Trait("Spec", "R-2132")]
    public void A_vista_says_what_it_waits_for()
    {
        var noon = Midnight.AddSeconds(2100);
        Assert.Null(Vistas.Awaited(Astalicia, Midnight));
        Assert.Equal("18:00–4:59", Vistas.Awaited(Astalicia, noon));
        Assert.Equal("Clear", Vistas.Awaited(Astalicia, Midnight, new SeenWeather(Limsa, Rain, Midnight)));
        Assert.Equal("18:00–4:59, Clear", Vistas.Awaited(Astalicia, noon, new SeenWeather(Limsa, Rain, noon)));
    }

    [Theory]
    [Trait("Spec", "R-2132")]
    [InlineData(null, "Astalicia (18:00, Clear)", null)]
    [InlineData("Clear", "Astalicia (waits for Clear)", "Astalicia (18:00, Clear)")]
    public void The_logbook_shows_it(string? awaited, string value, string? tooltip)
    {
        var row = LogbookInfo.Rows([new LogbookGroup(LogbookSections.Vistas, null, [new LogbookSpot("Astalicia", 1, null) { Note = "18:00, Clear", Awaited = awaited }])], LogbookSections.None, Language.English)[^1];
        Assert.Equal((value, tooltip), (row.Value, row.Tooltip));
    }
}
