using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F83")]
public sealed class F83Tests
{
    private static InfoPlan Plan(string shape) => InfoHeights.Plan([.. shape.Select(c => new QuestInfoRow("x") { IsHeader = c is '#' or 'T', Cells = c == 'T' ? [new InfoCell("a")] : null, Compact = c == '-' })]);

    private static string[] Page(params Origin[] origins)
        => [.. F64Data.Rows(origins).Skip(1).Select(r => (r.IsHeader ? $"# {r.Label} " : string.Empty) + (r.Cells is null && r.IsHeader ? string.Empty : F64Data.Said(r)))];

    private static string[] Gear(GearFacts gear) => [.. GearInfo.Rows(gear, Language.French).Select(r => $"{r.Label} {r.Value}" + (r.Beside is { } b ? $" | {b.Label} {b.Value}" : string.Empty))];

    [Fact]
    [Trait("Spec", "R-850")]
    public void A_title_waits_for_its_content()
    {
        Assert.Equal((0, 2), InfoHeights.Window(Plan("..#.."), 0f, 90f));
        Assert.Equal((0, 4), InfoHeights.Window(Plan("..#.."), 0f, 112f));
    }

    [Theory]
    [Trait("Spec", "R-850")]
    [Trait("Category", "Adversarial")]
    [InlineData(".##.", 90f, 1)]
    [InlineData("##.", 60f, 1)]
    [InlineData("#", 26f, 1)]
    [InlineData("..#", 200f, 3)]
    public void Something_is_always_shown_and_a_last_title_stays(string shape, float height, int count) => Assert.Equal((0, count), InfoHeights.Window(Plan(shape), 0f, height));

    [Fact]
    [Trait("Spec", "R-851")]
    public void Headings_are_part_of_the_title() => Assert.Equal([0f, 44f, 78f], Plan("T.#").Tops);

    [Property]
    [Trait("Spec", "R-850")]
    public bool A_title_is_never_last_above_its_content(byte[] kinds, ushort scroll, byte extra)
    {
        var shape = string.Concat(kinds.Select(k => "#.-T"[k % 4]));
        var (first, count) = InfoHeights.Window(Plan(shape), scroll % 2000, 70f + extra);
        var last = first + count - 1;
        return count <= 1 || last == shape.Length - 1 || shape[last] is not ('#' or 'T');
    }

    [Fact]
    [Trait("Spec", "R-851")]
    public void A_sale_is_a_table_with_headings()
        => Assert.Equal(
            ["# Marchand Prix | Marchand | Lieu", "5 | Smydhaemr | Limsa", "5 | Merlwyb | "],
            Page(F64Data.Way(OriginKind.Shop, "5") with { Second = "Smydhaemr", Third = "Limsa" }, F64Data.Way(OriginKind.Shop, "5") with { Second = "Merlwyb" }));

    [Fact]
    [Trait("Spec", "R-851")]
    [Trait("Category", "Adversarial")]
    public void An_empty_column_has_no_heading() => Assert.Equal(["# Marchand Prix | Marchand", "5 | Merlwyb"], Page(F64Data.Way(OriginKind.Shop, "5") with { Second = "Merlwyb", Third = " " }));

    [Fact]
    [Trait("Spec", "R-851")]
    [Trait("Category", "Adversarial")]
    public void A_single_information_is_no_table() => Assert.Equal(["# Quête ", "Une quête"], Page(F64Data.Way(OriginKind.Quest, "Une quête")));

    [Fact]
    [Trait("Spec", "R-851")]
    [Trait("Category", "Adversarial")]
    public void Two_merchants_of_one_price_are_two_lines()
        => Assert.Equal(3, Page(F64Data.Way(OriginKind.Exchange, "5") with { Second = "A" }, F64Data.Way(OriginKind.Exchange, "5") with { Second = "B" }).Length);

    [Fact]
    [Trait("Spec", "R-851")]
    [Trait("Category", "Adversarial")]
    public void A_text_too_long_is_whole_under_the_cursor()
    {
        var name = new string('m', 100);
        var rows = InfoTable.Fit(F64Data.Rows(F64Data.Way(OriginKind.Monster, name) with { Second = "Zone" }, F64Data.Way(OriginKind.Monster, "Loup") with { Second = "Zone" }), t => t.Length * 6.5f, 500f); // R-866
        Assert.Contains(name, rows[2].Tooltip);
        Assert.Null(rows[3].Tooltip);
    }

    [Property]
    [Trait("Spec", "R-851")]
    public bool Columns_start_in_order_under_their_headings(byte[] ways)
    {
        var rows = F64Data.Rows([.. ways.Select((w, i) => F64Data.Way((OriginKind)(w % 17), $"{i}") with { Second = w % 3 == 0 ? null : "b", Third = w % 5 == 0 ? "c" : null })]);
        float[]? columns = null;
        foreach (var row in rows)
        {
            var at = row.Cells?.Select(c => c.At).ToArray();
            if (row.IsHeader)
            {
                columns = at;
            }

            if (at is not null && (at[0] != 0f || at.Zip(at.Skip(1)).Any(p => p.First >= p.Second) || !at.SequenceEqual(columns ?? [])))
            {
                return false;
            }
        }

        return true;
    }

    [Fact]
    [Trait("Spec", "R-851")]
    public void A_long_column_takes_the_room_of_the_short_ones()
    {
        var rows = InfoTable.Fit(F64Data.Rows(F64Data.Way(OriginKind.Exchange, new string('m', 45)) with { Second = "Rowena" }), t => t.Length * 6.5f, 500f); // R-866
        Assert.Null(rows[2].Tooltip);
        Assert.True(rows[2].Cells![1].Left > 300f);
        Assert.Equal(rows[1].Cells!.Select(c => c.Left), rows[2].Cells!.Select(c => c.Left));
    }

    [Fact]
    [Trait("Spec", "R-852")]
    public void A_delivery_names_its_columns()
    {
        var title = ItemUses.Rows(F63Data.Item(1), [.. ItemUses.Delivery(new CompanyDelivery("Mineur", 5, 10, [(60, 5, 7)]), Language.French)], _ => null, Language.French)[1];
        Assert.Equal("Niveau | Quantité | Expérience | Sceaux", F64Data.Said(title));
    }

    [Fact]
    [Trait("Spec", "R-851")]
    public void A_range_comes_before_the_name()
    {
        var rows = ItemUses.Rows(F63Data.Item(1), [new ItemUse(UseKind.Collectable, 5, string.Empty) { Quantity = "5x - 10x" }], id => F63Data.Item(id), Language.French);
        Assert.Equal(["Quantité | Objet", "5x - 10x | Objet 5"], rows.Skip(1).Select(F64Data.Said));
    }

    [Fact]
    [Trait("Spec", "R-854")]
    public void Figures_are_on_two_columns()
        => Assert.Equal(
            ["Niveau 47 | Niveau d'objet 48", "Dégâts 78 | Délai 2,8 s", "Habileté 79 / 90 \uE03C | Matérias 1"],
            Gear(new GearFacts(47, 48, [new("Dégâts", 78), new("Habileté", 79, 11), new("Défense", 0)]) { DelayName = "Délai", Delay = 2800, Slots = 1 }));

    [Fact]
    [Trait("Spec", "R-854")]
    [Trait("Category", "Adversarial")]
    public void Gear_without_figure_has_no_header() => Assert.Empty(Gear(new GearFacts(1, 290, [new("Défense", 0), new(" ", 5)])));

    [Property]
    [Trait("Spec", "R-854")]
    public bool Only_the_last_line_may_be_alone(byte[] values)
    {
        var rows = GearInfo.Rows(new GearFacts(1, 5, [.. values.Select((v, i) => new GearFigure($"f{i}", v))]), Language.French);
        return rows.All(r => r.Compact) && rows.SkipLast(1).All(r => r.Beside is not null) && rows.Count > 0 == values.Any(v => v > 0);
    }

    [Fact]
    [Trait("Spec", "R-855")]
    public void A_monster_says_everything_on_one_page()
    {
        var monster = new MonsterRow(1, "loup") { Zones = [new MonsterZone("Thanalan", "Le Thanalan")], Hunts = [("Gladiateur 01", 3)] };
        Assert.Equal(["Loup", "Lieux d'apparition", "Thanalan | Le Thanalan", "Carnet de chasse", "Gladiateur 01"], Monsters.Rows(monster, _ => null, _ => null, Language.French).Select(r => r.IsHeader ? r.Label : F64Data.Said(r)));
        Assert.Equal("3x", Monsters.Rows(monster, _ => null, _ => null, Language.French)[^1].Quantity);
    }

    [Fact]
    [Trait("Spec", "R-855")]
    [Trait("Category", "Adversarial")]
    public void Monsters_of_one_name_share_their_pages()
        => Assert.Equal([("A 01", 3), ("B 02", 1)], Monsters.Build([new MonsterRow(1, "a") { Hunts = [("A 01", 3)] }, new MonsterRow(2, "a") { Hunts = [("A 01", 3), ("B 02", 1)] }]).Details[1].Hunts);
}
