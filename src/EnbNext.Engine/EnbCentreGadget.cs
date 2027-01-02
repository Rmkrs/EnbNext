using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The gadget over the whole screen that turns the camera (0x50 bytes, vtable 00AECDE4; ctrngadg.cpp). The cockpit makes one, 0, 0, 640,
/// 480 (0057DD20). Type: +0x50.</summary>
public class EnbCentreGadget : EnbRectGadget
{
    private const uint File = 0x00B76294;
    /// <summary>00AECE70: 85 degrees.</summary>
    private static readonly float s_steepest = BitConverter.UInt32BitsToSingle(0x3FBDE44F);

    /// <summary>+0x40: the client.</summary>
    public readonly IEnbInterfaceClient Client40;
    /// <summary>+0x44: the camera is not being turned; the next step only starts it.</summary>
    public bool Idle44 = true;
    /// <summary>+0x48 / +0x4C: where the mouse was in the last step.</summary>
    public float LastX48, LastY4C;

    // The original multiplies the way of the mouse, as a part of the window, by 0.1 and the milliseconds of the picture: the more pictures, the less the same way of the hand does. Here a point
    // of the mouse always does the same: what it does there at 60 pictures a second in a window of 1920 x 1080.
    private const double Picture = 1000.0 / 60;
    internal const float Across = (float)(.1 * Picture / 1919), Down = (float)(.1 * Picture / 1079);

    // Where the mouse stands after it was put back: the middle of a window is seldom a whole point, and nobody has moved it there.
    private float _homeX, _homeY;

    /// <summary>0050A850(x, y, width, height, client) (RET 0x14): the wheel (0x1000) and a mouse whose right button is not held (0x80).</summary>
    public EnbCentreGadget(int x, int y, int width, int height, IEnbInterfaceClient client) : base(x, y, width, height, 0x1080) => Client40 = client;

    internal override bool IsOfSpace => true;

    /// <summary>vt+0x30 0050AB30(x, y): in the rectangle, and while idle only with shift or control and without alt.</summary>
    public override bool HitTest(float x, float y)
        => base.HitTest(x, y)
            && (!Idle44 || !EnbInputHandlers.KeyboardQuery(0x12, 0) && (EnbInputHandlers.KeyboardQuery(0x10, 0) || EnbInputHandlers.KeyboardQuery(0x11, 0)));

    /// <summary>vt+0x2C 0050ABC0(event, x, y, events) (RET 0x10). Nothing without the foreground, in another state than the client's current one, or
    /// when the mouse stands where it stood (a NaN stands too). Alt switches shift and control off.
    /// <para>Not as in the original client: while it turns, the way is counted in points from where the mouse was put back to, and the time of the picture has no part in it.</para>
    /// <para>From the bridge (+0x117C 0): with control and a bridge that holds a scene its angles go with the mouse. From outside: the wheel makes
    /// the distance e^-0.5 or e^0.5 times (0.5..10) and is done, true; shift moves the distance, else control the angles. The first step only
    /// takes the button (vt+0x68 with 1 as the event) and what there is; the angle up stays within 85 degrees after it.</para>
    /// <para>After such a step the mouse goes back to the middle and out of sight, true. Without one the camera rests, the mouse comes back and
    /// the button is let go (vt+0x6C), false.</para></summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        if (!EnbInputHandlers.Host!.IsForeground() || !Client40.IsStateCurrent()) return false;
        bool alt = EnbInputHandlers.KeyboardQuery(0x12, 0);
        bool shift = !alt && EnbInputHandlers.KeyboardQuery(0x10, 0);
        bool control = !alt && EnbInputHandlers.KeyboardQuery(0x11, 0);
        bool wheel = (events & 0x1000) != 0 && Client40.IsOutside117C;
        if (Idle44 || wheel ? !(LastX48 < x || LastX48 > x) && !(LastY4C < y || LastY4C > y) : !(_homeX < x || _homeX > x) && !(_homeY < y || _homeY > y)) return false;
        LastX48 = x;
        LastY4C = y;
        if (shift || control)
        {
            var sclient = Client40.GetSClient()!;
            sclient.SetCameraTurned(sclient.FrameTime10BC, 0);
        }
        float speed = Client40.CameraTurnSpeed;
        if (!Client40.IsOutside117C)
        {
            speed *= 0.5f;
            if (Client40.Bridge128C is not { Held14: not null } bridge || !control) return Rest();
            if (Idle44)
            {
                (x, y) = (bridge.Heading74, bridge.Tilt70);
                Start();
            }
            else
            {
                var (right, down) = Way(x, y);
                x = bridge.Heading74 - right * Across * speed;
                y = Limit(bridge.Tilt70 + down * Down * speed);
            }
            bridge.SetHeading(x);
            bridge.SetTilt(y);
        }
        else if (wheel)
        {
            float by;
            if (e.Key == 0x101) by = -0.5f;
            else if (e.Key == 0x102) by = 0.5f;
            else
            {
                EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0xA2);
                return false;
            }
            var camera = Client40.Camera12A8;
            camera.Distance0C = Zoom(by, camera.Distance0C);
            camera.Moved28 = true;
            return true;
        }
        else if (shift)
        {
            if (Idle44)
            {
                y = 0f;
                Start();
            }
            else y = Way(x, y).Down * Down;
            var camera = Client40.Camera12A8;
            camera.Distance0C = Zoom(y, camera.Distance0C);
            camera.Moved28 = true;
        }
        else if (control)
        {
            var camera = Client40.Camera12A8;
            if (Idle44)
            {
                (x, y) = (camera.Heading08, camera.Tilt10);
                Start();
            }
            else
            {
                var (right, down) = Way(x, y);
                x = camera.Heading08 - right * Across * speed;
                y = Limit(camera.Tilt10 + down * Down * speed);
            }
            camera.Heading08 = x;
            camera.Tilt10 = y;
            camera.Moved28 = true;
        }
        else return Rest();
        EnbInputHandlers.SetMousePosition(0.5f, 0.5f);
        EnbInputHandlers.GetMousePosition(out _homeX, out _homeY);
        Client40.GetSClient()!.Mouse1274.Hide005153B0();
        return true;
    }

    // How many points the mouse has gone since it was put back.
    private (float Right, float Down) Way(float x, float y)
    {
        EnbInputHandlers.Host!.GetClientRect(out int left, out int top, out int right, out int bottom);
        return (MathF.Round((x - _homeX) * (right - left - 1)), MathF.Round((y - _homeY) * (bottom - top - 1)));
    }

    private bool Rest()
    {
        Client40.Camera12A8.Moved28 = false;
        Client40.GetSClient()!.Mouse1274.Restore00515400();
        Idle44 = true;
        uint before = EventFlags;
        EventFlags = 1;
        ReleaseCapture();
        EventFlags = before;
        return false;
    }

    private void Start()
    {
        Idle44 = false;
        uint before = EventFlags;
        EventFlags = 1;
        Capture();
        EventFlags = before;
    }

    private static float Limit(float angle) => !(angle >= -s_steepest) ? -s_steepest : angle > s_steepest ? s_steepest : angle;

    /// <summary>The distance times e to the power of <paramref name="by"/>, within 0.5..10: FLDL2E FMULP (24 bits), FRNDINT, F2XM1, FLD1 FADDP (24
    /// bits), FSCALE, FMULP (24 bits).</summary>
    private static float Zoom(float by, float distance)
    {
        float t = (float)(by * 1.4426950408889634);
        float n = MathF.Round(t, MidpointRounding.ToEven);
        float power = (float)Math.ScaleB((float)double.Exp2(t - n), (int)n);
        float to = power * distance;
        return !(to >= 0.5f) ? 0.5f : to > 10f ? 10f : to;
    }
}
