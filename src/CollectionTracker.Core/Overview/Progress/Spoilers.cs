using CollectionTracker.Core.Collectibles;

namespace CollectionTracker.Core.Overview;

/// <summary>R-930: what the player does not want to see; R-937: all on by default.</summary>
public sealed record SpoilerRules
{
    public bool Expansions { get; set; } = true;

    public bool Quests { get; set; } = true;

    public bool Duties { get; set; } = true;

    public bool Levels { get; set; } = true;

    public bool Maps { get; set; } = true;

    /// <summary>R-933: hidden lines are left out.</summary>
    public bool Remove { get; set; } = true;

    /// <summary>R-937: rules saved when all were off by default; what the player turned on is kept.</summary>
    public SpoilerRules Upgraded() => Any || Remove ? this : new SpoilerRules();

    public bool Any => Expansions || Quests || Duties || Levels || Maps;
}

/// <summary>R-931: how far the character is.</summary>
public sealed record StoryProgress(int Expansion, int Level);

/// <summary>What is known of a line. <see cref="Locked"/>: a quest or a duty neither done nor available; <see cref="Level"/>: 0 when not worn.</summary>
public readonly record struct SpoilerSubject(CollectibleKind? Kind, bool Owned = false, bool Locked = false, int? Expansion = null, int Level = 0);

/// <summary>Spec F92.</summary>
public static class Spoilers
{
    public const string Mask = "???";

    /// <summary>R-931.</summary>
    public static int Reached(IEnumerable<QuestRow> quests, Func<uint, bool> done, Func<uint, bool> available)
    {
        ArgumentNullException.ThrowIfNull(quests);
        ArgumentNullException.ThrowIfNull(done);
        ArgumentNullException.ThrowIfNull(available);
        return quests.Where(q => q.Listed && q.Expansion is not null && Quests.TypeOf(q) == QuestType.Main && (done(q.Id) || available(q.Id)))
            .Select(q => q.Expansion!.Value).DefaultIfEmpty(0).Max();
    }

    /// <summary>R-930, R-932. <paramref name="story"/>: null without character.</summary>
    public static bool Hidden(SpoilerRules rules, StoryProgress? story, SpoilerSubject subject)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return story is not null && !subject.Owned
               && ((rules.Expansions && subject.Expansion > story.Expansion)
                   || (rules.Quests && subject is { Kind: CollectibleKind.Quest, Locked: true })
                   || (rules.Duties && subject is { Kind: { } kind, Locked: true } && Duties.IsDuty(kind))
                   || (rules.Levels && subject.Level > story.Level));
    }

    /// <param name="visited">null for a zone without aetheryte.</param>
    public static bool PlaceHidden(SpoilerRules rules, StoryProgress? story, int? expansion, bool? visited)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return story is not null && visited != true
               && ((rules.Maps && visited == false) || ((rules.Maps || rules.Expansions) && expansion > story.Expansion));
    }

    /// <summary>R-933.</summary>
    public static ItemRow Masked(ItemRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return new ItemRow(row.Id, 0, Mask, row.Status, string.Empty, string.Empty)
        {
            Number = row.Number, Section = row.Section, StatusText = row.StatusText, Cells = [.. row.Cells.Select(_ => string.Empty)], Masked = true,
        };
    }

    /// <summary>R-933: hidden lines masked, or left out with the titles they leave empty.</summary>
    public static IReadOnlyList<ItemRow> Apply(IReadOnlyList<ItemRow> rows, Func<uint, bool> hidden, bool remove)
        => Apply(rows, r => r.IsHeader, r => hidden(r.Id), Masked, h => h with { Name = Mask, FoldKey = GroupFolds.Key(h) }, remove);

    /// <summary>R-934: the same for the outfits.</summary>
    public static IReadOnlyList<SetRow> Apply(IReadOnlyList<SetRow> rows, Func<uint, bool> hidden, bool remove)
        => Apply(rows, r => r.IsHeader, r => hidden(r.SetId), r => r with { Icon = 0, Name = Mask, Wish = WishState.None, Selected = false, Masked = true }, h => h with { Name = Mask }, remove);

    private static List<T> Apply<T>(IReadOnlyList<T> rows, Func<T, bool> isHeader, Func<T, bool> hidden, Func<T, T> mask, Func<T, T> maskTitle, bool remove)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(hidden);
        var result = new List<T>(rows.Count);
        var title = -1; // of the group being read, in the result
        var (seen, visible) = (0, 0);
        void Close()
        {
            if (title >= 0 && seen > 0 && visible == 0)
            {
                if (remove)
                {
                    result.RemoveAt(title);
                }
                else
                {
                    result[title] = maskTitle(result[title]);
                }
            }

            (seen, visible) = (0, 0);
        }

        foreach (var row in rows)
        {
            if (isHeader(row))
            {
                Close();
                title = result.Count;
                result.Add(row);
                continue;
            }

            seen++;
            if (!hidden(row))
            {
                visible++;
                result.Add(row);
            }
            else if (!remove)
            {
                result.Add(mask(row));
            }
        }

        Close();
        return result;
    }

    /// <summary>R-934.</summary>
    public static QuestInfoRow Masked(QuestInfoRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return new QuestInfoRow(row.Label, row.Value.Length == 0 ? string.Empty : Mask)
        {
            Page = row.Page, Compact = row.Compact, Scrolls = row.Scrolls, Quantity = row.Quantity,
            Cells = row.Cells is { } cells ? [.. cells.Select((c, i) => c with { Text = i == 0 ? Mask : string.Empty, Icon = 0 })] : null,
        };
    }

    /// <summary>R-1296: a title that names someone, its <see cref="QuestInfoRow.Value"/>.</summary>
    public static QuestInfoRow MaskedHeading(QuestInfoRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row with { Label = row.Value.Length == 0 ? Mask : row.Label.Replace(row.Value, Mask, StringComparison.Ordinal), Value = string.Empty, Inside = null, Place = null };
    }

    /// <summary>R-1297: without the hidden lines, nor the titles they leave empty.</summary>
    public static IReadOnlyList<QuestInfoRow> WithoutMasked(IReadOnlyList<QuestInfoRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        static bool Hidden(QuestInfoRow row) => !row.IsHeader && (row.Cells is [var first, ..] ? first.Text : row.Value) == Mask;
        return !rows.Any(Hidden) ? rows
            : [.. rows.Where((r, i) => !Hidden(r) && (!r.IsHeader || i == 0 || i + 1 == rows.Count || rows.Skip(i + 1).TakeWhile(n => !n.IsHeader).ToList() is not { Count: > 0 } under || !under.TrueForAll(Hidden)))];
    }

    /// <summary>R-1337: without what is hidden, unless nothing else tells how to get it.</summary>
    public static IReadOnlyList<QuestInfoRow> WithoutSomeMasked(IReadOnlyList<QuestInfoRow> rows)
        => WithoutMasked(rows) is var kept && kept.Any(r => !r.IsHeader && (!r.Wraps || r.Phrase)) ? kept : rows;

    /// <summary>R-935.</summary>
    public static QuestInfoRow WithoutPlace(QuestInfoRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        var zone = row.Place?.Zone;
        return (string.IsNullOrEmpty(zone) ? row : WithText(row, t => t.Replace(zone, Mask, StringComparison.Ordinal))) with { Place = null };
    }

    /// <summary>R-935: every text of a line changed.</summary>
    public static QuestInfoRow WithText(QuestInfoRow row, Func<string, string> change)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(change);
        return row with
        {
            Label = change(row.Label), Value = change(row.Value), Tooltip = row.Tooltip is { } hint ? change(hint) : null,
            Cells = row.Cells is { } cells ? [.. cells.Select(c => c with { Text = change(c.Text) })] : null,
            Beside = row.Beside is { } beside ? beside with { Value = change(beside.Value) } : null,
        };
    }

    /// <summary>R-934. <paramref name="names"/>: the tooltips would name other quests.</summary>
    public static ChainView Chain(ChainView view, Func<uint, bool> hidden, bool names)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(hidden);
        return new ChainView([.. view.Rows.Select(r => hidden(r.Id) ? r with { Icon = 0, Name = Mask, Detail = string.Empty, Tooltip = string.Empty, Masked = true } : names ? r with { Tooltip = string.Empty } : r)]);
    }
}
