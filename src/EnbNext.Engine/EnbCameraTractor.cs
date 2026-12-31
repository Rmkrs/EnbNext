using System.Numerics;
using EnbNext.RetailRender;
using R = EnbNext.Rendering.EnbRetailExtendedX87Register;

namespace EnbNext.Engine;

/// <summary>State 8: the tractor beam pulls something to the ship (camctrl_tractor.cpp, 0x20 bytes, vtable 00B051BC, 00797320). The camera stands behind the ship and looks at what comes; a second after that
/// has come it goes back behind the ship.</summary>
public sealed class EnbCameraTractor(EnbCameraManager manager) : EnbCameraController(manager)
{
    private const uint Longest = 15000, Rest = 1000;

    private enum Phase
    {
        Pulls = 1, Rests, Ends
    }

    private readonly EnbCameraLook _look = new(manager.Client);     // +0xC
    private uint _start;                // +0x10
    private uint _end;                  // +0x14
    private uint _target;               // +0x18
    private Phase _phase;               // +0x1C

    /// <summary>vt+4 00797490</summary>
    public override void Start()
    {
        _phase = Phase.Pulls;
        Place();
        _start = Client.FrameTime;
        _target = Client.TractorTargetId13B4;
    }

    /// <summary>vt+8 007974D0: another thing that is pulled has its own time and place.</summary>
    public override void Update(ref Vector3 place, ref Quaternion turn, ref int mode, ref uint seen)
    {
        Look();
        if (_phase == Phase.Pulls && _target != Client.TractorTargetId13B4)
        {
            Stop();
            Start();
        }

        _look.Compute(ref place, ref turn);
        if (_phase == Phase.Ends)
        {
            Manager.QueueEvent(16);
            Client.TractorTargetId13B4 = 0;
        }

        mode = 1;
    }

    /// <summary>vt+0xC 00797720</summary>
    public override void Stop() => _look.Stop();

    // 00797570
    private void Look()
    {
        if (_phase == Phase.Ends) return;
        if (_phase == Phase.Rests)
        {
            if (Client.FrameTime > _end) _phase = Phase.Ends;
            return;
        }

        if (Since(_start) > Longest)
        {
            _phase = Phase.Ends;
            return;
        }

        var target = Client.FindClientObjectByObjectId(Client.TractorTargetId13B4);
        if (Client.GetPlayerObject() is not { } ship)
        {
            _phase = Phase.Ends;
            return;
        }

        if (target is not null)
        {
            var d = Vector3.Subtract(target.GetPosition(), ship.GetPosition());
            float distance = (d.Z * d.Z + d.Y * d.Y) + d.X * d.X;
            if (!(ShipRadius * ShipRadius + target.Radius * target.Radius > distance)) return;
        }

        _phase = Phase.Rests;
        _end = unchecked(Client.FrameTime + Rest);
        _look.ObjectId = ship.ObjectId;
    }

    // 00797770
    private void Place()
    {
        if (Client.FindClientObjectByObjectId(Client.TractorTargetId13B4) is not { } target)
        {
            Manager.QueueEvent(16);
            return;
        }

        if (Client.GetPlayerObject() is not { } ship)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B91268, 0x00B9E504, 0xB0);
            return;
        }

        float angle = Manager.Random.LootAngle();       // 45 degrees (00B05198) at most
        if (Manager.Random.Next(0, 1) == 1) angle = MathF.PI - angle;
        _look.Place = Beside(ship.GetPosition(), target.GetPosition(), angle, ShipRadius);
        _look.ObjectId = Client.TractorTargetId13B4;
        _look.Start();
    }

    // 00797813..007978D4: behind the ship.
    private static Vector3 Beside(Vector3 from, Vector3 to, float angle, float radius)
    {
        using var scope = new EnbRetailLineArithmetic.Scope(EnbRetailLinePrecision.Single24, true);
        float sine = (float)R.Sine(EnbCameraModule.Load(angle)), cosine = (float)R.Cosine(EnbCameraModule.Load(angle));
        float ahead = (float)(EnbCameraModule.Load(-3f) * EnbCameraModule.Load(radius));
        float side = (float)(EnbCameraModule.Load(cosine) * EnbCameraModule.Load(3f) * EnbCameraModule.Load(radius)), up = (float)(EnbCameraModule.Load(sine) * EnbCameraModule.Load(3f) * EnbCameraModule.Load(radius));
        var m = EnbRetailCameraLookAt.BetweenPoints(from, to);
        float Row(float vertical, float lateral, float forward, float translation)
            => (float)(EnbCameraModule.Load(vertical) * EnbCameraModule.Load(up) + EnbCameraModule.Load(lateral) * EnbCameraModule.Load(side) + EnbCameraModule.Load(forward) * EnbCameraModule.Load(ahead) + EnbCameraModule.Load(translation));
        return new Vector3(Row(m.M31, m.M21, m.M11, m.M41), Row(m.M32, m.M22, m.M12, m.M42), Row(m.M33, m.M23, m.M13, m.M43));
    }
}
