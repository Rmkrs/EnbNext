using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbSimpleSceneRenderTests
{
    private sealed class LoggingScene(List<string> log) : EnbSimpleSceneClass
    {
        public override void PreRender() => log.Add("PreRender");
        public override void CustomizedRender(ref EnbRenderInfoClass rinfo, EnbDX8Wrapper dx8) => log.Add("CustomizedRender");
        public override void ProcessReleaseList() => log.Add("ProcessReleaseList");
    }

    private static EnbRenderInfoClass Info() => new(new EnbCameraClass());

    [Fact]
    public void ModeZeroRunsTheStepsInOrderAndSetsTheFog()
    {
        var log = new List<string>();
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        var scene = new LoggingScene(log) { FogEnabled = true, FogColor = new Vector3(0.5f, 0.25f, 1f), FogStart = 10f, FogEnd = 500f };
        var ri23_26 = Info();
        scene.Render(ref ri23_26, dx8);
        Assert.Equal(["PreRender", "CustomizedRender", "ProcessReleaseList"], log);
        Assert.Equal([$"SetRenderState 24 {BitConverter.SingleToUInt32Bits(10f):X}", $"SetRenderState 25 {BitConverter.SingleToUInt32Bits(500f):X}"], device.Calls);
        Assert.True(dx8.FogOn);
        Assert.Equal(0x7F3FFFu, dx8.FogColor);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 2)]
    [InlineData(3, 1)]
    public void OverlayModesWalkAgainInWireframe(int mode, int walks)
    {
        var log = new List<string>();
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        var scene = new LoggingScene(log) { PolygonMode = mode };
        var ri = Info();
        scene.Render(ref ri, dx8);
        Assert.Equal(["PreRender", .. Enumerable.Repeat("CustomizedRender", walks), "ProcessReleaseList"], log);
        Assert.True(dx8.TexturesEnabled);
        Assert.Equal(walks == 2, device.Calls.Contains("SetRenderState 8 2") && device.Calls.Contains("SetRenderState 2F 7"));
    }

    [Fact]
    public void ThePlainSceneCompletes()
    {
        var scene = new EnbSimpleSceneClass { VisibilityChecked = true };
        var ri45_26 = Info();
        scene.Render(ref ri45_26, new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() });
        Assert.False(scene.VisibilityChecked);
    }

    [Fact]
    public void BasePreRenderDoesNothing() => new EnbSimpleSceneClass().PreRender();
}
