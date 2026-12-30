using System.Numerics;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Dalamud.Bindings.ImGui;

namespace Zenith.Ui;

/// <summary>Spec F20: progress of every section, overall and per expansion. Display only.</summary>
internal sealed class RecapView(OutfitView outfits, IReadOnlyList<CollectibleTab> tabs, UiContext ui, Action<string> open)
{
    private Recap? recap;
    private object[] lastViews = [];
    private int lastOrder = -1;

    public static string Title => L.T(Text.TabRecap);

    /// <summary>Display name of a section.</summary>
    public string SectionTitle(string section)
        => section == Sections.Outfit ? OutfitView.Title : tabs.FirstOrDefault(t => t.Section == section)?.Title ?? section;

    /// <summary>The current recap, rebuilt only when a section changed (also used by the native UI).</summary>
    public Recap Current => Refresh();

    public void Draw()
    {
        var current = Refresh();
        var global = current.Global;
        ImGui.TextUnformatted(L.F(Text.GlobalProgress, global.Owned, global.Total, Percent(global)));
        var excluded = UiContext.ExcludedBadge(outfits.View.Excluded + tabs.Sum(t => t.View.Excluded));
        Toolbar.Header(global.Ratio, Percent(global), excluded is null ? [] : [excluded]);
        ImGui.Spacing();

        if (ImGui.BeginChild("##recapBody", Vector2.Zero, false))
        {
            Widgets.Heading(L.T(Text.BySection));
            DrawRows("##recapSections", current.Sections.Select(s => (SectionTitle(s.Section), s.Progress, s.Known, (string?)s.Section)));
            ImGui.Spacing();
            Widgets.Heading(L.T(Text.ByExpansion));
            DrawRows("##recapExpansions", current.Expansions.Select(e => (ui.ExpansionName(e.Expansion), e.Progress, true, (string?)null)));
        }

        ImGui.EndChild();
    }

    private void DrawRows(string id, IEnumerable<(string Name, Progress Progress, bool Known, string? Section)> rows)
    {
        if (!ImGui.BeginTable(id, 3, ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp))
        {
            return;
        }

        ImGui.TableSetupColumn("##name", ImGuiTableColumnFlags.WidthFixed, 230);
        ImGui.TableSetupColumn("##bar", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn("##count", ImGuiTableColumnFlags.WidthFixed, 110);
        foreach (var (name, progress, known, section) in rows)
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            if (section is not null)
            {
                // Clicking a section opens it.
                if (ImGui.Selectable($"{name}##{id}{section}"))
                {
                    open(section);
                }
            }
            else
            {
                ImGui.TextUnformatted(name);
            }

            ImGui.TableNextColumn();
            ImGui.ProgressBar(known ? progress.Ratio : 0f, new Vector2(-1, 0), known ? Percent(progress) : "?");
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(known ? L.F(Text.Progress, progress.Owned, progress.Total) : $"? / {progress.Total}");
        }

        ImGui.EndTable();
    }

    private static string Percent(Progress progress)
        => (progress.Ratio * 100).ToString("0.0", System.Globalization.CultureInfo.CurrentCulture) + " %";

    /// <summary>Rebuilt only when one of the section views was rebuilt (ownership or options changed).</summary>
    private int lastTracking = -1;

    private Recap Refresh()
    {
        object[] views = [outfits.View, .. tabs.Select(t => (object)t.View)];
        if (recap is null || lastTracking != ui.TrackingVersion || lastOrder != ui.TabOrderVersion || views.Length != lastViews.Length || views.Where((v, i) => !ReferenceEquals(v, lastViews[i])).Any())
        {
            var known = new HashSet<string>(StringComparer.Ordinal);
            if (outfits.Known)
            {
                known.Add(Sections.Outfit);
            }

            var followed = tabs.Where(t => t.Follows).ToList(); // R-697, R-922
            var sets = ui.Follows(Sections.Outfit);
            known.UnionWith(followed.Where(t => t.View.Known).Select(t => t.Section));
            recap = RecapBuilder.Build(
                ui.Ordered([.. sets ? (string[])[Sections.Outfit] : [], .. followed.Where(t => t.Kind is not (Core.Collectibles.CollectibleKind.DeepDungeon or Core.Collectibles.CollectibleKind.TreasureDungeon) /* R-1783, R-2211 */).Select(t => t.Section)]), // R-520
                outfits.ProgressItems().Concat(followed.SelectMany(t => t.ProgressItems())),
                known);
            lastViews = views;
            lastTracking = ui.TrackingVersion;
            lastOrder = ui.TabOrderVersion;
        }

        return recap;
    }
}
