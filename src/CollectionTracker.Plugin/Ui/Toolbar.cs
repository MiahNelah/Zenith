using System.Numerics;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility;

namespace CollectionTracker.Ui;

/// <summary>A small icon next to a section's progress bar, explained by its tooltip.</summary>
internal sealed record Badge(FontAwesomeIcon Icon, Vector4 Color, string Tooltip);

/// <summary>
/// Shared layout of every section: a one-line header (progress bar and badges) and a one-line toolbar
/// (search, filters, sort, grouping, reset, count). Widths follow the UI scale and the longest text, in every language.
/// </summary>
internal static class Toolbar
{
    private static float Spacing => ImGui.GetStyle().ItemSpacing.X;

    private static float Padding => ImGui.GetStyle().FramePadding.X;

    /// <summary>Width of a square icon button, as tall as the other controls.</summary>
    public static float IconWidth => ImGui.GetFrameHeight();

    public static string Prefixed(Text prefix, string value) => L.F(Text.FilterPreview, L.T(prefix), value);

    /// <summary>Width of a combo able to show the longest preview without clipping.</summary>
    public static float ComboWidth(IEnumerable<string> previews)
        => previews.Select(p => ImGui.CalcTextSize(p).X).DefaultIfEmpty(0).Max() + (Padding * 2) + ImGui.GetFrameHeight() + Spacing;

    /// <summary>Search box width: what is left once the other controls are reserved.</summary>
    public static float SearchWidth(float reserved, int otherControls)
        => MathF.Max(140 * ImGuiHelpers.GlobalScale, ImGui.GetContentRegionAvail().X - reserved - (otherControls * Spacing));

    /// <summary>One line, fixed height: progress bar, then badges aligned on the right.</summary>
    public static void Header(float fraction, string overlay, IReadOnlyList<Badge> badges)
    {
        var barWidth = ImGui.GetContentRegionAvail().X - (badges.Count * (IconWidth + Spacing));
        ImGui.ProgressBar(fraction, new Vector2(barWidth, ImGui.GetFrameHeight()), overlay);
        foreach (var badge in badges)
        {
            ImGui.SameLine();
            var start = ImGui.GetCursorPosX();
            ImGui.AlignTextToFramePadding();
            ImGui.PushFont(UiBuilder.IconFont);
            var icon = badge.Icon.ToIconString();
            ImGui.SetCursorPosX(start + ((IconWidth - ImGui.CalcTextSize(icon).X) / 2));
            ImGui.TextColored(badge.Color, icon);
            ImGui.PopFont();
            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip(badge.Tooltip);
            }

            ImGui.SameLine(start + IconWidth);
            ImGui.Dummy(Vector2.Zero);
        }
    }

    public static bool Search(string id, string hint, ref string text, float width)
    {
        ImGui.SetNextItemWidth(width);
        return ImGui.InputTextWithHint(id, hint, ref text, 128);
    }

    /// <summary>Single choice; the preview shows "prefix: value" when a prefix is given.</summary>
    public static bool Combo<T>(string id, float width, Text? prefix, ref T current, Func<T, string> label, Func<T, bool>? include = null)
        where T : struct, Enum
    {
        var changed = false;
        ImGui.SetNextItemWidth(width);
        var preview = prefix is { } p ? Prefixed(p, label(current)) : label(current);
        if (ImGui.BeginCombo(id, preview))
        {
            foreach (var value in Enum.GetValues<T>().Where(v => include?.Invoke(v) != false))
            {
                if (ImGui.Selectable(label(value), EqualityComparer<T>.Default.Equals(value, current)))
                {
                    current = value;
                    changed = true;
                }
            }

            ImGui.EndCombo();
        }

        return changed;
    }

    /// <summary>Longest preview of a single-choice combo, for <see cref="ComboWidth"/>.</summary>
    public static IEnumerable<string> Previews<T>(Text? prefix, Func<T, string> label, Func<T, bool>? include = null)
        where T : struct, Enum
        => Enum.GetValues<T>().Where(v => include?.Invoke(v) != false).Select(v => prefix is { } p ? Prefixed(p, label(v)) : label(v));

    /// <summary>Several choices; none selected means "all".</summary>
    public static bool MultiCombo<T>(string id, float width, Text prefix, HashSet<T> selected, Func<T, string> label)
        where T : struct, Enum
    {
        var changed = false;
        ImGui.SetNextItemWidth(width);
        if (ImGui.BeginCombo(id, Prefixed(prefix, MultiPreview(selected, label))))
        {
            if (ImGui.Selectable(L.T(Text.FilterAll), selected.Count == 0))
            {
                selected.Clear();
                changed = true;
            }

            ImGui.Separator();
            foreach (var value in Enum.GetValues<T>())
            {
                var on = selected.Contains(value);
                if (ImGui.Checkbox($"{label(value)}##{id}{value}", ref on))
                {
                    _ = on ? selected.Add(value) : selected.Remove(value);
                    changed = true;
                }
            }

            ImGui.EndCombo();
        }

        return changed;
    }

    public static IEnumerable<string> MultiPreviews<T>(Text prefix, Func<T, string> label)
        where T : struct, Enum
        => Enum.GetValues<T>().Select(v => Prefixed(prefix, label(v)))
            .Append(Prefixed(prefix, L.T(Text.FilterAll)))
            .Append(Prefixed(prefix, L.F(Text.SelectedCount, Enum.GetValues<T>().Length)));

    private static string MultiPreview<T>(HashSet<T> selected, Func<T, string> label)
        where T : struct, Enum
        => selected.Count switch
        {
            0 => L.T(Text.FilterAll),
            1 => label(selected.First()),
            _ => L.F(Text.SelectedCount, selected.Count),
        };

    public static string SourcesPreview(int active) => active == 0 ? L.T(Text.SourcesLabel) : L.F(Text.SourcesLabelActive, active);

    /// <summary>Spec F23: a combo holding an "Include" and an "Exclude" box per category.</summary>
    public static bool Sources(string id, float width, IReadOnlyList<string> categories, HashSet<string> include, HashSet<string> exclude)
    {
        var changed = false;
        var names = categories.Select(c => (Key: c, Name: Labels.Category(c))).ToList();
        var nameWidth = names.Select(n => ImGui.CalcTextSize(n.Name).X).DefaultIfEmpty(0).Max();
        var columnWidth = MathF.Max(ImGui.CalcTextSize(L.T(Text.Include)).X, ImGui.CalcTextSize(L.T(Text.Exclude)).X) + (Padding * 2);
        var popupWidth = nameWidth + (columnWidth * 2) + (ImGui.GetStyle().WindowPadding.X * 2) + (Spacing * 6);
        ImGui.SetNextWindowSizeConstraints(new Vector2(popupWidth, 0), new Vector2(float.MaxValue, 420 * ImGuiHelpers.GlobalScale));
        ImGui.SetNextItemWidth(width);
        if (!ImGui.BeginCombo(id, SourcesPreview(include.Count + exclude.Count)))
        {
            return false;
        }

        if (ImGui.BeginTable($"{id}table", 3, ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingFixedFit))
        {
            ImGui.TableSetupColumn(L.T(Text.ColumnSources), ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableSetupColumn(L.T(Text.Include), ImGuiTableColumnFlags.WidthFixed, columnWidth);
            ImGui.TableSetupColumn(L.T(Text.Exclude), ImGuiTableColumnFlags.WidthFixed, columnWidth);
            ImGui.TableHeadersRow();
            foreach (var (key, name) in names)
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                var included = include.Contains(key);
                var excluded = exclude.Contains(key);
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(included ? Labels.Green : excluded ? Labels.Red : Labels.White, name);
                ImGui.TableNextColumn();
                if (ImGui.Checkbox($"##inc{id}{key}", ref included))
                {
                    CategorySelection.SetIncluded(include, exclude, key, included);
                    changed = true;
                }

                ImGui.TableNextColumn();
                if (ImGui.Checkbox($"##exc{id}{key}", ref excluded))
                {
                    CategorySelection.SetExcluded(include, exclude, key, excluded);
                    changed = true;
                }
            }

            ImGui.EndTable();
        }

        ImGui.EndCombo();
        return changed;
    }

    /// <summary>Square icon button; highlighted when active, greyed when disabled.</summary>
    public static bool Icon(string id, FontAwesomeIcon icon, string tooltip, bool active = false, bool disabled = false)
    {
        ImGui.BeginDisabled(disabled);
        if (active)
        {
            ImGui.PushStyleColor(ImGuiCol.Button, ImGui.GetColorU32(ImGuiCol.ButtonActive));
        }

        var clicked = ImGuiComponents.IconButton(id, icon, new Vector2(IconWidth, IconWidth));
        if (active)
        {
            ImGui.PopStyleColor();
        }

        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
        {
            ImGui.SetTooltip(tooltip);
        }

        return clicked && !disabled;
    }

    /// <summary>Grey text aligned on the right of the line.</summary>
    public static void Count(string text)
    {
        ImGui.SameLine();
        var x = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize(text).X;
        ImGui.SetCursorPosX(MathF.Max(ImGui.GetCursorPosX(), x));
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Labels.Grey, text);
    }

    public static float CountWidth(string text) => ImGui.CalcTextSize(text).X;

    /// <summary>Message shown instead of an empty list; returns true when "reset filters" is clicked.</summary>
    public static bool EmptyState(bool filtersActive)
    {
        ImGui.Spacing();
        ImGui.TextColored(Labels.Grey, L.T(Text.NoResults));
        if (!filtersActive)
        {
            return false;
        }

        ImGui.SameLine();
        return ImGui.SmallButton(L.T(Text.ResetFilters));
    }
}
