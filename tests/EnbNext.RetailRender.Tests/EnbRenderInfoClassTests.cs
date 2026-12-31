namespace EnbNext.RetailRender.Tests;

public sealed class EnbRenderInfoClassTests
{
    [Fact]
    public void NewRenderInfoHasTheCameraNoPassesAndNoFlags()
    {
        var camera = new EnbCameraClass();
        var info = new EnbRenderInfoClass(camera);
        Assert.Same(camera, info.Camera);
        Assert.True(info.LightEnvironment.IsNull);
        Assert.Null(info.OffscreenTarget);
        Assert.Equal(0, info.PassCount);
        Assert.Equal(0, info.PassOverflow);
        Assert.Equal(31, ((Span<object?>)info.Passes).Length);
        Assert.Equal(32, ((Span<uint>)info.OverrideFlags).Length);
        Assert.Equal(0, info.OverrideDepth);
        Assert.Equal(0u, info.CurrentOverrideFlags());
    }

    [Fact]
    public void CurrentFlagsAreTheTopOfTheStack()
    {
        var info = new EnbRenderInfoClass(new EnbCameraClass());
        info.OverrideFlags[1] = 4; info.OverrideDepth = 1;
        Assert.Equal(4u, info.CurrentOverrideFlags());
    }
}

/// <summary>RenderInfoClass (00930F80) and SpecialRenderInfoClass (009310B0) are values built in the caller's frame; the
/// special info's head is the RenderInfo every vt+0x24 user gets by ref.</summary>
public sealed class EnbRenderInfoValueTypeTests
{
    [Fact]
    public void BothAreValueTypes()
    {
        Assert.True(typeof(EnbRenderInfoClass).IsValueType);
        Assert.True(typeof(EnbSpecialRenderInfoClass).IsValueType);
    }

    [Fact]
    public void SpecialHeadIsTheSameStorage()
    {
        var camera = new EnbCameraClass();
        var special = new EnbSpecialRenderInfoClass(camera, 1);
        Assert.Same(camera, special.Head.Camera);
        Assert.Equal(1, special.RenderType);
        Push(ref special.Head, 7u);
        Assert.Equal(1, special.Head.OverrideDepth);
        Assert.Equal(7u, special.Head.CurrentOverrideFlags());
    }

    [Fact]
    public void PassesByRefMutateTheCallersInfo()
    {
        var info = new EnbRenderInfoClass(new EnbCameraClass());
        Push(ref info, 3u);
        Assert.Equal(3u, info.CurrentOverrideFlags());
        info.PushPass(null);
        info.PushPass(null);
        Assert.Equal(2, info.PassCount);
        info.PopPass();
        Assert.Equal(1, info.PassCount);
    }

    [Fact]
    public void PassStackOverflowsAt31()
    {
        var info = new EnbRenderInfoClass(new EnbCameraClass());
        for (int i = 0; i < 33; i++) info.PushPass(null);
        Assert.Equal(31, info.PassCount);
        Assert.Equal(2, info.PassOverflow);
    }

    private static void Push(ref EnbRenderInfoClass info, uint flags) => info.PushOverrideFlags(flags);
}
