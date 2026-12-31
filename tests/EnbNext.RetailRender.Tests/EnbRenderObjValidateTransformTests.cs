namespace EnbNext.RetailRender.Tests;

public sealed class EnbRenderObjValidateTransformTests
{
    [Fact]
    public void WithoutAContainerTheIdentityByteIsRecomputed()
    {
        var obj = new TestRenderObjClass();
        obj.Transform = EnbMatrix3D.Identity;
        obj.TransformIsIdentity = false;
        obj.ValidateTransform();
        Assert.True(obj.TransformIsIdentity);
        var moved = EnbMatrix3D.Identity; moved.M14 = 5f;
        obj.Transform = moved;
        obj.ValidateTransform();
        Assert.False(obj.TransformIsIdentity);
    }

    [Fact]
    public void WithACleanContainerTheIdentityByteIsRecomputed()
    {
        var container = new RecordingHLodMember("C");
        var obj = new TestRenderObjClass();
        obj.SetContainer(container);
        container.Bits &= ~EnbRenderObjBits.SubObjectTransformsDirty;
        obj.Transform = EnbMatrix3D.Identity;
        obj.TransformIsIdentity = false;
        obj.ValidateTransform();
        Assert.True(obj.TransformIsIdentity);
        Assert.DoesNotContain("UpdateSubObjectTransforms", container.Calls);
    }

    [Fact]
    public void ADirtyContainerUpdatesThenTheByteIsRecomputed()
    {
        var container = new RecordingHLodMember("C");
        var obj = new TestRenderObjClass();
        obj.SetContainer(container);
        container.Bits |= EnbRenderObjBits.SubObjectTransformsDirty;
        obj.Transform = EnbMatrix3D.Identity;
        obj.TransformIsIdentity = false;
        obj.ValidateTransform();
        Assert.Contains("UpdateSubObjectTransforms", container.Calls);
        Assert.True(obj.TransformIsIdentity);
    }
}
