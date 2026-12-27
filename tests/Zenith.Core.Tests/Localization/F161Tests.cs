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

    private async Task WaitFor(int count)
    {
        for (var i = 0; i < 200 && readings.Count < count; i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Equal(count, readings.Count);
    }
}
