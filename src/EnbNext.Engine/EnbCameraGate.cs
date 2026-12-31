using System.Numerics;
using EnbNext.Rendering;
using EnbNext.RetailRender;
using R = EnbNext.Rendering.EnbRetailExtendedX87Register;

namespace EnbNext.Engine;

/// <summary>State 3: the ship flies into a stargate (camctrl_stargate.cpp, 0x1C bytes, vtable 00B05014, 00795900). First the camera stands beside the ship; when the ship is near the gate, or after 7 seconds,
/// it stands behind the gate, and the server is asked. The ship goes on through the gate in a straight line until the sector is left.</summary>
public sealed unsafe class EnbCameraGate(EnbCameraManager manager) : EnbCameraController(manager)
{
    private const uint File = 0x00B9E47C, NoAvatarText = 0x00B9E314;
    private const float Speed = 4f, Longest = 7000f, QuarterTurn = 0.7853981852531433f;      // 00B04FF8, 00B05038, 00B0503C

    private readonly EnbCameraLook _look = new(manager.Client);     // +0xC
    private uint _start;                // +0x10
    private int _phase;                 // +0x14
    private int _quarter;               // +0x18: on which side of the gate the ship is seen; the second place is on the same.

    /// <summary>vt+4 00795A50</summary>
    public override void Start()
    {
        Place(false);
        _phase = 0;
        _start = Client.FrameTime;
    }

    /// <summary>vt+8 00795A80. Without a ship: reported, and the camera stays.</summary>
    public override void Update(ref Vector3 place, ref Quaternion turn, ref int mode, ref uint seen)
    {
        if (Client.GetPlayerObject() is not { } ship)
        {
            EnbRetailReport.ReportFailIfTriggered(NoAvatarText, File, 0x41);
            return;
        }

        mode = 2;
        _look.Compute(ref place, ref turn);
        if (_phase != 0) return;
        if (Since(_start) > (double)Longest || IsNear(ship))
        {
            _look.Stop();
            _phase = 1;
            Place(true);
            Manager.QueueEvent(24);
        }
    }

    private bool IsNear(EnbClientGameObject ship)
    {
        if (Client.FindClientObjectByObjectId(Client.GateTargetId13BC) is not { } gate || !gate.IsStargate()) return false;
        var d = Vector3.Subtract(gate.GetPosition(), ship.GetPosition());
        float distance = MathF.Sqrt((d.Z * d.Z + d.Y * d.Y) + d.X * d.X);
        return (gate.Radius + ShipRadius) * 0.5f > distance;
    }

    /// <summary>vt+0xC 00795C60</summary>
    public override void Stop() => _look.Stop();

    // 00795C80(at the gate)
    private void Place(bool atGate)
    {
        if (Client.GetPlayerObject() is not { } ship)
        {
            EnbRetailReport.ReportFailIfTriggered(NoAvatarText, File, 0x6A);
            return;
        }

        if (Client.FindClientObjectByObjectId(Client.GateTargetId13BC) is not { } gate || !gate.IsStargate()) return;
        if (atGate)
        {
            var m = gate.GetTransform28(true);
            float angle = Manager.Random.Scale(QuarterTurn);
            angle = _quarter switch { 0 => MathF.PI - angle, 2 => -angle, 3 => angle + MathF.PI, _ => angle };
            _look.Place = Behind(EnbCameraModule.Numeric(m), angle, ShipRadius);
        }
        else
        {
            float angle = Manager.Random.Scale(QuarterTurn);
            _quarter = Manager.Random.GateQuadrant();
            angle = _quarter switch { 1 => MathF.PI - angle, 2 => angle + MathF.PI, 3 => -angle, _ => angle };
            _look.Place = Beside(ship.GetPosition(), gate.GetPosition(), angle, ShipRadius);
        }

        _look.ObjectId = Client.PlayerObjectId;
        _look.Start();
        ship.PositionState = EnbLinePositionState.New(ship.GetPosition(), gate.GetPosition(), Speed, Client.FrameTime, ship.PositionState);
    }

    // 00795D62..00795E15, 00795F87: five times as far behind the gate as the ship is large.
    private static Vector3 Behind(in Matrix4x4 m, float angle, float radius)
    {
        using var scope = new EnbRetailLineArithmetic.Scope(EnbRetailLinePrecision.Single24, true);
        float sine = (float)R.Sine(EnbCameraModule.Load(angle)), cosine = (float)R.Cosine(EnbCameraModule.Load(angle));
        R side = EnbCameraModule.Load(cosine) * EnbCameraModule.Load(radius);
        float half = (float)(EnbCameraModule.Load(sine) * EnbCameraModule.Load(radius)), ahead = (float)(EnbCameraModule.Load(radius) * EnbCameraModule.Load(5f));
        side *= EnbCameraModule.Load(3f);
        R up = EnbCameraModule.Load(half) * EnbCameraModule.Load(3f);
        float Row(float vertical, float lateral, float forward, float translation)
            => (float)(up * EnbCameraModule.Load(vertical) + side * EnbCameraModule.Load(lateral) + EnbCameraModule.Load(forward) * EnbCameraModule.Load(ahead) + EnbCameraModule.Load(translation));
        return new Vector3(Row(m.M31, m.M21, m.M11, m.M41), Row(m.M32, m.M22, m.M12, m.M42), Row(m.M33, m.M23, m.M13, m.M43));
    }

    // 00795EB2..00795F96
    private static Vector3 Beside(Vector3 from, Vector3 to, float angle, float radius)
    {
        using var scope = new EnbRetailLineArithmetic.Scope(EnbRetailLinePrecision.Single24, true);
        float sine = (float)R.Sine(EnbCameraModule.Load(angle)), cosine = (float)R.Cosine(EnbCameraModule.Load(angle));
        float up = (float)(EnbCameraModule.Load(sine) * EnbCameraModule.Load(radius)), ahead = (float)(EnbCameraModule.Load(radius) * EnbCameraModule.Load(3f));
        float side = (float)(EnbCameraModule.Load(cosine) * EnbCameraModule.Load(radius) * EnbCameraModule.Load(1.5f));
        up = (float)(EnbCameraModule.Load(up) * EnbCameraModule.Load(1.5f));
        var m = EnbRetailCameraLookAt.BetweenPoints(from, to);
        float Row(float vertical, float lateral, float forward, float translation)
            => (float)(EnbCameraModule.Load(vertical) * EnbCameraModule.Load(up) + EnbCameraModule.Load(lateral) * EnbCameraModule.Load(side) + EnbCameraModule.Load(forward) * EnbCameraModule.Load(ahead) + EnbCameraModule.Load(translation));
        return new Vector3(Row(m.M31, m.M21, m.M11, m.M41), Row(m.M32, m.M22, m.M12, m.M42), Row(m.M33, m.M23, m.M13, m.M43));
    }
}
