using System.Globalization;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace CollectionTracker.Game;

/// <summary>R-1320: what the sheets of a collection say, as columns, filters, sorts and groups.</summary>
internal static class SheetFacets
{
    public static IReadOnlyList<Facet> Mounts(IDataManager data)
        => [FacetBuilder.Named("seats", Text.SheetSeats, data.GetExcelSheet<Mount>().Select(m => (m.RowId, m.ExtraSeats + 1u, (string?)(m.ExtraSeats + 1).ToString(CultureInfo.InvariantCulture))))];

    public static IReadOnlyList<Facet> Minions(IDataManager data)
        =>
        [
            FacetBuilder.Named("family", Text.SheetFamily, data.GetExcelSheet<Companion>().Select(m => (m.RowId, m.MinionRace.RowId, m.MinionRace.ValueNullable?.Name.ExtractText()))),
            FacetBuilder.Named("behaviour", Text.SheetBehaviour, data.GetExcelSheet<Companion>().Select(m => (m.RowId, m.Behavior.RowId, m.Behavior.ValueNullable?.Name.ExtractText()))),
            .. Verminion(data),
        ];

    /// <summary>R-1350: the figures of Lord of Verminion.</summary>
    private static IReadOnlyList<Facet> Verminion(IDataManager data)
    {
        var told = data.GetExcelSheet<CompanionTransient>();
        var all = data.GetExcelSheet<Companion>().Where(m => m.HP > 0).Select(m => (m.RowId, Minion: m, Told: told.GetRowOrDefault(m.RowId))).Where(m => m.Told is not null).Select(m => (m.RowId, m.Minion, Told: m.Told!.Value)).ToList();
        string Said(uint label) => data.GetExcelSheet<Addon>().GetRowOrDefault(label)?.Text.ExtractText().Trim() ?? string.Empty;
        return
        [
            FacetBuilder.Numbers("vhp", Text.MinionHp, all.Select(m => (m.RowId, (uint)m.Minion.HP))),
            FacetBuilder.Numbers("vcost", Text.MinionCost, all.Select(m => (m.RowId, (uint)m.Minion.Cost))),
            FacetBuilder.Numbers("vattack", Text.MinionAttack, all.Select(m => (m.RowId, (uint)m.Told.Attack))),
            FacetBuilder.Numbers("vdefense", Text.MinionDefense, all.Select(m => (m.RowId, (uint)m.Told.Defense))),
            FacetBuilder.Numbers("vspeed", Text.MinionSpeed, all.Select(m => (m.RowId, (uint)m.Told.Speed))),
            FacetBuilder.Named("vauto", Text.AutoAttack, all.Select(m => (m.RowId, m.Told.HasAreaAttack ? 2u : 1u, (string?)Said(m.Told.HasAreaAttack ? 9611u : 9610u)))),
            FacetBuilder.Several("vstrong", Text.StrongAgainst, [.. Strengths.Select(s => Core.Collectibles.Names.Capitalize(Ui.L.T(s)) ?? string.Empty)], all.Select(m => (m.RowId, StrengthsOf(m.Told)))),
            FacetBuilder.Names("vaction", Text.MinionTechnique, all.Select(m => (m.RowId, (string?)m.Told.SpecialActionName.ExtractText()))),
            FacetBuilder.Named("vtype", Text.MinionTechniqueType, all.Select(m => (m.RowId, m.Told.MinionSkillType.RowId, m.Told.MinionSkillType.ValueNullable?.Name.ExtractText()))),
            FacetBuilder.Numbers("vpoints", Text.MinionPoints, all.Select(m => (m.RowId, (uint)m.Minion.SkillCost))),
        ];
    }

    /// <summary>R-1347: the targets a minion is strong against.</summary>
    public static IReadOnlyList<Text> Strengths { get; } = [Text.VerminionGates, Text.VerminionEyes, Text.VerminionShields, Text.VerminionStones];

    /// <summary>The ranks among <see cref="Strengths"/>.</summary>
    public static IReadOnlyList<int> StrengthsOf(CompanionTransient minion)
        => [.. new[] { minion.StrengthGate, minion.StrengthEye, minion.StrengthShield, minion.StrengthArcana }.Index().Where(s => s.Item).Select(s => s.Index)];

    /// <summary>R-1350: shown at first, in the order of the page of a beast.</summary>
    public static IReadOnlyList<Facet> Beasts(IDataManager data)
    {
        var all = BeastReader.All(data);
        Dictionary<uint, CellPicture> Pictures(Func<BeastFacts, BeastAction> of) => all.Where(b => of(b).Id != 0).ToDictionary(b => b.Id, b => new CellPicture(of(b).Icon, of(b).Id)); // R-1352
        Facet[] facets =
        [
            FacetBuilder.Named("bclass", Text.BeastClass, all.Select(b => (b.Id, b.Class, (string?)b.ClassName))),
            FacetBuilder.Named("bauto", Text.AutoAttack, all.Select(b => (b.Id, b.Element, (string?)b.ElementName))) with { Pictures = all.Where(b => (b.ElementIcon | b.ElementGlyph) != 0).ToDictionary(b => b.Id, b => new CellPicture(b.ElementIcon) { Glyph = b.ElementGlyph }) },
            FacetBuilder.Names("btrick", Text.BeastTrick, all.Select(b => (b.Id, (string?)b.Trick.Name))) with { Pictures = Pictures(b => b.Trick) },
            FacetBuilder.Names("brelease", Text.BeastRelease, all.Select(b => (b.Id, (string?)b.Release.Name))) with { Pictures = Pictures(b => b.Release) },
            FacetBuilder.Names("bborrow", Text.BeastBorrow, all.Select(b => (b.Id, (string?)b.Borrow.Name))) with { Pictures = Pictures(b => b.Borrow) },
        ];
        return [.. facets.Select(f => f with { Shown = true })];
    }

    public static IReadOnlyList<Facet> Bardings(IDataManager data)
        => [FacetBuilder.Named("company", Text.InfoCompany, data.GetExcelSheet<BuddyEquip>().Select(b => (b.RowId, b.GrandCompany.RowId, b.GrandCompany.ValueNullable?.Name.ExtractText())))];
}
