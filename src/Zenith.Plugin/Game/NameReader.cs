using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Dalamud.Plugin.Services;
using Lumina.Data.Structs.Excel;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace Zenith.Game;

/// <summary>Spec R-1480: the names of the game's lines, by their numbers, in the languages asked for.</summary>
/// <param name="sheets">The game's sheets in each language.</param>
/// <param name="client">What has no name in this language is never shown: not read in the others.</param>
/// <param name="languages">R-1511: the client's is one of them.</param>
internal sealed class NameReader(Func<Language, IDataManager> sheets, Language client, IReadOnlyCollection<Language> languages, CancellationToken stop)
{
    /// <summary>Those whose numbers no line of a page has: all their texts. The first ones win when two have the same name.</summary>
    private static readonly string[] Others =
    [
        "ClassJob", "ClassJobCategory", "ItemUICategory", "JournalGenre", "JournalCategory", "JournalSection", "Race", "Tribe", "GrandCompany", "McGuffinUIData", "MonsterNote", "SubmarineExploration", "SubmarineMap",
        "AirshipExplorationPoint", "TripleTriadRule", "AchievementCategory", "AchievementKind", "LeveAssignmentType", "SpecialShop", "GilShop", "InclusionShop", "InclusionShopCategory",
        "CollectablesShop", "ContentType", "DynamicEvent", "WKSMissionUnit", "BeastTribe", "BeastReputationRank", "EventItem", "Glasses",
    ];

    /// <summary>The sheets whose first text is the name of the line; the others are never shown as names.</summary>
    private static readonly string[] Named = ["Fate", "Leve", "Achievement", "Emote", "Orchestrion", "TripleTriadCard", "BuddyEquip", "BannerFrame", "BannerBg", "BannerDecoration", "CharaCardBase", "CharaCardDecoration", "CharaCardHeader", "Adventure"];

    /// <param name="events">Their names in a language: not those of one sheet.</param>
    /// <param name="same">Lines of the tabs that are named by another one: a recipe by its item.</param>
    public NameTable Load(Func<Language, IDataManager, EventCatalog> events, IEnumerable<(NameKey Line, NameKey Named)> same) => new(client, Lines(events), same);

    private IEnumerable<NameLine> Lines(Func<Language, IDataManager, EventCatalog> events)
    {
        var calendars = languages.ToDictionary(l => l, l => events(l, sheets(l)).Lines);
        return calendars[client].Keys.Order().Select(id => new NameLine(new NameKey(NameKeys.Event, id), Make(l => calendars[l].GetValueOrDefault(id)?.Name)))
            .Concat(Of<TerritoryType>(NameKeys.Zone, (t, _) => t.PlaceName.ValueNullable?.Name.ExtractText())) // the zones before the places of the same name
            .Concat(Texts("PlaceName", 1))
            .Concat(Of<ContentFinderCondition>(NameKeys.Duty, (d, _) => d.Name.ExtractText()))
            .Concat(Named.SelectMany(n => Texts(n, 1)))
            .Concat(Of<GlassesStyle>("GlassesStyle", (g, _) => g.Name.ExtractText()))
            .Concat(Of<Title>("Title", (t, _) => Titles.Name(t.Masculine.ExtractText(), t.Feminine.ExtractText())))
            .Concat(Of<Title>("Title", (t, _) => t.Masculine.ExtractText(), column: 1))
            .Concat(Of<Title>("Title", (t, _) => t.Feminine.ExtractText(), column: 2))
            .Concat(Of<Companion>(NameKeys.Minion, (c, l) => Name(c.Singular.ExtractText(), c.Pronoun, l)))
            .Concat(Of<Mount>(NameKeys.Mount, (m, l) => Name(m.Singular.ExtractText(), m.Pronoun, l)))
            .Concat(Of<Ornament>(NameKeys.Accessory, (o, l) => Name(o.Singular.ExtractText(), o.Pronoun, l)))
            .Concat(Of<Lumina.Excel.Sheets.Action>("Action", (a, _) => a.IsPlayerAction ? a.Name.ExtractText() : null)) // not those of the monsters
            .Concat(Of<Pet>("Pet", (p, _) => p.Name.ExtractText()))
            .Concat(Of<AozAction>(NameKeys.Spell, (a, _) => a.Action.ValueNullable?.Name.ExtractText()))
            .Concat(Of<McGuffin>(NameKeys.Memento, (m, _) => m.UIData.RowId == 0 ? null : m.UIData.ValueNullable?.Name.ExtractText()))
            .Concat(Hairstyles())
            .Concat(Others.SelectMany(n => Texts(n, int.MaxValue)))
            .Concat(Of<Quest>(NameKeys.Quest, (q, _) => q.Name.ExtractText()))
            .Concat(Of<Item>(NameKeys.Item, (i, _) => i.Name.ExtractText())) // the last: an item is nearly always told by its number
            .Concat(Of<ENpcResident>(NameKeys.Person, (n, l) => Name(n.Singular.ExtractText(), n.Pronoun, l), true))
            .Concat(Of<ENpcResident>(NameKeys.Person, (n, _) => n.Title.ExtractText(), true, 1))
            .Concat(Of<BNpcName>(NameKeys.Monster, (n, l) => Name(n.Singular.ExtractText(), n.Pronoun, l), true));
    }

    private LanguageNames Make(Func<Language, string?> name)
    {
        string? In(Language language) => languages.Contains(language) ? name(language) : null;
        return new(In(Language.English), In(Language.French), In(Language.German), In(Language.Japanese));
    }

    private static string Name(string text, int gender, Language language) => language == Language.German ? NameTable.German(text, gender) : text;

    /// <summary>R-141: the item that gives it, by the link of its tab.</summary>
    private IEnumerable<NameLine> Hairstyles()
    {
        var links = sheets(client).GetExcelSheet<CharaMakeCustomize>().Where(c => c.UnlockLink != 0).GroupBy(c => (uint)c.UnlockLink)
            .Select(g => (Link: g.Key, Item: g.Select(c => c.HintItem.RowId).FirstOrDefault(i => i != 0))).Where(h => h.Item != 0);
        var items = languages.ToDictionary(l => l, l => sheets(l).GetExcelSheet<Item>());
        return links.Select(h => new NameLine(new NameKey(NameKeys.Hairstyle, h.Link), Make(l => items[l].GetRowOrDefault(h.Item)?.Name.ExtractText() is { } name ? ItemTitle.Extract(name) : null)));
    }

    private IEnumerable<NameLine> Of<T>(string sheet, Func<T, Language, string?> name, bool person = false, int column = 0)
        where T : struct, IExcelRow<T>
    {
        stop.ThrowIfCancellationRequested();
        var read = languages.ToDictionary(l => l, l => sheets(l).GetExcelSheet<T>());
        foreach (var row in read[client])
        {
            if (name(row, client) is { Length: > 0 } own)
            {
                yield return new NameLine(new NameKey(sheet, row.RowId, column), Make(l => l == client ? own : read[l].GetRowOrDefault(row.RowId) is { } same ? name(same, l) : null), person);
            }
        }
    }

    /// <param name="count">How many texts of each line, from the first.</param>
    private IEnumerable<NameLine> Texts(string sheet, int count)
    {
        stop.ThrowIfCancellationRequested();
        if (!sheets(client).Excel.SheetNames.Contains(sheet))
        {
            yield break;
        }

        var read = languages.ToDictionary(l => l, l => sheets(l).GetExcelSheet<RawRow>(null, sheet));
        int[] columns = [.. read[client].Columns.Select((c, i) => (c.Type, i)).Where(c => c.Type == ExcelColumnDataType.String).Select(c => c.i).Take(count)];
        foreach (var row in read[client])
        {
            for (var at = 0; at < columns.Length; at++)
            {
                var column = columns[at];
                if (row.ReadStringColumn(column) is { IsEmpty: false } own)
                {
                    var text = own.ExtractText();
                    yield return new NameLine(new NameKey(sheet, row.RowId, at), Make(l => l == client ? text : read[l].GetRowOrDefault(row.RowId)?.ReadStringColumn(column).ExtractText()));
                }
            }
        }
    }
}
