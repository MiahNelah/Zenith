using Zenith.Core.Collectibles;
using Zenith.Core.Outfits;
using Zenith.Core.Overview;
using Zenith.Game;
using Zenith.Services;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace Zenith.Ui;

/// <summary>Spec F92: what the player does not want to see yet.</summary>
internal sealed class SpoilerGuard(IDataManager data, GameDataCatalog catalog, CollectibleTracker tracker, UiContext ui, EpicProgress epic, Func<IReadOnlyList<CollectibleTab>> tabs)
{
    private readonly Lazy<ExpansionRanges> ranges = new(EmbeddedSources.LoadExpansions);
    private readonly Dictionary<string, Dictionary<string, uint>> names = new(StringComparer.Ordinal); // by section, for the links by name
    private readonly Dictionary<(CollectibleKind, uint), bool> lines = [];
    private readonly Dictionary<string, string> texts = new(StringComparer.Ordinal);
    private int known;
    private StoryProgress? story;
    private List<string> zones = []; // hidden ones

    private SpoilerRules Rules => ui.Config.Spoilers;

    public bool Remove => Rules.Remove;

    /// <summary>Changes with what is hidden; 0 while nothing is.</summary>
    public int Version => Rules.Any ? HashCode.Combine(tracker.Version, ui.SpoilerVersion, ui.WishlistVersion, 1) : 0;

    /// <summary>R-932: false when nothing is hidden, without character included.</summary>
    private bool Active()
    {
        if (!Rules.Any)
        {
            return false;
        }

        if (known != Version)
        {
            known = Version;
            lines.Clear();
            texts.Clear();
            story = tracker.QuestProgress is { } progress && tracker.AvailableTest(CollectibleKind.Quest) is { } available
                ? epic.Simulation?.Story ?? new StoryProgress(Spoilers.Reached(catalog.Quests.Raw.Rows.Values, progress.Done, available), progress.LevelOf([]))
                : null;
            zones = HiddenZones();
        }

        return story is not null;
    }

    private CollectibleTab? TabOf(CollectibleKind kind) => tabs().FirstOrDefault(t => t.Kind == kind);

    /// <summary>R-930: a line of a tab.</summary>
    public bool Hides(CollectibleTab tab, uint id)
    {
        if (!Active())
        {
            return false;
        }

        if (!lines.TryGetValue((tab.Kind, id), out var hidden))
        {
            lines[(tab.Kind, id)] = hidden = Compute(tab, id);
        }

        return hidden;
    }

    private bool Compute(CollectibleTab tab, uint id)
    {
        var owned = tracker.UnlockTest(tab.Kind)?.Invoke(id) == true;
        if ((owned && epic.Simulation is null) || ui.IsWished(tab.WishSection(id), id))
        {
            return false;
        }

        var item = tab.ItemOf(id);
        var activity = tab.Kind == CollectibleKind.Quest || Duties.IsDuty(tab.Kind);
        var locked = activity && tracker.AvailableTest(tab.Kind)?.Invoke(id) == false
                     && !(tab.Kind == CollectibleKind.Quest && catalog.Quests.Raw.Rows.TryGetValue(id, out var quest) && quest.Event); // never told available
        var subject = new SpoilerSubject(tab.Kind, owned, locked, tab.ExpansionOf(id) ?? (item == 0 ? null : ranges.Value.Of(item)), LevelOf(item));
        return Spoilers.Hidden(Rules, story, epic.Simulation?.Tell(subject, QuestOf(tab, id)) ?? subject);
    }

    /// <summary>R-947: the line itself, or the quest that opens a duty; 0 for none.</summary>
    private uint QuestOf(CollectibleTab tab, uint id)
        => tab.Kind == CollectibleKind.Quest ? id
            : tab.Duties.TryGetValue(id, out var duty) && duty.Quest != 0 ? catalog.Quests.LineOf(duty.Quest)?.Id ?? duty.Quest : 0;

    /// <summary>R-930: the level to wear an item, 0 when it is not worn.</summary>
    private int LevelOf(uint item)
        => item != 0 && Rules.Levels && data.GetExcelSheet<Item>().GetRowOrDefault(item) is { EquipSlotCategory.RowId: not 0 } worn ? worn.LevelEquip : 0;

    /// <summary>R-944.</summary>
    public bool HidesExpansion(int expansion) => Active() && Rules.Expansions && expansion > story!.Expansion;

    /// <summary>The line of its tab, else what the game says of it.</summary>
    public bool HidesItem(uint item)
    {
        if (item == 0 || !Active())
        {
            return false;
        }

        return catalog.ItemTabs.TryGetValue(item, out var line) && TabOf(line.Kind) is { } tab
            ? Hides(tab, line.Id)
            : Spoilers.Hidden(Rules, story, new SpoilerSubject(null, false, false, ranges.Value.Of(item), LevelOf(item)));
    }

    /// <summary>R-1951: the line of a tab, by its section.</summary>
    public bool HidesLine(WishLink link) => Active() && tabs().FirstOrDefault(t => t.Section == link.Section) is { } tab && Hides(tab, link.Item);

    /// <param name="id">A version of the quest or the line that shows it.</param>
    public bool HidesQuest(uint id)
        => Active() && TabOf(CollectibleKind.Quest) is { } tab && Hides(tab, catalog.Quests.LineOf(id)?.Id ?? id);

    /// <summary>R-934: neither a set with an obtained piece, nor a wished one.</summary>
    public bool Hides(SetEntry set, int? expansion)
    {
        if (!Active() || (set.Progress.Acquired > 0 && epic.Simulation is null) || set.Set.Pieces.Any(p => ui.IsWished(Sections.OutfitPiece, p.ItemId)))
        {
            return false;
        }

        var subject = new SpoilerSubject(
            null, set.Progress.Acquired > 0, false, expansion ?? ranges.Value.Of(set.Set.SetId), set.Set.Pieces.Select(p => LevelOf(p.ItemId)).DefaultIfEmpty(0).Max());
        return Spoilers.Hidden(Rules, story, epic.Simulation?.Tell(subject, 0) ?? subject); // R-947
    }

    /// <summary>R-935.</summary>
    public bool Hides(QuestPlace? place)
        => place is not null && Active() && ZoneHidden(place.Territory, data.GetExcelSheet<TerritoryType>().GetRowOrDefault(place.Territory)?.ExVersion.RowId);

    private bool ZoneHidden(uint zone, uint? expansion)
    {
        bool? visited = tracker.VisitedZones.TryGetValue(zone, out var known) ? known : null;
        return Spoilers.PlaceHidden(Rules, story, (int?)expansion, epic.Simulation is { } simulated ? simulated.Visited((int?)expansion, visited) : visited); // R-947
    }

    /// <summary>R-935: the longest first, a name may contain another one.</summary>
    private List<string> HiddenZones()
    {
        if (story is null || !(Rules.Maps || Rules.Expansions))
        {
            return [];
        }

        var sheet = data.GetExcelSheet<TerritoryType>();
        var all = tracker.VisitedZones.Keys.Select(sheet.GetRowOrDefault).OfType<TerritoryType>()
            .Select(z => (Name: z.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty, Hidden: ZoneHidden(z.RowId, z.ExVersion.RowId))).Where(z => z.Name.Length > 0).ToList();
        return [.. all.Where(z => z.Hidden).Select(z => z.Name).Except(all.Where(z => !z.Hidden).Select(z => z.Name)).OrderByDescending(n => n.Length)];
    }

    /// <summary>R-935: the names of the hidden zones left out of a text.</summary>
    private string Told(string text)
    {
        if (text.Length == 0 || zones.Count == 0)
        {
            return text;
        }

        if (!texts.TryGetValue(text, out var told))
        {
            texts[text] = told = zones.Aggregate(text, (t, zone) => t.Replace(zone, Spoilers.Mask, StringComparison.Ordinal));
        }

        return told;
    }

    /// <summary>R-933, R-935: the lines of a tab.</summary>
    /// <param name="relics">Lines of several stages: hidden when all their stages are.</param>
    public IReadOnlyList<ItemRow> Lines(CollectibleTab tab, IReadOnlyList<ItemRow> rows, bool searching, bool relics = false)
    {
        if (!Active())
        {
            return rows;
        }

        var stages = relics ? tab.Lines.ToDictionary(l => l.Stages[0], l => l.Stages) : [];
        var shown = Spoilers.Apply(rows, id => stages.TryGetValue(id, out var all) ? all.All(s => Hides(tab, s)) : Hides(tab, id), Remove || searching);
        return zones.Count == 0 ? shown : [.. shown.Select(r => r.IsHeader || r.Masked || r.Cells.Count == 0 ? r : r with { Cells = [.. r.Cells.Select(Told)] })];
    }

    /// <summary>R-934: the lines of a page.</summary>
    public IReadOnlyList<QuestInfoRow> Page(IReadOnlyList<QuestInfoRow> rows)
        => !Active() ? rows : [.. rows.Select(r => r is { IsHeader: true, Inside: { } page } && Hides(page) ? Spoilers.MaskedHeading(r) : !r.IsHeader && Hides(r) ? Spoilers.Masked(r) : Spoilers.WithText(Hides(r.Place) ? WithoutPlace(r) : r, Told)).Select(WithTags)];

    /// <summary>R-934, R-1170: nor the name of what is to be given.</summary>
    private QuestInfoRow WithTags(QuestInfoRow row)
        => row.Cells?.Any(c => c.Tags.Any(t => HidesItem(t.Item))) != true ? row
            : row with { Cells = [.. row.Cells.Select(c => c with { Tags = [.. c.Tags.Select(t => HidesItem(t.Item) ? t with { Item = 0, Name = Spoilers.Mask } : t)] })] };

    /// <summary>R-1031: nor the page of who is there.</summary>
    private static QuestInfoRow WithoutPlace(QuestInfoRow row) => Spoilers.WithoutPlace(row) with { Inside = row.Inside is { Kind: InfoKind.Merchant } ? null : row.Inside };

    /// <summary>R-993: the ways to get an item.</summary>
    public IReadOnlyList<Origin> Ways(IReadOnlyList<Origin> ways)
    {
        return !Active() ? ways : [.. ways.Select(Shown)];

        Origin Shown(Origin way)
        {
            if ((way.Quest != 0 && HidesQuest(way.Quest)) || (way.Inside is { } page && Hides(page)))
            {
                return new Origin(way.Kind, Spoilers.Mask);
            }

            var hidden = Hides(way.Place);
            string Clean(string text) => Told(hidden && way.Place?.Zone is { Length: > 0 } zone ? text.Replace(zone, Spoilers.Mask, StringComparison.Ordinal) : text);
            return way with { Text = Clean(way.Text), Second = way.Second is { } second ? Clean(second) : null, Third = way.Third is { } third ? Clean(third) : null, Place = hidden ? null : way.Place, Seller = hidden ? null : way.Seller };
        }
    }

    private bool Hides(QuestInfoRow row)
        => (row.Quest != 0 && HidesQuest(row.Quest)) || HidesItem(row.ItemId) || (row.Inside is { } page && Hides(page)) || (row.State is { } state && Hides(state.Link));

    private bool Hides(InfoTarget page)
    {
        bool Line(CollectibleKind kind, uint id) => TabOf(kind) is { } tab && Hides(tab, id);
        return page.Kind switch
        {
            InfoKind.Duty or InfoKind.Sources or InfoKind.Area or InfoKind.Voyage or InfoKind.Event or InfoKind.AetherCurrent or InfoKind.HuntingLog or InfoKind.Standing or InfoKind.Job => Line(page.Tab, page.Id),
            InfoKind.Fate => Line(CollectibleKind.Fate, page.Id),
            InfoKind.Route => catalog.VariantDungeons.Details.Values.FirstOrDefault(d => d.Routes.Any(r => r.Id == page.Id)) is { } dungeon && Line(CollectibleKind.VariantDungeon, dungeon.Id), // R-1901
            InfoKind.Recipe => Line(CollectibleKind.Craft, page.Id),
            InfoKind.Leve => Line(CollectibleKind.Leve, page.Id),
            InfoKind.Monster => catalog.Monsters.Lines.TryGetValue(page.Id, out var line) && Line(CollectibleKind.Monster, line),
            InfoKind.Node => false, // R-2454: it is under the eyes of the player
            InfoKind.Workshop => HidesItem(data.GetExcelSheet<CompanyCraftSequence>().GetRowOrDefault(page.Id)?.ResultItem.RowId ?? 0),
            InfoKind.Prizes => catalog.Origins.Games.TryGetValue(page.Id, out var game) && Hides(new InfoTarget(InfoKind.Merchant, game.Npc)),
            InfoKind.Merchant => catalog.Npcs.Lines.TryGetValue(page.Id, out var person) && Line(CollectibleKind.Npc, person), // R-1102; his place too (R-1031)
            _ => HidesItem(page.Id),
        };
    }

    /// <summary>A link leads to a name.</summary>
    private bool Hides(WishLink link)
    {
        if (link.Search is not { } name || tabs().FirstOrDefault(t => t.Section == link.Section) is not { } tab)
        {
            return false;
        }

        if (link.Item != 0) // R-1040
        {
            return Hides(tab, link.Item);
        }

        if (!names.TryGetValue(link.Section, out var ids))
        {
            names[link.Section] = ids = tab.View.Entries.GroupBy(e => tab.NameOf(e.Item), e => e.Item.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        }

        return ids.TryGetValue(name, out var id) && Hides(tab, id);
    }

    /// <summary>R-934.</summary>
    public ChainView? Chain(ChainView? view)
        => view is null || !Active() ? view
            : new ChainView([.. Spoilers.Chain(view, HidesQuest, Rules.Quests || Rules.Expansions).Rows.Select(r => r with { Detail = Told(r.Detail) })]);

    /// <summary>R-934: the sheet of a hidden quest is empty.</summary>
    public QuestCard? Card(uint quest, QuestCard? card)
        => card is null || !Active() ? card : HidesQuest(quest) ? new QuestCard([], null) : card with { Rows = Page(card.Rows), Place = Hides(card.Place) ? null : card.Place };
}
