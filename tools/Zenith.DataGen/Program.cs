// Offline generator for src/Zenith.Plugin/Resources/*-sources*.json and categories.*.json
// (spec R-65, F14, R-174, R-182, R-183, P-0.4).
// Run by a developer before a release; the plugin itself never accesses the network.
//
//   dotnet run --project tools/Zenith.DataGen -- [resources directory]
//
// Data: FFXIV Collect API (https://ffxivcollect.com); LuminaSupplemental for the loot, the origins of the items,
// the online store and the patch of the items (https://github.com/Critical-Impact/LuminaSupplemental, GPL-3.0);
// GatherBuddy for how to catch the fish (https://github.com/Ottermandias/GatherBuddy, Apache-2.0).
using System.Globalization;
using System.Text.Json;
using Zenith.Core.Collectibles;
using Zenith.Core.Overview;
using Zenith.Core.Sources;

string[] localizedLanguages = ["fr", "de", "ja"];

// "--new": only the bardings and the relics (F44, F47); "--outfits": only the outfits; the other files are left as they are.
var only = args.Contains("--new") ? "barding-sources" : args.Contains("--outfits") ? "outfit-sources" : null;
var onlyNew = only is not null;
var positional = args.Where(a => !a.StartsWith('-')).ToArray();
var resources = positional.Length > 0
    ? positional[0]
    : Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Zenith.Plugin", "Resources");

using var http = new HttpClient();
http.DefaultRequestHeaders.UserAgent.ParseAdd("Zenith-DataGen/1.0");

async Task<string> Csv(string name)
{
    var url = $"https://raw.githubusercontent.com/Critical-Impact/LuminaSupplemental/main/src/LuminaSupplemental.Excel/Generated/{name}.csv";
    Console.WriteLine($"GET {url}");
    return await http.GetStringAsync(new Uri(url));
}

// "--expansions": only the expansion of the items (R-936).
if (args.Contains("--expansions"))
{
    var ranges = ExpansionRanges.FromPatches(await Csv("ItemPatch"));
    var rangesJson = ranges.Serialize();
    if (ranges.Count == 0 || ExpansionRanges.Parse(rangesJson).Serialize() != rangesJson)
    {
        Console.Error.WriteLine("error: expansions.json is empty or does not round-trip.");
        return 1;
    }

    File.WriteAllText(Path.GetFullPath(Path.Combine(resources, "expansions.json")), rangesJson);
    Console.WriteLine($"Wrote {ranges.Count} ranges to expansions.json ({rangesJson.Length} characters)");
    return 0;
}

// "--epic": only the patch of the quests (R-945); those before 4.4 stay as they are in the file, their patches will not change.
if (args.Contains("--epic"))
{
    async Task<string> Mined(string name)
    {
        var url = $"https://raw.githubusercontent.com/xivapi/ffxiv-datamining-patches/master/{name}.json";
        Console.WriteLine($"GET {url}");
        return await http.GetStringAsync(new Uri(url));
    }

    var file = Path.GetFullPath(Path.Combine(resources, "quest-patches.json"));
    var before = QuestPatches.Parse(File.ReadAllText(file));
    var dated = QuestPatches.FromDatamining(await Mined("patchdata/Quest"), await Mined("patchlist"), before);
    var datedJson = dated.Serialize();
    if (before.Count == 0 || dated.Count == 0 || QuestPatches.Parse(datedJson).Serialize() != datedJson)
    {
        Console.Error.WriteLine("error: quest-patches.json is empty or does not round-trip.");
        return 1;
    }

    File.WriteAllText(file, datedJson);
    Console.WriteLine($"Wrote {dated.Count} ranges to quest-patches.json ({datedJson.Length} characters)");
    return 0;
}

// "--coffers": only where each coffer of a duty stands in its loot (R-2455).
if (args.Contains("--coffers"))
{
    var coffers = Coffers.FromSupplemental(await Csv("DungeonBoss"), await Csv("DungeonChest"));
    File.WriteAllText(Path.GetFullPath(Path.Combine(resources, "DungeonCoffer.csv")), coffers);
    Console.WriteLine($"Wrote {Coffers.Parse(coffers).Count} coffers to DungeonCoffer.csv");
    return 0;
}

// "--loot": only the loot of the duties (R-682) and the origins of the items (R-690).
if (args.Contains("--loot"))
{
    var loot = Loot.FromSupplemental(
        await Csv("DungeonBoss"), await Csv("DungeonBossChest"), await Csv("DungeonBossDrop"), await Csv("DungeonChest"), await Csv("DungeonChestItem"), await Csv("DungeonDrop"));
    var lootJson = Loot.Serialize(loot);
    if (loot.Count == 0 || Loot.Parse(lootJson).Sum(d => d.Value.Sum(g => g.Items.Count)) != loot.Sum(d => d.Value.Sum(g => g.Items.Count)))
    {
        Console.Error.WriteLine("error: loot.json is empty or does not round-trip.");
        return 1;
    }

    File.WriteAllText(Path.GetFullPath(Path.Combine(resources, "loot.json")), lootJson);
    Console.WriteLine($"Wrote the loot of {loot.Count} duties to loot.json ({lootJson.Length} characters)");

    File.WriteAllText(Path.GetFullPath(Path.Combine(resources, "FieldOpCoffer.csv")), (await Csv("FieldOpCoffer")).TrimStart('\uFEFF').ReplaceLineEndings("\n")); // R-1154
    foreach (var voyages in new[] { "SubmarineDrop", "AirshipDrop", "SubmarineUnlock", "AirshipUnlock" }) // R-1330
    {
        File.WriteAllText(Path.GetFullPath(Path.Combine(resources, $"{voyages}.csv")), (await Csv(voyages)).TrimStart('\uFEFF').ReplaceLineEndings("\n"));
    }

    var given = await Csv("ItemSupplement");
    var salvage = Salvage.FromCsv(given); // R-743
    var salvageJson = salvage.Serialize();
    if (salvage.Desynthesis.Count == 0 || salvage.Reduction.Count == 0 || Salvage.Parse(salvageJson).Serialize() != salvageJson)
    {
        Console.Error.WriteLine("error: salvage.json is empty or does not round-trip.");
        return 1;
    }

    File.WriteAllText(Path.GetFullPath(Path.Combine(resources, "salvage.json")), salvageJson);
    Console.WriteLine($"Wrote the results of {salvage.Desynthesis.Count} desynthesized and {salvage.Reduction.Count} reduced items to salvage.json ({salvageJson.Length} characters)");

    var supplement = Supplement.FromCsv(
        given, await Csv("MobDrop"), await Csv("MobSpawn"), await Csv("FateItem"), await Csv("StoreItem"), await Csv("UnobtainableItem"), await Csv("ENpcShop"));
    var supplementJson = supplement.Serialize();
    if (supplement.Containers.Count == 0 || Supplement.Parse(supplementJson).Serialize() != supplementJson)
    {
        Console.Error.WriteLine("error: supplement.json is empty or does not round-trip.");
        return 1;
    }

    File.WriteAllText(Path.GetFullPath(Path.Combine(resources, "supplement.json")), supplementJson);
    Console.WriteLine($"Wrote {supplement.Containers.Count} containers, {supplement.Drops.Count} drops and {supplement.Fates.Count} FATEs to supplement.json ({supplementJson.Length} characters)");
    return 0;
}

// "--fish": only how to catch the fish (R-734).
if (args.Contains("--fish"))
{
    const string list = "https://api.github.com/repos/Ottermandias/GatherBuddy/contents/GatherBuddy.GameData/Data/Fish";
    Console.WriteLine($"GET {list}");
    using var folder = JsonDocument.Parse(await http.GetStringAsync(new Uri(list)));
    var files = folder.RootElement.EnumerateArray()
        .Select(f => (Name: f.GetProperty("name").GetString()!, Url: f.GetProperty("download_url").GetString()!))
        .Where(f => f.Name.StartsWith("Data", StringComparison.Ordinal) && Version.TryParse(Path.GetFileNameWithoutExtension(f.Name)[4..], out _))
        .OrderBy(f => Version.Parse(Path.GetFileNameWithoutExtension(f.Name)[4..]))
        .ToList();
    var guides = FishGuides.FromGatherBuddy(await Task.WhenAll(files.Select(f => http.GetStringAsync(new Uri(f.Url)))));
    var guidesJson = FishGuides.Serialize(guides);
    if (guides.Count == 0 || FishGuides.Serialize(FishGuides.Parse(guidesJson)) != guidesJson)
    {
        Console.Error.WriteLine("error: fishing.json is empty or does not round-trip.");
        return 1;
    }

    File.WriteAllText(Path.GetFullPath(Path.Combine(resources, "fishing.json")), guidesJson);
    Console.WriteLine($"Wrote {guides.Count} fish of {files.Count} files to fishing.json ({guidesJson.Length} characters)");
    return 0;
}

var mogStation = Supplement.FromCsv("ItemId,SourceItemId,ItemSupplementSource", "ItemId,BNpcNameId", "BNpcNameId,TerritoryTypeId,Position", "FateId,ItemId", await Csv("StoreItem"), "ItemId").Store;
Console.WriteLine($"Mog Station items: {mogStation.Count}");

// (FFXIV Collect endpoint, output file, parser). Collectibles are keyed by sheet row (F14), facewear by unlock item (R-174).
// The key list says how entries are indexed, for the patch table (R-201): same keys as the sources.
string[] byId = ["id"];
(string Endpoint, string File, Func<string, SourceParseResult> Parse, string[] Keys)[] kinds =
[
    ("outfits", "outfit-sources", json => SourceMetadataBuilder.FromFfxivCollect(json, mogStation), ["item_id", "id"]),
    ("minions", "minion-sources", json => SourceMetadataBuilder.FromFfxivCollectCollectibles(json), byId),
    ("mounts", "mount-sources", json => SourceMetadataBuilder.FromFfxivCollectCollectibles(json), byId),
    ("triad/cards", "card-sources", json => SourceMetadataBuilder.FromFfxivCollectCollectibles(json), byId),
    ("emotes", "emote-sources", json => SourceMetadataBuilder.FromFfxivCollectCollectibles(json), byId),
    ("hairstyles", "hairstyle-sources", json => SourceMetadataBuilder.FromFfxivCollectCollectibles(json), byId),
    ("orchestrions", "orchestrion-sources", json => SourceMetadataBuilder.FromFfxivCollectCollectibles(json), byId),
    ("fashions", "fashion-sources", json => SourceMetadataBuilder.FromFfxivCollectCollectibles(json), byId),
    ("facewear", "facewear-sources", json => SourceMetadataBuilder.FromFfxivCollectCollectibles(json, "item_id"), ["item_id"]),
    ("spells", "bluemagic-sources", json => SourceMetadataBuilder.FromFfxivCollectCollectibles(json), byId),
    ("beasts", "beast-sources", json => SourceMetadataBuilder.FromFfxivCollectCollectibles(json), byId),
    ("bardings", "barding-sources", json => SourceMetadataBuilder.FromFfxivCollectCollectibles(json), byId), // R-472
];
var patchTable = new Dictionary<string, IReadOnlyDictionary<uint, string>>(StringComparer.Ordinal);
if (onlyNew)
{
    kinds = [.. kinds.Where(k => k.File == only)];
    foreach (var (file, known) in PatchTable.Parse(File.ReadAllText(Path.Combine(resources, "patches.json"))))
    {
        patchTable[file] = known;
    }
}

// R-201a: patch of each item, to date outfits by their most recent piece.
var patchOfItem = PatchRanges.Parse(await Csv("ItemPatch"));

string? LatestPiecePatch(JsonElement outfit)
    => outfit.TryGetProperty("items", out var pieces) && pieces.ValueKind == JsonValueKind.Array
        ? patchOfItem.Latest([.. pieces.EnumerateArray().Select(p => p.TryGetProperty("id", out var id) && id.TryGetUInt32(out var item) ? item : uint.MaxValue)])
        : null; // null: keep FFXIV Collect's patch

var categoryNames = localizedLanguages.ToDictionary(l => l, _ => new Dictionary<string, string>(SourceCategories.Comparer));
foreach (var (endpoint, file, parse, keys) in kinds)
{
    var english = await Fetch(endpoint, "en", parse, json => patchTable[file] = Patches(json, keys, file == "outfit-sources" ? LatestPiecePatch : null));
    if (!Write(Path.Combine(resources, file + ".json"), english))
    {
        return 1;
    }

    foreach (var language in localizedLanguages)
    {
        var localized = await Fetch(endpoint, language, parse, null);
        foreach (var (category, name) in SourceMetadataBuilder.CategoryNames(english, localized))
        {
            categoryNames[language].TryAdd(category, name);
        }

        if (!Write(Path.Combine(resources, $"{file}.{language}.json"), SourceMetadataBuilder.Localize(english, localized)))
        {
            return 1;
        }
    }
}

// R-500: relic series.
if (only != "outfit-sources")
{
    const string url = "https://ffxivcollect.com/api/relics";
    Console.WriteLine($"GET {url}");
    var series = Relics.FromFfxivCollect(await http.GetStringAsync(new Uri(url)));
    var json = Relics.Serialize(series);
    if (Relics.Parse(json).Sum(s => s.Items.Count) != series.Sum(s => s.Items.Count))
    {
        Console.Error.WriteLine("error: relics.json does not round-trip.");
        return 1;
    }

    File.WriteAllText(Path.GetFullPath(Path.Combine(resources, "relics.json")), json);
    Console.WriteLine($"Wrote {series.Count} relic series to relics.json");
}

foreach (var (language, names) in categoryNames)
{
    var path = Path.GetFullPath(Path.Combine(resources, $"categories.{language}.json"));
    if (onlyNew)
    {
        foreach (var (category, name) in SourceMetadataSerializer.ParseCategoryNames(File.ReadAllText(path)))
        {
            names[category] = name; // the reviewed names stay
        }
    }

    var json = SourceMetadataSerializer.SerializeCategoryNames(names);
    if (SourceMetadataSerializer.ParseCategoryNames(json).Count != names.Count)
    {
        Console.Error.WriteLine($"error: {path} does not round-trip.");
        return 1;
    }

    File.WriteAllText(path, json);
    Console.WriteLine($"Wrote {names.Count} category names to {path}");
}

// R-254: achievements only need their patches (their sources come from the game).
if (!onlyNew)
{
    const string url = "https://ffxivcollect.com/api/achievements";
    Console.WriteLine($"GET {url}");
    patchTable["achievement-sources"] = Patches(await http.GetStringAsync(new Uri(url)), byId, null);
}

var patchesPath = Path.GetFullPath(Path.Combine(resources, "patches.json"));
var patchesJson = PatchTable.Serialize(patchTable);
if (PatchTable.Parse(patchesJson).Sum(k => k.Value.Count) != patchTable.Sum(k => k.Value.Count))
{
    Console.Error.WriteLine($"error: {patchesPath} does not round-trip.");
    return 1;
}

File.WriteAllText(patchesPath, patchesJson);
Console.WriteLine($"Wrote patches of {patchTable.Sum(k => k.Value.Count)} entries to {patchesPath}");
return 0;

// R-201: "patch" of each entry, keyed like the sources.
static Dictionary<uint, string> Patches(string json, string[] keys, Func<JsonElement, string?>? better)
{
    var result = new Dictionary<uint, string>();
    using var doc = JsonDocument.Parse(json);
    foreach (var entry in doc.RootElement.GetProperty("results").EnumerateArray())
    {
        var value = better?.Invoke(entry)
                    ?? (entry.TryGetProperty("patch", out var patch) && patch.ValueKind == JsonValueKind.String ? patch.GetString() : null);
        if (value is null)
        {
            continue;
        }

        foreach (var key in keys)
        {
            if (entry.TryGetProperty(key, out var keyValue) && keyValue.ValueKind == JsonValueKind.Number && keyValue.TryGetUInt32(out var id) && id != 0)
            {
                result.TryAdd(id, value);
                break;
            }
        }
    }

    return result;
}

async Task<SourceMetadata> Fetch(string endpoint, string language, Func<string, SourceParseResult> parse, Action<string>? raw)
{
    var url = $"https://ffxivcollect.com/api/{endpoint}?language={language}";
    Console.WriteLine($"GET {url}");
    var json = await http.GetStringAsync(new Uri(url));
    raw?.Invoke(json);
    var result = parse(json);
    foreach (var diagnostic in result.Diagnostics)
    {
        Console.Error.WriteLine($"warning: {diagnostic}");
    }

    return result.Metadata;
}

static bool Write(string path, SourceMetadata metadata)
{
    var json = SourceMetadataSerializer.Serialize(metadata);
    var check = SourceMetadataSerializer.Parse(json);
    if (check.Diagnostics.Count > 0 || !check.Metadata.ContentEquals(metadata))
    {
        Console.Error.WriteLine($"error: {path} does not round-trip (I-60).");
        return false;
    }

    File.WriteAllText(Path.GetFullPath(path), json);
    Console.WriteLine($"Wrote {metadata.Sets.Count} entries to {Path.GetFileName(path)}");
    return true;
}
