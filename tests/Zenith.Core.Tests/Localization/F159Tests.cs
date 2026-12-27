using Zenith.Core.Collectibles;
using Zenith.Core.Localization;

namespace Zenith.Core.Tests.Localization;

[Trait("Feature", "F159")]
public sealed class F159Tests
{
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
}
