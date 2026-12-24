using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Tests.Collectibles;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Localization;

[Trait("Feature", "F157")]
public sealed class F157Tests
{
    private sealed class Clock : TimeProvider
    {
        public TimeSpan Now { get; set; }

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Now.Ticks;
    }

    private readonly Clock clock = new();
    private readonly List<Language> read = [];

    private SheetLanguage<string> Ready() => new(Language.French, "French", l =>
    {
        read.Add(l);
        return Task.FromResult(l.ToString());
    }, clock);

    private static void Go(SheetLanguage<string> sheets, params Language[] choices)
    {
        foreach (var choice in choices)
        {
            sheets.Choose(choice);
            sheets.Update();
        }
    }

    [Fact]
    [Trait("Spec", "R-1471")]
    public void Each_language_is_read_once()
    {
        var sheets = Ready();
        Go(sheets, Language.English, Language.French, Language.English, Language.German, Language.Japanese, Language.English, Language.German);
        Assert.Equal([Language.English, Language.German, Language.Japanese], read);
        Assert.Equal("German", sheets.Current);
    }

    [Theory]
    [Trait("Spec", "R-1471")]
    [Trait("Category", "Adversarial")]
    [InlineData(4.9, 1)]
    [InlineData(5, 2)]
    public void What_is_not_used_any_more_is_let_go(double minutes, int readings)
    {
        var sheets = Ready();
        Go(sheets, Language.English);
        sheets.Reset();
        clock.Now += TimeSpan.FromMinutes(minutes);
        sheets.Update();
        Go(sheets, Language.English);
        Assert.Equal(readings, read.Count);
    }

    [Fact]
    [Trait("Spec", "R-1471")]
    [Trait("Category", "Adversarial")]
    public void A_language_that_is_shown_is_never_let_go()
    {
        var sheets = Ready();
        Go(sheets, Language.French, Language.English);
        clock.Now += TimeSpan.FromHours(3);
        sheets.Update();
        Assert.Equal("English", sheets.Current);
        Go(sheets, Language.French, Language.English); // the time counts from the return
        Assert.Single(read);
    }

    [Fact]
    [Trait("Spec", "R-1471")]
    [Trait("Category", "Adversarial")]
    public void Closing_again_does_not_start_the_time_again()
    {
        var sheets = Ready();
        Go(sheets, Language.English, Language.French);
        clock.Now += TimeSpan.FromMinutes(4);
        sheets.Reset();
        clock.Now += TimeSpan.FromMinutes(1);
        sheets.Update();
        Go(sheets, Language.English);
        Assert.Equal(2, read.Count);
    }

    [Fact]
    [Trait("Spec", "R-1471")]
    [Trait("Category", "Adversarial")]
    public void The_failure_of_a_choice_left_since_is_not_told()
    {
        var english = new TaskCompletionSource<string>();
        var sheets = new SheetLanguage<string>(Language.French, "French", l => l == Language.English ? english.Task : Task.FromResult(l.ToString()), clock);
        sheets.Choose(Language.English);
        sheets.Choose(Language.German);
        english.SetException(new InvalidDataException("x"));
        Assert.Null(sheets.Update());
        sheets.Update();
        Assert.Equal((Language.German, "German"), (sheets.Chosen, sheets.Current));
    }

    [Property]
    [Trait("Spec", "R-1471")]
    [Trait("Category", "Adversarial")]
    public bool Never_two_readings_at_once(byte[] steps)
    {
        var open = new List<TaskCompletionSource<string>>();
        var sheets = new SheetLanguage<string>(Language.French, "French", _ =>
        {
            open.Add(new TaskCompletionSource<string>());
            return open[^1].Task;
        }, clock);
        foreach (var step in steps ?? [])
        {
            switch (step % 6)
            {
                case 4:
                    open.LastOrDefault()?.TrySetResult("read");
                    break;
                case 5:
                    sheets.Update();
                    break;
                default:
                    sheets.Choose((Language)(step % 6));
                    break;
            }

            if (open.Count(o => !o.Task.IsCompleted) > 1)
            {
                return false;
            }
        }

        return true;
    }

    [Property]
    [Trait("Spec", "R-1470")]
    [Trait("Category", "Adversarial")]
    public bool The_graph_remembers_what_it_would_compute(byte[] links)
    {
        QuestRow[] quests = [.. Enumerable.Range(1, 12).Select(i => F52Data.Side((uint)i, [.. (links ?? []).Where((_, k) => k % 12 == i - 1).Select(l => (uint)(l % 15))]))];
        var graph = new QuestGraph(quests);
        return quests.All(q => graph.Previous(q).SequenceEqual(q.Previous.Where(p => p != q.Id && p is >= 1 and <= 12).Distinct())
                               && graph.Previous(q with { Previous = [] }).Count == 0); // another version of it
    }
}
