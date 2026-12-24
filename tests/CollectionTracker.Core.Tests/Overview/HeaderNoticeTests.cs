using CollectionTracker.Core.Overview;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F38")]
public sealed class HeaderNoticeTests
{
    [Fact]
    [Trait("Spec", "R-390")]
    public void Warnings_leave_the_header_for_the_panel()
    {
        Notice[] notices = [new("excluded", false), new("open the window", true), new("not read", true)];
        Assert.Equal(["excluded"], DisplayRows.HeaderNotices(notices).Select(n => n.Text));
        Assert.Equal(["open the window", "not read"], DisplayRows.Warnings(notices));
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-390")]
    public void No_warning_no_panel()
        => Assert.Empty(DisplayRows.Warnings([new Notice("x", false)]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-390")]
    public void Only_warnings_leave_an_empty_header()
        => Assert.Empty(DisplayRows.HeaderNotices([new Notice("x", true)]));
}
