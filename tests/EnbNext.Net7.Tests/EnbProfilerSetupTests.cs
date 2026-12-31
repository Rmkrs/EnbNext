using EnbNext.Engine;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The profile manager's Reset 009EAB50, the recursive reset 009EA7E0, the node Return 009EA850, the iterator
/// make / free 009EADC0 / 009EADF0 and the root's name from its static constructor 009EA8C0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbProfilerSetupTests : IDisposable
{
    private readonly Func<long> _savedStamp = EnbProfileManager.ReadTimeStamp;
    private readonly Func<int> _savedThread = EnbProfileManager.ReadThreadId;
    private readonly double _savedPeriod = EnbProfileManager.TickPeriod;
    private readonly EnbProfileNode? _savedChild = EnbProfileManager.Root.Child;
    private readonly EnbProfileNode? _savedSibling = EnbProfileManager.Root.Sibling;

    private readonly EnbProfileRegistryScope _registry = new();

    public void Dispose()
    {
        _registry.Dispose();
        EnbProfileManager.ReadTimeStamp = _savedStamp;
        EnbProfileManager.ReadThreadId = _savedThread;
        EnbProfileManager.TickPeriod = _savedPeriod;
        EnbProfileManager.Root.Child = _savedChild;
        EnbProfileManager.Root.Sibling = _savedSibling;
    }

    [Fact]
    public void TheRootIsNamedRoot()
    {
        Assert.Equal("Root"u8.ToArray(), EnbProfileManager.Root.Name);
    }

    [Fact]
    public void ResetClearsTheTreeTheFrameCountAndStampsTheThreadAndTime()
    {
        var grandChild = new EnbProfileNode("g"u8.ToArray(), null) { TotalCalls = 3, TotalTime = 3f };
        var child = new EnbProfileNode("c"u8.ToArray(), null) { TotalCalls = 1, TotalTime = 1f, Child = grandChild };
        var next = new EnbProfileNode("n"u8.ToArray(), null) { TotalCalls = 2, TotalTime = 2f, StartTime = 9, RecursionCounter = 4 };
        child.Sibling = next;
        var root = EnbProfileManager.Root;
        root.Child = child;
        root.Sibling = null;
        root.TotalCalls = 5;
        root.TotalTime = 5f;
        EnbProfileManager.FrameCounter = 7;
        EnbProfileManager.ReadTimeStamp = () => 1234;
        EnbProfileManager.ReadThreadId = () => 42;
        EnbProfileManager.Reset();
        Assert.Equal(42, EnbProfileManager.ThreadId);
        Assert.Equal(1234, EnbProfileManager.ResetTime);
        Assert.Equal(0, EnbProfileManager.FrameCounter);
        foreach (var n in new[] { root, child, grandChild, next })
        {
            Assert.Equal(0, n.TotalCalls);
            Assert.Equal(0f, n.TotalTime);
        }
        // Only +4 / +8 are reset.
        Assert.Equal(9, next.StartTime);
        Assert.Equal(4, next.RecursionCounter);
    }

    [Fact]
    public void ReturnAddsTheElapsedTimeOnlyWhenTheRecursionEndsWithCalls()
    {
        EnbProfileManager.TickPeriod = 0.5;
        EnbProfileManager.ReadTimeStamp = () => 110;
        var node = new EnbProfileNode(null, null) { TotalCalls = 1, TotalTime = 1f, StartTime = 100, RecursionCounter = 2 };
        Assert.False(node.Return());
        Assert.Equal(1f, node.TotalTime);
        Assert.True(node.Return());
        Assert.Equal(6f, node.TotalTime);
        var idle = new EnbProfileNode(null, null) { TotalCalls = 0, TotalTime = 1f, StartTime = 100, RecursionCounter = 1 };
        Assert.True(idle.Return());
        Assert.Equal(1f, idle.TotalTime);
    }

    [Fact]
    public void TheIteratorStartsAtTheRootsFirstChild()
    {
        var child = new EnbProfileNode("c"u8.ToArray(), null);
        EnbProfileManager.Root.Child = child;
        var it = EnbProfileManager.GetIterator();
        Assert.Same(EnbProfileManager.Root, it.Parent);
        Assert.Same(child, it.Current);
        EnbProfileManager.ReleaseIterator(it);
    }
}
