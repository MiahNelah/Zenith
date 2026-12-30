using System.Numerics;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Zenith.Core.Localization;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;

namespace Zenith.Ui.Native;

/// <summary>
/// R-1445: J, E, D and F in the title bar of a side window, before the way back. Ordinary buttons, as that one:
/// the tabs of the game do not answer to a click there.
/// </summary>
internal sealed class LanguageBar
{
    private const float Letter = 42f;
    private const float Height = 28f;
    private const float Loading = 120f;
    private const float Beside = 33f + 28f + 12f; // the cross and the way back

    private readonly List<(Language Language, TextButtonNode Button)> buttons = [];
    private readonly SheetLanguage<NativeSources> language;
    private readonly TextNode loading; // R-1531
    private (Language Chosen, bool Enabled, bool Free)? told;

    private LanguageBar(SheetLanguage<NativeSources> language)
    {
        this.language = language;
        loading = new TextNode { Size = new Vector2(Loading, Height), AlignmentType = AlignmentType.Right, TextColor = Inks.Grey, String = L.T(Text.LanguageLoading), IsVisible = false };
    }

    /// <param name="frame">The node of the window's border.</param>
    /// <param name="width">That of the window.</param>
    public static LanguageBar In(NativeAddon addon, NodeBase? frame, float width, SheetLanguage<NativeSources> language)
    {
        var made = new LanguageBar(language);
        foreach (var (choice, letter, name) in SheetLanguages.Buttons)
        {
            var button = new TextButtonNode { Size = new Vector2(Letter, Height), String = letter, TextTooltip = name, OnClick = () => language.Choose(choice) };
            Attach(button);
            made.buttons.Add((choice, button));
        }

        Attach(made.loading);
        made.Place(width);
        made.Refresh();
        return made;

        void Attach(NodeBase node)
        {
            if (frame is WindowNode window)
            {
                node.AttachNode(window.HeaderContainerNode);
            }
            else
            {
                node.AttachNode(addon);
            }
        }
    }

    /// <summary>R-1335.</summary>
    public void Place(float width)
    {
        loading.Position = new Vector2(width - Beside - (Letter * buttons.Count) - Loading - 8f, 5f);
        foreach (var (rank, (_, button)) in buttons.Index())
        {
            button.Position = new Vector2(width - Beside - (Letter * (buttons.Count - rank)), 5f);
        }
    }

    /// <summary>The chosen one is yellow; none without the setting, none answers while a language is read (R-1531).</summary>
    public void Refresh()
    {
        if (told == (language.Chosen, language.Enabled, language.CanChoose))
        {
            return;
        }

        told = (language.Chosen, language.Enabled, language.CanChoose);
        loading.IsVisible = language.Enabled && !language.CanChoose;
        foreach (var (choice, button) in buttons)
        {
            button.IsVisible = language.Enabled; // R-1492
            button.IsEnabled = language.CanChoose;
            button.TextColor = choice == language.Chosen ? Labels.Yellow : Labels.White; // on a button, dark in every theme
        }
    }
}
