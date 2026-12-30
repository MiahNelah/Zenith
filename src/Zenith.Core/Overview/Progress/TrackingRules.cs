using Zenith.Core.Localization;
using Zenith.Core.Sources;

namespace Zenith.Core.Overview;

/// <summary>R-1120: what is not followed, in the order of the settings.</summary>
[Flags]
public enum TrackingRule
{
    None = 0,
    White = 1,
    Pink = 1 << 1,
    Green = 1 << 2,
    Blue = 1 << 3,
    Purple = 1 << 4,
    LockedClass = 1 << 5,

    /// <summary>An expansion the main scenario has not reached.</summary>
    NewExpansion = 1 << 6,

    /// <summary>An expansion whose main scenario is not finished, patches included.</summary>
    OpenExpansion = 1 << 7,
}

/// <summary>R-1122: what the rules read of a line. <see cref="Rarity"/>: 0 without item; <see cref="Jobs"/>: empty for any.</summary>
public readonly record struct TrackedSubject(int Rarity, IReadOnlyList<uint>? Jobs, int? Expansion);

/// <summary>R-1122, R-1124: the character; null for what is not known.</summary>
/// <param name="Jobs">The unlocked classes and jobs.</param>
/// <param name="Reached">The last expansion the main scenario has reached.</param>
/// <param name="Finished">The last expansion it has finished, -1 for none.</param>
public sealed record TrackingState(IReadOnlySet<uint>? Jobs, int? Reached, int? Finished);

/// <summary>Spec F110.</summary>
public static class TrackingRules
{
    /// <summary>R-2290: every colour of gear too.</summary>
    public const TrackingRule Default = FirstDefault | TrackingRule.White | TrackingRule.Pink | TrackingRule.Green | TrackingRule.Blue | TrackingRule.Purple;

    /// <summary>R-1120: before R-2290.</summary>
    public const TrackingRule FirstDefault = TrackingRule.LockedClass | TrackingRule.NewExpansion;

    public static IReadOnlyList<TrackingRule> All { get; } = [.. Enum.GetValues<TrackingRule>().Where(r => r != TrackingRule.None)];

    /// <summary>R-2287: the colours, which only gear has (R-1128); set with the tabs of the gear.</summary>
    public static IReadOnlyList<TrackingRule> OfGear { get; } = [TrackingRule.White, TrackingRule.Pink, TrackingRule.Green, TrackingRule.Blue, TrackingRule.Purple];

    /// <summary>R-2287: those of every tab.</summary>
    public static IReadOnlyList<TrackingRule> OfAll { get; } = [.. All.Except(OfGear)];

    /// <summary>R-2320: the rules left for an outfit or one of its pieces when the colours spare them.</summary>
    public static TrackingRule Sparing(TrackingRule active, bool spared) => spared ? OfGear.Aggregate(active, (rules, colour) => rules & ~colour) : active;

    /// <summary>R-1128: only gear has a colour that says something; nearly all the items that unlock a collection are white.</summary>
    public static int ColourOf(ItemProperties item) => item.Jobs == 0 ? 0 : item.Rarity;

    public static Text Label(TrackingRule rule) => rule switch
    {
        TrackingRule.White => Text.RuleWhite,
        TrackingRule.Pink => Text.RulePink,
        TrackingRule.Green => Text.RuleGreen,
        TrackingRule.Blue => Text.RuleBlue,
        TrackingRule.Purple => Text.RulePurple,
        TrackingRule.LockedClass => Text.RuleClass,
        TrackingRule.NewExpansion => Text.RuleNewExpansion,
        _ => Text.RuleOpenExpansion,
    };

    /// <summary>R-2321: what the box of a rule says; <see cref="Label"/> only names what it leaves out.</summary>
    public static Text Setting(TrackingRule rule) => rule switch
    {
        TrackingRule.White => Text.RuleNoWhite,
        TrackingRule.Pink => Text.RuleNoPink,
        TrackingRule.Green => Text.RuleNoGreen,
        TrackingRule.Blue => Text.RuleNoBlue,
        TrackingRule.Purple => Text.RuleNoPurple,
        TrackingRule.LockedClass => Text.RuleNoClass,
        TrackingRule.NewExpansion => Text.RuleNoNewExpansion,
        _ => Text.RuleNoOpenExpansion,
    };

    /// <summary>R-1122: every rule of <paramref name="active"/> that applies.</summary>
    /// <param name="character">null when no character is loaded.</param>
    public static TrackingRule Why(TrackingRule active, TrackedSubject subject, TrackingState? character)
    {
        if (character is null || active == TrackingRule.None)
        {
            return TrackingRule.None;
        }

        var why = subject.Rarity switch
        {
            1 => TrackingRule.White,
            2 => TrackingRule.Green,
            3 => TrackingRule.Blue,
            4 => TrackingRule.Purple,
            7 => TrackingRule.Pink,
            _ => TrackingRule.None,
        };
        if (character.Jobs is { Count: > 0 } known && subject.Jobs is { Count: > 0 } jobs && !jobs.Any(known.Contains))
        {
            why |= TrackingRule.LockedClass;
        }

        if (subject.Expansion is { } expansion)
        {
            why |= (expansion > character.Reached ? TrackingRule.NewExpansion : TrackingRule.None)
                | (expansion > character.Finished ? TrackingRule.OpenExpansion : TrackingRule.None);
        }

        return why & active;
    }

    /// <summary>R-1123: the rules of an outfit, from its expansion and its pieces.</summary>
    public static TrackingRule OfOutfit(TrackingRule active, int? expansion, IEnumerable<TrackedSubject> pieces, TrackingState? character)
    {
        ArgumentNullException.ThrowIfNull(pieces);
        var whole = Why(active, new TrackedSubject(0, null, expansion), character);
        var all = TrackingRule.None;
        foreach (var piece in pieces)
        {
            var one = Why(active, piece with { Expansion = null }, character);
            if (one == TrackingRule.None)
            {
                return whole;
            }

            all |= one;
        }

        return whole | all;
    }

    /// <summary>R-1122: how far the main scenario is.</summary>
    public static (int? Reached, int? Finished) Story(EpicView? view)
    {
        if (view is null || view.Chapters.Count == 0)
        {
            return (null, null);
        }

        var reached = view.Chapters.Where(c => c.State != ChapterState.Later).Select(c => c.Expansion).DefaultIfEmpty(view.Chapters[0].Expansion).Max();
        return (reached, view.Chapters.TakeWhile(c => c.State == ChapterState.Done).Select(c => c.Expansion).DefaultIfEmpty(-1).Last());
    }
}

/// <summary>R-1114, R-1125: what the global settings did to a list, and how many times each did it.</summary>
public sealed record GlobalEffects(int Excluded, IReadOnlyList<(GlobalFilter Filter, int Count)> Filters, int Untracked, IReadOnlyList<(TrackingRule Rule, int Count)> Rules)
{
    public static GlobalEffects None { get; } = new(0, [], 0, []);

    /// <summary>Rules only count for what is still listed.</summary>
    public static GlobalEffects Of(IEnumerable<(GlobalFilter Filter, TrackingRule Rule)> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var filters = new Dictionary<GlobalFilter, int>();
        var rules = new Dictionary<TrackingRule, int>();
        foreach (var (filter, rule) in lines)
        {
            if (filter != GlobalFilter.None)
            {
                filters[filter] = filters.GetValueOrDefault(filter) + 1;
            }
            else if (rule != TrackingRule.None)
            {
                rules[rule] = rules.GetValueOrDefault(rule) + 1;
            }
        }

        return new GlobalEffects(
            filters.Values.Sum(),
            [.. Enum.GetValues<GlobalFilter>().Select(f => (f, filters.Where(k => f != GlobalFilter.None && k.Key.HasFlag(f)).Sum(k => k.Value))).Where(f => f.Item2 > 0)],
            rules.Values.Sum(),
            [.. TrackingRules.All.Select(r => (r, rules.Where(k => k.Key.HasFlag(r)).Sum(k => k.Value))).Where(r => r.Item2 > 0)]);
    }

    public static Text Label(GlobalFilter filter) => filter switch
    {
        GlobalFilter.Legacy => Text.FilterLegacy,
        GlobalFilter.Premium => Text.FilterPremium,
        GlobalFilter.Events => Text.FilterEvents,
        GlobalFilter.PastEvents => Text.FilterPastEvents,
        GlobalFilter.OppositeGender => Text.FilterOppositeGender,
        _ => Text.FilterGameMaster,
    };

    /// <summary>R-1114, R-1125: a line per setting.</summary>
    public string Tooltip(Language language)
    {
        string Line(Text label, int count) => $"• {Loc.Get(language, label)} : {QuestCount(count, language)}";
        return string.Join('\n',
        [
            .. Filters.Count == 0 ? (string[])[] : [Loc.Get(language, Text.EffectsExcluded), .. Filters.Select(f => Line(Label(f.Filter), f.Count))],
            .. Rules.Count == 0 ? (string[])[] : [Loc.Get(language, Text.EffectsUntracked), .. Rules.Select(r => Line(TrackingRules.Label(r.Rule), r.Count))],
        ]);
    }

    private static string QuestCount(int count, Language language) => Collectibles.QuestInfo.Number(count, language);
}
