using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Sources;

namespace Zenith.Core.Tests.Collectibles;

/// <summary>Spec F223: the vistas that need a weather.</summary>
[Trait("Spec", "R-2130")]
public sealed class F223Tests
{
    private static readonly WeatherChance[] Limsa = [new(3, 20), new(1, 30), new(2, 30), new(4, 10), new(7, 10)];

    private static IReadOnlyList<SetSource> Astalicia(params uint[] weathers)
        => Vistas.Build([new VistaRow(2, "Astalicia", 0, "Limsa", "Noscea", "Scruter", 1800, 459, 0) { Weathers = weathers, Weather = "Beau temps", Sky = Limsa }], Language.French).Sources.For(2);

    private static IEnumerable<DateTimeOffset> Times() => Enumerable.Range(0, 4000).Select(i => DateTimeOffset.FromUnixTimeSeconds(1_798_552_000 + (i * 60)));

    [Fact]
    public void The_hours_and_the_weather_are_needed_together()
    {
        var vista = Astalicia(1, 2);
        Assert.All(Times(), t => Assert.Equal(Vistas.IsOpen(vista, EorzeaClock.Minute(t)) && EorzeaWeather.At(Limsa, t) is 1 or 2 && Vistas.IsOpen(vista, EorzeaClock.Minute(t)), Vistas.IsOpen(vista, t)));
        Assert.Contains(Times(), t => Vistas.IsOpen(vista, t));
        Assert.Contains(Times(), t => Vistas.IsOpen(vista, EorzeaClock.Minute(t)) && !Vistas.IsOpen(vista, t)); // what the user saw
    }

    [Fact]
    public void Without_a_weather_only_the_hours_count()
        => Assert.All(Times(), t => Assert.Equal(Vistas.IsOpen(Astalicia(), EorzeaClock.Minute(t)), Vistas.IsOpen(Astalicia(), t)));

    [Fact]
    public void Soon_is_when_both_will_be_there()
    {
        var vista = Astalicia(1, 2);
        foreach (var t in Times().Take(600))
        {
            var state = Vistas.StateOf(vista, t, 10);
            Assert.Equal(Vistas.IsOpen(vista, t), state == HoursState.Open);
            Assert.Equal(state != HoursState.Closed, Enumerable.Range(0, 20).Any(i => Vistas.IsOpen(vista, t.AddSeconds(i * 30))));
        }
    }

    [Fact]
    public void The_weathers_are_read()
    {
        var read = Vistas.ParseWeathers("AdventureId,Weathers\r\n2162689,1 2\r\n2162690,7\r\n");
        Assert.Equal([1u, 2u], read[2162689]);
        Assert.Equal([7u], read[2162690]);
        Assert.Equal(2, read.Count);
    }
}
