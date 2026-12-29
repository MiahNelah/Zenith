using Zenith.Core.Collectibles;

namespace Zenith.Core.Tests.Collectibles;

/// <summary>Spec F224: the logbook opens when something becomes possible.</summary>
[Trait("Spec", "R-2140")]
public sealed class F224Tests
{
    private const uint Limsa = 129;
    private const uint Gridania = 132;

    private static ReadyNow Now(string[]? reminders = null, uint[]? vistas = null, uint[]? fish = null) => new(reminders ?? [], vistas ?? [], fish ?? []);

    [Fact]
    public void It_calls_once_when_something_becomes_possible()
    {
        var watch = new ReadyWatch();
        Assert.False(watch.Next(Limsa, Now(), LogbookCalls.All));
        Assert.True(watch.Next(Limsa, Now(vistas: [2]), LogbookCalls.All));
        Assert.False(watch.Next(Limsa, Now(vistas: [2]), LogbookCalls.All));
        Assert.True(watch.Next(Limsa, Now(["Ana"], [2]), LogbookCalls.All));
        Assert.True(watch.Next(Limsa, Now(["Ana"], [2], [7]), LogbookCalls.All));
        Assert.False(watch.Next(Limsa, Now(["Ana"]), LogbookCalls.All)); // over: nothing new
        Assert.True(watch.Next(Limsa, Now(["Ana"], [2]), LogbookCalls.All)); // again
    }

    [Fact]
    public void On_arriving_the_vistas_count_but_not_the_fish_nor_what_was_already_told()
    {
        var watch = new ReadyWatch();
        Assert.False(watch.Next(Limsa, Now(fish: [7]), LogbookCalls.All));
        Assert.True(watch.Next(Limsa, Now(["Ana"], fish: [7]), LogbookCalls.All));
        Assert.False(watch.Next(Gridania, Now(["Ana"], fish: [8]), LogbookCalls.All));
        Assert.True(watch.Next(Limsa, Now(["Ana"], [2]), LogbookCalls.All));
    }

    [Theory]
    [InlineData(LogbookCalls.Reminders, true, false, false)]
    [InlineData(LogbookCalls.Vistas, false, true, false)]
    [InlineData(LogbookCalls.Fish, false, false, true)]
    [InlineData(LogbookCalls.None, false, false, false)]
    public void Each_kind_can_be_left_out(LogbookCalls wanted, bool reminder, bool vista, bool fish)
    {
        var watch = new ReadyWatch();
        Assert.False(watch.Next(Limsa, Now(), wanted));
        Assert.Equal(reminder, watch.Next(Limsa, Now(["Ana"]), wanted));
        Assert.Equal(vista, watch.Next(Limsa, Now(["Ana"], [2]), wanted));
        Assert.Equal(fish, watch.Next(Limsa, Now(["Ana"], [2], [7]), wanted));
    }

    [Fact]
    public void The_reminders_that_are_ready_are_named()
    {
        var seen = new RemindersSeen([new("Ana", 5), new("Bo", 50)], 5, 50);
        Assert.Equal(["Retainers Ana", "Squadron"], Reminders.Ready(seen, ReminderKinds.Retainers | ReminderKinds.Squadron | ReminderKinds.Map, 10));
        Assert.Equal(["Squadron"], Reminders.Ready(seen, ReminderKinds.Squadron, 10));
        Assert.Empty(Reminders.Ready(RemindersSeen.Empty, ReminderKinds.Retainers | ReminderKinds.Squadron | ReminderKinds.Map, 10));
    }
}
