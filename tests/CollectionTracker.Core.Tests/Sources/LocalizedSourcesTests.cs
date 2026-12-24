using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Tests.Sources;

internal static class LocalizedData
{
    public static SourceMetadata Meta(params (uint Id, (string Category, string Label)[] Sources)[] entries)
        => new(entries.ToDictionary(e => e.Id, e => (IReadOnlyList<SetSource>)[.. e.Sources.Select(s => new SetSource(s.Category, s.Label))]));
}

[Trait("Feature", "F18")]
public sealed class RemapTests
{
    [Fact]
    [Trait("Spec", "R-175")]
    public void Facewear_sources_move_from_item_to_style()
    {
        // FFXIV Collect indexes facewear by unlock item; two colour items of one style share it.
        var byItem = LocalizedData.Meta((44260, [("Gold Saucer", "Keybound Coffer")]), (44261, [("Event", "Moonfire")]), (99, [("Quest", "x")]));
        var byStyle = byItem.Remap(item => item switch { 44260 or 44261 => 1u, _ => null });

        Assert.Equal([1u], byStyle.Sets.Keys);
        Assert.Equal([new SetSource("Gold Saucer", "Keybound Coffer"), new SetSource("Event", "Moonfire")], byStyle.For(1));
    }
}

[Trait("Feature", "F18")]
[Trait("Category", "Adversarial")]
public sealed class RemapAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-175")]
    public void Merge_order_follows_source_keys_and_drops_duplicates()
    {
        var meta = LocalizedData.Meta((30, [("B", "")]), (10, [("A", ""), ("B", "")]), (20, [("A", "")]));
        Assert.Equal([new SetSource("A", ""), new SetSource("B", "")], meta.Remap(_ => 7u).For(7));
    }

    [Fact]
    [Trait("Spec", "R-175")]
    public void Zero_targets_are_dropped()
        => Assert.Empty(LocalizedData.Meta((5, [("A", "")])).Remap(_ => 0u).Sets);

    [Fact]
    [Trait("Spec", "R-175")]
    public void Empty_metadata_stays_empty_and_null_map_is_rejected()
    {
        Assert.Empty(SourceMetadata.Empty.Remap(k => k).Sets);
        Assert.Throws<ArgumentNullException>(() => SourceMetadata.Empty.Remap(null!));
    }

    [Fact]
    [Trait("Spec", "R-175")]
    public void Identity_keeps_content()
    {
        var meta = LocalizedData.Meta((1, [("A", "x")]), (2, [("B", "y")]));
        Assert.True(meta.Remap(k => k).ContentEquals(meta));
    }

    [Fact]
    [Trait("Spec", "R-175")]
    public void Throwing_map_is_not_swallowed()
        => Assert.Throws<InvalidOperationException>(() => LocalizedData.Meta((1, [("A", "")])).Remap(_ => throw new InvalidOperationException()));

    [Fact]
    [Trait("Spec", "R-174")]
    public void Facewear_json_is_keyed_by_item_id_when_asked()
    {
        var json = """{ "results": [ { "id": 60, "item_id": 52447, "sources": [ { "type": "Gold Saucer", "text": "Keybound Coffer" } ] }, { "id": 61, "item_id": null, "sources": [ { "type": "Quest" } ] } ] }""";
        var result = SourceMetadataBuilder.FromFfxivCollectCollectibles(json, "item_id");
        Assert.Equal([52447u], result.Metadata.Sets.Keys);
        Assert.Single(result.Diagnostics);
    }
}

[Trait("Feature", "F19")]
public sealed class LocalizedSourcesTests
{
    [Fact]
    [Trait("Spec", "R-182")]
    public void Labels_are_localized_but_categories_stay_english()
    {
        var en = LocalizedData.Meta((1, [("Premium", "Online Store"), ("Quest", "My Little Chocobo")]));
        var fr = LocalizedData.Meta((1, [("Boutique", "Boutique en ligne"), ("Quête", "Mon petit chocobo")]));

        Assert.Equal([new SetSource("Premium", "Boutique en ligne"), new SetSource("Quest", "Mon petit chocobo")],
            SourceMetadataBuilder.Localize(en, fr).For(1));
    }

    [Fact]
    [Trait("Spec", "R-183")]
    public void Category_names_are_learned_from_aligned_entries()
    {
        var en = LocalizedData.Meta((1, [("Premium", "")]), (2, [("Quest", ""), ("Premium", "")]));
        var fr = LocalizedData.Meta((1, [("Boutique", "")]), (2, [("Quête", ""), ("Boutique", "")]));

        var names = SourceMetadataBuilder.CategoryNames(en, fr);
        Assert.Equal("Boutique", names["Premium"]);
        Assert.Equal("Quête", names["quest"]);
    }
}

[Trait("Feature", "F19")]
[Trait("Category", "Adversarial")]
public sealed class LocalizedSourcesAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-182")]
    public void Entries_with_a_different_source_count_keep_english()
    {
        var en = LocalizedData.Meta((1, [("Premium", "Online Store"), ("Quest", "x")]));
        var fr = LocalizedData.Meta((1, [("Boutique", "Boutique en ligne")]));
        Assert.True(SourceMetadataBuilder.Localize(en, fr).ContentEquals(en));
    }

    [Fact]
    [Trait("Spec", "R-182")]
    public void Missing_localized_entries_and_extra_ones_are_handled()
    {
        var en = LocalizedData.Meta((1, [("Premium", "Online Store")]));
        var fr = LocalizedData.Meta((2, [("Boutique", "Boutique en ligne")]));
        var localized = SourceMetadataBuilder.Localize(en, fr);
        Assert.True(localized.ContentEquals(en));
        Assert.Empty(localized.For(2));
    }

    [Fact]
    [Trait("Spec", "R-182")]
    public void Blank_localized_label_keeps_the_english_one()
    {
        var en = LocalizedData.Meta((1, [("Premium", "Online Store")]));
        var fr = LocalizedData.Meta((1, [("Boutique", "  ")]));
        Assert.Equal("Online Store", Assert.Single(SourceMetadataBuilder.Localize(en, fr).For(1)).Label);
    }

    [Fact]
    [Trait("Spec", "R-183")]
    public void Conflicting_names_keep_the_first_by_id_and_blank_names_are_ignored()
    {
        var en = LocalizedData.Meta((1, [("Event", "")]), (2, [("Event", "")]), (3, [("NPC", "")]));
        var de = LocalizedData.Meta((2, [("Saisonal", "")]), (1, [("Ereignis", "")]), (3, [(" ", "")]));
        var names = SourceMetadataBuilder.CategoryNames(en, de);
        Assert.Equal("Ereignis", names["Event"]);
        Assert.False(names.ContainsKey("NPC"));
    }

    [Fact]
    [Trait("Spec", "R-183")]
    public void Category_names_round_trip_and_garbage_gives_an_empty_table()
    {
        var names = new Dictionary<string, string> { ["Premium"] = "Boutique", ["Quest"] = "Quête" };
        Assert.Equal(names, SourceMetadataSerializer.ParseCategoryNames(SourceMetadataSerializer.SerializeCategoryNames(names)));
        Assert.Empty(SourceMetadataSerializer.ParseCategoryNames(null));
        Assert.Empty(SourceMetadataSerializer.ParseCategoryNames("{"));
        Assert.Empty(SourceMetadataSerializer.ParseCategoryNames("""{ "version": 2, "names": { "a": "b" } }"""));
        Assert.Equal(["a"], SourceMetadataSerializer.ParseCategoryNames("""{ "version": 1, "names": { "a": "b", "c": 3, "": "x", "d": " " } }""").Keys);
    }

    [Fact]
    [Trait("Spec", "R-182")]
    public void Localizing_with_itself_or_empty_is_neutral()
    {
        var en = LocalizedData.Meta((1, [("Premium", "Online Store")]), (2, [("Quest", "x")]));
        Assert.True(SourceMetadataBuilder.Localize(en, en).ContentEquals(en));
        Assert.True(SourceMetadataBuilder.Localize(en, SourceMetadata.Empty).ContentEquals(en));
        Assert.Empty(SourceMetadataBuilder.CategoryNames(SourceMetadata.Empty, en));
    }
}
