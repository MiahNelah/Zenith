using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F66")]
public sealed class F66Tests
{
    private static readonly QuestPlace Giver = new("lanverlais", "Forêt centrale", 1, 0, 2, 148, 4);

    private static readonly QuestPlace Start = new(null, "Forêt du sud", 3, 0, 4, 153, 6);

    private static LeveItem Item(uint id, int count = 1, bool hq = false) => new(F63Data.Item(id), count, hq);

    private static LeveFacts Leve(params LeveLot[] lots) => new("arcs courts", 35, "Armurier") { Giver = Giver, Start = Start, Experience = 28820, Gil = 1377, Wanted = [Item(9, 3)], Lots = lots };

    private static IReadOnlyList<QuestInfoRow> Rows(LeveFacts leve, LevePage page = LevePage.Rewards) => [.. LeveInfo.Rows(leve, page, Language.French).SelectMany(F80Tests.Both)];

    private static IReadOnlyList<QuestInfoRow> Fixed(LeveFacts leve) => LeveInfo.Fixed(leve, Language.French);

    private static string[] Lines(LeveFacts leve, LevePage page = LevePage.Rewards) => Lines(Rows(leve, page));

    private static string[] Lines(IEnumerable<QuestInfoRow> rows) => [.. rows.Select(r => r.IsHeader ? $"# {r.Label}" : $"{r.Label}: {(r.Quantity is { } q ? $"{q}|" : string.Empty)}{r.Value}")];

    [Fact]
    [Trait("Spec", "R-700")]
    public void The_page_says_everything_in_order()
        => Assert.Equal(
            [
                "# Arcs courts", ": 28 820", ": 1 377",
                "# Récompenses possibles (80 %)", ": 12x|Objet 1", "# Récompenses possibles (20 %)", ": 52x|Objet 1", ": 1x|Objet 2 \uE03C",
            ],
            Lines(Leve(new LeveLot(80, [Item(1, 12)]), new LeveLot(20, [Item(1, 52), Item(2, 1, true)]))));

    [Fact]
    [Trait("Spec", "R-701")]
    public void What_is_wanted_leads_to_its_origin() => Assert.Equal(new InfoTarget(InfoKind.Item, 9), Rows(Leve(), LevePage.Delivery).Single(r => r.Value.StartsWith("Objet 9", StringComparison.Ordinal)).Inside);

    [Fact]
    [Trait("Spec", "R-704")]
    public void Both_places_lead_to_the_map() => Assert.Equal([Giver, Start], Fixed(Leve()).Where(r => r.Place is not null).Select(r => r.Place!));

    [Fact]
    [Trait("Spec", "R-702")]
    public void A_levequest_is_an_origin()
    {
        var rows = F64Data.Rows(F64Data.Way(OriginKind.Leve, "Arcs courts") with { Inside = new InfoTarget(InfoKind.Leve, 3) });
        Assert.Equal("Mandat", rows[^2].Label);
        Assert.Equal(new InfoTarget(InfoKind.Leve, 3), rows[^1].Inside);
    }

    [Theory]
    [Trait("Spec", "R-703")]
    [InlineData(Language.English)]
    [InlineData(Language.French)]
    [InlineData(Language.German)]
    [InlineData(Language.Japanese)]
    public void Gil_is_a_symbol_in_every_language(Language language)
        => Assert.Equal("12 \uE049", Loc.Format(language, Text.OriginGil, 12));

    [Fact]
    [Trait("Spec", "R-813")]
    public void Experience_has_the_game_s_icon() => Assert.Equal(QuestInfo.ExperienceIcon, Rows(Leve()).Single(r => r.Value == "28 820").Icon);

    [Fact]
    [Trait("Spec", "R-703")]
    public void Gil_alone_on_a_line_has_the_game_s_icon() => Assert.Equal(QuestInfo.GilIcon, Rows(Leve()).Single(r => r.Value == "1 377").Icon);

    [Fact]
    [Trait("Spec", "R-700")]
    [Trait("Category", "Adversarial")]
    public void Known_amounts_without_lot_do_not_say_none() => Assert.Equal(["# Arcs courts", ": 28 820", ": 1 377"], Lines(Leve()));

    [Property]
    [Trait("Spec", "I-700")]
    public bool Each_item_is_under_its_own_lot(byte[] sizes)
    {
        var lots = sizes.Take(8).Select((size, i) => new LeveLot(i + 1, [.. Enumerable.Range(1, size % 9).Select(n => Item((uint)n, i + 2))])).ToArray();
        var expected = lots.Where(l => l.Items.Count > 0).SelectMany(l => l.Items.Select(i => $": {i.Count}x|Objet {i.Item.Id}").Prepend($"# Récompenses possibles ({l.Chance} %)")).ToList();
        return expected.Count == 0 || Lines(Leve(lots)).TakeLast(expected.Count).SequenceEqual(expected);
    }

    [Fact]
    [Trait("Spec", "R-700")]
    [Trait("Category", "Adversarial")]
    public void Nothing_known_leaves_no_empty_line() => Assert.Equal(["# X"], Lines(new LeveFacts("x", 0, " ")));

    [Property]
    [Trait("Spec", "R-707")]
    public bool Quantities_are_for_all_or_none(sbyte[] counts)
    {
        var rows = QuestInfo.Counted([.. counts.Select((c, i) => (new QuestInfoRow(string.Empty, $"o{i}"), (int)c))], Language.French);
        return rows.Select(r => r.Value).SequenceEqual(counts.Select((_, i) => $"o{i}"))
            && rows.Select(r => r.Quantity).SequenceEqual(counts.Select(c => counts.Any(o => o > 1) ? c > 0 ? $"{c}x" : string.Empty : null));
    }

    [Fact]
    [Trait("Spec", "R-700")]
    [Trait("Category", "Adversarial")]
    public void An_empty_lot_is_dropped() => Assert.DoesNotContain(Lines(Leve(new LeveLot(60, []), new LeveLot(40, [Item(1)]))), l => l.Contains("60", StringComparison.Ordinal));

    [Fact]
    [Trait("Spec", "R-700")]
    [Trait("Category", "Adversarial")]
    public void An_unknown_chance_is_not_zero_percent() => Assert.Contains("# Récompenses possibles", Lines(Leve(new LeveLot(0, [Item(1)]))));

    [Fact]
    [Trait("Spec", "R-700")]
    [Trait("Category", "Adversarial")]
    public void Negative_amounts_are_hidden() => Assert.DoesNotContain(Rows(Leve() with { Experience = -1, Gil = -5 }), r => r.Label is "Récompenses" || r.Icon is QuestInfo.GilIcon or QuestInfo.ExperienceIcon);

    [Fact]
    [Trait("Spec", "R-700")]
    [Trait("Category", "Adversarial")]
    public void A_job_without_level_stays() => Assert.Contains("Job: Armurier", Lines(Fixed(new LeveFacts("x", 0, "Armurier"))));

    [Fact]
    [Trait("Spec", "R-704")]
    [Trait("Category", "Adversarial")]
    public void A_place_without_map_has_no_arrow() => Assert.DoesNotContain(Fixed(Leve() with { Giver = Giver with { Map = 0 }, Start = Start with { Map = 0 } }), r => r.Place is not null);
}
