using Zenith.Core.Sources;
using Dalamud.Plugin.Services;

namespace Zenith.Services;

/// <summary>Loads the source metadata generated offline by Zenith.DataGen (no network access in game, P-0.4).</summary>
internal static class EmbeddedSources
{
    public const string Outfits = "outfit-sources";
    public const string Minions = "minion-sources";
    public const string Mounts = "mount-sources";
    public const string Cards = "card-sources";
    public const string Emotes = "emote-sources";
    public const string Hairstyles = "hairstyle-sources";
    public const string Orchestrion = "orchestrion-sources";
    public const string FashionAccessories = "fashion-sources";
    public const string Facewear = "facewear-sources";
    public const string BlueMagic = "bluemagic-sources";
    public const string Beasts = "beast-sources";

    public const string Bardings = "barding-sources"; // R-472

    /// <summary>Only patches (R-254): achievement sources come from the game.</summary>
    public const string Achievements = "achievement-sources";

    private static readonly Lazy<EventCalendar> Calendar = new(() => EventCalendar.Parse(Read("FestivalPeriod.csv")));

    private static readonly Lazy<IReadOnlyDictionary<uint, IReadOnlyList<uint>>> Weathers = new(() => Core.Collectibles.Vistas.ParseWeathers(Read("VistaWeather.csv") ?? string.Empty));

    /// <summary>R-2130: the weathers that the vistas need.</summary>
    public static IReadOnlyDictionary<uint, IReadOnlyList<uint>> VistaWeathers => Weathers.Value;

    /// <summary>R-1160.</summary>
    public static EventCalendar Events => Calendar.Value;

    /// <summary>Spec R-182: the file of the client language if present, else the English one.</summary>
    public static SourceMetadata Load(IPluginLog log, string baseName, string languageSuffix)
    {
        var json = Read(languageSuffix.Length > 0 ? $"{baseName}.{languageSuffix}.json" : null) ?? Read($"{baseName}.json");
        if (json is null)
        {
            log.Warning("Embedded resource {Name} is missing; items will have no sources.", baseName);
            return SourceMetadata.Empty;
        }

        var result = SourceMetadataSerializer.Parse(json);
        foreach (var diagnostic in result.Diagnostics.Take(20))
        {
            log.Warning("{File}: {Diagnostic}", baseName, diagnostic);
        }

        var english = languageSuffix.Length > 0 && Read($"{baseName}.json") is { } original ? SourceMetadataSerializer.Parse(original).Metadata : result.Metadata;
        return Events.Stamp(result.Metadata, english); // R-1161
    }

    private static readonly Dictionary<Core.Collectibles.CollectibleKind, string> Files = new()
    {
        [Core.Collectibles.CollectibleKind.Minion] = Minions,
        [Core.Collectibles.CollectibleKind.Mount] = Mounts,
        [Core.Collectibles.CollectibleKind.TripleTriadCard] = Cards,
        [Core.Collectibles.CollectibleKind.Emote] = Emotes,
        [Core.Collectibles.CollectibleKind.Hairstyle] = Hairstyles,
        [Core.Collectibles.CollectibleKind.Orchestrion] = Orchestrion,
        [Core.Collectibles.CollectibleKind.FashionAccessory] = FashionAccessories,
        [Core.Collectibles.CollectibleKind.Facewear] = Facewear,
        [Core.Collectibles.CollectibleKind.BlueMagic] = BlueMagic,
        [Core.Collectibles.CollectibleKind.Beast] = Beasts,
        [Core.Collectibles.CollectibleKind.Barding] = Bardings,
    };

    /// <summary>R-1321: the collections whose sources are texts.</summary>
    public static IReadOnlyCollection<Core.Collectibles.CollectibleKind> Written => Files.Keys;

    /// <summary>R-1383.</summary>
    public static SourceMetadata OriginalOutfits => Read($"{Outfits}.json") is { } json ? SourceMetadataSerializer.Parse(json).Metadata : SourceMetadata.Empty;

    /// <summary>R-1321: in English, with the names of the English game.</summary>
    public static SourceMetadata Original(Core.Collectibles.CollectibleKind kind)
        => Files.TryGetValue(kind, out var file) && Read($"{file}.json") is { } json ? SourceMetadataSerializer.Parse(json).Metadata : SourceMetadata.Empty;

    /// <summary>Spec R-183: generated category names of a language.</summary>
    /// <summary>R-201: patch of each entry, per source file; empty if the resource is missing or invalid.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyDictionary<uint, string>> LoadPatches()
        => Core.Overview.PatchTable.Parse(Read("patches.json"));

    /// <summary>Patches of one source file (same base names as the sources).</summary>
    public static IReadOnlyDictionary<uint, string> PatchesOf(IReadOnlyDictionary<string, IReadOnlyDictionary<uint, string>> table, string baseName)
        => table.TryGetValue(baseName, out var patches) ? patches : new Dictionary<uint, string>();

    public static IReadOnlyDictionary<string, string> LoadCategoryNames(string languageSuffix)
        => SourceMetadataSerializer.ParseCategoryNames(Read($"categories.{languageSuffix}.json"));

    /// <summary>R-500.</summary>
    public static IReadOnlyList<Core.Collectibles.RelicSeries> LoadRelics() => Core.Collectibles.Relics.Parse(Read("relics.json"));

    /// <summary>R-682.</summary>
    public static IReadOnlyDictionary<uint, IReadOnlyList<Core.Collectibles.LootGroup>> LoadLoot() => Core.Collectibles.Loot.Parse(Read("loot.json"));

    /// <summary>R-1150.</summary>
    public static Core.Collectibles.Coffers LoadCoffers() => Core.Collectibles.Coffers.Parse(Read("DungeonCoffer.csv")); // R-2455

    public static IReadOnlyList<Core.Collectibles.PrizeGame> LoadPrizes() => Core.Collectibles.Prizes.Parse(Read("MinigamePrize.csv"), Read("FieldOpCoffer.csv"));

    /// <summary>R-1330.</summary>
    public static Core.Collectibles.VoyageData LoadVoyages() => Core.Collectibles.Voyages.Parse(Read("SubmarineDrop.csv"), Read("AirshipDrop.csv"), Read("SubmarineUnlock.csv"), Read("AirshipUnlock.csv"));

    /// <summary>R-690.</summary>
    public static Core.Collectibles.Supplement LoadSupplement() => Core.Collectibles.Supplement.Parse(Read("supplement.json")).Adding(Read("ItemSupplementExtra.csv")) /* R-1155 */;

    /// <summary>R-743.</summary>
    public static Core.Collectibles.Salvage LoadSalvage() => Core.Collectibles.Salvage.Parse(Read("salvage.json"));

    /// <summary>R-734.</summary>
    public static IReadOnlyDictionary<uint, Core.Collectibles.FishGuide> LoadFishing() => Core.Collectibles.FishGuides.Parse(Read("fishing.json"));

    /// <summary>R-936.</summary>
    public static Core.Overview.ExpansionRanges LoadExpansions() => Core.Overview.ExpansionRanges.Parse(Read("expansions.json"));

    /// <summary>R-945.</summary>
    public static Core.Overview.QuestPatches LoadQuestPatches() => Core.Overview.QuestPatches.Parse(Read("quest-patches.json"));

    private static string? Read(string? file)
    {
        if (file is null)
        {
            return null;
        }

        using var stream = typeof(EmbeddedSources).Assembly.GetManifestResourceStream("Zenith." + file);
        if (stream is null)
        {
            return null;
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
