using System.Numerics;
using CollectionTracker.Core.Localization;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;

namespace CollectionTracker.Ui.Native;

/// <summary>F154: what the windows of the sheets show in a language.</summary>
/// <param name="Texts">Null for the client's language.</param>
internal sealed record LanguageSheets(NativeSources Sources, L.Texts? Texts);

/// <summary>
/// R-1445: J, E, D and F in the title bar of a side window, before the way back. Ordinary buttons, as that one:
/// the tabs of the game do not answer to a click there.
/// </summary>
internal sealed class LanguageBar
{
    private const float Letter = 42f;
    private const float Height = 28f;
    private const float Beside = 33f + 28f + 12f; // the cross and the way back

    private readonly List<(Language Language, TextButtonNode Button)> buttons = [];
    private readonly SheetLanguage<LanguageSheets> language;
    private Language? told;

    private LanguageBar(SheetLanguage<LanguageSheets> language) => this.language = language;

    /// <param name="frame">The node of the window's border.</param>
    /// <param name="width">That of the window.</param>
    public static LanguageBar In(NativeAddon addon, NodeBase? frame, float width, SheetLanguage<LanguageSheets> language)
    {
        var made = new LanguageBar(language);
        foreach (var (choice, letter, name) in SheetLanguages.Buttons)
        {
            var button = new TextButtonNode { Size = new Vector2(Letter, Height), String = letter, TextTooltip = name, OnClick = () => language.Choose(choice) };
            if (frame is WindowNode window)
            {
                button.AttachNode(window.HeaderContainerNode);
            }
            else
            {
                button.AttachNode(addon);
            }

            made.buttons.Add((choice, button));
        }

        made.Place(width);
        made.Refresh();
        return made;
    }

    /// <summary>R-1335.</summary>
    public void Place(float width)
    {
        foreach (var (rank, (_, button)) in buttons.Index())
        {
            button.Position = new Vector2(width - Beside - (Letter * (buttons.Count - rank)), 5f);
        }
    }

    /// <summary>The chosen one is yellow.</summary>
    public void Refresh()
    {
        if (told == language.Chosen)
        {
            return;
        }

        told = language.Chosen;
        foreach (var (choice, button) in buttons)
        {
            button.TextColor = choice == told ? Labels.Yellow : Labels.White;
        }
    }
}
