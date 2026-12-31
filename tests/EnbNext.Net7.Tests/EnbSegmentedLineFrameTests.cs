using System.Numerics;
using EnbNext.Assets;
using EnbNext.Rendering.OpenGL;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>A frame with lines on the adapter, and the slots of the render-object effect that carries one.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbSegmentedLineFrameTests
{
    [Theory]
    [InlineData(0, 0u)]
    [InlineData(3, 0u)]
    [InlineData(7, 0u)]
    [InlineData(3, 2u)]
    public void Drawing_lines_allocates_nothing(int level, uint freeze)
    {
        var savedAssets = EnbW3DAssetManager.Instance;
        bool savedAdmission = EnbWW3D.StaticSortAdmissionEnabled;
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.ReleaseGlobalBuffers();
        try
        {
            var gl = new EnbGlApi(new(EnbGlProfileType.OpenGLES, 3, 0), EnbOpenGlDX8NoAllocationTests.Resolve);
            var device = new EnbOpenGlDX8Device(gl, 10, 11, 12, 13, 14, 15, texTransformLocation: 20, texGenLocation: 21, texGenStateLocation: 22);
            EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() } };
            EnbVertexMaterialPresets.Init();
            EnbWW3D.StaticSortAdmissionEnabled = false;
            var line = new EnbSegmentedLineClass();
            line.SetShader(EnbRenderStateEffectPass.ShaderPresets[0]);
            // At level 7 a chunk has 2 points, and a second one would read its missing colours through null.
            Vector3[] points = [new(-3, 0, -10), new(0, 1, -10), new(3, 0, -12), new(3, 0.1f, -12)];
            line.SetPoints(level == 7 ? 2 : 4, points);
            line.SetWidth(1f);
            line.SetNoiseAmplitude(0.3f);
            line.SetFreezeRandom(freeze != 0);
            line.SetSubdivisionLevels((uint)level);
            line.SetLodLevel(level);
            var info = new EnbRenderInfoClass(new EnbCameraClass());
            void Frame()
            {
                line.SetPoint(1, new Vector3(0, 1, -10));
                line.SetWidth(1f);
                line.Render(ref info);
            }
            for (int i = 0; i < 3; i++) Frame();
            EnbAllocations.None(100, () => Frame());
        }
        finally
        {
            EnbVertexMaterialPresets.Release();
            EnbWW3D.StaticSortAdmissionEnabled = savedAdmission;
            EnbW3DAssetManager.Instance = savedAssets;
            EnbDynamicVBAccess.ReleaseGlobalBuffers();
            EnbDynamicIBAccess.ReleaseGlobalBuffers();
        }
    }

    private sealed class Robj : EnbRenderObjClass
    {
        public readonly List<float> Scales = [];
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Robj();
        public override void Scale(float scale) => Scales.Add(scale);
    }

    private sealed class Thing(float radius, Vector3 position) : EnbClientGameObject
    {
        public override float GetDistanceRadius() => radius;
        public override Vector3 GetPosition() => position;
    }

    private static void Same(EnbMatrix3D expected, EnbMatrix3D actual)
        => Assert.Equal(EnbRingRenderObjClass.World(expected), EnbRingRenderObjClass.World(actual));

    private sealed class Client(params EnbClientGameObject[] things) : IEnbGameObjectClient
    {
        public void RemoveGameObjectAndNotify(uint id) { }
        public IEnbMainViewSClient? GetSClient() => null;
        public EnbEffectBase? FindLiveEffectById(uint id) => null;
        public uint Id112C => 0;
        public uint Time10BC => 0;
        public float ZMin10D4 => 0; public float ZMax10D8 => 0; public float XMin10DC => 0;
        public float YMin10E0 => 0; public float XMax10E4 => 0; public float YMax10E8 => 0;
        public EnbClientGameObject? FindObject(uint id) => things[(int)id];
    }

    /// <summary>006EFF90 and 006F0060 with ScaleToRadius: the end the effect stands at gives the scale, and its old one is taken back
    /// before the new one is set.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_scale_to_a_radius_follows_the_end_the_effect_stands_at(bool source)
    {
        var robj = new Robj();
        var client = new Client(new Thing(2f, default), new Thing(8f, default));
        var e = new EnbRenderObjectEffect(client, 1, 0, 0, 0, robj);
        e.Flags = e.Flags & ~0x30000u | 0x10000u | (source ? 0x20000u : 0u);
        void Give(bool toSource, uint id) { if (toSource) e.SetSourceObjectId(id); else e.SetTargetObjectId(id); }
        Give(source, 0);
        Give(source, 1);
        Give(!source, 0); // the other end does not count
        Give(!source, 1);
        Assert.Equal([2f, 0.5f, 8f], robj.Scales);
    }

    [Fact]
    public void The_effect_stands_at_one_end_and_looks_at_the_other()
    {
        var robj = new Robj();
        var e = new EnbRenderObjectEffect(null, 1, 0, 0, 0, robj);
        Vector3 source = new(1, 2, 3), target = new(4, 8, 6), middle = new(5, 5, 5);
        e.SetSourcePoint(source);
        e.SetTargetPoint(target);
        e.Flags &= ~0x180u; // the points stay as they are set
        e.Update();
        Assert.Equal(target, e.GetPosition());
        Same(EnbMatrix3D.BuildTransformBetweenPoints(target, source, 0f), robj.Transform);

        e.Flags |= 0x40000; // TargetCenterToPoint without a target object: the same
        e.Update();
        Same(EnbMatrix3D.BuildTransformBetweenPoints(target, source, 0f), robj.Transform);
        e.TargetObject = new Thing(2f, middle);
        e.Update();
        Same(EnbMatrix3D.BuildTransformBetweenPoints(middle, target, 0f), robj.Transform);

        e.Flags |= 0x20000; // SourceBased goes first
        e.Update();
        Assert.Equal(source, e.GetPosition());
        Same(EnbMatrix3D.BuildTransformBetweenPoints(source, target, 0f), robj.Transform);
    }
}

/// <summary>A line in a scene of the live view on the graphics card.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed class EnbSegmentedLineRealDriverTests(EnbRealDriver driver)
{
    [InstalledRealDriverFact]
    public void A_line_in_the_scene_is_as_wide_and_as_long_as_it_says()
    {
        driver.Run(s =>
        {
            using var host = new EnbRetailStaticMeshes(new EnbRetailStaticMeshesTests.Files("box.w3d", EnbRetailStaticMeshesTests.BoxFile()), s.Device);
            host.CreateDevice(new EnbOpenGlD3D8(s.Gl, s.Device), s.Width, s.Height, EnbMissingTexture.Load(EnbInstalledAssetLocator.TryLocate()!.ClientExecutablePath));
            s.CheckErrors("the device create");
            var camera = new EnbCameraClass();
            camera.GetProjectionBounds(out var min, out var max);
            // The view's half height at distance 1, and a line 10 away: a quarter of that high, half of the view wide.
            float halfX = max.X, halfY = max.Y;
            var line = new EnbSegmentedLineClass();
            line.SetShader(EnbRenderStateEffectPass.ShaderPresets[0]);
            line.SetColor(new Vector3(1, 0, 0));
            line.SetPoints(3, [new(-halfX * 5, 0, 0), new(0, 0, 0), new(halfX * 5, 0, 0)]);
            line.SetWidth(halfY * 10 / 2);
            line.SetTransform(new EnbMatrix3D { M11 = 1, M22 = 1, M33 = 1, M34 = -10 });
            var scene = new EnbSimpleSceneClass();
            scene.AddRenderObject(line);
            foreach (int level in new[] { 0, 3, 6 })
            {
                line.SetSubdivisionLevels((uint)level);
                line.SetLodLevel(level);
                EnbWW3D.BeginRender(true, true, new Vector3(0f, 1f, 0f), null);
                EnbWW3D.RenderScene(scene, camera, false, false, Vector3.Zero);
                EnbWW3D.EndRender(false);
                s.CheckErrors("the line at level " + level);
                int w = s.Width, h = s.Height;
                // The edges are planes through the eye, on which the end points are dropped at a right angle: the ends come a little
                // nearer, so they reach some pixels farther out.
                var p = s.Window();
                foreach (int x in new[] { w / 4 + 4, w / 2, w * 3 / 4 - 5 })
                    for (int y = h * 3 / 8 - 10; y < h * 5 / 8 + 10; y++)
                        if (Math.Abs(y - h * 3 / 8 + 0.5f) > 1 && Math.Abs(y - h * 5 / 8 + 0.5f) > 1)
                            p.Is(y >= h * 3 / 8 && y < h * 5 / 8 ? 0xFFFF0000 : 0x0000FF00, x, y, "level " + level);
                p.Is(0x0000FF00, w / 4 - 5, h / 2, "before the line");
                p.Is(0x0000FF00, w * 3 / 4 + 4, h / 2, "behind the line");
            }
            scene.RemoveRenderObject(line);
            line.ReleaseRef();
        });
    }
}
