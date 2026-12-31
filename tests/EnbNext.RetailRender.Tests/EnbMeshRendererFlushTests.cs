namespace EnbNext.RetailRender.Tests;

/// <summary>EnbMeshRendererFlush 0097AF40 step for step (0097B220, vt+0x0C 009789E0 / 00979790): the
/// 0097B220 walk, the containers' renders, the decal walk, the rigid containers' delayed passes (vt+0x18) after the
/// decals, and the stream 0 / index buffer unbind.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbMeshRendererFlushTests
{
    private sealed class ProbeDecal(Action onRender) : EnbDecalMeshClass(null, null)
    {
        public override void Render(EnbMeshRenderer renderer) => onRender();
        public override bool DeleteDecal(uint decalId) => false;
        public override int DecalCount() => 0;
        public override uint GetDecalId(int index) => 0;
        public override bool AddDecal(EnbDecalGeneratorClass generator, in EnbOBBoxClass box, EnbProjectedFaceList faces, EnbDX8Wrapper dx8,
            ReadOnlySpan<System.Numerics.Vector3> skinPositions = default) => false;
    }

    private static EnbMeshRenderer Renderer() => new(new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() });

    [Fact]
    public void TheDelayedPassesDrawAfterTheDecals()
    {
        var renderer = Renderer();
        var container = new EnbRigidContainer(0x252, false) { HasDelayedWork = true };
        renderer.FvfGroups.Add(MultiListTestExtensions.ListOf(container));
        bool delayedPendingAtDecal = false;
        renderer.AddDecalToRenderList(new ProbeDecal(() => delayedPendingAtDecal = container.HasDelayedWork));
        RetailCallerFlush.Flush(renderer);
        Assert.True(delayedPendingAtDecal);
        Assert.False(container.HasDelayedWork);
        Assert.Null(container.DelayedPassHead);
        Assert.Null(renderer.VisibleDecals);
    }

    [Fact]
    public void TheEndUnbindsStreamZeroAndTheIndexBuffer()
    {
        var renderer = Renderer();
        var dx8 = renderer.Dx8;
        var vb = EnbVertexBufferClass.CreateSorting(4);
        var ib = EnbIndexBufferClass.CreateSorting(6);
        dx8.SetVertexBuffer(vb, 0);
        dx8.SetIndexBuffer(ib, 3);
        RetailCallerFlush.Flush(renderer);
        Assert.Null(dx8.StreamClass(0));
        Assert.Null(dx8.IndexClass);
        Assert.Equal((0, 1), (vb.EngineRefs, vb.RefCount));
        Assert.Equal(EnbDX8Wrapper.NoBufferMode, dx8.StreamMode(0));
    }

    [Fact]
    public void TheVt0CWalkRunsOnlyOnTheUnwrittenFrameAndChangesNothing()
    {
        int saved = EnbWW3D.FrameCount;
        try
        {
            var renderer = Renderer();
            var rigid = new EnbRigidContainer(0x252, false);
            renderer.FvfGroups.Add(MultiListTestExtensions.ListOf(rigid));
            Assert.Equal(0, renderer.Dat00C07650);
            EnbWW3D.FrameCount = 0;
            RetailCallerFlush.Flush(renderer);
            EnbWW3D.FrameCount = 5;
            RetailCallerFlush.Flush(renderer);
            Assert.False(rigid.HasWork);
        }
        finally
        {
            EnbWW3D.FrameCount = saved;
        }
    }
}
