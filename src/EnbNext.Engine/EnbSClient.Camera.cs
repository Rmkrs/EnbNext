using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the cameras need of the sclient, and what the others ask it about its camera.</summary>
public unsafe partial class EnbSClient
{
    /// <summary>+0x13AC: what the ship docks at, or leaves. The packet 00739FF0 writes it; 0xFFFFFFFF behind the question to the server.</summary>
    public uint DockTargetId13AC;

    /// <summary>+0x13B4: what the tractor beam pulls (00739FF0).</summary>
    public uint TractorTargetId13B4;

    /// <summary>+0x13B8: the planet the player lands on.</summary>
    public uint LandingTargetId13B8;

    /// <summary>+0x13BC: the gate the ship flies through (00739FF0).</summary>
    public uint GateTargetId13BC;

    /// <summary>Not in the original client: how far control and the mouse turn the camera (the player's option); 1 is as it is at first.</summary>
    public float CameraTurnSpeed { get; set; } = 1f;

    void IEnbInterfaceClient.SetLandingTarget13B8(uint id) => LandingTargetId13B8 = id;

    bool IEnbInterfaceClient.IsCameraOptionOn(int cameraEvent) => (Camera as EnbCameraManager)?.IsEnabled(cameraEvent) ?? false;

    int? IEnbMusicPlace.CameraState => (int?)(Camera as EnbCameraManager)?.Current;

    /// <summary>0079B600 of the camera, as the cockpit asks it (0056B063, 0058247D, 00582CFA).</summary>
    public bool IsCameraAway => Camera is EnbCameraManager { IsAway: true };

    // 00744E50
    private static readonly EnbSignalHandler<EnbCameraModuleEvent> s_onChase = static (object target, ref EnbCameraModuleEvent _, nuint _, object? _) => ((EnbSClient)target).BindBridge();

    /// <summary>0074177D..007417DF: the camera takes the mode that is on. Without any mode (no file): it stays, where retail reads through the null.</summary>
    public void TakeCameraMode()
    {
        if (CameraModes.Count > CameraModes.Current) (Camera as EnbCameraManager)?.Take(in CameraModes[CameraModes.Current], CameraModes.Current == 0);
    }

    /// <summary>00744C10: while the camera is behind the ship and the mode is the view from it (0), the bridge stands in the main view's scene (vt+0x78, +0x120); else in none.</summary>
    public void BindBridge()
    {
        if (Bridge128C is not { } bridge) return;
        if (Camera is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B989EC, SourceFile, 0x814);
            return;
        }

        bool shown = MainView1354 is { } view && ReferenceEquals(ActiveView1350, view) && CameraModes.Current == 0 && ShowsBridge1178 && Camera is EnbCameraManager { Chase.IsOn: true };
        bridge.SwitchHeld(shown ? MainView1354!.Scene120 : null);
    }

    // The way of the warp, +0x40 of the radar (007BD960). Without a radar: none, as an empty one.
    private EnbNavigationRoute? WarpRoute => (MainView1354?.Radar80 as EnbRadarSystem)?.Warp40;

    /// <summary>00846830 of the way of the warp: the ship is on its way to the last point; also without a way.</summary>
    public bool IsWarpAtLastPoint() => WarpRoute?.List.IsAtLast ?? true;

    /// <summary>008467F0 of the way of the warp: the point to which the ship is on its way.</summary>
    public EnbClientGameObject? GetWarpPoint() => FindClientObjectByObjectId(WarpRoute?.List.CurrentId ?? uint.MaxValue);
}
