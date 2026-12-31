using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The player's ship in the equipment window (0xB0 bytes, constructor 00541DE0; ship_equip_pip.cpp, <see cref="EnbShipEquipPip"/>) as its gadget and the equipment window use it.</summary>
public interface IEnbShipEquipPip : IEnbPipScene
{
    /// <summary>00542A10(mouse, first) (thunk 00418B83): the ship turned with the mouse (its place 0..1 on the screen); the first call of a drag only keeps the
    /// place.</summary>
    void Turn(in Vector2 mouse, bool first);
    /// <summary>00542EE0(way) (thunk 00404EC6): nearer or further, a part of the ship's size.</summary>
    void Zoom(float way);
    /// <summary>007BACD0, 007BB080 and 007BB110, as every scene in a window has them (<see cref="EnbPipScene"/>).</summary>
    bool Configure(EnbRenderObjClass? place, bool byBones);
    bool Show(EnbUiView? view, int polygons, uint level);
    bool Hide();
    /// <summary>00542250(object) (RET 4), once a frame: the ship it shows; none: nothing.</summary>
    void SetShip(EnbRenderObjClass? ship);
    /// <summary>vt+0(1).</summary>
    void Destroy();
}

/// <summary>The gadget of the ship in the equipment window (0x58 bytes, vtable 00AFAE64 over the pip scene's; gd_ship_equip_pip.cpp): the left button turns the ship, the right one
/// and the wheel zoom. 0066DE10 is reached by nothing in client.exe. Type: +0x58.</summary>
public sealed class EnbShipEquipGadget : EnbPipSceneGadget
{
    /// <summary>00B8D3F4: gd_ship_equip_pip.cpp.</summary>
    private const uint File = 0x00B8D3F4;

    /// <summary>+0x4C: the ship.</summary>
    public readonly IEnbShipEquipPip? Ship4C;
    /// <summary>+0x50: the mouse, 0..1 of the screen.</summary>
    public Vector2 ScreenMouse50;

    /// <summary>0066DA50(ship) (RET 4).</summary>
    public EnbShipEquipGadget(IEnbShipEquipPip? ship) : base(ship) => Ship4C = ship;

    /// <summary>vt+0x30 0066DAE0(x, y) (RET 8).</summary>
    public override bool HitTest(float x, float y)
    {
        ScreenMouse50 = new Vector2(x, y);
        return base.HitTest(x, y);
    }

    /// <summary>vt+0x2C 0066DB10(event, x, y, events) (RET 0x10; raw). No ship: reported ("!ShipPIP" 00B8D3E8, line 0x3D; the tests further on, 0x8E and 0xA1, come after this
    /// one). Another key with the wheel's event than its two is asserted ("false" 00B6F5E0, line 0x7B).</summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        if (Ship4C is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8D3E8, File, 0x3D);
            return false;
        }
        if (!IsEnabled()) return false;
        if ((events & 0x11) != 0)
        {
            base.OnEvent(ref e, x, y, events);
            Capture();
            SetMouse((events & 1) != 0 ? MouseDrag : MouseZoomOut);
            Last40 = Mouse38;
            return true;
        }
        if (LetsGo(events))
        {
            base.OnEvent(ref e, x, y, events);
            ReleaseCapture();
            SetMouse(MouseUsual);
            Drags48 = false;
            return true;
        }
        if (Holds(events))
        {
            base.OnEvent(ref e, x, y, events);
            if (!Moved(out var way)) return true;
            if ((events & 2) != 0)
            {
                Ship4C.Turn(in ScreenMouse50, !Drags48);
                if (Drags48) Last40 = Mouse38;
            }
            else if (Drags48)
            {
                Last40 = Mouse38;
                Ship4C.Zoom(-way.Y);
                SetMouse(way.Y > 0f ? MouseZoomOut : MouseZoomIn);
            }
            Drags48 = true;
            return true;
        }
        if ((events & 8) != 0 && StickyLeft is not null)
        {
            base.OnEvent(ref e, x, y, events);
            return true;
        }
        if ((events & 0x1000) == 0) return false;
        if (e.Key is not (0x101 or 0x102))
        {
            EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x7B);
            return false;
        }
        Ship4C.Zoom(e.Key == 0x101 ? 0.05f : -0.05f);
        base.OnEvent(ref e, x, y, events);
        return true;
    }
}
