using System.Globalization;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Sources;

[Trait("Feature", "F114")]
public sealed class F114Tests
{
    private const string Csv = """
        FestivalId,Name,Start,End
        118,All Saints' Wake (2021),2022-01-20,2022-02-02
        132,All Saints' Wake (2022),2022-10-19,2022-11-01
        151,The Rising (2024),2024-08-27,2024-09-11
        39,"Yo-kai Watch: Gather One, Gather All! (2016)",2016-07-26,2016-10-03
        39,"Yo-kai Watch: Gather One, Gather All! (2026)",2026-08-04,2026-10-05
        0,Starlight Celebration (2010),2010-12-15,2010-12-31
        0,Starlight Celebration (2013),2013-12-18,2013-12-31
        167,Heavensturn (2027),2026-12-31,
        """;

    private static readonly EventCalendar Calendar = EventCalendar.Parse(Csv);

    private static string? Text(DateOnly? day) => day?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static SetSource Event(string label, DateOnly? last) => new("Event", label) { LastDay = last };

    [Theory]
    [Trait("Spec", "R-1161")]
    [InlineData("The Rising (2024)", "2024-09-11")]
    [InlineData("Rising (2024) ", "2024-09-11")]
    [InlineData("All Saints' Wake (Jan 2022)", "2022-02-02")]
    [InlineData("All Saints' Wake (Oct 2022)", "2022-11-01")]
    [InlineData("The Starlight Celebration (2010 & 2013)", "2013-12-31")]
    [InlineData("Yo-kai Watch Collaboration - Obtain 13 Yo-kai Minions", "2026-10-05")]
    public void The_last_day_of_a_source(string label, string expected) => Assert.Equal(expected, Text(Calendar.LastDay(label)));

    [Theory]
    [Trait("Spec", "R-1161")]
    [Trait("Category", "Adversarial")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("The Rising")]
    [InlineData("The Rising (2025)")]
    [InlineData("The Rising Sun (2024)")]
    [InlineData("Heavensturn (2027)")]
    [InlineData("Final Fantasy XX Collaboration")]
    [InlineData("(2024)")]
    public void What_is_not_known_has_no_last_day(string? label) => Assert.Null(Calendar.LastDay(label));

    [Fact]
    [Trait("Spec", "R-1161")]
    [Trait("Category", "Adversarial")]
    public void A_festival_that_came_back_ends_with_its_last_run()
    {
        Assert.Equal("2026-10-05", Text(Calendar.LastDay(39)));
        Assert.Null(Calendar.LastDay(167));
        Assert.Null(Calendar.LastDay(0)); // the events without festival have nothing in common
        Assert.Null(Calendar.LastDay(999));
        Assert.Null(EventCalendar.Parse(Csv + "\n39,Yo-kai (2028),2028-01-01,").LastDay(39));
    }

    [Theory]
    [Trait("Spec", "R-1160")]
    [Trait("Category", "Adversarial")]
    [InlineData("x,a,2024-01-01,2024-01-02")]
    [InlineData("-1,a,2024-01-01,2024-01-02")]
    [InlineData("1,,2024-01-01,2024-01-02")]
    [InlineData("1,a,01/02/2024,2024-01-02")]
    [InlineData("1,a,2024-01-03,2024-01-02")]
    [InlineData("1,a,2024-01-01,soon")]
    [InlineData("1,a,2024-01-01")]
    [InlineData("1,a,b,2024-01-01,2024-01-02")]
    [InlineData("")]
    public void A_wrong_line_is_left_out(string line) => Assert.Equal("ok", Assert.Single(EventCalendar.Parse($"h\r\n{line}\r\n1,ok,2024-01-01,2024-01-01\r\n").Periods).Name);

    [Fact]
    [Trait("Spec", "R-1162")]
    public void Over_the_day_after_the_last_one()
    {
        var last = new DateOnly(2026, 12, 31);
        GlobalFilter On(DateOnly day, params SetSource[] sources) => new ContentExclusion(false, false) { PastEvents = day }.Why(sources);
        Assert.Equal(GlobalFilter.None, On(last, Event("a", last)));
        Assert.Equal(GlobalFilter.PastEvents, On(last.AddDays(1), Event("a", last)));
        Assert.Equal(GlobalFilter.None, On(last.AddDays(1), Event("a", last), new SetSource("Premium", "b"))); // still sold
        Assert.Equal(GlobalFilter.None, On(last.AddDays(1), Event("a", last), Event("b", null)));
        Assert.Equal(GlobalFilter.None, On(last.AddDays(1), new SetSource("Quest", "a") { LastDay = last }));
    }

    [Fact]
    [Trait("Spec", "R-1162")]
    [Trait("Category", "Adversarial")]
    public void With_the_other_filters()
    {
        var day = new DateOnly(2026, 1, 1);
        var old = Event("a", day.AddDays(-1));
        Assert.Equal(GlobalFilter.Events, new ContentExclusion(false, true) { PastEvents = day }.Why([old])); // told once
        Assert.Equal(GlobalFilter.PastEvents | GlobalFilter.Premium, new ContentExclusion(true, false) { PastEvents = day }.Why([old, new SetSource("Premium", "b")]));
        Assert.Equal(GlobalFilter.None, ContentExclusion.None.Why([old]));
        Assert.Equal("Événements passés", Loc.Get(Language.French, GlobalEffects.Label(GlobalFilter.PastEvents)));
    }

    [Fact]
    [Trait("Spec", "R-1161")]
    [Trait("Category", "Adversarial")]
    public void The_days_go_on_the_translated_sources()
    {
        static SourceMetadata Of(params SetSource[] sources) => new(new Dictionary<uint, IReadOnlyList<SetSource>> { [1] = sources });
        var french = Calendar.Stamp(Of(new("Quest", "q"), new("Event", "Le Rising (2024)")), Of(new("Quest", "q"), new("Event", "The Rising (2024)"))).For(1);
        Assert.Equal([null, "2024-09-11"], french.Select(s => Text(s.LastDay)));
        Assert.Equal("Le Rising (2024)", french[1].Label);
        Assert.Null(Calendar.Stamp(Of(new SetSource("Event", "x")), Of()).For(1)[0].LastDay); // not the same sources
    }

    [Property]
    [Trait("Spec", "R-1160")]
    [Trait("Category", "Adversarial")]
    public bool Never_throws(string text) => EventCalendar.Parse(text).Periods.All(p => p.End is null || p.End >= p.Start) && Calendar.LastDay($"{text} (2024)") is null;
}
