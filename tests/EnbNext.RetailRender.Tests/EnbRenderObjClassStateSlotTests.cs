namespace EnbNext.RetailRender.Tests;

public sealed class EnbRenderObjClassStateSlotTests
{
    [Fact]
    public void HiddenStatesClearOnlyTheirBit()
    {
        var obj = new TestRenderObjClass();
        Assert.True(obj.IsNotHiddenAtAll());
        obj.SetHidden(true);
        Assert.Equal((EnbRenderObjBits)0x401, obj.Bits);
        Assert.False(obj.IsNotHiddenAtAll());
        obj.SetHidden(false);
        Assert.True(obj.IsNotHiddenAtAll());
        obj.SetAnimationHidden(true);
        Assert.Equal((EnbRenderObjBits)0x201, obj.Bits);
        Assert.False(obj.IsNotHiddenAtAll());
        obj.SetAnimationHidden(false);
        Assert.Equal((EnbRenderObjBits)0x601, obj.Bits);
    }

    [Fact]
    public void TranslucentTogglesOnlyItsBit()
    {
        var obj = new TestRenderObjClass();
        obj.SetTranslucent(true);
        Assert.True(obj.IsTranslucent());
        Assert.Equal((EnbRenderObjBits)0x4601, obj.Bits);
        obj.SetTranslucent(false);
        Assert.False(obj.IsTranslucent());
        Assert.Equal((EnbRenderObjBits)0x601, obj.Bits);
    }

    [Fact]
    public void CollisionTypeKeepsTheHighBitsAndTheCollisionBit()
    {
        var obj = new TestRenderObjClass { Bits = (EnbRenderObjBits)0x20601 };
        obj.SetCollisionType(0x2E);
        Assert.Equal((EnbRenderObjBits)0x2062F, obj.Bits);
        obj.SetCollisionType(0);
        Assert.Equal(0x01u, (uint)obj.Bits & 0xFF);
        Assert.Equal(0x20600u, (uint)obj.Bits & ~0xFFu);
    }
}
