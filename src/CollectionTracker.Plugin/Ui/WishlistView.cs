using System.Numerics;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using Dalamud.Bindings.ImGui;

namespace CollectionTracker.Ui;

/// <summary>Spec F22: items chosen by the player, grouped by section. Display only.</summary>
internal sealed class WishlistView(OutfitView outfits, IReadOnlyList<CollectibleTab> tabs, UiContext ui, Func<string, string> sectionTitle)
{
    private int parsedVersion = -1;
    private HashSet<string>? parsedList;
    private Dictionary<string, HashSet<uint>> bySection = [];

    public static string Title => L.T(Text.TabWishlist);

    public int Count => ui.CurrentWishlist?.Count(k => Wishlist.Parse(k) is not null) ?? 0;

    public void Draw()
    {
        if (ui.CurrentWishlist is null)
        {
            ImGui.TextColored(Labels.Grey, L.T(Text.WishlistNoCharacter)); // R-240
            return;
        }

        ImGui.TextColored(Labels.Grey, L.T(Text.WishlistHelp));
        ImGui.Separator();

        Parse();
        var shown = 0;
        if (ImGui.BeginChild("##wishlistBody", Vector2.Zero, false))
        {
            if (bySection.TryGetValue(Sections.OutfitPiece, out var pieces))
            {
                shown += Section(Sections.Outfit, () => outfits.DrawWishedPieces(pieces)); // R-305
            }

            foreach (var tab in tabs)
            {
                if (bySection.TryGetValue(tab.Section, out var ids))
                {
                    shown += Section(tab.Section, () => tab.DrawWished(ids));
                }
            }

            if (shown == 0)
            {
                ImGui.TextColored(Labels.Grey, L.T(Text.WishlistEmpty));
            }
        }

        ImGui.EndChild();
    }

    /// <summary>R-212: a header per section; the section is skipped when nothing in it is shown.</summary>
    private int Section(string section, Func<int> draw)
    {
        Widgets.Heading(sectionTitle(section));
        var count = draw();
        if (count == 0)
        {
            ImGui.TextColored(Labels.Grey, "—");
        }

        ImGui.Spacing();
        return count;
    }

    private void Parse()
    {
        var list = ui.CurrentWishlist ?? [];
        if (parsedVersion == ui.WishlistVersion && ReferenceEquals(list, parsedList))
        {
            return;
        }

        parsedList = list;
        bySection = list
            .Select(Wishlist.Parse)
            .OfType<(string Section, uint Id)>()
            .GroupBy(e => e.Section, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(e => e.Id).ToHashSet(), StringComparer.Ordinal);
        parsedVersion = ui.WishlistVersion;
    }
}
