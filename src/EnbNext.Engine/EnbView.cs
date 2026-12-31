using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What fills the screen: the base of every view (0x14 bytes, vtable 00AFDFA4, 16 slots; view.cpp). It has the windows in it and hands them
/// the input. Managed, as the windows are. Type: +0x14.</summary>
public abstract class EnbView : IEnbPresentedView
{
    /// <summary>00B91D08: view.cpp.</summary>
    private const uint File = 0x00B91D08;

    /// <summary>+4: from a key or a gadget to the window that takes it.</summary>
    public readonly EnbInputDispatcher Dispatcher04 = new();
    /// <summary>+8 (+0xC the head, +0x10 the tail; vtable 00AFDFF0): the windows in it, the last one added last.</summary>
    public readonly EnbSList<IEnbMainViewInterface> Windows08 = new();
    /// <summary>ReportFailIfTriggered 00402C3E(message, file, line): the report, then on.</summary>
    public Action<uint, uint, int> ReportFailIfTriggered = EnbRetailReport.ReportFailIfTriggered;

    // ---- the slots ----

    /// <summary>vt+0 006B45A0 -&gt; DestroyViewObjectBase 006B45D0: a window that is still in it is asserted ("!InterfaceObjects.Head()" 00B91CE8, line 0x28);
    /// the dispatcher and the list freed. A derived class frees its own parts first.</summary>
    public virtual void Destroy()
    {
        if (Windows08.Head is not null) EnbRetailReport.ReportAssertionFailure(0x00B91CE8, File, 0x28);
        Dispatcher04.Destroy();
        Windows08.RemoveAll();
    }

    /// <summary>vt+0xC(clear the screen) (RET 4; pure here): the picture of one frame.</summary>
    public abstract int Render(bool flag);

    /// <summary>vt+0x10 006B46F0 (raw): every window counted, told to leave (vt+0x7C(0, 0)) and let go; one that stays is asserted ("!node" 00B70C90, line
    /// 0x4E).</summary>
    protected void DetachWindows()
    {
        var held = new EnbStdVector<IEnbMainViewInterface?>();
        for (var node = Windows08.Head; node is not null; node = node.Next0)
        {
            var window = EnbSList<IEnbMainViewInterface>.DataOf(node);
            window.Count3C++;
            held.PushBack(window);
        }
        var windows = held.AsWritableSpan();
        foreach (var window in windows)
        {
            window!.Vt7C();
            if (window is not EnbInterfaceWindow) Detach(window); // the sky and the unwired ones do not do it themselves
        }
        if (Windows08.Head is not null) EnbRetailReport.ReportAssertionFailure(0x00B70C90, File, 0x4E);
        foreach (ref var window in windows) IEnbMainViewInterface.Release(ref window);
        held.Tidy();
    }

    /// <summary>vt+0x14: the step of a frame (the base's ViewObjectUpdateChildren 006B4860).</summary>
    public virtual void UpdateView() => UpdateChildren();

    /// <summary>ViewObjectUpdateChildren 006B4860 (thunk 00415B90; raw): each window from the first on: an open one steps (vt+0x60) with the scene's sort list
    /// on its own layer (<see cref="EnbLocalInterfaceSort"/>), a closed one has vt+0x64. Retail reads the next node after the step, so a window that
    /// leaves the view in its own step sends it into the free nodes; here the others then wait for the next frame.</summary>
    public void UpdateChildren()
    {
        for (var node = Windows08.Head; node is not null; node = node.Next0)
        {
            var window = EnbSList<IEnbMainViewInterface>.DataOf(node);
            if (window.Byte7C)
            {
                if (window is EnbInterfaceWindow own)
                {
                    var sort = new EnbLocalInterfaceSort(own);
                    try { window.Vt60(); }
                    finally { sort.Close(); }
                }
                else window.Vt60();
            }
            else window.Vt64();
            if (!ReferenceEquals(node.Value4, window)) return;
        }
    }

    /// <summary>vt+0x18 00514CF0(on) (RET 4): it becomes the view that is shown, or stops to be it.</summary>
    public virtual void SetPresented(bool presented) { }

    /// <summary>vt+0x1C 006B4560: this as a view with an interface; none here.</summary>
    public virtual EnbUiView? AsUiView() => null;

    /// <summary>vt+0x20 00514D10: this as a view of the client; none here. (vt+0x24 00514D30 is the same for the main view, vt+0x28..+0x38 for others.)</summary>
    public virtual EnbClientView? AsClientView() => null;

    /// <summary>vt+0x3C 006B4580: the scene the mouse's picture is in; none here.</summary>
    public virtual object? GetBoundSceneObject() => null;

    /// <summary>vt+0x1C as the sclient calls it.</summary>
    public IEnbClientViewBase? GetClientViewBase() => AsUiView();

    // ---- the windows ----

    /// <summary>ClientViewAttachInterface 006B4940(window) (thunk 00406118, RET 4; raw): none is reported ("inter" 00B91D34, line 0x6A); else it goes to the end of the
    /// list, counted.</summary>
    public void Attach(IEnbMainViewInterface? window)
    {
        if (window is null)
        {
            ReportFailIfTriggered(0x00B91D34, File, 0x6A);
            return;
        }
        Windows08.AddTail(window);
        window.Count3C++;
    }

    /// <summary>006B4990(window) (thunk 00401F5A, RET 4; raw): out of the list and its count given back; none is reported (line 0x71); one that is not in it:
    /// false.</summary>
    public bool Detach(IEnbMainViewInterface? window)
    {
        if (window is null)
        {
            ReportFailIfTriggered(0x00B91D34, File, 0x71);
            return false;
        }
        if (!Windows08.Remove(window)) return false;
        if (--window.Count3C == 0) window.Delete38();
        return true;
    }
}
