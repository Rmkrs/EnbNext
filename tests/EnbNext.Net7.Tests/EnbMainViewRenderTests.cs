using EnbNext.Engine;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.Net7.Tests;

/// <summary>MainView vt+0xC Render 0050CAE0 outside the three mode frames. The mode and initializing frames are in
/// EnbMainViewHostTests; the dispatch 00744690 in EnbLivePresentationTests.</summary>
public sealed class EnbMainViewRenderTests
{
    private sealed class Client(List<string> log, int mode) : IEnbMainViewFrameClient
    {
        public bool Byte1155 => false;
        public int Value115C => 0;
        public int DefaultLandPoly => 0;
        public int DefaultLandDetail => 0;
        public int DefaultSpacePoly => 0;
        public int DefaultTextureReduction => 0;
        public IEnbMainViewSClient? GetSClient() => null;
        public int Mode => mode;
        public void RebuildAvatarCache() { }
        public void FlushAudioCache() { }
        public void ReportAssertionFailure(uint message, uint file, int line) => log.Add($"assert {message:X8} {file:X8} {line:X}");
        public bool Byte10 => false;
        public uint Time10BC => 0;
        public long Time10C0 => 0;
        public float Time1390 => 0f;
        public float FogStart10EC => 0f;
        public float FogEnd10F0 => 0f;
        public bool Byte10F8 => false;
        public bool Byte10F9 => false;
        public float Fog10FC => 0f;
        public float Fog1100 => 0f;
        public bool Byte10FA => false;
        public bool Byte1198 => false;
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Render_AnOtherModeAssertsAndRestoresTheCamera(int mode)
    {
        var log = new List<string>();
        var camera = new EnbCameraClass { DepthMin = 0.25f, DepthMax = 0.5f };
        camera.SetClipPlanes(3f, 300f);
        var view = new EnbMainView { Camera = camera, Client = new Client(log, mode) };
        Assert.Equal(1, view.Render(true));
        Assert.Equal(["assert 00B6E944 00B762D0 194"], log);
        Assert.Equal((3f, 300f, 0f, 1f), (camera.ZNear, camera.ZFar, camera.DepthMin, camera.DepthMax));
        Assert.False(camera.ProjectionValid);
    }

    [Fact]
    public void MainViewIsAClientView()
    {
        IEnbClientView view = new EnbMainView();
        Assert.IsAssignableFrom<IEnbClientView>(view);
    }
}
