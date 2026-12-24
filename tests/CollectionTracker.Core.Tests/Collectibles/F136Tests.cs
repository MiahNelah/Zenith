using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F136")]
public sealed class F136Tests
{
    private static QuestInfoRow Head(string text) => new(text) { IsHeader = true };

    private static IReadOnlyList<QuestInfoRow> Of(params string[] texts)
        => ToldRows.Of("Obtention", "Other", [.. texts.Select(t => new QuestInfoRow(string.Empty, t))], Language.French);

    private static readonly CardFacts[] Cards4 = [new(1, 10, 2, 3, 4), new(2, 9, 2, 10, 1), new(3, 0, 0, 0, 0)];

    [Fact]
    [Trait("Spec", "R-1343")]
    public void The_only_sentence_of_a_category_is_set_apart_with_its_title()
    {
        var (phrase, rest) = ToldRows.Apart([Head("Quête"), new("", "Une quête"), .. Of("Prêter allégeance")]);
        Assert.Equal(("Obtention", "Prêter allégeance"), (phrase!.Label, phrase.Value));
        Assert.Equal(["Quête", ""], rest.Select(r => r.Label));
    }

    [Fact]
    [Trait("Spec", "R-1343")]
    [Trait("Category", "Adversarial")]
    public void Two_sentences_and_a_table_stay_in_the_list()
    {
        Assert.Null(ToldRows.Apart(Of("Une phrase", "Une autre")).Phrase);
        Assert.Null(ToldRows.Apart(Of("Azulmagia - Mascarade")).Phrase);
        Assert.Null(ToldRows.Apart([]).Phrase);
    }

    [Fact]
    [Trait("Spec", "R-1343")]
    [Trait("Category", "Adversarial")]
    public void A_link_is_not_a_sentence()
        => Assert.Null(ToldRows.Apart(ToldRows.Of("T", "Other", [new QuestInfoRow(string.Empty, "Une quête") { Quest = 4 }], Language.French)).Phrase);

    [Fact]
    [Trait("Spec", "R-1343")]
    [Trait("Category", "Adversarial")]
    public void What_is_hidden_is_left_out_when_a_sentence_remains()
        => Assert.DoesNotContain(Spoilers.WithoutSomeMasked([Head("Fiche"), .. Of("Prêter allégeance"), Head("Quête"), new("", Spoilers.Mask)]), r => r.Value == Spoilers.Mask);

    [Fact]
    [Trait("Spec", "R-1344")]
    [Trait("Category", "Adversarial")]
    public void A_long_description_does_not_widen_the_page()
        => Assert.Equal(InfoWidths.Slight, InfoWidths.Of(false, [], [Head("Fiche"), new("Description", new string('a', 2000)) { Wraps = true }]));

    [Fact]
    [Trait("Spec", "R-1345")]
    public void Each_side_of_a_card_is_a_filter()
    {
        var facets = Cards.Values(Cards4);
        Assert.Equal([Text.CardTop, Text.CardBottom, Text.CardLeft, Text.CardRight], facets.Select(f => f.Label));
        Assert.Equal(["9", "A"], facets[0].Options.Select(o => o.Label));
        Assert.Equal(["10"], facets[1].Of(2));
    }

    [Fact]
    [Trait("Spec", "R-1345")]
    [Trait("Category", "Adversarial")]
    public void A_card_without_values_has_none() => Assert.All(Cards.Values(Cards4), f => Assert.Empty(f.Of(3)));

    [Property]
    [Trait("Spec", "R-1343")]
    [Trait("Category", "Property")]
    public bool Setting_apart_only_takes_two_lines(string?[] texts)
    {
        IReadOnlyList<QuestInfoRow> rows = [Head("Fiche"), .. Of([.. texts.Select(t => t ?? string.Empty)])];
        var (phrase, rest) = ToldRows.Apart(rows);
        return rest.Count == rows.Count - (phrase is null ? 0 : 2);
    }
}
