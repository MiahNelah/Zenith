using Zenith.Core.Localization;
using FsCheck.Xunit;

namespace Zenith.Core.Tests.Localization;

[Trait("Feature", "F154")]
public sealed class F154Tests
{
    private readonly List<Language> read = [];
    private readonly Dictionary<Language, TaskCompletionSource<string>> readings = [];

    private SheetLanguage<string> Make() => new(Language.French, "client", language =>
    {
        read.Add(language);
        return (readings[language] = new TaskCompletionSource<string>()).Task;
    });

    [Fact]
    [Trait("Spec", "R-1445")]
    public void Four_buttons_in_their_order()
    {
        Assert.Equal("JEDF", string.Concat(SheetLanguages.Buttons.Select(b => b.Letter)));
        Assert.Equal(Enum.GetValues<Language>().Order(), SheetLanguages.Buttons.Select(b => b.Language).Order());
        Assert.Equal((Language.French, "client", true), (Make().Chosen, Make().Current, Make().IsClient));
    }

    [Fact]
    [Trait("Spec", "R-1447")]
    public void The_sheet_waits_for_the_language()
    {
        var sheets = Make();
        sheets.Choose(Language.English);
        Assert.Null(sheets.Update());
        Assert.Equal((Language.English, "client", 0), (sheets.Chosen, sheets.Current, sheets.Version));
        readings[Language.English].SetResult("anglais");
        Assert.Null(sheets.Update());
        Assert.Equal(("anglais", 1, false), (sheets.Current, sheets.Version, sheets.IsClient));
        sheets.Update();
        Assert.Equal(1, sheets.Version); // else the page is made again at every update
    }

    [Fact]
    [Trait("Spec", "R-1447")]
    [Trait("Category", "Adversarial")]
    public void Only_the_last_choice_counts()
    {
        var sheets = Make();
        sheets.Choose(Language.English);
        sheets.Choose(Language.Japanese);
        sheets.Choose(Language.German);
        Assert.Equal([Language.English], read); // one at a time
        readings[Language.English].SetResult("anglais"); // too late to be shown
        sheets.Update();
        Assert.Equal(("client", 0), (sheets.Current, sheets.Version));
        readings[Language.German].SetResult("allemand");
        sheets.Update();
        Assert.Equal([Language.English, Language.German], read);
        Assert.Equal((Language.German, "allemand", 1), (sheets.Chosen, sheets.Current, sheets.Version));
    }

    [Fact]
    [Trait("Spec", "R-1447")]
    [Trait("Category", "Adversarial")]
    public void The_client_is_never_read_and_the_other_language_only_once()
    {
        var sheets = Make();
        sheets.Choose(Language.French);
        Assert.Empty(read);
        sheets.Choose(Language.English);
        sheets.Choose(Language.English);
        readings[Language.English].SetResult("anglais");
        sheets.Update();
        sheets.Choose(Language.French);
        Assert.Equal(("client", true), (sheets.Current, sheets.IsClient)); // at once
        sheets.Choose(Language.English);
        sheets.Update();
        Assert.Equal("anglais", sheets.Current);
        Assert.Equal([Language.English], read);
        sheets.Choose(Language.German);
        readings[Language.German].SetResult("allemand");
        sheets.Update();
        sheets.Choose(Language.French);
        sheets.Choose(Language.German); // R-1471: the last one is kept
        Assert.Equal([Language.English, Language.German], read);
        Assert.Equal("allemand", sheets.Current);
    }

    [Fact]
    [Trait("Spec", "R-1447")]
    [Trait("Category", "Adversarial")]
    public void A_language_that_cannot_be_read_gives_the_client_back()
    {
        var sheets = Make();
        sheets.Choose(Language.Japanese);
        readings[Language.Japanese].SetException(new InvalidDataException("x"));
        Assert.IsType<InvalidDataException>(sheets.Update());
        Assert.Null(sheets.Update()); // told once
        Assert.Equal((Language.French, "client"), (sheets.Chosen, sheets.Current));
        sheets.Choose(Language.Japanese); // may be tried again
        Assert.Equal(2, read.Count);
    }

    [Fact]
    [Trait("Spec", "R-1446")]
    [Trait("Category", "Adversarial")]
    public void Closing_gives_the_client_back_even_while_reading()
    {
        var sheets = Make();
        sheets.Choose(Language.English);
        sheets.Reset();
        readings[Language.English].SetResult("anglais");
        sheets.Update();
        Assert.Equal((Language.French, "client", 0), (sheets.Chosen, sheets.Current, sheets.Version));
        sheets.Choose(Language.English);
        Assert.Equal(2, read.Count); // R-1515: nothing was kept
        readings[Language.English].SetResult("anglais");
        sheets.Update();
        Assert.Equal("anglais", sheets.Current);
        sheets.Reset();
        Assert.Equal((Language.French, "client", 2), (sheets.Chosen, sheets.Current, sheets.Version));
    }

    [Property]
    [Trait("Spec", "R-1447")]
    [Trait("Category", "Adversarial")]
    public bool What_is_shown_is_what_was_chosen_once_all_is_read(byte[] choices)
    {
        var sheets = new SheetLanguage<string>(Language.French, "French", l => Task.FromResult(l.ToString()));
        foreach (var choice in choices ?? [])
        {
            if (choice % 5 == 4)
            {
                sheets.Reset();
            }
            else
            {
                sheets.Choose((Language)(choice % 5));
            }
        }

        sheets.Update(); // what was being read
        sheets.Update(); // what was chosen last
        return sheets.Current == sheets.Chosen.ToString() && sheets.Chosen == ((choices ?? []).Select(c => c % 5 == 4 ? Language.French : (Language)(c % 5)).LastOrDefault(Language.French));
    }
}
