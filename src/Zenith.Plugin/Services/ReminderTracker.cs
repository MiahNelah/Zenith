using Dalamud.Plugin.Services;
using Zenith.Core.Collectibles;
using Zenith.Game;

namespace Zenith.Services;

/// <summary>Spec R-2111: reads the dates the game has in memory, and keeps the last ones of each character. It asks nothing of the server.</summary>
internal sealed class ReminderTracker : IDisposable
{
    private const long Interval = 2000; // ms

    private readonly IFramework framework;
    private readonly IPlayerState player;
    private readonly CharacterFile file;
    private long next;
    private ulong character;

    public ReminderTracker(IFramework framework, IPlayerState player, IPluginLog log, DirectoryInfo directory)
    {
        this.framework = framework;
        this.player = player;
        file = new CharacterFile(log, directory, "reminders", "reminders");
        framework.Update += OnUpdate;
    }

    public RemindersSeen Seen { get; private set; } = RemindersSeen.Empty;

    public void Dispose() => framework.Update -= OnUpdate;

    private void OnUpdate(IFramework _)
    {
        if (Environment.TickCount64 < next)
        {
            return;
        }

        next = Environment.TickCount64 + Interval;
        var now = player.IsLoaded ? player.ContentId : 0;
        if (now != character)
        {
            character = now;
            Seen = now == 0 ? RemindersSeen.Empty : file.Load(now, RemindersSeen.TryRead) ?? RemindersSeen.Empty;
            return; // the next time: the game may still have those of the former character
        }

        if (character == 0 || GameStateReader.ReadReminders() is not { } read || Seen.With(read.Retainers, read.Squadron ?? 0, read.Map, player.GrandCompany.RowId) is var seen && ReferenceEquals(seen, Seen))
        {
            return;
        }

        Seen = seen;
        file.Save(character, seen.Serialize());
    }
}
