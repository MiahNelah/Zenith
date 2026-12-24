using System.Globalization;
using System.Text.Json;
using CollectionTracker.Core.Localization;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-740: what an item may give. <see cref="Chance"/>: per thousand; 0 for a chance or a quantity that is not known.</summary>
public sealed record SalvageResult(uint Item, int Chance, int Min, int Max)
{
    public string Quantity => Max <= 0 ? string.Empty : Min == Max ? $"{Max}x" : $"{Min}-{Max}x";

    /// <summary>R-742: empty when not known.</summary>
    public string Percent(Language language)
    {
        const int Rounded = 100; // 10 %
        if (Chance <= 0)
        {
            return string.Empty;
        }

        var value = Math.Round(Chance / 10m, Chance >= Rounded ? 0 : 1, MidpointRounding.AwayFromZero).ToString("0.#", CultureInfo.InvariantCulture);
        return language is Language.French or Language.German ? $"{value.Replace('.', ',')} %" : $"{value}%";
    }
}

/// <summary>Spec R-743: the results by item, the most likely first.</summary>
public sealed record Salvage
{
    private const int Version = 1;
    private const int Thousand = 1000;

    private static readonly IReadOnlyDictionary<uint, IReadOnlyList<SalvageResult>> Nothing = new Dictionary<uint, IReadOnlyList<SalvageResult>>();

    public static readonly Salvage Empty = new();

    public IReadOnlyDictionary<uint, IReadOnlyList<SalvageResult>> Desynthesis { get; init; } = Nothing;

    public IReadOnlyDictionary<uint, IReadOnlyList<SalvageResult>> Reduction { get; init; } = Nothing;

    /// <summary>R-1361: what the game marks and whose results are known.</summary>
    /// <param name="mark">What the game says of the item, 0 for nothing.</param>
    public bool Reduces(uint item, uint mark) => mark > 0 && Reduction.GetValueOrDefault(item) is { Count: > 0 };

    /// <summary>The file ItemSupplement.csv of LuminaSupplemental.</summary>
    public static Salvage FromCsv(string itemSupplement)
    {
        const uint DesynthesisKind = 1;
        const uint ReductionKind = 2;
        static uint Number(string cell) => uint.TryParse(cell, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : 0;
        static int Chance(string cell)
            => decimal.TryParse(cell, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var percent) && percent > 0
                ? (int)Math.Clamp(Math.Round(percent * 10, MidpointRounding.AwayFromZero), 1, Thousand)
                : 0;

        var rows = SupplementalCsv.Cells(itemSupplement, "SourceItemId", "ItemId", "ItemSupplementSource", "Min", "Max", "Probability")
            .Select(c => (Source: Number(c[0]), Kind: Number(c[2]), Result: new SalvageResult(Number(c[1]), Chance(c[5]), (int)Number(c[3]), (int)Number(c[4]))))
            .Where(r => r.Source != 0 && r.Result.Item != 0)
            .ToLookup(r => r.Kind);
        IReadOnlyDictionary<uint, IReadOnlyList<SalvageResult>> Group(uint kind)
            => rows[kind].GroupBy(r => r.Source).ToDictionary(g => g.Key, g => (IReadOnlyList<SalvageResult>)[.. g.Select(r => r.Result).DistinctBy(r => r.Item).OrderByDescending(r => r.Chance).ThenBy(r => r.Item)]);
        return new Salvage { Desynthesis = Group(DesynthesisKind), Reduction = Group(ReductionKind) };
    }

    /// <summary>Item, chance, then a negative number when the quantity is not one: -(minimum × 1000 + maximum + 1).</summary>
    public string Serialize()
    {
        static IEnumerable<long> Numbers(SalvageResult r) => r is { Min: 1, Max: 1 } ? [r.Item, r.Chance] : [r.Item, r.Chance, -(((long)r.Min * Thousand) + r.Max + 1)];
        static SortedDictionary<uint, IEnumerable<long>> Map(IReadOnlyDictionary<uint, IReadOnlyList<SalvageResult>> map) => new(map.ToDictionary(m => m.Key, m => m.Value.SelectMany(Numbers)));
        return JsonSerializer.Serialize(new { version = Version, desynthesis = Map(Desynthesis), reduction = Map(Reduction) });
    }

    /// <summary>Never throws: an invalid document gives nothing.</summary>
    public static Salvage Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Empty;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            return root.GetProperty("version").GetInt32() != Version ? Empty : new Salvage { Desynthesis = Map(root.GetProperty("desynthesis")), Reduction = Map(root.GetProperty("reduction")) };
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException or ArgumentException)
        {
            return Empty;
        }
    }

    private static Dictionary<uint, IReadOnlyList<SalvageResult>> Map(JsonElement map)
        => map.EnumerateObject().ToDictionary(p => uint.Parse(p.Name, NumberStyles.None, CultureInfo.InvariantCulture), p => (IReadOnlyList<SalvageResult>)Results([.. p.Value.EnumerateArray().Select(n => n.GetInt32())]));

    private static List<SalvageResult> Results(int[] numbers)
    {
        var results = new List<SalvageResult>();
        for (var i = 0; i < numbers.Length; i += 2)
        {
            if (i + 1 >= numbers.Length || numbers[i] <= 0 || numbers[i + 1] < 0)
            {
                throw new FormatException("result");
            }

            var (min, max) = (1, 1);
            if (i + 2 < numbers.Length && numbers[i + 2] < 0)
            {
                (min, max) = Math.DivRem(-numbers[i + 2] - 1, Thousand);
            }

            results.Add(new SalvageResult((uint)numbers[i], numbers[i + 1], min, max));
            i += (min, max) == (1, 1) ? 0 : 1;
        }

        return results;
    }
}
