using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The PassEffect's vt+0x18 006EDC00, 006F3BC0, and the game object's render hook list (006BB8E0, 006BBA20,
/// 006BB7E0, 006BB8B0, 006F3770 / 00701240).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbPassEffectActivateTests : IDisposable
{
    private readonly Action<uint, uint, int>? _savedFail = EnbClientGameObject.ReportFailIfTriggered;

    public void Dispose() => EnbClientGameObject.ReportFailIfTriggered = _savedFail;

    private sealed class Robj : EnbRenderObjClass
    {
        public EnbAABoxClass B;
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Robj();
        public override ref readonly EnbAABoxClass GetBoundingBox() => ref B;
    }

    private sealed class Client : IEnbGameObjectClient
    {
        public EnbClientGameObject? FindObject(uint id) => null;
        public void RemoveGameObjectAndNotify(uint id) { }
        public IEnbMainViewSClient? GetSClient() => null;
        public EnbEffectBase? FindLiveEffectById(uint id) => null;
        public uint Id112C => 0;
        public uint Time10BC { get; init; } = 1234;
        public float ZMin10D4 { get; init; } = -1000f;
        public float ZMax10D8 { get; init; } = 1000f;
        public float XMin10DC { get; init; } = -1000f;
        public float YMin10E0 { get; init; } = -1000f;
        public float XMax10E4 { get; init; } = 1000f;
        public float YMax10E8 { get; init; } = 1000f;
    }

    private sealed class Resets : EnbTextureMapperClass
    {
        public int Count;
        public Resets() : base(0) { }
        public override EnbTextureMapperClass Clone() => new Resets();
        public override void Reset(uint now) => Count++;
        public override Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8) => Matrix4x4.Identity;
    }

    private static EnbMaterialPassClass Pass(EnbVertexMaterialClass material)
    {
        var pass = new EnbMaterialPassClass();
        pass.SetMaterial(material);
        return pass;
    }

    private static (EnbPassEffect E, Robj R, EnbClientGameObject Go) Make(uint flags, Vector2 s0, Vector2 s1, Vector3 extent)
    {
        var pass = Pass(new EnbVertexMaterialClass());
        var e = new EnbPassEffect(null, 1, 0, 100, 0, pass, true, true);
        pass.ReleaseRef();
        e.Flags |= flags;
        e.SetStageScale(s0, 0);
        e.SetStageScale(s1, 1);
        var r = new Robj();
        r.B.Extent = extent;
        var go = new EnbClientGameObject { Client = new Client() };
        using (EnbTestJets.Make()) go.SetRenderObj(r, -1, 1f);
        r.ReleaseRef();
        e.Source = go;
        return (e, r, go);
    }

    private static Matrix4x4 Expected(float x, float y)
    {
        var m = Matrix4x4.Identity;
        m.M11 = 2f / (x - -x);
        m.M14 = -((-x + x) / (x - -x));
        m.M22 = 2f / (y - -y);
        m.M24 = -((-y + y) / (y - -y));
        m.M33 = BitConverter.UInt32BitsToSingle(0xC00E38E4u);
        m.M34 = BitConverter.UInt32BitsToSingle(0xBF9C71C7u);
        return m;
    }

    [Fact]
    public void WorldBoxAndCylinderScalesBuildTheTwoProjections()
    {
        // Stage 0: WorldScale (bit 13): x = y = 3 * 0.5. Stage 1: BoxScale (bit 18) with axis Z (bit 16): x = s.x * e.y,
        // y = s.y * e.x.
        var (e, r, _) = Make(0x2000u | 0x40000u | 0x10000u | 0x200u, new Vector2(3f, 9f), new Vector2(0.5f, 0.25f),
            new Vector3(2f, 4f, 8f));
        int passRefs = e.Pass!.RefCount;
        e.Activate();
        Assert.Equal(Expected(1.5f, 1.5f), e.Projection0);
        Assert.Equal(Expected(2f, 0.5f), e.Projection1);
        // -((-x + x) / d) is -0.0f for a positive width.
        Assert.Equal(0x80000000u, BitConverter.SingleToUInt32Bits(e.Projection0.M14));
        var hook = Assert.IsType<EnbGameObjectRenderHook>(r.Hook);
        Assert.Equal(1, hook.Count);
        Assert.Same(e.Pass, hook.Head.Next.Pass);
        Assert.True(hook.Head.Next.HideBase);
        Assert.Equal(passRefs + 1, e.Pass.RefCount);
        // 006F3BC0's reference is released again: the game object's own remains.
        Assert.Equal(1, r.RefCount);
    }

    [Fact]
    public void TheCylinderRadiusIsTheFloatSqrtOfTheFloatSum()
    {
        // No scale bits: the cylinder. Stage 0 axis Y (bit 11): sqrt(e.z^2 + e.x^2) * s.x; stage 1 no axis: sqrt(e.z^2 +
        // e.y^2) * s.x.
        var (e, _, _) = Make(0x800u, new Vector2(2f, 7f), new Vector2(1f, 7f), new Vector3(3f, 0.1f, 4f));
        e.Activate();
        Assert.Equal(Expected(10f, 10f), e.Projection0);
        float a = 4f * 4f, b = 0.1f * 0.1f;
        float r1 = MathF.Sqrt(a + b);
        Assert.Equal(Expected(r1, r1), e.Projection1);
    }

    [Fact]
    public void ResetMappersResetsEveryStageMapperAndNoHookReports()
    {
        var material = new EnbVertexMaterialClass();
        var m3 = new Resets();
        material.Mappers[3] = m3;
        var pass = Pass(material);
        var e = new EnbPassEffect(null, 1, 0, 100, 0, pass, false, false) { Flags = 0x400u };
        int reported = 0;
        EnbClientGameObject.ReportFailIfTriggered = (x, f, l) => reported = l;
        e.Activate();
        Assert.Equal(1, m3.Count);
        // A source whose render object has no hook: 0x59, the reference given back.
        var r = new Robj();
        var go = new EnbClientGameObject { Client = new Client() };
        using (EnbTestJets.Make()) go.SetRenderObj(r, -1, 1f);
        r.Hook = null;
        e.Source = go;
        int refs = r.RefCount;
        e.Activate();
        Assert.Equal(0x59, reported);
        Assert.Equal(refs, r.RefCount);
        Assert.Equal(2, m3.Count);
    }

    [Fact]
    public void AnEffectThatBeginsAgainMakesNothing()
    {
        var (e, r, _) = Make(0x2000u | 0x40000u | 0x200u | 0x400u, new Vector2(3f, 9f), new Vector2(0.5f, 0.25f), new Vector3(2f, 4f, 8f));
        var hook = (EnbGameObjectRenderHook)r.Hook!;
        void Turn(int effects)
        {
            for (int i = 0; i < effects; i++) e.Activate();
            Assert.True(hook.Count == effects);
            for (int i = 0; i < effects; i++) hook.RemovePass(e.Pass);
            Assert.True(hook.Count == 0 && ReferenceEquals(hook.Head.Next, hook.Head) && ReferenceEquals(hook.Head.Prev, hook.Head));
        }
        int refs = e.Pass!.RefCount;
        Turn(3);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) Turn(3);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        Assert.Equal(refs, e.Pass.RefCount);
        // A hook that ends gives its nodes back too, and each is taken once.
        for (int i = 0; i < 3; i++) e.Activate();
        hook.Delete();
        var other = new EnbGameObjectRenderHook();
        before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 3; i++) other.AddPass(e.Pass, i == 1);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        other.AddPass(e.Pass, false);           // there is none left
        List<EnbRenderHookPassNode> nodes = [];
        for (var node = other.Head.Next; node != other.Head; node = node.Next) nodes.Add(node);
        Assert.Equal((4, 4), (nodes.Count, nodes.Distinct().Count()));
        Assert.Equal([false, true, false, false], nodes.Select(n => n.HideBase));
        other.Delete();
    }

    [Fact]
    public void TheHookListAddsAtTheEndRemovesBySameAndPushesTheFirstPass()
    {
        var hook = new EnbGameObjectRenderHook();
        var p1 = new EnbMaterialPassClass();
        var p2 = new EnbMaterialPassClass();
        hook.AddPass(p1, false);
        hook.AddPass(p2, true);
        Assert.Equal((2, 2, 2), (hook.Count, p1.RefCount, p2.RefCount));
        Assert.Same(p1, hook.Head.Next.Pass);
        Assert.Same(p2, hook.Head.Prev.Pass);
        var rinfo = new EnbRenderInfoClass(null!);
        Assert.True(hook.PreRender(new Robj(), ref rinfo));
        Assert.Equal((1, 0u), (rinfo.PassCount, rinfo.CurrentOverrideFlags()));
        Assert.Same(p1, rinfo.Passes[0]);
        hook.PostRender(new Robj(), ref rinfo);
        Assert.Equal((0, 0), (rinfo.PassCount, rinfo.OverrideDepth));
        hook.RemovePass(p1);
        Assert.Equal((1, 1), (hook.Count, p1.RefCount));
        hook.RemovePass(p1);
        Assert.Equal(1, hook.Count);
        rinfo = new EnbRenderInfoClass(null!);
        // The first is now p2 with the hide byte: flags | 4; its shader has no blend bits, so it renders.
        Assert.True(hook.PreRender(new Robj(), ref rinfo));
        Assert.Equal(4u, rinfo.CurrentOverrideFlags());
        hook.Delete();
        // The list's reference released; the render info still holds the one 00930FD0 took.
        Assert.Equal((0, 2), (hook.Count, p2.RefCount));
    }
}
