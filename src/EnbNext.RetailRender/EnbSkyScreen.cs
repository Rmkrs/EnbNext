using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The view the sky screen holds at +0x48 (MainView), as the screen's slots read it.</summary>
public interface IEnbSkyScreenView
{
    /// <summary>vt+0x58 (MainView 0050B8C0: +0x12C): the camera 0053AE30 follows.</summary>
    EnbCameraClass? GetSkyCamera();
    /// <summary>vt+0x50 (MainView 0050B780: +0x1C) is set and has its list +0x9C: what InterfaceScreenBaseCtor 00406433
    /// and AttachAndActivateInterfaceView 0040B9FB test before they register the screen.</summary>
    bool HasUiList();
}

/// <summary>The render part of the 0x8C ui screen 0053AA30(view, scene) (vtable 00AEE924, InterfaceScreenBase 00406433 /
/// 00540E90 under it) that MainView keeps at +0x1DC and InitializeMainViewUiInterfaces 0050C690 makes over the sky scene
/// +0x110: +0x84 the sky object, +0x88 the object that replaces it while set, byte +0x7C the screen's active flag, +0x44
/// the scene (referenced), +0x48 the view. Its own slots: vt+0x54 0053AB80, vt+0x58 0053AC00, vt+0x5C 0053AC40, vt+0x60
/// 0053AE30, vt+0x88 0053AC80, vt+0x8C 0053AD40, destructor 0053AA80 / 0053AAB0. The interface's parts of the base (the
/// signal map, the key bindings +0x4C, the gadget collections +0x58 / +0x64, the ui list registration 006DB380 / 006DB950,
/// the +0x70 holder, vt+0x70 / vt+0x74) stay unwired: only their order and the asserts around them are kept
/// here.</summary>
public sealed class EnbSkyScreen
{
    private readonly Action<uint, uint, int> _reportAssertion;
    private readonly Action<uint, uint, int> _reportFail;

    /// <summary>+0x44: the scene the sky objects go into (MainView +0x110), referenced by the base constructor.</summary>
    public EnbSimpleSceneClass? Scene { get; private set; }
    /// <summary>+0x48: the view.</summary>
    public IEnbSkyScreenView? View { get; set; }
    /// <summary>byte +0x7C: set by AttachAndActivateInterfaceView, cleared by 00541210.</summary>
    public bool Active { get; private set; }
    /// <summary>+0x80: 0 from the base constructor; nothing in the screen's render part writes it.</summary>
    public int Value80 { get; set; }
    /// <summary>+0x84: the sky object (vt+0x88).</summary>
    public EnbRenderObjClass? Sky { get; private set; }
    /// <summary>+0x88: the object that stands in for the sky while set (vt+0x8C).</summary>
    public EnbRenderObjClass? Override { get; private set; }
    /// <summary>+0x3C: the screen's own count (1 from the base constructor; ClientViewAttachInterface 00406118 adds 1).</summary>
    public int Count3C { get; set; } = 1;

    /// <summary>0053AA30(view, scene): InterfaceScreenBaseCtor 00406433 (+0x3C = 1, +0x44 = the scene and its +4 count + 1
    /// when set, +0x48 = the view, byte +0x7C = 0, +0x80 = 0; a set view whose vt+0x50 gives no list +0x9C reports (00B793A8,
    /// 00B793AC, 0x54), else the screen goes into that list (006DB380, of the interface)), then +0x84 = +0x88 = 0.</summary>
    public EnbSkyScreen(IEnbSkyScreenView? view, EnbSimpleSceneClass? scene,
        Action<uint, uint, int> reportAssertion, Action<uint, uint, int> reportFail)
    {
        _reportAssertion = reportAssertion;
        _reportFail = reportFail;
        Scene = scene;
        View = view;
        scene?.AddRef();
        if (view != null && !view.HasUiList()) _reportAssertion(0x00B793A8, 0x00B793AC, 0x54);
    }

    /// <summary>vt+0x54 = 0053AB80: +0x84 = a new 0xAC null object 00941330("NULL" 00B6F588) (the old +0x84 is not
    /// released).</summary>
    public void Initialize() => Sky = new EnbNullRenderObjClass("NULL");

    /// <summary>The object 0053AC00 / 0053AC40 / 0053AE30 work on: +0x88 when set, else +0x84.</summary>
    private EnbRenderObjClass Current => Override ?? Sky!;

    /// <summary>vt+0x58 = 0053AC00: AttachAndActivateInterfaceView 0040B9FB, then (+0x88, else +0x84) vt+0x34 (Add) into
    /// +0x44.</summary>
    public void Activate()
    {
        AttachAndActivate();
        Current.AddToScene(Scene!);
    }

    /// <summary>AttachAndActivateInterfaceView 0040B9FB: +0x80 not 0 reports (00B793EC \"PartialDeactivatedGadget\",
    /// 00B793AC, 0xB1); byte +0x7C clear with the view and the scene set: the view's vt+0x50 list +0x9C missing reports
    /// (00B793E4 \"issl\", 00B793AC, 0xBF) and leaves +0x7C clear; otherwise the steps of the interface (006DB950,
    /// 00686E90, 006871D0, vt+0x70, the signal map, 00721F40) and byte +0x7C = 1.</summary>
    private void AttachAndActivate()
    {
        if (Value80 != 0) _reportAssertion(0x00B793EC, 0x00B793AC, 0xB1);
        if (Active || View == null || Scene == null) return;
        if (!View.HasUiList())
        {
            _reportFail(0x00B793E4, 0x00B793AC, 0xBF);
            return;
        }
        Active = true;
    }

    /// <summary>vt+0x5C = 0053AC40: (+0x88, else +0x84) vt+0x38 (Remove), then 00541210.</summary>
    public void Deactivate()
    {
        Current.RemoveFromScene();
        DeactivateBase();
    }

    /// <summary>00541210: +0x80 not 0 reports (00B793EC, 00B793AC, 0xE2); with byte +0x7C set, the steps of the
    /// interface (00721F80, the signal map, vt+0x74, 006872A0, 00686EE0) and byte +0x7C = 0.</summary>
    private void DeactivateBase()
    {
        if (Value80 != 0) _reportAssertion(0x00B793EC, 0x00B793AC, 0xE2);
        if (Active) Active = false;
    }

    /// <summary>vt+0x60 = 0053AE30: no view (+0x48) reports (00B78CBC \"Get_View()\", 00B78C80, 0x7D); no camera from the
    /// view's vt+0x58 reports (00B78CB0 \"camera\", 00B78C80, 0x7F); otherwise (+0x88, else +0x84) vt+0x54 Set_Position
    /// with the camera's translation (RenderTransformGetTranslation 00941E60: Validate_Transform, then +0x28 / +0x38 /
    /// +0x48).</summary>
    public void Update()
    {
        if (View == null)
        {
            _reportFail(0x00B78CBC, 0x00B78C80, 0x7D);
            return;
        }
        var camera = View.GetSkyCamera();
        if (camera == null)
        {
            _reportFail(0x00B78CB0, 0x00B78C80, 0x7F);
            return;
        }
        var target = Current;
        camera.ValidateTransform();
        target.SetPosition(new Vector3(camera.Transform.M14, camera.Transform.M24, camera.Transform.M34));
    }

    /// <summary>vt+0x88 = 0053AC80(obj) (RET 4): a null obj reports (00B78C78, 00B78C80, 0x51) and goes on; a held +0x84
    /// leaves the scene (vt+0x38) when +0x7C is set and +0x88 is not, then its +4 count - 1 (vt+0 at zero) and +0x84 = 0;
    /// +0x84 = obj with its +4 count + 1 (a null obj faults there: thrown); with +0x7C set and no +0x88, +0x84 vt+0x34
    /// (Add) into +0x44.</summary>
    public void SetSky(EnbRenderObjClass? obj)
    {
        if (obj == null) _reportAssertion(0x00B78C78, 0x00B78C80, 0x51);
        if (Sky != null)
        {
            if (Active && Override == null) Sky.RemoveFromScene();
            Sky.ReleaseRef();
            Sky = null;
        }
        Sky = obj;
        obj!.AddRef(); // a null object faults in the +4 increment, as retail's does
        if (Active && Override == null) obj.AddToScene(Scene!);
    }

    /// <summary>vt+0x8C = 0053AD40(obj) (00513600 calls it): obj null with a held +0x88: with +0x7C set +0x88 vt+0x38 and
    /// +0x84 vt+0x34(+0x44); +0x88 released (+4 count - 1, vt+0 at zero) and cleared. obj set: with no +0x88 and +0x7C set,
    /// +0x84 vt+0x38; with a +0x88, +0x7C set: +0x88 vt+0x38, then +0x88 released and cleared; then +0x88 = obj, its count +
    /// 1, and with +0x7C set +0x88 vt+0x34(+0x44).</summary>
    public void SetOverride(EnbRenderObjClass? obj)
    {
        var held = Override;
        if (obj == null)
        {
            if (held == null) return;
            if (Active)
            {
                held.RemoveFromScene();
                (Sky!).AddToScene(Scene!);
            }
            held.ReleaseRef();
            Override = null;
            return;
        }
        if (held == null)
        {
            if (Active) (Sky!).RemoveFromScene();
        }
        else
        {
            if (Active) held.RemoveFromScene();
            held.ReleaseRef();
            Override = null;
        }
        Override = obj;
        obj.AddRef();
        if (Active) obj.AddToScene(Scene!);
    }

    /// <summary>vt+0x7C = 005412F0(0, 0) (thunk 0040E476), the way without a new view: nothing without a view (+0x48); an active screen
    /// vt+0x5C first; out of the view's ui list (006DB6D0, of the interface; the view takes it off its attached ones, 006B4990); +0x48 =
    /// 0; the scene +0x44 released and cleared.</summary>
    public void LeaveView()
    {
        if (View == null) return;
        // Without any object vt+0x5C would fault; retail cannot come here so, as vt+0x88 of a null object has ended it before.
        if (Active && (Override ?? Sky) != null) Deactivate();
        else if (Active) DeactivateBase();
        View = null;
        Scene?.ReleaseRef();
        Scene = null;
    }

    /// <summary>The destructor 0053AAB0 (0053AA80 frees it): +0x84 and +0x88 released (+4 count - 1, vt+0 at zero; neither
    /// leaves the scene) and cleared; then the base destructor 00540E90: a set view (+0x48) reports (00B793DC \"View\",
    /// 00B793AC, 0x8D); byte +0x7C set -> 00541210; the +0x70 holder released; +0x44 released and cleared; the signal map
    /// and the collections.</summary>
    public void Destroy()
    {
        Sky?.ReleaseRef();
        Sky = null;
        Override?.ReleaseRef();
        Override = null;
        if (View != null) _reportAssertion(0x00B793DC, 0x00B793AC, 0x8D);
        if (Active) DeactivateBase();
        if (Scene != null)
        {
            Scene.ReleaseRef();
            Scene = null;
        }
    }
}
