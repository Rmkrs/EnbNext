using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A moving button that can tell how long it is held (0x88 bytes, vtable 00AFB498; gd_text_editor.cpp): the cockpit's THROTTLE and REVERSE (0057DD20), made with it. Type:
/// +0x88.</summary>
public class EnbHeldButtonGadget : EnbMovingButtonGadget
{
    /// <summary>+0x80: 0 a press and a release are noted, 1 the release only and the time is counted, 2 the press only.</summary>
    public int Mode80;
    /// <summary>+0x84: how long it has been held, in seconds.</summary>
    public float Held84;

    /// <summary>00673EE0(object, textured, layer, u, v) (RET 0x14): the looks 3.</summary>
    public EnbHeldButtonGadget(EnbRenderObjClass? robj, EnbRenderObjClass? textured, in EnbRenderLayer layer, int wayU, int wayV)
        : base(robj, textured, in layer, wayU, wayV, DimsHeld | DimsOff) { }

    /// <summary>vt+0x2C 00673F80(event, x, y, events) (RET 0x10; raw): a button's (0066B910); a press and a release begin the time anew, and so does a step without a button while it is
    /// on.</summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        if (!IsEnabled()) return false;
        if ((events & 0x11) != 0)
        {
            PressButton(ref e, x, y, events);
            Held84 = 0f;
            if (Mode80 is 0 or 2) Pressed64 = true;
            return true;
        }
        if ((events & 0x22) != 0)
        {
            PressButton(ref e, x, y, events);
            if (Mode80 == 1) Held84 = FrameSeconds() + Held84;
            return true;
        }
        if ((events & 0x44) != 0)
        {
            PressButton(ref e, x, y, events);
            Held84 = 0f;
            if (Mode80 is 0 or 1) Released66 = true;
            return true;
        }
        Held84 = 0f;
        return false;
    }

    /// <summary>006740E0(seconds) (RET 4; raw): held longer than that, and the time begins anew.</summary>
    public bool TakeHeld(float seconds)
    {
        if (Mode80 != 1 || !(Held84 > seconds)) return false;
        Held84 = 0f;
        return true;
    }

    /// <summary>00674120(on) (RET 4).</summary>
    public void CountTime(bool on) => Mode80 = on ? 1 : 0;
    /// <summary>00674160(on) (RET 4).</summary>
    public void NotePressOnly(bool on) => Mode80 = on ? 2 : 0;
}
