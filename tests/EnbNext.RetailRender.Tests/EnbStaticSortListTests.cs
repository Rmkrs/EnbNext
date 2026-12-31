namespace EnbNext.RetailRender.Tests;

public sealed class EnbStaticSortListTests
{
    private sealed class Hook(List<string> log, bool render) : IEnbRenderHook
    {
        public bool PreRender(EnbRenderObjClass obj, ref EnbRenderInfoClass rinfo) { log.Add("PreRender"); return render; }
        public void PostRender(EnbRenderObjClass obj, ref EnbRenderInfoClass rinfo) => log.Add("PostRender");
        public void Delete() => log.Add("Delete");
    }

    private static EnbRenderInfoClass Info() => new(new EnbCameraClass());
    private static EnbMeshRenderer Renderer() => new(new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() });

    [Fact]
    public void ANewListHasItsConstructorValues()
    {
        var list = new EnbStaticSortList();
        Assert.Equal((1u, 0x20u, 33), (list.MinLevel, list.MaxLevel, list.Buckets.Length));
        Assert.All(list.Buckets, b => Assert.True(b.IsEmpty));
    }

    [Fact]
    public void HighBucketsRenderFirstNewestFirst()
    {
        var log = new List<string>();
        var list = new EnbStaticSortList();
        var a = new RecordingHLodMember("A") { Log = log };
        var b = new RecordingHLodMember("B") { Log = log };
        var c = new RecordingHLodMember("C") { Log = log };
        var z = new RecordingHLodMember("Z") { Log = log };
        list.Buckets[1].AddHead(a);
        list.Buckets[32].AddHead(b);
        list.Buckets[32].AddHead(c);
        list.Buckets[0].AddHead(z);
        var ri36_32 = Info();
        list.RenderBuckets(ref ri36_32, Renderer());
        Assert.Equal(["Render C", "Render B", "Render A"], log);
        Assert.All(list.Buckets.Skip(1), b => Assert.True(b.IsEmpty));
        Assert.Equal([z], list.Buckets[0].Items());
        Assert.Equal((0, 0, 0, 1), (a.RefCount, b.RefCount, c.RefCount, z.RefCount));
    }

    [Fact]
    public void TheHookPathMatchesTheScene()
    {
        var log = new List<string>();
        var list = new EnbStaticSortList();
        var a = new RecordingHLodMember("A") { Log = log, Hook = new Hook(log, false) };
        var b = new RecordingHLodMember("B") { Log = log, Hook = new Hook(log, true) };
        list.Buckets[3].AddHead(a);
        list.Buckets[5].AddHead(b);
        var ri52_32 = Info();
        list.RenderBuckets(ref ri52_32, Renderer());
        // Each object is released after its render; the bucket held the only reference, so its destructor deletes the hook.
        Assert.Equal(["PreRender", "Render B", "PostRender", "Delete", "PreRender", "PostRender", "Delete"], log);
    }
}
