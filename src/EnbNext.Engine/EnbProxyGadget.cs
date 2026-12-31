using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A gadget that stands for another one (0x74 bytes, vtable 00AFA6E8, 44 slots; gd_proxy.cpp): what the mouse does on it, the other one gets. Made in the trade window
/// (00650A40) and as the base of <see cref="EnbPictureProxyGadget"/>. The other gadget is not counted; its owner calls <see cref="SetTarget"/> with none before it goes. Type:
/// +0x74.</summary>
public class EnbProxyGadget : EnbUiButtonGadget
{
    /// <summary>00B8D2F8: gd_proxy.cpp.</summary>
    protected const uint ProxyFile = 0x00B8D2F8;

    /// <summary>+0x64: the gadget it stands for.</summary>
    public EnbRenderObjectGadget? Target64;
    /// <summary>+0x68: the events it was made with.</summary>
    public readonly uint OwnEvents68;
    /// <summary>+0x6C: its key is held (the shortcut bar's, 006120E0).</summary>
    public bool KeyHeld6C;
    /// <summary>+0x70: the holder of the left button before <see cref="BorrowLeftButton"/>.</summary>
    public EnbGadget? StickySave70;

    /// <summary>0066B240(object, layer, events) (RET 0xC): the looks 3.</summary>
    public EnbProxyGadget(EnbRenderObjClass? robj, in EnbRenderLayer layer, uint eventMask) : base(robj, in layer, eventMask, DimsHeld | DimsOff) => OwnEvents68 = eventMask;

    /// <summary>vt+0xA4 0066B300(gadget) (RET 4).</summary>
    public virtual void SetTarget(EnbRenderObjectGadget? target) => Target64 = target;
    /// <summary>vt+0xA8 0066B290: this.</summary>
    public virtual EnbProxyGadget GetProxy() => this;
    /// <summary>vt+0xAC 0066B400: its own number.</summary>
    public virtual uint GetProxyNumber() => Number04;

    /// <summary>vt+0x30 0066B320(x, y) (RET 8; raw): hidden and without a target it is not hit. The target gets the flag "under the mouse" with the answer. One without an
    /// object and a target reads through a null in retail; here it is not hit (its object is asked for by the base).</summary>
    public override bool HitTest(float x, float y)
    {
        if (Target64 is null && Object30 is { } robj && robj.IsHidden()) return false;
        bool hit = base.HitTest(x, y);
        if (Target64 is { } target) target.Flags2C = (hit ? 4u : 0u) | target.Flags2C & 0xFFFFFFFB;
        return hit;
    }

    /// <summary>vt+0x2C 0066B390(event, x, y, events) (RET 0x10; raw): the target's vt+0x2C; without one a button's.</summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
        => Target64 is { } target ? target.OnEvent(ref e, x, y, events) : base.OnEvent(ref e, x, y, events);

    /// <summary>0066B420(on) (thunk to it in 006120E0, RET 4; raw), before a key is handed on as a press or a release: the left button's holder is put aside, and on: the
    /// target (this without one) holds it, off: nobody. One put aside already is asserted ("!StickySave" 00B8D2E8, line 0x6B) and lost.</summary>
    public void BorrowLeftButton(bool on)
    {
        if (StickySave70 is not null) EnbRetailReport.ReportAssertionFailure(0x00B8D2E8, ProxyFile, 0x6B);
        StickySave70 = StickyLeft;
        StickyLeft = on ? Target64 ?? (EnbGadget)this : null;
    }

    /// <summary>0066B4A0: the holder from before again.</summary>
    public void ReturnLeftButton()
    {
        StickyLeft = StickySave70;
        StickySave70 = null;
    }
}

/// <summary>A proxy that shows the picture of the gadget it stands for (0x78 bytes, vtable 00AFA7BC; gd_proxy.cpp): that one's object is put into the scene at the place of its own.
/// In client.exe it is made only as the base of <see cref="EnbShortcutGadget"/>. Type: +0x78.</summary>
public class EnbPictureProxyGadget : EnbProxyGadget
{
    /// <summary>Not in the original client: the window it is on is not seen, and neither is the picture; the target is as it was.</summary>
    internal bool IsUnseen;

    /// <summary>+0x74: the outermost holder of the target's object, counted.</summary>
    public EnbRenderObjClass? Shown74;

    /// <summary>0066B4C0(object, layer, events) (RET 0xC).</summary>
    public EnbPictureProxyGadget(EnbRenderObjClass? robj, in EnbRenderLayer layer, uint eventMask) : base(robj, in layer, eventMask) { }

    /// <summary>vt+0 0066B530 -&gt; 0066B560: the picture is released (it is not taken out of the scene), then the base's.</summary>
    protected override void Destruct()
    {
        Shown74?.ReleaseRef();
        Shown74 = null;
        base.Destruct();
    }

    /// <summary>vt+0xC 0066B510.</summary>
    public override EnbPictureProxyGadget AsPictureProxy() => this;

    /// <summary>vt+0x24 0066B5F0(position, frame, with arrows) (RET 0xC; raw): the target's object at the place of this one's; without a target its own, but only with
    /// arrows. A target and no object of its own ends the client in retail: refused, reported ("RObj" 00B821B8, without a line of retail's: 0).</summary>
    public override EnbRenderObjClass? GetFlashObject(ref Vector3 position, ref float frame, bool arrows)
    {
        if (Target64 is null) return arrows ? base.GetFlashObject(ref position, ref frame, arrows) : null;
        var robj = Target64.GetFlashObject(ref position, ref frame, arrows);
        if (Object30 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B821B8, ProxyFile, 0);
            return null;
        }
        Object30.ValidateTransform();
        position = new Vector3(Object30.Transform.M14, Object30.Transform.M24, Object30.Transform.M34);
        return robj;
    }

    /// <summary>vt+0xA4 0066B690(gadget) (RET 4; raw): the old picture out of the scene and released, and the own events again. A new target: its object, or the outermost one
    /// that holds it, gets the transform of this one's object and goes into that one's scene; the events are the target's. An own object that is missing or in
    /// no scene ends the client in retail: refused, reported as above, and no picture is shown.</summary>
    public override void SetTarget(EnbRenderObjectGadget? target)
    {
        Target64 = target;
        if (Shown74 is not null)
        {
            Shown74.RemoveFromScene();
            Shown74.ReleaseRef();
            Shown74 = null;
            EventMask10 = OwnEvents68;
        }
        if (target is null) return;
        if (target.Object30 is { } picture)
        {
            while (picture.GetContainer() is { } holder) picture = holder;
            if (IsUnseen) { }
            else if (Object30?.PeekScene() is not { } scene) EnbRetailReport.ReportFailIfTriggered(0x00B821B8, ProxyFile, 0);
            else
            {
                Shown74 = picture;
                picture.AddRef();
                Object30.ValidateTransform();
                picture.SetTransform(Object30.Transform);
                picture.AddToScene(scene);
            }
        }
        EventMask10 = target.EventMask10;
    }
}

/// <summary>The shortcut bar (ui_scut.cpp, <see cref="EnbShortcutBar"/>) as its gadgets use it.</summary>
public interface IEnbShortcutBar
{
    /// <summary>006124F0(gadget): +0x48, the shortcut the player holds with the mouse, or none.</summary>
    void SetActiveShortcut(EnbShortcutGadget? shortcut);
    /// <summary>ShortcutBar_SetGadgetAtGroupButton(gadget, button, group, tell) (thunk 004059ED): the group -1 is the one that is shown.</summary>
    void SetGadgetAtGroupButton(EnbRenderObjectGadget? gadget, int button, int group, bool tell);
}

/// <summary>A place of the shortcut bar (0x80 bytes, vtable 00AFAC78; gd_robj.cpp). Type: +0x80.</summary>
public class EnbShortcutGadget : EnbPictureProxyGadget
{
    /// <summary>+0x78.</summary>
    public readonly IEnbShortcutBar Bar78;
    /// <summary>+0x7C: the button's number.</summary>
    public readonly int Button7C;

    /// <summary>0066C9C0(bar, object, layer, events, button) (RET 0x14).</summary>
    public EnbShortcutGadget(IEnbShortcutBar bar, EnbRenderObjClass? robj, in EnbRenderLayer layer, uint eventMask, int button) : base(robj, in layer, eventMask)
        => (Bar78, Button7C) = (bar, button);

    /// <summary>vt+0x14 0066CA10.</summary>
    public override EnbShortcutGadget AsShortcut() => this;

    /// <summary>vt+0x2C 0066CA80(event, x, y, events) (RET 0x10; raw): what the proxy does (0066B390); when that took it, a press makes this the bar's active shortcut and the
    /// release ends that. (Retail asks the bar's view for the mouse, vt+0x44, before both and does nothing with the answer.)</summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        if (!base.OnEvent(ref e, x, y, events)) return false;
        if ((events & 1) != 0) Bar78.SetActiveShortcut(this);
        else if ((events & 4) != 0) Bar78.SetActiveShortcut(null);
        return true;
    }

    /// <summary>ShortcutGadget_AttachToRecordedBarButton 0066CB20(gadget) (RET 4; raw): that gadget on this place of the bar.</summary>
    public void PutHere(EnbRenderObjectGadget? gadget) => Bar78.SetGadgetAtGroupButton(gadget, Button7C, -1, true);

    /// <summary>0066CB50, once a frame (00612430): the target's vt+0x84 with this.</summary>
    public void StepTarget() => Target64?.StepShortcut(this);
}
