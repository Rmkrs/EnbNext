using System.Numerics;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbWW3DRenderSceneTests
{
    private static EnbMeshModelClass Triangle()
    {
        var model = new EnbMeshModelClass
        {
            VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2],
            Positions = [Vector3.Zero, Vector3.UnitX, Vector3.UnitY], Normals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ],
            BoxMin = Vector3.Zero, BoxMax = new Vector3(1, 1, 0), SphereCenter = new Vector3(0.5f, 0.5f, 0), SphereRadius = 0.75f,
        };
        model.CurrentMaterial.UVArrays[0] = [Vector2.Zero, Vector2.UnitX, Vector2.UnitY];
        return model;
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

    private static RecordingDX8Device Setup()
    {
        Reset();
        var device = new RecordingDX8Device();
        EnbWW3D.Initialized = true;
        EnbWW3D.MeshRenderer = new EnbMeshRenderer(new EnbDX8Wrapper(device) { Caps = TestCaps.Make() });
        EnbWW3D.StaticSortList = new EnbStaticSortList();
        EnbWW3D.SortingRenderer = new EnbSortingRenderer();
        EnbWW3D.MeshRenderer.Dx8.ResolutionWidth = 640;
        EnbWW3D.MeshRenderer.Dx8.ResolutionHeight = 480;
        return device;
    }

    private static EnbSimpleSceneClass SceneWithMesh()
    {
        var scene = new EnbSimpleSceneClass();
        var mesh = new EnbMeshClass { Model = Triangle() };
        mesh.SetPosition(new Vector3(0, 0, -10));
        scene.AddRenderObject(mesh);
        return scene;
    }

    [Fact]
    public void BeforeInitNothingHappens()
    {
        try
        {
            var device = Setup();
            EnbWW3D.Initialized = false;
            EnbWW3D.RenderScene(SceneWithMesh(), new EnbCameraClass(), true, true, Vector3.Zero);
            Assert.Empty(device.Calls);
            Assert.Null(EnbWW3D.CurrentCamera);
        }
        finally { Reset(); }
    }

    [Fact]
    public void TheStepsReachTheDeviceInRetailOrder()
    {
        try
        {
            var device = Setup();
            var camera = new EnbCameraClass();
            EnbWW3D.StaticSortAdmissionEnabled = true;
            EnbWW3D.RenderScene(SceneWithMesh(), camera, false, false, Vector3.Zero);
            var calls = device.Calls;
            Assert.Equal("SetViewport", calls[0]);
            Assert.Equal("SetTransform 3", calls[1]);
            Assert.Equal("SetRenderState 8 3", calls[2]);
            Assert.Equal("SetRenderState 8B 7F7F7F", calls[3]);
            Assert.StartsWith("SetRenderState 24 ", calls[4]);
            Assert.StartsWith("SetRenderState 25 ", calls[5]);
            int draw = calls.FindIndex(c => c.StartsWith("DrawIndexedPrimitive"));
            int defaults = calls.IndexOf("SetRenderState 7 1");
            Assert.True(draw > 5);
            Assert.True(defaults > draw);
            Assert.Same(camera, EnbWW3D.CurrentCamera);
            Assert.True(EnbWW3D.StaticSortAdmissionEnabled);
        }
        finally { Reset(); }
    }

    [Fact]
    public void ClearsComeAfterTheViewport()
    {
        try
        {
            var device = Setup();
            EnbWW3D.RenderScene(new EnbSimpleSceneClass(), new EnbCameraClass(), true, true, new Vector3(1f, 0.5f, 0f));
            Assert.Equal(["SetViewport", "SetTransform 3", "Clear 7 FF7F00"], device.Calls.Take(3));
        }
        finally { Reset(); }
    }

    [Fact]
    public void ZWithoutStencilClearsOnlyZ()
    {
        try
        {
            var device = Setup();
            device.DepthStencilFormat = 0x50;
            EnbWW3D.RenderScene(new EnbSimpleSceneClass(), new EnbCameraClass(), false, true, Vector3.Zero);
            Assert.Equal("Clear 2 0", device.Calls[2]);
        }
        finally { Reset(); }
    }

    [Fact]
    public void WithoutAClearFlagTheClearIsNotCalled()
    {
        try
        {
            var device = Setup();
            EnbWW3D.RenderScene(new EnbSimpleSceneClass(), new EnbCameraClass(), false, false, Vector3.Zero);
            Assert.Equal(0, device.DepthStencilQueries);
            Assert.DoesNotContain(device.Calls, c => c.StartsWith("Clear"));
        }
        finally { Reset(); }
    }

    [Fact]
    public void ClearZCountsTheSurfaceQueryAndTheClear()
    {
        try
        {
            Setup();
            EnbWW3D.RenderScene(new EnbSimpleSceneClass(), new EnbCameraClass(), false, false, Vector3.Zero);
            int without = EnbWW3D.MeshRenderer!.Dx8.CallCount;
            var device = Setup();
            EnbWW3D.RenderScene(new EnbSimpleSceneClass(), new EnbCameraClass(), false, true, Vector3.Zero);
            Assert.Equal(without + 2, EnbWW3D.MeshRenderer!.Dx8.CallCount);
            Assert.Equal(1, device.DepthStencilQueries);
        }
        finally { Reset(); }
    }

    [Fact]
    public void FillModeMapsAndSkipsUnknown()
    {
        try
        {
            foreach (var (mode, expected) in new (int, string?)[] { (0, "SetRenderState 8 1"), (1, "SetRenderState 8 2"), (2, "SetRenderState 8 3"), (3, null) })
            {
                var device = Setup();
                EnbWW3D.RenderScene(new EnbSimpleSceneClass { FillMode = mode }, new EnbCameraClass(), false, false, Vector3.Zero);
                var beforeAmbient = device.Calls.TakeWhile(c => !c.StartsWith("SetRenderState 8B ")).ToList();
                if (expected is null) Assert.DoesNotContain(beforeAmbient, c => c.StartsWith("SetRenderState 8 "));
                else Assert.Equal(expected, beforeAmbient.Last());
            }
        }
        finally { Reset(); }
    }

    [Fact]
    public void AFillModeTheCacheHoldsIsNotSentAgain()
    {
        try
        {
            var device = Setup();
            var dx8 = EnbWW3D.MeshRenderer!.Dx8;
            dx8.SetRenderState(8, 3);
            Assert.Equal((1, 1), (dx8.CallCount, dx8.C00690));
            device.Calls.Clear();
            EnbWW3D.RenderScene(new EnbSimpleSceneClass(), new EnbCameraClass(), false, false, Vector3.Zero);
            var beforeAmbient = device.Calls.TakeWhile(c => !c.StartsWith("SetRenderState 8B ")).ToList();
            Assert.DoesNotContain(beforeAmbient, c => c.StartsWith("SetRenderState 8 "));
            // 00C00690 counts exactly the render states the cache sent to the device.
            Assert.Equal(1 + device.Calls.Count(c => c.StartsWith("SetRenderState ")), dx8.C00690);
        }
        finally { Reset(); }
    }

    [Fact]
    public void TheStaticSortBucketsRenderWithAdmissionOff()
    {
        try
        {
            Setup();
            EnbWW3D.StaticSortAdmissionEnabled = true;
            var seen = new List<bool>();
            var member = new AdmissionProbe(seen);
            ((EnbStaticSortList)EnbWW3D.StaticSortList!).Buckets[4].AddHead(member);
            EnbWW3D.RenderScene(new EnbSimpleSceneClass(), new EnbCameraClass(), false, false, Vector3.Zero);
            Assert.Equal([false], seen);
            Assert.True(EnbWW3D.StaticSortAdmissionEnabled);
        }
        finally { Reset(); }
    }

    private sealed class AdmissionProbe(List<bool> seen) : EnbRenderObjClass
    {
        public override void Render(ref EnbRenderInfoClass rinfo) => seen.Add(EnbWW3D.StaticSortAdmissionEnabled);
        public override EnbRenderObjClass Clone() => new AdmissionProbe(seen);
        public override int GetClassId() => -1;
    }
}
