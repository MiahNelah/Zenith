using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using Zenith.Core.Collectibles;
using Zenith.Game;
using Zenith.Services;

namespace Zenith.Ui;

/// <summary>Spec F196: what the cards of the hunting logs say. Framework thread only.</summary>
internal sealed class LogOverview(IDataManager data, GameDataCatalog catalog, DetailCards details, CraftState character, JobOverview jobs)
{
    private const uint FirstSeals = 19; // Item: 20 to 22, by company

    public IReadOnlyList<LogCard> Cards() => LogCards.Build(catalog.HuntingLogs, details.LogOf, details.LogDone, character.Company, L.Language);

    /// <summary>The class of a log, null for a company.</summary>
    public JobRow? ClassOf(LogCard card) => card.Company ? null : catalog.Jobs.Details.GetValueOrDefault(card.Owner);

    /// <summary>Of its class, or the seals of its company.</summary>
    public uint IconOf(LogCard card) => ClassOf(card)?.Icon ?? (card.Company ? data.GetExcelSheet<Item>().GetRowOrDefault(FirstSeals + card.Owner)?.Icon ?? 0u : 0u);

    public uint PictureOf(LogCard card) => ClassOf(card) is { } job ? jobs.PictureOf(job) : 0;
}
