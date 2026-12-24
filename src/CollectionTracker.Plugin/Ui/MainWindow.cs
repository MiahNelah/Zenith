using System.Numerics;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace CollectionTracker.Ui;

/// <summary>Side bar of sections (vertical tabs) and the selected section. Display only.</summary>
internal sealed class MainWindow : Window
{
    private const string RecapId = "Recap";
    public const string WishlistId = "Wishlist";

    private readonly UiContext ui;
    private readonly OutfitView outfits;
    private readonly IReadOnlyList<CollectibleTab> tabs;
    private readonly RecapView recap;
    private readonly WishlistView wishlist;

    public MainWindow(UiContext ui, OutfitView outfits, IReadOnlyList<CollectibleTab> tabs)
        : base("Collection Tracker###CollectionTrackerMain")
    {
        this.ui = ui;
        this.outfits = outfits;
        this.tabs = tabs;
        recap = new RecapView(outfits, tabs, ui, Open);
        wishlist = new WishlistView(outfits, tabs, ui, recap.SectionTitle);
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(900, 460), MaximumSize = new Vector2(float.MaxValue) };
    }

    public RecapView Recap => recap;

    public IReadOnlyList<CollectibleTab> Tabs => tabs;

    /// <summary>Selects a section and shows the window (used by the native UI, R-274).</summary>
    public void Show(string section)
    {
        Open(section);
        IsOpen = true;
    }

    /// <summary>R-242: obtained items leave the wishlist as soon as ownership shows them (also run by the native UI).</summary>
    public void PruneWishlist()
    {
        ui.MigrateWishlist(outfits.View, outfits.Known); // R-304
        ui.PruneWishlist((section, id) => section switch
        {
            Sections.Outfit => outfits.IsObtained(id),
            Sections.OutfitPiece => outfits.Known && PieceWishes.IsObtained(outfits.View, id), // R-303
            _ => tabs.FirstOrDefault(t => t.Section == section)?.IsObtained(id) == true,
        });
    }

    public override void Draw()
    {
        PruneWishlist();

        var sideWidth = 200 * ImGuiHelpers.GlobalScale;
        if (ImGui.BeginChild("##sidebar", new Vector2(sideWidth, 0), true))
        {
            DrawSidebar();
        }

        ImGui.EndChild();
        ImGui.SameLine();
        if (ImGui.BeginChild("##content", Vector2.Zero, false))
        {
            DrawSelected();
        }

        ImGui.EndChild();
    }

    private void Open(string id)
    {
        if (ui.Config.SelectedView != id)
        {
            ui.Config.SelectedView = id;
            ui.Save();
        }
    }

    private void DrawSidebar()
    {
        Entry(RecapId, RecapView.Title);
        var wished = wishlist.Count;
        Entry(WishlistId, wished == 0 ? WishlistView.Title : $"{WishlistView.Title} ({wished})");
        ImGui.Separator();
        Entry(Sections.Outfit, OutfitView.Title);
        foreach (var tab in tabs)
        {
            Entry(tab.Section, tab.Title);
        }

        // F24: general settings, reachable from every section.
        ImGui.Separator();
        if (ImGui.Button($"{L.T(Text.Options)}##sidebarOptions", new Vector2(-1, 0)))
        {
            ImGui.OpenPopup("##generalOptions");
        }

        if (ImGui.BeginPopup("##generalOptions"))
        {
            if (OptionsUi.Draw(ui.Config))
            {
                ui.Save();
            }

            ImGui.EndPopup();
        }
    }

    private void Entry(string id, string title)
    {
        if (ImGui.Selectable($"{title}###nav{id}", ui.Config.SelectedView == id))
        {
            Open(id);
        }
    }

    private void DrawSelected()
    {
        switch (ui.Config.SelectedView)
        {
            case WishlistId:
                wishlist.Draw();
                return;
            case Sections.Outfit:
                outfits.Draw();
                return;
        }

        var tab = tabs.FirstOrDefault(t => t.Section == ui.Config.SelectedView);
        if (tab is not null)
        {
            tab.Draw();
        }
        else
        {
            recap.Draw(); // default, also for unknown saved values
        }
    }
}
