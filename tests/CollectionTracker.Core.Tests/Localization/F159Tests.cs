using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Localization;

[Trait("Feature", "F159")]
public sealed class F159Tests
{
    private readonly List<TaskCompletionSource<string>> readings = [];

    private SheetLanguage<string> Make(bool enabled = false) => new(Language.French, "French", _ =>
    {
        readings.Add(new TaskCompletionSource<string>());
        return readings[^1].Task;
    }, enabled);

    [Fact]
    [Trait("Spec", "R-1492")]
    [Trait("Category", "Adversarial")]
    public void Nothing_is_read_while_it_is_off()
    {
        var sheets = Make();
        sheets.Choose(Language.English);
        sheets.Update();
        Assert.Empty(readings);
        Assert.Equal((false, Language.French, "French"), (sheets.Enabled, sheets.Chosen, sheets.Current));
    }

    [Fact]
    [Trait("Spec", "R-1492")]
    public void Turning_it_on_reads_ahead()
    {
        var sheets = Make();
        sheets.Prepare();
        sheets.Update();
        Assert.True(sheets.Enabled);
        Assert.Single(readings);
    }

    [Fact]
    [Trait("Spec", "R-1492")]
    [Trait("Category", "Adversarial")]
    public void Turning_it_off_gives_the_client_back_and_forgets_all()
    {
        var sheets = Make(true);
        sheets.Choose(Language.English);
        readings[0].SetResult("English");
        sheets.Update();
        var version = sheets.Version;
        sheets.Disable();
        Assert.Equal((Language.French, "French", version + 1), (sheets.Chosen, sheets.Current, sheets.Version)); // the open page is made again
        sheets.Prepare();
        sheets.Choose(Language.English);
        Assert.Equal((2, "French"), (readings.Count, sheets.Current)); // read again
    }

    [Fact]
    [Trait("Spec", "R-1492")]
    [Trait("Category", "Adversarial")]
    public void What_was_being_read_when_it_was_turned_off_is_never_shown()
    {
        var sheets = Make(true);
        sheets.Choose(Language.English);
        sheets.Disable();
        readings[0].SetResult("too late");
        Assert.Null(sheets.Update());
        sheets.Prepare();
        sheets.Choose(Language.English);
        sheets.Update();
        Assert.Equal("French", sheets.Current);
        readings[1].SetResult("English");
        sheets.Update();
        Assert.Equal("English", sheets.Current);
    }

    [Fact]
    [Trait("Spec", "R-1492")]
    [Trait("Category", "Adversarial")]
    public void Turning_it_on_twice_reads_each_language_once()
    {
        var sheets = Make();
        sheets.Prepare();
        sheets.Prepare();
        for (var i = 0; i < 8; i++)
        {
            sheets.Update();
            readings[^1].TrySetResult("read");
        }

        Assert.Equal(3, readings.Count);
    }

    [Fact]
    [Trait("Spec", "R-1491")]
    [Trait("Category", "Adversarial")]
    public void A_label_stays_unless_the_line_is_that_thing()
    {
        var label = Loc.Get(Language.French, Text.Owned);
        var phrases = new Phrases(new NameTable(Language.French, [new NameLine(new NameKey(NameKeys.Item, 5), new LanguageNames("Trophy", label, null, null))]), Language.English);
        Assert.Equal(label, phrases.Row(new QuestInfoRow("x", label)).Value);
        Assert.Equal("Trophy", phrases.Row(new QuestInfoRow("x", label) { ItemId = 5 }).Value);
    }

    [Property]
    [Trait("Spec", "R-1492")]
    [Trait("Category", "Adversarial")]
    public bool Off_is_always_the_client(byte[] steps)
    {
        var sheets = Make();
        foreach (var step in steps ?? [])
        {
            switch (step % 8)
            {
                case 4: sheets.Prepare(); break;
                case 5: sheets.Disable(); break;
                case 6: sheets.Update(); break;
                case 7: readings.LastOrDefault()?.TrySetResult("read"); break;
                default: sheets.Choose((Language)(step % 8)); break;
            }

            if (!sheets.Enabled && (!sheets.IsClient || sheets.Chosen != Language.French))
            {
                return false;
            }
        }

        return true;
    }
}
