using System.Numerics;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Textures;
using Dalamud.Plugin.Services;

namespace CollectionTracker.Ui;

/// <summary>ImGui helpers shared by every tab.</summary>
internal static class Widgets
{
    private const float PreviewMin = 128;
    private const float PreviewMax = 384;

    /// <summary>Section heading: coloured title over a separator.</summary>
    public static void Heading(string text)
    {
        ImGui.Spacing();
        ImGui.TextColored(Labels.Yellow, text);
        ImGui.Separator();
    }

    /// <summary>Small icon inside a line of text, explained by its tooltip.</summary>
    public static void InlineIcon(FontAwesomeIcon icon, Vector4 color, string tooltip)
    {
        ImGui.PushFont(UiBuilder.IconFont);
        ImGui.TextColored(color, icon.ToIconString());
        ImGui.PopFont();
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip(tooltip);
        }
    }

    /// <summary>Spec F22: star toggling an item in the wishlist.</summary>
    public static void WishStar(UiContext ui, string section, uint id, bool obtained)
    {
        var wished = ui.IsWished(section, id);
        if (obtained && !wished)
        {
            return; // R-243
        }

        if (Star($"wish{section}{id}", wished))
        {
            ui.ToggleWish(section, id, obtained);
        }
    }

    /// <summary>The wish star button alone; returns true when clicked.</summary>
    public static bool Star(string id, bool wished)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, wished ? Labels.Yellow : Labels.Faint);
        ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Zero);
        var clicked = ImGuiComponents.IconButton(id, FontAwesomeIcon.Star);
        ImGui.PopStyleColor(2);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip(L.T(wished ? Text.RemoveFromWishlist : Text.AddToWishlist));
        }

        return clicked;
    }

    public static void Icon(ITextureProvider textures, uint icon, float size)
    {
        if (icon != 0)
        {
            var wrap = textures.GetFromGameIcon(new GameIconLookup(icon)).GetWrapOrEmpty();
            ImGui.Image(wrap.Handle, new Vector2(size));
            if (ImGui.IsItemHovered())
            {
                // Enlarged preview: native size, at least PreviewMin and at most PreviewMax on the longest side.
                var native = new Vector2(wrap.Width, wrap.Height);
                var longest = MathF.Max(1, MathF.Max(native.X, native.Y));
                var scale = Math.Clamp(longest, PreviewMin, PreviewMax) / longest;
                ImGui.BeginTooltip();
                ImGui.Image(wrap.Handle, native * scale);
                ImGui.EndTooltip();
            }
        }
        else
        {
            ImGui.Dummy(new Vector2(size));
        }
    }
}
