using Zenith.Core.Collectibles;
using Zenith.Core.Overview;
using Zenith.Game;
using Zenith.Services;

namespace Zenith.Ui;

/// <summary>Spec F183: what the cards and the pages of the peoples and of the clients say. Framework thread only.</summary>
internal sealed class StandingOverview(GameDataCatalog catalog, SpoilerGuard spoilers, DetailCards details, CraftState character, Func<IReadOnlyList<CollectibleTab>> tabs)
{
    public IReadOnlyList<StandingCard> Cards(CollectibleKind kind)
        => catalog.Standings.GetValueOrDefault(kind) is { } all ? [.. all.Rows.Select(r => Card(kind, all.Details[r.Id]))] : [];

    /// <summary>Null for an unknown one.</summary>
    public StandingCard? Card(CollectibleKind kind, uint id) => catalog.Standings.GetValueOrDefault(kind)?.Details.GetValueOrDefault(id) is { } row ? Card(kind, row) : null;

    private StandingCard Card(CollectibleKind kind, StandingRow row)
        => StandingCards.Card(
            kind, row, details.StandingOf(kind, row), tabs().FirstOrDefault(t => t.Kind == kind) is { } tab && spoilers.Hides(tab, row.Id),
            q => details.QuestStateOf(q)?.Status, spoilers.HidesQuest, details.Rewards(row.Goods.Select(g => g.Item).Distinct()), L.Language) with { Held = row.Currency is { Item: not 0 } money ? character.Held(money.Item) : null };

    public IReadOnlyList<StandingLine> Lines(StandingCard card) => card.Masked ? [] : StandingCards.Lines(card.Row, details.StandingOf(card.Kind, card.Row), Shown, L.Language);

    public IReadOnlyList<(RequestKind Kind, IReadOnlyList<LootItem> Items)> Asked(StandingCard card) => StandingCards.Asked(card, Shown);

    private LootItem? Shown(uint item) => spoilers.HidesItem(item) ? null : details.Rewards([item]).FirstOrDefault();
}
