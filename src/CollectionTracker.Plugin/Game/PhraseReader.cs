using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using Dalamud.Plugin.Services;
using Lumina.Data.Structs.Excel;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace CollectionTracker.Game;

/// <summary>Spec R-1473: the same lines of the sheets in two languages.</summary>
internal static class PhraseReader
{
    /// <summary>All the texts of the short sheets; the first ones win when two have the same name.</summary>
    private static readonly string[] Sheets =
    [
        "PlaceName", "ContentFinderCondition", "Fate", "Leve", "Achievement", "Title", "Emote", "Orchestrion", "GlassesStyle", "Glasses", "TripleTriadCard", "BuddyEquip",
        "ClassJob", "ClassJobCategory", "ItemUICategory", "JournalGenre", "JournalCategory", "JournalSection", "Race", "Tribe", "GrandCompany", "McGuffinUIData", "MonsterNote", "SubmarineExploration", "SubmarineMap",
        "AirshipExplorationPoint", "BannerFrame", "TripleTriadRule", "AchievementCategory", "AchievementKind", "LeveAssignmentType", "Adventure", "Action", "SpecialShop", "GilShop", "InclusionShop", "InclusionShopCategory",
        "CollectablesShop", "ContentType", "DynamicEvent", "WKSMissionUnit", "BeastTribe", "EventItem",
    ];

    /// <param name="events">Of the client: their names are not those of one sheet.</param>
    /// <param name="to">In its language, with <see cref="Ui.L"/> too.</param>
    public static Phrases Load(IDataManager from, IDataManager to, EventCatalog events)
    {
        var theirs = VoyageReader.Events(to).Lines;
        return new Phrases(
        [
            .. events.Lines.Values.Select(e => ((string?)e.Name, theirs.GetValueOrDefault(e.Id)?.Name)),
            .. Pairs<TerritoryType>(from, to, t => t.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty), // the zones before the places of the same name
            .. Sheets.SelectMany(s => Texts(from, to, s)),
            .. Pairs<Companion>(from, to, c => c.Singular.ExtractText(), c => Phrases.German(c.Singular.ExtractText(), c.Pronoun)),
            .. Pairs<Mount>(from, to, m => m.Singular.ExtractText(), m => Phrases.German(m.Singular.ExtractText(), m.Pronoun)),
            .. Pairs<Ornament>(from, to, o => o.Singular.ExtractText(), o => Phrases.German(o.Singular.ExtractText(), o.Pronoun)),
            .. Pairs<CharaMakeCustomize>(from, to, h => h.HintItem.ValueNullable is { } item ? ItemTitle.Extract(item.Name.ExtractText()) ?? string.Empty : string.Empty), // R-141
            .. Pairs<Quest>(from, to, q => q.Name.ExtractText()),
            .. Pairs<Item>(from, to, i => i.Name.ExtractText()), // the last: an item is nearly always told by its number
        ], Ui.L.Language,
        [
            .. Pairs<ENpcResident>(from, to, n => n.Singular.ExtractText(), n => Phrases.German(n.Singular.ExtractText(), n.Pronoun)),
            .. Pairs<ENpcResident>(from, to, n => n.Title.ExtractText()),
            .. Pairs<BNpcName>(from, to, n => n.Singular.ExtractText(), n => Phrases.German(n.Singular.ExtractText(), n.Pronoun)),
        ]) { Exact = (page, quest) => Exact(from, to, page, quest) };
    }

    /// <summary>By the number of the line in its sheet.</summary>
    private static (string From, string To)? Exact(IDataManager from, IDataManager to, InfoTarget? page, uint quest)
    {
        (string, string)? Both<T>(uint id, Func<T, string> text, Func<T, string>? theirs = null)
            where T : struct, IExcelRow<T>
            => from.GetExcelSheet<T>().GetRowOrDefault(id) is { } own && to.GetExcelSheet<T>().GetRowOrDefault(id) is { } same ? (text(own), (theirs ?? text)(same)) : null;

        return quest != 0 ? Both<Quest>(quest, q => q.Name.ExtractText()) : page is not { } at ? null : at.Kind switch
        {
            InfoKind.Fate => Both<Fate>(at.Id, f => f.Name.ExtractText()),
            InfoKind.Leve => Both<Leve>(at.Id, l => l.Name.ExtractText()),
            InfoKind.Merchant => Both<ENpcResident>(at.Id, n => n.Singular.ExtractText(), n => Phrases.German(n.Singular.ExtractText(), n.Pronoun)),
            InfoKind.Monster => Both<BNpcName>(at.Id, n => n.Singular.ExtractText(), n => Phrases.German(n.Singular.ExtractText(), n.Pronoun)),
            InfoKind.Duty when !from.GetExcelSheet<ContentFinderCondition>().HasRow(at.Id) => null,
            InfoKind.Duty => Both<ContentFinderCondition>(at.Id, d => d.Name.ExtractText()),
            InfoKind.Sources => at.Tab switch
            {
                CollectibleKind.Minion => Both<Companion>(at.Id, c => c.Singular.ExtractText(), c => Phrases.German(c.Singular.ExtractText(), c.Pronoun)),
                CollectibleKind.Mount => Both<Mount>(at.Id, m => m.Singular.ExtractText(), m => Phrases.German(m.Singular.ExtractText(), m.Pronoun)),
                CollectibleKind.FashionAccessory => Both<Ornament>(at.Id, o => o.Singular.ExtractText(), o => Phrases.German(o.Singular.ExtractText(), o.Pronoun)),
                CollectibleKind.TripleTriadCard => Both<TripleTriadCard>(at.Id, c => c.Name.ExtractText()),
                CollectibleKind.Emote => Both<Emote>(at.Id, e => e.Name.ExtractText()),
                CollectibleKind.Orchestrion => Both<Orchestrion>(at.Id, o => o.Name.ExtractText()),
                CollectibleKind.Achievement => Both<Achievement>(at.Id, a => a.Name.ExtractText()),
                _ => null,
            },
            _ => null,
        };
    }

    private static IEnumerable<(string? From, string? To)> Pairs<T>(IDataManager from, IDataManager to, Func<T, string> text, Func<T, string>? theirs = null)
        where T : struct, IExcelRow<T>
    {
        theirs ??= text;
        var other = to.GetExcelSheet<T>();
        foreach (var row in from.GetExcelSheet<T>())
        {
            if (text(row) is { Length: > 0 } name && other.GetRowOrDefault(row.RowId) is { } same)
            {
                yield return (name, theirs(same));
            }
        }
    }

    private static IEnumerable<(string? From, string? To)> Texts(IDataManager from, IDataManager to, string sheet)
    {
        if (!from.Excel.SheetNames.Contains(sheet))
        {
            yield break;
        }

        var own = from.GetExcelSheet<RawRow>(null, sheet);
        var other = to.GetExcelSheet<RawRow>(null, sheet);
        int[] columns = [.. own.Columns.Select((c, i) => (c.Type, i)).Where(c => c.Type == ExcelColumnDataType.String).Select(c => c.i)];
        foreach (var row in own)
        {
            if (other.GetRowOrDefault(row.RowId) is not { } same)
            {
                continue;
            }

            foreach (var column in columns)
            {
                if (row.ReadStringColumn(column) is { IsEmpty: false } name)
                {
                    yield return (name.ExtractText(), same.ReadStringColumn(column).ExtractText());
                }
            }
        }
    }
}
