using System.Numerics;
using Zenith.Core.Localization;
using Zenith.Core.Notifications;
using FsCheck.Xunit;

namespace Zenith.Core.Tests.Notifications;

[Trait("Feature", "F178")]
public sealed class F178Tests
{
    private static readonly CardTrack[] Tracks = [CardMotion.Panel, CardMotion.Halo, CardMotion.Flash, CardMotion.Glow, CardMotion.Content];

    private static Announcement Of(int n) => new($"m{n}", $"t{n}", $"n{n}", (uint)n);

    private static List<Announcement> All(WaitingCards queue)
    {
        var shown = new List<Announcement>();
        while (queue.Next(Language.French) is { } next)
        {
            shown.Add(next);
        }

        return shown;
    }

    [Fact]
    [Trait("Spec", "R-1682")]
    public void The_panel_follows_the_file_of_the_game()
    {
        Assert.Equal(new CardFrame(new Vector2(52f, 13f), new Vector2(1.4f, 1.4f), 1f, Vector3.One, Vector3.Zero), CardMotion.Panel.At(160f));
        Assert.Equal(new Vector2(52f, 21.5f), CardMotion.Panel.At(217f).Position);
        Assert.Equal(0.5f, CardMotion.Panel.At(217f).Alpha, 3);
    }

    [Fact]
    [Trait("Spec", "R-1682")]
    [Trait("Category", "Adversarial")]
    public void Nothing_is_seen_at_the_ends()
        => Assert.All(Tracks, t => Assert.Equal((0f, 0f), (t.At(CardMotion.FrameAt(0)).Alpha, t.At(CardMotion.FrameAt(CardMotion.Seconds)).Alpha)));

    [Fact]
    [Trait("Spec", "R-1682")]
    [Trait("Category", "Adversarial")]
    public void Time_never_leaves_the_animation()
    {
        Assert.Equal(CardMotion.FrameAt(0), CardMotion.FrameAt(-5));
        Assert.Equal(CardMotion.FrameAt(CardMotion.Seconds), CardMotion.FrameAt(1e9));
    }

    [Property]
    [Trait("Spec", "I-1680")]
    [Trait("Category", "Adversarial")]
    public bool Every_moment_has_sound_values(ushort at)
        => Tracks.Select(t => t.At(CardMotion.FrameAt(at / 1000.0))).All(f => f.Alpha is >= 0f and <= 1f && f.Scale.X > 0f && f.Scale.Y > 0f && f.Multiply.X is >= 0f and <= 1f && f.Add.X is >= 0f and <= 1f && float.IsFinite(f.Position.Y));

    [Fact]
    [Trait("Spec", "R-1681")]
    public void Texts_of_the_card()
    {
        Assert.Equal(new Announcement("Nouveau — Mascottes : Chocobo bébé", "Nouveau : Mascottes", "Chocobo bébé", 7), Announcement.Unlocked("Mascottes", "Chocobo bébé", 7, Language.French));
        Assert.Equal(new Announcement("Ensemble complété : Tenue", "Ensemble complété", "Tenue", 8), Announcement.Completed("Tenue", 8, Language.French));
    }

    [Fact]
    [Trait("Spec", "R-1683")]
    public void Cards_come_in_their_order()
    {
        var queue = new WaitingCards();
        Enumerable.Range(1, 3).ToList().ForEach(n => queue.Add(Of(n)));
        Assert.Equal([Of(1), Of(2), Of(3)], All(queue));
        Assert.Null(queue.Next(Language.French));
    }

    [Fact]
    [Trait("Spec", "R-1683")]
    [Trait("Category", "Adversarial")]
    public void Many_at_once_end_with_their_number()
    {
        var queue = new WaitingCards();
        Enumerable.Range(1, 40).ToList().ForEach(n => queue.Add(Of(n)));
        var shown = All(queue);
        Assert.Equal(WaitingCards.Most + 1, shown.Count);
        Assert.Equal(("et 35 de plus", 0u), (shown[^1].Name, shown[^1].Icon));
        queue.Add(Of(1));
        Assert.Equal([Of(1)], All(queue)); // it starts again
    }

    [Fact]
    [Trait("Spec", "R-1683")]
    [Trait("Category", "Adversarial")]
    public void A_single_one_more_is_shown_itself()
    {
        var queue = new WaitingCards();
        Enumerable.Range(1, WaitingCards.Most + 1).ToList().ForEach(n => queue.Add(Of(n)));
        Assert.Equal(Of(WaitingCards.Most + 1), All(queue)[^1]);
    }

    [Property]
    [Trait("Spec", "I-1681")]
    [Trait("Category", "Adversarial")]
    public bool None_is_forgotten(byte count)
    {
        var queue = new WaitingCards();
        Enumerable.Range(1, count).ToList().ForEach(n => queue.Add(Of(n)));
        var shown = All(queue);
        return count <= WaitingCards.Most + 1 ? shown.Count == count : shown[^1].Name == $"et {count - WaitingCards.Most} de plus";
    }
}
