using System.Globalization;
using CollectionTracker.Core.Localization;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-780: a project of the company workshop. <see cref="PlanParts"/>: what the design itself asks for.</summary>
public sealed record WorkshopFacts(string Name)
{
    public string? Plan { get; init; }

    public IReadOnlyList<(LootItem Item, int Count)> PlanParts { get; init; } = [];

    public IReadOnlyList<IReadOnlyList<(LootItem Item, int Count)>> Phases { get; init; } = [];
}

/// <summary>R-781: a part of an airship or of a submersible; the names of the figures are those of the game.</summary>
public sealed record VesselPart(string RankName, int Rank, IReadOnlyList<(string Name, int Value)> Figures, string CapacityName, int Capacity, int Repair);

/// <summary>Spec F76.</summary>
public static class WorkshopInfo
{
    public static IReadOnlyList<QuestInfoRow> Rows(WorkshopFacts project, Language language)
    {
        ArgumentNullException.ThrowIfNull(project);
        var rows = new List<QuestInfoRow> { new(project.Name) { IsHeader = true } };
        void Section(string title, IEnumerable<(LootItem Item, int Count)> parts)
        {
            var lines = parts.Where(p => p.Count > 0).Select(p => Loot.Line(p.Item) with { Quantity = $"{QuestInfo.Number(p.Count, language)}x", Inside = new InfoTarget(InfoKind.Item, p.Item.Id) }).ToList();
            if (lines.Count > 0)
            {
                rows.Add(new QuestInfoRow(title) { IsHeader = true });
                rows.AddRange(lines);
            }
        }

        var plan = Loc.Get(language, Text.WorkshopPlan);
        Section(string.IsNullOrWhiteSpace(project.Plan) ? plan : $"{plan} : {project.Plan.Trim()}", project.PlanParts);
        for (var i = 0; i < project.Phases.Count; i++)
        {
            Section(project.Phases.Count == 1 ? Loc.Get(language, Text.RecipeParts) : Loc.Format(language, Text.WorkshopPhase, i + 1), project.Phases[i]);
        }

        return rows;
    }

    public static IReadOnlyList<QuestInfoRow> Rows(VesselPart part, Language language)
    {
        ArgumentNullException.ThrowIfNull(part);
        static string Plain(int value) => value > 0 ? value.ToString(CultureInfo.InvariantCulture) : string.Empty;
        return
        [
            .. new[] { (Name: part.RankName, Value: Plain(part.Rank)) }
                .Concat(part.Figures.Select(f => (Name: f.Name, Value: f.Value.ToString("+0;-0;0", CultureInfo.InvariantCulture))))
                .Append((Name: part.CapacityName, Value: Plain(part.Capacity)))
                .Append((Name: Loc.Get(language, Text.VesselRepair), Value: Plain(part.Repair)))
                .Select(f => new QuestInfoRow(f.Name.Trim().TrimEnd(':', ' ', '\u00A0', '\u202F'), f.Value) { Compact = true }) // R-825
                .Where(r => r.Label.Length > 0 && r.Value.Length > 0)
                .Chunk(2).SelectMany(p => QuestInfo.Pair(p[0], p.ElementAtOrDefault(1))), // R-831
        ];
    }
}
