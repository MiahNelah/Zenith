using System.Numerics;
using KamiToolKit.UI;
using Zenith.Core.Outfits;
using Zenith.Core.Overview;

namespace Zenith.Ui.Native;

/// <summary>
/// Spec F233: the colours of the texts written on the window itself, whose background follows the theme of the game:
/// those of <see cref="Labels"/> on a dark one, the game's own on a light one. Pictures, bars and buttons are dark in
/// every theme: the texts on them keep <see cref="Labels"/>.
/// </summary>
internal static class Inks
{
    public static bool Light => Contrasts.IsLightTheme(Main);

    /// <summary>The main text of the game, in its theme.</summary>
    private static Vector4 Main => ColorHelper.GetColor(1);

    public static Vector4 White => Of(1, Labels.White);

    public static Vector4 Grey => Of(2, Labels.Grey);

    public static Vector4 Faint => Light ? ColorHelper.GetColor(4) : Labels.Faint; // an unticked star, not a text

    public static Vector4 Green => State(Contrasts.Green, Labels.Green);

    public static Vector4 Yellow => State(Contrasts.Orange, Labels.Yellow);

    public static Vector4 Red => State(Contrasts.Red, Labels.Red);

    public static Vector4 OfState(RowStatus state) => state switch { RowStatus.Owned => Green, RowStatus.Available => Yellow, RowStatus.Missing => Red, _ => Grey };

    public static Vector4 ColorOf(CompletionState state) => state switch
    {
        CompletionState.Complete => Green,
        CompletionState.InProgress => Yellow,
        CompletionState.NotStarted => Red,
        _ => Grey,
    };

    /// <summary>R-2240: the ground of a card on a light window, and the outline of its texts.</summary>
    public static Vector4 Paper => Contrasts.Paper(Main);

    /// <summary>R-2241: a colour made for a dark ground, dark enough on a light one to be seen.</summary>
    public static Vector4 Vivid(Vector4 color) => State(color, color);

    /// <summary>R-2222: a colour chosen by the user.</summary>
    public static Vector4 Chosen(Vector4 color) => Light ? Contrasts.Darken(color, Contrasts.LightWindow(Main)) : color;

    /// <summary>R-2223.</summary>
    private static Vector4 State(Vector4 light, Vector4 usual) => Light ? Contrasts.Darken(light, Contrasts.LightWindow(Main), Contrasts.Vivid) : usual;

    /// <param name="row">In the UIColor sheet, which has a column per theme.</param>
    private static Vector4 Of(uint row, Vector4 usual) => Light ? Contrasts.Darken(ColorHelper.GetColor(row), Contrasts.LightWindow(Main)) : usual;
}
