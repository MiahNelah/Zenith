using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using CollectionTracker.Core.Sources;

namespace CollectionTracker.Plugin.Tests.Safety;

/// <summary>Spec R-132: every source file is embedded in the plugin assembly and parses cleanly (read from the file, not loaded).</summary>
[Trait("Feature", "F14")]
public sealed class EmbeddedResourcesTests
{
    private static string PluginPath => typeof(EmbeddedResourcesTests).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(a => a.Key == "PluginAssemblyPath").Value!;

    private static Dictionary<string, string> ReadResources()
    {
        using var stream = File.OpenRead(PluginPath);
        using var pe = new PEReader(stream);
        var md = pe.GetMetadataReader();
        var directory = pe.PEHeaders.CorHeader!.ResourcesDirectory;
        var section = pe.GetSectionData(directory.RelativeVirtualAddress);
        var result = new Dictionary<string, string>();
        foreach (var handle in md.ManifestResources)
        {
            var resource = md.GetManifestResource(handle);
            var reader = section.GetReader((int)resource.Offset, directory.Size - (int)resource.Offset);
            var length = reader.ReadInt32();
            result[md.GetString(resource.Name)] = System.Text.Encoding.UTF8.GetString(reader.ReadBytes(length));
        }

        return result;
    }

    [Theory]
    [InlineData("outfit-sources.json", 1000)]
    [InlineData("minion-sources.json", 500)]
    [InlineData("mount-sources.json", 300)]
    [InlineData("card-sources.json", 400)]
    [InlineData("emote-sources.json", 150)]
    [InlineData("hairstyle-sources.json", 40)]
    [InlineData("orchestrion-sources.json", 700)]
    [InlineData("fashion-sources.json", 40)]
    [InlineData("facewear-sources.json", 40)]
    [InlineData("bluemagic-sources.json", 100)]
    [InlineData("beast-sources.json", 40)]
    [InlineData("barding-sources.json", 90)]
    [InlineData("barding-sources.fr.json", 90)]
    [InlineData("outfit-sources.ja.json", 1000)]
    [InlineData("minion-sources.de.json", 500)]
    [InlineData("beast-sources.fr.json", 40)]
    public void Source_file_is_embedded_and_valid(string file, int minimumEntries)
    {
        Assert.True(ReadResources().TryGetValue("CollectionTracker." + file, out var json), $"{file} is not embedded");
        var result = SourceMetadataSerializer.Parse(json);
        Assert.Empty(result.Diagnostics);
        Assert.True(result.Metadata.Sets.Count >= minimumEntries, $"{file}: only {result.Metadata.Sets.Count} entries");
    }

    [Fact]
    [Trait("Spec", "R-494")]
    public void Color_picker_images_are_shipped_beside_the_plugin()
    {
        var assets = Path.Combine(Path.GetDirectoryName(PluginPath)!, "Assets");
        string[] expected = ["alpha_background.png", "alpha_selector.png", "color_ring.png", "color_ring_selector.png", "color_select_dot.png",
            "HorizontalGradient_WhiteToAlpha.png", "VerticalGradient_AlphaToBlack.png", "VerticalGradient_WhiteToAlpha.png"];
        Assert.All(expected, file => Assert.True(File.Exists(Path.Combine(assets, file)), file));
    }

    [Fact]
    [Trait("Spec", "R-500")]
    public void Relic_series_are_embedded_and_complete()
    {
        var series = CollectionTracker.Core.Collectibles.Relics.Parse(ReadResources()["CollectionTracker.relics.json"]);
        Assert.Equal(CollectionTracker.Core.Collectibles.Relics.Keys, series.Select(s => s.Key));
        Assert.True(series.Sum(s => s.Items.Count) >= 900);
        var items = series.SelectMany(s => s.Items).ToList();
        Assert.Equal(items.Count, items.Distinct().Count());
    }

    [Fact]
    [Trait("Spec", "R-682")]
    public void The_loot_is_embedded_and_light()
    {
        var json = ReadResources()["CollectionTracker.loot.json"];
        var loot = CollectionTracker.Core.Collectibles.Loot.Parse(json);
        Assert.True(loot.Count >= 400);
        Assert.Equal(3, loot[4].Count(g => g.Fight < CollectionTracker.Core.Collectibles.Loot.Coffers)); // Sastasha
        Assert.All(loot.Values.SelectMany(d => d), g => Assert.NotEmpty(g.Items));
        Assert.True(json.Length < 500_000);
    }

    [Fact]
    [Trait("Spec", "R-945")]
    public void The_patch_of_the_quests_is_embedded()
    {
        var patches = CollectionTracker.Core.Overview.QuestPatches.Parse(ReadResources()["CollectionTracker.quest-patches.json"]);
        Assert.Equal(["2.0", "2.5", "3.0", "7.0", "7.5"], new (uint, int)[] { (70058, 0), (65964, 0), (67205, 1), (70495, 5), (71014, 5) }.Select(q => patches.Of(q.Item1, q.Item2))); // The Ultimate Weapon, Before the Dawn, Heavensward, Dawntrail, Windborne
    }

    [Fact]
    [Trait("Spec", "R-936")]
    public void The_expansion_of_the_items_is_embedded()
    {
        var ranges = CollectionTracker.Core.Overview.ExpansionRanges.Parse(ReadResources()["CollectionTracker.expansions.json"]);
        Assert.Equal([0, 5], new uint[] { 1601, 44000 }.Select(ranges.Of)); // a sword of the start, a piece of the last expansion
    }

    [Fact]
    [Trait("Spec", "R-690")]
    public void The_origins_are_embedded_and_light()
    {
        var json = ReadResources()["CollectionTracker.supplement.json"];
        var supplement = CollectionTracker.Core.Collectibles.Supplement.Parse(json);
        Assert.True(supplement.Containers.Count >= 700);
        Assert.True(supplement.Fates.Count >= 1000);
        Assert.True(supplement.Drops.Keys.Count() >= 200);
        Assert.NotEmpty(supplement.Store);
        Assert.NotEmpty(supplement.Retired);
        Assert.True(json.Length < 1_000_000);
    }

    [Fact]
    [Trait("Spec", "R-743")]
    public void The_salvage_results_are_embedded_and_light()
    {
        var json = ReadResources()["CollectionTracker.salvage.json"];
        var salvage = CollectionTracker.Core.Collectibles.Salvage.Parse(json);
        Assert.True(salvage.Desynthesis.Count >= 20_000);
        Assert.True(salvage.Reduction.Count >= 130);
        Assert.True(json.Length < 2_000_000);
    }

    [Fact]
    [Trait("Spec", "R-734")]
    public void The_fish_guides_are_embedded_and_light()
    {
        var json = ReadResources()["CollectionTracker.fishing.json"];
        var fish = CollectionTracker.Core.Collectibles.FishGuides.Parse(json);
        Assert.True(fish.Count >= 1800);
        Assert.Equal([new CollectionTracker.Core.Collectibles.FishBefore(5544, 5)], fish[8769].Before); // Darkstar
        Assert.Equal((2599u, 4937u), (fish[8769].Bait, fish[8769].Mooches.Single()));
        Assert.True(json.Length < 250_000);
    }

    [Fact]
    [Trait("Spec", "R-1160")]
    public void The_event_periods_are_embedded_and_date_every_event_source()
    {
        var resources = ReadResources();
        var calendar = EventCalendar.Parse(resources["CollectionTracker.FestivalPeriod.csv"]);
        Assert.Equal(resources["CollectionTracker.FestivalPeriod.csv"].Trim().Split('\n').Length - 1, calendar.Periods.Count); // no line left out
        Assert.Equal(new DateOnly(2018, 1, 15), calendar.LastDay(49)); // Heavensturn 2018, before the Moonfire Faire of 2017 in the sheet
        var labels = resources.Where(r => r.Key.EndsWith("-sources.json", StringComparison.Ordinal)).SelectMany(r => SourceMetadataSerializer.Parse(r.Value).Metadata.Sets.Values)
            .SelectMany(s => s).Where(SourceCategories.IsEvent).Select(s => s.Label).Distinct().ToList();
        Assert.True(labels.Count > 100);
        Assert.Equal(["Heavensturn (2027)"], labels.Where(l => calendar.LastDay(l) is null)); // its end was not known on 2026-12-23
    }

    [Fact]
    [Trait("Spec", "R-1150")]
    public void The_prizes_are_embedded()
    {
        var games = CollectionTracker.Core.Collectibles.Prizes.Parse(ReadResources()["CollectionTracker.MinigamePrize.csv"], ReadResources()["CollectionTracker.FieldOpCoffer.csv"]);
        Assert.Equal(9, games.Count(g => g.Field is not null)); // R-1154: every type of the file is known
        Assert.Equal(ReadResources()["CollectionTracker.FieldOpCoffer.csv"].Trim().Split('\n').Length - 1, games.Where(g => g.Field is not null).Sum(g => g.Tiers.Sum(t => t.Items.Count)));
        Assert.True(new CollectionTracker.Core.Collectibles.Supplement().Adding(ReadResources()["CollectionTracker.ItemSupplementExtra.csv"]).Containers.Count >= 6); // R-1155
        games = [.. games.Where(g => g.Field is null)];
        Assert.Equal([(1u, 1031692u), (2u, 1052590u), (3u, 1052642u), (4u, 1052652u), (5u, 1056826u)], games.Select(g => (g.Id, g.Npc))); // one keeper per zone
        Assert.Equal([1, 2, 3, 4, 5], games[0].Tiers.Select(t => t.Rank));
        Assert.All(games.Skip(1), g => Assert.Equal([11, 12, 13, 14], g.Tiers.Select(t => t.Rank)));
        Assert.All(games.SelectMany(g => g.Tiers), t => Assert.NotEmpty(t.Items));
    }

    [Theory]
    [InlineData("fr")]
    [InlineData("de")]
    [InlineData("ja")]
    public void Category_names_are_embedded(string language)
    {
        Assert.True(ReadResources().TryGetValue($"CollectionTracker.categories.{language}.json", out var json));
        Assert.True(SourceMetadataSerializer.ParseCategoryNames(json).Count >= 20);
    }

    [Fact]
    public void Every_source_file_has_its_three_translations()
    {
        var names = ReadResources().Keys.ToHashSet();
        foreach (var english in names.Where(n => n.EndsWith("-sources.json", StringComparison.Ordinal)))
        {
            foreach (var language in new[] { "fr", "de", "ja" })
            {
                Assert.Contains(english[..^".json".Length] + $".{language}.json", names);
            }
        }
    }

    [Fact]
    [Trait("Spec", "R-201")]
    public void Patch_table_is_embedded_for_every_source_file()
    {
        var table = Core.Overview.PatchTable.Parse(ReadResources()["CollectionTracker.patches.json"]);
        Assert.Equal(
            ["achievement-sources", "barding-sources", "beast-sources", "bluemagic-sources", "card-sources", "emote-sources", "facewear-sources", "fashion-sources",
             "hairstyle-sources", "minion-sources", "mount-sources", "orchestrion-sources", "outfit-sources"],
            table.Keys.Order(StringComparer.Ordinal));
        Assert.All(table.Values, patches => Assert.NotEmpty(patches));
        // Every patch is readable; only 1.x (legacy achievements, before A Realm Reborn) has no expansion (R-200).
        Assert.All(table.Values.SelectMany(p => p.Values), patch => Assert.True(Core.Overview.Expansions.FromPatch(patch) is not null || patch.StartsWith("1.", StringComparison.Ordinal), patch));
    }
}
