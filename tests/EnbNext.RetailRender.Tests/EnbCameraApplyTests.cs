using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbCameraApplyTests
{
    [Fact]
    public void TheViewportIsTruncatedFromTheTargetSize()
    {
        var device = new RecordingDX8Device();
        var camera = new EnbCameraClass { ViewportMin = new Vector2(0.25f, 0.1f), ViewportMax = new Vector2(0.9f, 0.85f) };
        camera.DepthMin = 0.2f; camera.DepthMax = 0.7f;
        camera.Apply(new EnbDX8Wrapper(device) { Caps = TestCaps.Make(), ResolutionWidth = 1001, ResolutionHeight = 333 });
        var v = Assert.Single(device.Viewports);
        Assert.Equal((uint)(int)(1001 * 0.25f), v.X);
        Assert.Equal((uint)(int)(333 * 0.1f), v.Y);
        Assert.Equal((uint)(int)((0.9f - 0.25f) * 1001), v.Width);
        Assert.Equal((uint)(int)((0.85f - 0.1f) * 333), v.Height);
        Assert.Equal((0.2f, 0.7f), (v.MinZ, v.MaxZ));
    }

    [Fact]
    public void TheProjectionGoesOutTransposedWithD3DDepth()
    {
        var device = new RecordingDX8Device();
        var camera = new EnbCameraClass();
        camera.SendProjection(new EnbDX8Wrapper(device) { Caps = TestCaps.Make() });
        Assert.Equal(["SetTransform 3"], device.Calls);
        var d = device.Transforms[0];
        float k = 1f / 999f;
        Assert.Equal(-(1000f * k), d.M33);
        Assert.Equal(-((1000f * 1f) * k), d.M43);
        Assert.Equal(-1f, d.M34);
        Assert.Equal(camera.Projection.M11, d.M11);
        Assert.Equal(camera.Projection.M13, d.M31);
    }

    [Fact]
    public void AnOrthographicProjectionUsesMinusK()
    {
        var device = new RecordingDX8Device();
        var camera = new EnbCameraClass { ProjectionType = 1, ZNear = 2f, ZFar = 10f };
        camera.SendProjection(new EnbDX8Wrapper(device) { Caps = TestCaps.Make() });
        var d = device.Transforms[0];
        Assert.Equal(-0.125f, d.M33);
        Assert.Equal(-0.25f, d.M43);
    }

    [Fact]
    public void ProjectionDepthTermsAreFloatInRetailOrder()
    {
        var device = new RecordingDX8Device();
        var camera = new EnbCameraClass { ZNear = 0.1f, ZFar = 1000f };
        camera.SendProjection(new EnbDX8Wrapper(device) { Caps = TestCaps.Make() });
        var d = device.Transforms[0];
        // A double chain would give -1.0001f and -0.10001f here; the float chain is one ulp off each.
        Assert.Equal(-1.0000999f, d.M33);
        Assert.Equal(-0.10000999f, d.M43);
        Assert.NotEqual((float)(-1000.0 / (1000.0 - (double)0.1f)), d.M33);
    }

    [Fact]
    public void TheViewGoesThroughTheCacheTransposed()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        var camera = new EnbCameraClass();
        var m = EnbMatrix3D.Identity;
        m.M14 = 1; m.M24 = 2; m.M34 = 3;
        camera.SetTransform(m);
        camera.Apply(dx8);
        Assert.Equal(["SetViewport", "SetTransform 3"], device.Calls);
        var v = camera.View;
        Assert.Equal(new Matrix4x4(
            v.M11, v.M21, v.M31, 0f,
            v.M12, v.M22, v.M32, 0f,
            v.M13, v.M23, v.M33, 0f,
            v.M14, v.M24, v.M34, 1f), dx8.View);
        Assert.Equal((-1f, -2f, -3f), (dx8.View.M41, dx8.View.M42, dx8.View.M43));
        Assert.True((dx8.Dirty & EnbDX8DirtyMask.View) != 0);
        Assert.True((dx8.Dirty & EnbDX8DirtyMask.ViewIdentity) == 0);
    }
}
