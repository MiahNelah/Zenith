using CollectionTracker.Core.Sources;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Sources;

[Trait("Feature", "F7")]
public sealed class SourceMetadataTests
{
    [Fact]
    public void Parses_a_valid_document()
    {
        var result = SourceMetadataSerializer.Parse("""
            { "version": 1, "sets": {
                "45094": [ { "category": "Event", "label": "Starlight Celebration (2023)" } ],
                "52598": [ { "category": "Premium", "label": "Online Store" }, { "category": "Dungeon", "label": "X" } ] } }
            """);

        Assert.Empty(result.Diagnostics);
        Assert.Equal([new SetSource("Event", "Starlight Celebration (2023)")], result.Metadata.For(45094));
        Assert.Equal(2, result.Metadata.For(52598).Count);
        Assert.Empty(result.Metadata.For(1));
    }

    [Theory]
    [Trait("Spec", "R-63")]
    [InlineData("premium", true, false)]
    [InlineData("PREMIUM", true, false)]
    [InlineData("event", false, true)]
    [InlineData("Dungeon", false, false)]
    public void Category_flags_ignore_case(string category, bool premium, bool isEvent)
    {
        var source = new SetSource(category, "");
        Assert.Equal((premium, isEvent), (SourceCategories.IsPremium(source), SourceCategories.IsEvent(source)));
    }

    [Fact]
    [Trait("Spec", "R-65")]
    public void Builder_maps_ffxiv_collect_sources_and_adds_mog_station()
    {
        const string json = """
            { "results": [
              { "id": 100, "item_id": 100, "items": [ { "id": 1 }, { "id": 2 } ], "sources": [ { "type": "Dungeon", "text": "Sastasha" } ] },
              { "id": 200, "item_id": 200, "items": [ { "id": 3 } ], "sources": [ { "type": "Event", "text": "Moonfire Faire (2025)" } ] } ] }
            """;

        var result = SourceMetadataBuilder.FromFfxivCollect(json, new HashSet<uint> { 2 });

        Assert.Equal([new SetSource("Dungeon", "Sastasha"), new SetSource("Premium", "Mog Station")], result.Metadata.For(100));
        Assert.Equal([new SetSource("Event", "Moonfire Faire (2025)")], result.Metadata.For(200));
    }

    private static Arbitrary<SourceMetadata> MetadataArb()
    {
        var source = from c in ArbMap.Default.GeneratorFor<NonWhiteSpaceString>()
                     from l in ArbMap.Default.GeneratorFor<string>()
                     select new SetSource(c.Get, l ?? string.Empty);
        var entry = from id in Gen.Choose(1, int.MaxValue)
                    from sources in Gen.NonEmptyListOf(source)
                    select (Id: (uint)id, Sources: (IReadOnlyList<SetSource>)sources.ToList());
        var gen = Gen.ListOf(entry).Select(es => new SourceMetadata(
            es.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First().Sources)));
        return gen.ToArbitrary();
    }

    [Property]
    [Trait("Spec", "I-60")]
    public Property Round_trip_preserves_metadata()
        => Prop.ForAll(MetadataArb(), m =>
        {
            var result = SourceMetadataSerializer.Parse(SourceMetadataSerializer.Serialize(m));
            return result.Diagnostics.Count == 0 && result.Metadata.ContentEquals(m);
        });
}

[Trait("Feature", "F7")]
[Trait("Category", "Adversarial")]
public sealed class SourceMetadataAdversarialTests
{
    [Theory]
    [Trait("Spec", "R-60")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("42")]
    [InlineData("\"sets\"")]
    public void Garbage_input_yields_empty_metadata_with_diagnostics(string? json)
    {
        var result = SourceMetadataSerializer.Parse(json);
        Assert.Empty(result.Metadata.Sets);
        Assert.NotEmpty(result.Diagnostics);
    }

    [Fact]
    [Trait("Spec", "R-60")]
    public void Pathologically_deep_json_does_not_throw()
    {
        var json = """{ "version": 1, "sets": { "1": """ + new string('[', 10_000) + new string(']', 10_000) + "} }";
        var result = SourceMetadataSerializer.Parse(json);
        Assert.Empty(result.Metadata.Sets);
        Assert.NotEmpty(result.Diagnostics);
    }

    [Theory]
    [Trait("Spec", "R-64")]
    [InlineData("""{ "version": 2, "sets": { "1": [ { "category": "Event" } ] } }""")]
    [InlineData("""{ "sets": { "1": [ { "category": "Event" } ] } }""")]
    [InlineData("""{ "version": "1", "sets": { "1": [ { "category": "Event" } ] } }""")]
    public void Wrong_or_missing_version_is_rejected(string json)
    {
        var result = SourceMetadataSerializer.Parse(json);
        Assert.Empty(result.Metadata.Sets);
        Assert.NotEmpty(result.Diagnostics);
    }

    [Fact]
    [Trait("Spec", "R-61")]
    public void Invalid_keys_are_skipped_but_valid_ones_kept()
    {
        var result = SourceMetadataSerializer.Parse("""
            { "version": 1, "sets": {
              "abc": [ { "category": "Event" } ], "-1": [ { "category": "Event" } ], "0": [ { "category": "Event" } ],
              "99999999999": [ { "category": "Event" } ], " 7": [ { "category": "Event" } ], "1.5": [ { "category": "Event" } ],
              "12": [ { "category": "Event" } ] } }
            """);

        Assert.Equal([12u], result.Metadata.Sets.Keys);
        Assert.Equal(6, result.Diagnostics.Count);
    }

    [Fact]
    [Trait("Spec", "R-62")]
    public void Sources_without_category_are_dropped_and_missing_label_becomes_empty()
    {
        var result = SourceMetadataSerializer.Parse("""
            { "version": 1, "sets": { "5": [
              { "label": "no category" }, { "category": "", "label": "blank" }, { "category": "   " },
              { "category": null }, { "category": 3 }, "not an object", { "category": "Quest" } ] } }
            """);

        Assert.Equal([new SetSource("Quest", "")], result.Metadata.For(5));
    }

    [Fact]
    public void Wrong_shapes_are_tolerated()
    {
        var setsIsArray = SourceMetadataSerializer.Parse("""{ "version": 1, "sets": [] }""");
        var entryNotArray = SourceMetadataSerializer.Parse("""{ "version": 1, "sets": { "1": { "category": "Event" }, "2": [ { "category": "Event" } ] } }""");

        Assert.Empty(setsIsArray.Metadata.Sets);
        Assert.NotEmpty(setsIsArray.Diagnostics);
        Assert.Equal([2u], entryNotArray.Metadata.Sets.Keys);
    }

    [Fact]
    [Trait("Spec", "R-65")]
    public void Builder_does_not_duplicate_premium_and_survives_missing_fields()
    {
        const string json = """
            { "results": [
              { "id": 100, "items": [ { "id": 1 } ], "sources": [ { "type": "premium", "text": "Online Store" } ] },
              { "id": 200 },
              { "item_id": "oops", "sources": [ { "type": "Event" } ] },
              { "id": 300, "items": null, "sources": [ { "text": "no type" }, { "type": "Quest", "text": null } ] },
              42 ] }
            """;

        var result = SourceMetadataBuilder.FromFfxivCollect(json, new HashSet<uint> { 1 });

        Assert.Equal([new SetSource("premium", "Online Store")], result.Metadata.For(100));
        Assert.Empty(result.Metadata.For(200));
        Assert.Equal([new SetSource("Quest", "")], result.Metadata.For(300));
        Assert.NotEmpty(result.Diagnostics);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{")]
    [InlineData("""{ "results": {} }""")]
    public void Builder_rejects_garbage_without_throwing(string? json)
    {
        var result = SourceMetadataBuilder.FromFfxivCollect(json, new HashSet<uint>());
        Assert.Empty(result.Metadata.Sets);
        Assert.NotEmpty(result.Diagnostics);
    }
}
