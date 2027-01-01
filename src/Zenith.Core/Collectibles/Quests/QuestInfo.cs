using System.Globalization;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Collectibles;

/// <summary>R-622: who gives a quest and where; X, Y and Z are world positions, the rest comes from the map.</summary>
public sealed record QuestPlace(string? Giver, string? Zone, float X, float Y, float Z, uint Territory, uint Map, int SizeFactor = 100, int OffsetX = 0, int OffsetY = 0)
{
    /// <summary>R-2350: how far around it goes, in the unit of the world; 0 for a point.</summary>
    public float Radius { get; init; }

    /// <summary>R-2350: the same on the map's image, whose side is 1.</summary>
    public double RadiusShare => Radius * Scale(SizeFactor) / 2048.0;

    /// <summary>What the player reads on the map: cut, not rounded, to one decimal.</summary>
    public (double X, double Y) Coordinates => (Coordinate(X, OffsetX, SizeFactor), Coordinate(Z, OffsetY, SizeFactor));

    /// <summary>R-1191: the same on the map's image, from 0 to 1.</summary>
    public (double X, double Y) Share => ((((X + OffsetX) * Scale(SizeFactor)) + 1024.0) / 2048.0, (((Z + OffsetY) * Scale(SizeFactor)) + 1024.0) / 2048.0);

    public static double Coordinate(float world, int offset, int sizeFactor)
    {
        var scale = Scale(sizeFactor);
        var value = (41.0 / scale * ((((world + offset) * scale) + 1024.0) / 2048.0)) + 1.0;
        return Math.Floor(value * 10.0) / 10.0;
    }

    /// <summary>R-699: the world position of a coordinate read on the map.</summary>
    public static float World(double coordinate, int offset, int sizeFactor)
        => WorldOfPixel((coordinate - 1.0) * Scale(sizeFactor) / 41.0 * 2048.0, offset, sizeFactor);

    /// <summary>R-699: the world position of a point of the map's image (2048 pixels wide).</summary>
    public static float WorldOfPixel(double pixel, int offset, int sizeFactor) => (float)(((pixel - 1024.0) / Scale(sizeFactor)) - offset);

    private static double Scale(int sizeFactor) => (sizeFactor <= 0 ? 100 : sizeFactor) / 100.0;
}

public enum QuestGainKind
{
    Item,
    Emote,
    Action,
    Other,

    /// <summary>R-1371: every piece of it.</summary>
    Outfit,
}

public enum QuestGainRule
{
    Given,

    /// <summary>The player picks one.</summary>
    Choice,

    ByGender,

    /// <summary>One of them, for a reason the data does not give.</summary>
    ByCase,
}

/// <summary>R-623. <see cref="Count"/>: 0 when it varies.</summary>
public sealed record QuestGain(QuestGainKind Kind, uint Id, string Name, uint Icon = 0, int Count = 1, QuestGainRule Rule = QuestGainRule.Given)
{
    /// <summary>The job it is for, null for any.</summary>
    public string? Job { get; init; }
}

/// <summary>What the sheets say about one quest, read when it is shown.</summary>
public sealed record QuestFacts
{
    public QuestPlace? Place { get; init; }

    public string? JobName { get; init; }

    public string? ExpansionName { get; init; }

    /// <summary>1: every day, 2: every week.</summary>
    public int Interval { get; init; }

    public long Experience { get; init; }

    public long Gil { get; init; }

    public IReadOnlyList<QuestGain> Gains { get; init; } = [];

    /// <summary>R-1349: its picture in the journal, 0 for none.</summary>
    public uint Banner { get; init; }

    /// <summary>R-1349: the Eorzean hours when it is offered, as 1830; both 0 for any time.</summary>
    public (int From, int To) Bell { get; init; }

    /// <summary>R-1349: what it adds to the reputation with <see cref="Tribe"/>.</summary>
    public int ReputationGain { get; init; }

    public string? Tribe { get; init; }

}

/// <summary>Where something is followed by the plugin, and its state there.</summary>
public sealed record QuestState(RowStatus Status, string Text, WishLink Link);

public sealed record QuestContent(string Name, uint Icon, QuestState? State);

/// <summary>R-843: one place of a table.</summary>
public sealed record InfoCell(string Text, uint Icon = 0)
{
    /// <summary>R-1170: instead of the text.</summary>
    public IReadOnlyList<PriceTag> Tags { get; init; } = [];

    /// <summary>R-851: where its column starts, from 0 to 1.</summary>
    public float At { get; init; }

    /// <summary>R-867: aligned to the right of its room.</summary>
    public bool Number { get; init; }

    /// <summary>R-1134: its column ends where the line does.</summary>
    public bool End { get; init; }

    /// <summary>R-866: where it starts and what it may take, with its icon, once the page is measured.</summary>
    public float Left { get; init; }

    public float Room { get; init; }
}

/// <summary>R-620: a line of the sheet; a header only has its label. <see cref="Met"/>: null when neutral.</summary>
/// <summary>R-2120: an emote that a click on its icon performs.</summary>
public sealed record RowEmote(uint Id, string Name, uint Icon);

/// <summary>R-2113. <see cref="Share"/>: how much of the wait is over, from 0 to 1; null when it is not known.</summary>
public sealed record RowReminder(uint Icon, string Name, string State, bool Ready, float? Share);

public sealed record QuestInfoRow(string Label, string Value = "")
{
    /// <summary>R-1343: all that its category says; shown as the descriptions, with <see cref="Wraps"/>.</summary>
    public bool Phrase { get; init; }

    public bool IsHeader { get; init; }

    public uint Icon { get; init; }

    /// <summary>R-1354: a symbol of the game's font in the place of <see cref="Icon"/>, 0 for none.</summary>
    public uint Glyph { get; init; }

    /// <summary>R-1357: a symbol of the game's drawing of a card in the place of <see cref="Icon"/>, 0 for none.</summary>
    public uint Symbol { get; init; }

    /// <summary>R-1370: the line chosen among its neighbours.</summary>
    public bool Chosen { get; init; }

    /// <summary>R-2094: a title that opens and closes this section, null for any other line.</summary>
    public string? Fold { get; init; }

    /// <summary>R-1931: only these icons, null for any other line.</summary>
    public IReadOnlyList<LootItem>? Slots { get; init; }

    /// <summary>R-2113: only this, null for any other line.</summary>
    public RowReminder? Reminder { get; init; }

    /// <summary>R-2120: at the end of the line, null for none.</summary>
    public RowEmote? Emote { get; init; }

    /// <summary>R-1463: a star at the end of the line.</summary>
    public WishState Wish { get; init; }

    /// <summary>R-707: shown before <see cref="Value"/>, in a column; empty: an empty place, null: no column.</summary>
    public string? Quantity { get; init; }

    public QuestPage Page { get; init; }

    /// <summary>R-843: the places of a line of a table, null for any other line; those of a title are the headings of the columns (R-851).</summary>
    public IReadOnlyList<InfoCell>? Cells { get; init; }

    /// <summary>R-843: what the cursor shows on the line.</summary>
    public string? Tooltip { get; init; }

    /// <summary>R-2060: a bar after <see cref="Value"/>, filled from 0 to 1; null for none.</summary>
    public float? Share { get; init; }

    /// <summary>R-820: a label and a value in a second column, null for none.</summary>
    public QuestInfoRow? Beside { get; init; }

    /// <summary>R-810: a line closer to its neighbours.</summary>
    public bool Compact { get; init; }

    /// <summary>R-1300: a text on as many lines as it needs.</summary>
    public bool Wraps { get; init; }

    /// <summary>R-802: at the top of a page, in the list that scrolls.</summary>
    public bool Scrolls { get; init; }

    /// <summary>R-567: leads to this quest, 0 for none.</summary>
    public uint Quest { get; init; }

    /// <summary>R-693: leads to this page of the details window.</summary>
    public InfoTarget? Inside { get; init; }

    /// <summary>R-622, R-699: leads to the map.</summary>
    public QuestPlace? Place { get; init; }

    /// <summary>R-630: the reward's name, without its count; null for any other line.</summary>
    public string? Name { get; init; }

    /// <summary>R-628: the game's tooltip of this item, 0 for none.</summary>
    public uint ItemId { get; init; }

    /// <summary>R-628: the game's tooltip of this action, 0 for none.</summary>
    public uint ActionId { get; init; }

    public bool? Met { get; init; }

    /// <summary>R-1172: the state told by the colour of the name.</summary>
    public RowStatus? Tint { get; init; }

    /// <summary>R-1137: not yet, but soon.</summary>
    public bool Near { get; init; }

    public QuestState? State { get; init; }

    /// <summary>The state shown at the right, null for none.</summary>
    public RowStatus? Status { get => field ?? State?.Status; init; }

    public string? StatusText { get => field ?? State?.Text; init; }
}

/// <summary>R-1170: a part of a price: an icon and a count. <see cref="Item"/>: its page, 0 for none.</summary>
public sealed record PriceTag(uint Item, string Name, uint Icon, string Count)
{
    /// <summary>From the start of its cell, once the page is measured.</summary>
    public float Left { get; init; }

    public float Width { get; init; }
}

/// <summary>R-620: the pages of the sheet.</summary>
public enum QuestPage
{
    Needs,

    /// <summary>R-1341: the quests before and after it; no line of the sheet.</summary>
    Chain,

    Rewards,

    /// <summary>R-1341: what stays above the categories.</summary>
    Head,
}

/// <summary>R-620: the sheet under the chain.</summary>
public sealed record QuestCard(IReadOnlyList<QuestInfoRow> Rows, QuestPlace? Place)
{
    /// <summary>R-1349: 0 for none.</summary>
    public uint Banner { get; init; }

    public IReadOnlyList<QuestInfoRow> On(QuestPage page) => [.. Rows.Where(r => r.Page == page)];
}

/// <summary>Spec F58.</summary>
public static class QuestInfo
{
    /// <summary>R-703: the icon of the gil item.</summary>
    public const uint GilIcon = 65002;

    /// <summary>R-813: the experience in the rewards of the duty finder.</summary>
    public const uint ExperienceIcon = 65001;

    /// <summary>R-834: the seals of a Grand Company (GrandCompany row), 0 for none.</summary>
    public static uint SealsIcon(uint company) => company is >= 1 and <= 3 ? 65003 + company : 0;

    /// <summary>R-1201, R-2060: how much of what it holds is obtained, with its bar.</summary>
    public static QuestInfoRow Held(string label, int owned, int total)
        => new(label, $"{owned} / {total}") { Met = owned == total ? true : null, Share = total > 0 ? Math.Clamp((float)owned / total, 0f, 1f) : null };

    /// <summary>R-820: the second in the second column of the first; alone, each has its own line.</summary>
    public static IEnumerable<QuestInfoRow> Pair(QuestInfoRow? first, QuestInfoRow? second)
        => first is null ? second is null ? [] : [second] : [first with { Beside = second }];

    /// <summary>R-624: the game's formula; the level is the quest's, with its offset.</summary>
    public static long Experience(int factor, int scaled, int modifier) => factor <= 0 || scaled <= 0 || modifier <= 0 ? 0 : (long)factor * scaled * modifier / 100;

    /// <summary>Digits by three; the thin space of the French culture is not in the game's font.</summary>
    public static string Number(long value, Language language)
    {
        var text = value.ToString("N0", CultureInfo.InvariantCulture);
        return language switch
        {
            Language.French => text.Replace(',', ' '),
            Language.German => text.Replace(',', '.'),
            _ => text,
        };
    }

    /// <param name="progress">null without character.</param>
    /// <param name="opens">The contents the quest opens.</param>
    /// <param name="dutyOf">A required duty (its instance), null when the plugin does not follow it.</param>
    /// <param name="stateOf">A reward followed by the plugin, null for the others.</param>
    public static QuestCard Build(
        QuestRow quest, QuestFacts facts, QuestNeeds needs, QuestProgress? progress, IReadOnlyList<QuestContent> opens, Func<uint, QuestContent?> dutyOf, Func<QuestGain, QuestState?> stateOf, Language language)
    {
        ArgumentNullException.ThrowIfNull(quest);
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(needs);
        ArgumentNullException.ThrowIfNull(opens);
        ArgumentNullException.ThrowIfNull(dutyOf);
        ArgumentNullException.ThrowIfNull(stateOf);
        string T(Text text) => Loc.Get(language, text);
        var rows = new List<QuestInfoRow>();
        void Section(QuestPage page, Text title, List<QuestInfoRow> lines, bool compact = false)
        {
            if (lines.Count > 0)
            {
                rows.Add(new QuestInfoRow(T(title)) { IsHeader = true, Page = page });
                rows.AddRange(lines.Select(l => l with { Page = page, Compact = compact }));
            }
        }

        rows.AddRange(new[] { Conditions(quest, facts, progress, dutyOf, language), Start(facts.Place, language), Nature(quest, facts, language) }.SelectMany(l => l).Select(l => l with { Page = QuestPage.Head, Compact = true })); // R-832, R-1341
        Section(QuestPage.Needs, needs.OneIsEnough ? Text.InfoQuestsAny : Text.InfoQuests, Required(needs, language));
        Section(QuestPage.Rewards, Text.InfoContent, [.. opens.Select(o => new QuestInfoRow(string.Empty, o.Name) { Icon = o.Icon, State = o.State })]);
        Section(QuestPage.Rewards, Text.InfoRewards, Rewards(quest, facts, stateOf, language));
        return new QuestCard(rows, facts.Place is { Map: not 0 } place ? place : null) { Banner = facts.Banner };
    }

    /// <summary>R-1349: only how it begins until it is done: the rest is its story.</summary>
    private static string Hour(int bell) => string.Create(CultureInfo.InvariantCulture, $"{bell / 100}:{bell % 100:00}");

    private static void Add(List<QuestInfoRow> rows, Language language, Text label, string? value, bool? met = null)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            rows.Add(new QuestInfoRow(Loc.Get(language, label), value.Trim()) { Met = met });
        }
    }

    /// <summary>R-567.</summary>
    private static List<QuestInfoRow> Required(QuestNeeds needs, Language language)
    {
        QuestInfoRow Line(QuestNeed need, string label)
            => new(label, need.Name) { Icon = need.Icon, Quest = need.Id, Status = need.Status, StatusText = need.StatusText };

        var rows = new List<QuestInfoRow>();
        if (!needs.Possible)
        {
            rows.Add(new QuestInfoRow(string.Empty, Loc.Get(language, Text.ChainImpossible)) { Met = false }); // R-582
        }

        if (needs.Remaining > 1)
        {
            Add(rows, language, Text.InfoRemaining, needs.Remaining.ToString(CultureInfo.InvariantCulture));
        }

        rows.AddRange(needs.Way.Select((w, i) => Line(w, string.Empty) with { Value = string.Create(CultureInfo.InvariantCulture, $"{i + 1}. {w.Name}") }));
        var way = needs.Way.Select(w => w.Id).ToHashSet();
        var other = needs.OneIsEnough && way.Count > 0 ? Loc.Get(language, Text.InfoOr) : string.Empty;
        rows.AddRange(needs.Direct.Where(d => !way.Contains(d.Id)).Select(d => Line(d, other)));

        return rows;
    }

    /// <summary>R-621: met or not, for a quest still to do.</summary>
    private static List<QuestInfoRow> Conditions(QuestRow quest, QuestFacts facts, QuestProgress? progress, Func<uint, QuestContent?> dutyOf, Language language)
    {
        var rows = new List<QuestInfoRow>();
        var checkedBy = progress is null || progress.Done(quest.Id) ? null : progress;
        if (quest.Level > 1)
        {
            Add(rows, language, Text.InfoLevel, quest.Level.ToString(CultureInfo.InvariantCulture), checkedBy is null ? null : checkedBy.LevelOf(quest.Jobs) >= quest.Level);
        }

        Add(rows, language, Text.InfoJob, facts.JobName);
        if (quest.Company != 0)
        {
            Add(rows, language, Text.InfoCompany, quest.CompanyName, checkedBy is null ? null : checkedBy.Company == quest.Company);
        }

        if (!quest.Gates.Any(g => g.Kind == QuestGateKind.Tribe))
        {
            Add(rows, language, Text.InfoReputation, quest.Reputation);
        }

        foreach (var gate in quest.Gates) // R-2513
        {
            var (label, value) = QuestGates.Told(gate, language);
            var state = checkedBy?.Gate(gate) ?? default;
            rows.Add(new QuestInfoRow(label, state is { Met: false, Now: { } now } ? $"{value} ({Loc.Format(language, Text.GateNow, now)})" : value) { Met = state.Met });
        }

        Add(rows, language, Text.ColumnHours, facts.Bell == default ? null : $"{Hour(facts.Bell.From)}–{Hour(facts.Bell.To)}"); // R-1349
        var paired = quest.Instances.Count == quest.InstanceNames.Count; // a nameless duty would shift the names
        for (var i = 0; i < quest.InstanceNames.Count; i++)
        {
            var duty = paired ? dutyOf(quest.Instances[i]) : null;
            rows.Add(new QuestInfoRow(Loc.Get(language, Text.InfoDuty), quest.InstanceNames[i])
            {
                Icon = duty?.Icon ?? 0,
                Met = checkedBy is null || !paired ? null : checkedBy.InstanceDone(quest.Instances[i]),
                State = duty?.State,
            });
        }

        return rows;
    }

    private static List<QuestInfoRow> Nature(QuestRow quest, QuestFacts facts, Language language)
    {
        var rows = new List<QuestInfoRow>();
        QuestInfoRow? Line(Text label, string? value) => string.IsNullOrWhiteSpace(value) ? null : new QuestInfoRow(Loc.Get(language, label), value.Trim());
        Add(rows, language, Text.FacetType, Quests.TypeName(quest, language, null));
        Add(rows, language, Text.NativeExpansion, facts.ExpansionName);
        Add(rows, language, Text.InfoJournal, quest.GenreName);
        rows.AddRange(Pair(
            Line(Text.FacetRegion, quest.Region),
            quest.Repeatable ? Line(Text.InfoFrequency, Loc.Get(language, facts.Interval switch { 1 => Text.InfoDaily, 2 => Text.InfoWeekly, _ => Text.InfoRepeatable })) : null));
        return rows;
    }

    /// <summary>R-707: the lines of one enumeration, with their quantities when one is more than 1.</summary>
    public static IReadOnlyList<QuestInfoRow> Counted(IReadOnlyList<(QuestInfoRow Row, int Count)> lines, Language language)
    {
        ArgumentNullException.ThrowIfNull(lines);
        return lines.Any(l => l.Count > 1)
            ? [.. lines.Select(l => l.Row with { Quantity = l.Count > 0 ? $"{Number(l.Count, language)}x" : string.Empty })]
            : [.. lines.Select(l => l.Row)];
    }

    /// <summary>R-813.</summary>
    internal static QuestInfoRow Gained(string experience) => new(string.Empty, experience) { Icon = ExperienceIcon };

    /// <summary>R-703.</summary>
    internal static QuestInfoRow Gils(long amount, Language language) => new(string.Empty, Number(amount, language)) { Icon = GilIcon };

    internal static List<QuestInfoRow> Start(QuestPlace? place, Language language)
    {
        var rows = new List<QuestInfoRow>();
        if (place is null)
        {
            return rows;
        }

        if (!string.IsNullOrWhiteSpace(place.Giver))
        {
            Add(rows, language, Text.InfoGiver, Names.Capitalize(place.Giver.Trim()));
        }

        if (place.Map != 0 && !string.IsNullOrWhiteSpace(place.Zone))
        {
            rows.Add(new QuestInfoRow(Loc.Get(language, Text.InfoPlace), place.Zone.Trim()) { Place = place });
        }

        return rows;
    }

    private static List<QuestInfoRow> Rewards(QuestRow quest, QuestFacts facts, Func<QuestGain, QuestState?> stateOf, Language language)
    {
        var amount = Number(facts.Experience, language);
        var rows = Pair(
            facts.Experience > 0 ? Gained(quest.Repeatable ? Loc.Format(language, Text.InfoExperienceAt, amount, quest.Level) : amount) : null,
            facts.Gil > 0 ? Gils(facts.Gil, language) : null).ToList(); // R-831
        if (facts.ReputationGain > 0) // R-1349
        {
            var gained = $"+{Number(facts.ReputationGain, language)}";
            Add(rows, language, Text.InfoReputation, string.IsNullOrWhiteSpace(facts.Tribe) ? gained : $"{gained} ({Names.Capitalize(facts.Tribe.Trim())})");
        }

        var gains = new List<(QuestInfoRow, int)>();
        foreach (var gain in facts.Gains.Where(g => !string.IsNullOrWhiteSpace(g.Name)).OrderBy(g => g.Rule == QuestGainRule.Choice)) // the choices together, last
        {
            var label = gain.Rule switch
            {
                QuestGainRule.Choice => Text.InfoChoice,
                QuestGainRule.ByGender => Text.InfoByGender,
                QuestGainRule.ByCase => Text.InfoByCase,
                _ => gain.Kind switch
                {
                    QuestGainKind.Item => Text.InfoItem,
                    QuestGainKind.Emote => Text.InfoEmote,
                    QuestGainKind.Action => Text.InfoAction,
                    QuestGainKind.Outfit => Text.ColumnOutfit, // R-1371
                    _ => Text.InfoOther,
                },
            };
            var name = Names.Capitalize(gain.Name.Trim())!;
            gains.Add((new QuestInfoRow(string.IsNullOrWhiteSpace(gain.Job) ? Loc.Get(language, label) : gain.Job.Trim(), name)
            {
                Icon = gain.Icon,
                Name = name,
                ItemId = gain.Kind is QuestGainKind.Item or QuestGainKind.Outfit ? gain.Id : 0,
                ActionId = gain.Kind == QuestGainKind.Action ? gain.Id : 0,
                State = stateOf(gain),
            }, gain.Kind == QuestGainKind.Item ? gain.Count : 0));
        }

        rows.AddRange(Counted(gains, language)); // R-707
        return rows;
    }
}
