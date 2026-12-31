using System.Globalization;
using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The object at sclient +0x128C as 0050D520 reads it (its maker is outside this trace).</summary>
public interface IEnbMainViewBoundTarget
{
    /// <summary>+0x14: only tested for non-zero.</summary>
    object? Model14 { get; }
    /// <summary>+0x28: the matrix the camera takes (vt+0x50) for the bound scene.</summary>
    EnbMatrix3D Transform28 { get; }
}

/// <summary>The debug overlay 0050D520 draws with the client's +0x1155 set (EnbMainViewDebugOverlay; the text object
/// +0x13C4).</summary>
public interface IEnbMainViewDebugOverlay
{
    /// <summary>Render2DAnd3DProfilerSampleOverlay 00408170(sclient, flag): 0050D520 passes 0.</summary>
    void ProfilerSampleOverlay(bool flag);
    /// <summary>00510440(MainView) (thunk 0040E6CE): the PROFILE_DATA text with +0x14EC == 3.</summary>
    void ProfileData(EnbMainView view);
    /// <summary>009738E0(sclient +0x13C4, text, colour).</summary>
    void AddText(string text, uint colour);
    /// <summary>009721E0(sclient +0x13C4): the text quads drawn.</summary>
    void RenderText();
    /// <summary>sclient +0x13C4 vt+4, called on every 0050D520.</summary>
    void Vt4();
}

/// <summary>The debug overlay's seam, as long as there is no text: the 2D text object sclient +0x13C4 and the profiler overlays are not made; no text
/// is added or drawn and the per-frame vt+4 has nothing to flush.</summary>
public sealed class EnbMainViewDebugOverlayUnwired : IEnbMainViewDebugOverlay
{
    public static readonly EnbMainViewDebugOverlayUnwired Instance = new();
    public void ProfilerSampleOverlay(bool flag) { }
    public void ProfileData(EnbMainView view) { }
    public void AddText(string text, uint colour) { }
    public void RenderText() { }
    public void Vt4() { }
}

/// <summary>MainView +0x1C: the user-interface view 0050D520 renders through UpdateSceneCameraBinding 00414C4A (a scene
/// with the bytes +0x98 / +0x99 and the object list +0x9C).</summary>
public interface IEnbMainViewUiView
{
    /// <summary>The view itself as WW3DRenderScene's scene and as 006DA8D0 references it (+4).</summary>
    EnbSimpleSceneClass Scene { get; }
    /// <summary>byte +0x98</summary>
    bool Byte98 { get; set; }
    /// <summary>byte +0x99</summary>
    bool Byte99 { get; set; }
    /// <summary>+0x9C</summary>
    IEnbMainViewUiList List9C { get; }
}

/// <summary>The view's +0x9C object, the 0x74 UI layered sort list 006DA930 (<see cref="EnbUiLayeredSortList"/>, through
/// <see cref="EnbClientUiList"/>): 00919070 makes it the static-sort list (DAT_00BFAE6C) and 006DB330 walks its sub-lists
/// +0x14..+0x18.</summary>
public interface IEnbMainViewUiList
{
    /// <summary>The object as 00919070 installs it.</summary>
    EnbStaticSortListClass? SortList { get; }
    /// <summary>006DB330(this, the view reference, MainView +0x20's address): each sub-list through 006DC8F0 with the view
    /// and the camera as +0x20 holds it.</summary>
    void RenderObjects(IEnbMainViewUiView view, EnbCameraClass? camera);
}

/// <summary>MainViewRenderBoundSceneObjects 0050D520 (00953890 / 00414C4A / 00408170, 00941A60 / 006DA8D0 / 006DB330
/// / 00919070 / 00919080 / 00510440 / 009721E0 / 009738E0).</summary>
public sealed partial class EnbMainView
{
    /// <summary>DAT_00AECF30 / DAT_00AECF2C: the bound scene's +0xBC / +0xC0 (0.0, 0.95).</summary>
    public static readonly float DepthAECF30 = Bits(0x00000000), DepthAECF2C = Bits(0x3F733333);
    /// <summary>DAT_00AECF48 / DAT_00AECF44: the bound scene's clip planes (1.0, 150.0).</summary>
    public static readonly float ZNearAECF48 = Bits(0x3F800000), ZFarAECF44 = Bits(0x43160000);
    /// <summary>The colour 0050D520 gives 009738E0 for its PB line.</summary>
    public const uint PbTextColour = 0xFFFF0000;

    /// <summary>0050D520 (fastcall). The sclient from the client (+0x4C) vt+0x18. With a target at sclient +0x128C whose
    /// +0x14 is set: on the camera +0x12C its clip planes (00945950) and +0xBC / +0xC0 saved, vt+0x4C (Validate_Transform)
    /// and the transform words 7..0x12 saved, +0xBC / +0xC0 = (00AECF30, 00AECF2C), clip (00AECF48, 00AECF44), vt+0x50
    /// (Set_Transform) of the target's +0x28; for each light pair i the second (+0x154 + 4i) assigned from the first
    /// (00953890) and its direction (x, y, z) = +0xDC..+0xE4 turned by the saved rows m in the asm order (0050D6AB..
    /// 0050D75B): x' = (m02 z + m01 y) + m00 x, y' = (m12 z + m11 y) + m10 x, z' = (m21 y + m22 z) + m20 x; scene +0x120
    /// vt+0x1C (ambient) of the game scene's vt+0x20; WW3DRenderScene(+0x120, camera, no target clear, clear z, (0, 0,
    /// 0)); then vt+0x50 of the saved matrix, the clip planes (00945930) and +0xBC / +0xC0 restored. Always:
    /// UpdateSceneCameraBinding(+0x1C, +0x20), WW3DRenderScene(+0x24, +0x28, no clears); with the client's +0x1155 the
    /// overlay (00408170(sclient, 0), 00510440(this), with sclient +0x14EC == 1 the line "PB=%d SB=%d LB=%d LOD=%d\n"
    /// (00B76340) of +0x78, the client's +0x115C, +0x70, +0x74 to 009738E0(+0x13C4, line, 0xFFFF0000), then
    /// 009721E0(+0x13C4)); last sclient +0x13C4 vt+4.</summary>
    public void RenderBoundSceneObjects()
    {
        ScenePicture?.SceneDrawn();
        var client = FrameClient;
        var sclient = client.GetSClient()!;
        if (sclient.Target128C is { Model14: not null } target)
        {
            var camera = Camera!;
            camera.GetClipPlanes(out float savedNear, out float savedFar);
            float savedMin = camera.DepthMin, savedMax = camera.DepthMax;
            camera.ValidateTransform();
            EnbMatrix3D m = camera.Transform;
            camera.DepthMin = DepthAECF30;
            camera.DepthMax = DepthAECF2C;
            camera.SetClipPlanes(ZNearAECF48, ZFarAECF44);
            camera.SetTransform(target.Transform28);
            for (int i = 0; i < 4; i++)
            {
                var light = Lights154[i]!.Assign(Lights144[i]!);
                float x = light.Direction.X, y = light.Direction.Y, z = light.Direction.Z;
                float rx = (m.M13 * z + m.M12 * y) + m.M11 * x;
                float ry = (m.M23 * z + m.M22 * y) + m.M21 * x;
                float rz = (y * m.M32 + m.M33 * z) + m.M31 * x;
                light.Direction = new Vector3(rx, ry, rz);
            }
            Vector3 ambient = GameScene!.GetAmbient();
            Scene120!.SetAmbient(ambient);
            EnbWW3D.RenderScene(Scene120, camera, false, true, Vector3.Zero);
            camera.SetTransform(m);
            camera.SetClipPlanes(savedNear, savedFar);
            camera.DepthMin = savedMin;
            camera.DepthMax = savedMax;
        }
        // Not in the original client: the player may see space alone; what covers a sector that is still being made stays.
        if (!EnbOwnInterface.IsHidden || client.Byte1198)
        {
            EnbOwnInterface.Begin(this);
            UpdateSceneCameraBinding(View1C!, Camera20);
            EnbOwnInterface.Draw(this);
        }

        EnbWW3D.RenderScene(Scene24!, Camera28!, false, false, Vector3.Zero);
        if (client.Byte1155)
        {
            var overlay = sclient.DebugOverlay;
            overlay.ProfilerSampleOverlay(false);
            overlay.ProfileData(this);
            if (sclient.DebugPage14EC == 1)
                overlay.AddText(string.Create(CultureInfo.InvariantCulture,
                    $"PB={AppliedSpacePoly} SB={client.Value115C} LB={AppliedLandPoly} LOD={AppliedLandDetail}\n"), PbTextColour);
            overlay.RenderText();
        }
        sclient.DebugOverlay.Vt4();
    }

    /// <summary>UpdateSceneCameraBinding 00414C4A(view, camera slot) (thiscall on MainView +0x1C): +0x99 = 1;
    /// 00919070(+0x9C) (the static-sort list DAT_00BFAE6C); +0x98 = 0; WW3DRenderScene(the view, the slot's camera, no
    /// clears, (0, 0, 0)); +0x98 = 1; a reference to the view (006DA8D0: +4 up); 006DB330(+0x9C, the reference, the slot):
    /// each object from +0x14 to +0x18 through 006DC8F0; 00919080 (DAT_00BFAE6C = DAT_00BFAE68); +0x99 = 0; the reference
    /// released (vt+0 at zero; also when 006DB330 unwinds).</summary>
    public static void UpdateSceneCameraBinding(IEnbMainViewUiView view, EnbCameraClass? camera)
    {
        view.Byte99 = true;
        EnbWW3D.SetStaticSortList(view.List9C.SortList);
        view.Byte98 = false;
        EnbWW3D.RenderScene(view.Scene, camera!, false, false, Vector3.Zero);
        view.Byte98 = true;
        var scene = view.Scene;
        scene.AddRef();
        try
        {
            view.List9C.RenderObjects(view, camera);
        }
        catch
        {
            scene.ReleaseRef();
            throw;
        }
        EnbWW3D.ResetStaticSortList();
        view.Byte99 = false;
        scene.ReleaseRef();
    }
}
