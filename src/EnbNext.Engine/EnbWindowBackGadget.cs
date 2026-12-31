using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The background of a window (0x60 bytes, vtable 00AFB5F4; gd_uiback.cpp): behind the window's other gadgets, so that a click between them stays in the window. It never
/// flashes. Type: +0x60.</summary>
public class EnbWindowBackGadget : EnbWindowPartGadget
{
    /// <summary>00674260(object) (RET 4): the events 0x10FF, the sort 1000.</summary>
    public EnbWindowBackGadget(EnbRenderObjClass? robj) : base(robj, 0x10FF)
    {
        Flags5C &= 0xF7;
        SetSort(1000);
    }
}

/// <summary>What a movable background moves (8 bytes, vtable 00AFB794, whose three slots are pure). Made and counted with the window. Type: +0x8.</summary>
public abstract class EnbMoveTarget : EnbRefCountClass
{
    /// <summary>vt+8(place).</summary>
    public abstract void SetPlace(Vector3 place);
    /// <summary>vt+0xC(out).</summary>
    public abstract Vector3 GetPlace();
    /// <summary>vt+0x10.</summary>
    public abstract EnbRenderObjClass? GetRenderObject();
}

/// <summary>A render object that is moved (0xC bytes, vtable 00AFB77C, made by 006744E0). Type: +0xC.</summary>
public sealed class EnbRenderObjectMoveTarget : EnbMoveTarget
{
    /// <summary>+8, counted.</summary>
    public EnbRenderObjClass? Object08;

    private EnbRenderObjectMoveTarget(EnbRenderObjClass robj)
    {
        Object08 = robj;
        robj.AddRef();
    }

    /// <summary>006744E0(out, object) (cdecl; raw): none: reported ("!render_object" 00B76B50, line 0x41), none.</summary>
    public static EnbRenderObjectMoveTarget? Make(EnbRenderObjClass? robj)
    {
        if (robj is not null) return new EnbRenderObjectMoveTarget(robj);
        EnbRetailReport.ReportFailIfTriggered(0x00B76B50, EnbMovableBackGadget.File, 0x41);
        return null;
    }

    /// <summary>vt+4 00674660 -&gt; 00674690.</summary>
    protected override void Destruct()
    {
        Object08?.ReleaseRef();
        Object08 = null;
    }

    /// <summary>vt+8 006745F0(place): the object's vt+0x54.</summary>
    public override void SetPlace(Vector3 place) => Object08!.SetPosition(place);

    /// <summary>vt+0xC 00674610(out): 00941E60 of the object.</summary>
    public override Vector3 GetPlace()
    {
        Object08!.ValidateTransform();
        return new Vector3(Object08.Transform.M14, Object08.Transform.M24, Object08.Transform.M34);
    }

    /// <summary>vt+0x10 00674640.</summary>
    public override EnbRenderObjClass? GetRenderObject() => Object08;
}

/// <summary>MovableUIBackGadgetMoved (type descriptor 00B7D688): the player moved a window; sent on the interface's signal map with the background as the key. It holds
/// nothing.</summary>
public struct EnbBackMovedEvent;

/// <summary>MovableUIBackGadget (0xA4 bytes, vtable 00AFB6B8; gd_uiback.cpp): a background the window is moved by. Type: +0xA4.</summary>
public class EnbMovableBackGadget : EnbWindowBackGadget
{
    /// <summary>00B8D734: gd_uiback.cpp.</summary>
    internal const uint File = 0x00B8D734;

    /// <summary>+0x60: what is moved, counted.</summary>
    public EnbMoveTarget? Target60;
    /// <summary>+0x64: the last step with the button moved it.</summary>
    public bool Moved64;
    /// <summary>+0x68..+0x70: the mouse when the button went down, 0..1 of the screen, and 0.</summary>
    public Vector3 Press68;
    /// <summary>+0x74..+0x7C: the place at that time.</summary>
    public Vector3 Start74;
    /// <summary>+0x80..+0x88: the window's middle seen from its place.</summary>
    public Vector3 Middle80;
    /// <summary>+0x8C..+0x98: the part of the screen it stays in: the left, lower, right and upper edge.</summary>
    public float Left8C = -320f, Bottom90 = -240f, Right94 = 320f, Top98 = 240f;
    /// <summary>+0x9C / +0xA0: half the window's size.</summary>
    public float HalfWidth9C, HalfHeightA0;

    /// <summary>00674740(object, target) (RET 8): the middle and the size 0.</summary>
    public EnbMovableBackGadget(EnbRenderObjClass? robj, EnbMoveTarget? target) : base(robj)
    {
        Target60 = target;
        target?.AddRef();
    }

    /// <summary>00674310(object, middle) (gd_text_editor.cpp, RET 8): it moves that object itself, and its box gives the size. Without an object retail reads through a null after the
    /// report of 006744E0; here it moves nothing.</summary>
    public EnbMovableBackGadget(EnbRenderObjClass? robj, Vector3 middle) : base(robj)
    {
        Middle80 = middle;
        Target60 = EnbRenderObjectMoveTarget.Make(robj);
        if (Target60?.GetRenderObject() is not { } moved) return;
        ref readonly var box = ref moved.GetBoundingBox();
        (HalfWidth9C, HalfHeightA0) = (box.Extent.X, box.Extent.Y);
    }

    /// <summary>vt+0 00674710 -&gt; 00674860.</summary>
    protected override void Destruct()
    {
        Target60?.ReleaseRef();
        Target60 = null;
        base.Destruct();
    }

    /// <summary>vt+0x2C 006748F0(event, x, y, events) (RET 0x10; raw): a press holds the button and notes the mouse and the place. Held: the place goes with the mouse in whole
    /// pixels of the 640 x 480 screen (rounded down) and stays inside the edges, the right and the upper one after the left and the lower; another place is set and the event is sent. True
    /// always.</summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        if (!base.OnEvent(ref e, x, y, events)) return false;
        if (Target60 is null) return true;
        if ((events & 1) != 0)
        {
            Moved64 = false;
            Press68 = new Vector3(x, y, 0f);
            Start74 = Target60.GetPlace();
            Capture();
            return true;
        }
        if (StickyLeft != this) return true;
        if ((events & 4) != 0)
        {
            Moved64 = false;
            ReleaseCapture();
            return true;
        }
        if ((events & 2) == 0) return true;
        float wayX = x - Press68.X, wayY = y - Press68.Y;
        wayX *= 640f;
        wayY *= -480f;
        var place = new Vector3(Start74.X + wayX, Start74.Y + wayY, Start74.Z + -Press68.Z);
        place.X = (float)Math.Floor((double)place.X);
        place.Y = (float)Math.Floor((double)place.Y);
        float most = Right94 - HalfWidth9C - Middle80.X;
        float least = Left8C + HalfWidth9C - Middle80.X;
        place.X = Inside(place.X, least, most);
        most = Top98 - HalfHeightA0 - Middle80.Y;
        least = Bottom90 + HalfHeightA0 - Middle80.Y;
        place.Y = Inside(place.Y, least, most);
        var now = Target60.GetPlace();
        if (Same(place.X, now.X) && Same(place.Y, now.Y) && Same(place.Z, now.Z))
        {
            Moved64 = false;
            return true;
        }
        Moved64 = true;
        Target60.SetPlace(place);
        var moved = new EnbBackMovedEvent();
        EnbSignalMap.Interface.Emit(SignalKey, this, ref moved);
        return true;
    }

    // FCOMP with TEST AH, 1 and TEST AH, 0x41: below the least (or unordered) the least; above the most the most.
    internal static float Inside(float v, float least, float most) => !(v >= least) ? least : v > most ? most : v;

    // FCOMP and TEST AH, 0x40: equal or unordered.
    private static bool Same(float a, float b) => !(a < b || a > b);
}

/// <summary>The background of the star map (0x68 bytes, vtable 00AFB7AC; gd_uiback.cpp; made in 007C6BF0): hit in the rectangle between two bones of its object. Type:
/// +0x68.</summary>
public class EnbBoneBackGadget : EnbWindowBackGadget
{
    /// <summary>+0x60 / +0x64: the bones "back_tl" (00B8D774) and "back_br" (00B8D768).</summary>
    public readonly int TopLeft60, BottomRight64;

    /// <summary>00674C10(object) (RET 4; raw): none: reported ("!robj" 00B7200C, line 0xC6).</summary>
    public EnbBoneBackGadget(EnbRenderObjClass? robj) : base(robj)
    {
        if (robj is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7200C, EnbMovableBackGadget.File, 0xC6);
            return;
        }
        TopLeft60 = robj.GetBoneIndex("back_tl");
        BottomRight64 = robj.GetBoneIndex("back_br");
    }

    /// <summary>vt+0x30 00674DE0(x, y) (RET 8; raw): no object: reported (line 0xCF), false.</summary>
    public override bool HitTest(float x, float y)
    {
        if (Object30 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7200C, EnbMovableBackGadget.File, 0xCF);
            return false;
        }
        x = x * 640f - 320f;
        y = 240f - y * 480f;
        var topLeft = Object30.GetBoneTransform(TopLeft60);
        var bottomRight = Object30.GetBoneTransform(BottomRight64);
        return !(topLeft.M14 > x) && bottomRight.M14 >= x && topLeft.M24 >= y && !(bottomRight.M24 > y);
    }
}

/// <summary>The corner a chat window is made larger by (0x8C bytes, vtable 00AFA954; gd_resize.cpp; two in 005723B0): it only says how large; the window reads it and moves its parts.
/// Type: +0x8C.</summary>
public class EnbResizeGadget : EnbWindowPartGadget
{
    /// <summary>00B8D340: gd_resize.cpp.</summary>
    private const uint File = 0x00B8D340;

    /// <summary>+0x60 / +0x64: the corner's place that counts as no size (0066BDA0).</summary>
    public float StartX60, StartY64;
    /// <summary>+0x68 / +0x6C: the size: how far the mouse is right of that place, and below it.</summary>
    public float Width68, Height6C;
    /// <summary>+0x70..+0x7C: the smallest and the largest size.</summary>
    public float LeastWidth70, LeastHeight74, MostWidth78, MostHeight7C;
    /// <summary>+0x80 / +0x84: the corner seen from the mouse when the button went down.</summary>
    public float GripX80, GripY84;
    /// <summary>+0x88: the left button is held.</summary>
    public bool Held88;

    /// <summary>0066BA50(object) (RET 4): the events 0x77, all 0.</summary>
    public EnbResizeGadget(EnbRenderObjClass? robj) : base(robj, 0x77) { }

    /// <summary>vt+0x40 0066BD60(on) (RET 4): hidden while it is off.</summary>
    public override void SetEnabled(bool on)
    {
        SetHidden(!on);
        base.SetEnabled(on);
    }

    /// <summary>0066BDA0: the place it has now is the one without a size.</summary>
    public void StartHere()
    {
        if (Object30 is null) return;
        Object30.ValidateTransform();
        (StartX60, StartY64) = (Object30.Transform.M14, Object30.Transform.M24);
    }

    /// <summary>vt+0x2C 0066BB10(event, x, y, events) (RET 0x10; raw): no object: reported ("!Peek_Render_Obj()" 00B8D328, line 0x40), false. The right button is held and nothing
    /// more. The left one, from the press to the release: the size from the mouse, not below the least nor above the most.</summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        if (Object30 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8D328, File, 0x40);
            return false;
        }
        if (!base.OnEvent(ref e, x, y, events)) return false;
        x = x * 640f - 320f;
        y = 240f - y * 480f;
        if ((events & 0x10) != 0)
        {
            Capture();
            return true;
        }
        if ((events & 0x40) != 0 && StickyRight == this)
        {
            ReleaseCapture();
            return true;
        }
        if ((events & 1) != 0)
        {
            Object30.ValidateTransform();
            GripX80 = Object30.Transform.M14 - x;
            GripY84 = Object30.Transform.M24 - y;
            Held88 = true;
            Capture();
        }
        else if (StickyLeft != this) return false;
        else if ((events & 4) != 0)
        {
            Held88 = false;
            ReleaseCapture();
        }
        else if ((events & 2) == 0) return false;
        Width68 = EnbMovableBackGadget.Inside(x - StartX60, LeastWidth70, MostWidth78);
        Height6C = EnbMovableBackGadget.Inside(StartY64 - y, LeastHeight74, MostHeight7C);
        return true;
    }
}
