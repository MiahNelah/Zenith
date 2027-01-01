using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

/// <summary>Spec F260: the second part of the sightseeing log of A Realm Reborn.</summary>
[Trait("Feature", "F260")]
public sealed class F260Tests
{
    private const uint Later = 21;
    private const uint Elsewhere = 81;
    private const string Person = "Millith Ironheart";

    private static VistaRow Row(uint id) => new(id, $"vue {id}", 900 + id, "Limsa", "Noscea", "Prier", 0, 0, id < Elsewhere ? 0 : 1);

    private static readonly VistaCatalog Log = Vistas.Build(Enumerable.Range(1, 90).Select(i => Row((uint)i)), Language.French);

    private static Func<uint, bool> Seen(int first, params uint[] others) => id => id <= first || others.Contains(id);

    [Fact]
    [Trait("Spec", "R-2490")]
    public void Only_the_last_sixty_of_a_realm_reborn_wait()
    {
        Assert.Equal(Enumerable.Range(1, 20).Select(i => (uint)i), Log.First);
        Assert.Equal(Enumerable.Range(21, 60).Select(i => (uint)i), Log.Second.Order());
        Assert.Null(Log.GateOf(20, 1, Seen(0)));
        Assert.Null(Log.GateOf(Elsewhere, 1, Seen(0)));
    }

    [Theory]
    [Trait("Spec", "R-2490")]
    [InlineData(0, 0, false, false)]
    [InlineData(1, 12, false, false)]
    [InlineData(1, 20, false, true)] // she was not asked yet
    [InlineData(2, 20, true, false)]
    public void The_game_says_what_is_open(int part, int seen, bool open, bool ready)
    {
        var gate = Log.GateOf(Later, part, Seen(seen))!;
        Assert.Equal((open, !open, ready, seen, 20), (gate.Open, gate.Locked, gate.Ready, gate.Done, gate.Total));
    }

    [Fact]
    [Trait("Spec", "R-2490")]
    [Trait("Category", "Adversarial")]
    public void Nothing_is_locked_without_proof()
    {
        Assert.Equal(new VistaGate(null, 0, 20), Log.GateOf(Later, 1, null)); // no character
        Assert.False(Log.GateOf(Later, null, Seen(12))!.Locked); // not read
        Assert.True(Log.GateOf(Later, 1, Seen(12, 40))!.Open); // one of them is seen: it was open
    }

    [Fact]
    [Trait("Spec", "R-2491")]
    public void It_says_what_is_left()
    {
        string Told(int? part, Func<uint, bool>? seen) => Log.GateOf(Later, part, seen)!.Told(Person, Language.French);
        Assert.Equal("les 20 premiers points de vue d'A Realm Reborn, 12 / 20", Told(1, Seen(12)));
        Assert.Equal("une discussion avec Millith Ironheart", Told(1, Seen(20)));
        Assert.Equal("les 20 premiers points de vue d'A Realm Reborn, 20 / 20", Told(2, Seen(20)));
        Assert.Equal("les 20 premiers points de vue d'A Realm Reborn", Told(null, null));
    }

    [Fact]
    [Trait("Spec", "R-2492")]
    public void A_locked_vista_is_never_the_one_to_see_now()
    {
        var zone = Log.Zones[0] with { Vistas = [Row(Later), Row(1)] };
        var card = VistaCards.Card(zone, _ => false, _ => false, _ => true, Language.French, id => id == Later ? "le début" : null);
        Assert.Equal(1, card.Open);
        Assert.Equal([1u, Later], card.Spots.Select(s => s.Id));
        Assert.Contains("Condition : le début", card.Spots[1].Hint, StringComparison.Ordinal);
        Assert.DoesNotContain("Condition", card.Spots[0].Hint, StringComparison.Ordinal);
    }
}
