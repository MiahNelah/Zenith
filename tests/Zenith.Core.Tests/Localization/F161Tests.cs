using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using FsCheck.Xunit;

namespace Zenith.Core.Tests.Localization;

[Trait("Feature", "F161")]
public sealed class F161Tests
{
    private readonly List<(Language[] Languages, TaskCompletionSource<string> Reading)> readings = [];

    private NamesOnDemand<string> Make() => new(languages =>
    {
        readings.Add(([.. languages.Order()], new TaskCompletionSource<string>()));
        return readings[^1].Reading.Task;
    });

    [Fact]
    [Trait("Spec", "R-1511")]
    public void What_is_already_there_is_used_again()
    {
        var names = Make();
        var all = names.For(Language.French, Language.English, Language.German);
        Assert.Same(all, names.For(Language.English, Language.French));
        Assert.Same(all, names.For(Language.German));
        Assert.Equal([Language.English, Language.French, Language.German], Assert.Single(readings).Languages);
    }

    [Fact]
    [Trait("Spec", "R-1511")]
    [Trait("Category", "Adversarial")]
    public async Task Only_what_is_asked_is_read_and_never_two_at_once()
    {
        var names = Make();
        var first = names.For(Language.French, Language.English);
        var second = names.For(Language.French, Language.German);
        Assert.Single(readings);
        readings[0].Reading.SetResult("en");
        Assert.Equal("en", await first);
        await WaitFor(2);
        Assert.Equal([Language.French, Language.German], readings[1].Languages); // English is let go
        readings[1].Reading.SetResult("de");
        Assert.Equal("de", await second);
    }

    [Fact]
    [Trait("Spec", "R-1511")]
    [Trait("Category", "Adversarial")]
    public async Task A_failure_is_tried_again_and_does_not_stop_the_next()
    {
        var names = Make();
        var first = names.For(Language.English);
        var other = names.For(Language.German); // asked meanwhile
        readings[0].Reading.SetException(new InvalidDataException("x"));
        await Assert.ThrowsAsync<InvalidDataException>(() => first);
        await WaitFor(2);
        readings[1].Reading.SetException(new InvalidDataException("y"));
        await Assert.ThrowsAsync<InvalidDataException>(() => other);
        Assert.NotSame(other, names.For(Language.German));
        await WaitFor(3);
    }

    [Fact]
    [Trait("Spec", "R-1511")]
    [Trait("Category", "Adversarial")]
    public void What_was_let_go_is_read_again()
    {
        var names = Make();
        var first = names.For(Language.English);
        readings[0].Reading.SetResult("en");
        names.Release();
        Assert.NotSame(first, names.For(Language.English));
        Assert.Equal(2, readings.Count);
    }

    [Property]
    [Trait("Spec", "R-1511")]
    [Trait("Category", "Adversarial")]
    public bool What_is_given_always_has_what_was_asked(byte[] asked)
    {
        var names = new NamesOnDemand<HashSet<Language>>(l => Task.FromResult(l.ToHashSet()));
        return (asked ?? []).All(a =>
        {
            Language[] wanted = [.. Enum.GetValues<Language>().Where(l => (a >> (int)l & 1) == 1)];
            return names.For(wanted).GetAwaiter().GetResult().IsSupersetOf(wanted);
        });
    }

    private static readonly string[] Words = ["Épée", "épée", "Sword", "Le Val", "The Vale", "Sword (The Vale)", "カーソル", "Moogle", "moogle", "É", " ", "", "Fée[p]", "a, b", "🗡 Épée", new string('é', 700)];

    /// <summary>Few words for many lines: the same names meet often.</summary>
    private static List<NameLine> Lines(int seed)
    {
        var random = new Random(seed);
        string? Word() => random.Next(Words.Length + 3) is var at && at < Words.Length ? Words[at] : null;
        string[] sheets = [NameKeys.Item, NameKeys.Minion, NameKeys.Person];
        return [.. Enumerable.Range(0, random.Next(40)).Select(_ => new NameLine(
            new NameKey(sheets[random.Next(3)], (uint)random.Next(1, 9) * 1000, random.Next(4) / 3), new LanguageNames(Word(), Word(), Word(), Word()), random.Next(3) == 0))];
    }

    [Property(MaxTest = 500)]
    [Trait("Spec", "I-1510")]
    [Trait("Category", "Adversarial")]
    public bool The_packed_table_answers_as_a_plain_one(int seed, bool german)
    {
        var client = german ? Language.German : Language.French;
        var lines = Lines(seed);
        var same = Enumerable.Range(0, 10).Select(i => (new NameKey("Recipe", (uint)i), new NameKey(NameKeys.Item, (uint)i * 1000))).ToList();
        var (packed, plain) = (new NameTable(client, lines, same), new PlainNameTable(client, lines, same));
        NameKey[] keys = [.. lines.Select(l => l.Key), .. same.Select(l => l.Item1), new("Nowhere", 0), new(NameKeys.Item, 5)];
        return packed.Count == plain.Count && Enum.GetValues<Language>().All(l => keys.All(k => packed.Of(k, l) == plain.Of(k, l))
            && Words.Append("unknown").All(w => packed.Find(w, l) == plain.Find(w, l) && packed.IsTold(w, l) == plain.IsTold(w, l)
                && keys.All(k => packed.Of(k, w, l) == plain.Of(k, w, l))
                && Enumerable.Range(0, 10).All(i => packed.Line(CollectibleKind.Minion, (uint)i * 1000, w, l) == plain.Line(CollectibleKind.Minion, (uint)i * 1000, w, l))));
    }

    [Property]
    [Trait("Spec", "R-1513")]
    [Trait("Category", "Adversarial")]
    public bool A_line_of_a_tab_keeps_its_names_without_a_copy(int seed)
    {
        var table = new NameTable(Language.French, Lines(seed));
        var lines = Words.SelectMany((w, i) => new[] { new RawCollectible((uint)(i + 1) * 1000, w, 1, i), new RawCollectible((uint)i + 100, w, 1, i) }).Where(r => r.Name!.Trim().Length > 0);
        var tab = CollectibleCatalogBuilder.Build(CollectibleKind.Minion, [.. lines]);
        var names = new LineNames(table, new Dictionary<CollectibleKind, IReadOnlyList<Collectible>> { [CollectibleKind.Minion] = tab });
        return tab.All(c => Enum.GetValues<Language>().All(l => names.Of(CollectibleKind.Minion, c.Id, l) == table.Line(CollectibleKind.Minion, c.Id, c.Name, l)))
            && names.Of(CollectibleKind.Minion, 999, Language.English) is null && names.Of(CollectibleKind.Mount, 1, Language.English) is null;
    }

    [Fact]
    [Trait("Spec", "R-1511")]
    [Trait("Category", "Adversarial")]
    public void A_language_that_was_not_asked_has_no_name()
    {
        var table = new NameTable(Language.French, [new NameLine(new NameKey(NameKeys.Item, 1), new LanguageNames("Sword", "Épée", null, null))]);
        Assert.Null(table.Of(new NameKey(NameKeys.Item, 1), Language.Japanese));
        Assert.Null(table.Find("Épée", Language.German));
        Assert.False(table.IsTold("Sword", Language.German));
        Assert.Equal("Sword", table.Find("ÉPÉE", Language.English));
    }

    private static (SheetLanguage<string> Sheets, List<TaskCompletionSource<string>> Read) Sheets()
    {
        var read = new List<TaskCompletionSource<string>>();
        return (new SheetLanguage<string>(Language.French, "French", _ =>
        {
            read.Add(new TaskCompletionSource<string>());
            return read[^1].Task;
        }), read);
    }

    [Fact]
    [Trait("Spec", "R-1515")]
    public void Closing_the_last_sheet_lets_go_of_the_language()
    {
        var (sheets, read) = Sheets();
        Assert.False(sheets.Holds);
        sheets.Choose(Language.English);
        Assert.True(sheets.Holds);
        read[0].SetResult("English");
        sheets.Update();
        sheets.Choose(Language.French); // the sheet is still open
        Assert.True(sheets.Holds);
        sheets.Reset();
        Assert.False(sheets.Holds);
    }

    [Fact]
    [Trait("Spec", "R-1515")]
    [Trait("Category", "Adversarial")]
    public void What_is_read_while_all_is_closed_is_not_kept()
    {
        var (sheets, read) = Sheets();
        sheets.Choose(Language.English);
        sheets.Reset();
        Assert.True(sheets.Holds); // until it ends
        read[0].SetResult("English");
        sheets.Update();
        Assert.False(sheets.Holds);
        Assert.Equal("French", sheets.Current);
    }

    [Fact]
    [Trait("Spec", "R-1515")]
    [Trait("Category", "Adversarial")]
    public void Opened_again_meanwhile_what_was_begun_is_used()
    {
        var (sheets, read) = Sheets();
        sheets.Choose(Language.English);
        sheets.Reset();
        sheets.Choose(Language.English);
        read[0].SetResult("English");
        sheets.Update();
        Assert.Equal(("English", 1), (sheets.Current, read.Count));
    }

    private async Task WaitFor(int count)
    {
        for (var i = 0; i < 200 && readings.Count < count; i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Equal(count, readings.Count);
    }
}
