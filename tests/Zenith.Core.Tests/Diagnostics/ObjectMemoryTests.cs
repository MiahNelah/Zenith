using Zenith.Core.Diagnostics;
using FsCheck.Xunit;

namespace Zenith.Core.Tests.Diagnostics;

[Trait("Feature", "F163")]
public sealed class ObjectMemoryTests
{
    private const long Kilo = 1024;

    private sealed class Node
    {
        public Node? Next { get; set; }

        public object? Load { get; set; }
    }

    private readonly record struct Pair(int Number, byte[]? Load);

    private class Parent(byte[] load)
    {
        private readonly byte[] hidden = load;

        public int Length => hidden.Length;
    }

    private sealed class Child(byte[] load) : Parent(load);

    private static ObjectMemory Of(params object?[] roots) => ObjectMemory.Measure(roots, type => type.Assembly == typeof(ObjectMemoryTests).Assembly, TestContext.Current.CancellationToken);

    [Fact]
    [Trait("Spec", "R-1532")]
    public void It_counts_what_is_held()
    {
        var measured = Of(new Node { Load = new byte[100 * Kilo] });
        Assert.Equal(2, measured.Objects);
        Assert.InRange(measured.Bytes, 100 * Kilo, (100 * Kilo) + 100);
    }

    [Fact]
    [Trait("Spec", "R-1532")]
    [Trait("Category", "Adversarial")]
    public void It_is_close_to_what_dotnet_gives()
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        var made = Enumerable.Range(0, 20_000).ToDictionary(i => i, i => new Node { Load = i.ToString("D9", System.Globalization.CultureInfo.InvariantCulture) });
        made.TrimExcess(); // what it let go of while it grew is not held
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.InRange(Of(made).Bytes, allocated / 3, allocated);
        Assert.InRange(Of(made).Bytes, 20_000 * (32 + 40 + 24), 20_000 * (32 + 40 + 24 + 16)); // a node, its text, its entry
    }

    [Fact]
    [Trait("Spec", "I-1530")]
    [Trait("Category", "Adversarial")]
    public void A_loop_ends_and_each_is_counted_once()
    {
        var (one, other) = (new Node(), new Node());
        (one.Next, other.Next) = (other, one);
        one.Load = other.Load = new byte[10 * Kilo];
        Assert.Equal(3, Of(one, other, one, null).Objects);
        Assert.InRange(Of(one, other).Bytes, 10 * Kilo, 11 * Kilo);
    }

    [Fact]
    [Trait("Spec", "I-1530")]
    [Trait("Category", "Adversarial")]
    public void A_very_long_chain_does_not_overflow()
    {
        Node? last = null;
        for (var i = 0; i < 200_000; i++)
        {
            last = new Node { Next = last };
        }

        Assert.Equal(200_000, Of(last).Objects);
    }

    [Fact]
    [Trait("Spec", "R-1532")]
    [Trait("Category", "Adversarial")]
    public void What_is_in_structures_and_parents_is_found()
    {
        Assert.InRange(Of(new[] { new Pair(1, new byte[10 * Kilo]), new Pair(2, null) }).Bytes, 10 * Kilo, 11 * Kilo);
        Assert.InRange(Of(new Child(new byte[10 * Kilo])).Bytes, 10 * Kilo, 11 * Kilo); // a private field of its parent
        Assert.InRange(Of(new byte[2, 5 * Kilo]).Bytes, 10 * Kilo, 11 * Kilo);
        Assert.InRange(Of((Func<int>)new Child(new byte[10 * Kilo]).GetHashCode).Bytes, 10 * Kilo, 11 * Kilo);
    }

    [Fact]
    [Trait("Spec", "I-1530")]
    [Trait("Category", "Adversarial")]
    public void What_belongs_to_others_is_left_out()
    {
        var foreign = new Xunit.TheoryData<byte[]>(new byte[50 * Kilo]);
        Assert.InRange(Of(new Node { Load = foreign }).Bytes, 1, Kilo);
        Assert.InRange(Of(new Node { Load = typeof(string) }, new Node { Load = Thread.CurrentThread }, new Node { Load = new WeakReference(new byte[50 * Kilo]) }).Bytes, 1, Kilo);
        Assert.Equal(0, Of(foreign).Objects);
    }

    [Fact]
    [Trait("Spec", "I-1530")]
    [Trait("Category", "Adversarial")]
    public void It_can_be_stopped()
        => Assert.Throws<OperationCanceledException>(() => ObjectMemory.Measure([new Node()], _ => true, new CancellationToken(true)));

    [Property]
    [Trait("Spec", "R-1532")]
    [Trait("Category", "Adversarial")]
    public bool More_objects_are_never_told_as_less(byte[][] loads)
    {
        var all = (loads ?? []).Select(l => (object)new Node { Load = l }).ToArray();
        return all.Length == 0 || Of(all).Bytes >= Of(all[1..]).Bytes + 32;
    }
}
