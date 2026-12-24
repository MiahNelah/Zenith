using System.Numerics;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F128")]
[Trait("Category", "Adversarial")]
public sealed class F128Tests
{
    private static readonly Vector2 Screen = new(2560, 1440);

    [Fact]
    [Trait("Spec", "R-1310")]
    public void Baits_have_neither_places_nor_salvage()
        => Assert.Equal([InfoPage.Sources, InfoPage.Uses], InfoPages.Of(InfoKind.Item, 33, spots: true));

    [Theory]
    [Trait("Spec", "R-1301")]
    [InlineData("Dungeon", "Le Palais du Vol à l'étalage", "Palais du vol à l’étalage", OriginKind.Duty, true)]
    [InlineData("Dungeon", "Sastasha", "Haukke", OriginKind.Duty, false)]
    [InlineData("dungeon", "Sastasha", "Sastasha", OriginKind.Quest, false)]
    [InlineData("Purchase", "X : 5 gils", "autre", OriginKind.Shop, true)]
    [InlineData("Purchase", "X : 5 gils", "autre", OriginKind.Quest, false)]
    [InlineData("Quest", "Une quête", "", OriginKind.Quest, false)]
    [InlineData("Event", "Fête", "Fête", OriginKind.Shop, false)]
    [InlineData("Premium", "", "Boutique", OriginKind.Store, true)]
    [InlineData("???", "a", "a", OriginKind.Duty, false)]
    public void Only_what_is_already_told_is_left_out(string category, string label, string way, OriginKind kind, bool repeats)
        => Assert.Equal(repeats, SheetSources.Repeats(new SetSource(category, label), [new Origin(kind, way)]));

    [Fact]
    [Trait("Spec", "R-1301")]
    public void A_price_without_seller_does_not_replace_a_source()
        => Assert.False(SheetSources.Repeats(new SetSource("Purchase", "Rowena"), [new Origin(OriginKind.Exchange, "5") { SellerUnknown = true }]));

    [Property]
    [Trait("Spec", "R-1301")]
    public bool Without_any_way_every_source_stays(string? category, string? label) => !SheetSources.Repeats(new SetSource(category ?? "", label ?? ""), []);

    [Fact]
    [Trait("Spec", "R-1312")]
    public void The_preview_is_beyond_the_details()
        => Assert.Equal(new Vector2(1640, 100), WindowDock.Beyond(new Vector2(100, 100), new Vector2(1000, 660), new Vector2(1100, 60), new Vector2(540, 700), new Vector2(248, 374), Screen));

    [Fact]
    [Trait("Spec", "R-1312")]
    public void The_preview_goes_to_the_other_side_without_room()
        => Assert.Equal(new Vector2(752, 100), WindowDock.Beyond(new Vector2(1000, 100), new Vector2(1000, 660), new Vector2(2000, 100), new Vector2(540, 700), new Vector2(248, 374), Screen));

    [Property]
    [Trait("Spec", "R-1312")]
    public bool The_preview_stays_on_the_screen(short x, short y, bool left)
    {
        var (main, own) = (new Vector2(x % 2000, y % 1400), new Vector2(248, 374));
        var at = WindowDock.Beyond(main, new Vector2(1000, 660), main + new Vector2(left ? -540 : 1000, 0), new Vector2(540, 700), own, Screen);
        return at.X >= 0 && at.Y >= 0 && at.X + own.X <= Screen.X && at.Y + own.Y <= Screen.Y;
    }
}
