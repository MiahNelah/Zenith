using Dalamud.Game;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using Zenith.Core.Collectibles;
using Zenith.Game;

namespace Zenith.Services;

/// <summary>Spec F237: keeps each unreal trial while the game describes it, and who completed it. It only reads.</summary>
internal sealed class UnrealTracker : IDisposable
{
    private const long Interval = 10_000; // ms

    private readonly IFramework framework;
    private readonly IPlayerState player;
    private readonly IPluginLog log;
    private readonly CharacterFile file;
    private readonly IReadOnlyList<UnrealTrial> current;
    private HashSet<string> done = [];
    private long next;
    private ulong character;

    public UnrealTracker(IFramework framework, IPlayerState player, IDataManager data, IPluginLog log, DirectoryInfo directory)
    {
        (this.framework, this.player, this.log) = (framework, player, log);
        file = new CharacterFile(log, directory, "unreal", "completed unreal trials");
        current = Read(data);
        Keep(new FileInfo(Path.Combine(directory.FullName, "unreal-trials.json")), current);
        framework.Update += OnUpdate;
    }

    public void Dispose() => framework.Update -= OnUpdate;

    private static List<UnrealTrial> Read(IDataManager data)
    {
        const byte InstanceLink = 1;
        const uint TrialType = 4;
        (string Code, ClientLanguage Language)[] languages = [("en", ClientLanguage.English), ("fr", ClientLanguage.French), ("de", ClientLanguage.German), ("ja", ClientLanguage.Japanese)];
        var version = data.GameData.Repositories.TryGetValue("ffxiv", out var game) ? game.Version : string.Empty;
        return
        [
            .. data.GetExcelSheet<ContentFinderCondition>(ClientLanguage.English)
                .Where(c => c.ContentLinkType == InstanceLink && c.ContentType.RowId == TrialType && Duties.IsUnreal(c.Name.ExtractText()))
                .Select(c => new UnrealTrial(
                    c.Content.RowId, c.RowId, c.TerritoryType.RowId, c.Image, c.ClassJobLevelRequired, (int)(c.TerritoryType.ValueNullable?.ExVersion.RowId ?? 0),
                    languages.ToDictionary(l => l.Code, l => data.GetExcelSheet<ContentFinderCondition>(l.Language).GetRowOrDefault(c.RowId)?.Name.ExtractText() ?? string.Empty),
                    DateOnly.FromDateTime(DateTime.UtcNow), version)),
        ];
    }

    /// <summary>R-2260. What cannot be read is set aside, never written over: it could not be made again.</summary>
    private void Keep(FileInfo list, IReadOnlyList<UnrealTrial> trials)
    {
        try
        {
            IReadOnlyList<UnrealTrial> known = [];
            if (list.Exists)
            {
                if (UnrealTrials.TryRead(File.ReadAllText(list.FullName)) is { } read)
                {
                    known = read;
                }
                else
                {
                    log.Warning("The list of unreal trials is unreadable: set aside.");
                    File.Move(list.FullName, $"{list.FullName}.{DateTime.UtcNow:yyyyMMddHHmmss}.unreadable");
                }
            }

            var all = UnrealTrials.With(known, trials);
            if (!ReferenceEquals(all, known))
            {
                list.Directory!.Create();
                File.WriteAllText(list.FullName + ".tmp", UnrealTrials.Serialize(all));
                File.Move(list.FullName + ".tmp", list.FullName, overwrite: true);
                log.Information("Unreal trials kept: {Count}.", all.Count);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log.Warning(e, "Could not keep the unreal trials.");
        }
    }

    /// <summary>R-2261.</summary>
    private void OnUpdate(IFramework _)
    {
        if (current.Count == 0 || Environment.TickCount64 < next)
        {
            return;
        }

        next = Environment.TickCount64 + Interval;
        var now = player.IsLoaded ? player.ContentId : 0;
        if (now != character)
        {
            character = now;
            done = now == 0 ? [] : file.Load(now, UnrealTrials.TryReadDone) ?? [];
            return; // the next time: the game may still have those of the former character
        }

        if (character == 0 || current.All(t => done.Contains(t.Key)) || GameStateReader.ReadCompletedInstances([.. current.Select(t => t.Instance)]) is not { } read)
        {
            return;
        }

        var before = done.Count;
        done.UnionWith(current.Where(t => read.Contains(t.Instance)).Select(t => t.Key));
        if (done.Count == before)
        {
            return;
        }

        file.Save(character, UnrealTrials.SerializeDone(done));
    }
}
