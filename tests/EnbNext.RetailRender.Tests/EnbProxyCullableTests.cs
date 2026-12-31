using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbProxyCullableTests
{
    private static EnbRslRenderObjClass Make(byte flags = 0x18)
    {
        var obj = new EnbRslRenderObjClass(flags)
        {
            ObjectSphere = new EnbSphereClass { Center = new Vector3(1, 2, 3), Radius = 4 },
            ObjectBox = new EnbAABoxClass { Center = new Vector3(1, 2, 3), Extent = new Vector3(1, 2, 3) },
        };
        obj.SetPosition(new Vector3(10, 0, 0));
        return obj;
    }

    [Fact]
    public void TheRslObjectIsClass0x10001WithTheDefinitionFlagsAndNoSceneObjects()
    {
        var obj = new EnbRslRenderObjClass(0x58);
        Assert.Equal(0x10001, obj.GetClassId());
        Assert.Equal((byte)0x58, obj.SceneFlags);
        Assert.Equal((byte)0x58, obj.DefinitionFlags);
        Assert.Null(obj.ShadowSource);
        Assert.Null(obj.ProjectionTarget);
        Assert.Null(obj.CullObject);
        Assert.Equal(default, obj.ObjectBox);
        Assert.Equal(default, obj.ObjectSphere);
    }

    [Fact]
    public void TheCloneTakesTheDefinitionFlagsNotTheObjectFlags()
    {
        var obj = new EnbRslRenderObjClass(0x18) { SceneFlags = 0x40 };
        var clone = Assert.IsType<EnbRslRenderObjClass>(obj.Clone());
        Assert.Equal((byte)0x18, clone.SceneFlags);
    }

    [Fact]
    public void TheBoundsComeFromTheObjectSphereAndBox()
    {
        var obj = Make();
        // 004616A0: without a model the empty sphere 00BDC0A8 (EnbRslRenderObjSlotTests has the model's).
        Assert.Equal(default, obj.GetBoundingSphere());
        var box = obj.GetBoundingBox();
        Assert.Equal(new Vector3(11, 2, 3), box.Center);
        Assert.Equal(new Vector3(1, 2, 3), box.Extent);
    }

    [Fact]
    public void TheCullObjectTakesTheBoundingBoxOnce()
    {
        var obj = Make();
        obj.CreateCullObject();
        var cull = obj.CullObject!;
        Assert.Same(obj, cull.Owner);
        Assert.Null(cull.ProjectionTarget);
        Assert.Equal(new Vector3(11, 2, 3), cull.CullBox.Center);
        Assert.Equal(new Vector3(1, 2, 3), cull.CullBox.Extent);
        obj.CreateCullObject();
        Assert.Same(cull, obj.CullObject);
    }
}
