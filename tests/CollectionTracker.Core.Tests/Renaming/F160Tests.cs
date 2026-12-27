using System.Text.Json.Nodes;
using CollectionTracker.Core.Renaming;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Renaming;

[Trait("Feature", "F160")]
public sealed class F160Tests : IDisposable
{
    // In two parts: the former name must survive a rename of the whole code.
    private const string Old = "Collection" + "Tracker";
    private const string Saved = "{\"$type\":\"" + Old + ".Configuration, " + Old + "\",\"Version\":3}";
    private const string Converted = "{\"$type\":\"Zenith.Configuration, Zenith\",\"Version\":3}";

    private readonly string root = Directory.CreateTempSubdirectory("f160").FullName;

    public void Dispose() => Directory.Delete(root, recursive: true);

    private string At(params string[] parts) => Path.Combine([root, .. parts]);

    private void Write(string text, params string[] parts)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(At(parts))!);
        File.WriteAllText(At(parts), text);
    }

    private static void SameJson(string expected, string actual)
        => Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(actual)), actual);

    [Fact]
    [Trait("Spec", "R-1500")]
    public void Everything_is_taken_over_and_the_former_files_stay()
    {
        Write(Saved, Old + ".json");
        Write("owned", Old, "ownership-1.json");
        Write("unlocked", Old, "unlocks-1.json");
        Write("{\"AddonConfigs\":{\"" + Old + "Native\":{\"Scale\":1}}}", Old, "addonconfig.json");

        var done = FormerData.Import(root);

        Assert.Empty(done.Failed);
        Assert.Equal(4, done.Copied.Count);
        SameJson(Converted, File.ReadAllText(At("Zenith.json")));
        Assert.Equal("owned", File.ReadAllText(At("Zenith", "ownership-1.json")));
        Assert.Equal("unlocked", File.ReadAllText(At("Zenith", "unlocks-1.json")));
        SameJson("{\"AddonConfigs\":{\"ZenithNative\":{\"Scale\":1}}}", File.ReadAllText(At("Zenith", "addonconfig.json")));
        Assert.Equal(Saved, File.ReadAllText(At(Old + ".json")));
        Assert.Equal("owned", File.ReadAllText(At(Old, "ownership-1.json")));
    }

    [Fact]
    [Trait("Spec", "R-1500")]
    [Trait("Category", "Adversarial")]
    public void A_new_player_has_nothing_to_take_over()
    {
        var done = FormerData.Import(root);
        Assert.Empty(done.Copied);
        Assert.Empty(done.Failed);
        Assert.Empty(Directory.GetFileSystemEntries(root));
    }

    [Fact]
    [Trait("Spec", "R-1501")]
    [Trait("Category", "Adversarial")]
    public void Settings_of_its_own_are_never_replaced()
    {
        Write(Saved, Old + ".json");
        Write("old", Old, "unlocks-1.json");
        Write("mine", "Zenith.json");
        Assert.Empty(FormerData.Import(root).Copied);
        Assert.Equal("mine", File.ReadAllText(At("Zenith.json")));
        Assert.False(File.Exists(At("Zenith", "unlocks-1.json")));
    }

    [Fact]
    [Trait("Spec", "R-1501")]
    [Trait("Category", "Adversarial")]
    public void A_file_already_there_is_kept()
    {
        Write(Saved, Old + ".json");
        Write("old", Old, "unlocks-1.json");
        Write("newer", "Zenith", "unlocks-1.json");
        var done = FormerData.Import(root);
        Assert.Equal(["Zenith.json"], done.Copied);
        Assert.Equal("newer", File.ReadAllText(At("Zenith", "unlocks-1.json")));
    }

    [Fact]
    [Trait("Spec", "R-1502")]
    [Trait("Category", "Adversarial")]
    public void Nested_types_change_and_the_players_own_text_does_not()
    {
        const string generic = "System.Collections.Generic.Dictionary`2[[{0}.Core.Kind, {0}.Core],[{0}.Filter, {0}]], System.Private.CoreLib";
        var json = new JsonObject
        {
            ["A"] = new JsonObject { ["$type"] = generic.Replace("{0}", Old, StringComparison.Ordinal) },
            ["B"] = new JsonArray(new JsonObject { ["$type"] = Old + ".Filter, " + Old }),
            [Old] = Old + ".Filter, " + Old,
            ["Other"] = new JsonObject { ["$type"] = "My" + Old + ".X, " + Old + "Extra" },
        };
        var expected = json.DeepClone();
        expected["A"]!["$type"] = generic.Replace("{0}", "Zenith", StringComparison.Ordinal);
        expected["B"]![0]!["$type"] = "Zenith.Filter, Zenith";
        SameJson(expected.ToJsonString(), FormerData.Settings(json.ToJsonString()));
    }

    [Fact]
    [Trait("Spec", "R-1502")]
    public void Only_the_plugins_windows_are_renamed()
    {
        var json = "{\"AddonConfigs\":{\"" + Old + "Native\":{\"Scale\":1},\"" + Old + "NativeOptionsA\":{\"Scale\":2},\"Other\":{\"Note\":\"" + Old + "\"}}}";
        SameJson("{\"AddonConfigs\":{\"ZenithNative\":{\"Scale\":1},\"ZenithNativeOptionsA\":{\"Scale\":2},\"Other\":{\"Note\":\"" + Old + "\"}}}", FormerData.Windows(json));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{\"$type\":")]
    [InlineData("null")]
    [InlineData("[]")]
    [Trait("Spec", "R-1503")]
    [Trait("Category", "Adversarial")]
    public void Unreadable_settings_are_reported_and_the_rest_is_taken(string broken)
    {
        Write(broken, Old + ".json");
        Write("owned", Old, "ownership-1.json");
        var done = FormerData.Import(root);
        Assert.Equal([Old + ".json"], done.Failed.Select(f => f.File));
        Assert.Equal("owned", File.ReadAllText(At("Zenith", "ownership-1.json")));
        Assert.False(File.Exists(At("Zenith.json")));
    }

    [Fact]
    [Trait("Spec", "R-1503")]
    [Trait("Category", "Adversarial")]
    public void Unreadable_window_places_do_not_cost_the_settings()
    {
        Write(Saved, Old + ".json");
        Write("{", Old, "addonconfig.json");
        var done = FormerData.Import(root);
        Assert.Equal(["addonconfig.json"], done.Failed.Select(f => f.File));
        Assert.Equal(["Zenith.json"], done.Copied);
    }

    [Fact]
    [Trait("Spec", "R-1503")]
    [Trait("Category", "Adversarial")]
    public void An_interrupted_take_over_is_finished_the_next_time()
    {
        Write(Saved, Old + ".json");
        Write("one", Old, "unlocks-1.json");
        Write("two", Old, "unlocks-2.json");
        Write("half", Old, "unlocks-3.json.tmp"); // the former plugin was stopped while saving
        Write("one", "Zenith", "unlocks-1.json");
        Write("t", "Zenith", "unlocks-2.json.tmp"); // so was the take-over
        FormerData.Import(root);
        Assert.Equal("two", File.ReadAllText(At("Zenith", "unlocks-2.json")));
        Assert.Empty(Directory.GetFiles(At("Zenith"), "*.tmp"));
        Assert.True(File.Exists(At("Zenith.json")));
    }

    [Property]
    [Trait("Spec", "I-1500")]
    public bool Only_the_types_change_once_and_for_all(Dictionary<int, int> values, int number)
    {
        var json = new JsonObject { ["$type"] = Old + ".Configuration, " + Old, ["N"] = number };
        foreach (var (key, value) in values)
        {
            json["k" + key] = Old + value;
        }

        var once = FormerData.Settings(json.ToJsonString());
        json["$type"] = "Zenith.Configuration, Zenith";
        return JsonNode.DeepEquals(json, JsonNode.Parse(once))
            && JsonNode.Parse(once)!.AsObject().Select(p => p.Key).SequenceEqual(json.Select(p => p.Key))
            && FormerData.Settings(once) == once;
    }
}
