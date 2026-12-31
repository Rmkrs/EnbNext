using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbRenderObjClassTransformTests
{
    [Fact]
    public void SetTransformSetsTheIdentityByteAndClearsBoundsValid()
    {
        var obj = new TestRenderObjClass();
        obj.Bits |= EnbRenderObjBits.BoundsValid;
        obj.SetTransform(EnbMatrix3D.Identity);
        Assert.True(obj.TransformIsIdentity);
        Assert.Equal((EnbRenderObjBits)0, obj.Bits & EnbRenderObjBits.BoundsValid);
        var moved = EnbMatrix3D.Identity; moved.M24 = 2;
        obj.SetTransform(moved);
        Assert.False(obj.TransformIsIdentity);
        Assert.Equal(2f, obj.Transform.M24);
    }

    [Fact]
    public void SetPositionRecomputesFromTheWholeMatrix()
    {
        var obj = new TestRenderObjClass();
        obj.SetTransform(EnbMatrix3D.Identity);
        obj.Bits |= EnbRenderObjBits.BoundsValid;
        obj.SetPosition(Vector3.Zero);
        Assert.True(obj.TransformIsIdentity);
        Assert.Equal((EnbRenderObjBits)0, obj.Bits & EnbRenderObjBits.BoundsValid);
        obj.SetPosition(new Vector3(1, 0, 0));
        Assert.False(obj.TransformIsIdentity);
        Assert.Equal(1f, obj.Transform.M14);
    }

    [Fact]
    public void ValidateTransformUpdatesTheTopContainerWhenAnyContainerIsDirty()
    {
        var top = new TestRenderObjClass();
        var middle = new TestRenderObjClass { Bits = EnbRenderObjBits.SubObjectTransformsDirty };
        var obj = new TestRenderObjClass();
        middle.SetContainer(top);
        obj.SetContainer(middle);
        Assert.False(obj.TransformIsIdentity);
        obj.ValidateTransform();
        Assert.Equal(1, top.SubObjectTransformUpdates);
        Assert.Equal(0, middle.SubObjectTransformUpdates);
        Assert.True(obj.TransformIsIdentity);
    }

    [Fact]
    public void ValidateTransformWithNoDirtyContainerOnlyRecomputesTheIdentityByte()
    {
        var top = new TestRenderObjClass();
        var obj = new TestRenderObjClass { Bits = EnbRenderObjBits.SubObjectTransformsDirty };
        obj.SetContainer(top);
        obj.ValidateTransform();
        Assert.Equal(0, top.SubObjectTransformUpdates);
        Assert.Equal(0, obj.SubObjectTransformUpdates);
        // 00941D90 recomputes +0x78 on every call: the identity transform reads as identity.
        Assert.Equal(obj.Transform.IsIdentityBits(), obj.TransformIsIdentity);
        Assert.True(obj.TransformIsIdentity);
    }
}
