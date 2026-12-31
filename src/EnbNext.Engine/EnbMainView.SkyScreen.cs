using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>MainView +0x1DC: the sky screen 0053AA30 (vtable 00AEE924) through MainView's interface seam. Its render part
/// is the walled <see cref="EnbSkyScreen"/>.</summary>
public sealed class EnbMainViewSkyScreen(EnbSkyScreen screen) : IEnbMainViewInterface
{
    public EnbSkyScreen Screen { get; } = screen;
    public bool Byte7C => Screen.Active;
    /// <summary>+0x3C.</summary>
    public int Count3C { get => Screen.Count3C; set => Screen.Count3C = value; }
    /// <summary>vt+0x60 = 0053AE30: the sky follows the camera.</summary>
    public void Vt60() => Screen.Update();
    /// <summary>vt+0x64 = 005156B0 (vtable 00AEE924 +0x64 -> thunk 00407F72): returns.</summary>
    public void Vt64() { }
    /// <summary>vt+0x58 = 0053AC00.</summary>
    public void Vt58() => Screen.Activate();
    /// <summary>vt+0x5C = 0053AC40.</summary>
    public void Vt5C() => Screen.Deactivate();
    /// <summary>vt+0x88 = 0053AC80.</summary>
    public void Vt88(EnbRenderObjClass? obj) => Screen.SetSky(obj);
    /// <summary>vt+0x8C = 0053AD40.</summary>
    public void Vt8C(EnbRenderObjClass? obj) => Screen.SetOverride(obj);
    /// <summary>vt+0x7C(0, 0) = 005412F0.</summary>
    public void Vt7C() => Screen.LeaveView();
    /// <summary>+0x38 vt+0 = 0045CC10: vt+4(1), the destructor 0053AA80.</summary>
    public void Delete38() => Screen.Destroy();
}

public sealed partial class EnbMainView : IEnbSkyScreenView
{
    /// <summary>vt+0x58 = 0050B8C0: +0x12C.</summary>
    public EnbCameraClass? GetSkyCamera() => Camera;

    /// <summary>vt+0x50 = 0050B780: +0x1C, and its list +0x9C.</summary>
    public bool HasUiList() => View1C?.List9C != null;

    /// <summary>InitializeMainViewUiInterfaces 0050C690's +0x1DC step (0050C949..0050C96F): the 0x8C screen 0053AA30(this,
    /// +0x110) kept at +0x1DC, its vt+0x54, its vt+0x58, then ClientViewAttachInterface 00406118(this, +0x1DC) (<see
    /// cref="EnbView.Attach"/>).</summary>
    public EnbMainViewSkyScreen CreateSkyScreen(Action<uint, uint, int> reportAssertion)
    {
        var screen = new EnbSkyScreen(this, Scene110, reportAssertion, (m, f, l) => ReportFailIfTriggered(m, f, l));
        var held = new EnbMainViewSkyScreen(screen);
        Interface1DC = held;
        screen.Initialize();
        held.Vt58();
        Attach(held);
        return held;
    }
}
