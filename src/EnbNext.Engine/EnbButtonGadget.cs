using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A gadget that is pressed (0x64 bytes, vtable 00AFA890, 41 slots; gd_proxy.cpp): it takes the button that is pressed on it until the release, and shows by
/// its colour or by going away that it is held or off. In client.exe it is made only as the base of <see cref="EnbUiButtonGadget"/>. Managed like every gadget. Type:
/// +0x64.</summary>
public class EnbButtonGadget : EnbRenderObjectGadget
{
    /// <summary>The bits of <see cref="Looks60"/>: dimmed while it is held, dimmed while it is off, hidden while it is off.</summary>
    public const uint DimsHeld = 1, DimsOff = 2, HidesOff = 4;

    /// <summary>+0x60: how it shows its state.</summary>
    public uint Looks60;

    /// <summary>0066B770(object, layer, events, looks) (RET 0x10).</summary>
    public EnbButtonGadget(EnbRenderObjClass? robj, in EnbRenderLayer layer, uint eventMask, uint looks) : base(robj, in layer, eventMask) => Looks60 = looks;

    /// <summary>0066B7E0(object, events, looks) (RET 0xC): no layer yet.</summary>
    public EnbButtonGadget(EnbRenderObjClass? robj, uint eventMask, uint looks) : base(robj, eventMask) => Looks60 = looks;

    /// <summary>vt+0x40 0066B840(on) (RET 4; raw): on: shown again and plain again. Off: dimmed, or when it only dims while held and is held now, plain; then
    /// hidden. Then the base's (0065F640), which lets the button go.</summary>
    public override void SetEnabled(bool on)
    {
        if (on)
        {
            if ((Looks60 & HidesOff) != 0) SetHidden(false);
            if ((Looks60 & DimsOff) != 0) Undim();
        }
        else
        {
            if ((Looks60 & DimsOff) != 0) Dim();
            else if ((Looks60 & DimsHeld) != 0 && (StickyLeft == this || StickyRight == this)) Undim();
            if ((Looks60 & HidesOff) != 0) SetHidden(true);
        }
        base.SetEnabled(on);
    }

    /// <summary>vt+0x2C 0066B910(event, x, y, events) (RET 0x10; raw): nothing while it is off. A press is told, and when the gadget takes that button's release (4 or 0x40 of its
    /// events) it holds the button and dims. The release makes it plain, is told, and lets the button go. Held, and the wheel: told.</summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        if (!IsEnabled()) return false;
        if ((events & 0x11) != 0)
        {
            base.OnEvent(ref e, x, y, events);
            if ((EventMask10 & ((events & 1) != 0 ? 4u : 0x40u)) == 0) return true;
            Capture();
            if ((Looks60 & DimsHeld) != 0) Dim();
            return true;
        }
        if (((events & 4) != 0 && StickyLeft == this) || ((events & 0x40) != 0 && StickyRight == this))
        {
            if ((Looks60 & DimsHeld) != 0) Undim();
            base.OnEvent(ref e, x, y, events);
            ReleaseCapture();
            return true;
        }
        if (!((events & 2) != 0 && StickyLeft == this) && !((events & 0x20) != 0 && StickyRight == this) && (events & 0x1000) == 0) return false;
        base.OnEvent(ref e, x, y, events);
        return true;
    }
}

/// <summary>The button of a window (0x64 bytes, vtable 00AFB934; gd_uiback.cpp): its object is a part of the window's, which has it in the scene already,
/// so the gadget neither puts it there nor takes it out. Nearly every button of the windows, made when they open. Type: +0x64.</summary>
public class EnbUiButtonGadget : EnbButtonGadget
{
    /// <summary>00B8D734: gd_uiback.cpp.</summary>
    private const uint File = 0x00B8D734;

    /// <summary>LogoWidgetCtor 00675240(object, layer, events, looks) (thunk 0040F4CF, RET 0x10).</summary>
    public EnbUiButtonGadget(EnbRenderObjClass? robj, in EnbRenderLayer layer, uint eventMask, uint looks) : base(robj, in layer, eventMask, looks) { }

    /// <summary>00675310(object, events, looks) (RET 0xC).</summary>
    public EnbUiButtonGadget(EnbRenderObjClass? robj, uint eventMask, uint looks) : base(robj, eventMask, looks) { }

    /// <summary>00675170(mesh, name, layer, events, looks) (by decompile): the part of that name in the window's object (005B8B40), whose count of the search goes
    /// back.</summary>
    public EnbUiButtonGadget(EnbBridgeInterfaceMesh mesh, string name, in EnbRenderLayer layer, uint eventMask, uint looks)
        : base(mesh.FindSubObject(name), in layer, eventMask, looks) => ReleaseSearch();

    /// <summary>00675280(mesh, name, events, looks) (RET 0x10).</summary>
    public EnbUiButtonGadget(EnbBridgeInterfaceMesh mesh, string name, uint eventMask, uint looks)
        : base(mesh.FindSubObject(name), eventMask, looks) => ReleaseSearch();

    // A part that is not there ends the client in retail: refused, reported ("!robj" 00B7200C, without a line of retail's: 0).
    private void ReleaseSearch()
    {
        if (Object30 is null) EnbRetailReport.ReportFailIfTriggered(0x00B7200C, File, 0);
        else Object30.ReleaseRef();
    }

    /// <summary>vt+0x74 0058E5B0: nothing.</summary>
    public override void AddToLayer() { }
    /// <summary>vt+0x78 006607D0: only the flash ends.</summary>
    public override void RemoveFromLayer() => StopFlash();
}

/// <summary>A gadget on a part of a window's object that is not a button (0x60 bytes, vtable 00AFB870; gd_uiback.cpp): not put into the scene either. Type: +0x60.</summary>
public class EnbWindowPartGadget : EnbRenderObjectGadget
{
    /// <summary>00675050(object, layer, events) (thunk 0040B95B, RET 0xC).</summary>
    public EnbWindowPartGadget(EnbRenderObjClass? robj, in EnbRenderLayer layer, uint eventMask) : base(robj, in layer, eventMask) { }

    /// <summary>00675120(object, events) (thunk 00402B6C, RET 8).</summary>
    public EnbWindowPartGadget(EnbRenderObjClass? robj, uint eventMask) : base(robj, eventMask) { }

    /// <summary>vt+0x74 0051ADC0: nothing.</summary>
    public override void AddToLayer() { }
    /// <summary>vt+0x78 006607D0: only the flash ends.</summary>
    public override void RemoveFromLayer() => StopFlash();
}

/// <summary>A thing with a picture that has no window of its own (<see cref="EnbDynamicObject"/>), as its gadget uses it. Counted.</summary>
public interface IEnbDynamicObject : IEnbRefCounted
{
    /// <summary>+8: its object.</summary>
    EnbRenderObjClass? RenderObject08 { get; }
    /// <summary>vt+0x30(box): where it is.</summary>
    void GetBox30(out EnbAABoxClass box);
}

/// <summary>The button of a dynamic object (0x6C bytes, vtable 00AF9FD4; gd_buffgadg.cpp 00668860 / 006689C0 and gd_dynamicwindow.cpp 00668C80): hit in the object's
/// box, and lit while the mouse is on it. Type: +0x6C.</summary>
public class EnbDynamicObjectGadget : EnbUiButtonGadget
{
    /// <summary>00B8CF58: gd_dynamicwindow.cpp.</summary>
    private const uint File = 0x00B8CF58;

    /// <summary>+0x64, counted.</summary>
    public IEnbDynamicObject? Dynamic64;
    /// <summary>+0x68: darker (0.6) while the mouse is not on it.</summary>
    public bool Lights68;

    /// <summary>00668860(object, events, looks, lights) and 006689C0, the same with a pointer that is not counted yet (both RET 0x10).</summary>
    public EnbDynamicObjectGadget(IEnbDynamicObject? dynamic, uint eventMask, uint looks, bool lights) : base(null, eventMask, looks)
    {
        Lights68 = lights;
        dynamic?.AddRef();
        Dynamic64 = dynamic;
        SetObject(dynamic?.RenderObject08);
        if (dynamic is not null && lights) Light(0.6f);
    }

    /// <summary>00668BE0(object) (thunk 00405367, RET 4): another one.</summary>
    public void SetDynamic(IEnbDynamicObject? dynamic)
    {
        dynamic?.AddRef();
        Dynamic64?.ReleaseRef();
        Dynamic64 = dynamic;
        SetObject(dynamic?.RenderObject08);
        if (dynamic is not null && Lights68) Light(0.6f);
    }

    /// <summary>vt+0 00668990 -&gt; 00668B20: no object (0066C000), the dynamic object, the base's.</summary>
    protected override void Destruct()
    {
        SetObject(null);
        Dynamic64?.ReleaseRef();
        Dynamic64 = null;
        base.Destruct();
    }

    private void Light(float bright) => EnbEffectMaterials.SetEmissiveRecursive(Object30, bright, bright, bright);

    /// <summary>vt+0x24 00668970 (RET 0xC): it never flashes.</summary>
    public override EnbRenderObjClass? GetFlashObject(ref Vector3 position, ref float frame, bool arrows) => null;

    /// <summary>vt+0x30 00668C80(x, y) (RET 8; raw): none: reported ("!DynamicObject" 00B8CF44, line 0x3D). An object that is hidden or in no scene is not hit.</summary>
    public override bool HitTest(float x, float y)
    {
        if (Dynamic64 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8CF44, File, 0x3D);
            return false;
        }
        if (Object30 is not { } robj || robj.IsHidden() || robj.PeekScene() is null) return false;
        if (Lights68) Light(0.6f);
        Dynamic64.GetBox30(out var box);
        x = x * 640f - 320f;
        y = 240f - y * 480f;
        if (!(x >= box.Center.X - box.Extent.X)) return false;
        if (x > box.Extent.X + box.Center.X) return false;
        if (box.Center.Y - box.Extent.Y > y) return false;
        if (!(box.Extent.Y + box.Center.Y >= y)) return false;
        if (Lights68) Light(1f);
        return true;
    }
}
