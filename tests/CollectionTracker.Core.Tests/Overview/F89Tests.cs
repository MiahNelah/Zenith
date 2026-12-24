using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F89")]
public sealed class F89Tests
{
    private const Language Fr = Language.French;

    private static readonly CollectibleKind[] Kinds = Enum.GetValues<CollectibleKind>();

    private static string[] Headings(CollectibleKind kind) => [.. RowCells.Of(kind).Select(c => Loc.Get(Fr, c.Column.Heading))];

    private static IReadOnlyList<string> Cells(CollectibleKind kind, IReadOnlyList<SetSource> sources, string? extra = null)
        => RowCells.Values(RowCells.Of(kind), new RowFacts(sources, extra, c => $"<{c}>", s => s.Label));

    private static IReadOnlyList<string> Cells(CollectibleKind kind, SourceMetadata sources, uint id, string? extra = null) => Cells(kind, sources.For(id), extra);

    [Theory]
    [Trait("Spec", "R-900")]
    [InlineData(CollectibleKind.Mount, "Source|Détail")]
    [InlineData(CollectibleKind.Weapon, "Catégorie|Niveau|Niv. objet")]
    [InlineData(CollectibleKind.Tool, "Catégorie|Niveau|Niv. objet")]
    [InlineData(CollectibleKind.Armour, "Catégorie|Niveau|Niv. objet")]
    [InlineData(CollectibleKind.Quest, "Type|Extension|Journal|Niveau")]
    [InlineData(CollectibleKind.Leve, "Métier|Lieu|Niveau")]
    [InlineData(CollectibleKind.Fish, "Méthode|Provenance|Niveau")]
    [InlineData(CollectibleKind.Vista, "Région|Lieu|Emote|Horaire")]
    [InlineData(CollectibleKind.Craft, "Catégorie|Livre|Niveau")]
    [InlineData(CollectibleKind.Fate, "Lieu|Niveau")]
    [InlineData(CollectibleKind.Dungeon, "Type|Avancement|Niveau")]
    [InlineData(CollectibleKind.Raid, "Type|Lieu|Niveau")]
    [InlineData(CollectibleKind.Trial, "Type|Niveau")]
    [InlineData(CollectibleKind.Monster, "Catégorie|Lieu")]
    [InlineData(CollectibleKind.Title, "Catégorie|Haut fait")]
    [InlineData(CollectibleKind.PortraitFrame, "Catégorie|Condition")]
    [InlineData(CollectibleKind.Material, "Obtention")]
    [InlineData(CollectibleKind.Misc, "Obtention")]
    public void Each_tab_has_its_columns(CollectibleKind kind, string headings) => Assert.Equal(headings.Split('|'), Headings(kind));

    [Fact]
    [Trait("Spec", "R-900")]
    public void The_values_come_from_the_catalogs()
    {
        var fates = Fates.Build([new FateRow(5, "La chasse", 60, 12, "Forêt centrale", "Sombrelinceul", 0, 1, 2, [(7, "Œuf")])], Fr);
        Assert.Equal(["Forêt centrale", "12"], Cells(CollectibleKind.Fate, fates.Sources, 5));
        var vistas = Vistas.Build([new VistaRow(3, "Quais", 9, "Limsa Lominsa", "Noscea", "Scruter", 800, 1159, 0)], Fr);
        Assert.Equal(["<Noscea>", "Limsa Lominsa", "Scruter", "8:00–11:59"], Cells(CollectibleKind.Vista, vistas.Sources, 3));
    }

    [Fact]
    [Trait("Spec", "R-901")]
    public void Several_sources_share_their_cells()
        => Assert.Equal(["<Quest>, <Raid>", "Un; Deux; Trois"], Cells(CollectibleKind.Mount, [new("Quest", "Un"), new("Quest", "Deux"), new("Raid", "Trois")]));

    [Fact]
    [Trait("Spec", "R-901")]
    [Trait("Category", "Adversarial")]
    public void No_source_leaves_every_cell_empty()
        => Assert.All(Kinds, k => Assert.All(Cells(k, (IReadOnlyList<SetSource>)[]), c => Assert.Equal(string.Empty, c)));

    [Fact]
    [Trait("Spec", "R-901")]
    [Trait("Category", "Adversarial")]
    public void Unknown_levels_are_not_zeros()
        => Assert.Equal(["<W>", string.Empty, string.Empty], Cells(CollectibleKind.Weapon, [new SetSource("W", "x") { Facts = new SourceFacts() }]));

    [Fact]
    [Trait("Spec", "R-900")]
    [Trait("Category", "Adversarial")]
    public void A_catch_without_place_keeps_its_ways()
        => Assert.Equal(["<Other Catch>", "Récolte, Mandat", string.Empty], Cells(CollectibleKind.Fish, [new SetSource("Other Catch", "Récolte, Mandat")]));

    [Fact]
    [Trait("Spec", "R-900")]
    [Trait("Category", "Adversarial")]
    public void An_obsolete_item_says_so_an_item_says_nothing()
    {
        Assert.Equal(["Artisanat"], Cells(CollectibleKind.Misc, [new SetSource(MiscItems.Item, "Artisanat")]));
        Assert.Equal([$"<{MiscItems.Obsolete}>, Artisanat"], Cells(CollectibleKind.Misc, [new SetSource(MiscItems.Obsolete, "Artisanat")]));
        Assert.Equal([$"<{MiscItems.Obsolete}>"], Cells(CollectibleKind.Misc, [new SetSource(MiscItems.Obsolete, string.Empty)]));
        Assert.Equal(["Marchand, 3 / 5 cartes"], Cells(CollectibleKind.Misc, [new SetSource(MiscItems.Item, "Marchand")], "3 / 5 cartes"));
    }

    [Fact]
    [Trait("Spec", "R-900")]
    [Trait("Category", "Adversarial")]
    public void The_facts_do_not_change_what_a_source_is()
    {
        var plain = new SetSource("A", "b");
        var known = plain with { Facts = new SourceFacts { Level = 5 } };
        Assert.Equal(plain, known);
        Assert.Equal(plain.GetHashCode(), known.GetHashCode());
        Assert.NotEqual(plain, plain with { Label = "c" });
    }

    [Property]
    [Trait("Spec", "R-900")]
    public bool Every_line_has_a_cell_per_column(byte kind, string? extra, int level)
    {
        var k = Kinds[kind % Kinds.Length];
        var cells = Cells(k, [new SetSource("A", "b") { Facts = new SourceFacts { Level = level } }], extra);
        var columns = RowCells.Of(k);
        return cells.Count == columns.Count && columns.Count > 0 && columns.Select((c, i) => c.Column.Cell == i).All(x => x) && cells.All(c => !c.Contains(" — ", StringComparison.Ordinal) || extra?.Contains('—', StringComparison.Ordinal) == true);
    }

    private static ListColumn Column(float width, float share = 0f) => new(ListColumnKind.Cell, Text.ColumnDetail, width, share);

    [Fact]
    [Trait("Spec", "R-902")]
    public void Text_columns_share_the_room_left()
    {
        var placed = ListColumns.Place([Column(100, 3), Column(50), Column(40, 1)], 30, 330);
        Assert.Equal([(30f, 167.5f), (207.5f, 50f), (267.5f, 62.5f)], placed.Select(p => (p.X, p.Width)));
    }

    [Theory]
    [Trait("Spec", "R-902")]
    [Trait("Category", "Adversarial")]
    [InlineData(0f, 0f)]
    [InlineData(100f, 40f)]
    [InlineData(0f, 5f)]
    public void No_room_never_makes_a_negative_width(float left, float right)
        => Assert.All(ListColumns.Place([Column(100, 3), Column(50)], left, right), p => Assert.True(p.Width >= 0f && p.X >= left));

    [Fact]
    [Trait("Spec", "R-902")]
    [Trait("Category", "Adversarial")]
    public void No_column_is_fine() => Assert.Empty(ListColumns.Place([], 0, 100));

    [Property]
    [Trait("Spec", "R-902")]
    public bool Columns_never_overlap_nor_leave_their_room(byte[] widths, byte[] shares, ushort room)
    {
        var columns = widths.Take(9).Select((w, i) => Column(w, shares.Length == 0 ? 0 : shares[i % shares.Length] % 4)).ToList();
        var right = 20f + room + (ListColumns.Spacing * columns.Count);
        var placed = ListColumns.Place(columns, 20f, right);
        return placed.Count == columns.Count
               && placed.Zip(columns).All(p => ReferenceEquals(p.First.Column, p.Second))
               && placed.Zip(placed.Skip(1)).All(p => p.First.X + p.First.Width <= p.Second.X + 0.01f)
               && placed.All(p => p.X >= 19.99f && p.X + p.Width <= right + 0.05f);
    }

    [Theory]
    [Trait("Spec", "R-904")]
    [InlineData(PieceState.Registered, "Coiffeuse")]
    [InlineData(PieceState.InDresser, "Coiffeuse")]
    [InlineData(PieceState.InOtherSet, "Coiffeuse")]
    [InlineData(PieceState.InRetainer, "À ranger")]
    [InlineData(PieceState.Missing, "Manquante")]
    [InlineData(PieceState.InArmoire, "Bahut")]
    [InlineData(PieceState.InSaddlebag, "À ranger")]
    public void A_piece_has_a_state(PieceState state, string text)
        => Assert.Equal(text, PieceTexts.Of(state, Fr));

    [Fact]
    [Trait("Spec", "R-904")]
    [Trait("Category", "Adversarial")]
    public void No_piece_text_keeps_a_dash()
        => Assert.All(
            from s in Enum.GetValues<PieceState>() from l in Enum.GetValues<Language>() select PieceTexts.Of(s, l),
            t => Assert.True(t.Length > 0 && !t.Contains('—', StringComparison.Ordinal)));
}
