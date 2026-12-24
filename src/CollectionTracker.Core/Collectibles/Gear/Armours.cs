using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Search;
using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-640: a worn piece that is not a weapon; <see cref="Jobs"/> the jobs that use it.</summary>
public sealed record ArmourRow(uint Id, string? Name, uint Icon, int Level, int ItemLevel, EquipSlot Slot, IReadOnlyList<string> Jobs, bool Legacy = false);

/// <summary><see cref="Types"/>: slot name of each piece (R-641); <see cref="Sets"/>: first set of the pieces that have one (R-644).</summary>
public sealed record ArmourCatalog(
    IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyDictionary<uint, string> Patches, IReadOnlyList<Facet> Facets,
    IReadOnlyDictionary<uint, string> Types, IReadOnlyDictionary<uint, uint> Sets)
{
    /// <summary>R-661.</summary>
    public IReadOnlyList<RelicLine> Lines { get; init; } = [];
}

/// <summary>Spec F59.</summary>
public static class Armours
{
    public const string Armour = "Armour";
    public const string Accessories = "Accessories";

    /// <summary>R-647.</summary>
    public const string OutfitFacet = "outfit";
    public const string InOutfit = "in";
    public const string NoOutfit = "none";

    /// <param name="jobOrder">Job names in display order (R-506).</param>
    public static ArmourCatalog Build(IEnumerable<ArmourRow> pieces, IReadOnlyList<OutfitSet> sets, IReadOnlyList<string> jobOrder, Language language, IReadOnlyList<RelicSeries>? series = null)
    {
        ArgumentNullException.ThrowIfNull(pieces);
        ArgumentNullException.ThrowIfNull(sets);
        ArgumentNullException.ThrowIfNull(jobOrder);
        var all = pieces.Where(p => p.Id != 0 && p.Icon != 0 && !string.IsNullOrWhiteSpace(p.Name) && p.Slot is not (EquipSlot.MainHand or EquipSlot.OffHand)).DistinctBy(p => p.Id).ToList();
        var used = all.Select(p => p.Slot).ToHashSet();
        var labels = used.ToDictionary(s => s, s => Loc.Get(language, SlotLabel(s)));
        var keys = used.ToDictionary(s => s, s => (IReadOnlyList<string>)[s.ToString()]);
        var firstSet = new Dictionary<uint, uint>();
        foreach (var set in sets)
        {
            foreach (var piece in set.Pieces)
            {
                firstSet.TryAdd(piece.ItemId, set.SetId);
            }
        }

        // R-660, R-661: the relic pieces and their stages.
        var byId = all.ToDictionary(p => p.Id);
        var relics = Relics.Build([.. (series ?? []).Where(s => Relics.IsArmour(s.Key))],
            id => byId.TryGetValue(id, out var p) ? new RelicItem(p.Name, p.Icon, string.Join(", ", p.Jobs)) : null, language);
        var stageOf = relics.Lines
            .SelectMany(l => l.Stages.Select((id, i) => (Id: id, l.Series, Stage: l.Stages.Count > 1 ? $", {Loc.Format(language, Text.RelicStage, i + 1, l.Stages.Count)}" : string.Empty)))
            .ToDictionary(s => s.Id);
        SetSource SourceOf(ArmourRow p)
        {
            var levels = Loc.Format(language, Text.WeaponLevels, p.Level, p.ItemLevel);
            var facts = new SourceFacts { Level = p.Level, ItemLevel = p.ItemLevel }; // R-900
            return stageOf.TryGetValue(p.Id, out var stage) ? new SetSource(stage.Series, levels + stage.Stage) { Facts = facts }
                : new SetSource(p.Legacy ? SourceCategories.Legacy : IsAccessory(p.Slot) ? Accessories : Armour, levels) { Facts = facts };
        }

        IReadOnlyList<string> inOutfit = [InOutfit], noOutfit = [NoOutfit];
        return new ArmourCatalog(
            [.. all.Select(p => new RawCollectible(p.Id, p.Name, p.Icon, (Math.Clamp(p.ItemLevel, 0, 99_999) * 100) + Math.Clamp(p.Level, 0, 99)))],
            new SourceMetadata(all.ToDictionary(p => p.Id, p => (IReadOnlyList<SetSource>)[SourceOf(p)])),
            all.ToDictionary(p => p.Id, p => relics.Patches.GetValueOrDefault(p.Id) ?? Expansions.Patch(Fishing.ExpansionOfLevel(p.Level))), // R-511
            [
                new Facet(FacetBuilder.TypeFacet, Text.FacetType, [.. used.Order().Select(s => new FacetOption(s.ToString(), labels[s]))], all.ToDictionary(p => p.Id, p => keys[p.Slot])),
                FacetBuilder.Job(all.ToDictionary(p => p.Id, p => p.Jobs), jobOrder),
                Weapons.LevelFacetOf([.. all.Select(p => (p.Id, p.Level))]),
                new Facet(OutfitFacet, Text.FacetOutfit, [new FacetOption(InOutfit, Loc.Get(language, Text.OutfitIn)), new FacetOption(NoOutfit, Loc.Get(language, Text.OutfitNone))],
                    all.ToDictionary(p => p.Id, p => firstSet.ContainsKey(p.Id) ? inOutfit : noOutfit)) { FilterOnly = true }, // R-647
            ],
            all.ToDictionary(p => p.Id, p => labels[p.Slot]),
            all.Where(p => firstSet.ContainsKey(p.Id)).ToDictionary(p => p.Id, p => firstSet[p.Id]))
        {
            Lines = [.. relics.Lines.Select(l => l with { Name = Names.Capitalize(byId[l.Stages[0]].Name!.Trim()) })],
        };
    }

    public static Text SlotLabel(EquipSlot slot) => slot switch
    {
        EquipSlot.MainHand => Text.SlotMainHand,
        EquipSlot.OffHand => Text.SlotOffHand,
        EquipSlot.Head => Text.SlotHead,
        EquipSlot.Body => Text.SlotBody,
        EquipSlot.Hands => Text.SlotHands,
        EquipSlot.Legs => Text.SlotLegs,
        EquipSlot.Feet => Text.SlotFeet,
        EquipSlot.Earrings => Text.SlotEarrings,
        EquipSlot.Necklace => Text.SlotNecklace,
        EquipSlot.Bracelets => Text.SlotBracelets,
        _ => Text.SlotRing,
    };

    private static bool IsAccessory(EquipSlot slot) => slot is EquipSlot.Earrings or EquipSlot.Necklace or EquipSlot.Bracelets or EquipSlot.Ring;

    /// <summary>R-642: pieces registered in a set of the dresser.</summary>
    public static IEnumerable<uint> Registered(IReadOnlyList<OutfitSet> sets, OwnershipSnapshot ownership)
    {
        ArgumentNullException.ThrowIfNull(sets);
        ArgumentNullException.ThrowIfNull(ownership);
        return sets.SelectMany(s => s.Pieces.Where(p => ownership.RegisteredSlots(s.SetId).Contains(p.Slot))).Select(p => p.ItemId);
    }
}
