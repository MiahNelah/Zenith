using System.Globalization;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-473: a Leve row; <see cref="TypeKey"/> is the English name of its assignment type, <see cref="Type"/> its row.</summary>
public sealed record LeveRow(
    uint Id, string? Name, uint Icon, int Level, uint Type, string? TypeKey, string? Region, string? Zone, int? Expansion, string? Description = null, string? TypeName = null);

public sealed record LeveCatalog(
    IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyDictionary<uint, string> Patches, IReadOnlyList<Facet> Facets);

/// <summary>Spec F44, levequests.</summary>
public static class Leves
{
    public const string RegionFacet = FacetBuilder.RegionFacet;
    public const string CompanyFacet = "company";
    public const string AnyCompany = "any";
    public const string NoCompany = "none";

    private const uint FirstCompanyType = 13;

    /// <summary>R-475: 1 to 3 (GrandCompany row) for the Grand Company leves, else 0.</summary>
    public static uint CompanyOf(uint type) => type is >= FirstCompanyType and < FirstCompanyType + 3 ? type - FirstCompanyType + 1 : 0;

    /// <param name="companies">Names of the Grand Companies, by row (1 to 3).</param>
    public static LeveCatalog Build(IEnumerable<LeveRow> rows, IReadOnlyDictionary<uint, string> companies, Language language)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(companies);
        var leves = rows.Where(r => r.Id != 0 && !string.IsNullOrWhiteSpace(r.Name)).DistinctBy(r => r.Id).ToList();
        var result = new List<RawCollectible>();
        var sources = new Dictionary<uint, IReadOnlyList<SetSource>>();
        var patches = new Dictionary<uint, string>();
        foreach (var leve in leves)
        {
            result.Add(new RawCollectible(leve.Id, leve.Name, leve.Icon, (Math.Max(0, leve.Level) * 10000) + (int)Math.Min(leve.Id, 9999), 0, null, leve.Description));
            var parts = new[] { leve.Zone?.Trim(), leve.Level > 0 ? Loc.Format(language, Text.FishLevel, leve.Level) : null }.Where(p => !string.IsNullOrEmpty(p));
            sources[leve.Id] = [new SetSource(string.IsNullOrWhiteSpace(leve.TypeKey) ? SourceCategories.Unknown : leve.TypeKey.Trim(), string.Join(", ", parts)) { Facts = new SourceFacts { Place = leve.Zone?.Trim(), Level = leve.Level } }];
            if (leve.Expansion is >= 0 and var expansion)
            {
                patches[leve.Id] = Expansions.Patch(expansion);
            }
        }

        static IReadOnlyDictionary<uint, IReadOnlyList<string>> Values(IEnumerable<LeveRow> all, Func<LeveRow, IReadOnlyList<string>> keys)
            => all.ToDictionary(l => l.Id, keys);

        IReadOnlyList<FacetOption> companyOptions =
        [
            new(AnyCompany, Loc.Get(language, Text.LeveAnyCompany)),
            .. companies.Where(c => c.Key is >= 1 and <= 3).OrderBy(c => c.Key).Select(c => new FacetOption(CompanyKey(c.Key), c.Value)),
            new(NoCompany, Loc.Get(language, Text.LeveNoCompany)),
        ];
        return new LeveCatalog(result, new SourceMetadata(sources), patches,
        [
            FacetBuilder.Region([.. leves.Select(l => (l.Id, l.Region, l.Expansion))]),
            new Facet(CompanyFacet, Text.FacetCompany, companyOptions, Values(leves, l => CompanyOf(l.Type) is var c and not 0 ? [AnyCompany, CompanyKey(c)] : [NoCompany])) { NotGroup = AnyCompany },
            Weapons.LevelFacetOf(leves.Select(l => (l.Id, l.Level)).ToList()),
            new Facet(FacetBuilder.JobFacet, Text.FacetJob, // R-531: the filter by source already covers it
                [.. leves.Where(l => !string.IsNullOrWhiteSpace(l.TypeKey)).DistinctBy(l => l.Type).OrderBy(l => l.Type).Select(l => new FacetOption(l.TypeKey!, l.TypeName ?? l.TypeKey!))],
                Values(leves, l => string.IsNullOrWhiteSpace(l.TypeKey) ? [] : [l.TypeKey])) { GroupOnly = true },
        ]);
    }

    private static string CompanyKey(uint company) => company.ToString(CultureInfo.InvariantCulture);
}
