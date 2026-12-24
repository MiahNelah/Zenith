using CollectionTracker.Core.Collectibles;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace CollectionTracker.Game;

/// <summary>Spec F74: every name of the game's monsters, with what its sheets and the embedded files say of them.</summary>
internal static class MonsterReader
{
    /// <summary>R-1415: a page is the number of its class times ten thousand, or of its company times a million, then its place from 1.</summary>
    public static LogCatalog Logs(IDataManager data)
    {
        const uint OfClass = 10000;
        const uint OfCompany = 1000000;
        const uint NoLog = 127;
        var jobs = data.GetExcelSheet<ClassJob>();
        var companies = data.GetExcelSheet<GrandCompany>();
        LogPage PageOf(MonsterNote page)
        {
            var company = page.RowId >= OfCompany;
            var owner = page.RowId / (company ? OfCompany : OfClass);
            var log = company ? companies.GetRowOrDefault(owner)?.MonsterNote.RowId : jobs.GetRowOrDefault(owner)?.MonsterNote.RowId;
            var name = company ? companies.GetRowOrDefault(owner)?.Name.ExtractText() : jobs.GetRowOrDefault(owner)?.Name.ExtractText();
            var targets = new List<LogTarget>();
            for (var i = 0; i < page.MonsterNoteTarget.Count && page.MonsterNoteTarget[i].RowId != 0; i++) // the counts of the game are in the same order
            {
                if (page.MonsterNoteTarget[i].ValueNullable is { } target)
                {
                    string Places(IEnumerable<string?> names) => string.Join(", ", names.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct());
                    targets.Add(new LogTarget(target.BNpcName.RowId, target.BNpcName.ValueNullable?.Singular.ExtractText().Replace("[a]", string.Empty, StringComparison.Ordinal).Replace("[p]", string.Empty, StringComparison.Ordinal) ?? string.Empty, // German endings
                        (uint)Math.Max(0, target.Icon), page.Count[i], Places(target.PlaceNameZone.Select(z => z.ValueNullable?.Name.ExtractText())), Places(target.PlaceNameLocation.Select(z => z.ValueNullable?.Name.ExtractText()))));
                }
            }

            return new LogPage(page.RowId, page.Name.ExtractText(), log is null or NoLog ? -1 : (int)log, (int)(page.RowId % (company ? OfCompany : OfClass)) - 1, Names.Capitalize(name), company, targets);
        }

        return HuntingLogs.Build(data.GetExcelSheet<MonsterNote>().Where(p => p.RowId > OfClass && !p.Name.IsEmpty).Select(PageOf));
    }

    /// <param name="duties">Those of the tabs.</param>
    public static MonsterCatalog Load(IDataManager data, Supplement supplement, IReadOnlyDictionary<uint, IReadOnlyList<LootGroup>> loot, IReadOnlyList<DutyRow> duties)
    {
        const uint OpenZone = 1; // TerritoryIntendedUse
        var territories = data.GetExcelSheet<TerritoryType>();
        var zones = new Dictionary<uint, List<MonsterZone>>();
        var icons = new Dictionary<uint, uint>();
        var ranks = new Dictionary<uint, int>();
        void Zone(uint monster, TerritoryType? territory, QuestPlace? place = null, IReadOnlyList<QuestPlace>? places = null)
        {
            if (monster != 0 && territory is { } zone && zone.PlaceName.ValueNullable?.Name.ExtractText() is { Length: > 0 } name)
            {
                Of(zones, monster).Add(new MonsterZone(name, zone.PlaceNameRegion.ValueNullable?.Name.ExtractText(), (int)zone.ExVersion.RowId, place) { Places = places ?? (place is null ? [] : [place]) });
            }
        }

        foreach (var (monster, places) in supplement.Monsters)
        {
            foreach (var place in places)
            {
                var territory = territories.GetRowOrDefault(place.Territory);
                Zone(monster, territory, place is { X: >= 1, Y: >= 1 } ? MapPlaces.AtCoordinates(territory, place.X, place.Y) : null,
                    supplement.Spawns.GetValueOrDefault((monster, place.Territory))?.Where(s => s is { X: >= 1, Y: >= 1 }).Select(s => MapPlaces.AtCoordinates(territory, s.X, s.Y)).OfType<QuestPlace>().ToList()); // R-1232
            }
        }

        var logged = new HashSet<uint>();
        var open = territories.Where(t => t.TerritoryIntendedUse.RowId == OpenZone && t.PlaceName.RowId != 0).GroupBy(t => t.PlaceName.RowId).ToDictionary(g => g.Key, g => g.First());
        foreach (var target in data.GetExcelSheet<MonsterNoteTarget>().Where(t => t.BNpcName.RowId != 0))
        {
            logged.Add(target.BNpcName.RowId);
            icons.TryAdd(target.BNpcName.RowId, (uint)Math.Max(0, target.Icon));
            foreach (var zone in target.PlaceNameZone.Where(z => open.ContainsKey(z.RowId)))
            {
                Zone(target.BNpcName.RowId, open[zone.RowId]);
            }
        }

        var hunts = new Dictionary<uint, List<(string Page, int Count)>>(); // R-855
        foreach (var page in data.GetExcelSheet<MonsterNote>().Where(p => !p.Name.IsEmpty))
        {
            for (var i = 0; i < page.MonsterNoteTarget.Count; i++)
            {
                if (page.Count[i] > 0 && page.MonsterNoteTarget[i].ValueNullable?.BNpcName.RowId is { } hunted and not 0)
                {
                    Of(hunts, hunted).Add((page.Name.ExtractText(), page.Count[i]));
                }
            }
        }

        var wanted = new HashSet<uint>();
        foreach (var target in data.GetExcelSheet<MobHuntTarget>().Where(t => t.Name.RowId != 0))
        {
            wanted.Add(target.Name.RowId);
            icons.TryAdd(target.Name.RowId, target.Icon);
            Zone(target.Name.RowId, target.Map.ValueNullable?.TerritoryType.ValueNullable);
        }

        foreach (var hunted in data.GetExcelSheet<NotoriousMonster>().Where(n => n.BNpcName.RowId != 0))
        {
            ranks[hunted.BNpcName.RowId] = Math.Max(ranks.GetValueOrDefault(hunted.BNpcName.RowId), hunted.Rank);
        }

        foreach (var territory in territories.Where(t => t.NotoriousMonsterTerritory.RowId != 0))
        {
            foreach (var hunted in territory.NotoriousMonsterTerritory.ValueNullable?.NotoriousMonsters.Where(n => n.RowId != 0) ?? [])
            {
                Zone(hunted.ValueNullable?.BNpcName.RowId ?? 0, territory);
            }
        }

        var fights = new Dictionary<uint, List<MonsterDuty>>();
        foreach (var duty in duties)
        {
            var line = new MonsterDuty(Names.Capitalize(duty.Name) ?? string.Empty, duty.Icon, Duties.KindOf(duty.ContentType) is { } kind ? new InfoTarget(InfoKind.Duty, duty.Id, kind) : null, duty.Expansion);
            foreach (var boss in duty.Contents.Append(duty.Id).Distinct().Where(loot.ContainsKey).SelectMany(d => loot[d]).SelectMany(g => g.Bosses).Distinct())
            {
                Of(fights, boss).Add(line);
            }
        }

        var drops = new Dictionary<uint, List<uint>>();
        foreach (var (item, monsters) in supplement.Drops)
        {
            foreach (var monster in monsters)
            {
                Of(drops, monster).Add(item);
            }
        }

        return Monsters.Build(data.GetExcelSheet<BNpcName>().Select(n => new MonsterRow(n.RowId, NameOf(n.Singular.ExtractText()))
        {
            Icon = icons.GetValueOrDefault(n.RowId),
            Rank = ranks.GetValueOrDefault(n.RowId),
            Contract = wanted.Contains(n.RowId),
            Log = logged.Contains(n.RowId),
            Zones = zones.GetValueOrDefault(n.RowId) ?? [],
            Duties = fights.GetValueOrDefault(n.RowId) ?? [],
            Hunts = hunts.GetValueOrDefault(n.RowId) ?? [],
            Items = drops.GetValueOrDefault(n.RowId) ?? [],
        }));
    }

    /// <summary>Without the German endings.</summary>
    private static string NameOf(string raw) => raw.Replace("[a]", string.Empty, StringComparison.Ordinal).Replace("[p]", string.Empty, StringComparison.Ordinal);

    private static List<T> Of<T>(Dictionary<uint, List<T>> map, uint key)
    {
        if (!map.TryGetValue(key, out var list))
        {
            map[key] = list = [];
        }

        return list;
    }
}
