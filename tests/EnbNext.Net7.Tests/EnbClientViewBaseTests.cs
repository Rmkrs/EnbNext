using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.Net7.Tests;

/// <summary>The client view base's render resources: ClientViewInitializeRenderResources 0065A820,
/// ClientViewConfigureCameras 0065AB10, the release 0065B4A0.</summary>
public sealed class EnbClientViewBaseTests
{
    private sealed class Ui(List<string> log) : IEnbClientViewUi
    {
        public readonly object O34 = new();
        public object? CreateAndAttachObject34(EnbUiView view, IEnbMainViewUiView view1C, EnbCameraClass? camera20)
        {
            log.Add($"34 {ReferenceEquals(view1C, view.View1C)} {ReferenceEquals(camera20, view.Camera20)} {view.UiBoundsMax40.X}");
            return O34;
        }
        public void ReleaseObjects(EnbUiView view, object? object34)
            => log.Add($"release {ReferenceEquals(object34, O34)} {view.Scene24 != null}");
        public void UpdateUiSystems(EnbUiView view, object? object34) => log.Add("update");
        public void UpdateInterfaceShake(EnbMainView view) => log.Add("shake");
    }

    private static Vector3 Position(EnbCameraClass c) => new(c.Transform.M14, c.Transform.M24, c.Transform.M34);

    [Fact]
    public void InitializeMakesTheFourObjectsAndConfiguresTheMainViewCameras()
    {
        var log = new List<string>();
        var ui = new Ui(log);
        var view = new EnbMainView { ClientViewUi = ui };
        view.InitializeClientViewRenderResources();

        Assert.Equal(["34 True True 320"], log);
        Assert.NotNull(view.Gadgets2C);
        Assert.Null(view.Tooltip30); // no text styles here
        Assert.Same(ui.O34, view.Object34);
        var uiView = Assert.IsType<EnbClientUiView>(view.View1C);
        Assert.False(uiView.FogEnabled);
        Assert.False(uiView.Byte98);
        Assert.False(uiView.Byte99);
        Assert.False(view.Scene24!.FogEnabled);
        Assert.IsType<EnbSimpleSceneClass>(view.Scene24);

        var c = view.Camera28!;
        Assert.Equal(new Vector2(-1f, -1f), c.ViewPlaneMin);
        Assert.Equal(new Vector2(1f, 1f), c.ViewPlaneMax);
        Assert.Equal(1f, c.AspectRatio);
        Assert.Equal(new Vector3(0f, 0f, 1f), Position(c));
        Assert.Equal(BitConverter.Int32BitsToSingle(0x3DCCCCCD), c.ZNear);
        Assert.Equal(10f, c.ZFar);
        Assert.False(c.ProjectionValid);

        var u = view.Camera20!;
        Assert.Equal(new Vector2(-1f, -0.75f), u.ViewPlaneMin);
        Assert.Equal(new Vector2(1f, 0.75f), u.ViewPlaneMax);
        Assert.Equal(2f / 1.5f, u.AspectRatio);
        Assert.Equal(new Vector3(0f, 0f, 320f), Position(u));
        Assert.Equal(300f, u.ZNear);
        Assert.Equal(1000f, u.ZFar);
        Assert.True(u.ProjectionValid);
        Assert.Equal(new Vector2(-320f, -240f), view.UiBoundsMin38);
        Assert.Equal(new Vector2(320f, 240f), view.UiBoundsMax40);
        Assert.Same(u, view.GetUiCamera());
    }

    [Theory]
    [InlineData(1, -1f, -1f, 1f, 0.1f, 10f, 1f)]
    [InlineData(2, -0.5f, -0.375f, 640f, 100f, 2000f, 0.5f)]
    [InlineData(3, -1f, -0.75f, 320f, 1f, 800f, 1f)]
    [InlineData(5, -1f, -0.75f, 320f, 1f, 800f, 1f)]
    [InlineData(6, -1f, -0.75f, 320f, 1f, 800f, 1f)]
    public void ConfigureCamerasFollowsTheViewType(int type, float minX, float minY, float z, float znear, float zfar, float depthMax)
    {
        var view = new EnbMainView { ViewType18 = type, Camera28 = new EnbCameraClass(), Camera20 = new EnbCameraClass() };
        view.ConfigureCameras();
        var u = view.Camera20;
        Assert.Equal(new Vector2(minX, minY), u.ViewPlaneMin);
        Assert.Equal(new Vector3(0f, 0f, z), Position(u));
        Assert.Equal(type == 1 ? BitConverter.Int32BitsToSingle(0x3DCCCCCD) : znear, u.ZNear);
        Assert.Equal(zfar, u.ZFar);
        Assert.Equal(depthMax, u.DepthMax);
        Assert.Equal(new Vector2(z * minX, z * minY), view.UiBoundsMin38);
        Assert.Equal(type == 5 ? 3000f : 10f, view.Camera28.ZFar);
        Assert.Equal(type == 5 ? 1f : BitConverter.Int32BitsToSingle(0x3DCCCCCD), view.Camera28.ZNear);
    }

    [Fact]
    public void AnOtherTypeLeavesTheCamerasAndNoUiCameraReports()
    {
        var view = new EnbMainView { ViewType18 = 7, Camera28 = new EnbCameraClass() };
        var log = new List<string>();
        view.ReportFailIfTriggered = (m, f, l) => log.Add($"{m:X8} {f:X8} {l:X}");
        view.ConfigureCameras();
        Assert.Equal(["00B78CB0 00B8C5BC EA"], log);
        Assert.Equal(new Vector2(-1f, -1f), view.UiBoundsMin38);
        Assert.Equal(new Vector2(1f, 1f), view.UiBoundsMax40);
        Assert.Equal(1f, view.Camera28.ZNear);
    }

    [Fact]
    public void ReleaseClearsTheSceneTheViewAndTheSceneCameraButKeepsTheUiCamera()
    {
        var log = new List<string>();
        var ui = new Ui(log);
        var view = new EnbMainView { ClientViewUi = ui };
        view.InitializeClientViewRenderResources();
        var camera20 = view.Camera20;
        log.Clear();
        view.ReleaseClientViewRenderResources();
        Assert.Equal(["release True True"], log);
        Assert.Null(view.Scene24);
        Assert.Null(view.View1C);
        Assert.Null(view.Camera28);
        Assert.Null(view.Tooltip30);
        Assert.Null(view.Object34);
        Assert.Same(camera20, view.Camera20);
        Assert.NotNull(view.Gadgets2C);
    }
}
