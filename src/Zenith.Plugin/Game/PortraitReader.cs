using Zenith.Core.Collectibles;
using Dalamud.Game;
using Dalamud.Plugin.Services;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace Zenith.Game;

/// <summary>Spec F172: what each portrait item unlocks.</summary>
internal static class PortraitReader
{
    public static ILookup<uint, PortraitGift> Read(IDataManager data)
    {
        var parts = new List<(PortraitCondition Condition, PortraitGift Gift)>();
        void Add(PortraitPart part, uint id, string name, int icon, int image, RowRef<BannerCondition> asked)
        {
            if (asked.ValueNullable is { UnlockType1: PortraitKits.ByKit or PortraitKits.ByRank } condition)
            {
                parts.Add((new PortraitCondition(condition.UnlockType1, condition.UnlockCriteria1[0].RowId), new PortraitGift(part, id, name, (uint)Math.Max(0, icon), (uint)Math.Max(0, image))));
            }
        }

        foreach (var frame in data.GetExcelSheet<BannerFrame>())
        {
            Add(PortraitPart.Frame, frame.RowId, frame.Name.ExtractText(), frame.Icon, frame.Image, frame.UnlockCondition);
        }

        foreach (var back in data.GetExcelSheet<BannerBg>())
        {
            Add(PortraitPart.Background, back.RowId, back.Name.ExtractText(), back.Icon, back.Image, back.UnlockCondition);
        }

        foreach (var accent in data.GetExcelSheet<BannerDecoration>())
        {
            Add(PortraitPart.Accent, accent.RowId, accent.Name.ExtractText(), accent.Icon, accent.Image, accent.UnlockCondition);
        }

        foreach (var plate in data.GetExcelSheet<CharaCardBase>())
        {
            Add(PortraitPart.Plate, plate.RowId, plate.Name.ExtractText(), 0, 0, plate.UnlockCondition);
        }

        foreach (var plate in data.GetExcelSheet<CharaCardDecoration>())
        {
            Add(PortraitPart.Plate, plate.RowId, plate.Name.ExtractText(), 0, 0, plate.UnlockCondition);
        }

        foreach (var plate in data.GetExcelSheet<CharaCardHeader>())
        {
            Add(PortraitPart.Plate, plate.RowId, plate.Name.ExtractText(), 0, 0, plate.UnlockCondition);
        }

        var english = data.GetExcelSheet<Item>(ClientLanguage.English);
        var items = data.GetExcelSheet<Item>().Where(i => i.ItemAction.ValueNullable?.Action.RowId == PortraitKits.Action)
            .Select(i => (i.RowId, i.AdditionalData.RowId, english.GetRowOrDefault(i.RowId)?.Name.ExtractText() ?? string.Empty));
        var frames = data.GetExcelSheet<BannerFrame>(ClientLanguage.English);
        var links = PortraitKits.Link(items, parts.Where(p => p.Gift.Part == PortraitPart.Frame).Select(p => (p.Condition, frames.GetRowOrDefault(p.Gift.Id)?.Name.ExtractText() ?? string.Empty))
            .Concat(parts.Where(p => p.Condition.Type == PortraitKits.ByKit).Select(p => (p.Condition, string.Empty))));
        return parts.Where(p => links.ContainsKey(p.Condition)).ToLookup(p => links[p.Condition], p => p.Gift);
    }
}
