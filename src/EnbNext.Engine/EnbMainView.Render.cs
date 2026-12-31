using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A client view as the sclient renders it each frame: vt+0xC(flag) (thiscall, RET 4).</summary>
public interface IEnbClientView
{
    /// <summary>vt+0xC: the view's per-frame render; a non-zero result is WW3DBeginRender's failure or an assert.</summary>
    int Render(bool flag);
}

/// <summary>The object 00443020 reads at o +4: its own +4.</summary>
public interface IEnbBackLinked
{
    /// <summary>+4</summary>
    object? Field4 { get; }
}

/// <summary>The view at sclient +0x1368 as SClientProcessPackets 007427C0 renders it.</summary>
public interface IEnbStallView : IEnbClientView
{
    /// <summary>byte +0x68 (the decompile's [0x1A] of the int view).</summary>
    bool Byte68 { get; }
}

/// <summary>The sclient's per-frame view dispatch.</summary>
public static class EnbSClientViewDispatch
{
    /// <summary>00443020 (fastcall): EAX = o +4; zero -> AL = 0; else AL = (o == EAX +4).</summary>
    public static bool HeldBack(object o, IEnbBackLinked? field4)
        => field4 is not null && ReferenceEquals(o, field4.Field4);
}

/// <summary>MainView vt+0xC (vtable 00AECF78 +0xC = 00AECF84 -> thunk 0040F038) and its initializing
/// frame.</summary>
public sealed partial class EnbMainView : EnbClientView
{
    /// <summary>+0x80: the radar system (null skips it, as 00514930 tests it).</summary>
    public IEnbMainViewRadar? Radar80;

    /// <summary>+0x84: the radar in the gutter; made and freed with the scenes of the view.</summary>
    public EnbGutterRadar? GutterRadar84;

    // In 0050BA60 (0050BC25..0050BCB9), behind the dazzle handler: the radar system, then the radar in the gutter in the scene of the interface (vt+0x50). Only the sclient has them.
    private void MakeRadars(IEnbMainViewOptions options)
    {
        if (Client is not EnbSClient client) return;
        Radar80 = new EnbRadarSystem(client) { Options = options as EnbOptionsManager };
        GutterRadar84 = new EnbGutterRadar(client, GetScene()!) { Options = options };
    }

    // In 0050C2F0, behind the dazzle layer.
    private void ReleaseRadars()
    {
        (Radar80 as EnbRadarSystem)?.Destroy();
        Radar80 = null;
        GutterRadar84?.Destroy();
        GutterRadar84 = null;
    }

    /// <summary>00512A00, once a frame (SClientRunFrame): the radar system goes through the objects for the gutter and for <paramref name="starMap"/> (007C8DB0(1) of +0xA8 of the player's windows
    /// +0x1284), what they make lies in the lowest layer. No radar system: nothing.</summary>
    public void RefreshRadar(IEnbRadarStarMap? starMap)
    {
        if (Radar80 is not EnbRadarSystem radar || GetWorldScene() is not { } scene) return;
        var sort = new EnbLocalInterfaceSort(this, false);
        radar.Refresh(GutterRadar84, starMap, scene);
        if (EnbOwnInterface.IsHidden) radar.SetUnderMouse(null); // a click takes no target then
        sort.Close();
    }

    /// <summary>vt+0x18 = 00514930 (thiscall, RET 4; the argument is not read): +0x80 set -> 007BCA40.</summary>
    public override void SetPresented(bool presented) => Radar80?.Refresh();

    /// <summary>ConfigureActiveCameraForClientState 0050CAE0 (thiscall, RET 4; the argument is not read): the camera
    /// +0x12C's clip planes (00945950); the client's +0x1198 set: MainViewRenderInitializing 0050DA00 (thunk 0040ADEE).
    /// Otherwise by the client's mode +0x136C: 0 the space frame 0050E090 (thunk 0041824B), 1 the planet frame 0050E6E0
    /// (0041040B), 5 the gas giant frame 0050DB20 (004025B8), each with (znear, zfar); any other:
    /// ReportAssertionFailure(00B6E944, 00B762D0, 0x194), CameraSetClipPlanes 00945930 of the saved planes, +0xBC = 0,
    /// +0xC0 = 1.0, return 1.</summary>
    public override int Render(bool flag)
    {
        var camera = Camera!;
        camera.GetClipPlanes(out float znear, out float zfar);
        var client = FrameClient;
        if (client.Byte1198) return RenderInitializing();
        if (ScenePicture is not { } picture) return RenderMode(client, camera, znear, zfar);
        picture.Begin();
        try { return RenderMode(client, camera, znear, zfar); }
        finally { picture.End(); }
    }

    /// <summary>The client loads: <see cref="RenderInitializing"/>.</summary>
    public override bool IsWaiting => FrameClient.Byte1198;

    /// <summary>Not in the original client: better graphics between the world and the interface; null draws as retail does.</summary>
    public IEnbScenePicture? ScenePicture;

    private int RenderMode(IEnbMainViewFrameClient client, EnbCameraClass camera, float znear, float zfar)
    {
        switch (client.Mode)
        {
            case 0: return RenderSpaceFrame(znear, zfar);
            case 1: return RenderPlanetFrame(znear, zfar);
            case 5: return RenderGasGiantFrame(znear, zfar);
        }
        client.ReportAssertionFailure(0x00B6E944, 0x00B762D0, 0x194);
        camera.SetClipPlanes(znear, zfar);
        camera.DepthMin = 0f;
        camera.DepthMax = 1f;
        return 1;
    }

    /// <summary>MainViewRenderInitializing 0050DA00 (fastcall): WW3DBeginRender(no target clear, clear z, (0, 0, 0), no
    /// callback) 00917AC0, a non-zero result returned; else MainViewRenderBoundSceneObjects 0050D520 (thunk 00410A96) and
    /// WW3DEndRender(1) 00918120; 0. The profiler scope "MainView::Render_Initializing" is not render code.</summary>
    public int RenderInitializing()
    {
        int result = EnbWW3D.BeginRender(false, true, Vector3.Zero, null);
        if (result != 0) return result;
        RenderBoundSceneObjects();
        EnbWW3D.EndRender(true);
        return 0;
    }
}
