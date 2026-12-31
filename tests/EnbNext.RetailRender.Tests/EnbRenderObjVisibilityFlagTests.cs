namespace EnbNext.RetailRender.Tests;

public sealed class EnbRenderObjVisibilityFlagTests
{
    private const EnbRenderObjBits All = EnbRenderObjBits.Visible | EnbRenderObjBits.NotHidden | EnbRenderObjBits.NotAnimationHidden;

    [Fact]
    public void ReallyVisibleNeedsAllThreeBits()
    {
        var obj = new TestRenderObjClass();
        obj.Bits |= All;
        Assert.True(obj.IsReallyVisible());
        foreach (var bit in new[] { EnbRenderObjBits.Visible, EnbRenderObjBits.NotHidden, EnbRenderObjBits.NotAnimationHidden })
        {
            obj.Bits = (obj.Bits | All) & ~bit;
            Assert.False(obj.IsReallyVisible());
        }
        obj.Bits = (obj.Bits | All) & ~EnbRenderObjBits.Visible;
        Assert.True(obj.IsNotHiddenAtAll());
    }

    [Fact]
    public void SetVisibleTogglesOnly0x100()
    {
        var obj = new TestRenderObjClass();
        obj.Bits = EnbRenderObjBits.NotHidden | EnbRenderObjBits.ForceVisible;
        obj.SetVisible(true);
        Assert.Equal(EnbRenderObjBits.NotHidden | EnbRenderObjBits.ForceVisible | EnbRenderObjBits.Visible, obj.Bits);
        obj.SetVisible(false);
        Assert.Equal(EnbRenderObjBits.NotHidden | EnbRenderObjBits.ForceVisible, obj.Bits);
        Assert.Equal(0x100u, (uint)EnbRenderObjBits.Visible);
    }

    [Fact]
    public void ForceVisibleFollows0x800()
    {
        var obj = new TestRenderObjClass();
        obj.Bits &= ~EnbRenderObjBits.ForceVisible;
        Assert.False(obj.IsForceVisible());
        obj.Bits |= EnbRenderObjBits.ForceVisible;
        Assert.True(obj.IsForceVisible());
        Assert.Equal(0x800u, (uint)EnbRenderObjBits.ForceVisible);
    }
}
