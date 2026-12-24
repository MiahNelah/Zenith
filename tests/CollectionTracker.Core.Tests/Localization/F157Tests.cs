using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Tests.Collectibles;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Localization;

[Trait("Feature", "F157")]
public sealed class F157Tests
{
    private readonly List<Language> read = [];

    private SheetLanguage<string> Ready() => new(Language.French, "French", l =>
    {
        read.Add(l);
        return Task.FromResult(l.ToString());
    });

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

    [Fact]
    [Trait("Spec", "R-1484")]
    public void The_others_are_read_ahead_one_after_the_other()
    {
        var sheets = Ready();
        sheets.Prepare();
        Assert.Empty(read); // not before the first update
        for (var i = 1; i <= 3; i++)
        {
            sheets.Update();
            Assert.Equal(i, read.Count);
        }

        sheets.Update();
        Assert.Equal([Language.English, Language.German, Language.Japanese], read);
        Assert.Equal((Language.French, "French", 0), (sheets.Chosen, sheets.Current, sheets.Version)); // nothing changes on the screen
        Go(sheets, Language.Japanese);
        Assert.Equal(("Japanese", 3), (sheets.Current, read.Count)); // at once
    }

    [Fact]
    [Trait("Spec", "R-1484")]
    [Trait("Category", "Adversarial")]
    public void What_is_chosen_goes_before_the_others()
    {
        var sheets = Ready();
        sheets.Prepare();
        sheets.Choose(Language.Japanese);
        sheets.Update();
        Assert.Equal((Language.Japanese, "Japanese"), (read[0], sheets.Current));
        Go(sheets, Language.French);
        sheets.Update();
        sheets.Update();
        Assert.Equal([Language.Japanese, Language.English, Language.German], read); // never twice
    }

    [Fact]
    [Trait("Spec", "R-1484")]
    [Trait("Category", "Adversarial")]
    public void One_that_cannot_be_read_ahead_does_not_stop_the_others()
    {
        var sheets = new SheetLanguage<string>(Language.French, "French", l =>
        {
            read.Add(l);
            return l == Language.English ? Task.FromException<string>(new InvalidDataException("x")) : Task.FromResult(l.ToString());
        });
        sheets.Prepare();
        for (var i = 0; i < 5; i++)
        {
            Assert.Null(sheets.Update()); // nobody asked for it
        }

        Assert.Equal([Language.English, Language.German, Language.Japanese], read);
        Assert.Equal(Language.French, sheets.Chosen);
        sheets.Choose(Language.English); // tried again
        Assert.IsType<InvalidDataException>(sheets.Update());
    }

    [Fact]
    [Trait("Spec", "R-1471")]
    [Trait("Category", "Adversarial")]
    public void The_failure_of_a_choice_left_since_is_not_told()
    {
        var english = new TaskCompletionSource<string>();
        var sheets = new SheetLanguage<string>(Language.French, "French", l => l == Language.English ? english.Task : Task.FromResult(l.ToString()));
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
        });
        foreach (var step in steps ?? [])
        {
            switch (step % 7)
            {
                case 6:
                    sheets.Prepare();
                    break;
                case 4:
                    open.LastOrDefault()?.TrySetResult("read");
                    break;
                case 5:
                    sheets.Update();
                    break;
                default:
                    sheets.Choose((Language)(step % 7));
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
