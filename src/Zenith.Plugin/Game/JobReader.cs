using Zenith.Core.Collectibles;
using Zenith.Core.Outfits;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace Zenith.Game;

/// <summary>Spec F166: the classes and the jobs, from the game's sheets.</summary>
internal static class JobReader
{
    private const uint Framed = 62100; // the icons of the jobs, by their numbers

    /// <param name="wearers">ClassJobCategory → its classes and jobs.</param>
    public static JobCatalog Load(IDataManager data, IReadOnlyDictionary<uint, IReadOnlyList<uint>> wearers, IReadOnlyList<OutfitSet> sets, NpcCatalog npcs)
    {
        IReadOnlyList<uint> Of(uint category) => wearers.GetValueOrDefault(category) ?? [];
        var experience = data.GetExcelSheet<ParamGrow>().Where(p => p.ExpToNext > 0).ToDictionary(p => (int)p.RowId, p => (int)p.ExpToNext);
        var last = experience.Keys.DefaultIfEmpty(0).Max();
        var jobs = data.GetExcelSheet<ClassJob>().Where(j => j.RowId != 0 && j.ClassJobCategory.RowId != 0 && j.ExpArrayIndex >= 0 && !j.Name.IsEmpty).OrderBy(j => j.UIPriority).ThenBy(j => j.RowId).ToList();
        uint BaseOf(ClassJob job) => job.ClassJobParent.RowId == job.RowId ? 0 : job.ClassJobParent.RowId;

        var quests = data.GetExcelSheet<Quest>().Where(q => q.JournalGenre.RowId != 0 && !q.Name.IsEmpty).GroupBy(q => q.JournalGenre.RowId)
            .Select(g => (Quests: g.OrderBy(q => q.ClassJobLevel[0]).ThenBy(q => q.SortKey).ToList(), Job: OwnerOf([.. g], Of)))
            .Where(g => g.Job != 0).ToLookup(g => g.Job, g => g.Quests);
        var items = data.GetExcelSheet<Item>();
        var actions = data.GetExcelSheet<Lumina.Excel.Sheets.Action>().Where(a => a.IsPlayerAction && !a.IsPvP && a.ClassJobLevel > 0 && !a.Name.IsEmpty).ToList();
        var traits = data.GetExcelSheet<Trait>().Where(t => t.ClassJob.RowId != 0 && t.Level > 0 && !t.Name.IsEmpty).ToList();
        var crafts = data.GetExcelSheet<CraftAction>().Where(a => a.ClassJobLevel > 0 && !a.Name.IsEmpty).ToList();
        var worn = sets.Select(s => (s.SetId, Pieces: s.Pieces.Where(p => items.HasRow(p.ItemId)).Select(p => items.GetRow(p.ItemId)).ToList())).Where(s => s.Pieces.Count > 0)
            .Select(s => (s.SetId, Level: s.Pieces.Max(p => (int)p.LevelEquip), Jobs: s.Pieces.Select(p => (IEnumerable<uint>)Of(p.ClassJobCategory.RowId)).Aggregate((a, b) => a.Intersect(b)).ToHashSet()))
            .Where(s => s.Jobs.Count > 0).OrderBy(s => s.Level).ToList();
        var alone = items.Where(i => i.EquipSlotCategory.RowId != 0 && Of(i.ClassJobCategory.RowId).Count == 1).GroupBy(i => Of(i.ClassJobCategory.RowId)[0]).ToDictionary(g => g.Key, g => g.Max(i => (int)i.LevelEquip));

        JobRow Row(ClassJob job)
        {
            var parent = BaseOf(job);
            bool Mine(uint owner) => owner == job.RowId || (parent != 0 && owner == parent);
            var family = jobs.Where(j => BaseOf(j) == (parent == 0 ? job.RowId : parent)).Select(j => j.RowId).Append(parent == 0 ? job.RowId : parent).ToHashSet();
            var own = quests[job.RowId].SelectMany(q => q).ToList();
            var unlock = job.UnlockQuest.RowId == 0 ? (Quest?)null : job.UnlockQuest.ValueNullable;
            List<JobAction> known =
            [
                .. actions.Where(a => Mine(a.ClassJob.RowId) && Of(a.ClassJobCategory.RowId).Contains(job.RowId) && (a.UnlockLink.RowId == 0 || a.UnlockLink.Is<Quest>())) // R-1567: not the spells of the blue mage
                    .Select(a => new JobAction(a.Name.ExtractText(), a.Icon, a.ClassJobLevel, JobActionKind.Own, a.RowId, a.UnlockLink.RowId)),
                .. crafts.Where(a => Mine(a.ClassJob.RowId)).Select(a => new JobAction(a.Name.ExtractText(), a.Icon, a.ClassJobLevel, JobActionKind.Own, 0, a.QuestRequirement.RowId)),
                .. actions.Where(a => a.IsRoleAction && !data.GetExcelSheet<ClassJob>().HasRow(a.ClassJob.RowId) && Of(a.ClassJobCategory.RowId).Contains(job.RowId))
                    .Select(a => new JobAction(a.Name.ExtractText(), a.Icon, a.ClassJobLevel, JobActionKind.Role, a.RowId)),
                .. traits.Where(t => Mine(t.ClassJob.RowId) && (Of(t.ClassJobCategory.RowId) is not { Count: > 0 } users || users.Contains(job.RowId)))
                    .Select(t => new JobAction(t.Name.ExtractText(), (uint)Math.Max(0, t.Icon), t.Level, JobActionKind.Trait, 0, t.Quest.RowId)),
            ];
            Item? crystal = job.ItemSoulCrystal.RowId == 0 ? null : job.ItemSoulCrystal.ValueNullable;
            return new JobRow(
                job.RowId, Names.Capitalize(job.Name.ExtractText()), Framed + job.RowId, RoleOf(job),
                job.IsLimitedJob ? Math.Max(alone.GetValueOrDefault(job.RowId), known.Where(a => a.Kind != JobActionKind.Role).Select(a => a.Level).DefaultIfEmpty(0).Max()) : last, parent) // R-1562
            {
                Unlock = (unlock ?? own.Select(q => (Quest?)q).FirstOrDefault()) is { } first ? NpcReader.QuestOf(first) : null,
                ByQuest = unlock is not null,
                Limited = job.IsLimitedJob,
                Crystal = crystal is { } stone ? (stone.RowId, Names.Capitalize(stone.Name.ExtractText()) ?? string.Empty, stone.Icon) : null,
                Quests = [.. own.Select(NpcReader.QuestOf)],
                Pictures = [.. own.Select(q => (uint)q.Icon)],
                People = [.. own.Select(q => q.IssuerStart.RowId).Where(npcs.Lines.ContainsKey).GroupBy(n => npcs.Lines[n]).OrderByDescending(g => g.Count())
                    .Select(g => (Id: g.First(), Line: npcs.Details[g.Key])).Select(p => (p.Id, p.Line.Name?.Trim() ?? string.Empty, p.Line.Place))],
                Outfits = [.. worn.Where(s => s.Jobs.Contains(job.RowId) && s.Jobs.IsSubsetOf(family)).Select(s => s.SetId)],
                Actions = known,
            };
        }

        return Jobs.Build(jobs.Select(Row), experience, Ui.L.Language);
    }

    /// <summary>R-1565: the only class or job that more than half of the quests of a genre are for, 0 for none.</summary>
    private static uint OwnerOf(List<Quest> quests, Func<uint, IReadOnlyList<uint>> of)
        => quests.Select(q => of(q.ClassJobCategory0.RowId)).Where(j => j.Count == 1).GroupBy(j => j[0]).Where(g => g.Count() * 2 > quests.Count).Select(g => g.Key).FirstOrDefault();

    private static JobRole RoleOf(ClassJob job)
    {
        const uint Magic = 31; // ClassJobCategory
        const uint Land = 32;
        const uint Hand = 33;
        return (job.ClassJobCategory.RowId, job.Role) switch
        {
            (Land, _) => JobRole.Gatherer,
            (Hand, _) => JobRole.Crafter,
            (_, 1) => JobRole.Tank,
            (_, 2) => JobRole.Melee,
            (_, 4) => JobRole.Healer,
            (Magic, _) => JobRole.Caster,
            _ => JobRole.Ranged,
        };
    }
}
