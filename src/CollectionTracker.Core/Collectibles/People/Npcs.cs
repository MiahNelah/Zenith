using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-1101: what a person is for, in the order of the sources.</summary>
[Flags]
public enum NpcRoles
{
    None = 0,
    Merchant = 1,
    Quests = 2,
    Cards = 4,
    Leves = 8,
    Deliveries = 16,
    Travel = 32,
}

public sealed record NpcQuest(uint Id, string Name, int Level, uint Icon = 0)
{
    /// <summary>R-1234: who gives it, known for the zones of the side contents only.</summary>
    public QuestPlace? Place { get; init; }
}

/// <summary>R-1130: what tells two people of the same name apart. <see cref="Proper"/>: the name of one person; <see cref="Model"/>: 0 for the body of a character.</summary>
/// <param name="People">Race, gender and tribe, null when the body is not one of the characters'.</param>
/// <param name="Look">The whole face and figure.</param>
public sealed record NpcBody(bool Proper, uint Model, string? People, string? Look);

/// <summary>R-1131: a zone where the person is.</summary>
public sealed record NpcPlace(string Zone, string? Region, int? Expansion, QuestPlace? Place);

/// <summary>R-1135: a Triple Triad match. <see cref="Start"/>, <see cref="End"/>: minutes of an Eorzean day, equal when there is no limit.</summary>
public sealed record CardMatch(int Fee, IReadOnlyList<string> Rules, bool Regional, int Start = 0, int End = 0)
{
    /// <summary>R-1137: minutes on Earth.</summary>
    public const double Notice = 10;

    public IReadOnlyList<NpcQuest> Quests { get; init; } = [];

    public HoursState At(int minute, double notice = Notice) => EorzeaClock.StateAt(minute, Start, End, notice);
}

/// <summary>R-1100: an ENpcResident row. <see cref="Zone"/>: null when the files do not place the person.</summary>
public sealed record NpcRow(uint Id, string? Name)
{
    public string? Title { get; init; }

    public string? Zone { get; init; }

    public string? Region { get; init; }

    public int? Expansion { get; init; }

    public QuestPlace? Place { get; init; }

    public NpcRoles Roles { get; init; }

    /// <summary>The race and the tribe.</summary>
    public string? People { get; init; }

    public IReadOnlyList<NpcQuest> Quests { get; init; } = [];

    /// <summary>The items a Triple Triad opponent may give.</summary>
    public IReadOnlyList<uint> Cards { get; init; } = [];

    /// <summary>R-1135.</summary>
    public IReadOnlyList<CardMatch> Matches { get; init; } = [];

    /// <summary>R-1132: sells for gil, or for something else.</summary>
    public bool Sells { get; init; }

    public bool Exchanges { get; init; }

    /// <summary>R-1200: keeps a game of chance.</summary>
    public bool Prizes { get; init; }

    /// <summary>R-1130; null when the files say nothing.</summary>
    public NpcBody? Body { get; init; }

    /// <summary>R-1131: every zone of the line, the first expansions first.</summary>
    public IReadOnlyList<NpcPlace> Places { get => field ?? (string.IsNullOrWhiteSpace(Zone) ? [] : [new NpcPlace(Zone.Trim(), Region, Expansion, Place)]); init; }

    /// <summary>Every row of the line.</summary>
    public IReadOnlyList<uint> Ids { get; init; } = [Id];
}

/// <summary><see cref="Lines"/>: an ENpcResident row → its line.</summary>
public sealed record NpcCatalog(
    IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyDictionary<uint, string> Patches, IReadOnlyList<Facet> Facets,
    IReadOnlyDictionary<uint, NpcRow> Details, IReadOnlyDictionary<uint, uint> Lines);

/// <summary>Spec F108.</summary>
public static class Npcs
{
    public const string Known = "Npc Known";
    public const string NameOnly = "Npc Name Only";

    private static readonly (NpcRoles Role, string Key, Text Label)[] Kinds =
    [
        (NpcRoles.Merchant, "Npc Merchant", Text.OriginShop),
        (NpcRoles.Quests, "Npc Quests", Text.NpcQuests),
        (NpcRoles.Cards, "Npc Cards", Text.TabCards),
        (NpcRoles.Leves, "Npc Leves", Text.TabLeves),
        (NpcRoles.Deliveries, "Npc Deliveries", Text.NpcDeliveries),
        (NpcRoles.Travel, "Npc Travel", Text.NpcTravel),
    ];

    /// <summary>R-1101: the sources, in their order.</summary>
    public static IReadOnlyDictionary<string, Text> Labels { get; } = new Dictionary<string, Text>(
        [.. Kinds.Select(k => KeyValuePair.Create(k.Key, k.Label)), KeyValuePair.Create(Known, Text.NpcOther), KeyValuePair.Create(NameOnly, Text.MonsterNameOnly)]);

    public const string GoodsFacet = "npc.goods";
    public const string ExchangesFacet = "npc.exchanges";
    public const string QuestsFacet = "npc.quests";
    public const string CardsFacet = "npc.cards";
    public const string PrizesFacet = "npc.prizes";

    /// <summary>R-1132.</summary>
    internal static IReadOnlyList<string> Columns { get; } = [GoodsFacet, ExchangesFacet, QuestsFacet, CardsFacet, PrizesFacet];

    private static string Clean(string? text) => text?.Trim() ?? string.Empty;

    private static string Fold(string? text) => Clean(text).ToUpperInvariant();

    /// <summary>R-1130: the same for every number of a person; never the name alone, unless there is nothing else to know.</summary>
    private static (string Name, string Who) KeyOf(NpcRow person)
    {
        var name = Fold(person.Name);
        return person.Body switch
        {
            { Proper: true, People: { } people } when name.Any(char.IsLetter) => (name, $"people {people}"),
            { Proper: true, Model: not 0 and var model } when name.Any(char.IsLetter) => (name, $"model {model}"),
            { People: not null, Look: { } look } => (name, $"look {look}"),
            _ when !string.IsNullOrWhiteSpace(person.Zone) => (name, $"zone {person.Body?.Model ?? 0} {Fold(person.Zone)}"),
            { Model: not 0 and var body } => (name, $"unplaced {body}"),
            _ => (name, person.Roles == NpcRoles.None ? string.Empty : $"alone {person.Id}"),
        };
    }

    /// <summary>R-1130: one line per person.</summary>
    public static NpcCatalog Build(IEnumerable<NpcRow> people, Language language)
    {
        ArgumentNullException.ThrowIfNull(people);
        var lineOf = new Dictionary<uint, uint>();
        var lines = new List<NpcRow>();
        foreach (var same in people.Where(p => p.Id != 0 && Clean(p.Name).Length > 0).DistinctBy(p => p.Id).OrderBy(p => p.Id).GroupBy(KeyOf))
        {
            var line = Merged([.. same]);
            foreach (var id in line.Ids)
            {
                lineOf[id] = line.Id;
            }

            lines.Add(line);
        }

        var ordered = lines.OrderBy(n => Clean(n.Name), StringComparer.CurrentCultureIgnoreCase).ThenBy(n => n.Expansion ?? int.MaxValue).ThenBy(n => n.Id).ToList();
        var kinds = ordered.ToDictionary(n => n.Id, n => (IReadOnlyList<string>)[.. KindsOf(n)]);
        return new NpcCatalog(
            [.. ordered.Select((n, i) => new RawCollectible(n.Id, n.Name, 0, i + 1))],
            new SourceMetadata(ordered.ToDictionary(n => n.Id, n => (IReadOnlyList<SetSource>)
                [.. kinds[n.Id].Select((k, i) => new SetSource(k, i == 0 ? PlaceText(n) : string.Empty) { Place = n.Place, Facts = new SourceFacts { Place = PlaceText(n), Type = Clean(n.Title) } })])),
            ordered.Where(n => n.Expansion is >= 0).ToDictionary(n => n.Id, n => Expansions.Patch(n.Expansion!.Value)),
            [
                FacetBuilder.Region([.. ordered.SelectMany(n => n.Places.Count == 0 ? [(n.Id, (string?)null, (int?)null)] : n.Places.Select(p => (n.Id, p.Region, p.Expansion)))]),
                new Facet(FacetBuilder.TypeFacet, Text.FacetType, [.. Labels.Select(l => new FacetOption(l.Key, Loc.Get(language, l.Value)))], kinds) { GroupOnly = true },
                Has(GoodsFacet, Text.NpcGoods, ordered, n => n.Sells, language), // R-1132
                Has(ExchangesFacet, Text.NpcExchanges, ordered, n => n.Exchanges, language),
                Has(QuestsFacet, Text.TabQuests, ordered, n => n.Quests.Count > 0, language),
                Has(CardsFacet, Text.NpcCards, ordered, n => n.Cards.Count > 0, language),
                Has(PrizesFacet, Text.PagePrizes, ordered, n => n.Prizes, language), // R-1200
            ],
            ordered.ToDictionary(n => n.Id),
            lineOf);
    }

    /// <summary>R-1131: all that is known of a person; the number is that of the first who does something.</summary>
    private static NpcRow Merged(IReadOnlyList<NpcRow> group)
    {
        if (group.Count == 1)
        {
            return group[0];
        }

        var first = group.FirstOrDefault(p => p.Roles != NpcRoles.None) ?? group[0];
        NpcPlace[] places =
        [
            .. group.OrderBy(p => p.Roles == NpcRoles.None).SelectMany(p => p.Places).GroupBy(p => Fold(p.Zone), StringComparer.Ordinal)
                .Select(same => same.FirstOrDefault(p => p.Place is not null) ?? same.First()).OrderBy(p => p.Expansion ?? int.MaxValue),
        ];
        return first with
        {
            Title = string.Join(", ", group.Select(p => Clean(p.Title)).Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)),
            Zone = places.FirstOrDefault()?.Zone,
            Region = places.FirstOrDefault()?.Region,
            Expansion = places.Min(p => p.Expansion),
            Place = places.FirstOrDefault()?.Place,
            Places = places,
            Roles = group.Aggregate(NpcRoles.None, (roles, p) => roles | p.Roles),
            People = group.Select(p => p.People).FirstOrDefault(p => Clean(p).Length > 0),
            Quests = [.. group.SelectMany(p => p.Quests).DistinctBy(q => q.Id)],
            Cards = [.. group.SelectMany(p => p.Cards).Distinct()],
            Matches = [.. group.SelectMany(p => p.Matches).DistinctBy(m => (m.Fee, string.Join('|', m.Rules), m.Regional, m.Start, m.End, string.Join(',', m.Quests.Select(q => q.Id))))],
            Sells = group.Any(p => p.Sells),
            Exchanges = group.Any(p => p.Exchanges),
            Prizes = group.Any(p => p.Prizes),
            Ids = [.. group.SelectMany(p => p.Ids).Distinct()],
        };
    }

    /// <summary>R-1131: the first place, and how many more there are.</summary>
    private static string PlaceText(NpcRow npc) => npc.Places.Count switch
    {
        0 => string.Empty,
        1 => Clean(npc.Places[0].Zone),
        var count => $"{Clean(npc.Places[0].Zone)} (+{count - 1})",
    };

    /// <summary>R-1132.</summary>
    private static Facet Has(string id, Text label, IReadOnlyList<NpcRow> people, Func<NpcRow, bool> has, Language language)
        => new(id, label, [new FacetOption(ItemFilters.Yes, Loc.Get(language, Text.AnswerYes)), new FacetOption(ItemFilters.No, Loc.Get(language, Text.AnswerNo))],
            people.ToDictionary(p => p.Id, p => (IReadOnlyList<string>)[has(p) ? ItemFilters.Yes : ItemFilters.No])) { FilterOnly = true, YesNo = true };

    private static IEnumerable<string> KindsOf(NpcRow npc)
        => npc.Roles != NpcRoles.None ? Kinds.Where(k => npc.Roles.HasFlag(k.Role)).Select(k => k.Key) : [string.IsNullOrWhiteSpace(npc.Zone) ? NameOnly : Known];

    /// <summary>R-1102: what stays above the buttons.</summary>
    public static IReadOnlyList<QuestInfoRow> Fixed(NpcRow npc, Language language)
    {
        ArgumentNullException.ThrowIfNull(npc);
        QuestInfoRow[] Line(Text label, string? value) => string.IsNullOrWhiteSpace(value) ? [] : [new QuestInfoRow(Loc.Get(language, label), value.Trim()) { Compact = true }];
        return
        [
            .. Line(Text.NpcTitle, npc.Title),
            .. Line(Text.NpcPeople, npc.People),
            .. Line(Text.FacetType, string.Join(", ", KindsOf(npc).Where(k => k is not (Known or NameOnly)).Select(k => Loc.Get(language, Labels[k])))),
            .. npc.Places.SelectMany(p => Merchants.Fixed(p.Zone, p.Place, language)).Select(r => r with { Scrolls = npc.Places.Count > 1 }), // R-1131
        ];
    }

    /// <summary>R-1173: the person without some quests.</summary>
    public static NpcRow Without(NpcRow npc, Func<uint, bool> hidden)
    {
        ArgumentNullException.ThrowIfNull(npc);
        ArgumentNullException.ThrowIfNull(hidden);
        return !npc.Quests.Concat(npc.Matches.SelectMany(m => m.Quests)).Any(q => hidden(q.Id)) ? npc : npc with
        {
            Quests = [.. npc.Quests.Where(q => !hidden(q.Id))],
            Matches = [.. npc.Matches.Select(m => m with { Quests = [.. m.Quests.Where(q => !hidden(q.Id))] })],
        };
    }

    /// <summary>R-1133: the quests given, by level.</summary>
    /// <param name="stateOf">null when the quests are not followed.</param>
    public static IReadOnlyList<QuestInfoRow> Quests(string name, NpcRow npc, Language language, Func<uint, QuestState?>? stateOf = null)
    {
        ArgumentNullException.ThrowIfNull(npc);
        var title = new QuestInfoRow(name) { IsHeader = true };
        return npc.Quests.Count == 0 ? [title]
            : [title, .. InfoTable.Section(
                string.Empty,
                [new(Text.OriginQuest, 0f, true), new(Text.InfoLevel, 0.86f) { End = true }],
                [.. npc.Quests.OrderBy(q => q.Level).ThenBy(q => q.Id).Select(q => (Line(q, stateOf), (IReadOnlyList<InfoCell>)[new InfoCell(q.Name, q.Icon), new InfoCell(q.Level > 0 ? QuestInfo.Number(q.Level, language) : string.Empty)]))],
                language)];
    }

    private static QuestInfoRow Line(NpcQuest quest, Func<uint, QuestState?>? stateOf)
    {
        var state = stateOf?.Invoke(quest.Id);
        return new QuestInfoRow(string.Empty, quest.Name) { Quest = quest.Id, Icon = quest.Icon, Status = state?.Status, StatusText = state?.Text };
    }

    /// <summary>R-1102, R-1135: where and how to play, then the cards that may be won.</summary>
    /// <param name="minute">Of the Eorzean day, null to tell nothing of the hours.</param>
    public static IReadOnlyList<QuestInfoRow> Cards(string name, NpcRow npc, Func<uint, LootItem?> itemOf, Language language, Func<uint, QuestState?>? stateOf = null, int? minute = null, double notice = CardMatch.Notice)
    {
        const uint Mgp = 29; // Item
        ArgumentNullException.ThrowIfNull(npc);
        ArgumentNullException.ThrowIfNull(itemOf);
        var cards = npc.Cards.Select(itemOf).OfType<LootItem>().Select(Merchants.Line).ToList();
        var rows = new List<QuestInfoRow> { new(name) { IsHeader = true } };
        foreach (var match in npc.Matches)
        {
            string[] rules = [.. match.Rules, .. match.Regional ? [Loc.Get(language, Text.CardRegional)] : Array.Empty<string>()];
            var hours = minute is { } now ? match.At(now, notice) : HoursState.Closed; // R-1137
            rows.AddRange(npc.Places.SelectMany(p => Merchants.Fixed(p.Zone, p.Place, language)));
            rows.Add(new QuestInfoRow(Loc.Get(language, Text.CardRules), rules.Length == 0 ? Loc.Get(language, Text.NotifyNone) : string.Join(", ", rules)) { Compact = true });
            rows.Add(new QuestInfoRow(Loc.Get(language, Text.CardFee), QuestInfo.Number(match.Fee, language))
            {
                Icon = itemOf(Mgp)?.Icon ?? 0,
                Compact = true,
            });
            rows.Add(new QuestInfoRow(Loc.Get(language, Text.CardHours), match.Start == match.End ? Loc.Get(language, Text.CardAlways) : $"{Hour(match.Start)} – {Hour(match.End)}")
            {
                Compact = true,
                Met = hours == HoursState.Open ? true : null,
                Near = hours == HoursState.Soon,
            });
            rows.AddRange(match.Quests.Select((q, i) => Line(q, stateOf) with { Label = i == 0 ? Loc.Get(language, Text.CardQuests) : " ", Compact = true }));
        }

        if (rows.Count > 1 && cards.Count > 0)
        {
            rows.Add(new QuestInfoRow(Loc.Get(language, Text.CardsToWin)) { IsHeader = true });
        }

        return [.. rows, .. cards];
    }

    private static string Hour(int minutes) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{minutes / 60 % 24:00}:{minutes % 60:00}");
}
