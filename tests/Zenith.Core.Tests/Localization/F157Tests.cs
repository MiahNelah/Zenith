using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Tests.Collectibles;
using FsCheck.Xunit;

namespace Zenith.Core.Tests.Localization;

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
    public void Each_language_is_read_once_until_the_sheets_are_closed()
    {
        var sheets = Ready();
        Go(sheets, Language.English, Language.French, Language.English, Language.German, Language.Japanese, Language.English, Language.German);
        Assert.Equal([Language.English, Language.German, Language.Japanese], read);
        Assert.Equal("German", sheets.Current);
        sheets.Reset();
        Assert.False(sheets.Holds); // R-1515: none of the three
        Go(sheets, Language.Japanese);
        Assert.Equal((4, "Japanese"), (read.Count, sheets.Current));
    }

    [Fact]
    [Trait("Spec", "R-1471")]
    [Trait("Category", "Adversarial")]
    public void The_one_shown_stays_until_the_next_is_ready()
    {
        var german = new TaskCompletionSource<string>();
        var sheets = new SheetLanguage<string>(Language.French, "French", l =>
        {
            read.Add(l);
            return l == Language.German ? german.Task : Task.FromResult(l.ToString());
        });
        Go(sheets, Language.English, Language.German);
        Assert.Equal((Language.German, "English"), (sheets.Chosen, sheets.Current));
        Go(sheets, Language.English); // a change of mind
        german.SetResult("German");
        sheets.Update();
        Assert.Equal(("English", 1), (sheets.Current, sheets.Version));
        sheets.Choose(Language.German);
        Assert.Equal("German", sheets.Current); // at once: what was begun is used
        Assert.Equal([Language.English, Language.German], read);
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
                    sheets.Enable();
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
