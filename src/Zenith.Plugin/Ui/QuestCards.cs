using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Core.Sources;
using Zenith.Game;
using Zenith.Services;
using Dalamud.Plugin.Services;

namespace Zenith.Ui;

/// <summary>Spec F58: the sheet of a quest, with what the plugin follows among its contents and rewards.</summary>
internal sealed class QuestCards(IDataManager data, GameDataCatalog catalog, IReadOnlyList<CollectibleTab> tabs, CollectibleTracker tracker)
{
    private static readonly HashSet<CollectibleKind> Followed =
    [
        CollectibleKind.Minion, CollectibleKind.Mount, CollectibleKind.TripleTriadCard, CollectibleKind.Emote, CollectibleKind.Hairstyle, CollectibleKind.Orchestrion,
        CollectibleKind.FashionAccessory, CollectibleKind.Facewear, CollectibleKind.Barding, CollectibleKind.Weapon, CollectibleKind.Tool, CollectibleKind.Armour,
        CollectibleKind.Dungeon, CollectibleKind.VariantDungeon, CollectibleKind.DeepDungeon, CollectibleKind.TreasureDungeon, CollectibleKind.Trial, CollectibleKind.Raid, CollectibleKind.AllianceRaid, CollectibleKind.Quest, // R-1133
    ];

    private readonly Lazy<Dictionary<(CollectibleKind Kind, uint Id), (CollectibleTab Tab, Collectible Item)>> followed = new(() =>
    {
        var result = new Dictionary<(CollectibleKind Kind, uint Id), (CollectibleTab Tab, Collectible Item)>();
        foreach (var tab in tabs.Where(t => Followed.Contains(t.Kind)))
        {
            foreach (var item in catalog.Collectibles[tab.Kind])
            {
                result.TryAdd((tab.Kind, item.Id), (tab, item));
                foreach (var variant in item.Variants)
                {
                    result.TryAdd((tab.Kind, variant), (tab, item));
                }
            }
        }

        return result;
    });

    /// <summary>R-1571: each line once.</summary>
    private static bool Gathered(CollectibleTab tab) => Fates.HasState(tab.Kind) && !Duties.Repeats(tab.Kind);

    private readonly Lazy<ILookup<uint, (CollectibleKind Kind, uint Id)>> unlockedBy = new(() => catalog.UnlockItems.ToLookup(u => u.Value, u => u.Key));

    private readonly Lazy<IReadOnlyDictionary<uint, IReadOnlyList<uint>>> rollsFrom = new(() => CraftRecipes.MadeFrom(catalog.Collectibles[CollectibleKind.Orchestrion]));

    private readonly Lazy<List<DutyRow>> duties = new(() => [.. catalog.DutyTabs.SelectMany(t => t.Catalog.Details.Values)]);

    /// <summary>R-1472.</summary>
    public void Prepare() => _ = (followed.Value, unlockedBy.Value, rollsFrom.Value, duties.Value);

    public OutfitView? Outfits { get; init; }

    /// <summary>R-1425: an item or an outfit that is only for the other gender, while the settings leave them out.</summary>
    public Func<uint, bool> LeavesOut { get; init; } = _ => false;

    public QuestCard? For(uint line)
    {
        var progress = tracker.QuestProgress;
        var id = catalog.Quests.VariantFor(line, progress?.Done, progress?.Company ?? 0);
        if (!catalog.Quests.Raw.Rows.TryGetValue(id, out var quest) || QuestFactsReader.Read(data, id) is not { } facts)
        {
            return null;
        }

        var questsFollowed = tabs.FirstOrDefault(t => t.Kind == CollectibleKind.Quest)?.Follows == true; // R-922
        var versions = catalog.Quests.Variants.GetValueOrDefault(line) ?? [id];
        return QuestInfo.Build(
            quest,
            facts with { Gains = [.. QuestOutfits.Group(facts.Gains, catalog.Sets, set => data.GetExcelSheet<Lumina.Excel.Sheets.Item>().GetRowOrDefault(set)?.Icon ?? 0).Where(g => g.Kind is not (QuestGainKind.Item or QuestGainKind.Outfit) || !LeavesOut(g.Id))] }, // R-1371, R-1425
            Quests.Needs(catalog.Quests.Graph, line, questsFollowed ? tracker.UnlockTest(CollectibleKind.Quest) : null, questsFollowed ? tracker.AvailableTest(CollectibleKind.Quest) : null, L.Language, tracker.QuestPossible, tracker.QuestGone), // R-567
            questsFollowed ? progress : null,
            [.. duties.Value.Where(d => !d.Prior && d.UnlockedBy != 0 && versions.Contains(d.UnlockedBy)).Select(Content)],
            instance => duties.Value.FirstOrDefault(d => !d.Public && d.Instance == instance) is { } duty ? Content(duty) : null,
            StateOf,
            L.Language);
    }

    private QuestContent Content(DutyRow duty)
        => new(Names.Capitalize(duty.Name) ?? string.Empty, duty.Icon, Duties.KindOf(duty) is { } kind ? State((kind, duty.Id)) : null);

    public QuestState? StateOf(QuestGain gain) => gain.Kind switch
    {
        QuestGainKind.Outfit => Outfits is { } outfits ? AreaCards.OutfitState(outfits, gain.Id) : null, // R-1371
        QuestGainKind.Emote => State((CollectibleKind.Emote, gain.Id)),
        QuestGainKind.Item => PortraitState(gain.Id) ?? OwnState(gain.Id) ?? CofferState(gain.Id), // R-1201, R-1601
        _ => null,
    };

    /// <summary>R-2151: the state of an item even when its tab is not followed, for the stars; not what a coffer holds.</summary>
    public QuestState? Passive(uint item) => PortraitState(item, true) ?? OwnState(item, true);

    /// <summary>R-2151: likewise.</summary>
    public Func<uint, bool>? Unlocks(CollectibleKind kind) => tracker.UnlockTest(kind);

    private QuestState? OwnState(uint item) => OwnState(item, false);

    /// <summary>What a tab says of an item, or of what it makes.</summary>
    private QuestState? OwnState(uint item, bool passive)
        => unlockedBy.Value[item].Select(k => State(k, passive)).FirstOrDefault(s => s is not null)
                              ?? State((CollectibleKind.Weapon, item), passive) ?? State((CollectibleKind.Tool, item), passive)
                              ?? State((CollectibleKind.Armour, item), passive) // R-629
                              ?? CraftRecipes.StateOf((rollsFrom.Value.GetValueOrDefault(item) ?? []).Select(roll => State((CollectibleKind.Orchestrion, roll), passive))); // R-1050

    /// <summary>R-1201: null for what is not a coffer, or holds nothing that is followed.</summary>
    public (int Owned, int Total)? OpenedOf(uint item)
        => catalog.Origins.Supplement.Containers.TryGetValue(item, out var contents) ? CraftRecipes.Opened(contents.Distinct().Where(i => !LeavesOut(i)).Select(OwnState)) : null;

    /// <summary>R-1601: whether an item was used, null when unknown.</summary>
    public Func<uint, bool?> Used { get; init; } = _ => null;

    /// <summary>R-1601: most of these items give no frame, so that no tab has what they give.</summary>
    private QuestState? PortraitState(uint item, bool passive = false)
    {
        return data.GetExcelSheet<Lumina.Excel.Sheets.Item>().GetRowOrDefault(item)?.ItemAction.ValueNullable?.Action.RowId == PortraitKits.Action
               && KitState(item, passive) is { } state && TabOf(new InfoTarget(InfoKind.Item, item)) is { } link
            ? new QuestState(state, L.T(state == RowStatus.Owned ? Text.Owned : Text.Missing), link) : null;
    }

    /// <summary>R-1634: whether a portrait item was used.</summary>
    public RowStatus? KitState(uint item, bool passive = false) => PortraitKits.StateOf(Used(item), passive || tabs.FirstOrDefault(t => t.Kind == CollectibleKind.PortraitFrame)?.Follows == true);

    private QuestState? CofferState(uint item)
        => OpenedOf(item) is { } opened && TabOf(new InfoTarget(InfoKind.Item, item)) is { } link
            ? new QuestState(CraftRecipes.StatusOf(opened), $"{opened.Owned} / {opened.Total}", link) : null;

    /// <summary>R-1321: a line of a tab, its name and its sources; null when no tab has it.</summary>
    public (string Name, IReadOnlyList<Core.Sources.SetSource> Sources)? Told(CollectibleKind kind, uint id)
        => tabs.FirstOrDefault(t => t.Kind == kind) is { } tab && tab.View.Entries.FirstOrDefault(e => e.Item.Id == id) is { } entry ? (tab.NameOf(entry.Item), entry.Sources) : null;

    /// <summary>R-1183: the lines of the collections whose source is one of these, by tab.</summary>
    public IReadOnlyList<(string Title, IReadOnlyList<QuestInfoRow> Rows)> ObtainedFrom(Func<CollectibleKind, CollectibleEntry, bool> given)
        => [.. tabs.Where(Gathered).Select(t => (Labels.Of(t.Kind), (IReadOnlyList<QuestInfoRow>)
            [.. t.View.Entries.Where(e => given(t.Kind, e) && !LeavesOut(t.ItemOf(e.Item.Id))).Select(e => new QuestInfoRow(string.Empty, t.NameOf(e.Item))
            {
                Icon = e.Item.Icon,
                ItemId = t.ItemOf(e.Item.Id),
                State = State((t.Kind, e.Item.Id)) ?? new QuestState(RowStatus.Unknown, string.Empty, new WishLink(t.Section, 0, t.NameOf(e.Item)) { Item = e.Item.Id }),
            })]))];

    /// <summary>R-1449.</summary>
    public IEnumerable<(CollectibleKind Kind, uint Id)> LinesFrom(Func<Core.Sources.SetSource, bool> source)
        => tabs.Where(Gathered).SelectMany(t => t.View.Entries.Where(e => e.Sources.Any(source)).Select(e => (t.Kind, e.Item.Id)));

    /// <summary>R-1430: the lines of the collections that an event gives, once for each event their sources name.</summary>
    public IEnumerable<(uint Event, (CollectibleKind Kind, uint Id) Line, uint Item)> FromEvents()
        => tabs.Where(Gathered).SelectMany(t => t.View.Entries.SelectMany(e => e.Sources.Where(s => s.Event != 0).Select(s => (s.Event, (t.Kind, e.Item.Id), t.ItemOf(e.Item.Id)))));

    /// <summary>R-1822: every source of the lines that an event gives.</summary>
    public IReadOnlyDictionary<(CollectibleKind, uint), IReadOnlyList<SetSource>> SourcesOfEvents()
        => tabs.Where(Gathered).SelectMany(t => t.View.Entries.Where(e => e.Sources.Any(s => s.Event != 0)).Select(e => (Line: (t.Kind, e.Item.Id), e.Sources))).DistinctBy(e => e.Line).ToDictionary(e => e.Line, e => e.Sources);

    /// <summary>R-725, R-770: what a page shows, in its tab; null when no tab has it.</summary>
    public WishLink? TabOf(InfoTarget page)
    {
        if (page.Kind == InfoKind.Outfit)
        {
            return new WishLink(Sections.Outfit, page.Id, null) { KeepsDetails = true }; // R-1464
        }

        (CollectibleKind Kind, uint Id)? OfItem(uint item) => catalog.ItemTabs.TryGetValue(item, out var line) ? line : null;
        var key = page.Kind switch
        {
            InfoKind.Duty or InfoKind.Sources or InfoKind.Area or InfoKind.Voyage or InfoKind.Event or InfoKind.AetherCurrent or InfoKind.HuntingLog or InfoKind.Standing or InfoKind.Job => (page.Tab, page.Id),
            InfoKind.Fate => (CollectibleKind.Fate, page.Id),
            InfoKind.Route or InfoKind.Node => null, // R-1901: not the item that has its number
            InfoKind.Recipe => (CollectibleKind.Craft, page.Id),
            InfoKind.Leve => (CollectibleKind.Leve, page.Id),
            InfoKind.Monster => (CollectibleKind.Monster, catalog.Monsters.Lines.GetValueOrDefault(page.Id)),
            InfoKind.Workshop => OfItem(data.GetExcelSheet<Lumina.Excel.Sheets.CompanyCraftSequence>().GetRowOrDefault(page.Id)?.ResultItem.RowId ?? 0),
            InfoKind.Prizes => (CollectibleKind.Npc, catalog.Origins.Games.TryGetValue(page.Id, out var game) ? catalog.Npcs.Lines.GetValueOrDefault(game.Npc) : 0), // R-1151
            InfoKind.Merchant => (CollectibleKind.Npc, catalog.Npcs.Lines.GetValueOrDefault(page.Id)), // R-1102
            _ => OfItem(page.Id),
        };
        return key is { } at
               && tabs.FirstOrDefault(t => t.Kind == at.Kind) is { } tab
               && catalog.Collectibles[at.Kind].FirstOrDefault(c => c.Id == at.Id || c.Variants.Contains(at.Id)) is { } shown
            ? new WishLink(tab.Section, 0, tab.NameOf(shown)) { Item = shown.Id, KeepsDetails = true }
            : null;
    }

    public QuestState? State((CollectibleKind Kind, uint Id) key) => State(key, false);

    private QuestState? State((CollectibleKind Kind, uint Id) key, bool passive)
    {
        if (!followed.Value.TryGetValue(key, out var found))
        {
            return null;
        }

        var (tab, item) = found;
        if (passive && !tab.Follows && tab.FollowsItem(item.Id) && tracker.UnlockTest(tab.Kind) is { } has) // the tab itself says nothing
        {
            return new QuestState(item.Variants.Prepend(item.Id).Any(has) ? RowStatus.Owned : RowStatus.Missing, string.Empty, new WishLink(tab.Section, 0, tab.NameOf(item)) { Item = item.Id });
        }

        if (!tab.Follows || !tab.FollowsItem(item.Id)) // R-1127
        {
            return new QuestState(RowStatus.Unknown, string.Empty, new WishLink(tab.Section, 0, tab.NameOf(item)) { Item = item.Id }); // R-922: only the way to it
        }

        var status = tracker.UnlockTest(tab.Kind) is null ? RowStatus.Unknown
            : tab.IsObtained(item.Id) ? RowStatus.Owned
            : tracker.AvailableTest(tab.Kind)?.Invoke(item.Id) == true ? RowStatus.Available
            : RowStatus.Missing;
        var text = status == RowStatus.Unknown ? "?" : L.T(DisplayRows.StatusLabel(tab.Kind, status, tab.Gone?.Invoke(item.Id) == true) ?? (status == RowStatus.Owned ? Text.Owned : Text.Missing));
        return new QuestState(status, text, new WishLink(tab.Section, 0, tab.NameOf(item)) { Item = item.Id });
    }
}
