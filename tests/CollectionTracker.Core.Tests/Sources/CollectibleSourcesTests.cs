using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Tests.Sources;

[Trait("Feature", "F14")]
public sealed class CollectibleSourcesTests
{
    [Fact]
    [Trait("Spec", "R-130")]
    public void Maps_ffxiv_collect_entries_by_sheet_id()
    {
        var result = SourceMetadataBuilder.FromFfxivCollectCollectibles("""
            { "results": [
              { "id": 560, "item_id": 46786, "name": "Dreambringer", "sources": [ { "type": "Premium", "text": "Online Store" } ] },
              { "id": 1, "name": "Company Chocobo", "sources": [ { "type": "Quest", "text": "My Little Chocobo" }, { "type": "Event", "text": "X" } ] } ] }
            """);

        Assert.Empty(result.Diagnostics);
        Assert.Equal([new SetSource("Premium", "Online Store")], result.Metadata.For(560));
        Assert.Empty(result.Metadata.For(46786));
        Assert.Equal(2, result.Metadata.For(1).Count);
    }

    [Fact]
    [Trait("Spec", "R-132")]
    public void Output_round_trips_through_the_v1_format()
    {
        var result = SourceMetadataBuilder.FromFfxivCollectCollectibles("""{ "results": [ { "id": 7, "sources": [ { "type": "NPC", "text": "Triple Triad Master" } ] } ] }""");
        Assert.True(SourceMetadataSerializer.Parse(SourceMetadataSerializer.Serialize(result.Metadata)).Metadata.ContentEquals(result.Metadata));
    }
}

[Trait("Feature", "F14")]
[Trait("Category", "Adversarial")]
public sealed class CollectibleSourcesAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-130")]
    public void Item_id_alone_is_never_used_as_key()
    {
        var result = SourceMetadataBuilder.FromFfxivCollectCollectibles("""{ "results": [ { "item_id": 46786, "sources": [ { "type": "Premium" } ] } ] }""");
        Assert.Empty(result.Metadata.Sets);
        Assert.NotEmpty(result.Diagnostics);
    }

    [Theory]
    [Trait("Spec", "R-131")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("""{ "results": 3 }""")]
    public void Garbage_documents_do_not_throw(string? json)
    {
        var result = SourceMetadataBuilder.FromFfxivCollectCollectibles(json);
        Assert.Empty(result.Metadata.Sets);
        Assert.NotEmpty(result.Diagnostics);
    }

    [Theory]
    [Trait("Spec", "R-131")]
    [InlineData("""{ "id": 0, "sources": [ { "type": "Quest" } ] }""")]
    [InlineData("""{ "id": -4, "sources": [ { "type": "Quest" } ] }""")]
    [InlineData("""{ "id": "12", "sources": [ { "type": "Quest" } ] }""")]
    [InlineData("""{ "id": 1.5, "sources": [ { "type": "Quest" } ] }""")]
    [InlineData("""{ "id": 99999999999, "sources": [ { "type": "Quest" } ] }""")]
    [InlineData("42")]
    public void Invalid_ids_are_skipped_with_a_diagnostic(string entry)
    {
        var result = SourceMetadataBuilder.FromFfxivCollectCollectibles($$"""{ "results": [ {{entry}}, { "id": 3, "sources": [ { "type": "Quest" } ] } ] }""");
        Assert.Equal([3u], result.Metadata.Sets.Keys);
        Assert.Single(result.Diagnostics);
    }

    [Fact]
    [Trait("Spec", "R-131")]
    public void Bad_sources_are_filtered_and_empty_items_dropped()
    {
        var result = SourceMetadataBuilder.FromFfxivCollectCollectibles("""
            { "results": [
              { "id": 1, "sources": [ { "text": "no type" }, { "type": " " }, { "type": "NPC", "text": 5 }, "x" ] },
              { "id": 2, "sources": null },
              { "id": 3 } ] }
            """);

        Assert.Equal([new SetSource("NPC", "")], result.Metadata.For(1));
        Assert.Equal([1u], result.Metadata.Sets.Keys);
    }

    [Fact]
    [Trait("Spec", "R-131")]
    public void Duplicate_ids_keep_the_first_entry_with_a_diagnostic()
    {
        var result = SourceMetadataBuilder.FromFfxivCollectCollectibles("""
            { "results": [ { "id": 5, "sources": [ { "type": "Quest" } ] }, { "id": 5, "sources": [ { "type": "Premium" } ] } ] }
            """);

        Assert.Equal("Quest", Assert.Single(result.Metadata.For(5)).Category);
        Assert.Single(result.Diagnostics);
    }

    [Fact]
    [Trait("Spec", "R-131")]
    public void Deep_nesting_does_not_throw()
    {
        var json = """{ "results": [ { "id": 1, "sources": """ + new string('[', 5000) + new string(']', 5000) + " } ] }";
        Assert.Empty(SourceMetadataBuilder.FromFfxivCollectCollectibles(json).Metadata.Sets);
    }
}
