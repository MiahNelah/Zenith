namespace Zenith.Core.Collectibles;

/// <summary>R-2140: what opens the logbook when it becomes possible; a set of them is saved.</summary>
[Flags]
public enum LogbookCalls
{
    None = 0,
    Reminders = 1,
    Vistas = 2,
    Fish = 4,
    All = Reminders | Vistas | Fish,
}

/// <summary>R-2140: what can be done now, by name or number.</summary>
public sealed record ReadyNow(IReadOnlyList<string> Reminders, IReadOnlyList<uint> Vistas, IReadOnlyList<uint> Fish);

/// <summary>Spec F224: tells when something becomes possible.</summary>
public sealed class ReadyWatch
{
    private uint? zone;
    private HashSet<(LogbookCalls Kind, string Name)> before = [];

    /// <returns>Whether something of <paramref name="wanted"/> was not possible the last time. What is found on arriving counts, but for the fish: there is always one.</returns>
    public bool Next(uint here, ReadyNow now, LogbookCalls wanted)
    {
        ArgumentNullException.ThrowIfNull(now);
        HashSet<(LogbookCalls Kind, string Name)> all =
        [
            .. now.Reminders.Select(r => (LogbookCalls.Reminders, r)),
            .. now.Vistas.Select(v => (LogbookCalls.Vistas, $"{v}")),
            .. now.Fish.Select(f => (LogbookCalls.Fish, $"{f}")),
        ];
        var arrives = zone != here;
        var called = all.Any(a => wanted.HasFlag(a.Kind) && !(arrives && a.Kind == LogbookCalls.Fish) && !before.Contains(a));
        (zone, before) = (here, all);
        return called;
    }
}
