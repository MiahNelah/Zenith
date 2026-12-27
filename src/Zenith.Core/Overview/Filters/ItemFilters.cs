using System.Globalization;
using Zenith.Core.Localization;

namespace Zenith.Core.Overview;

/// <summary>R-884: what an item is or is not.</summary>
[Flags]
public enum ItemTraits
{
    None = 0,
    Desynthesis = 1 << 0,
    Reduction = 1 << 1,
    Repair = 1 << 2,
    HighQuality = 1 << 3,
    Dye = 1 << 4,
    TwoDyes = 1 << 5,
    Glamour = 1 << 6,
    Crest = 1 << 7,
    Overmeld = 1 << 8,
    Collectable = 1 << 9,
    UniqueItem = 1 << 10,
    Trade = 1 << 11,
    Market = 1 << 12,
    Sell = 1 << 13,
    Discard = 1 << 14,
    Stack = 1 << 15,
    Armoire = 1 << 16,
    PlayerCombat = 1 << 17,
    Restricted = 1 << 18,
}

/// <summary>R-884. <see cref="Slots"/> is negative for what is not worn; 0 elsewhere means nothing to say.</summary>
public readonly record struct ItemProperties(ItemTraits Traits, int Rarity = 0, int Slots = -1, int Level = 0, int Aquarium = 0, int Water = 0, int Price = 0)
{
    /// <summary>R-1112.</summary>
    public Outfits.GenderRestriction Restriction { get; init; }

    /// <summary>R-1660: the level to wear it, 0 for what is not worn.</summary>
    public int Wear { get; init; }

    /// <summary>R-1122: who wears it (ClassJobCategory), 0 for what is not worn.</summary>
    public uint Jobs { get; init; }
}

/// <summary>Spec F87.</summary>
public static class ItemFilters
{
    public const string Yes = "yes";
    public const string No = "no";
    public const string Rarity = "rarity";
    public const string Slots = "slots";
    public const string ItemLevel = "itemLevel";
    public const string Aquarium = "aquarium";
    public const string Water = "water";

    private const int LevelStep = 50;

    private static readonly IReadOnlyDictionary<uint, IReadOnlyList<string>> None = new Dictionary<uint, IReadOnlyList<string>>();
    private static readonly IReadOnlyList<string> InYes = [Yes], InNo = [No];

    /// <summary>In the order of the window.</summary>
    internal static readonly (ItemTraits Trait, Text Label)[] Traits =
    [
        (ItemTraits.Desynthesis, Text.TraitDesynthesis),
        (ItemTraits.Reduction, Text.TraitReduction),
        (ItemTraits.Repair, Text.TraitRepair),
        (ItemTraits.HighQuality, Text.TraitHighQuality),
        (ItemTraits.Collectable, Text.TraitCollectable),
        (ItemTraits.Trade, Text.TraitTrade),
        (ItemTraits.Market, Text.TraitMarket),
        (ItemTraits.Sell, Text.TraitSell),
        (ItemTraits.Discard, Text.TraitDiscard),
        (ItemTraits.UniqueItem, Text.TraitUnique),
        (ItemTraits.Stack, Text.TraitStack),
        (ItemTraits.Dye, Text.TraitDye),
        (ItemTraits.TwoDyes, Text.TraitTwoDyes),
        (ItemTraits.Glamour, Text.TraitGlamour),
        (ItemTraits.Armoire, Text.TraitArmoire),
        (ItemTraits.Crest, Text.TraitCrest),
        (ItemTraits.Overmeld, Text.TraitOvermeld),
        (ItemTraits.PlayerCombat, Text.TraitPlayerCombat),
        (ItemTraits.Restricted, Text.TraitRestricted),
    ];

    /// <summary>R-880: from the English description.</summary>
    public static bool Reserved(string? description) => description?.Trim() == "Fits: Game Masters";

    public static string IdOf(ItemTraits trait) => $"trait.{trait}";

    /// <summary>The lists of choices, then the properties; only what tells the items of these lines apart.</summary>
    public static IReadOnlyList<Facet> Build(
        IEnumerable<uint> lines, Func<uint, uint> itemOf, IReadOnlyDictionary<uint, ItemProperties> items, IReadOnlyDictionary<int, string> waters, Language language, bool gear = false)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(itemOf);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(waters);
        ItemProperties? Read(uint line) => itemOf(line) is not 0 and var item && items.TryGetValue(item, out var found) ? found : null;
        var known = lines.Distinct().Select(Read).OfType<ItemProperties>().ToList();
        var facets = new List<Facet>();
        void Choices(string id, Text label, Func<ItemProperties, int> valueOf, int least, Func<int, string> nameOf)
        {
            var values = known.Select(valueOf).Distinct().Order().ToList();
            if (values.Count < 2)
            {
                return;
            }

            var keys = values.Where(v => v >= least).ToDictionary(v => v, v => (IReadOnlyList<string>)[v.ToString(CultureInfo.InvariantCulture)]);
            facets.Add(new Facet(id, label, [.. keys.Select(k => new FacetOption(k.Value[0], nameOf(k.Key)))], None)
            {
                FilterOnly = true,
                KeysOf = line => Read(line) is { } item ? keys.GetValueOrDefault(valueOf(item)) ?? [] : [],
            });
        }

        static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
        Choices(Rarity, Text.FacetRarity, i => i.Rarity, 1, v => RarityName(v) is { } name ? Loc.Get(language, name) : Number(v));
        Choices(ItemLevel, Text.GearItemLevel, i => i.Level <= 0 ? -1 : i.Level / LevelStep * LevelStep, 0, v => $"{Math.Max(1, v)}–{v + LevelStep - 1}");
        Choices(Slots, Text.FacetSlots, i => i.Slots, 0, Number);
        Choices(Aquarium, Text.FacetAquarium, i => i.Aquarium, 1, v => AquariumSize(v) ?? Number(v));
        Choices(Water, Text.FacetWater, i => i.Water, 1, v => waters.GetValueOrDefault(v) is { } name && !string.IsNullOrWhiteSpace(name) ? name : Number(v));
        IReadOnlyList<FacetOption> answers = [new(Yes, Loc.Get(language, Text.AnswerYes)), new(No, Loc.Get(language, Text.AnswerNo))];
        foreach (var (trait, label) in Traits)
        {
            if (known.Select(i => i.Traits.HasFlag(trait)).Distinct().Count() == 2 || (gear && known.Count > 0 && trait is ItemTraits.Glamour or ItemTraits.Armoire)) // R-1051
            {
                facets.Add(new Facet(IdOf(trait), label, answers, None)
                {
                    FilterOnly = true,
                    YesNo = true,
                    KeysOf = line => Read(line) is { } item ? item.Traits.HasFlag(trait) ? InYes : InNo : [],
                });
            }
        }

        return facets;
    }

    /// <summary>The letters of the game, null for another value.</summary>
    public static string? AquariumSize(int size) => size switch { 1 => "S", 2 => "M", 3 => "L", 4 => "XL", _ => null };

    /// <summary>R-885: the choice of a line of the window, and back.</summary>
    public static FilterChoice ChoiceOf(string? key) => key switch { Yes => FilterChoice.Include, No => FilterChoice.Exclude, _ => FilterChoice.Any };

    public static string? KeyOf(FilterChoice choice) => choice switch { FilterChoice.Include => Yes, FilterChoice.Exclude => No, _ => null };

    private static Text? RarityName(int rarity) => rarity switch
    {
        1 => Text.RarityWhite,
        2 => Text.RarityGreen,
        3 => Text.RarityBlue,
        4 => Text.RarityPurple,
        7 => Text.RarityPink,
        _ => null,
    };
}
