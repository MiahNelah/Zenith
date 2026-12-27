using Zenith.Core.Localization;
using FsCheck.Xunit;

namespace Zenith.Core.Tests.Localization;

[Trait("Feature", "F163")]
public sealed class F163Tests
{
    private readonly List<TaskCompletionSource<string>> readings = [];

    private SheetLanguage<string> Make() => new(Language.French, "French", _ =>
    {
        readings.Add(new TaskCompletionSource<string>());
        return readings[^1].Task;
    });

    [Fact]
    [Trait("Spec", "R-1531")]
    public void The_buttons_wait_for_the_reading_only()
    {
        var sheets = Make();
        Assert.True(sheets.CanChoose);
        sheets.Choose(Language.English);
        Assert.False(sheets.CanChoose);
        readings[0].SetResult("English");
        sheets.Update();
        Assert.True(sheets.CanChoose);
        sheets.Choose(Language.French);
        Assert.True(sheets.CanChoose);
        sheets.Choose(Language.English); // already read
        Assert.True(sheets.CanChoose);
    }

    [Fact]
    [Trait("Spec", "R-1531")]
    [Trait("Category", "Adversarial")]
    public void A_failure_gives_the_buttons_back()
    {
        var sheets = Make();
        sheets.Choose(Language.English);
        readings[0].SetException(new InvalidDataException("x"));
        sheets.Update();
        Assert.Equal((true, Language.French), (sheets.CanChoose, sheets.Chosen));
    }

    [Fact]
    [Trait("Spec", "R-1531")]
    [Trait("Category", "Adversarial")]
    public void Turned_off_and_on_while_reading_the_buttons_are_free()
    {
        var sheets = Make();
        sheets.Choose(Language.English);
        sheets.Disable();
        sheets.Enable();
        Assert.True(sheets.CanChoose);
        readings[0].SetResult("too late");
        sheets.Update();
        Assert.Equal((true, "French"), (sheets.CanChoose, sheets.Current));
    }

    [Property]
    [Trait("Spec", "R-1531")]
    [Trait("Category", "Adversarial")]
    public bool The_buttons_never_stay_blocked(byte[] steps)
    {
        var sheets = Make();
        foreach (var step in steps ?? [])
        {
            switch (step % 8)
            {
                case 4: sheets.Reset(); break;
                case 5: sheets.Update(); break;
                case 6: readings.LastOrDefault()?.TrySetResult("read"); break;
                case 7: readings.LastOrDefault()?.TrySetException(new InvalidDataException("x")); break;
                default:
                    if (sheets.CanChoose) // as the buttons do
                    {
                        sheets.Choose((Language)(step % 8));
                    }

                    break;
            }
        }

        readings.LastOrDefault()?.TrySetResult("read");
        sheets.Update();
        return sheets.CanChoose;
    }
}
