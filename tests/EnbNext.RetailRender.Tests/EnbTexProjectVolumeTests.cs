using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// The projector's projection setters 0093D6D0 / 00965020 and 0093D730 / 00965130, Set_Transform 00964FB0,
// Get_Transform 00965010 and the world box 0093E3A0 / 00965270 (008C3CF0, Set_Cull_Box 008C8DD0).
[Collection("RetailRenderStatics")]
public sealed class EnbTexProjectVolumeTests
{
    [Fact]
    public void ThePerspectiveSetterBuildsTheProjectionAndTheLocalBox()
    {
        var p = new EnbTexProjectClass();
        p.SetPerspectiveProjection(1.0f, 0.5f, 2f, 100f);
        Assert.Equal(1u, p.Flags & 1);
        Assert.Equal((1.0f, 0.5f, 2f, 100f), (p.HFov, p.VFov, p.ZNear, p.ZFar));
        Assert.Equal(1, p.Mapper!.Type);
        var m = p.Projection;
        Assert.Equal((float)(1.0 / Math.Tan(0.5f)), m.M11);
        Assert.Equal((float)(1.0 / Math.Tan(0.25f)), m.M22);
        Assert.Equal(-((100f + 0.1f) / (100f - 0.1f)), m.M33);
        Assert.Equal(-((100f * 0.2f) / (100f - 0.1f)), m.M34);
        Assert.Equal(-1f, m.M43);
        Assert.Equal(0f, m.M44);
        Assert.Equal(0f, m.M12);
        Assert.Equal(0f, m.M14);
        Assert.Equal(new Vector3(0f, 0f, -51f), p.LocalBox.Center);
        Assert.Equal((float)(Math.Tan(1.0f) * 0.5) * 100f, p.LocalBox.Extent.X);
        Assert.Equal((float)(Math.Tan(0.5f) * 0.5) * 100f, p.LocalBox.Extent.Y);
        Assert.Equal(49f, p.LocalBox.Extent.Z);
        // Identity transform: the world box and the cull box are the local box.
        Assert.Equal(p.LocalBox.Center, p.WorldBox.Center);
        Assert.Equal(p.LocalBox.Extent, p.WorldBox.Extent);
        Assert.Equal(p.LocalBox.Center, p.CullBox.Center);
        Assert.Equal(p.LocalBox.Extent, p.CullBox.Extent);
    }

    [Fact]
    public void TheOrthographicSetterBuildsTheProjectionAndClearsTheFlag()
    {
        var p = new EnbTexProjectClass();
        p.SetPerspectiveProjection(1.0f, 1.0f, 1f, 10f);
        p.SetOrthoProjection(-2f, 6f, -1f, 3f, 1f, 9f);
        Assert.Equal(0u, p.Flags & 1);
        Assert.Equal((-2f, 6f, -1f, 3f, 1f, 9f), (p.XMin, p.XMax, p.YMin, p.YMax, p.ZNear, p.ZFar));
        Assert.Equal(0, p.Mapper!.Type);
        var m = p.Projection;
        Assert.Equal(0.25f, m.M11);
        Assert.Equal(-0.5f, m.M14);
        Assert.Equal(0.5f, m.M22);
        Assert.Equal(-0.5f, m.M24);
        Assert.Equal(-2f / (9f - 0.1f), m.M33);
        Assert.Equal(-((9f + 0.1f) / (9f - 0.1f)), m.M34);
        Assert.Equal(0f, m.M43);
        Assert.Equal(1f, m.M44);
        Assert.Equal(new Vector3(2f, 1f, -5f), p.LocalBox.Center);
        Assert.Equal(new Vector3(4f, 2f, 4f), p.LocalBox.Extent);
    }

    [Fact]
    public void SetTransformMovesTheWorldBoxAndTheCullBox()
    {
        var p = new EnbTexProjectClass();
        p.SetOrthoProjection(-2f, 6f, -1f, 3f, 1f, 9f);
        // A quarter turn about z, then a translation.
        var t = new EnbMatrix3D { M12 = -1f, M21 = 1f, M33 = 1f, M14 = 5f, M24 = 6f, M34 = 7f };
        p.SetTransform(t);
        Assert.Equal(t, p.GetTransform());
        var b = p.WorldBox;
        Assert.Equal(new Vector3(5f - 1f, 6f + 2f, 7f - 5f), b.Center);
        Assert.Equal(new Vector3(4f, 2f, 4f), b.Extent);
        Assert.Equal((0f, -1f, 0f, 1f, 0f, 0f, 0f, 0f, 1f), (b.M11, b.M12, b.M13, b.M21, b.M22, b.M23, b.M31, b.M32, b.M33));
        Assert.Equal(b.Center, p.CullBox.Center);
        Assert.Equal(new Vector3(2f, 4f, 4f), p.CullBox.Extent);
        Assert.Same(p.ProjectionBox, p.PeekMaterialPass()!.Projector);
    }
}
