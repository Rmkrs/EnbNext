using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The gadget over the whole screen behind every other one of the cockpit (viewbttn.cpp 006B56A0, 0x5C bytes, vtable 00AFE0C4; made and freed by decompile): what lies under no other gadget is space. A click takes what is under the mouse
/// as the target; the right button held, and not on something, turns the ship to where the mouse is, and with the option "Cpit_ThrottleRightMouse" it flies ahead while the mouse is in the middle of the screen. With shift neither. Type:
/// +0x5C.</summary>
public sealed class EnbSpaceGadget : EnbRectGadget
{
    /// <summary>00B91D5C: viewbttn.cpp.</summary>
    private const uint File = 0x00B91D5C;
    // What the packet 0x14 says.
    private const int MoveAhead = 0, MoveStop = 4;
    private const float CellSize = 0.03125f;

    private static ReadOnlySpan<byte> Option => "Cpit_ThrottleRightMouse"u8;

    /// <summary>+0x44</summary>
    private readonly EnbMainView _view44;
    /// <summary>+0x48: the player wants the ship to fly with the right button too.</summary>
    public bool Throttles48;
    /// <summary>+0x49: the ship flies because of the mouse.</summary>
    public bool Thrusts49 { get; private set; }
    /// <summary>+0x4A: it turns because of the mouse.</summary>
    public bool Steers4A { get; private set; }
    // +0x4C (0x14 bytes, vtable 00AFE0B8): the screen in 32 by 32 cells, and the one the mouse was in last. In retail an object of its own with the size of a cell in it; it has no other class.
    private int _cellX = -1, _cellY = -1;

    /// <summary>006B56A0(x, y, width, height, view) (RET 0x14).</summary>
    public EnbSpaceGadget(int x, int y, int width, int height, EnbMainView view) : base(x, y, width, height, 0xFF)
    {
        _view44 = view;
        Throttles48 = view.Client4C?.OptionsManager?.GetBoolean(Option) ?? true;
    }

    /// <summary>vt+0 006B57D0 -&gt; 006B5800: the option is kept as it is.</summary>
    protected override void Destruct()
    {
        if (_view44.Client4C?.OptionsManager is { } options)
        {
            unsafe
            {
                var option = options.FindBoolean(Option);
                if (option != null) option->Value = Throttles48 ? (byte)1 : (byte)0;
            }
            if (EnbIniClass.WritingFiles is { } writing) options.Save(EnbGameFiles.Factory, writing);
        }
        base.Destruct();
    }

    /// <summary>vt+0x18 006B57B0: an item that is let go here is let go in space.</summary>
    public override int Slot18() => 1;

    // Not while an item is dragged: with the interface hidden nobody sees where it goes, and here it would be thrown away.
    internal override bool IsOfSpace => _view44.Client4C?.Mouse1274.Drag2C is null;

    /// <summary>vt+0x34 006B5E40: a button that is let go is told again when nothing was done with the events.</summary>
    public override bool HandleInput(ref EnbInputEvent e, float x, float y, uint events)
    {
        if (base.HandleInput(ref e, x, y, events)) return true;
        if ((events & 0x44) != 0) OnEvent(ref e, x, y, events & 0x44);
        return false;
    }

    // 006B5ED0(time, x, y) (RET 0xC; raw): the mouse is in another cell than the last time.
    private bool EntersCell(float x, float y)
    {
        if (!(x >= 0f) || x > 1f) EnbRetailReport.ReportAssertionFailure(0x00B91DDC, File, 0x185);
        if (!(y >= 0f) || y > 1f) EnbRetailReport.ReportAssertionFailure(0x00B91DC0, File, 0x186);
        int across = unchecked((int)EnbX87.Ftol(x / CellSize)), down = unchecked((int)EnbX87.Ftol(y / CellSize));
        if (across == _cellX && down == _cellY) return false;
        (_cellX, _cellY) = (across, down);
        return true;
    }

    /// <summary>vt+0x2C 006B58A0(event, x, y, events) (RET 0x10; raw). Nothing while the mouse drags something. As in retail a server that has locked both the speed and the steering leaves the mouse an arrow, and what the ship did before goes on
    /// until the button is let go.</summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        if ((EventMask10 & events) == 0) return false;
        var client = _view44.Client4C!;
        var mouse = client.Mouse1274;
        bool shift = EnbInputHandlers.KeyboardQuery(0x10, 0);
        if (mouse.Drag2C is not null) return false;
        base.OnEvent(ref e, x, y, events);
        bool click = (events & 1) != 0;
        if (click || (events & 0x10) != 0)
        {
            if (!Capture()) return false;
        }
        else if ((events & 0x44) != 0) ReleaseCapture();

        var under = (_view44.Radar80 as EnbRadarSystem)?.UnderMouse;
        bool steers = !shift && ((events & 0x20) != 0 || (events & 0x10) != 0 && under is null);
        EnbCockpitWindow.GetLocks(client, out bool speedLocked, out bool steeringLocked);
        if (steers && !(steeringLocked && speedLocked))
        {
            Steers4A = true;
            if (!steeringLocked && EntersCell(x, y))
            {
                float sideways = x - 0.5f;
                sideways += sideways;
                float upwards = (float)(y - 0.5f) * -2f;
                client.SendTurn(sideways);
                client.SendTilt(upwards);
                client.Steer(sideways, upwards);
            }
            if (!speedLocked) Thrust(client, x, y);
            int part = Math.Clamp(unchecked((int)EnbX87.Ftol(x * 7f)), 0, 6);
            mouse.SetPicture00515120(part + (Thrusts49 ? 0xF : EnbMousePictures.FirstTurn));
        }
        else mouse.SetPicture00515120(2);

        if (!steers && Steers4A)
        {
            (_cellX, _cellY) = (-1, -1);
            client.SendTurn(0f);
            client.SendTilt(0f);
            client.StopSteering();
            Steers4A = false;
            if (Thrusts49)
            {
                if (Throttles48 && !ShipFlies && !speedLocked) StopThrust(client);
                Thrusts49 = false;
            }
        }

        if (under is null) return true;
        mouse.SetPicture00515120(2);
        if (!click) return true;
        if (under.ObjectId == client.PlayerId112C) client.RestoreCamera00744D80();
        else if (client.Targeting12A4 is { } targeting)
        {
            targeting.Select(under);
            EnbBridgeInterfaceMesh.PlaySound("TextClick01.wav"u8);
        }
        else EnbRetailReport.ReportFailIfTriggered(0x00B7F900, File, 0xED);
        return true;
    }

    // The player flies with the buttons or the keys (+0x144 of the cockpit, +0x1D0 of the view).
    private bool ShipFlies => _view44.Interface1D0 is EnbCockpitWindow { Way144: not EnbCockpitWindow.Still };

    private static void StopThrust(IEnbInterfaceClient client)
    {
        client.SendMove(MoveStop);
        client.SetThrust(0);
    }

    private void Thrust(IEnbInterfaceClient client, float x, float y)
    {
        if (!Throttles48 || ShipFlies)
        {
            Thrusts49 = false;
            return;
        }
        // 0.75 and 0.8 are doubles (00AFE168, 00AFE158).
        bool middle = x > 0.25f && (double)x < 0.75 && y > 0.2f && (double)y < 0.8;
        if (middle == Thrusts49) return;
        if (middle)
        {
            client.SendMove(MoveAhead);
            client.SetThrust(1);
        }
        else StopThrust(client);
        Thrusts49 = middle;
    }
}
