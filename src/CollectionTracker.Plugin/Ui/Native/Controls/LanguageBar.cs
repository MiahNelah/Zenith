using System.Numerics;
using CollectionTracker.Core.Localization;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;

namespace CollectionTracker.Ui.Native;

/// <summary>F154: what the windows of the sheets show in a language.</summary>
/// <param name="Texts">Null for the client's language.</param>
internal sealed record LanguageSheets(NativeSources Sources, L.Texts? Texts);

/// <summary>R-1445: J, E, D and F in the title bar of a side window, before the way back.</summary>
internal sealed class LanguageBar
{
    private const float Letter = 34f;
    private const float Height = 26f;
    private const float Beside = 33f + 28f + 12f; // the cross and the way back

    private readonly TabBarNode bar;
    private readonly SheetLanguage<LanguageSheets> language;
    private Language? told;
    private bool telling; // the bar follows the choice, it does not make it

    private LanguageBar(TabBarNode bar, SheetLanguage<LanguageSheets> language) => (this.bar, this.language) = (bar, language);

    /// <param name="frame">The node of the window's border.</param>
    /// <param name="width">That of the window.</param>
    public static LanguageBar In(NativeAddon addon, NodeBase? frame, float width, SheetLanguage<LanguageSheets> language)
    {
        var node = new TabBarNode { Position = At(width), Size = new Vector2(Letter * SheetLanguages.Buttons.Count, Height) };
        if (frame is WindowNode window)
        {
            node.AttachNode(window.HeaderContainerNode);
        }
        else
        {
            node.AttachNode(addon);
        }

        var made = new LanguageBar(node, language);
        foreach (var (choice, letter, name) in SheetLanguages.Buttons)
        {
            node.AddTab(letter, () => made.Choose(choice), name);
        }

        made.Refresh();
        return made;
    }

    private static Vector2 At(float width) => new(width - Beside - (Letter * SheetLanguages.Buttons.Count), 6f);

    private void Choose(Language choice)
    {
        if (!telling)
        {
            language.Choose(choice);
        }
    }

    /// <summary>R-1335.</summary>
    public void Place(float width) => bar.Position = At(width);

    public void Refresh()
    {
        if (told == language.Chosen)
        {
            return;
        }

        told = language.Chosen;
        telling = true;
        try
        {
            bar.SelectTab(SheetLanguages.Buttons.First(b => b.Language == language.Chosen).Letter);
        }
        finally
        {
            telling = false;
        }
    }
}
