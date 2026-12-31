using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The galaxy map in a window (galaxy_map_pip.cpp, <see cref="EnbGalaxyMapPip"/>) as its gadget uses it.</summary>
public interface IEnbGalaxyMapPip : IEnbPipScene
{
    /// <summary>0053FE10 (thunk 00414D03): the mouse is on a thing of the map.</summary>
    bool HasThingUnderMouse();
    /// <summary>0053FDA0(back) (thunk 00408CB0): the camera goes to the thing under the mouse, or back from it.</summary>
    void GoToThing(bool back);
    /// <summary>0053FD10(way) (thunk 00417D05): the camera moved across the map.</summary>
    void Pan(in Vector2 way);
    /// <summary>0053FD60(way) (thunk 0041555A): the camera turned.</summary>
    void Turn(in Vector2 way);
    /// <summary>0053FCA0(way) (thunk 00403ABC): nearer or further.</summary>
    void Zoom(float way);
}

/// <summary>GalaxyMapGadget (0x50 bytes, vtable 00AFA120 over the pip scene's; gd_galaxy_map.cpp): a click goes to a thing, the left button drags the map, with control it turns it, the
/// right one zooms. 006692E0 and 006693A0 are reached by nothing in client.exe. Type: +0x50.</summary>
public sealed class EnbGalaxyMapGadget : EnbPipSceneGadget
{
    /// <summary>00B8CFA0: gd_galaxy_map.cpp.</summary>
    private const uint File = 0x00B8CFA0;

    /// <summary>+0x4C: the map.</summary>
    public IEnbGalaxyMapPip? Map4C;

    /// <summary>00668E30(map) (RET 4): none is asserted ("GalaxyMap" 00B8CF94, line 0x3D).</summary>
    public EnbGalaxyMapGadget(IEnbGalaxyMapPip? map) : base(map)
    {
        Map4C = map;
        if (map is null) EnbRetailReport.ReportAssertionFailure(0x00B8CF94, File, 0x3D);
    }

    /// <summary>vt+0 00668EC0 -&gt; 00668EF0.</summary>
    protected override void Destruct()
    {
        Map4C = null;
        base.Destruct();
    }

    /// <summary>vt+0x2C 00668F20(event, x, y, events) (RET 0x10; raw). (Its vt+0x30, 006692B0, is the pip scene's.) No map: reported ("!GalaxyMap" 00B8CFD8, line 0x4C; the tests
    /// further on, 0x9E, 0xB2 and 0xC6, come after this one).</summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        if (Map4C is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8CFD8, File, 0x4C);
            return false;
        }
        if (!IsEnabled()) return false;
        if ((events & 0x11) != 0)
        {
            base.OnEvent(ref e, x, y, events);
            Capture();
            Press((events & 1) != 0);
            return true;
        }
        if (LetsGo(events))
        {
            base.OnEvent(ref e, x, y, events);
            ReleaseCapture();
            LetGo((events & 0x40) == 0);
            return true;
        }
        if (Holds(events))
        {
            base.OnEvent(ref e, x, y, events);
            Drag((events & 2) != 0, EnbInputHandlers.KeyboardQuery(0x11, 0));
            return true;
        }
        if ((events & 8) == 0 || StickyLeft is null) return false;
        base.OnEvent(ref e, x, y, events);
        return true;
    }

    // The three parts of 00668F20 by themselves, for the window of the Modern UI too, whose button it is then.
    /// <summary>A button goes down.</summary>
    internal void Press(bool left)
    {
        if (!Map4C!.HasThingUnderMouse()) SetMouse(left ? MouseDrag : MouseZoomOut);
        Last40 = Mouse38;
    }

    /// <summary>The mouse may have moved with it: the left one drags the map, with control either one turns it, the right one zooms.</summary>
    internal void Drag(bool left, bool turns)
    {
        if (!Moved(out var way)) return;
        if (!turns && !left)
        {
            if (Drags48)
            {
                Last40 = Mouse38;
                Map4C!.Zoom(way.Y);
                SetMouse(way.Y > 0f ? MouseZoomOut : MouseZoomIn);
            }
            Drags48 = true;
            return;
        }
        if (!Drags48)
        {
            Drags48 = true;
            SetMouse(MouseDrag);
            return;
        }
        Last40 = Mouse38;
        if (turns) Map4C!.Turn(in way);
        else Map4C!.Pan(in way);
    }

    /// <summary>It goes up: the camera goes to what is there, or back from it; nothing after a drag.</summary>
    internal void LetGo(bool left)
    {
        if (!Drags48) Map4C!.GoToThing(!left);
        Drags48 = false;
        SetMouse(MouseUsual);
    }

    /// <summary>Not in the original client: how far the mouse went since the last time, in parts of the picture, for a map that is not the galaxy's scene. The first movement only begins the drag, as above.</summary>
    internal bool Takes(bool left, out Vector2 way)
    {
        if (!Moved(out way)) return false;
        if (!Drags48)
        {
            Drags48 = true;
            if (left) SetMouse(MouseDrag);
            return false;
        }
        Last40 = Mouse38;
        return true;
    }

    /// <summary>It is let go without doing anything.</summary>
    internal void Forget()
    {
        Drags48 = Inside49 = false;
        SetMouse(MouseUsual);
    }
}
