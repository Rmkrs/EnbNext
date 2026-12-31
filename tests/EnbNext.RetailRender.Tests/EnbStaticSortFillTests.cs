using System.Numerics;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbStaticSortFillTests
{
    private static EnbMeshModelClass Triangle(byte sortLevel)
    {
        var model = new EnbMeshModelClass
        {
            VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2],
            Positions = [Vector3.Zero, Vector3.UnitX, Vector3.UnitY], Normals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ],
            BoxMin = Vector3.Zero, BoxMax = new Vector3(1, 1, 0), SphereCenter = new Vector3(0.5f, 0.5f, 0), SphereRadius = 0.75f,
            SortLevel = sortLevel,
        };
        model.CurrentMaterial.UVArrays[0] = [Vector2.Zero, Vector2.UnitX, Vector2.UnitY];
        return model;
    }

    private static EnbMeshClass MeshAt(EnbMeshModelClass model)
    {
        var mesh = new EnbMeshClass { Model = model };
        mesh.SetPosition(new Vector3(0, 0, -10));
        return mesh;
    }

    private static void Reset()
    {
        EnbWW3D.Initialized = false;
        EnbWW3D.MeshRenderer = null;
        EnbWW3D.StaticSortAdmissionEnabled = false;
        EnbWW3D.CurrentCamera = null;
        EnbWW3D.StaticSortList = null;
        EnbWW3D.SortingRenderer = null;
        EnbPredictiveLodOptimizer.Clear();
    }

    [Fact]
    public void AddTakesLevelsOneTo32AndCountsTheReference()
    {
        var list = new EnbStaticSortList();
        var a = new RecordingHLodMember("a");
        int r = a.RefCount;
        list.Add(a, 0);
        list.Add(a, 0x21);
        Assert.All(list.Buckets, b => Assert.Empty(b.Items()));
        Assert.Equal(r, a.RefCount);
        list.Add(a, 1);
        list.Add(a, 1);
        Assert.Equal([a], list.Buckets[1].Items());
        Assert.Equal(r + 1, a.RefCount);
        var b = new RecordingHLodMember("b");
        list.Add(b, 0x20);
        Assert.Equal([b], list.Buckets[0x20].Items());
        Assert.Equal(r + 1, b.RefCount);
    }

    [Fact]
    public void AdmissionDefaultsOffUntilRunClientSetsIt()
    {
        try
        {
            Reset();
            Assert.False(EnbWW3D.StaticSortAdmissionEnabled);
            EnbWW3D.EnableStaticSortAdmission();
            Assert.True(EnbWW3D.StaticSortAdmissionEnabled);
        }
        finally { Reset(); }
    }

    [Fact]
    public void ASortedMeshQueuesItselfInsteadOfDrawing()
    {
        try
        {
            Reset();
            EnbWW3D.StaticSortList = new EnbStaticSortList();
            var renderer = new EnbMeshRenderer(new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() });
            var model = Triangle(5);
            var mesh = MeshAt(model);
            var info = new EnbRenderInfoClass(new EnbCameraClass());
            mesh.LightEnvironment = new EnbLightEnvironmentClass();
            int r = mesh.RefCount;
            mesh.Render(ref info, renderer, true);
            Assert.Equal([mesh], ((EnbStaticSortList)EnbWW3D.StaticSortList!).Buckets[5].Items());
            Assert.Equal(r + 1, mesh.RefCount);
            Assert.False(model.Registered);
            Assert.True(mesh.LightEnvironment.IsNull);
        }
        finally { Reset(); }
    }

    [Fact]
    public void ANegativeSortLevelQueuesNothingAndDrawsNothing()
    {
        try
        {
            Reset();
            EnbWW3D.StaticSortList = new EnbStaticSortList();
            var renderer = new EnbMeshRenderer(new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() });
            var model = Triangle(0xFF);
            var mesh = MeshAt(model);
            int r = mesh.RefCount;
            var ri108_29 = new EnbRenderInfoClass(new EnbCameraClass());
            mesh.Render(ref ri108_29, renderer, true);
            Assert.All(((EnbStaticSortList)EnbWW3D.StaticSortList!).Buckets, b => Assert.Empty(b.Items()));
            Assert.Equal(r, mesh.RefCount);
            Assert.False(model.Registered);
        }
        finally { Reset(); }
    }

    [Fact]
    public void WithoutAdmissionASortedMeshDraws()
    {
        try
        {
            Reset();
            EnbWW3D.StaticSortList = new EnbStaticSortList();
            var renderer = new EnbMeshRenderer(new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() });
            var model = Triangle(5);
            var ri125_38 = new EnbRenderInfoClass(new EnbCameraClass());
            MeshAt(model).Render(ref ri125_38, renderer, false);
            Assert.True(model.Registered);
            Assert.All(((EnbStaticSortList)EnbWW3D.StaticSortList!).Buckets, b => Assert.Empty(b.Items()));
            RetailCallerFlush.Flush(renderer);
        }
        finally { Reset(); }
    }

    [Fact]
    public void RenderSceneDrawsTheQueuedMeshFromItsBucket()
    {
        try
        {
            Reset();
            var device = new RecordingDX8Device();
            EnbWW3D.Initialized = true;
            EnbWW3D.MeshRenderer = new EnbMeshRenderer(new EnbDX8Wrapper(device) { Caps = TestCaps.Make() });
            EnbWW3D.StaticSortList = new EnbStaticSortList();
            EnbWW3D.SortingRenderer = new EnbSortingRenderer();
            EnbWW3D.MeshRenderer.Dx8.ResolutionWidth = 640;
            EnbWW3D.MeshRenderer.Dx8.ResolutionHeight = 480;
            EnbWW3D.EnableStaticSortAdmission();
            var scene = new EnbSimpleSceneClass();
            var mesh = MeshAt(Triangle(3));
            scene.AddRenderObject(mesh);
            int refs = mesh.RefCount;
            EnbWW3D.RenderScene(scene, new EnbCameraClass(), false, false, Vector3.Zero);
            Assert.Single(device.Calls, c => c.StartsWith("DrawIndexedPrimitive"));
            Assert.All(((EnbStaticSortList)EnbWW3D.StaticSortList!).Buckets, b => Assert.Empty(b.Items()));
            Assert.Equal(refs, mesh.RefCount);
            Assert.True(EnbWW3D.StaticSortAdmissionEnabled);
        }
        finally { Reset(); }
    }
}
