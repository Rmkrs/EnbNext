using System.Numerics;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbMeshBoundsTests
{
    private static EnbMeshClass Mesh(EnbMeshModelBits bits = EnbMeshModelBits.None)
    {
        var model = new EnbMeshModelClass
        {
            Bits = bits, SphereCenter = Vector3.Zero, SphereRadius = 2f,
            BoxMin = new Vector3(-1, -2, -3), BoxMax = new Vector3(1, 2, 3),
        };
        var mesh = new EnbMeshClass { Model = model };
        mesh.SetPosition(new Vector3(10, 0, 0));
        return mesh;
    }

    [Fact]
    public void MeshBoundsFollowTheTransform()
    {
        var mesh = Mesh();
        var box = mesh.GetBoundingBox();
        Assert.Equal(new Vector3(10, 0, 0), mesh.Sphere.Center);
        Assert.Equal(2f, mesh.Sphere.Radius);
        Assert.Equal(new Vector3(10, 0, 0), box.Center);
        Assert.Equal(new Vector3(1, 2, 3), box.Extent);
        Assert.NotEqual((EnbRenderObjBits)0, mesh.Bits & EnbRenderObjBits.BoundsValid);
    }

    [Fact]
    public void CameraFacingModelTakesTheBoxFromTheSphere()
    {
        var mesh = Mesh(EnbMeshModelBits.CameraFacing);
        var box = mesh.GetBoundingBox();
        Assert.Equal(new Vector3(10, 0, 0), box.Center);
        Assert.Equal(new Vector3(2), box.Extent);
    }

    [Fact]
    public void SecondGetDoesNotRecompute()
    {
        var mesh = Mesh();
        mesh.GetBoundingBox();
        mesh.Model!.BoxMax = new Vector3(50);
        Assert.Equal(new Vector3(1, 2, 3), mesh.GetBoundingBox().Extent);
        mesh.SetPosition(new Vector3(10, 0, 0));
        Assert.NotEqual(new Vector3(1, 2, 3), mesh.GetBoundingBox().Extent);
    }

    [Fact]
    public void TransformBoundingBoxUsesAbsoluteRotation()
    {
        // 90 degrees about Z: x -> y, y -> -x.
        var m = new EnbMatrix3D { M12 = -1, M21 = 1, M33 = 1, M14 = 5 };
        var box = EnbAABoxClass.TransformBoundingBox(m, new EnbAABoxClass { Center = new Vector3(1, 0, 0), Extent = new Vector3(1, 2, 3) });
        Assert.Equal(new Vector3(5, 1, 0), box.Center);
        Assert.Equal(new Vector3(2, 1, 3), box.Extent);
    }

    [Fact]
    public void BaseObjectVolumesKeepTheCurrentOnes()
    {
        var obj = new TestRenderObjClass();
        obj.SetPosition(new Vector3(0, 3, 0));
        var box = obj.GetBoundingBox();
        Assert.Equal(new Vector3(0, 3, 0), box.Center);
        Assert.Equal(Vector3.One, box.Extent);
        Assert.Equal(new Vector3(0, 3, 0), obj.Sphere.Center);
    }
}
