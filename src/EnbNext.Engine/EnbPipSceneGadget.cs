using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Where a picture in a window lies on the 640 x 480 screen (+0x14..+0x28 of a pip scene, written by 007BACD0).</summary>
public struct EnbPipPlace
{
    /// <summary>+0x14 / +0x18: the left and the bottom edge.</summary>
    public float Left14, Bottom18;
    /// <summary>+0x1C / +0x20: the right and the top edge.</summary>
    public float Right1C, Top20;
    /// <summary>+0x24 / +0x28: its size.</summary>
    public float Width24, Height28;
}

/// <summary>PIPScene (pip_scene.cpp) as its gadgets use it: a scene of its own in a part of a window. It is a camera with its own viewport (007BACD0: the camera's
/// +0x90..+0x9C and its projection) that the window's view draws with everything else (0065B7A0 -&gt; 006DA6F0), on the one render host.</summary>
public interface IEnbPipScene
{
    /// <summary>+4.</summary>
    IEnbInterfaceClient? Client04 { get; }
    /// <summary>+0x14.</summary>
    ref readonly EnbPipPlace Place14 { get; }
}

/// <summary>PipSceneGadget (0x4C bytes, vtable 00AFA65C, 29 slots; gd_pip_scene.cpp): the mouse on a picture in a window. It keeps the mouse's place in it, 0..1 from the left and
/// from the top, now and when it was used last. While something is dragged the mouse comes in again on the other side of the screen. Made only as the base of the galaxy map's, the
/// star map's and the ship's gadget. 0066B080 is reached by nothing in client.exe. Managed. Type: +0x4C.</summary>
public abstract class EnbPipSceneGadget : EnbGadget
{
    /// <summary>00B8D280: gd_pip_scene.cpp.</summary>
    private const uint File = 0x00B8D280;

    /// <summary>The pictures of the mouse (00515120): the usual one, the zoom out and in, and the hand that drags.</summary>
    protected const int MouseUsual = 2, MouseZoomOut = 0x16, MouseZoomIn = 0x17, MouseDrag = 0x18;
    /// <summary>For Next's own windows with such a scene.</summary>
    internal const int UsualPicture = MouseUsual, ZoomOutPicture = MouseZoomOut, ZoomInPicture = MouseZoomIn, DragPicture = MouseDrag;

    /// <summary>+0x30: the scene, not counted. (+0x34, a counted object that nothing sets, is left out.)</summary>
    public IEnbPipScene? Scene30;
    /// <summary>+0x38: the mouse in the picture.</summary>
    public Vector2 Mouse38;
    /// <summary>+0x40: the same when it was used last.</summary>
    public Vector2 Last40;
    /// <summary>+0x48: the player drags.</summary>
    public bool Drags48;
    /// <summary>+0x49: the mouse is in the picture.</summary>
    public bool Inside49;

    /// <summary>ConstructPipSceneGadget 0066ACE0(scene) (thunk 0041654F, RET 4): the events 0x1077; none is asserted ("PIPScene" 00B8D274, line
    /// 0x32).</summary>
    protected EnbPipSceneGadget(IEnbPipScene? scene) : base(0x1077)
    {
        Scene30 = scene;
        if (scene is null) EnbRetailReport.ReportAssertionFailure(0x00B8D274, File, 0x32);
    }

    /// <summary>vt+0 0066ADA0 -&gt; 0066ADD0.</summary>
    protected override void Destruct()
    {
        Scene30 = null;
        base.Destruct();
    }

    /// <summary>vt+0x30 0066AE60(x, y) (RET 8; raw): the mouse in the picture. One that is dragged with and has come to an edge of the screen goes to the opposite one, 0.01 inside, and
    /// what it did last counts from there. No scene: reported ("!PIPScene" 00B8D2B4, line 0x40).</summary>
    public override bool HitTest(float x, float y)
    {
        if (Scene30 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8D2B4, File, 0x40);
            return false;
        }
        if (!IsEnabled()) return false;
        bool jumped = false;
        if (Drags48)
        {
            EnbInputHandlers.GetMousePosition(out float mx, out float my);
            jumped = true;
            if (!(mx > 0f)) EnbInputHandlers.SetMousePosition(0.99f, my);
            else if (mx >= 1f) EnbInputHandlers.SetMousePosition(0.01f, my);
            else if (!(my > 0f)) EnbInputHandlers.SetMousePosition(mx, 0.99f);
            else if (my >= 1f) EnbInputHandlers.SetMousePosition(mx, 0.01f);
            else jumped = false;
            if (jumped)
            {
                EnbInputHandlers.GetMousePosition(out x, out y);
                EnbOwnClassicLayout.ToWindow(Group08, ref x, ref y);
            }
        }
        ref readonly var place = ref Scene30.Place14;
        x = x * 640f - 320f;
        y = 240f - y * 480f;
        Inside49 = x >= place.Left14 && !(x > place.Right1C) && y >= place.Bottom18 && !(y > place.Top20);
        if (Inside49 || Drags48)
        {
            Mouse38 = new Vector2((x - place.Left14) / place.Width24, (place.Top20 - y) / place.Height28);
            if (jumped) Last40 = Mouse38;
        }
        return Inside49;
    }

    /// <summary>0066B170(picture) (thunk 0041251C, RET 4): the mouse's picture (00515120). Without a scene, its client or the mouse: reported (lines 0x93; "!PIPScene-&gt;Peek_Client()"
    /// 00B8D2C8, 0x94; "!mouse" 00B8D2C0, 0x97).</summary>
    protected void SetMouse(int picture)
    {
        if (Scene30 is null) EnbRetailReport.ReportFailIfTriggered(0x00B8D2B4, File, 0x93);
        else if (Scene30.Client04 is not { } client) EnbRetailReport.ReportFailIfTriggered(0x00B8D2C8, File, 0x94);
        else if (client.Mouse1274 is not { } mouse) EnbRetailReport.ReportFailIfTriggered(0x00B8D2C0, File, 0x97);
        else mouse.SetPicture00515120(picture);
    }

    /// <summary>This gadget holds the button that the events let go (4 left, 0x40 right).</summary>
    protected bool LetsGo(uint events) => (events & 4) != 0 && StickyLeft == this || (events & 0x40) != 0 && StickyRight == this;

    /// <summary>It holds the button that the events say is down (2 left, 0x20 right).</summary>
    protected bool Holds(uint events) => (events & 2) != 0 && StickyLeft == this || (events & 0x20) != 0 && StickyRight == this;

    /// <summary>How far the mouse has gone since it was used last; false when it has not (FCOMP, TEST AH, 0x40: no number counts as not).</summary>
    protected bool Moved(out Vector2 way)
    {
        way = new Vector2(Last40.X - Mouse38.X, Last40.Y - Mouse38.Y);
        return way.X < 0f || way.X > 0f || way.Y < 0f || way.Y > 0f;
    }
}
