using System.Globalization;
using System.Text.Json;
using Zenith.Core.Localization;

namespace Zenith.Core.Collectibles;

/// <summary>R-2110: what the window may remind of; a set of them is saved.</summary>
[Flags]
public enum ReminderKinds
{
    None = 0,
    Retainers = 1,
    Squadron = 2,
    Map = 4,
}

/// <summary>When a retainer comes back, in Unix seconds; 0 when it has nothing to do.</summary>
public sealed record Venture(string Name, long Ends)
{
    /// <summary>R-2113: ClassJob row, 0 while it is not known.</summary>
    public uint Job { get; init; }

    /// <summary>R-2113: RetainerTask row, 0 for none.</summary>
    public uint Task { get; init; }
}

/// <summary>R-2111: the last dates seen by a character, in Unix seconds.</summary>
/// <param name="Squadron">0 without a mission; null while none was ever seen: there may be no squadron.</param>
/// <param name="Map">0 while it is not known.</param>
public sealed record RemindersSeen(IReadOnlyList<Venture> Retainers, long? Squadron, long Map)
{
    /// <summary>R-2113: GrandCompany row, 0 while it is not known.</summary>
    public uint Company { get; init; }

    public static RemindersSeen Empty { get; } = new([], null, 0);

    /// <summary>What was just read. The game says nothing, no retainer or 0, before it knows.</summary>
    /// <returns>This one when nothing changed.</returns>
    public RemindersSeen With(IReadOnlyList<Venture> retainers, long squadron, long map, uint company = 0)
    {
        ArgumentNullException.ThrowIfNull(retainers);
        var read = new RemindersSeen(
            retainers.Count == 0 || retainers.SequenceEqual(Retainers) ? Retainers : retainers,
            squadron > 0 ? squadron : Squadron is null ? null : 0,
            map > 0 ? map : Map) { Company = company > 0 ? company : Company };
        return read == this ? this : read;
    }

    public string Serialize() => JsonSerializer.Serialize(this);

    /// <summary>Null for a text that is not one of these.</summary>
    public static RemindersSeen? TryRead(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<RemindersSeen>(json) is { } saved
                ? saved with { Retainers = [.. (saved.Retainers ?? []).Where(r => r?.Name is not null)] }
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>Spec F221: what is ready to be started again, wherever the character is.</summary>
public static class Reminders
{
    /// <summary>The <see cref="QuestInfoRow.Fold"/> of the title.</summary>
    public const string Key = "Reminders";

    public static IReadOnlyList<ReminderKinds> All { get; } = [ReminderKinds.Retainers, ReminderKinds.Squadron, ReminderKinds.Map];

    public static Text Label(ReminderKinds kind) => kind switch
    {
        ReminderKinds.Retainers => Text.ReminderRetainers,
        ReminderKinds.Squadron => Text.ReminderSquadron,
        _ => Text.ReminderMap,
    };

    /// <summary>R-2140: what is ready among <paramref name="shown"/>.</summary>
    /// <param name="now">In Unix seconds.</param>
    public static IReadOnlyList<string> Ready(RemindersSeen seen, ReminderKinds shown, long now)
    {
        ArgumentNullException.ThrowIfNull(seen);
        return
        [
            .. seen.Retainers.Where(r => shown.HasFlag(ReminderKinds.Retainers) && r.Ends <= now).Select(r => $"{nameof(ReminderKinds.Retainers)} {r.Name}"),
            .. shown.HasFlag(ReminderKinds.Squadron) && seen.Squadron is { } mission && mission <= now ? [nameof(ReminderKinds.Squadron)] : Array.Empty<string>(),
            .. shown.HasFlag(ReminderKinds.Map) && seen.Map > 0 && seen.Map <= now ? [nameof(ReminderKinds.Map)] : Array.Empty<string>(),
        ];
    }

    private const long Long = 18 * 3600; // a mission of the squadron, and the wait for a map
    private const uint JobIcons = 62100;
    private const uint CompanyIcons = 60870;
    private const uint Bell = 60425;
    private const uint Chest = 61808;
    private const float Steps = 200f; // of a bar: it is not drawn again for less

    /// <summary>R-2110: none without anything to show.</summary>
    /// <param name="now">In Unix seconds.</param>
    /// <param name="lengthOf">R-2113: how long a RetainerTask lasts, in seconds, 0 when it is not known.</param>
    public static IReadOnlyList<QuestInfoRow> Rows(RemindersSeen seen, ReminderKinds shown, bool folded, long now, Func<uint, long> lengthOf, Language language)
    {
        ArgumentNullException.ThrowIfNull(seen);
        ArgumentNullException.ThrowIfNull(lengthOf);
        string T(Text text) => Loc.Get(language, text);
        QuestInfoRow Row(uint icon, string name, long ends, long length, Text ready)
            => new(string.Empty)
            {
                Reminder = ends <= now ? new RowReminder(icon, name, T(ready), true, 1f)
                    : new RowReminder(icon, name, string.Format(CultureInfo.InvariantCulture, T(Text.ReminderWait), Left(ends - now)), false, length <= 0 ? null : MathF.Floor(Math.Clamp(1f - ((ends - now) / (float)length), 0f, 1f) * Steps) / Steps),
            };
        QuestInfoRow Unknown(uint icon, Text name, string? hint = null) => new(string.Empty) { Reminder = new RowReminder(icon, T(name), T(Text.ReminderUnknown), false, null), Tooltip = hint };

        var lines = new List<QuestInfoRow>();
        if (shown.HasFlag(ReminderKinds.Retainers))
        {
            lines.AddRange(seen.Retainers.OrderBy(v => Math.Max(v.Ends, now)).Select(v => Row(v.Job == 0 ? Bell : JobIcons + v.Job, v.Name, v.Ends, lengthOf(v.Task), Text.ReminderAgain))); // those that are back first
            if (seen.Retainers.Count == 0)
            {
                lines.Add(Unknown(Bell, Text.ReminderRetainers, T(Text.ReminderBell)));
            }
        }

        if (shown.HasFlag(ReminderKinds.Squadron) && seen.Squadron is { } mission)
        {
            lines.Add(Row(CompanyIcons + Math.Clamp(seen.Company, 1, 3), T(Text.ReminderSquadron), mission, Long, Text.ReminderAgain));
        }

        if (shown.HasFlag(ReminderKinds.Map))
        {
            lines.Add(seen.Map == 0 ? Unknown(Chest, Text.ReminderMap) : Row(Chest, T(Text.ReminderMap), seen.Map, Long, Text.ReminderGather));
        }

        if (lines.Count == 0)
        {
            return [];
        }

        var ready = lines.Count(l => l.Reminder!.Ready);
        var title = LogbookInfo.Title(T(Text.Reminders), ready == 0 ? null : string.Format(CultureInfo.InvariantCulture, T(Text.RemindersReady), ready), Key, folded);
        return folded ? [title] : [title, .. lines];
    }

    /// <summary>A started minute counts: never "0 min".</summary>
    private static string Left(long seconds) => Voyages.Duration((int)Math.Min((seconds + 59) / 60, int.MaxValue));
}
