using System.Globalization;
using CollectionTracker.Core.Localization;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-1150. <see cref="Chance"/>: in percent, null when not known.</summary>
public sealed record Prize(uint Item, uint Min = 1, uint Max = 1, decimal? Chance = null)
{
    /// <summary>Empty for one.</summary>
    public string Quantity => Max <= 1 ? string.Empty : string.Create(CultureInfo.InvariantCulture, $"{(Min == Max ? string.Empty : $"{Min}-")}{Max}");

    public string Percent(Language language)
    {
        if (Chance is not { } chance)
        {
            return string.Empty;
        }

        var value = chance.ToString("0.##", CultureInfo.InvariantCulture);
        return language is Language.French or Language.German ? $"{value.Replace('.', ',')} %" : $"{value}%";
    }
}

/// <summary>R-1150: the prizes of a rank: see <see cref="Prizes"/>.</summary>
public sealed record PrizeTier(int Rank, IReadOnlyList<Prize> Items);

/// <summary>R-1150: a game of chance, kept by <see cref="Npc"/>, or the coffers of a field operation, without one.</summary>
public sealed record PrizeGame(uint Id, uint Npc, string Type, IReadOnlyList<PrizeTier> Tiers)
{
    /// <summary>R-1154: null for a game.</summary>
    public FieldCoffers? Field => Prizes.Fields.GetValueOrDefault(Type);
}

/// <summary>R-1154: a TerritoryType row, and how the coffers are found.</summary>
public sealed record FieldCoffers(uint Territory, Text Kind);

/// <summary>Spec F113.</summary>
public static class Prizes
{
    public const string KupoOfFortune = "KupoOfFortune";
    public const string CosmicFortune = "CosmicFortune";
    public const int VeryRare = 11;
    public const int Rare = 12;
    public const int Uncommon = 13;
    public const int Common = 14;
    public const int Gold = 21;
    public const int Silver = 22;
    public const int Bronze = 23;

    private const uint FirstField = 1000;

    private static readonly Dictionary<string, int> Ranks = new(StringComparer.Ordinal)
    {
        ["FirstPrize"] = 1, ["SecondPrize"] = 2, ["ThirdPrize"] = 3, ["FourthPrize"] = 4, ["FifthPrize"] = 5,
        ["VeryRare"] = VeryRare, ["Rare"] = Rare, ["Uncommon"] = Uncommon, ["Common"] = Common,
        ["Gold"] = Gold, ["Silver"] = Silver, ["Bronze"] = Bronze,
    };

    /// <summary>R-1154: the types of FieldOpCoffer.csv.</summary>
    internal static IReadOnlyDictionary<string, FieldCoffers> Fields { get; } = new Dictionary<string, FieldCoffers>(StringComparer.Ordinal)
    {
        ["Pagos"] = new(763, Text.CofferBunny),
        ["Pyros"] = new(795, Text.CofferBunny),
        ["Hydatos"] = new(827, Text.CofferBunny),
        ["OccultTreasure"] = new(1252, Text.CofferTreasure),
        ["OccultPot"] = new(1252, Text.CofferPot),
        ["OccultGoldenCoffer"] = new(1252, Text.CofferBunny),
        ["OccultNorthHornTreasure"] = new(1346, Text.CofferTreasure),
        ["OccultNorthHornPot"] = new(1346, Text.CofferPot),
        ["OccultNorthHornGoldenCoffer"] = new(1346, Text.CofferBunny),
    };

    /// <summary>MinigamePrize.csv, then FieldOpCoffer.csv of LuminaSupplemental. Never throws: what is not understood is left out.</summary>
    public static IReadOnlyList<PrizeGame> Parse(string? games, string? fields = null)
        =>
        [
            .. Group(Lines(games, "Type", "Tier", "ENpcResidentId").Where(l => l.Npc != 0 && l.Type is KupoOfFortune or CosmicFortune), 1),
            .. Group(Lines(fields, "Type", "ChestType", null).Where(l => Fields.ContainsKey(l.Type)), FirstField),
        ];

    private readonly record struct Line(string Type, uint Npc, int Rank, Prize Prize);

    private static IEnumerable<PrizeGame> Group(IEnumerable<Line> lines, uint first)
        => lines.GroupBy(l => (l.Type, l.Npc)).Select((g, i) => new PrizeGame(
            first + (uint)i, g.Key.Npc, g.Key.Type,
            [.. g.GroupBy(l => l.Rank).OrderBy(t => t.Key).Select(t => new PrizeTier(t.Key, [.. t.Select(l => l.Prize).DistinctBy(p => p.Item).OrderByDescending(p => p.Chance ?? 0)]))]));

    private static IEnumerable<Line> Lines(string? csv, string type, string tier, string? npc)
    {
        string[] columns = ["ItemId", type, tier, "Min", "Max", "Probability", .. npc is null ? (string[])[] : [npc]];
        List<string[]> rows;
        try
        {
            rows = SupplementalCsv.Cells(csv ?? string.Empty, columns);
        }
        catch (FormatException)
        {
            yield break;
        }

        static uint? Whole(string text) => uint.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;
        foreach (var c in rows)
        {
            var keeper = npc is null ? 0 : Whole(c[6]);
            if (Whole(c[0]) is { } item and not 0 && keeper is { } by && Ranks.TryGetValue(c[2], out var rank))
            {
                var least = Math.Max(1, Whole(c[3]) ?? 1);
                decimal? chance = decimal.TryParse(c[5], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var percent) && percent > 0 ? percent : null;
                yield return new Line(c[1], by, rank, new Prize(item, least, Math.Max(least, Whole(c[4]) ?? least), chance));
            }
        }
    }

    /// <summary>R-1151. <paramref name="zone"/>: that of the Cosmic Fortune or of the coffers.</summary>
    public static string Name(PrizeGame game, string? zone, Language language)
    {
        ArgumentNullException.ThrowIfNull(game);
        var name = Loc.Get(language, game.Field?.Kind ?? (game.Type == KupoOfFortune ? Text.PrizeKupo : Text.PrizeCosmic));
        return game.Type == KupoOfFortune || string.IsNullOrWhiteSpace(zone) ? name : game.Field is null ? $"{name} - {zone.Trim()}" : $"{zone.Trim()} - {name}";
    }

    public static string RankLabel(int rank, Language language) => rank switch
    {
        VeryRare => Loc.Get(language, Text.PrizeVeryRare),
        Rare => Loc.Get(language, Text.PrizeRare),
        Uncommon => Loc.Get(language, Text.PrizeUncommon),
        Common => Loc.Get(language, Text.PrizeCommon),
        Gold => Loc.Get(language, Text.CofferGold),
        Silver => Loc.Get(language, Text.CofferSilver),
        Bronze => Loc.Get(language, Text.CofferBronze),
        _ => Loc.Format(language, Text.PrizeRank, rank),
    };

    /// <summary>R-1153: all the prizes of the games a person keeps, by game and rank.</summary>
    public static IReadOnlyList<QuestInfoRow> Kept(string name, IReadOnlyList<(PrizeGame Game, string Label)> games, Func<uint, LootItem?> itemOf, Language language)
    {
        ArgumentNullException.ThrowIfNull(games);
        ArgumentNullException.ThrowIfNull(itemOf);
        return
        [
            new QuestInfoRow(name) { IsHeader = true },
            .. games.SelectMany(g => g.Game.Tiers.SelectMany(t => Table($"{g.Label} - {RankLabel(t.Rank, language)}", t.Items, itemOf, language))),
        ];
    }

    /// <summary>R-1151, R-1152: the prizes of a rank, of every one when null.</summary>
    public static IReadOnlyList<QuestInfoRow> Rows(string name, PrizeGame game, int? rank, Func<uint, LootItem?> itemOf, Language language)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(itemOf);
        var table = Table(string.Empty, [.. game.Tiers.Where(t => rank is null || t.Rank == rank).SelectMany(t => t.Items).DistinctBy(p => p.Item)], itemOf, language);
        return [new QuestInfoRow(name) { IsHeader = true }, .. table is [{ Cells: null }, ..] ? table.Skip(1) : table];
    }

    private static IReadOnlyList<QuestInfoRow> Table(string title, IReadOnlyList<Prize> prizes, Func<uint, LootItem?> itemOf, Language language)
    {
        var known = prizes.Select(p => (Prize: p, Item: itemOf(p.Item))).Where(p => p.Item is not null).ToList();
        return known.Count == 0 ? [] : InfoTable.Section(
            title,
            [new(Text.InfoItem, 0f, true), new(Text.ColumnQuantity, 0.55f), new(Text.ColumnChance, 0.86f)],
            [.. known.Select(p => (Merchants.Line(p.Item!), (IReadOnlyList<InfoCell>)[new InfoCell(p.Item!.Name, p.Item.Icon), new InfoCell(p.Prize.Quantity), new InfoCell(p.Prize.Percent(language))]))],
            language);
    }
}
