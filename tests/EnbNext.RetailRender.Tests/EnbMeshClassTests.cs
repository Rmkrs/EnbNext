namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbMeshClassTests
{
    [Fact]
    public void DefaultMeshesTakeConsecutiveUniqueIds()
    {
        int start = EnbMeshClass.NextUniqueId;
        var first = new EnbMeshClass();
        var second = new EnbMeshClass();
        Assert.Equal(start, first.UniqueId);
        Assert.Equal(start + 1, second.UniqueId);
        Assert.Null(first.Model);
        Assert.Equal(1, first.RefCount);
    }

    [Fact]
    public void CloneSharesTheModelAndTakesANewId()
    {
        var model = new EnbMeshModelClass { Name = "SHIP01.HULL" };
        var source = new EnbMeshClass { Model = model, Bits = (EnbRenderObjBits)0x4601, NativeScreenSize = 0.25f, TransformIsIdentity = true, RefCount = 3 };
        source.Sphere.Radius = 7;
        source.Box.Extent = new System.Numerics.Vector3(2);
        source.Transform.M14 = 5;
        source.AddToScene(new RecordingSceneClass());
        source.UserData = "x";
        var clone = Assert.IsType<EnbMeshClass>(source.Clone());
        Assert.NotSame(source, clone);
        Assert.Same(model, clone.Model);
        Assert.NotEqual(source.UniqueId, clone.UniqueId);
        Assert.Equal(source.Bits, clone.Bits);
        Assert.Equal(source.Transform, clone.Transform);
        Assert.Equal(source.Sphere, clone.Sphere);
        Assert.Equal(source.Box, clone.Box);
        Assert.Equal(0.25f, clone.NativeScreenSize);
        Assert.True(clone.TransformIsIdentity);
        Assert.Null(clone.Scene); Assert.Null(clone.Container); Assert.Null(clone.UserData); Assert.Null(clone.Hook);
        Assert.Equal(1, clone.RefCount);
        clone.SetTransform(EnbMatrix3D.Identity);
        Assert.Equal(5f, source.Transform.M14);
    }

    [Fact]
    public void ClassIdNameAndHiddenAreTheMeshs()
    {
        var mesh = new EnbMeshClass { Model = new EnbMeshModelClass { Name = "SHIP01.HULL" } };
        Assert.Equal(0, mesh.GetClassId());
        Assert.Equal("SHIP01.HULL", mesh.GetName());
        Assert.True(mesh.IsNotHiddenAtAll());
    }
}
