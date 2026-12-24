using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F112")]
public sealed class F112Tests
{
    private static readonly DutyRow Sample = new(5, 1, "d", 0, 50, 2, null, 0, 0);

    [Theory]
    [Trait("Spec", "R-1140")]
    [Trait("Category", "Adversarial")]
    [InlineData(2, true)]
    [InlineData(4, true)]
    [InlineData(5, true)]
    [InlineData(28, true)]
    [InlineData(37, true)]
    [InlineData(9, true)] // R-1342
    [InlineData(21, false)]
    [InlineData(29, false)]
    [InlineData(30, false)]
    public void Where_the_rest_is_given_at_the_end(uint type, bool end) => Assert.Equal(end, Loot.GivenAtTheEnd(Sample with { ContentType = type }));

    [Fact]
    [Trait("Spec", "R-1140")]
    [Trait("Category", "Adversarial")]
    public void Not_for_several_contents()
    {
        Assert.False(Loot.GivenAtTheEnd(Sample with { Contents = [5, 6] }));
        Assert.True(Loot.GivenAtTheEnd(Sample with { Contents = [5] }));
    }

    [Fact]
    [Trait("Spec", "R-1140")]
    public void Its_name()
    {
        Assert.Equal("Complétion", Loot.PartLabel(Loot.Elsewhere, Language.French, true));
        Assert.Equal("Ailleurs", Loot.PartLabel(Loot.Elsewhere, Language.French));
    }

    [Property]
    [Trait("Spec", "I-1140")]
    [Trait("Category", "Adversarial")]
    public bool Back_to_the_first_page(byte[] pages)
    {
        var history = new PageHistory<string>();
        history.Restart("first");
        var steps = 0;
        foreach (var page in (pages ?? []).Select(p => $"{p % 4}"))
        {
            steps += page == history.Current ? 0 : 1;
            history.Follow(page);
        }

        for (var i = 0; i < steps; i++)
        {
            if (history.Back() is null)
            {
                return false;
            }
        }

        return history.Current == "first" && !history.CanGoBack;
    }

    [Fact]
    [Trait("Spec", "R-1141")]
    [Trait("Category", "Adversarial")]
    public void Nothing_before_changes_nothing()
    {
        var history = new PageHistory<string>();
        Assert.Null(history.Back());
        history.Follow("a");
        Assert.Null(history.Back());
        Assert.Equal("a", history.Current);
    }

    [Fact]
    [Trait("Spec", "R-1141")]
    [Trait("Category", "Adversarial")]
    public void A_list_starts_it_again()
    {
        var history = new PageHistory<string>();
        history.Restart("a");
        history.Follow("b");
        history.Follow("b");
        Assert.Equal("a", history.Back());
        history.Follow("c");
        history.Restart("d");
        Assert.False(history.CanGoBack);
    }
}
