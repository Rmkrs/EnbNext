namespace EnbNext.Net7.Tests;

/// <summary>SClientProcessPackets 007427C0's render step and 00443020.</summary>
public sealed class EnbSClientStallViewTests
{
    private sealed class Link(object? back) : IEnbBackLinked { public object? Field4 { get; } = back; }

    private sealed class View(bool byte68) : IEnbStallView
    {
        public readonly List<bool> Calls = [];
        public bool Byte68 { get; } = byte68;
        public int Render(bool flag) { Calls.Add(flag); return 0; }
    }

    [Fact]
    public void HeldBackIsTheBackPointerTest()
    {
        var o = new object();
        Assert.False(EnbSClientViewDispatch.HeldBack(o, null));
        Assert.False(EnbSClientViewDispatch.HeldBack(o, new Link(new object())));
        Assert.True(EnbSClientViewDispatch.HeldBack(o, new Link(o)));
    }
}
