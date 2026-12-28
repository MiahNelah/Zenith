using Zenith.Core.Collectibles;
using Zenith.Core.Overview;
using Zenith.Game;

namespace Zenith.Ui;

/// <summary>Spec F203: the loot of a duty, with what the character has of it. Framework thread only.</summary>
internal sealed class LootOverview(GameDataCatalog catalog, SpoilerGuard spoilers, DetailCards details, RaidOverview raids, OutfitView outfits)
{
    private static readonly WishLink Nowhere = new(string.Empty, 0, null);

    /// <summary>What the character has is read.</summary>
    public bool Ready => outfits.Known;

    public DutyRow? Find(uint content) => DutyLoots.Find(catalog.AllDuties.Details.Values, content);

    public IReadOnlyList<LootSection> Sections(DutyRow duty)
    {
        var holds = Holds();
        return DutyLoots.Sections(duty, catalog.LootOf(duty), raids.Everything(duty), id => spoilers.HidesItem(id) || details.Rewards([id]) is not [var item] ? null
            : item is { Equipment: true, State: null } && holds is not null ? item with { State = new QuestState(holds(id) ? RowStatus.Owned : RowStatus.Missing, string.Empty, Nowhere) } : item, details.BossName, L.Language);
    }

    /// <summary>R-1932: a piece is had wherever it is kept, even in an outfit of the dresser; null when that is not known or not followed.</summary>
    private Func<uint, bool>? Holds()
    {
        if (!outfits.Known || !outfits.Follows)
        {
            return null;
        }

        var own = outfits.Holdings;
        IReadOnlySet<uint>[] places = [own.Inventory, own.Saddlebag, own.Retainers, own.Dresser, own.Armoire, Armours.Registered(catalog.Sets, own).ToHashSet()];
        return id => places.Any(p => p.Contains(id));
    }
}
