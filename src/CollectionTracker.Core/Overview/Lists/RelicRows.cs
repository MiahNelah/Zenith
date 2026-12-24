using System.Globalization;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;

namespace CollectionTracker.Core.Overview;

/// <summary>Spec R-505: the relic category, a line per job or piece, named after the last stage reached.</summary>
public static class RelicRows
{
    /// <param name="stages">Filtered stage rows (<see cref="DisplayRows.Items"/>).</param>
    public static IReadOnlyList<ItemRow> Build(
        CollectibleView view, IReadOnlyList<RelicLine> lines, IReadOnlyList<ItemRow> stages, Func<string, string> seriesLabel, Language language,
        string grouping = Groupings.None, OwnershipFilter state = OwnershipFilter.All,
        Func<uint, int?>? expansionOf = null, Func<int?, string>? expansionName = null)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(seriesLabel);
        var entries = view.Entries.ToDictionary(e => e.Item.Id);
        var shown = stages.Where(r => !r.IsHeader).DistinctBy(r => r.Id).ToDictionary(r => r.Id);
        var result = new List<ItemRow>();
        // R-542: the state is that of the whole line.
        RowStatus? wanted = !view.Known ? null : state switch
        {
            OwnershipFilter.Owned => RowStatus.Owned,
            OwnershipFilter.Available => RowStatus.Available,
            OwnershipFilter.Missing => RowStatus.Missing,
            _ => null,
        };

        // R-534: the lines by series, by job or by state, each with its text.
        var visible = lines
            .Where(l => l.Stages.Any(shown.ContainsKey) && (wanted is null || Line(view, l, entries, string.Empty, language).Status == wanted))
            .ToList();
        IEnumerable<(string Header, string Name, RelicLine Line)> grouped;
        if (grouping == Groupings.State)
        {
            var rows = visible.Select(l => (Line: l, Row: Line(view, l, entries, string.Empty, language))).ToLookup(l => l.Row.Status);
            grouped = Groupings.StateOrder.Where(rows.Contains).SelectMany(s => rows[s].Select(l => (
                Groupings.Counted(Groupings.StateLabel(l.Row, language), rows[s].Count()), $"{Label(view, entries, l.Line)} ({seriesLabel(l.Line.Series)})", l.Line)));
        }
        else if (grouping == Groupings.Expansion) // R-550
        {
            int? Of(RelicLine l) => expansionOf?.Invoke(l.Stages[0]);
            string Title(int? expansion) => $"{expansionName?.Invoke(expansion) ?? "?"} ({Count(view, entries, lines.Where(l => Of(l) == expansion).SelectMany(l => l.Stages))})";
            grouped = visible.GroupBy(l => Of(l) ?? int.MaxValue).OrderBy(g => g.Key).SelectMany(g =>
            {
                var title = Title(Of(g.First()));
                return g.Select(l => (title, $"{Label(view, entries, l)} ({seriesLabel(l.Series)})", l));
            });
        }
        else
        {
            var byJob = grouping == FacetBuilder.JobFacet;
            string Key(RelicLine l) => byJob ? l.Job : l.Series;
            var counts = lines.GroupBy(Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => Count(view, entries, g.SelectMany(l => l.Stages)), StringComparer.Ordinal);
            grouped = visible.GroupBy(Key, StringComparer.Ordinal).SelectMany(g => g.Select(l => (
                $"{(byJob ? g.Key : seriesLabel(g.Key))} ({counts[g.Key]})", byJob && l.Name is null ? $"{Label(view, entries, l)} ({seriesLabel(l.Series)})" : Label(view, entries, l), l)));
        }

        string? header = null;
        foreach (var (title, name, line) in grouped)
        {
            if (title != header)
            {
                result.Add(Groupings.Header(title));
                header = title;
            }

            result.Add(Line(view, line, entries, name, language) with { SectionLabel = line.Stages.Where(shown.ContainsKey).Select(id => shown[id].SectionLabel).FirstOrDefault(), Wish = line.Stages.Count == 1 ? shown[line.Stages[0]].Wish : WishState.None }); // R-661, R-672
        }

        return result;
    }

    /// <summary>R-670.</summary>
    public static IReadOnlyList<ItemRow> Stages(CollectibleView view, RelicLine line, IReadOnlyList<ItemRow> stages, string series, Language language)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(stages);
        var entries = view.Entries.Where(e => line.Stages.Contains(e.Item.Id)).ToDictionary(e => e.Item.Id);
        var rows = stages.Where(r => !r.IsHeader && entries.ContainsKey(r.Id)).DistinctBy(r => r.Id).ToDictionary(r => r.Id);
        return
        [
            Groupings.Header($"{series}, {line.Name ?? line.Job} ({Count(view, entries, line.Stages)})"),
            .. line.Stages.Select((id, i) => (Row: rows.GetValueOrDefault(id), Rank: i + 1)).Where(s => s.Row is not null)
                .Select(s => s.Row! with { Sources = Loc.Format(language, Text.RelicStage, s.Rank, line.Stages.Count), Cells = [$"{s.Rank}/{line.Stages.Count}"] }),
        ];
    }

    /// <summary>R-505, R-661: the last stage reached, else the first.</summary>
    private static string Label(CollectibleView view, Dictionary<uint, CollectibleEntry> entries, RelicLine line)
        => (Reached(view, entries, line) ?? line.Stages.Select(entries.GetValueOrDefault).FirstOrDefault(e => e is not null)?.Item)?.Name ?? line.Name ?? line.Job;

    private static Collectible? Reached(CollectibleView view, Dictionary<uint, CollectibleEntry> entries, RelicLine line)
        => view.Known ? line.Stages.Select(entries.GetValueOrDefault).LastOrDefault(e => e?.Owned == true)?.Item : null;

    /// <summary>"owned / total" over every stage, filtered out or not.</summary>
    private static string Count(CollectibleView view, Dictionary<uint, CollectibleEntry> entries, IEnumerable<uint> stages)
    {
        var all = stages.Where(id => entries.TryGetValue(id, out var e) && e.Followed).ToList(); // R-1121
        return $"{(view.Known ? Number(all.Count(id => entries[id].Owned)) : "?")} / {Number(all.Count)}";
    }

    private static ItemRow Line(CollectibleView view, RelicLine line, Dictionary<uint, CollectibleEntry> entries, string name, Language language)
    {
        var known = line.Stages.Where(entries.ContainsKey).ToList();
        var done = view.Known ? known.Count(id => entries[id].Owned) : 0;
        var untracked = known.Count > 0 && !known.Exists(id => entries[id].Followed); // R-1121
        var reached = Reached(view, entries, line);
        var icon = reached ?? (known.Count > 0 ? entries[known[0]].Item : null);
        return new ItemRow(
            line.Stages[0],
            icon?.Icon ?? 0,
            name,
            !view.Known || untracked ? RowStatus.Unknown : done == 0 ? RowStatus.Missing : done == known.Count ? RowStatus.Owned : RowStatus.Available,
            line.Name is null ? line.Job : string.Empty,
            string.Empty)
        {
            ItemId = icon?.Id ?? 0,
            StatusText = untracked ? Loc.Get(language, Text.CraftUntracked) : !view.Known ? null : Loc.Get(language, done == 0 ? Text.Missing : done == known.Count ? Text.CompletionComplete : Text.CompletionInProgress),
            Expandable = line.Stages.Count > 1, // R-672
            Cells = line.Name is null ? [line.Job] : [], // R-900
            Steps = [.. known.Select(id => view.Known && entries[id].Owned)], // R-536
        };
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
