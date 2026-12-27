namespace Zenith.Core.Collectibles;

/// <summary>R-726, R-735, R-740: the category buttons of an item or of a fish.</summary>
public enum InfoPage
{
    Sources,
    Uses,
    Desynthesis,
    Reduction,

    /// <summary>R-1190.</summary>
    Spots,

    /// <summary>R-1242: of a treasure hunt.</summary>
    Rewards,

    /// <summary>R-1291: what a seed gives.</summary>
    Harvest,
}

/// <summary>R-751: a category button. <see cref="Key"/>: the page, or the part of a loot.</summary>
public sealed record InfoButton(int Key, string Label, InfoTarget Shown, string? Tooltip = null, bool Enabled = true)
{
    /// <summary>R-1171, R-1294: with a field to search its lines.</summary>
    public bool Searched { get; init; }
}

/// <summary>Spec R-735, R-736, R-740.</summary>
public static class InfoPages
{
    /// <summary>R-773, R-774: the buttons of a page, empty for one without buttons.</summary>
    /// <param name="type">The type of the item (ItemUICategory row).</param>
    /// <param name="hunt">A treasure map.</param>
    /// <param name="coffer">Something that holds other items.</param>
    /// <param name="grows">Something that can be planted.</param>
    /// <param name="spots">Its spots are known.</param>
    /// <param name="worn">A weapon, a tool, an armour.</param>
    /// <param name="kit">R-1633: what unlocks a portrait.</param>
    public static IReadOnlyList<InfoPage> Of(InfoKind kind, uint type = 0, bool spots = false, bool hunt = false, bool coffer = false, bool grows = false, bool worn = false, bool kit = false) => kind switch
    {
        InfoKind.Item when hunt => spots ? [InfoPage.Sources, InfoPage.Rewards, InfoPage.Spots] : [InfoPage.Sources, InfoPage.Rewards], // R-1242, R-1270
        InfoKind.Item when MiscItems.KindOf(type) == CollectibleKind.Vessel => [], // R-1295: only how it is made
        InfoKind.Item when spots && !coffer && !worn && MiscItems.HasSpots(type) => [InfoPage.Sources, InfoPage.Spots, .. Of(kind, type, coffer: coffer, grows: grows, worn: worn, kit: kit).Skip(1)], // R-1190, R-1290, R-1377
        InfoKind.Fish when spots => [InfoPage.Spots, .. Of(kind, type)], // R-1231
        InfoKind.Fish => [InfoPage.Uses, InfoPage.Desynthesis, InfoPage.Reduction],
        InfoKind.Item =>
        [
            InfoPage.Sources,
            .. MiscItems.HasUses(type) ? [InfoPage.Uses] : grows ? [InfoPage.Harvest] : Array.Empty<InfoPage>(), // R-753, R-1291
            .. coffer || kit || !MiscItems.IsDesynthesized(type) ? Array.Empty<InfoPage>() : [InfoPage.Desynthesis], // R-1280
            .. coffer || worn || kit || !MiscItems.IsReduced(type) ? Array.Empty<InfoPage>() : [InfoPage.Reduction], // R-1360
        ],
        _ => [],
    };

    /// <summary>R-802, R-860: the heights of the rows that stay and of the list that scrolls, at the top of a window.</summary>
    /// <param name="room">The height there is.</param>
    /// <param name="below">A category is shown under them.</param>
    public static (float Fixed, float Scrolled) Shares(float room, float fixedRows, float scrolledRows, bool below)
    {
        const float Least = 3 * InfoHeights.Row;
        const float Most = 5 * InfoHeights.Compact; // R-860
        room = Math.Max(0f, room);
        var all = Math.Max(0f, below ? Math.Min(scrolledRows, Most) : scrolledRows);
        var list = below ? all : Math.Min(all, Least);
        var stay = Math.Clamp(fixedRows, 0f, Math.Max(0f, room - list - (below ? Least : 0f)));
        var left = room - stay;
        return (stay, Math.Min(left, all));
    }

    /// <summary>R-1672, R-1673: the lines before the first heading, the figures of the page, then all the others.</summary>
    /// <param name="rows">Without the title of the page.</param>
    public static (IReadOnlyList<QuestInfoRow> Lead, IReadOnlyList<QuestInfoRow> Others) Lead(IReadOnlyList<QuestInfoRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var lead = rows.TakeWhile(r => !r.IsHeader).ToList();
        return (lead, [.. rows.Skip(lead.Count)]);
    }

    /// <summary>R-1672: these pages have their figures at the head of their list.</summary>
    public static bool Leads(InfoKind kind) => kind is InfoKind.Recipe or InfoKind.Fate;

    /// <summary>R-772: at least one line besides the headings.</summary>
    public static bool Useful(IEnumerable<QuestInfoRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return rows.Any(r => !r.IsHeader);
    }

    /// <summary>The page of an item: a fish of the log has its own.</summary>
    public static InfoTarget Of(uint item, Func<uint, bool> inLog)
    {
        ArgumentNullException.ThrowIfNull(inLog);
        return item != 0 && inLog(item) ? new InfoTarget(InfoKind.Fish, item, CollectibleKind.Fish) : new InfoTarget(InfoKind.Item, item);
    }

    /// <summary>R-744: the button that is really on.</summary>
    public static T On<T>(IReadOnlyList<T> pages, T chosen)
    {
        ArgumentNullException.ThrowIfNull(pages);
        return pages.Count == 0 || pages.Contains(chosen) ? chosen : pages[0];
    }

    /// <summary>What to show for the button that is on.</summary>
    public static InfoTarget Shown(InfoTarget target, InfoPage on)
    {
        ArgumentNullException.ThrowIfNull(target);
        return target.Kind is not (InfoKind.Fish or InfoKind.Item) ? target : on switch
        {
            InfoPage.Sources => target with { Kind = InfoKind.Item },
            InfoPage.Uses or InfoPage.Harvest => target with { Kind = InfoKind.Use },
            InfoPage.Desynthesis => target with { Kind = InfoKind.Desynthesis },
            InfoPage.Reduction => target with { Kind = InfoKind.Reduction },
            InfoPage.Rewards => target with { Kind = InfoKind.Hunt },
            InfoPage.Spots => target with { Kind = InfoKind.Spots },
            _ => target,
        };
    }
}
