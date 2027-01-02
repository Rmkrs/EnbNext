using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What a view has besides its windows: the question the game asks (<see cref="EnbQuestionWindow"/>), and a step of the main
/// view.</summary>
public interface IEnbClientViewUi
{
    /// <summary>0065A820 last: the 0x1F8 question 005875C0(view, a layer of +0x1C and +0x20) kept at +0x34, then its vt+0x54 and
    /// <see cref="EnbView.Attach"/>.</summary>
    object? CreateAndAttachObject34(EnbUiView view, IEnbMainViewUiView view1C, EnbCameraClass? camera20);
    /// <summary>0065B4A0 after the windows left: +0x34 vt+0x5C and its release.</summary>
    void ReleaseObjects(EnbUiView view, object? object34);
    /// <summary>ClientViewUpdateUiSystems 0065B470 first: UiTooltipUpdate(+0x34).</summary>
    void UpdateUiSystems(EnbUiView view, object? object34);
    /// <summary>MainView vt+0x14 005129D0 last: +0x48 vt+0x34 = 006E2CC0 (<see cref="EnbCameraEffects.Step"/>).</summary>
    void UpdateInterfaceShake(EnbMainView view);
}

/// <summary>The question, and the shake.</summary>
public sealed class EnbClientViewUi : IEnbClientViewUi
{
    public static readonly EnbClientViewUi Instance = new();

    /// <summary>None while there are no text styles or no layouts of the interface, which the client makes together (00526DE0).</summary>
    public object? CreateAndAttachObject34(EnbUiView view, IEnbMainViewUiView view1C, EnbCameraClass? camera20)
    {
        if (EnbTextStyleManager.Instance is null || EnbInterfaceLayoutMap.Instance is null) return null;
        var layer = new EnbRenderLayer();
        layer.SetScene(view1C.Scene);
        layer.SetCamera(camera20);
        var question = new EnbQuestionWindow(view, in layer);
        layer.Release();
        question.Load();
        view.Attach(question);
        return question;
    }

    public void ReleaseObjects(EnbUiView view, object? object34)
    {
        if (object34 is not EnbQuestionWindow question) return;
        question.Close();
        question.Release();
    }

    public void UpdateUiSystems(EnbUiView view, object? object34) => (object34 as EnbQuestionWindow)?.Update();
    /// <summary>(Without a client nothing shakes here.)</summary>
    public void UpdateInterfaceShake(EnbMainView view) => view.Effects48.Step();
}

/// <summary>The user-interface view's +0x9C as 006DA4D0 makes it: the 0x74 UI layered sort list 006DA930
/// (<see cref="EnbUiLayeredSortList"/>), installed by 00919070 and walked by 006DB330.</summary>
public sealed class EnbClientUiList : IEnbMainViewUiList
{
    /// <summary>006DA4D0's AllocateMemory(0x74) and 006DA930.</summary>
    public EnbClientUiList() : this(new EnbUiLayeredSortList()) { }

    public EnbClientUiList(EnbUiLayeredSortList list) => List = list;

    /// <summary>The layered list.</summary>
    public EnbUiLayeredSortList List { get; }

    public EnbStaticSortListClass? SortList => List;

    /// <summary>006DB330(the view reference, the camera slot): the view's scene and the camera to each sub-list's 006DC8F0.</summary>
    public void RenderObjects(IEnbMainViewUiView view, EnbCameraClass? camera) => List.RenderLayers(view.Scene, camera);
}

/// <summary>The scene of the interface (0xA0 bytes, vtable 00AFF1F4, 26 slots; interface_scene.cpp 006DA4D0): a SimpleScene whose objects lie in the layers
/// of the windows (+0x9C), and which is only drawn between <see cref="EnbMainView.UpdateSceneCameraBinding"/>'s two bytes.</summary>
public sealed class EnbClientUiView : EnbSimpleSceneClass, IEnbMainViewUiView
{

    private readonly EnbUiLayeredSortList _list;

    public EnbClientUiView(EnbClientUiList list9C)
    {
        List9C = list9C;
        _list = list9C.List;
    }

    public EnbSimpleSceneClass Scene => this;
    /// <summary>byte +0x98: the layers are drawn, the objects are not.</summary>
    public bool Byte98 { get; set; }
    /// <summary>byte +0x99: it may be drawn.</summary>
    public bool Byte99 { get; set; }
    /// <summary>+0x9C</summary>
    public IEnbMainViewUiList List9C { get; }

    /// <summary>vt+4 006DA590 -&gt; 006DA5C0: the list first (vt+0(1)), then the scene's.</summary>
    protected override void Destruct()
    {
        _list.ScalarDeletingDestructor(1);
        base.Destruct();
    }

    /// <summary>vt+0xC 006DA650(object) (RET 4; raw): into the scene, then into the layer of the window that is the list's now (006DBE50).</summary>
    public override void AddRenderObject(EnbRenderObjClass obj)
    {
        base.AddRenderObject(obj);
        _list.RegisterRoot(obj);
    }

    /// <summary>vt+0x10 006DA680(object) (RET 4; raw): out of the scene, then out of its layer (006DBF40).</summary>
    public override void RemoveRenderObject(EnbRenderObjClass obj)
    {
        base.RemoveRenderObject(obj);
        _list.UnregisterRoot(obj);
    }

    /// <summary>vt+0x64 006DA6B0(camera) (RET 4; raw): the scene's, and the polygons the scenes in windows may have (+0x70 of the list) count with the others.</summary>
    public override void CheckVisibility(EnbCameraClass camera)
    {
        base.CheckVisibility(camera);
        EnbPredictiveLodOptimizer.TotalCost = _list.PipPolyBudget + EnbPredictiveLodOptimizer.TotalCost;
    }

    /// <summary>vt+0x50 Customized_Render 006DA880(rinfo) (RET 4; raw): not between the two: reported ("InsideRenderWithPIPScenes" 00B928D4, 00B928F4, line 0x93);
    /// the objects only while +0x98 is clear.</summary>
    public override void CustomizedRender(ref EnbRenderInfoClass rinfo, EnbDX8Wrapper dx8)
    {
        if (!Byte99) EnbRetailReport.ReportFailIfTriggered(0x00B928D4, 0x00B928F4, 0x93);
        else if (!Byte98) base.CustomizedRender(ref rinfo, dx8);
    }

    /// <summary>006DA6F0(scene, camera, budget, level) (RET 0x10): a scene in a window, in the layer of the window that is the list's now.</summary>
    public bool AddPipScene(EnbSimpleSceneClass? scene, EnbCameraClass? camera, float budget, uint level) => _list.AddPipScene(scene, camera, budget, level);

    /// <summary>006DA730(scene) (RET 4).</summary>
    public bool RemovePipScene(EnbSimpleSceneClass? scene) => _list.RemovePipScene(scene);
}

/// <summary>A view with an interface (UIViewClass, 0x4C bytes, vtable 00AF97E4, 23 slots; uiview.cpp): the gadget list, two scenes with their cameras, the
/// tooltip. +0x1C and +0x20 are the interface; +0x24 and +0x28 what lies over it (the mouse's picture). The avatar selection and the base of the main view stand
/// on it. Type: base +0x14, +0x4C.</summary>
public abstract class EnbUiView : EnbView, IEnbGadgetView, IEnbClientViewBase
{

    /// <summary>+0x18: the kind of cameras ConfigureCameras makes; 0 from the constructor.</summary>
    public int ViewType18;
    /// <summary>+0x1C: the scene of the interface.</summary>
    public IEnbMainViewUiView? View1C;
    /// <summary>+0x20: its camera.</summary>
    public EnbCameraClass? Camera20;
    /// <summary>+0x24: the scene over it.</summary>
    public EnbSimpleSceneClass? Scene24;
    /// <summary>+0x28: its camera.</summary>
    public EnbCameraClass? Camera28;
    /// <summary>+0x2C: the gadgets of the open windows (0x4C bytes, 006611B0).</summary>
    public EnbGadgetListManager? Gadgets2C;
    /// <summary>+0x30: the tooltip. None while there is no text style manager: the live client does not make one yet (the start of the client).</summary>
    public EnbInterfaceTooltip? Tooltip30;
    /// <summary>+0x34: the question (<see cref="EnbQuestionWindow"/>).</summary>
    public object? Object34;
    /// <summary>+0x38 / +0x3C: the +0x20 camera's view-plane minimum times its frustum's +0x2C (camera +0xF4).</summary>
    public Vector2 UiBoundsMin38;
    /// <summary>+0x40 / +0x44: the maximum, scaled the same way.</summary>
    public Vector2 UiBoundsMax40;
    /// <summary>The classes that are not ported yet.</summary>
    public IEnbClientViewUi ClientViewUi = EnbClientViewUi.Instance;

    object? IEnbClientViewBase.Object2C => Gadgets2C;
    Vector2 IEnbGadgetView.Size40 => UiBoundsMax40;

    /// <summary>vt+0 0065A730 -&gt; 0065A760 (raw): the gadget list, the camera +0x20, the base's.</summary>
    public override void Destroy()
    {
        Gadgets2C?.Destroy();
        Gadgets2C = null;
        Camera20?.ReleaseRef();
        Camera20 = null;
        base.Destroy();
    }

    /// <summary>Not in the original client: a picture of the client's alone, while the player waits; Next's windows rest (<see cref="IEnbOwnWindow.Rests"/>).</summary>
    public virtual bool IsWaiting => false;

    /// <summary>Not in the original client: what lies over what always stands on the screen and under the windows; <see cref="EnbOwnInterface"/> asks for it once in a picture.</summary>
    internal virtual void DrawUnderWindows() { }

    /// <summary>vt+0xC UIViewClass::Render 0065B330(clear the screen) (RET 4; raw): both scenes with their cameras; 0. The profiler's scope (00B8C5EC) is not ported.</summary>
    public override int Render(bool flag)
    {
        EnbWW3D.BeginRender(flag, true, Vector3.Zero, null);
        View1C!.Scene.CheckVisibility(Camera20!);
        Scene24!.CheckVisibility(Camera28!);
        EnbOwnInterface.Begin(this);
        EnbMainView.UpdateSceneCameraBinding(View1C, Camera20);
        EnbOwnInterface.Draw(this);
        EnbWW3D.RenderScene(Scene24, Camera28!, false, false, Vector3.Zero);
        EnbWW3D.EndRender(true);
        return 0;
    }

    /// <summary>ClientViewUpdateUiSystems 0065B470 (thunk 0040E13D): UiTooltipUpdate(+0x34), UiTooltipControllerUpdate(+0x30), then the windows
    /// (<see cref="EnbView.UpdateChildren"/>).</summary>
    public void UpdateUiSystems()
    {
        ClientViewUi.UpdateUiSystems(this, Object34);
        Tooltip30?.Update();
        UpdateChildren();
    }

    /// <summary>vt+0x14 0065B470.</summary>
    public override void UpdateView() => UpdateUiSystems();

    /// <summary>vt+0x1C 0050B720.</summary>
    public override EnbUiView AsUiView() => this;

    /// <summary>vt+0x3C 0050B7C0: +0x24.</summary>
    public override object? GetBoundSceneObject() => Scene24;

    /// <summary>vt+0x44 00514D50: the mouse's picture; none here.</summary>
    public virtual IEnbInterfaceMouse? GetMouse() => null;

    /// <summary>vt+0x50 0050B780: +0x1C. (vt+0x48 and vt+0x4C give +0x24 and +0x28.)</summary>
    public IEnbSceneClass? GetScene() => View1C?.Scene;

    /// <summary>vt+0x54 0050B7A0: +0x20.</summary>
    public EnbCameraClass? GetUiCamera() => Camera20;

    /// <summary>The list with the windows' layers: +0x9C of vt+0x50's scene, which every caller tests for itself.</summary>
    public EnbUiLayeredSortList? GetSortList() => View1C?.List9C?.SortList as EnbUiLayeredSortList;

    /// <summary>ClientViewInitializeRenderResources 0065A820 (fastcall): +0x2C = 006611B0 (0x4C); +0x24 = a SimpleScene
    /// (0x98, SceneObjectCtor), vt+0x24(0); +0x1C = the user-interface view 006DA4D0 (0xA0), vt+0x24(0); +0x28 = a camera
    /// (900, CameraCtor); +0x20 = another camera (through a reference holder 005C4030: the count ends at 1); vt+0x40
    /// ConfigureCameras; +0x30 = 006AB320 (0x70); +0x34 = 005875C0 (0x1F8) with the render binding of +0x1C / +0x20, its
    /// vt+0x54, ClientViewAttachInterface.</summary>
    public void InitializeClientViewRenderResources()
    {
        var ui = ClientViewUi;
        Gadgets2C = new EnbGadgetListManager();
        var scene24 = new EnbSimpleSceneClass();
        Scene24 = scene24;
        scene24.SetFogEnable(false);
        var view1C = new EnbClientUiView(new EnbClientUiList());
        View1C = view1C;
        view1C.SetFogEnable(false);
        Camera28 = new EnbCameraClass();
        Camera20 = new EnbCameraClass();
        ConfigureCameras();
        if (EnbTextStyleManager.Instance is not null) Tooltip30 = new EnbInterfaceTooltip(this);
        Object34 = ui.CreateAndAttachObject34(this, view1C, Camera20);
    }

    /// <summary>ClientViewConfigureCameras 0065AB10 (vt+0x40; CameraSetProjectionBounds 00944750, CameraSetClipPlanes
    /// 00945930, vt+0x54 Set_Position). On +0x18, for the +0x28 camera c and the +0x20 camera u: 0: c (-1,-1)..(1,1),
    /// (0,0,1), clip (0.1, 10); u (-1,-0.75)..(1,0.75), (0,0,320), clip (300, 1000). 1: c as 0; u (-1,-1)..(1,1),
    /// (0,0,1), clip (0.1, 10). 2: c as 0; u (-0.5,-0.375)..(0.5,0.375), (0,0,640), clip (100, 2000), +0xBC = 0, +0xC0 =
    /// 0.5. 3, 4, 6: c as 0; u (-1,-0.75)..(1,0.75), (0,0,320), clip (1, 800). 5: c clip (1, 3000) else as 0; u as 3.
    /// Any other type: neither camera. Then u2 = vt+0x54: GetProjectionBounds(+0x38, +0x40), CameraUpdateProjection, and
    /// all four scaled by camera +0xF4 (the frustum transform's +0x2C, one float product each); no camera:
    /// ReportFailIfTriggered(00B78CB0 "camera", 00B8C5BC, 0xEA) and (-1, -1)..(1, 1).</summary>
    public virtual void ConfigureCameras()
    {
        var c = Camera28;
        var u = Camera20;
        switch (ViewType18)
        {
            case 0:
                FrontCamera(c!, 0.1f, 10f);
                u!.SetProjectionBounds(new Vector2(-1f, -0.75f), new Vector2(1f, 0.75f));
                u.SetPosition(new Vector3(0f, 0f, 320f));
                u.SetClipPlanes(300f, 1000f);
                break;
            case 1:
                FrontCamera(c!, 0.1f, 10f);
                u!.SetProjectionBounds(new Vector2(-1f, -1f), new Vector2(1f, 1f));
                u.SetPosition(new Vector3(0f, 0f, 1f));
                u.SetClipPlanes(0.1f, 10f);
                break;
            case 2:
                FrontCamera(c!, 0.1f, 10f);
                u!.SetProjectionBounds(new Vector2(-0.5f, -0.375f), new Vector2(0.5f, 0.375f));
                u.SetPosition(new Vector3(0f, 0f, 640f));
                u.SetClipPlanes(100f, 2000f);
                u.DepthMin = 0f;
                u.DepthMax = 0.5f;
                break;
            case 3:
            case 4:
            case 6:
                FrontCamera(c!, 0.1f, 10f);
                u!.SetProjectionBounds(new Vector2(-1f, -0.75f), new Vector2(1f, 0.75f));
                u.SetPosition(new Vector3(0f, 0f, 320f));
                u.SetClipPlanes(1f, 800f);
                break;
            case 5:
                FrontCamera(c!, 1f, 3000f);
                u!.SetProjectionBounds(new Vector2(-1f, -0.75f), new Vector2(1f, 0.75f));
                u.SetPosition(new Vector3(0f, 0f, 320f));
                u.SetClipPlanes(1f, 800f);
                break;
        }
        var camera = GetUiCamera();
        if (camera != null)
        {
            camera.GetProjectionBounds(out var min, out var max);
            camera.UpdateProjection();
            float f = camera.Frustum.Transform.M34;
            UiBoundsMin38 = new Vector2(f * min.X, f * min.Y);
            UiBoundsMax40 = new Vector2(f * max.X, f * max.Y);
            return;
        }
        ReportFailIfTriggered(0x00B78CB0, 0x00B8C5BC, 0xEA);
        UiBoundsMin38 = new Vector2(-1f, -1f);
        UiBoundsMax40 = new Vector2(1f, 1f);
    }

    private static void FrontCamera(EnbCameraClass c, float znear, float zfar)
    {
        c.SetProjectionBounds(new Vector2(-1f, -1f), new Vector2(1f, 1f));
        c.SetPosition(new Vector3(0f, 0f, 1f));
        c.SetClipPlanes(znear, zfar);
    }

    /// <summary>vt+0x10 0065B4A0 (thunk 00418CB9): the windows leave, +0x34 and +0x30 go, then +0x24, +0x1C and +0x28 released and
    /// cleared. +0x20 and +0x2C stay for the destructor.</summary>
    public virtual void ReleaseClientViewRenderResources()
    {
        DetachWindows();
        ClientViewUi.ReleaseObjects(this, Object34);
        Object34 = null;
        Tooltip30?.Destroy();
        Tooltip30 = null;
        Scene24?.ReleaseRef(); Scene24 = null;
        (View1C as EnbClientUiView)?.ReleaseRef(); View1C = null;
        Camera28?.ReleaseRef(); Camera28 = null;
    }

    /// <summary>0065B610(least, most) (RET 8): the corners of the interface.</summary>
    public void GetBounds(out Vector2 least, out Vector2 most)
    {
        least = UiBoundsMin38;
        most = UiBoundsMax40;
    }

    /// <summary>0065B650(place, coords) (RET 8; raw): a place in parts of the screen (0, 0 at the top left) in the interface's own measure.</summary>
    public Vector2 ToInterface(Vector2 place)
    {
        float x = (float)(UiBoundsMax40.X - UiBoundsMin38.X) * place.X;
        float y = (float)(UiBoundsMin38.Y - UiBoundsMax40.Y) * place.Y;
        return new Vector2(x + UiBoundsMin38.X, y + UiBoundsMax40.Y);
    }

    /// <summary>0065B7A0(scene, camera, budget, level) (RET 0x10; tag): a scene in a window drawn with the interface (<see cref="EnbClientUiView.AddPipScene"/>); false
    /// without +0x1C.</summary>
    public bool AddPipScene(EnbSimpleSceneClass? scene, EnbCameraClass? camera, float budget, uint level)
        => (View1C as EnbClientUiView)?.AddPipScene(scene, camera, budget, level) ?? false;

    /// <summary>0065B7E0(scene) (RET 4; tag).</summary>
    public bool RemovePipScene(EnbSimpleSceneClass? scene) => (View1C as EnbClientUiView)?.RemovePipScene(scene) ?? false;
}

/// <summary>A view of the client (0x50 bytes, ConstructClientViewBase 0065B810, vtable 00AF9854): the main view, the loading view. Type: base +0x4C, +0x50.</summary>
public abstract class EnbClientView : EnbUiView
{
    /// <summary>+0x4C: the client.</summary>
    public virtual IEnbInterfaceClient? Client4C { get; set; }

    /// <summary>vt+0x10 0065B8B0: no client any more, then the base's. The main view (0050C2F0) keeps it.</summary>
    public override void ReleaseClientViewRenderResources()
    {
        Client4C = null;
        base.ReleaseClientViewRenderResources();
    }

    /// <summary>vt+0x20 0050B7E0.</summary>
    public override EnbClientView AsClientView() => this;

    /// <summary>vt+0x44 0065B8D0: the client's +0x1274; none without a client.</summary>
    public override IEnbInterfaceMouse? GetMouse() => Client4C?.Mouse1274;
}
