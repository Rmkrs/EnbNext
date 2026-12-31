using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The star map in a window (starmap_pip.cpp, <see cref="EnbStarMapPip"/>) as its gadget uses it.</summary>
public interface IEnbStarMapPip : IEnbPipScene
{
    /// <summary>StarMapHasHoveredObject 007C1060 (thunk 0040F6FF).</summary>
    bool HasThingUnderMouse();
    /// <summary>StarMapRadarViewSelectHoveredObject 007C0FA0 (thunk 00406D7A): it is the player's target then.</summary>
    bool SelectThingUnderMouse();
    /// <summary>007C10D0 (thunk 00413A34): the map stays on the thing under the mouse; false without one.</summary>
    bool FollowThingUnderMouse();
    /// <summary>007C0EA0(on) (thunk 0041877D): it stays on the player's ship, or on nothing.</summary>
    void FollowShip(bool on);
    /// <summary>007C1200(out place, point) (thunk 00410CEE): the map's place at a point 0..1 of the picture.</summary>
    Vector2 PlaceAt(in Vector2 point);
    /// <summary>StarMapRadarViewApplyPanAndScale 007C1770(place) (thunk 00401C26): that place in the middle.</summary>
    void MoveTo(Vector2 place);
    /// <summary>StarMapRadarViewStepZoomAnimation 007C1120(way) (thunk 0040D18E).</summary>
    void Zoom(float way);
    /// <summary>Not in the original client: the click at this point of the picture is on something of the player's, and nobody else hears of it.</summary>
    bool TakesOwnClick(in Vector2 point, bool left) => false;
}

/// <summary>StarMapGadget (0x50 bytes, vtable 00B05F54 over the pip scene's; gd_starmap.cpp): a left click makes a thing the target, a right one brings it or the place into
/// the middle; the left button drags the map, the right one zooms. 007B4BD0 and 007B4C50 are reached by nothing in client.exe. Type: +0x50.</summary>
public sealed class EnbStarMapGadget : EnbPipSceneGadget
{
    /// <summary>00B9EBF0: gd_starmap.cpp.</summary>
    private const uint File = 0x00B9EBF0;

    /// <summary>+0x4C: the map.</summary>
    public IEnbStarMapPip? Map4C;

    /// <summary>007B4700(map) (RET 4): none is asserted (00B9EBE0, line 0x3C).</summary>
    public EnbStarMapGadget(IEnbStarMapPip? map) : base(map)
    {
        Map4C = map;
        if (map is null) EnbRetailReport.ReportAssertionFailure(0x00B9EBE0, File, 0x3C);
    }

    /// <summary>vt+0 007B4790 -&gt; 007B47C0.</summary>
    protected override void Destruct()
    {
        Map4C = null;
        base.Destruct();
    }

    /// <summary>vt+0x2C 007B47F0(event, x, y, events) (RET 0x10; raw). No map: reported (00B9EC24, line 0x4B; the tests further on, 0x99 and 0xC1, come after this
    /// one).</summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        if (Map4C is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9EC24, File, 0x4B);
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
            LetGo((events & 4) != 0);
            return true;
        }
        if (Holds(events))
        {
            base.OnEvent(ref e, x, y, events);
            Drag((events & 2) != 0);
            return true;
        }
        if ((events & 8) == 0 || StickyLeft is null) return false;
        base.OnEvent(ref e, x, y, events);
        return true;
    }

    // The three parts of 007B47F0 by themselves, for the window of the Modern UI too, whose button it is then.
    /// <summary>A button goes down.</summary>
    internal void Press(bool left)
    {
        if (!Map4C!.HasThingUnderMouse()) SetMouse(left ? MouseDrag : MouseZoomOut);
        Last40 = Mouse38;
    }

    /// <summary>The mouse may have moved with it: the left one drags the map, the right one zooms.</summary>
    internal void Drag(bool left)
    {
        if (!Moved(out var way)) return;
        if (left)
        {
            if (Drags48)
            {
                Last40 = Mouse38;
                MoveTo(new Vector2(way.X + 0.5f, way.Y + 0.5f));
                return;
            }
            Drags48 = true;
            SetMouse(MouseDrag);
            return;
        }
        if (Drags48)
        {
            Last40 = Mouse38;
            Map4C!.Zoom(way.Y);
            SetMouse(way.Y > 0f ? MouseZoomOut : MouseZoomIn);
        }
        Drags48 = true;
    }

    /// <summary>It goes up: the target, or what comes into the middle; nothing after a drag.</summary>
    internal void LetGo(bool left)
    {
        if (Drags48) Drags48 = false;
        else if (Map4C!.TakesOwnClick(in Mouse38, left)) { }
        else if (left) Map4C!.SelectThingUnderMouse();
        else if (!Map4C!.FollowThingUnderMouse()) MoveTo(in Mouse38);
        SetMouse(MouseUsual);
    }

    /// <summary>It is let go without doing anything.</summary>
    internal void Forget()
    {
        Drags48 = Inside49 = false;
        SetMouse(MouseUsual);
    }

    // 007B4C50, inline: the point of the picture into its middle.
    private void MoveTo(in Vector2 point)
    {
        var place = Map4C!.PlaceAt(in point);
        Map4C.FollowShip(false);
        Map4C.MoveTo(place);
    }
}
