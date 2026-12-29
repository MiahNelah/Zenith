using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using FsCheck.Xunit;

namespace Zenith.Core.Tests.Overview;

[Trait("Feature", "F91")]
public sealed class F91Tests
{
    private const string Mount = nameof(CollectibleKind.Mount);
    private const string Armour = nameof(CollectibleKind.Armour);

    private static bool Follows(string? section, bool off = false, params string[] untracked) => Tracking.Follows(section, off, untracked.ToHashSet());

    [Fact]
    [Trait("Spec", "R-920")]
    public void Everything_is_followed_by_default()
    {
        Assert.True(Follows(Mount));
        Assert.True(Follows(Sections.Outfit));
        Assert.True(Tracking.Follows(Mount, false, null));
    }

    [Fact]
    [Trait("Spec", "R-920")]
    public void One_tab_or_all_of_them()
    {
        Assert.False(Follows(Mount, false, Mount));
        Assert.True(Follows(Armour, false, Mount));
        Assert.False(Follows(Armour, true));
    }

    [Theory]
    [Trait("Spec", "R-920")]
    [Trait("Category", "Adversarial")]
    [InlineData(null)]
    [InlineData("Fate")]
    [InlineData("Material")]
    public void Nothing_to_follow_there(string? section) => Assert.False(Follows(section));

    [Fact]
    [Trait("Spec", "R-920")]
    [Trait("Category", "Adversarial")]
    public void An_unknown_name_forbids_nothing() => Assert.True(Follows(Mount, false, "gone", ""));

    [Fact]
    [Trait("Spec", "R-920")]
    [Trait("Category", "Adversarial")]
    public void A_wished_piece_needs_one_of_its_two_tabs()
    {
        Assert.True(Follows(Sections.OutfitPiece, false, Sections.Outfit));
        Assert.True(Follows(Sections.OutfitPiece, false, Armour));
        Assert.False(Follows(Sections.OutfitPiece, false, Armour, Sections.Outfit));
        Assert.False(Follows(Sections.OutfitPiece, true));
    }

    [Property]
    [Trait("Spec", "R-920")]
    public bool The_last_choice_wins(bool[] choices)
    {
        var untracked = new HashSet<string>();
        foreach (var on in choices)
        {
            Tracking.Set(untracked, Mount, on);
        }

        return Tracking.Follows(Mount, false, untracked) == (choices.Length == 0 || choices[^1]) && untracked.Count <= 1;
    }

    [Theory]
    [Trait("Spec", "R-923")]
    [Trait("Category", "Adversarial")]
    [InlineData("b", "b")]
    [InlineData("Recap", "a")]
    [InlineData("", "a")]
    [InlineData(null, "a")]
    public void Without_recap_the_first_tab_opens(string? saved, string expected)
        => Assert.Equal(expected, Tracking.StartPage(saved, ["a", "b"], "Recap"));

    [Fact]
    [Trait("Spec", "R-923")]
    [Trait("Category", "Adversarial")]
    public void The_recap_opens_while_it_is_there()
    {
        Assert.Equal("Recap", Tracking.StartPage("gone", ["a", "Recap"], "Recap"));
        Assert.Equal("Recap", Tracking.StartPage(null, [], "Recap"));
    }

    [Theory]
    [Trait("Spec", "R-2190")]
    [InlineData(Tracking.LastVisited, "b", "b")]
    [InlineData(Tracking.LastVisited, "gone", "Recap")]
    [InlineData(Tracking.LastVisited, "", "Recap")] // nothing visited yet
    [InlineData("a", "b", "a")] // another choice
    [InlineData("", "b", "Recap")]
    public void The_page_last_shown_opens_when_it_is_the_choice(string saved, string last, string expected)
        => Assert.Equal(expected, Tracking.StartPage(saved, last, ["Recap", "a", "b"], "Recap"));

    [Theory]
    [Trait("Spec", "R-921")]
    [Trait("Category", "Adversarial")]
    [InlineData("Zodiac (? / 12)", "Zodiac (12)")]
    [InlineData("Zodiac (3 / 12)", "Zodiac (3 / 12)")]
    [InlineData("Why (?)", "Why (?)")]
    public void Titles_lose_the_unknown_count(string title, string expected)
        => Assert.Equal(expected, Tracking.WithoutCounts([Groupings.Header(title)])[0].Name);

    [Fact]
    [Trait("Spec", "R-921")]
    public void Outfits_keep_what_is_not_a_state()
    {
        Assert.Equal([Text.ColumnOutfit, Text.ColumnPieces], OutfitColumns.For(OutfitColumns.Sets, false).Select(c => c.Heading));
        Assert.Equal(OutfitColumns.Sets, OutfitColumns.For(OutfitColumns.Sets, true));
    }

    [Theory]
    [Trait("Spec", "R-921")]
    [Trait("Category", "Adversarial")]
    [InlineData("3/5", "5")]
    [InlineData("0/0", "0")]
    [InlineData("", "")]
    public void An_outfit_not_followed_only_tells_how_many_pieces(string pieces, string expected)
    {
        var row = OutfitRows.Unfollowed(new SetRow(1, 1, "A", pieces, 2, Core.Outfits.CompletionState.InProgress, WishState.Off));
        Assert.Equal((expected, 0, false, WishState.Off), (row.Pieces, row.ToStore, row.Followed, row.Wish));
    }

    [Fact]
    [Trait("Spec", "R-921")]
    [Trait("Category", "Adversarial")]
    public void Relics_only_tell_how_many_stages()
    {
        var row = new ItemRow(1, 0, "Zodiac", RowStatus.Unknown, "", "") { Steps = [true, false] };
        Assert.Equal([false, false], Tracking.WithoutCounts([row])[0].Steps);
    }

    [Theory]
    [Trait("Spec", "R-921")]
    [Trait("Category", "Adversarial")]
    [InlineData(true)]
    [InlineData(false)]
    public void No_grouping_by_state(bool relics)
    {
        Assert.DoesNotContain(Groupings.State, Groupings.For([], relics, false));
        Assert.Contains(Groupings.State, Groupings.For([], relics, true));
    }

    [Theory]
    [Trait("Spec", "R-924")]
    [Trait("Category", "Adversarial")]
    [InlineData(4, true, new[] { OptionPage.General, OptionPage.Columns })]
    [InlineData(0, true, new[] { OptionPage.General })]
    [InlineData(4, false, new[] { OptionPage.Columns })]
    public void The_settings_of_a_tab(int columns, bool tracking, OptionPage[] expected) => Assert.Equal(expected, OptionPages.Settings(columns, tracking));
}
