using System.Numerics;
using FsCheck.Xunit;
using Zenith.Core.Localization;
using Zenith.Core.Notifications;

namespace Zenith.Core.Tests.Notifications;

[Trait("Feature", "F178")]
public sealed class F178CorrectionTests
{
    private static readonly Vector2 Card = new(360f, 88f);
    private static readonly Vector2 Screen = new(1920f, 1080f);

    [Fact]
    [Trait("Spec", "R-1682")]
    public void Like_the_atmas_it_is_centred()
        => Assert.Equal(new Vector2(780f, 712f), CardPlaces.At(CardPlace.Atma, Card, Screen, (Vector2.Zero, Vector2.One)));

    [Fact]
    [Trait("Spec", "R-1685")]
    public void With_the_notices_it_is_centred_on_them()
        => Assert.Equal(new Vector2(870f, 476f), CardPlaces.At(CardPlace.Notices, Card, Screen, (new Vector2(1000f, 500f), new Vector2(100f, 40f))));

    [Fact]
    [Trait("Spec", "R-1685")]
    [Trait("Category", "Adversarial")]
    public void Unknown_notices_leave_it_where_the_atmas_are()
        => Assert.Equal(CardPlaces.At(CardPlace.Atma, Card, Screen, null), CardPlaces.At(CardPlace.Notices, Card, Screen, null));

    [Property]
    [Trait("Spec", "R-1685")]
    [Trait("Category", "Adversarial")]
    public bool It_is_always_whole_on_the_screen(short x, short y, byte width, byte height)
    {
        var at = CardPlaces.At(CardPlace.Notices, Card, Screen, (new Vector2(x, y), new Vector2(width, height)));
        return at.X >= 0f && at.Y >= 0f && at.X + Card.X <= Screen.X && at.Y + Card.Y <= Screen.Y;
    }

    [Fact]
    [Trait("Spec", "R-1685")]
    [Trait("Category", "Adversarial")]
    public void A_screen_smaller_than_the_card_keeps_its_start()
        => Assert.Equal(Vector2.Zero, CardPlaces.At(CardPlace.Atma, Card, new Vector2(100f, 50f), null));

    [Fact]
    [Trait("Spec", "R-1686")]
    public void It_knows_its_item()
    {
        Assert.Equal(12u, Announcement.Unlocked("Mascottes", "Chocobo", 7, Language.French, 12).Item);
        Assert.Equal(13u, Announcement.Completed("Tenue", 7, Language.French, 13).Item);
    }

    [Fact]
    [Trait("Spec", "R-1686")]
    [Trait("Category", "Adversarial")]
    public void The_card_that_counts_the_others_has_no_item_but_its_sound()
    {
        var queue = new WaitingCards();
        for (var i = 0; i < WaitingCards.Most + 3; i++)
        {
            queue.Add(Announcement.Unlocked("Mascottes", $"n{i}", 7, Language.French, 12) with { Sound = 4 });
        }

        for (var i = 0; i < WaitingCards.Most; i++)
        {
            Assert.Equal((12u, (byte)4), queue.Next(Language.French) is { } one ? (one.Item, one.Sound) : default);
        }

        Assert.Equal((0u, 0u, (byte)4), queue.Next(Language.French) is { } last ? (last.Item, last.Icon, last.Sound) : default);
    }

    [Fact]
    [Trait("Spec", "R-1684")]
    [Trait("Category", "Adversarial")]
    public void The_sound_comes_well_before_the_end() => Assert.InRange(CardMotion.SoundDelay, 0.05, CardMotion.Seconds / 4);

    [Theory]
    [Trait("Spec", "R-1685")]
    [Trait("Category", "Adversarial")]
    [InlineData(Language.English)]
    [InlineData(Language.French)]
    [InlineData(Language.German)]
    [InlineData(Language.Japanese)]
    public void Both_places_have_their_own_name(Language language)
        => Assert.NotEqual(Loc.Get(language, Text.CardPlaceAtma), Loc.Get(language, Text.CardPlaceNotices));
}
