using System.Numerics;
using System.Reflection;

namespace EnbNext.RetailRender.Tests;

/// <summary>A call left by an exception gives its frame slot up as a return does (00917C80, 00A0FC60, 00A0F610).</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbFrameSlotUnwindTests : IDisposable
{
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;

    public EnbFrameSlotUnwindTests() => _dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() };

    public void Dispose()
    {
        EnbWW3D.Initialized = false;
        EnbWW3D.MeshRenderer = null;
        EnbWW3D.StaticSortAdmissionEnabled = false;
        EnbWW3D.CurrentCamera = null;
        EnbWW3D.StaticSortList = null;
        EnbWW3D.SortingRenderer = null;
    }

    private static T Static<T>(Type type, string name) =>
        (T)type.GetField(name, BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;

    private sealed class Scene : EnbSimpleSceneClass
    {
        public readonly List<EnbRenderInfoFrame?> Frames = [];
        public Exception? Fault;
        public Action? Nested;
        public override void CustomizedRender(ref EnbRenderInfoClass rinfo, EnbDX8Wrapper dx8)
        {
            Frames.Add(rinfo.Frame);
            Nested?.Invoke();
            if (Fault is not null) throw Fault;
        }
    }

    [Fact]
    public void A_scene_render_left_by_an_exception_gives_its_render_info_slot_up()
    {
        EnbWW3D.Initialized = true;
        EnbWW3D.MeshRenderer = new EnbMeshRenderer(_dx8);
        EnbWW3D.StaticSortList = new EnbStaticSortList();
        EnbWW3D.SortingRenderer = new EnbSortingRenderer();
        _dx8.ResolutionWidth = 640;
        _dx8.ResolutionHeight = 480;
        var inner = new Scene { Fault = new InvalidOperationException("inner") };
        var outer = new Scene { Nested = () => EnbWW3D.RenderScene(inner, new EnbCameraClass(), false, false, Vector3.Zero) };
        for (int i = 0; i < 3; i++)
            Assert.Same(inner.Fault, Assert.Throws<InvalidOperationException>(() => EnbWW3D.RenderScene(outer, new EnbCameraClass(), false, false, Vector3.Zero)));
        Assert.All(outer.Frames, f => Assert.Same(outer.Frames[0], f));
        Assert.All(inner.Frames, f => Assert.Same(inner.Frames[0], f));
        Assert.NotNull(outer.Frames[0]);
        Assert.NotSame(outer.Frames[0], inner.Frames[0]);
        Assert.Equal(0, Static<int>(typeof(EnbWW3D), "s_renderSceneDepth"));
    }

    [Fact]
    public void The_light_state_blocks_are_released_by_unwinding()
    {
        var material = new EnbVertexMaterialClass();
        _dx8.CachedMaterial = material;
        int before = material.RefCount;
        _dx8.SetLight(0, new EnbDX8Light { Type = 3, Direction = new Vector3(0, 0, -2) });
        _device.FaultOn = "SetLight 0";
        Assert.Throws<InvalidOperationException>(_dx8.ApplyShaderLights);
        Assert.Equal(0, Static<int>(typeof(EnbDX8Wrapper), "s_shaderLightDepth"));
        Assert.Equal(before, material.RefCount);

        _device.Calls.Clear();
        _dx8.SetVertexShaderConstants(0x10, [new Vector4(9f)]);
        _device.FaultOn = _device.Calls.Single();
        var rinfo = new EnbRenderInfoClass(new EnbCameraClass()) { LightEnvironment = new EnbLightEnvironmentClass() };
        Assert.Throws<InvalidOperationException>(() => _dx8.SetShaderLightConstants(rinfo, Vector4.One, Vector4.One));
        Assert.Equal(0, Static<int>(typeof(EnbDX8Wrapper), "s_shaderConstantDepth"));
        Assert.Equal(before, material.RefCount);
    }
}
