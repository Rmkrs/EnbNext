using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The single-object render 00917F70, the render to a TexProject's target 0093DF00 with its capture camera
/// 0093E0D0, the render-target switch 00926A20 / 00926AD0 / 00926C40, CameraSetFieldOfView 009447A0, and the shadow
/// TexProject's render 004941A0 with the manager's camera 00492290 and material 00492380.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbWW3DSingleObjectRenderTests
{
    private sealed class CountingObj : EnbRenderObjClass
    {
        public int Renders;
        public override void Render(ref EnbRenderInfoClass rinfo) => Renders++;
        public override EnbRenderObjClass Clone() => new CountingObj();
        public override int GetClassId() => 0;
    }

    [Fact]
    public void RenderObjectDoesNothingBeforeInit()
    {
        bool initialized = EnbWW3D.Initialized;
        try
        {
            EnbWW3D.Initialized = false;
            var obj = new CountingObj();
            var info = new EnbRenderInfoClass(new EnbCameraClass());
            Assert.Equal(0, EnbWW3D.RenderObject(obj, ref info));
            Assert.Equal(0, obj.Renders);
        }
        finally { EnbWW3D.Initialized = initialized; }
    }

    [Fact]
    public void FieldOfViewSetsTheViewPlaneAndAspect()
    {
        var camera = new EnbCameraClass();
        camera.SetFieldOfView(1.5707964f, 1.5707964f);
        double t = Math.Tan((float)(1.5707964f * 0.5));
        Assert.Equal((float)t, camera.ViewPlaneMax.X);
        Assert.Equal((float)t, camera.ViewPlaneMax.Y);
        Assert.Equal((float)-t, camera.ViewPlaneMin.X);
        Assert.Equal(1f, camera.AspectRatio);
        Assert.False(camera.ProjectionValid);
    }

    [Fact]
    public void FieldOfViewMinusOneTakesTheAspect()
    {
        var camera = new EnbCameraClass();
        camera.SetFieldOfView(1.5707964f, 1.5707964f);
        camera.AspectRatio = 2f;
        camera.SetFieldOfView(1.5707964f, -1f);
        double t = Math.Tan((float)(1.5707964f * 0.5));
        Assert.Equal((float)(0.5f * t), camera.ViewPlaneMax.Y);
        Assert.Equal(2f, camera.AspectRatio);
    }

    [Fact]
    public void CaptureCameraPerspectiveTakesTheFieldsOfViewAndTheTexelViewport()
    {
        var tp = new EnbTexProjectClass { Flags = (64u << 20) | 1u, HFov = 1.5707964f, VFov = 1.5707964f, ZFar = 300f };
        var camera = new EnbCameraClass();
        tp.ConfigureCaptureCamera(camera);
        Assert.Equal(0, camera.ProjectionType);
        Assert.Equal(BitConverter.UInt32BitsToSingle(0x3C23D70Au), camera.ZNear);
        Assert.Equal(300f, camera.ZFar);
        Assert.Equal(new Vector2(1f / 64f, 1f / 64f), camera.ViewportMin);
        Assert.Equal(new Vector2(63f * (1f / 64f), 63f * (1f / 64f)), camera.ViewportMax);
        Assert.False(camera.ProjectionValid);
    }

    [Fact]
    public void CaptureCameraOrthographicTakesTheBounds()
    {
        var tp = new EnbTexProjectClass { Flags = 32u << 20, XMin = -3f, XMax = 4f, YMin = -5f, YMax = 6f };
        var camera = new EnbCameraClass();
        tp.ConfigureCaptureCamera(camera);
        Assert.Equal(1, camera.ProjectionType);
        Assert.Equal(new Vector2(-3f, -5f), camera.ViewPlaneMin);
        Assert.Equal(new Vector2(4f, 6f), camera.ViewPlaneMax);
    }

    [Fact]
    public void RenderToTargetWithoutObjectIsFalseAndWithoutTargetTrue()
    {
        var tp = new EnbTexProjectClass();
        var info = new EnbRenderInfoClass(new EnbCameraClass());
        Assert.False(tp.RenderToTarget(null, ref info));
        var obj = new CountingObj();
        Assert.True(tp.RenderToTarget(obj, ref info));
        Assert.Null(info.OffscreenTarget);
        Assert.Equal(0, obj.Renders);
    }

    [Fact]
    public void TargetResetWithNothingSavedCallsNoDevice()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        dx8.RenderTargetSet = true;
        dx8.SetRenderTargetSurface(null, false);
        Assert.False(dx8.RenderTargetSet);
        Assert.Null(dx8.SavedRenderTarget);
        dx8.SetRenderTargetWithDepth(null, null);
        Assert.True(dx8.RenderTargetSet);
    }

    [Fact]
    public void ManagerShadowCameraAndMaterialAreMadeOnceAndReferenced()
    {
        var m = new EnbTextureProjectorManager();
        var camera = m.GetShadowCamera();
        int refs = camera.RefCount;
        Assert.Same(camera, m.GetShadowCamera());
        Assert.Equal(refs + 1, camera.RefCount);
        Assert.Equal(BitConverter.UInt32BitsToSingle(0x3E4CCCCDu), camera.ZNear);
        Assert.Equal(500f, camera.ZFar);
        Assert.Equal(Vector2.Zero, camera.ViewportMin);
        Assert.Equal(Vector2.One, camera.ViewportMax);
        var material = m.GetShadowMaterial();
        int materialRefs = material.RefCount;
        Assert.Same(material, m.GetShadowMaterial());
        Assert.Equal(materialRefs + 1, material.RefCount);
    }

    [Fact]
    public void ShadowPreRenderSetsTheShaderAndMaterialAndReleasesBoth()
    {
        var saved = EnbWW3D.MeshRenderer;
        try
        {
            var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
            EnbWW3D.MeshRenderer = new EnbMeshRenderer(dx8);
            var manager = new EnbTextureProjectorManager();
            var source = new EnbShadowSource(new EnbRslRenderObjClass(0), null, manager);
            var tp = new EnbShadowTexProjectClass(source);
            tp.SetTextureSize(64);
            tp.PreRender(EnbMatrix3D.Identity);
            Assert.Equal(0x84417u, dx8.Shader);
            Assert.Same(manager.Object24, dx8.CachedMaterial);
            var camera = manager.Object20!;
            var material = manager.Object24!;
            int cameraRefs = camera.RefCount, materialRefs = material.RefCount;
            tp.PreRender(EnbMatrix3D.Identity);
            Assert.Equal(cameraRefs, camera.RefCount);
            Assert.Equal(materialRefs, material.RefCount);
        }
        finally { EnbWW3D.MeshRenderer = saved; }
    }
}
