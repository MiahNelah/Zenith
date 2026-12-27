using Zenith.Core.Collectibles;
using Zenith.Core.Localization;

namespace Zenith.Core.Overview;

/// <summary>Spec R-535, F176: the filters and the groupings of the outfits.</summary>
public static class OutfitFacets
{
    public static IReadOnlyList<Facet> Build(IReadOnlyList<(uint SetId, IReadOnlyList<string> Jobs, int Level)> sets, IReadOnlyList<string> jobOrder)
    {
        ArgumentNullException.ThrowIfNull(sets);
        return
        [
            FacetBuilder.Job(sets.ToDictionary(s => s.SetId, s => s.Jobs), jobOrder),
            Weapons.LevelFacetOf([.. sets.Select(s => (s.SetId, s.Level))]),
        ];
    }

    public const string SourceFacet = "source";
    public const string GenderFacet = "gender";

    /// <summary>What is told of an outfit when all its pieces have it; the rest is about a single item.</summary>
    private const ItemTraits OfAll = ItemTraits.HighQuality | ItemTraits.Trade | ItemTraits.Market | ItemTraits.Armoire;

    /// <summary>Told as soon as one piece has it: accessories are hardly ever dyed.</summary>
    private const ItemTraits OfOne = ItemTraits.Dye | ItemTraits.TwoDyes;

    /// <summary>R-1661: its levels are the highest ones. Null without piece.</summary>
    public static ItemProperties? Whole(IEnumerable<ItemProperties> pieces)
    {
        ArgumentNullException.ThrowIfNull(pieces);
        var all = pieces.ToList();
        return all.Count == 0 ? null
            : new ItemProperties(all.Aggregate(OfAll, (t, p) => t & p.Traits) | all.Aggregate(ItemTraits.None, (t, p) => t | (p.Traits & OfOne)), all.Max(p => p.Rarity), -1, all.Max(p => p.Level)) { Wear = all.Max(p => p.Wear) };
    }

    /// <summary>R-1662: after <see cref="Build"/>: source, gender, item level and what the pieces are.</summary>
    /// <param name="whole">See <see cref="Whole"/>, by outfit.</param>
    public static IReadOnlyList<Facet> More(
        IReadOnlyList<(uint SetId, IReadOnlyList<string> Categories, Outfits.SetGender Gender)> sets, IReadOnlyDictionary<uint, ItemProperties> whole, Func<string, string> categoryName, Language language)
    {
        ArgumentNullException.ThrowIfNull(sets);
        ArgumentNullException.ThrowIfNull(whole);
        ArgumentNullException.ThrowIfNull(categoryName);
        var genders = sets.Select(s => s.Gender).Distinct().Order().ToList();
        return
        [
            new Facet(SourceFacet, Text.ColumnSource,
                [.. sets.SelectMany(s => s.Categories).Distinct(StringComparer.Ordinal).Select(c => new FacetOption(c, categoryName(c))).OrderBy(o => o.Label, StringComparer.CurrentCultureIgnoreCase)],
                sets.ToDictionary(s => s.SetId, s => s.Categories)) { GroupOnly = true }, // the window already has the sources
            .. genders.Count < 2 ? [] : (Facet[])[new Facet(GenderFacet, Text.OutfitGender,
                [.. genders.Select(g => new FacetOption(g.ToString(), Loc.Get(language, GenderName(g))))], sets.ToDictionary(s => s.SetId, s => (IReadOnlyList<string>)[s.Gender.ToString()]))],
            .. ItemFilters.Build(sets.Select(s => s.SetId), id => id, whole, new Dictionary<int, string>(), language).Select(f => f.YesNo ? f : f with { FilterOnly = false }),
        ];
    }

    private static Text GenderName(Outfits.SetGender gender) => gender switch
    {
        Outfits.SetGender.Male => Text.OutfitMale,
        Outfits.SetGender.Female => Text.OutfitFemale,
        Outfits.SetGender.Mixed => Text.OutfitMixed,
        _ => Text.OutfitUnisex,
    };
}
