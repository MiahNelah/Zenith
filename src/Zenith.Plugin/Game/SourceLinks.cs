using System.Globalization;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Core.Sources;
using Zenith.Services;
using Dalamud.Game;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace Zenith.Game;

/// <summary>R-1321: a source that is only told, and the page it is about.</summary>
internal sealed record ToldSource(SetSource Source)
{
    public uint Item { get; init; }

    public InfoTarget? Inside { get; init; }

    public uint Quest { get; init; }
}

/// <summary>Spec F129: finds in the game what the community's texts name, by the English names.</summary>
internal sealed class SourceLinks
{
    private const uint Gil = 1; // Item
    private const string Totem = "Whalaqee Totem"; // of the texts; each spell has its own
    private const string TotemStart = "Whalaqee ";
    private const string TotemEnd = " Totem";

    private const uint FirstHappening = 2_000_000; // the raids of Bozja that are not of the duty finder
    private const string ChocoboAbility = "Chocobo Ability - ";
    private const string BattleOf = "Battle of ";

    private IDataManager data; // both changed only by In
    private GameDataCatalog catalog;
    private readonly Dictionary<CollectibleKind, SourceMetadata> originals;
    private readonly SourceMetadata outfits; // R-1383
    private readonly Dictionary<string, uint> monsters;
    private ILookup<uint, uint>? beasts; // by line of the monsters
    private readonly Dictionary<string, uint> quests;
    private readonly Dictionary<string, uint> fates;
    private readonly Dictionary<string, uint> achievements;
    private readonly Dictionary<string, uint> items;
    private readonly Dictionary<uint, uint> totems; // by spell
    private readonly Dictionary<string, uint> people;
    private readonly Dictionary<string, uint> places;
    private readonly Dictionary<string, (DutyRow Duty, CollectibleKind Kind)> duties = new(StringComparer.Ordinal);
    private readonly Dictionary<string, uint> sectors = new(StringComparer.Ordinal); // by sea and letter
    private readonly IReadOnlyList<(string Name, uint Line)> flights;
    private readonly ILookup<string, (CollectibleKind Tab, AreaRow Zone)> zonesOf;

    public SourceLinks(IDataManager data, GameDataCatalog catalog)
    {
        this.data = data;
        this.catalog = catalog;
        var zones = new ZoneNames(data);
        originals = EmbeddedSources.Written.ToDictionary(k => k, k => zones.Locate(EmbeddedSources.Original(k)) is var read && k == CollectibleKind.Facewear
            ? read.Remap(i => catalog.FacewearStyleOfItem.TryGetValue(i, out var style) ? style : null) : read);
        outfits = zones.Locate(EmbeddedSources.OriginalOutfits);
        var wanted = originals.Values.Append(outfits).SelectMany(o => o.Sets.Values).SelectMany(s => s).SelectMany(Names).Select(CommunityTexts.Key).Where(k => k.Length > 0).ToHashSet(StringComparer.Ordinal);

        Dictionary<string, uint> Index(IEnumerable<(uint Id, string Name)> rows, Func<uint, bool>? better = null)
        {
            var found = new Dictionary<string, uint>(StringComparer.Ordinal);
            foreach (var (id, name) in rows)
            {
                if (name.Length > 0 && CommunityTexts.Key(name) is var key && wanted.Contains(key) && (!found.TryGetValue(key, out var former) || (better is not null && better(id) && !better(former))))
                {
                    found[key] = id;
                }
            }

            return found;
        }

        const ClientLanguage English = ClientLanguage.English;
        var spells = data.GetExcelSheet<Lumina.Excel.Sheets.Action>(English);
        var named = data.GetExcelSheet<Item>(English).Select(i => (i.RowId, Name: i.Name.ExtractText())).Where(i => i.Name.StartsWith(TotemStart, StringComparison.Ordinal) && i.Name.EndsWith(TotemEnd, StringComparison.Ordinal) && i.Name.Length > TotemStart.Length + TotemEnd.Length)
            .GroupBy(i => CommunityTexts.Key(i.Name[TotemStart.Length..^TotemEnd.Length])).ToDictionary(g => g.Key, g => g.First().RowId);
        totems = data.GetExcelSheet<AozAction>().Select(a => (a.RowId, Item: named.GetValueOrDefault(CommunityTexts.Key(spells.GetRowOrDefault(a.Action.RowId)?.Name.ExtractText() ?? string.Empty)))).Where(a => a.Item != 0).ToDictionary(a => a.RowId, a => a.Item);
        monsters = Index(data.GetExcelSheet<BNpcName>(English).Select(m => (m.RowId, m.Singular.ExtractText())), catalog.Monsters.Lines.ContainsKey);
        quests = Index(data.GetExcelSheet<Quest>(English).Select(q => (q.RowId, q.Name.ExtractText().TrimStart('\uE0BE', '\uE0BF', ' '))), q => catalog.Quests.LineOf(q) is not null);
        fates = Index(data.GetExcelSheet<Fate>(English).Select(f => (f.RowId, f.Name.ExtractText())), catalog.Fates.Details.ContainsKey);
        achievements = Index(data.GetExcelSheet<Achievement>(English).Select(a => (a.RowId, a.Name.ExtractText())));
        items = Index(data.GetExcelSheet<Item>(English).SelectMany(i => new[] { (i.RowId, i.Name.ExtractText()), (i.RowId, i.Plural.ExtractText()) }));
        people = Index(data.GetExcelSheet<ENpcResident>(English).Select(p => (p.RowId, p.Singular.ExtractText())), p => PersonRank(p) > 0);
        places = Index(data.GetExcelSheet<PlaceName>(English).Select(p => (p.RowId, p.Name.ExtractText())));
        foreach (var (kind, all) in catalog.DutyTabs)
        {
            foreach (var duty in all.Details.Values.Where(d => !string.IsNullOrWhiteSpace(d.EnglishName)))
            {
                duties.TryAdd(CommunityTexts.Key(duty.EnglishName!), (duty, kind));
            }
        }

        // R-1336: those of several versions or floors have no English name of their own.
        var contents = data.GetExcelSheet<ContentFinderCondition>(English);
        var happenings = data.GetExcelSheet<DynamicEvent>(English);
        foreach (var exact in new[] { true, false })
        {
            foreach (var (kind, all) in catalog.DutyTabs.Where(t => t.Kind != CollectibleKind.Trial))
            {
                foreach (var duty in all.Details.Values.Where(d => string.IsNullOrWhiteSpace(d.EnglishName)))
                {
                    var written = duty.Id > FirstHappening ? [happenings.GetRowOrDefault(duty.Id - FirstHappening)?.Name.ExtractText()] : duty.Contents.Append(duty.Id).Distinct().Select(c => contents.GetRowOrDefault(c)?.Name.ExtractText());
                    foreach (var name in written.OfType<string>().Select(n => (exact ? n : CommunityTexts.WithoutNote(n)).Trim()).Where(n => n.Length > 0))
                    {
                        duties.TryAdd(CommunityTexts.Key(name), (duty, kind));
                        if (name.LastIndexOf(BattleOf, StringComparison.OrdinalIgnoreCase) is >= 0 and var at)
                        {
                            duties.TryAdd(CommunityTexts.Key(name[(at + BattleOf.Length)..]), (duty, kind));
                        }
                    }
                }
            }
        }

        var seas = data.GetExcelSheet<SubmarineMap>(English);
        foreach (var sector in data.GetExcelSheet<SubmarineExploration>().Where(s => catalog.Voyages.Details.ContainsKey(s.RowId)))
        {
            sectors.TryAdd($"{CommunityTexts.Key(seas.GetRowOrDefault(sector.Map.RowId)?.Name.ExtractText() ?? string.Empty)} {sector.Location.ExtractText().Trim()}", sector.RowId);
        }

        flights = [.. data.GetExcelSheet<AirshipExplorationPoint>(English).Select(p => (p.Name.ExtractText().Trim(), Voyages.AirshipLine(p.RowId))).Where(p => p.Item1.Length > 0 && catalog.Voyages.Details.ContainsKey(p.Item2)).OrderByDescending(p => p.Item1.Length)];
        var territories = data.GetExcelSheet<TerritoryType>();
        zonesOf = catalog.Areas.SelectMany(a => a.Value.Details.Values.Select(z => (a.Key, z: z with { Name = territories.GetRowOrDefault(z.Id) is { } zone ? data.GetExcelSheet<PlaceName>(English).GetRowOrDefault(zone.PlaceName.RowId)?.Name.ExtractText() ?? z.Name : z.Name }))).ToLookup(a => a.z.Group, Core.Sources.SourceCategories.Comparer);
    }

    /// <summary>R-1483: the same links, told in another language.</summary>
    public SourceLinks In(IDataManager language, GameDataCatalog told)
    {
        var made = (SourceLinks)MemberwiseClone();
        (made.data, made.catalog) = (language, told);
        return made;
    }

    /// <summary>R-1383: the same for the known sources of an outfit.</summary>
    /// <param name="known">The ways to get its pieces.</param>
    public (IReadOnlyList<Origin> Ways, IReadOnlyList<ToldSource> Told) OfOutfit(uint set, IReadOnlyList<SetSource> sources, IReadOnlyList<Origin> known) => Of(null, set, outfits.For(set), sources, known);

    /// <summary>R-1321: what the game knows, and what is only told.</summary>
    /// <param name="sources">In the language of the game.</param>
    /// <param name="known">The ways the page already has.</param>
    public (IReadOnlyList<Origin> Ways, IReadOnlyList<ToldSource> Told) Of(CollectibleKind kind, uint id, IReadOnlyList<SetSource> sources, IReadOnlyList<Origin> known)
        => Of(kind, id, originals.GetValueOrDefault(kind)?.For(id) ?? [], sources, known);

    private (IReadOnlyList<Origin> Ways, IReadOnlyList<ToldSource> Told) Of(CollectibleKind? kind, uint id, IReadOnlyList<SetSource> english, IReadOnlyList<SetSource> sources, IReadOnlyList<Origin> known)
    {
        var paired = english.Count == sources.Count && english.Zip(sources).All(p => SourceCategories.Comparer.Equals(p.First.Category, p.Second.Category)); // the same list in another language
        var ways = new List<Origin>();
        var told = new List<ToldSource>();
        foreach (var (at, source) in sources.Index().Where(s => !SheetSources.Repeats(s.Item, known)))
        {
            var original = paired ? english[at] : source;
            if (IsPaid(original, known))
            {
                continue;
            }

            if (Find(original, source) is { } way)
            {
                ways.Add(way);
            }
            else
            {
                told.Add(About(kind, id, original, source));
            }
        }

        return (ways, told);
    }

    private static IEnumerable<string> Names(SetSource source)
    {
        var text = CommunityTexts.Read(source.Label);
        return [.. text.Cuts.SelectMany(c => new[] { c.Before, c.After, CommunityTexts.WithoutNote(c.Before) }), text.Fate ?? string.Empty, text.Quest ?? string.Empty, text.Goods ?? string.Empty, text.Sale?.Goods ?? string.Empty,
            CommunityTexts.FirstOf(source.Label), .. CommunityTexts.Several(text.Sale?.Seller ?? string.Empty), text.Sale?.Seller ?? string.Empty, .. text.Cuts.SelectMany(c => CommunityTexts.Several(c.Before)), .. text.Cuts.Take(1).SelectMany(c => CommunityTexts.Several(c.After))];
    }

    /// <summary>R-1336: a price that the ways of the item already have.</summary>
    private bool IsPaid(SetSource original, IReadOnlyList<Origin> known)
        => CommunityTexts.Read(original.Label) is { Noted: false } text && (text.Sale?.Goods ?? text.Goods) is { } goods && items.TryGetValue(CommunityTexts.Key(goods), out var paid)
            && known.Any(w => w.Kind is OriginKind.Exchange or OriginKind.Company && !w.SellerUnknown && w.Paid.Any(p => p.Item == paid));

    private int PersonRank(uint person) => !catalog.Npcs.Lines.TryGetValue(person, out var line) ? 0 : catalog.Npcs.Details[line].Matches.Count > 0 ? 2 : 1;

    private Origin? Find(SetSource original, SetSource shown)
    {
        var text = CommunityTexts.Read(original.Label);
        var category = original.Category.ToUpperInvariant();
        var level = text.Level == 0 ? null : text.Level.ToString(CultureInfo.InvariantCulture);
        var place = shown.Place ?? original.Place;
        switch (category)
        {
            case "QUEST":
                return quests.TryGetValue(CommunityTexts.Key(original.Label), out var number) && data.GetExcelSheet<Quest>().GetRowOrDefault(number) is { } quest
                    ? new Origin(OriginKind.Quest, quest.Name.ExtractText().TrimStart('\uE0BE', '\uE0BF', ' ')) { Icon = QuestIconReader.Of(quest), Quest = number, Second = quest.ClassJobLevel[0] is > 0 and var asked ? asked.ToString(CultureInfo.InvariantCulture) : null }
                    : null;
            case "DUNGEON" or "TRIAL" or "RAID" or "CHAOTIC RAID" or "V&C DUNGEON":
                foreach (var (before, after) in text.Cuts)
                {
                    if (DutyOf(after) is { } found)
                    {
                        return new Origin(OriginKind.Duty, Core.Collectibles.Names.Capitalize(found.Duty.Name) ?? string.Empty)
                        {
                            Icon = found.Duty.Icon, Inside = new InfoTarget(InfoKind.Duty, found.Duty.Id, found.Kind), Creature = before.Length > 0, Second = NameOf(before), Third = level,
                        };
                    }
                }

                return null;
            case "FATE":
                return fates.TryGetValue(CommunityTexts.Key(text.Fate ?? original.Label), out var fate) && data.GetExcelSheet<Fate>().GetRowOrDefault(fate) is { } row
                    ? new Origin(OriginKind.Fate, row.Name.ExtractText())
                    {
                        Inside = catalog.Fates.Details.ContainsKey(fate) ? new InfoTarget(InfoKind.Fate, fate) : null,
                        Icon = catalog.Fates.Details.GetValueOrDefault(fate)?.Icon ?? 0,
                        Place = catalog.Fates.Details.GetValueOrDefault(fate)?.Place ?? place,
                        Creature = text.Fate is not null && Before(text) is not null,
                        Second = NameOf(Before(text)) ?? place?.Zone ?? catalog.Fates.Details.GetValueOrDefault(fate)?.Zone,
                        Third = level,
                    }
                    : text is { Noted: false, Sale: { } price } ? Sold(price) : null;
            case "BLUE MAGE" or "BEASTMASTER" or "HUNTS":
                return text.Sale is { } sale ? Sold(sale) : Wild(text, place, level);
            default:
                return text is { Noted: false, Sale: { } other } ? Sold(other) : null; // R-1336
        }
    }

    /// <summary>The first version of a trial has no name of its own in the texts.</summary>
    private (DutyRow Duty, CollectibleKind Kind)? DutyOf(string english)
        => duties.TryGetValue(CommunityTexts.Key(english), out var found) || duties.TryGetValue(CommunityTexts.Key(english) + " (HARD)", out found) ? found : null;

    /// <summary>Something given to someone.</summary>
    private Origin? Sold((string Seller, int Count, string Goods) sale)
    {
        if (!people.TryGetValue(CommunityTexts.Key(sale.Seller), out var person) || !items.TryGetValue(CommunityTexts.Key(sale.Goods), out var paid) || data.GetExcelSheet<Item>().GetRowOrDefault(paid) is not { } item)
        {
            return null;
        }

        var count = $"{sale.Count.ToString(CultureInfo.InvariantCulture)}x";
        var name = Core.Collectibles.Names.Capitalize(item.Name.ExtractText()) ?? string.Empty;
        var seller = catalog.Origins.Merchant(person);
        var gil = paid == Gil;
        return new Origin(gil ? OriginKind.Shop : OriginKind.Exchange, gil ? sale.Count.ToString("N0", CultureInfo.CurrentCulture) : $"{count} {name}")
        {
            Icon = gil ? QuestInfo.GilIcon : item.Icon,
            Costs = [(gil ? string.Empty : name, (uint)sale.Count)],
            Paid = gil ? [] : [new PriceTag(paid, name, item.Icon, count)],
            Second = seller?.Name ?? Core.Collectibles.Names.Capitalize(data.GetExcelSheet<ENpcResident>().GetRowOrDefault(person)?.Singular.ExtractText()),
            Third = seller?.Zone,
            Place = seller?.Place,
            Seller = catalog.Npcs.Lines.ContainsKey(person) ? new InfoTarget(InfoKind.Merchant, person) : null,
        };
    }

    /// <summary>A monster of a zone.</summary>
    private Origin? Wild(CommunityText text, QuestPlace? place, string? level)
    {
        foreach (var (before, after) in text.Cuts.Skip(1))
        {
            if (before.Length == 0 || !places.TryGetValue(CommunityTexts.Key(after), out var zone))
            {
                continue;
            }

            var name = data.GetExcelSheet<PlaceName>().GetRowOrDefault(zone)?.Name.ExtractText();
            var line = monsters.TryGetValue(CommunityTexts.Key(CommunityTexts.WithoutNote(before)), out var monster) && catalog.Monsters.Lines.TryGetValue(monster, out var own) ? own : 0;
            return new Origin(OriginKind.Monster, NameOf(before) ?? before)
            {
                Creature = true,
                Second = place?.Zone ?? name,
                Third = level,
                Place = place ?? (line == 0 ? null : catalog.Monsters.Details[line].Zones.FirstOrDefault(z => string.Equals(z.Name, name, StringComparison.OrdinalIgnoreCase))?.Place),
                Inside = line == 0 ? null : new InfoTarget(InfoKind.Monster, monster),
            };
        }

        return null;
    }

    /// <summary>R-2452: the beasts that are caught from this line of the monsters.</summary>
    public IEnumerable<uint> BeastsOf(uint line) => (beasts ??= originals[CollectibleKind.Beast].Sets
        .SelectMany(b => b.Value.SelectMany(s => CommunityTexts.Read(s.Label).Cuts).Select(c => c.Before).Where(n => n.Length > 0)
            .Select(n => monsters.TryGetValue(CommunityTexts.Key(CommunityTexts.WithoutNote(n)), out var known) ? catalog.Monsters.Lines.GetValueOrDefault(known) : 0)
            .Where(l => l != 0).Distinct().Select(l => (Line: l, Beast: b.Key)))
        .ToLookup(b => b.Line, b => b.Beast))[line];

    /// <summary>A monster in the language of the game, as it is written when it is not found.</summary>
    private string? NameOf(string? english)
        => string.IsNullOrWhiteSpace(english) ? null
            : monsters.TryGetValue(CommunityTexts.Key(CommunityTexts.WithoutNote(english)), out var id) && data.GetExcelSheet<BNpcName>().GetRowOrDefault(id)?.Singular.ExtractText() is { Length: > 0 } name
                ? Core.Collectibles.Names.Capitalize(name.Replace("[a]", string.Empty, StringComparison.Ordinal).Replace("[p]", string.Empty, StringComparison.Ordinal)) // German endings
                : english;

    private static string? Before(CommunityText text) => text.Cuts.Skip(1).Select(c => c.Before).FirstOrDefault(b => b.Length > 0);

    /// <summary>What a text is about, when that is all the game knows.</summary>
    private ToldSource About(CollectibleKind? kind, uint id, SetSource original, SetSource shown)
    {
        var told = new ToldSource(shown);
        var text = CommunityTexts.Read(original.Label);
        if (SourceCategories.Comparer.Equals(original.Category, "Achievement"))
        {
            return achievements.TryGetValue(CommunityTexts.Key(original.Label), out var achievement) ? told with { Inside = new InfoTarget(InfoKind.Sources, achievement, CollectibleKind.Achievement) } : told with { Inside = PageOf(text, original) };
        }

        if (SourceCategories.Comparer.Equals(original.Category, "Dungeon"))
        {
            return text.Cuts.Select(c => DutyOf(CommunityTexts.WithoutNote(c.After))).FirstOrDefault(d => d is not null) is { } duty ? told with { Inside = new InfoTarget(InfoKind.Duty, duty.Duty.Id, duty.Kind) } : told; // the text says more
        }

        if (SourceCategories.Comparer.Equals(original.Category, "NPC"))
        {
            return text.Cuts.Select(c => c.Before.Length > 0 ? c.Before : c.After).Select(n => people.GetValueOrDefault(CommunityTexts.Key(n))).FirstOrDefault(p => PersonRank(p) == 2) is var person and not 0
                ? told with { Inside = new InfoTarget(InfoKind.Merchant, person) } : told;
        }

        if (original.Label.StartsWith(ChocoboAbility, StringComparison.OrdinalIgnoreCase) && BuddyOf(original.Label[ChocoboAbility.Length..].Trim()) is { } learned)
        {
            return told with { Source = shown with { Label = learned } };
        }

        return kind == CollectibleKind.BlueMagic && text.Cuts.Any(c => c.After == Totem) && totems.TryGetValue(id, out var item)
            ? told with { Item = item, Inside = new InfoTarget(InfoKind.Item, item) } : told with { Quest = QuestOf(text), Inside = PageOf(text, original) };
    }

    /// <summary>R-1338: the last ability of a discipline of the companion chocobo comes with a barding.</summary>
    private string? BuddyOf(string ability)
    {
        var english = data.GetExcelSheet<Lumina.Excel.Sheets.Action>(ClientLanguage.English);
        foreach (var skill in data.GetExcelSheet<BuddySkill>())
        {
            foreach (var (discipline, action) in new[] { (Text.BuddyDefender, skill.Defender.RowId), (Text.BuddyAttacker, skill.Attacker.RowId), (Text.BuddyHealer, skill.Healer.RowId) })
            {
                if (action != 0 && string.Equals(english.GetRowOrDefault(action)?.Name.ExtractText(), ability, StringComparison.OrdinalIgnoreCase))
                {
                    return Ui.L.F(Text.SheetBuddy, Ui.L.T(discipline), skill.BuddyLevel, data.GetExcelSheet<Lumina.Excel.Sheets.Action>().GetRowOrDefault(action)?.Name.ExtractText() ?? ability);
                }
            }
        }

        return null;
    }

    private uint QuestOf(CommunityText text) => text.Quest is { } name ? quests.GetValueOrDefault(CommunityTexts.Key(name)) : 0;

    /// <summary>R-1336: the most precise page the game has for a text: the event, the duty, who sells it, the quest, the FATE, the sector, the item, then the zone.</summary>
    private InfoTarget? PageOf(CommunityText text, SetSource original)
    {
        if (catalog.Events.Calendar.RunOf(original.Label) is not 0 and var run)
        {
            return catalog.Events.PageOf(run); // R-1370
        }

        var parts = text.Cuts.SelectMany(c => new[] { c.Before, c.After, CommunityTexts.WithoutNote(c.After) }).Concat(text.Cuts.Take(1).SelectMany(c => CommunityTexts.Several(c.After))).Where(p => p.Length > 0).Distinct().ToList();
        if (parts.Select(p => duties.TryGetValue(CommunityTexts.Key(p.Trim('*')), out var found) ? found : ((DutyRow Duty, CollectibleKind Kind)?)null).FirstOrDefault(d => d is not null) is { } duty)
        {
            return new InfoTarget(InfoKind.Duty, duty.Duty.Id, duty.Kind);
        }

        if (text.Cuts.Skip(1).SelectMany(c => CommunityTexts.Several(c.Before).Prepend(c.Before)).Select(n => people.GetValueOrDefault(CommunityTexts.Key(n))).FirstOrDefault(p => PersonRank(p) > 0) is var person and not 0)
        {
            return new InfoTarget(InfoKind.Merchant, person);
        }

        if (text.Fate is { } named && fates.TryGetValue(CommunityTexts.Key(named), out var fate) && catalog.Fates.Details.ContainsKey(fate))
        {
            return new InfoTarget(InfoKind.Fate, fate);
        }

        if (SourceCategories.Comparer.Equals(original.Category, "Voyages"))
        {
            return CommunityTexts.Sectors(original.Label).Select(s => sectors.GetValueOrDefault($"{CommunityTexts.Key(s.Sea)} {s.Sector}")).FirstOrDefault(s => s != 0) is var sector and not 0 ? Voyages.Page(sector)
                : flights.FirstOrDefault(f => original.Label.Contains(f.Name, StringComparison.OrdinalIgnoreCase)).Line is var flight and not 0 ? Voyages.Page(flight) : null;
        }

        var zones = zonesOf[original.Category].ToList();
        var here = zones.Where(z => Areas.Has(z.Zone, original, [.. zones.Select(a => a.Zone)])).ToList();
        InfoTarget? Zone() => here.Count == 0 ? null : new InfoTarget(InfoKind.Area, here[0].Zone.Id, here[0].Tab);
        if (here.Count < zones.Count && !CommunityTexts.Several(text.Cuts[0].After).Any(p => items.ContainsKey(CommunityTexts.Key(p))) && Zone() is { } told)
        {
            return told;
        }

        if (parts.Append(text.Goods ?? string.Empty).Append(text.Sale?.Goods ?? string.Empty).Append(CommunityTexts.FirstOf(original.Label)).Select(p => items.GetValueOrDefault(CommunityTexts.Key(p))).FirstOrDefault(i => i > Gil) is var item and not 0)
        {
            return new InfoTarget(InfoKind.Item, item);
        }

        return Zone();
    }
}
