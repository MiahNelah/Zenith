using System.Globalization;
using System.Numerics;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Overview;

/// <summary>Spec F233: texts that can be read in every theme of the game.</summary>
public sealed class F233Tests
{
    private static readonly Vector4 LightWindow = Contrasts.LightWindow(Hex("4C342F"));

    private static Vector4 Hex(string rgb)
    {
        float Part(int at) => int.Parse(rgb.AsSpan(at, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255f;
        return new Vector4(Part(0), Part(2), Part(4), 1f);
    }

    /// <summary>The main text of the eight themes, from the UIColor sheet (row 1).</summary>
    [Theory]
    [Trait("Spec", "R-2220")]
    [InlineData("FFFFFF", false)]
    [InlineData("4C342F", true)]
    [InlineData("000000", true)]
    [InlineData("4C284C", true)]
    public void The_text_of_the_game_tells_a_light_theme(string text, bool light) => Assert.Equal(light, Contrasts.IsLightTheme(Hex(text)));

    /// <summary>The main text of the light themes, then the middle of their windows, then a text: the game's colours and the yellow of the filter.</summary>
    [Theory]
    [Trait("Spec", "R-2222")]
    [InlineData("4C342F", "FFECD9", "4C342F 674F45 FFDB38 FFFFFF")]
    [InlineData("000000", "B5B6BD", "000000 474747 FFDB38 FFFFFF")]
    [InlineData("4C284C", "FFB2E7", "4C284C 664466 FFDB38 FFFFFF")]
    public void A_text_is_readable_on_a_light_window(string main, string window, string texts)
        => Assert.All(texts.Split(' '), t => Assert.True(Contrasts.Between(Contrasts.Darken(Hex(t), Contrasts.LightWindow(Hex(main))), Hex(window)) >= Contrasts.Readable - 0.1f, t));

    /// <summary>Seen on the window, and told from the text and from each other: the strongest part of the colour stands out.</summary>
    [Theory]
    [Trait("Spec", "R-2223")]
    [InlineData("4C342F")]
    [InlineData("000000")]
    [InlineData("4C284C")]
    public void The_states_keep_a_vivid_hue(string main)
    {
        var window = Contrasts.LightWindow(Hex(main));
        Assert.All((Vector4[])[Contrasts.Green, Contrasts.Orange, Contrasts.Red], c =>
        {
            var shown = Contrasts.Darken(c, window, Contrasts.Vivid);
            Assert.True(Contrasts.Between(shown, window) >= Contrasts.Vivid);
            Assert.True(MathF.Max(shown.X, shown.Y) - MathF.Min(shown.X, MathF.Min(shown.Y, shown.Z)) > 0.35f);
        });
    }

    /// <summary>Lighter than its window, never white, and its texts can be read.</summary>
    [Theory]
    [Trait("Spec", "R-2240")]
    [InlineData("4C342F", "674F45")]
    [InlineData("000000", "474747")]
    [InlineData("4C284C", "664466")]
    public void A_card_is_a_lighter_window(string main, string second)
    {
        var (window, paper) = (Contrasts.LightWindow(Hex(main)), Contrasts.Paper(Hex(main)));
        Assert.True(Contrasts.Luminance(paper) > Contrasts.Luminance(window));
        Assert.True(MathF.Min(paper.X, MathF.Min(paper.Y, paper.Z)) < 0.93f);
        Assert.True(Contrasts.Between(Hex(second), paper) >= Contrasts.Readable);
    }

    [Fact]
    [Trait("Spec", "R-2222")]
    public void A_readable_colour_does_not_change()
    {
        var color = Hex("4C342F") with { W = 0.5f };
        Assert.Equal(color, Contrasts.Darken(color, LightWindow));
    }

    [Fact]
    [Trait("Spec", "R-2222")]
    [Trait("Category", "Adversarial")]
    public void An_unreachable_contrast_stops_near_black()
        => Assert.True(Contrasts.Luminance(Contrasts.Darken(new Vector4(0.4f, 0.4f, 0.4f, 1f), new Vector4(0.2f, 0.2f, 0.2f, 1f))) <= 0.001f);

    [Fact]
    [Trait("Spec", "R-2222")]
    public void The_contrast_goes_from_1_to_21()
    {
        Assert.Equal(1f, Contrasts.Between(Vector4.One, Vector4.One), 3);
        Assert.Equal(21f, Contrasts.Between(Vector4.One, new Vector4(0f, 0f, 0f, 1f)), 2);
    }
}
