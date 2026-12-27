using Dalamud.Plugin.Services;
using Zenith.Core.Collectibles;
using Zenith.Game;

namespace Zenith.Services;

/// <summary>Spec R-1650: reads the levels of the side contents where the game tells them, and keeps the last ones of each character.</summary>
internal sealed class SideLevelTracker : IDisposable
{
    private const long Interval = 2000; // ms

    // PlayerState.GetContentValue
    private const uint ElementalKey = 4;
    private const uint ResistanceKey = 5;
    private const uint KnowledgeKey = 7;

    private readonly IFramework framework;
    private readonly IPlayerState player;
    private readonly IClientState client;
    private readonly IPluginLog log;
    private readonly DirectoryInfo directory;
    private long next;
    private ulong character;

    public SideLevelTracker(IFramework framework, IPlayerState player, IClientState client, IPluginLog log, DirectoryInfo directory)
    {
        this.framework = framework;
        this.player = player;
        this.client = client;
        this.log = log;
        this.directory = directory;
        framework.Update += OnUpdate;
    }

    public SideLevelsSeen Seen { get; private set; } = SideLevelsSeen.Empty;

    /// <summary>Changes with <see cref="Seen"/>.</summary>
    public int Version { get; private set; }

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
            Seen = now == 0 ? SideLevelsSeen.Empty : Load();
            Version++;
        }

        if (character == 0 || SideLevels.In(client.TerritoryType) is not { } level)
        {
            return;
        }

        var value = level switch
        {
            SideLevel.Elemental => GameStateReader.ContentValue(ElementalKey),
            SideLevel.Resistance => GameStateReader.ContentValue(ResistanceKey),
            SideLevel.Knowledge => GameStateReader.ContentValue(KnowledgeKey),
            _ => GameStateReader.SanctuaryRank(),
        };
        IEnumerable<KeyValuePair<uint, int>> jobs = level == SideLevel.Knowledge ? GameStateReader.SupportJobLevels().Select((l, i) => KeyValuePair.Create((uint)i, (int)l)) : [];
        var seen = Seen.With([KeyValuePair.Create(level, value)], jobs);
        if (ReferenceEquals(seen, Seen))
        {
            return;
        }

        Seen = seen;
        Version++;
        log.Information("Side content levels read: {Level} {Value}, {Jobs} support jobs.", level, value, seen.Jobs.Count);
        Save();
    }

    private string PathOf() => Path.Combine(directory.FullName, $"levels-{character:X16}.json");

    private SideLevelsSeen Load()
    {
        var file = PathOf();
        try
        {
            if (!File.Exists(file))
            {
                return SideLevelsSeen.Empty;
            }

            if (SideLevelsSeen.TryRead(File.ReadAllText(file)) is { } seen)
            {
                return seen;
            }

            log.Warning("Ignoring unreadable side content levels.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log.Warning(e, "Could not read the side content levels.");
        }

        return SideLevelsSeen.Empty;
    }

    private void Save()
    {
        try
        {
            directory.Create();
            var file = PathOf();
            File.WriteAllText(file + ".tmp", Seen.Serialize());
            File.Move(file + ".tmp", file, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log.Warning(e, "Could not write the side content levels.");
        }
    }
}
