using System.Globalization;
using System.Text.RegularExpressions;

namespace Zenith.Core.Collectibles;

/// <summary>R-1873: the loading screen of a zone, as a picture of the cards. These know icons by their numbers: a screen has one too, above all of them.</summary>
public static partial class ZonePicture
{
    /// <summary>The part of the screen that a card shows, in the pixels of the small file: without its black edges.</summary>
    public const float Left = 0f;
    public const float Top = 150f;
    public const float Width = 1920f;
    public const float Height = Width / SideContents.PictureRatio;

    private const uint First = 100_000_000;
    private const uint Bare = First + 100; // the first screen has no number: Gridania

    /// <param name="file">LoadingImage, "-nowloading_base28".</param>
    /// <returns>0 for a name of another form.</returns>
    public static uint Of(string? file)
        => file is not null && FilePattern().Match(file) is { Success: true } match ? match.Groups[1].Length == 0 ? Bare : First + uint.Parse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture) : 0;

    /// <summary>Null for an icon.</summary>
    public static string? PathOf(uint picture)
        => picture < First ? null : picture == Bare ? "ui/loadingimage/-nowloading_base.tex" : string.Create(CultureInfo.InvariantCulture, $"ui/loadingimage/-nowloading_base{picture - First:00}.tex");

    [GeneratedRegex(@"^-nowloading_base(\d{2}|)$", RegexOptions.CultureInvariant)]
    private static partial Regex FilePattern();
}
