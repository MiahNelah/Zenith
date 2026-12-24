using System.Globalization;
using CollectionTracker.Core.Collectibles;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Plugin.Services;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace CollectionTracker.Game;

/// <summary>An action of a beast; <see cref="Id"/> 0 for none.</summary>
internal readonly record struct BeastAction(uint Id, string Name, uint Icon);

/// <param name="Class">1 to 8, 0 when not known.</param>
/// <param name="Element">The row of XBMElement, which has the physical attacks too; past them for magic without element; 0 when not known.</param>
/// <param name="ElementIcon">0 for what is not an element.</param>
internal sealed record BeastFacts(uint Id, uint Class, string ClassName, uint Element, string ElementName, uint ElementIcon, BeastAction Trick, BeastAction Release, BeastAction Borrow)
{
    /// <summary>R-1354: the symbol of what is not an element, 0 when it is one or is not known.</summary>
    public uint ElementGlyph => Element switch
    {
        7 => (uint)BitmapFontIcon.BluntDamage,
        8 => (uint)BitmapFontIcon.PiercingDamage,
        9 => (uint)BitmapFontIcon.SlashingDamage,
        BeastReader.Neutral => (uint)BitmapFontIcon.MagicalDamage,
        _ => 0,
    };
}

/// <summary>R-1348: what the sheets say of the beasts.</summary>
internal static class BeastReader
{
    private const uint FirstClass = 17741; // Addon
    private const uint FirstTechnique = 44935; // Action: two per beast, in their order
    private const uint LastBeast = 50;
    private const uint FirstOfClass = 44896; // Action
    private const uint Elements = 60650; // their symbols, in the order of the aspects of the actions
    private const uint Magic = 5; // AttackType
    public const uint Neutral = 10; // after the rows of XBMElement

    public static BeastFacts? Of(IDataManager data, uint id)
    {
        var sheet = data.GetExcelSheet<RawRow>(name: "XBMPet");
        if (id == 0 || sheet.Columns.Count < 6 || sheet.GetRowOrDefault(id) is not { } beast)
        {
            return null;
        }

        uint Number(int column) => uint.TryParse(Convert.ToString(beast.ReadColumn(column), CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, out var value) ? value : 0;
        var actions = data.GetExcelSheet<Lumina.Excel.Sheets.Action>();
        BeastAction Action(uint action) => action != 0 && actions.GetRowOrDefault(action) is { } found && found.Name.ExtractText() is { Length: > 0 } name ? new BeastAction(action, name, found.Icon) : default;
        var kind = Number(1) is >= 1 and <= 8 and var known ? known : 0;
        var (element, elementName, icon) = AttackOf(data, actions.GetRowOrDefault(Number(5)));
        var first = id <= LastBeast ? FirstTechnique + ((id - 1) * 2) : 0;
        return new BeastFacts(
            id,
            kind,
            kind == 0 ? string.Empty : data.GetExcelSheet<Addon>().GetRowOrDefault(FirstClass + kind - 1)?.Text.ExtractText() ?? string.Empty,
            element,
            elementName,
            icon,
            Action(first),
            Action(first == 0 ? 0 : first + 1),
            Action(kind == 0 ? 0 : FirstOfClass + kind - 1));
    }

    private static (uint Element, string Name, uint Icon) AttackOf(IDataManager data, Lumina.Excel.Sheets.Action? attack)
    {
        if (attack is not { AttackType.RowId: not 0 } hit)
        {
            return default;
        }

        uint element = hit.AttackType.RowId == Magic
            ? hit.Aspect switch { 1 => 1u, 2 => 5u, 3 => 2u, 4 => 3u, 5 => 4u, 6 => 6u, _ => 0u }
            : hit.AttackType.RowId switch { 1 => 9u, 2 => 8u, 3 => 7u, _ => 0u };
        if (element != 0 && data.GetExcelSheet<RawRow>(name: "XBMElement").GetRowOrDefault(element)?.ReadStringColumn(0).ExtractText() is { Length: > 0 } name)
        {
            return (element, name, hit.AttackType.RowId == Magic ? Elements + hit.Aspect : 0);
        }

        return (Neutral, Names.Capitalize(hit.AttackType.ValueNullable?.Name.ExtractText()) ?? string.Empty, 0);
    }

    public static IReadOnlyList<BeastFacts> All(IDataManager data)
        => [.. data.GetExcelSheet<RawRow>(name: "XBMPet").Select(r => Of(data, r.RowId)).OfType<BeastFacts>()];
}
