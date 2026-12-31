namespace EnbNext.Engine;

/// <summary>A client view as SClientActivatePresentation 00742530 presents it: the view vtable slots +0x18, +0x1C and
/// +0x3C beside the per-frame render vt+0xC.</summary>
public interface IEnbPresentedView : IEnbClientView
{
    /// <summary>vt+0x18(flag): 0 when the view stops being the active one, 1 when it becomes it.</summary>
    void SetPresented(bool presented);
    /// <summary>vt+0x1C: the client view base (its +0x2C is read into sclient +0x1278); null allowed.</summary>
    IEnbClientViewBase? GetClientViewBase();
    /// <summary>vt+0x3C: the object the bound user-interface object +0x1274 is given (SetBoundSceneObject).</summary>
    object? GetBoundSceneObject();
    /// <summary>vt+0x14: the per-frame view update SClientRunFrame 00742B60 calls on +0x1350 (MainView: 005129D0).</summary>
    void UpdateView();
}

/// <summary>The client view base as 00742530 reads it.</summary>
public interface IEnbClientViewBase
{
    /// <summary>+0x2C: the 0x4C object 006611B0.</summary>
    object? Object2C { get; }
}

/// <summary>MainView +0x80, the radar system (007BC930 releases it; RadarSystemRefreshObjectPresentations 007BCA70), as
/// MainView vt+0x18 00514930 uses it. The radar is user-interface state.</summary>
public interface IEnbMainViewRadar
{
    /// <summary>007BCA40 (thiscall, RET 4; its argument is not read): +0x3C vt+4, then +0x40 vt+4.</summary>
    void Refresh();
}

/// <summary>The sclient's user-interface objects as SClientActivatePresentation 00742530 and SClientUpdateScenePresentation
/// 00744690 use them (+0x1274 the bound object, +0x127C, +0x1280, +0x1284, +0x1290, +0x1298, and the MainView-held +0x34,
/// +0x1E4, +0x1D0 steps).</summary>
public interface IEnbSClientInterface
{
    /// <summary>00742530 first: 00695F40(+0x1284), 005685C0(+0x127C).</summary>
    void ClearViewPanels();
    /// <summary>00742530 with no view: SetBoundSceneObject(+0x1274, 0), +0x1284 / +0x127C / +0x1290 vt+0x7C(0, 0).</summary>
    void PresentationCleared();
    /// <summary>00742530: SetBoundSceneObject(+0x1274, the view's vt+0x3C).</summary>
    void BindSceneObject(object? sceneObject);
    /// <summary>00742530, the MainView (or +0x135C) branch before byte +0x1388 = 0: +0x1284 / +0x127C vt+0x7C(viewBase, 1),
    /// the +0x34 objects of +0x1354 and +0x135C vt+0x5C.</summary>
    void ShowViewPanels(IEnbClientViewBase? viewBase);
    /// <summary>00742530, the same branch after byte +0x1388 = 0: 0064EED0(+0x1298), the +0x1E4 object of +0x1354 and the
    /// +0x1A4 object of +0x135C vt+0x5C when their byte +0x7C is set, 00584A20 of +0x1354's +0x1D0.</summary>
    void AfterViewPanelsShown();
    /// <summary>00742530, any other view: +0x1284 / +0x127C vt+0x7C(0, 0).</summary>
    void HideViewPanels();
    /// <summary>00742530 with a view: +0x1290 vt+0x7C(the view's vt+0x1C, called again, 1) (raw 007426AF).</summary>
    void Present1290(IEnbClientViewBase? viewBase);
    /// <summary>00742530 last: +0x1280 vt+0x7C(viewBase, 1) (viewBase null with no view).</summary>
    void Present1280(IEnbClientViewBase? viewBase);
    /// <summary>00515440(+0x1274) in 00744690: the bound object updated (mouse position 0042ECF0, its +4 vt+0x54, its
    /// +0x2C vt+0x10).</summary>
    void UpdateBoundObject();
}
