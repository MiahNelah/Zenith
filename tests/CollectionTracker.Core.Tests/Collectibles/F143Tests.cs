using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F143")]
public sealed class F143Tests
{
    [Property]
    [Trait("Spec", "R-1374")]
    [Trait("Category", "Adversarial")]
    public bool What_stays_at_the_top_never_widens(string? text, uint icon)
        => InfoWidths.Of(false, [new QuestInfoRow((text ?? string.Empty) + new string('a', 90)) { IsHeader = true, Icon = icon }]) == InfoWidths.Slight;
}
