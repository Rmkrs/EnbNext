using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The decal step of Mesh Render 0093F390 (0093F5A3..0093F5F5): Transform_To_View_Space 00944D20, the rejection
/// distance DAT_00BB9648, the visible-decal list 0097B0E0 and its walk in Flush 0097AF40.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbMeshDecalTests
{
    /// <summary>A decal mesh that records its vt+0x08 renders.</summary>
    public sealed class RecordingDecalMesh(List<EnbDecalMeshClass> log) : EnbDecalMeshClass(null, null)
    {
        public override void Render(EnbMeshRenderer renderer) => log.Add(this);
        public override int DecalCount() => 0;
        public override bool DeleteDecal(uint decalId) => false;
        public override uint GetDecalId(int index) => 0;
        public override bool AddDecal(EnbDecalGeneratorClass generator, in EnbOBBoxClass box, EnbProjectedFaceList faces, EnbDX8Wrapper dx8,
            ReadOnlySpan<System.Numerics.Vector3> skinPositions = default) => false;
    }

    private static EnbMeshModelClass Triangle() => new()
    {
        VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2],
        Positions = [Vector3.Zero, Vector3.UnitX, Vector3.UnitY], Normals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ],
        BoxMin = Vector3.Zero, BoxMax = new Vector3(1, 1, 0), SphereCenter = new Vector3(0.5f, 0.5f, 0), SphereRadius = 0.75f,
    };

    private static (RecordingDX8Device Device, EnbMeshRenderer Renderer, EnbRenderInfoClass Info) Scene()
    {
        var device = new RecordingDX8Device();
        var renderer = new EnbMeshRenderer(new EnbDX8Wrapper(device) { Caps = TestCaps.Make() });
        return (device, renderer, new EnbRenderInfoClass(new EnbCameraClass()));
    }

    private static EnbMeshClass MeshAt(Vector3 position, EnbDecalMeshClass decal)
    {
        var mesh = new EnbMeshClass { Model = Triangle(), DecalMesh = decal };
        mesh.SetPosition(position);
        return mesh;
    }

    [Fact]
    public void AVisibleMeshQueuesItsDecalsAndFlushRendersThemUnderZBias()
    {
        var (device, renderer, info) = Scene();
        var log = new List<EnbDecalMeshClass>();
        var a = new RecordingDecalMesh(log);
        var b = new RecordingDecalMesh(log);
        MeshAt(new Vector3(0, 0, -10), a).Render(ref info, renderer, false);
        MeshAt(new Vector3(2, 0, -10), b).Render(ref info, renderer, false);
        Assert.Same(b, renderer.VisibleDecals);
        Assert.Same(a, b.NextVisible);
        RetailCallerFlush.Flush(renderer);
        Assert.Equal([b, a], log);
        Assert.Null(renderer.VisibleDecals);
        int on = device.Calls.IndexOf("SetRenderState 2F 8");
        int off = device.Calls.IndexOf("SetRenderState 2F 0");
        Assert.True(on >= 0 && off > on);
    }

    [Fact]
    public void OverrideFlagFourOrTheRejectionDistanceKeepTheDecalsOff()
    {
        var (_, renderer, info) = Scene();
        var log = new List<EnbDecalMeshClass>();
        info.PushOverrideFlags(4);
        MeshAt(new Vector3(0, 0, -10), new RecordingDecalMesh(log)).Render(ref info, renderer, false);
        Assert.Null(renderer.VisibleDecals);
        info.PopOverrideFlags();
        info.Camera.SetClipPlanes(1f, 1e8f);
        MeshAt(new Vector3(0, 0, -2000000f), new RecordingDecalMesh(log)).Render(ref info, renderer, false);
        Assert.Null(renderer.VisibleDecals);
        MeshAt(new Vector3(0, 0, -999000f), new RecordingDecalMesh(log)).Render(ref info, renderer, false);
        Assert.NotNull(renderer.VisibleDecals);
    }

    [Fact]
    public void TransformToViewSpaceUsesTheViewMatrix()
    {
        var camera = new EnbCameraClass();
        camera.SetTransform(new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f, M14 = 1f, M24 = 2f, M34 = 3f });
        Assert.Equal(new Vector3(4f, 3f, 2f), camera.TransformToViewSpace(new Vector3(5f, 5f, 5f)));
    }
}
