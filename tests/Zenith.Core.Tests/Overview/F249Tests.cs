using Zenith.Core.Collectibles;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Overview;

/// <summary>Spec F249: nothing is lost, and nothing is read too early.</summary>
[Trait("Feature", "F249")]
public sealed class F249Tests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "zenith-" + Guid.NewGuid().ToString("N"));
    private readonly KeptFiles files = new();

    private string File1 => Path.Combine(folder, "a.json");

    private string[] Aside => Directory.GetFiles(folder, "*.unreadable");

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static string? Parse(string text) => text.StartsWith("ok", StringComparison.Ordinal) ? text : null;

    [Fact]
    [Trait("Spec", "R-2380")]
    public void A_file_that_was_read_is_written_over()
    {
        Assert.Null(files.Load(File1, Parse));
        Assert.Null(files.Save(File1, "ok 1"));
        Assert.Equal("ok 1", files.Load(File1, Parse));
        Assert.Null(files.Save(File1, "ok 2"));
        Assert.Equal("ok 2", File.ReadAllText(File1));
        Assert.Single(Directory.GetFiles(folder));
    }

    [Fact]
    [Trait("Spec", "R-2380")]
    [Trait("Category", "Adversarial")]
    public void An_unreadable_file_is_set_aside_once()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(File1, "broken");
        Assert.Null(files.Load(File1, Parse));
        Assert.True(files.Unread(File1));
        Assert.Empty(Aside); // nothing moves before there is something to write
        Assert.NotNull(files.Save(File1, "ok 1"));
        Assert.Null(files.Save(File1, "ok 2"));
        Assert.Equal("broken", File.ReadAllText(Assert.Single(Aside)));
        Assert.Equal("ok 2", File.ReadAllText(File1));
    }

    [Fact]
    [Trait("Spec", "R-2380")]
    [Trait("Category", "Adversarial")]
    public void A_file_that_could_not_be_opened_is_set_aside_too()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(File1, "ok old");
        using (new FileStream(File1, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.ThrowsAny<IOException>(() => files.Load(File1, Parse));
        }

        Assert.NotNull(files.Save(File1, "ok new"));
        Assert.Equal("ok old", File.ReadAllText(Assert.Single(Aside)));
    }

    [Fact]
    [Trait("Spec", "R-2381")]
    public void Read_again_once_the_new_zone_is_loaded()
    {
        var zone = new ZoneReading();
        zone.Read(5, true);
        Assert.False(zone.Due(5, true));
        Assert.False(zone.Due(6, false)); // the loading screen
        Assert.True(zone.Due(6, true));
        zone.Read(6, true);
        Assert.False(zone.Due(6, true));
    }

    [Fact]
    [Trait("Spec", "R-2381")]
    [Trait("Category", "Adversarial")]
    public void What_was_read_during_a_loading_screen_is_read_again()
    {
        var zone = new ZoneReading();
        zone.Read(5, true);
        zone.Read(5, false);
        Assert.True(zone.Due(5, true));
    }

    [Fact]
    [Trait("Spec", "R-2382")]
    public void Ready_once_every_step_is_made_for_this_character()
    {
        var warm = new WarmUp(2, 100);
        Assert.False(warm.Ready(0));
        warm.Next(7, 0);
        Assert.False(warm.Ready(7));
        warm.Next(7, 100);
        Assert.False(warm.Ready(7));
        warm.Next(7, 101);
        Assert.True(warm.Ready(7));
        Assert.False(warm.Ready(8));
        warm.Next(0, 102);
        Assert.False(warm.Ready(0));
    }
}
