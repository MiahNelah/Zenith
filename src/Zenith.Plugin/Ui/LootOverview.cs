using Zenith.Core.Collectibles;
using Zenith.Core.Overview;
using Zenith.Game;

namespace Zenith.Ui;

/// <summary>A duty, or a field operation (R-1950).</summary>
internal sealed record LootPlace(string? Name, DutyRow? Duty, AreaRow? Area);

/// <summary>Spec F203, F205: the loot of a duty or of a field operation, with what the character has of it. Framework thread only.</summary>
internal sealed class LootOverview(GameDataCatalog catalog, SpoilerGuard spoilers, DetailCards details, RaidOverview raids, OutfitView outfits)
{
    private static readonly WishLink Nowhere = new(string.Empty, 0, null);

    /// <summary>R-2150: whether what is missing of a section has a star.</summary>
    public Func<string?, bool> Starred { get; init; } = _ => false;

    /// <summary>What the character has is read.</summary>
    public bool Ready => outfits.Known;

    /// <param name="here">See <see cref="DutyLoots.Here"/>.</param>
    public LootPlace? Find(uint here)
        => DutyLoots.FieldOf(here) is var zone and not 0
            ? catalog.Areas.Values.Select(a => a.Details.GetValueOrDefault(zone)).FirstOrDefault(a => a is not null) is { } area ? new LootPlace(area.Name, null, area) : null
            : DutyLoots.Find(catalog.AllDuties.Details.Values, here) is { } duty ? new LootPlace(duty.Name, duty, null) : null;

    public IReadOnlyList<LootSection> Sections(LootPlace place)
    {
        var holds = Holds();
        LootItem? Of(uint id) => spoilers.HidesItem(id) || details.Rewards([id]) is not [var item] ? null
            : item is { Equipment: true, State: null } && holds is not null ? item with { State = new QuestState(holds(id) ? RowStatus.Owned : RowStatus.Missing, string.Empty, Nowhere) } : item;
        if (place.Area is { } area)
        {
            var (collected, parts) = details.FieldLoot(area, Hides);
            return DutyLoots.Field(collected, parts, Of, L.Language);
        }

        return place.Duty is { } duty ? DutyLoots.Sections(duty, catalog.LootOf(duty), raids.Everything(duty), Of, details.BossName, L.Language) : [];
    }

    private (Core.Outfits.CollectionView View, IReadOnlySet<uint> Missing, IReadOnlySet<uint> Counted, IReadOnlySet<uint> Left)? pieces;

    /// <summary>R-1960, R-2000: true for what is obtained, false for what is missing among the types with a star (R-2150), null for the rest.</summary>
    public bool? Has(uint item)
    {
        if (!outfits.Known || details.Rewards([item]) is not [var known])
        {
            return null;
        }

        if (ShopStates.Of(details.PackCount(item), known.Equipment, false, known.State?.Status, false) == true)
        {
            return true;
        }

        if (known.Equipment)
        {
            return Starred(Core.Overview.Sections.Outfit) && Pieces().Missing.Contains(item) && !Held()(item) ? false : null;
        }

        return Misses(item) && (details.PackMisses(item) is not null || !Held()(item)) ? false : null; // a pack is about its cards
    }

    /// <summary>R-2150, R-2151: a coffer has the types of what it holds.</summary>
    private bool Misses(uint item)
    {
        if (details.PackMisses(item) is { } cards)
        {
            return cards && Starred(Core.Overview.Sections.Of(CollectibleKind.TripleTriadCard));
        }

        return details.Passive(item) is { } state ? Left(state)
            : catalog.Origins.Supplement.Containers.TryGetValue(item, out var contents) && details.Rewards(contents.Distinct()).Any(c => details.Passive(c.Id) is { } held && Left(held));
    }

    private bool Left(QuestState state) => state.Status is RowStatus.Missing or RowStatus.Available && Starred(state.Link.Section);

    /// <summary>R-2070.</summary>
    public SideCount? Contents(uint item)
        => !spoilers.HidesItem(item) && details.HeldCount(item) is { } held
            ? new SideCount(L.T(details.PackCount(item) is null ? Core.Localization.Text.ContentsObtained : Core.Localization.Text.PackCards), held.Owned, held.Total) : null;

    /// <summary>R-2020.</summary>
    /// <param name="content">A ContentFinderCondition row.</param>
    public NameMark OfDuty(uint content, Func<uint, bool> wished)
    {
        if (!outfits.Known || Find(content)?.Duty is not { } duty)
        {
            return NameMark.None;
        }

        var held = Held();
        return ShopStates.Duty(
            raids.Collected(duty).Where(i => !spoilers.HidesItem(i.Id)).Select(i => ((RowStatus?)(Misses(i.Id) ? RowStatus.Missing : RowStatus.Unknown), held(i.Id))),
            raids.Everything(duty).Any(i => wished(i) && !spoilers.HidesItem(i)));
    }

    /// <summary>R-1970: null when that is not known, not followed, or missing without a star.</summary>
    public bool? Complete(IReadOnlyList<uint> set)
    {
        var starred = Starred(Core.Overview.Sections.Outfit);
        if (!outfits.Known || (!outfits.Follows && !starred))
        {
            return null;
        }

        var (_, missing, counted, left) = Pieces();
        return FittingSets.State(set, counted, missing, left, Held()) switch
        {
            true when outfits.Follows => true,
            false when starred => false, // R-2150
            _ => null,
        };
    }

    private (Core.Outfits.CollectionView View, IReadOnlySet<uint> Missing, IReadOnlySet<uint> Counted, IReadOnlySet<uint> Left) Pieces()
    {
        var view = outfits.View;
        if (!ReferenceEquals(pieces?.View, view))
        {
            var followed = view.Entries.Where(e => !e.Excluded).ToList();
            var all = followed.SelectMany(e => e.Progress.Pieces).ToLookup(p => p.Counting == Core.Outfits.PieceCounting.Counted, p => p.Piece.ItemId);
            pieces = (view, followed.SelectMany(PieceWishes.Missing).ToHashSet(), all[true].ToHashSet(), all[false].ToHashSet());
        }

        return pieces!.Value;
    }

    private bool Hides(WishLink link)
        => link.Section == Core.Overview.Sections.Outfit ? outfits.View.Entries.FirstOrDefault(e => e.Set.SetId == link.SetId) is { } set && spoilers.Hides(set, null) : spoilers.HidesLine(link);

    /// <summary>R-1932: a piece is had wherever it is kept, even in an outfit of the dresser; null when that is not known or not followed.</summary>
    private Func<uint, bool>? Holds()
    {
        return outfits.Known && outfits.Follows ? Held() : null;
    }

    private Func<uint, bool> Held()
    {
        var own = outfits.Holdings;
        IReadOnlySet<uint>[] places = [own.Inventory, own.Saddlebag, own.Retainers, own.Dresser, own.Armoire, Armours.Registered(catalog.Sets, own).ToHashSet()];
        return id => places.Any(p => p.Contains(id));
    }
}
