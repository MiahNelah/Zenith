using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F115")]
public sealed class F115Tests
{
    private static float Measure(string text) => text.Length * 7f;

    private static Good Sold(uint item, params PriceTag[] paid)
        => new(new LootItem(item, $"Épée {item} {new string('n', 60)}", 5, false, new QuestState(RowStatus.Missing, "Manquant", new WishLink("Weapon", 0, "x"))),
            new Origin(OriginKind.Exchange, string.Join(" + ", paid.Select(p => $"{p.Count}x {p.Name}"))) { Paid = paid });

    private static PriceTag Tag(uint item, string count = "3") => new(item, $"Mémoquartz {item}", 900 + item, count);

    private static IReadOnlyList<QuestInfoRow> Page(params Good[] goods) => InfoTable.Fit(Merchants.Rows("m", [new Shelf("", goods)], Language.French), Measure, 500f);

    [Fact]
    [Trait("Spec", "R-1170")]
    public void A_price_is_an_icon_and_a_count_for_each_thing_to_give()
    {
        var cell = Page(Sold(1, Tag(10), Tag(11, "1 000"), Tag(12)))[^1].Cells![^1];
        Assert.Equal(string.Empty, cell.Text);
        Assert.Equal([10u, 11u, 12u], cell.Tags.Select(t => t.Item));
        Assert.Equal([0f, 28f + 7f + 10f, 45f + 28f + 35f + 10f], cell.Tags.Select(t => t.Left));
        Assert.True(cell.Left + cell.Tags[^1].Left + cell.Tags[^1].Width <= 500f);
    }

    [Fact]
    [Trait("Spec", "R-1170")]
    [Trait("Category", "Adversarial")]
    public void Gil_stays_a_text_and_the_columns_stay_aligned()
    {
        var gil = new Good(new LootItem(2, "Pain", 5, false, null), new Origin(OriginKind.Shop, "120") { Icon = QuestInfo.GilIcon });
        QuestInfoRow[] rows = [.. Page(gil, Sold(1, Tag(10))).TakeLast(2)];
        Assert.Equal("120", rows[0].Cells![^1].Text);
        Assert.Equal(rows[0].Cells![^1].Left, rows[1].Cells![^1].Left);
    }

    [Fact]
    [Trait("Spec", "R-1171")]
    public void The_search_finds_a_name_or_a_currency()
    {
        IReadOnlyList<QuestInfoRow> rows = [.. Merchants.Rows("m", [new Shelf("Armes", [Sold(1, Tag(10))]), new Shelf("Outils", [Sold(2, Tag(11))])], Language.French).Skip(1)];
        Assert.Equal(["Outils"], InfoSearch.Keep(rows, "memoquartz 11", Language.French).Where(r => r.IsHeader).Select(r => r.Label));
        Assert.Equal([1u], InfoSearch.Keep(rows, " ÉPÉE 1 ", Language.French).Where(r => !r.IsHeader).Select(r => r.ItemId));
        Assert.Same(rows, InfoSearch.Keep(rows, "  ", Language.French));
    }

    [Fact]
    [Trait("Spec", "R-1171")]
    [Trait("Category", "Adversarial")]
    public void A_search_without_result_says_so_and_no_title_is_found_alone()
    {
        IReadOnlyList<QuestInfoRow> rows = [new QuestInfoRow("Armes") { IsHeader = true }, new QuestInfoRow("", "Pain")];
        Assert.Equal(["Aucun résultat."], InfoSearch.Keep(rows, "Armes", Language.French).Select(r => r.Value));
        Assert.Single(InfoSearch.Keep([], "x", Language.French));
        Assert.Equal(2, InfoSearch.Keep(rows, "pain", Language.French).Count);
    }

    [Fact]
    [Trait("Spec", "R-1172")]
    [Trait("Category", "Adversarial")]
    public void The_colour_of_a_quest_tells_its_state()
    {
        QuestInfoRow Quest(uint id, RowStatus? status) => new("", "Q") { Quest = id, Status = status, StatusText = "Terminée" };
        var told = QuestTints.Apply([Quest(1, RowStatus.Owned), Quest(0, RowStatus.Owned), Quest(1, null), Quest(1, RowStatus.Unknown)], true);
        Assert.Equal([RowStatus.Owned, RowStatus.Owned, null, null], told.Select(r => r.Tint));
        Assert.Equal((RowStatus.Unknown, "Q\nTerminée"), (told[0].Status!.Value, told[0].Tooltip));
        Assert.False(InfoParts.Of(told[0]).State);
        var count = Assert.Single(QuestTints.Apply([new QuestInfoRow("", "Coffre") { Status = RowStatus.Available, StatusText = "3 / 12" }], true)); // R-1210
        Assert.Equal((RowStatus.Available, "3 / 12"), (count.Status!.Value, count.StatusText));
        Assert.Equal(RowStatus.Available, count.Tint);
        Assert.Null(QuestTints.Apply([Quest(1, RowStatus.Owned)], false)[0].Tint);
    }

    [Fact]
    [Trait("Spec", "R-1173")]
    [Trait("Category", "Adversarial")]
    public void The_hidden_quests_leave_the_page()
    {
        var person = new NpcRow(1, "Mina") { Quests = [new NpcQuest(1, "a", 1), new NpcQuest(2, "b", 1)], Matches = [new CardMatch(5, [], false) { Quests = [new NpcQuest(2, "b", 1), new NpcQuest(3, "c", 1)] }] };
        var shown = Npcs.Without(person, id => id == 2);
        Assert.Equal([1u], shown.Quests.Select(q => q.Id));
        Assert.Equal("Quête requise", Npcs.Cards("m", shown, _ => null, Language.French).Single(r => r.Quest == 3).Label); // the first that is left has the label
        Assert.Same(person, Npcs.Without(person, _ => false));
        Assert.False(InfoPages.Useful(Npcs.Quests("m", Npcs.Without(person, _ => true), Language.French)));
    }

    [Property]
    [Trait("Spec", "R-1170")]
    [Trait("Category", "Adversarial")]
    public bool The_parts_never_overlap(byte count, ushort price)
    {
        var tags = Page(Sold(1, [.. Enumerable.Range(1, (count % 3) + 1).Select(i => Tag((uint)i, $"{price}"))]))[^1].Cells![^1].Tags;
        return tags.Zip(tags.Skip(1)).All(t => t.First.Left + t.First.Width < t.Second.Left);
    }

    [Property]
    [Trait("Spec", "R-1171")]
    [Trait("Category", "Adversarial")]
    public bool The_search_never_empties_a_page(string text) => InfoSearch.Keep([new QuestInfoRow("", "Pain")], text, Language.French).Count == 1;
}
