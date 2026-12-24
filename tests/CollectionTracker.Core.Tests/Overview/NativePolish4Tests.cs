using System.Numerics;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F33")]
public sealed class NativePolish4Tests
{
    private static readonly Vector2 Screen = new(1920, 1080);

    [Fact]
    [Trait("Spec", "R-335")]
    public void Docks_on_the_right_when_there_is_room()
        => Assert.Equal(new Vector2(1100, 100), WindowDock.Place(new Vector2(100, 100), new Vector2(1000, 660), new Vector2(540, 700), Screen));

    [Fact]
    [Trait("Spec", "R-335")]
    public void Docks_on_the_left_otherwise()
        => Assert.Equal(new Vector2(260, 100), WindowDock.Place(new Vector2(800, 100), new Vector2(1000, 660), new Vector2(540, 700), Screen));

    [Fact]
    [Trait("Spec", "R-330")]
    public void The_selected_set_is_flagged()
    {
        var view = OutfitData.View(OutfitData.Set(1, "A", false, OutfitData.Piece(10, PieceState.Missing)), OutfitData.Set(2, "B", false, OutfitData.Piece(20, PieceState.Missing)));
        var rows = OutfitData.Rows(view, Gender.Female, new SetRowOptions(Selected: 2));
        Assert.Equal([false, true], rows.Select(r => r.Selected));
    }

    [Fact]
    [Trait("Spec", "R-337")]
    public void Equip_comes_first()
        => Assert.Equal([ItemAction.Equip, ItemAction.CopyName], ItemMenus.Entries(5, new ItemFacts(false, false), canOpen: false, canEquip: true));

    [Property]
    [Trait("Spec", "R-335")]
    public bool Docked_window_stays_on_screen(short x, short y, ushort w)
    {
        var own = new Vector2(540, 700);
        var p = WindowDock.Place(new Vector2(x, y), new Vector2(200 + (w % 1200), 660), own, Screen);
        return p.X >= 0 && p.Y >= 0 && p.X + own.X <= Screen.X && p.Y + own.Y <= Screen.Y;
    }
}

[Trait("Feature", "F33")]
[Trait("Category", "Adversarial")]
public sealed class NativePolish4AdversarialTests
{
    private static readonly Vector2 Screen = new(1920, 1080);

    [Fact]
    [Trait("Spec", "R-335")]
    public void No_room_on_either_side_sticks_to_the_right_edge()
        => Assert.Equal(new Vector2(1380, 0), WindowDock.Place(new Vector2(200, 0), new Vector2(1600, 660), new Vector2(540, 700), Screen));

    [Fact]
    [Trait("Spec", "R-335")]
    public void Window_partly_off_screen_is_brought_back()
        => Assert.Equal(new Vector2(100, 380), WindowDock.Place(new Vector2(-900, 900), new Vector2(1000, 660), new Vector2(540, 700), Screen));

    [Fact]
    [Trait("Spec", "R-335")]
    public void Window_bigger_than_the_screen_goes_to_the_origin()
        => Assert.Equal(Vector2.Zero, WindowDock.Place(new Vector2(100, 100), new Vector2(500, 500), new Vector2(3000, 2000), Screen));

    [Fact]
    [Trait("Spec", "R-337")]
    public void Equip_without_item_is_still_offered()
        => Assert.Equal([ItemAction.Equip], ItemMenus.Entries(0, new ItemFacts(true, true), canOpen: false, canEquip: true));

    [Fact]
    [Trait("Spec", "R-330")]
    public void Unknown_selection_flags_nothing()
    {
        var view = OutfitData.View(OutfitData.Set(1, "A", false, OutfitData.Piece(10, PieceState.Missing)));
        Assert.All(OutfitData.Rows(view, null, new SetRowOptions(Selected: 99)), r => Assert.False(r.Selected));
        Assert.All(OutfitData.Rows(view, null, new SetRowOptions(Selected: 0)), r => Assert.False(r.Selected));
    }

    [Fact]
    [Trait("Spec", "R-337")]
    public void Order_is_equip_try_on_recipe_copy_open()
        => Assert.Equal([ItemAction.Equip, ItemAction.TryOn, ItemAction.Recipe, ItemAction.CopyName, ItemAction.Open],
            ItemMenus.Entries(5, new ItemFacts(true, true), canOpen: true, canEquip: true));
}
