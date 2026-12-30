using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

/// <summary>Spec F219: what is left to do in a zone.</summary>
public sealed class F219Tests
{
    private static LogbookSpot Spot(string name, HoursState? hours = null) => new(name, 1, null) { Hours = hours };

    [Fact]
    [Trait("Spec", "R-2091")]
    public void A_finished_section_is_not_shown()
    {
        var rows = LogbookInfo.Rows([new(LogbookSections.Vistas, (3, 3), []), new(LogbookSections.Wishes, null, [Spot("one")])], LogbookSections.None, Language.French);
        Assert.Equal("- Souhaits achetables à proximité (1)", Assert.Single(rows, r => r.IsHeader).Label);
        Assert.Equal("Il ne reste rien à faire ici.", Assert.Single(LogbookInfo.Rows([new(LogbookSections.Vistas, (3, 3), [])], LogbookSections.None, Language.French)).Value);
        Assert.Equal(2, LogbookInfo.Rows([new(LogbookSections.Quests, (1, 3), [])], LogbookSections.None, Language.French).Count); // locked for now
    }

    [Fact]
    [Trait("Spec", "R-2092")]
    public void What_can_be_done_now_comes_first_and_everything_is_shown()
    {
        var rows = LogbookInfo.Rows([new(LogbookSections.Fish, (1, 5), [Spot("closed", HoursState.Closed), Spot("any"), Spot("soon", HoursState.Soon), Spot("open", HoursState.Open)])], LogbookSections.None, Language.English);
        Assert.Equal(0.2f, rows[1].Share);
        Assert.Equal(["open", "soon", "any", "closed"], rows.Skip(2).Select(r => r.Value));
        Assert.True(rows[2].Met);
        Assert.True(rows[3].Near);
        Assert.Null(rows[5].Met);
        Assert.Equal(42, LogbookInfo.Rows([new(LogbookSections.Quests, (0, 40), [.. Enumerable.Range(0, 40).Select(i => Spot($"{i}"))])], LogbookSections.None, Language.English).Count);
    }

    [Fact]
    [Trait("Spec", "R-2092")]
    public void Every_condition_must_be_met()
    {
        Assert.Null(LogbookInfo.Every(null, null));
        Assert.Equal(HoursState.Open, LogbookInfo.Every(HoursState.Open, null));
        Assert.Equal(HoursState.Closed, LogbookInfo.Every(HoursState.Open, HoursState.Closed));
        Assert.Equal(HoursState.Soon, LogbookInfo.Every(HoursState.Soon, HoursState.Open));
    }

    [Fact]
    [Trait("Spec", "R-2094")]
    public void A_closed_section_keeps_its_title_and_its_count()
    {
        var row = Assert.Single(LogbookInfo.Rows([new(LogbookSections.Fish, (1, 5), [Spot("one")])], LogbookSections.Fish | LogbookSections.Quests, Language.French));
        Assert.Equal("+ Pêche (1 / 5)", row.Label);
        Assert.Equal(nameof(LogbookSections.Fish), row.Fold);
    }

    [Fact]
    [Trait("Spec", "R-2094")]
    public void The_bar_of_the_zone_adds_what_is_counted()
    {
        var row = LogbookInfo.Overall([], [new(LogbookSections.Vistas, (3, 3), []), new(LogbookSections.Fish, (1, 5), [Spot("one")]), new(LogbookSections.Wishes, null, [Spot("two")])], Language.French);
        Assert.Equal("4 / 8", row?.Value);
        Assert.Equal(0.5f, row?.Share);
        Assert.Null(LogbookInfo.Overall([], [new(LogbookSections.Wishes, null, [Spot("two")])], Language.French));
    }

    [Fact]
    [Trait("Spec", "R-2120")]
    public void The_emote_of_a_vista_is_on_its_line()
    {
        var pray = new RowEmote(58, "Pray", 1);
        var rows = LogbookInfo.Rows([new(LogbookSections.Vistas, (0, 2), [Spot("one") with { Emote = pray }, Spot("two")])], LogbookSections.None, Language.French);
        Assert.Equal([pray, null], rows.Where(r => r.Compact).Select(r => r.Emote));
    }

    [Fact]
    [Trait("Spec", "R-2095")]
    public void Each_section_can_be_hidden() => Assert.Equal(Enum.GetValues<LogbookSections>().Where(s => s != LogbookSections.None), LogbookInfo.All.Order());
}
