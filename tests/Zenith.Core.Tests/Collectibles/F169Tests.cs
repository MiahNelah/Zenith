using FsCheck.Xunit;
using Zenith.Core.Collectibles;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F169")]
[Trait("Spec", "R-1590")]
public sealed class F169Tests
{
    private static readonly string Fish = nameof(CollectibleKind.Fish);
    private static readonly string Tackle = nameof(CollectibleKind.Tackle);
    private static readonly HashSet<string> Open = [];

    private static SectionProgress Tab(string id, int owned, int total, bool known = true) => new(id, new Progress(owned, total), known);

    [Fact]
    public void A_full_tab_is_finished() => Assert.Equal([Fish], SubTabs.Finished([Tab(Fish, 3, 3), Tab(Tackle, 1, 2)], Open));

    [Fact]
    [Trait("Category", "Adversarial")]
    public void One_missing_object_is_enough() => Assert.Empty(SubTabs.Finished([Tab(Fish, 1999, 2000)], Open));

    [Fact]
    [Trait("Category", "Adversarial")]
    public void An_empty_tab_is_not_finished() => Assert.Empty(SubTabs.Finished([Tab(Fish, 0, 0)], Open));

    [Fact]
    [Trait("Category", "Adversarial")]
    public void An_unknown_tab_is_not_finished() => Assert.Empty(SubTabs.Finished([Tab(Fish, 3, 3, false)], Open));

    [Fact]
    [Trait("Category", "Adversarial")]
    public void A_folded_tab_answers_for_those_it_hides()
    {
        HashSet<string> folded = [Fish];
        Assert.Empty(SubTabs.Finished([Tab(Fish, 3, 3), Tab(Tackle, 1, 2)], folded));
        Assert.Empty(SubTabs.Finished([Tab(Fish, 3, 3), Tab(Tackle, 2, 2, false)], folded));
        Assert.Equal([Fish], SubTabs.Finished([Tab(Fish, 3, 3), Tab(Tackle, 2, 2)], folded));
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void A_hidden_tab_that_is_empty_or_not_followed_does_not_hold_it_back()
    {
        HashSet<string> folded = [Fish];
        Assert.Equal([Fish], SubTabs.Finished([Tab(Fish, 3, 3), Tab(Tackle, 0, 0)], folded));
        Assert.Equal([Fish], SubTabs.Finished([Tab(Fish, 3, 3)], folded));
    }

    [Property]
    [Trait("Spec", "I-1590")]
    [Trait("Category", "Adversarial")]
    public bool Nothing_is_missing_from_a_finished_tab(byte a, byte b, byte c, byte d, bool fold)
    {
        SectionProgress[] tabs = [Tab(Fish, Math.Min(a, b), b), Tab(Tackle, Math.Min(c, d), d)];
        HashSet<string> folded = fold ? [Fish] : [];
        var done = SubTabs.Finished(tabs, folded);
        return tabs.Where(t => done.Contains(SubTabs.EntryOf(t.Section, folded))).All(t => t.Progress.Owned == t.Progress.Total);
    }
}
