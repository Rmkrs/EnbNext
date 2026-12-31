namespace EnbNext.RetailRender.Tests;

/// <summary>EnbMeshRendererFlush 0097AF40's +0x04 gate (0097AF62..0097AF7B): with 00C07634 (EnbWW3D.CurrentCamera) 0 the flush
/// returns at once: no container renders, the decal list stays, nothing unbinds.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbMeshRendererFlushGateTests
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
    public void WithoutACameraFlushReturnsAtOnce()
    {
        var saved = EnbWW3D.CurrentCamera;
        try
        {
            EnbWW3D.CurrentCamera = null;
            var renderer = Renderer();
            var dx8 = renderer.Dx8;
            var container = new EnbRigidContainer(0x252, false) { HasDelayedWork = true };
            renderer.FvfGroups.Add(MultiListTestExtensions.ListOf(container));
            bool rendered = false;
            var decal = new ProbeDecal(() => rendered = true);
            renderer.AddDecalToRenderList(decal);
            var vb = EnbVertexBufferClass.CreateSorting(4);
            dx8.SetVertexBuffer(vb, 0);
            renderer.Flush();
            Assert.False(rendered);
            Assert.Same(decal, renderer.VisibleDecals);
            Assert.True(container.HasDelayedWork);
            Assert.Same(vb, dx8.StreamClass(0));
        }
        finally
        {
            EnbWW3D.CurrentCamera = saved;
        }
    }

    [Fact]
    public void WithTheCameraStoredFlushRuns()
    {
        var saved = EnbWW3D.CurrentCamera;
        try
        {
            EnbWW3D.CurrentCamera = new EnbCameraClass();
            var renderer = Renderer();
            bool rendered = false;
            renderer.AddDecalToRenderList(new ProbeDecal(() => rendered = true));
            renderer.Flush();
            Assert.True(rendered);
            Assert.Null(renderer.VisibleDecals);
            Assert.Null(renderer.Dx8.StreamClass(0));
        }
        finally
        {
            EnbWW3D.CurrentCamera = saved;
        }
    }
}
