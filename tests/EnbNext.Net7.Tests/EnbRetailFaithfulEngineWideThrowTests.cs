namespace EnbNext.Net7.Tests;

/// <summary>The other Engine throws of the wider grep, ported as retail behaves. The effect hash node's vt+0(1) (00B0005C
/// slot 0 -> 006ECBF0: the destructor 006ECB20 unlinks a node with both links, then the free; decompile); the client's
/// +0x1148 SplineDatabase is never null (ClientBaseCtor 00726100 builds and loads it); the Next-registry, AuxData and
/// single-line editor throws are placeholders naming their open chunks.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbRetailFaithfulEngineWideThrowTests
{
    [Fact]
    public void AFlag20NodeRemovedRunsTheBaseDestructorWhichUnlinksIt()
    {
        var hash = new EnbSClientEffectHash();
        var a = new EnbEffectBase(null, 4, 0, 0, 0);
        a.Record = a;
        var b = new EnbEffectBase(null, 9, 0, 0, 0);
        b.Record = b;
        hash.Link(a);
        hash.Link(b);
        a.HashFlags |= 0x20;
        hash.Remove(4);
        Assert.Null(a.Next);
        Assert.Null(a.Prev);
        Assert.Equal(1, hash.Count);
        Assert.Null(hash.Find(4));
        Assert.Same(b, hash.Find(9));
        // The list walks from the head to the tail without the removed node.
        int n = 0;
        for (var node = hash.Head.Next!; node != hash.Tail; node = node.Next!) { Assert.NotSame(a, node); n++; }
        Assert.Equal(1, n);
    }

    [Fact]
    public void AnUnlinkedNodeIsLeftAsItIs()
    {
        var a = new EnbEffectBase(null, 4, 0, 0, 0);
        var head = new EnbEffectHashNode();
        a.Prev = head;
        a.Next = null;
        a.HashFlags = 0x20;
        var hash = new EnbSClientEffectHash();
        // 006ECB20 unlinks only with both +4 and +8 set.
        typeof(EnbEffectHashNode).GetMethod("DeleteFromHash", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .Invoke(a, null);
        Assert.Same(head, a.Prev);
        Assert.Null(a.Next);
        Assert.Equal(0, hash.Count);
    }
}
