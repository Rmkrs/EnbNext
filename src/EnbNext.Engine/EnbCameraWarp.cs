using System.Numerics;
using EnbNext.Rendering;
using R = EnbNext.Rendering.EnbRetailExtendedX87Register;

namespace EnbNext.Engine;

/// <summary>State 2: the ship warps (camctrl_tractor.cpp holds it too: 0x1C bytes, vtable 00B05268, 007979A0). It is told 0 when the ship has entered the warp and 1 when it leaves it. The camera sees the
/// ship go, then it is behind it; four seconds before each point of the way it stands beside the point, and before the last it waits there for the ship.</summary>
public sealed class EnbCameraWarp(EnbCameraManager manager) : EnbCameraController(manager)
{
    private const uint Charging = 2000, Going = 6000, Behind = 5000, AtPoint = 4000, Least = 3000;
    private const float SwingRadians = 0.6283185482025146f, SlowestPerMs = 0.0010000000474974513f, Soon = 2000f, LastPointAhead = 1000f;      // 00B007C4, 00AE7E14, 00B0528C, 00AE73B4

    private enum Phase
    {
        Charges, Goes, Behind, AtPoint, AtEnd
    }

    private readonly EnbCameraLook _look = new(manager.Client);     // +0xC
    private Phase _phase;               // +0x10
    private uint _end = uint.MaxValue;  // +0x14
    private uint _behindSince;          // +0x18

    /// <summary>vt+4 00797B10</summary>
    public override void Start()
    {
        _phase = Phase.Charges;
        PlaceAtStart();
        _end = unchecked(Client.FrameTime + Charging);
    }

    /// <summary>vt+8 00797B50</summary>
    public override void Update(ref Vector3 place, ref Quaternion turn, ref int mode, ref uint seen)
    {
        uint now = Client.FrameTime;
        switch (_phase)
        {
            case Phase.Charges:
                if (Ends()) break;
                if (!IsTold(0) && now <= _end) break;
                _phase = Phase.Goes;
                _end = unchecked(now + Going);
                Forget(0);
                break;
            case Phase.Goes:
                if (IsTold(0)) Forget(0);
                goto case Phase.AtPoint;
            case Phase.AtPoint:
                if (Ends() || now <= _end) break;
                _look.Stop();
                _phase = Phase.Behind;
                _end = unchecked(now + Behind);
                _behindSince = now;
                Manager.Chase.SetObject(Client.PlayerObjectId);
                Manager.Chase.Start();
                break;
            case Phase.Behind:
                if (Ends() || now <= _end) break;
                LookAhead(now);
                break;
            case Phase.AtEnd:
                if (IsTold(1))
                {
                    _end = unchecked(now + Charging);
                    Forget(1);
                }
                else if (now > _end) Manager.QueueEvent(5);
                break;
        }

        mode = _phase == Phase.Charges ? 1 : 2;
        if (_phase == Phase.Behind) Manager.Chase.Compute(ref place, ref turn);
        else _look.Compute(ref place, ref turn);
    }

    /// <summary>vt+0xC 00798130</summary>
    public override void Stop()
    {
        if (_phase == Phase.Behind) Manager.Chase.Stop();
        else _look.Stop();
    }

    private bool Ends()
    {
        if (!IsTold(1)) return false;
        Manager.QueueEvent(5);
        Forget(1);
        return true;
    }

    // 00797C52: when the ship is at its next point in less than two seconds.
    private void LookAhead(uint now)
    {
        bool last = Client.IsWarpAtLastPoint();
        if (Client.GetWarpPoint() is not { } point || Client.GetPlayerObject() is not { } ship) return;
        var d = Vector3.Subtract(point.GetPosition(), ship.GetPosition());
        float distance = MathF.Sqrt((d.Z * d.Z + d.Y * d.Y) + d.X * d.X);
        if (last) distance = distance - (point.Radius + ShipRadius);
        float speed = Speed(ship.GetVelocity());
        if (!(speed > SlowestPerMs)) speed = SlowestPerMs;
        if (last) distance = distance - LastPointAhead;
        if (!(distance / speed < Soon) || unchecked(now - _behindSince) <= Least) return;
        _phase = last ? Phase.AtEnd : Phase.AtPoint;
        _end = last ? uint.MaxValue : unchecked(now + AtPoint);
        Manager.Chase.Stop();
        if (last) PlaceAtEnd();
        else PlaceAtPoint();
    }

    // Toward the next point, and without one ahead.
    private static Vector3 Way(in ShipPlace at, EnbClientGameObject? point) => point is null ? at.Ahead : Vector3.Subtract(point.GetPosition(), at.Position);

    private readonly record struct ShipPlace(Vector3 Position, Vector3 Ahead)
    {
        public static ShipPlace Of(EnbClientGameObject ship)
        {
            var m = ship.GetTransform28(true);
            return new(new Vector3(m.M14, m.M24, m.M34), new Vector3(m.M11, m.M21, m.M31));
        }
    }

    private void Take(Vector3 place)
    {
        _look.Place = place;
        _look.ObjectId = Client.PlayerObjectId;
        _look.Start();
    }

    // 007981B0: before the ship, on the side that is nearer to the camera.
    private void PlaceAtStart()
    {
        if (Client.GetPlayerObject() is not { } ship) return;
        var at = ShipPlace.Of(ship);
        var way = Way(at, Client.GetWarpPoint());
        var (first, other) = Manager.Random.WarpDepartureAngles();
        Take(Before(at.Position, way, first, other, ShipRadius, Manager.Place));
    }

    private float Swing()
    {
        float angle = Manager.Random.Centered(SwingRadians);
        return Manager.Random.Next(0, 1) != 0 ? angle + MathF.PI : angle;
    }

    // 00798570: at three quarters of the way to the point.
    private void PlaceAtPoint()
    {
        if (Client.GetPlayerObject() is not { } ship) return;
        var at = ShipPlace.Of(ship);
        float distance = 1000f;
        if (Client.GetWarpPoint() is { } point)
        {
            var d = Vector3.Subtract(point.GetPosition(), at.Position);
            distance = MathF.Sqrt((d.Z * d.Z + d.Y * d.Y) + d.X * d.X);
        }

        Take(Beside(at.Position, at.Ahead, distance, Swing(), ShipRadius, false));
    }

    // 007987F0: where the ship is in one second.
    private void PlaceAtEnd()
    {
        if (Client.GetPlayerObject() is not { } ship) return;
        var at = ShipPlace.Of(ship);
        var way = Way(at, Client.GetWarpPoint());
        float angle = Swing();
        Take(Beside(at.Position, way, Speed(ship.GetVelocity()), angle, ShipRadius, true));
    }

    // 007988F3..00798919: the sum is stored before the root.
    private static float Speed(Vector3 v)
    {
        using var scope = new EnbRetailLineArithmetic.Scope(EnbRetailLinePrecision.Single24, true);
        float square = (float)(EnbCameraModule.Load(v.X) * EnbCameraModule.Load(v.X) + EnbCameraModule.Load(v.Y) * EnbCameraModule.Load(v.Y) + EnbCameraModule.Load(v.Z) * EnbCameraModule.Load(v.Z));
        return (float)R.Sqrt(EnbCameraModule.Load(square));
    }

    private static R Row(float up, float side, float ahead, float vertical, float lateral, float forward, float translation)
        => EnbCameraModule.Load(up) * EnbCameraModule.Load(vertical) + EnbCameraModule.Load(side) * EnbCameraModule.Load(lateral) + EnbCameraModule.Load(ahead) * EnbCameraModule.Load(forward) + EnbCameraModule.Load(translation);

    // 0079865A..0079873C at a part of the distance, 00798924..007989F8 at the end, where the ship is in a second.
    private static Vector3 Beside(Vector3 from, Vector3 way, float distanceOrSpeed, float angle, float radius, bool atEnd)
    {
        using var scope = new EnbRetailLineArithmetic.Scope(EnbRetailLinePrecision.Single24, true);
        float sine = (float)R.Sine(EnbCameraModule.Load(angle)), cosine = (float)R.Cosine(EnbCameraModule.Load(angle));
        float ahead = (float)(EnbCameraModule.Load(distanceOrSpeed) * EnbCameraModule.Load(atEnd ? 1000f : 0.75f));
        float side = (float)(EnbCameraModule.Load(cosine) * EnbCameraModule.Load(radius)), up = (float)(EnbCameraModule.Load(sine) * EnbCameraModule.Load(radius));
        side = (float)(atEnd ? EnbCameraModule.Load(side) * EnbCameraModule.Load(1.25f) : EnbCameraModule.Load(side) + EnbCameraModule.Load(side));
        up = (float)(atEnd ? EnbCameraModule.Load(up) * EnbCameraModule.Load(1.25f) : EnbCameraModule.Load(up) + EnbCameraModule.Load(up));
        var m = EnbRetailDirectionBasis.Create(way, from);
        return new Vector3((float)Row(up, side, ahead, m.M31, m.M21, m.M11, m.M41), (float)Row(up, side, ahead, m.M32, m.M22, m.M12, m.M42), (float)Row(up, side, ahead, m.M33, m.M23, m.M13, m.M43));
    }

    // 00798296..00798486: of two places the one that is nearer to the camera. The x of the first stays in its register.
    private static Vector3 Before(Vector3 from, Vector3 way, float firstAngle, float otherAngle, float radius, Vector3 camera)
    {
        using var scope = new EnbRetailLineArithmetic.Scope(EnbRetailLinePrecision.Single24, true);
        float sine = (float)R.Sine(EnbCameraModule.Load(firstAngle)), cosine = (float)R.Cosine(EnbCameraModule.Load(firstAngle));
        float side = (float)(EnbCameraModule.Load(cosine) * EnbCameraModule.Load(radius)), up = (float)(EnbCameraModule.Load(sine) * EnbCameraModule.Load(radius));
        float otherSine = (float)R.Sine(EnbCameraModule.Load(otherAngle)), otherCosine = (float)R.Cosine(EnbCameraModule.Load(otherAngle));
        R half = EnbCameraModule.Load(otherCosine) * EnbCameraModule.Load(radius);
        float otherUp = (float)(EnbCameraModule.Load(otherSine) * EnbCameraModule.Load(radius)), ahead = (float)(EnbCameraModule.Load(radius) + EnbCameraModule.Load(radius));
        side = (float)(EnbCameraModule.Load(side) * EnbCameraModule.Load(1.25f));
        up = (float)(EnbCameraModule.Load(up) * EnbCameraModule.Load(1.25f));
        float otherSide = (float)(half * EnbCameraModule.Load(1.25f));
        otherUp = (float)(EnbCameraModule.Load(otherUp) * EnbCameraModule.Load(1.25f));
        var m = EnbRetailDirectionBasis.Create(way, from);
        R x = Row(up, side, ahead, m.M31, m.M21, m.M11, m.M41);
        float y = (float)Row(up, side, ahead, m.M32, m.M22, m.M12, m.M42), z = (float)Row(up, side, ahead, m.M33, m.M23, m.M13, m.M43);
        var other = new Vector3((float)Row(otherUp, otherSide, ahead, m.M31, m.M21, m.M11, m.M41), (float)Row(otherUp, otherSide, ahead, m.M32, m.M22, m.M12, m.M42), (float)Row(otherUp, otherSide, ahead, m.M33, m.M23, m.M13, m.M43));
        float dx = (float)(x - EnbCameraModule.Load(camera.X)), dy = (float)(EnbCameraModule.Load(y) - EnbCameraModule.Load(camera.Y)), dz = (float)(EnbCameraModule.Load(z) - EnbCameraModule.Load(camera.Z));
        R ox = EnbCameraModule.Load(other.X) - EnbCameraModule.Load(camera.X), oy = EnbCameraModule.Load(other.Y) - EnbCameraModule.Load(camera.Y), oz = EnbCameraModule.Load(other.Z) - EnbCameraModule.Load(camera.Z);
        R first = EnbCameraModule.Load(dz) * EnbCameraModule.Load(dz) + EnbCameraModule.Load(dy) * EnbCameraModule.Load(dy) + EnbCameraModule.Load(dx) * EnbCameraModule.Load(dx), second = oz * oz + oy * oy + ox * ox;
        return (R.CompareRegisters(second, first) & 0x4100) == 0 ? new Vector3((float)x, y, z) : other;
    }
}
