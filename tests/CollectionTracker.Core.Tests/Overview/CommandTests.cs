using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F42")]
public sealed class CommandTests
{
    [Theory]
    [InlineData("", CommandTarget.Window)]
    [InlineData("native", CommandTarget.Window)]
    [InlineData("config", CommandTarget.Settings)]
    [InlineData("  CONFIG ", CommandTarget.Settings)]
    [Trait("Spec", "R-451")]
    public void Arguments_choose_the_page(string argument, CommandTarget expected)
        => Assert.Equal(expected, Commands.Resolve(argument));

    [Property]
    [Trait("Spec", "R-451")]
    public bool Only_config_opens_the_settings(string argument)
        => (Commands.Resolve(argument) == CommandTarget.Settings) == string.Equals(argument?.Trim(), "config", StringComparison.OrdinalIgnoreCase);
}

[Trait("Feature", "F42")]
[Trait("Category", "Adversarial")]
public sealed class CommandAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-451")]
    public void Null_opens_the_window() => Assert.Equal(CommandTarget.Window, Commands.Resolve(null));

    [Fact]
    [Trait("Spec", "R-451")]
    public void Unknown_argument_opens_the_window() => Assert.Equal(CommandTarget.Window, Commands.Resolve("imgui"));

    [Fact]
    [Trait("Spec", "R-451")]
    public void A_longer_word_is_not_config() => Assert.Equal(CommandTarget.Window, Commands.Resolve("configuration"));

    [Fact]
    [Trait("Spec", "R-451")]
    public void Config_with_more_words_is_not_config() => Assert.Equal(CommandTarget.Window, Commands.Resolve("config native"));

    [Fact]
    [Trait("Spec", "R-451")]
    public void Tabs_and_newlines_are_trimmed() => Assert.Equal(CommandTarget.Settings, Commands.Resolve("\tconfig\n"));

    [Fact]
    [Trait("Spec", "R-451")]
    public void Whitespace_only_opens_the_window() => Assert.Equal(CommandTarget.Window, Commands.Resolve("   "));
}
