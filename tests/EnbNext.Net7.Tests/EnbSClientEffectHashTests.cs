using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>The SClient effect hash (00727780 insert part, 00727AD0, 007278F0, 00735D50).</summary>
public sealed class EnbSClientEffectHashTests
{
    // The retail constructor 006E6710 leaves the node flags at 4.
    private static EnbEffectBase Effect(uint id)
    {
        var e = new EnbEffectBase(null, id, 0, 0, 0);
        e.Record = e;
        return e;
    }

    // The list order from the head to the tail.
    private static List<EnbEffectHashNode> Walk(EnbSClientEffectHash hash)
    {
        var list = new List<EnbEffectHashNode>();
        for (var n = hash.Head.Next!; n != hash.Tail; n = n.Next!) list.Add(n);
        return list;
    }

    [Fact]
    public void AnEmptyBucketLinksAfterTheHeadAsFirstAndLast()
    {
        var hash = new EnbSClientEffectHash();
        var a = Effect(5);
        a.HashFlags = 0x100;
        hash.Link(a);
        Assert.Equal(5u, a.Key);
        Assert.Equal(0x100u | 0x58u | 3u, a.HashFlags);
        Assert.Same(a, hash.Buckets[5]);
        Assert.Equal(1, hash.Count);
        Assert.Equal(1, hash.UsedBuckets);
        Assert.Same(hash.Head, a.Prev);
        Assert.Same(hash.Tail, a.Next);
        Assert.Same(a, hash.Find(5));
        Assert.Null(hash.Find(5 + 0x101));
        Assert.Null(hash.Find(6));
    }

    [Fact]
    public void ACollidingIdLinksAfterTheBucketsFirstAndTakesTheLastFlag()
    {
        var hash = new EnbSClientEffectHash();
        var a = Effect(7);
        var other = Effect(9);
        var b = Effect(7 + 0x101);
        var c = Effect(7 + 0x202);
        hash.Link(a);
        hash.Link(other);
        hash.Link(b);
        hash.Link(c);
        // Bucket 7 is a, then c, then b (each insert goes right after the first); other was linked after the head.
        Assert.Equal([other, a, c, b], Walk(hash));
        Assert.Equal(4u | 0x58u | 1u, a.HashFlags);
        Assert.Equal(4u | 0x58u, c.HashFlags);
        Assert.Equal(4u | 0x58u | 2u, b.HashFlags);
        Assert.Equal(4, hash.Count);
        Assert.Equal(2, hash.UsedBuckets);
        Assert.Same(b, hash.Find(7 + 0x101));
        Assert.Same(c, hash.Find(7 + 0x202));
        Assert.Null(hash.Find(7 + 0x303));
    }

    [Fact]
    public void RemovingTheFirstHandsTheBucketToTheNextAndClearsInsertFlags()
    {
        var hash = new EnbSClientEffectHash();
        var a = Effect(7);
        var b = Effect(7 + 0x101);
        hash.Link(a);
        hash.Link(b);
        Assert.Same(a, hash.Remove(7));
        Assert.Same(b, hash.Buckets[7]);
        Assert.Equal(4u | 0x58u | 1u | 2u, b.HashFlags);
        Assert.Equal(4u | 0x40u, a.HashFlags);
        Assert.Null(a.Next);
        Assert.Null(a.Prev);
        Assert.Equal([b], Walk(hash));
        Assert.Equal(1, hash.Count);
        Assert.Equal(1, hash.UsedBuckets);
        Assert.Same(b, hash.Remove(7 + 0x101));
        Assert.Null(hash.Buckets[7]);
        Assert.Equal(0, hash.UsedBuckets);
        Assert.Equal(0, hash.Count);
        Assert.Same(hash.Tail, hash.Head.Next);
        Assert.Null(hash.Remove(7));
    }

    [Fact]
    public void RemovingTheLastMovesItsFlagBackAndEveryNodeOfTheIdGoes()
    {
        var hash = new EnbSClientEffectHash();
        var a = Effect(3);
        var b = Effect(3 + 0x101);
        var dup1 = Effect(3 + 0x202);
        var dup2 = Effect(3 + 0x202);
        hash.Link(a);
        hash.Link(b);
        Assert.Same(b, hash.Remove(3 + 0x101));
        Assert.Equal(4u | 0x58u | 3u, a.HashFlags);
        hash.Link(dup1);
        hash.Link(dup2);
        Assert.Equal(3, hash.Count);
        Assert.Same(dup1, hash.Remove(3 + 0x202));
        Assert.Equal(1, hash.Count);
        Assert.Equal([a], Walk(hash));
        Assert.Equal(4u | 0x58u | 3u, a.HashFlags);
    }

    [Fact]
    public void ADeleteFlaggedNodeIsDeletedNotUnlinked()
    {
        var hash = new EnbSClientEffectHash();
        var a = new Deleting { Id = 4 };
        a.Record = a;
        hash.Link(a);
        a.HashFlags |= 0x20;
        hash.Remove(4);
        Assert.Equal(1, a.Deletes);
        Assert.NotNull(a.Next);
    }

    private sealed class Deleting() : EnbEffectBase(null, 0, 0, 0, 0)
    {
        public int Deletes;
        protected internal override void DeleteFromHash() => Deletes++;
    }

    private sealed class Client(EnbSClientEffectHash hash) : IEnbGameObjectClient
    {
        public EnbClientGameObject? FindObject(uint id) => null;
        public void RemoveGameObjectAndNotify(uint id) { }
        public IEnbMainViewSClient? GetSClient() => null;
        public uint Id112C => 0;
        public uint Time10BC => 100;
        public float ZMin10D4 => 0;
        public float ZMax10D8 => 0;
        public float XMin10DC => 0;
        public float YMin10E0 => 0;
        public float XMax10E4 => 0;
        public float YMax10E8 => 0;
        public EnbEffectBase? FindLiveEffectById(uint id) => hash.Find(id);
    }

    [Fact]
    public void TheRemovePacketMarksAFoundTreeAndIsHandledEitherWay()
    {
        var hash = new EnbSClientEffectHash();
        var client = new Client(hash);
        var a = Effect(11);
        a.Client = client;
        a.StartTime = 40;
        hash.Link(a);
        Assert.True(EnbSClientEffectHash.ProcessRemoveEffectPacket(client, 11));
        Assert.Equal(4u, a.Flags & 4);
        Assert.Equal(60u, a.Duration);
        Assert.True(EnbSClientEffectHash.ProcessRemoveEffectPacket(client, 12));
    }
}
