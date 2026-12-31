using System.Numerics;
using EnbNext.Rendering;
using EnbNext.RetailRender;
using R = EnbNext.Rendering.EnbRetailExtendedX87Register;

namespace EnbNext.Engine;

/// <summary>State 9: the ship leaves a planet (camctrl_takeoff.cpp, 0x60 bytes, vtable 00B05100, 007961B0). For 2 seconds it rises and turns to a way on which nothing stands, for 3 more it flies along
/// that, 5000 far; then the server is asked.</summary>
public sealed unsafe class EnbCameraTakeOff(EnbCameraManager manager) : EnbCameraController(manager)
{
    private const uint File = 0x00B9E4BC, NoShipText = 0x00B91268, NoPictureText = 0x00B9E4F4;
    private const uint Rising = 2000, Duration = 5000;
    private const int Effect = 0x170, Tries = 10;
    private const float Far = 5000f, RisingPart = 0.0005000000237487257f, FlyingPart = 0.00033333332976326346f;      // 00B050B0, 00AFEB7C, 00B05124

    private readonly EnbCameraLook _look = new(manager.Client);     // +0xC
    private uint _start;                // +0x10
    private uint _effect;               // +0x14
    private Vector3 _far;               // +0x18
    private Vector3 _ground;            // +0x24
    private Vector3 _high;              // +0x30
    private Quaternion _turn;           // +0x3C
    private Quaternion _wayOut;         // +0x4C
    private bool _isSeenFromAhead;      // +0x5C

    /// <summary>vt+4 00796300</summary>
    public override void Start()
    {
        Place();
        _isSeenFromAhead = false;
        _start = Client.FrameTime;
        _effect = StartEffect(Effect, Duration, File, 0x6A, 0x70);
    }

    /// <summary>vt+0x14 007968F0: from when it flies away.</summary>
    public override bool RunsEngine => Since(_start) > Rising;

    /// <summary>vt+8 00796440</summary>
    public override void Update(ref Vector3 place, ref Quaternion turn, ref int mode, ref uint seen)
    {
        if (Client.GetPlayerObject() is not { } ship)
        {
            EnbRetailReport.ReportFailIfTriggered(NoShipText, File, 0x7C);
            return;
        }

        _look.Compute(ref place, ref turn);
        mode = 2;
        uint gone = Since(_start);
        if (gone < Rising)
        {
            float part = EnbX87.MulU32(gone, RisingPart);
            var m = EnbMatrix3D.FromQuaternion(EnbRetailDirectQuaternionInterpolation.Interpolate(_turn, _wayOut, part * part));
            Put(ship, ref m, Between(_ground, _high, part));
        }
        else if (gone < Duration)
        {
            if (!_isSeenFromAhead)
            {
                _isSeenFromAhead = true;
                var way = EnbMatrix3D.BuildTransformBetweenPoints(_high, _far, 0f);
                float angle = Manager.Random.CenteredDegrees(30f);
                if (Manager.Random.Next(0, 1) == 1) angle = MathF.PI - angle;
                float ahead = Manager.Random.TakeoffAhead(ShipRadius);
                _look.Place = Beside(EnbCameraModule.Numeric(way), angle, ShipRadius, ahead, true);
                _look.Start();
            }

            var m = EnbMatrix3D.FromQuaternion(_wayOut);
            Put(ship, ref m, Between(_high, _far, EnbX87.MulU32(gone - Rising, FlyingPart)));
        }
        else Manager.QueueEvent(18);
    }

    private static Vector3 Between(Vector3 a, Vector3 b, float part) => new((b.X - a.X) * part + a.X, (b.Y - a.Y) * part + a.Y, (b.Z - a.Z) * part + a.Z);

    // 00718FC0, when the ship still has what this gave it.
    private void Put(EnbClientGameObject ship, ref EnbMatrix3D m, Vector3 at)
    {
        (m.M14, m.M24, m.M34) = (at.X, at.Y, at.Z);
        var state = ship.PositionState;
        if (state->Vt->Kind(state) == 0xE) ((EnbHistoryPositionState*)state)->Update(Client.FrameTime, m);
    }

    /// <summary>vt+0xC 00796850</summary>
    public override void Stop()
    {
        _look.Stop();
        if (Client.GetPlayerObject() is not { } ship)
        {
            EnbRetailReport.ReportFailIfTriggered(NoShipText, File, 0xBE);
            return;
        }

        TakeBackState(ship);
        Client.FindLiveEffectById(_effect)?.MarkTreeForRemoval();
    }

    // 00796920
    private void Place()
    {
        if (Client.GetPlayerObject() is not { } ship)
        {
            EnbRetailReport.ReportFailIfTriggered(NoShipText, File, 0xD6);
            return;
        }

        if (ship.RenderObject is not { } picture)
        {
            EnbRetailReport.ReportFailIfTriggered(NoPictureText, File, 0xDA);
            return;
        }

        var random = Manager.Random;
        _ground = ship.GetPosition();
        _high = new Vector3(_ground.X, _ground.Y, random.Range(500f, 100f, _ground.Z));
        _turn = EnbParticleEmitterClass.ExtractOrientation(ship.GetTransform28(true));
        FindWayOut(ship, picture);
        _wayOut = EnbParticleEmitterClass.ExtractOrientation(EnbMatrix3D.BuildTransformBetweenPoints(_high, _far, 0f));

        float angle = random.Degrees(360f);
        var middle = new Vector3((_ground.X + _high.X) * 0.5f, (_ground.Y + _high.Y) * 0.5f, (_ground.Z + _high.Z) * 0.5f);
        var up = EnbMatrix3D.BuildTransformBetweenPoints(middle, _high, 0f);
        _look.Place = Beside(EnbCameraModule.Numeric(up), angle, ShipRadius, 0f, false);
        _look.ObjectId = Client.PlayerObjectId;
        _look.Start();
        ship.PositionState = &EnbHistoryPositionState.New(Client.FrameTime, ship.GetTransform28(true), ship.PositionState)->Base;
    }

    // 00796A2D: up to ten ways, 30 to 60 degrees up and to any side but the first 45 degrees before the ship, along which the box of the ship meets nothing in the world; without one straight up.
    private void FindWayOut(EnbClientGameObject ship, EnbRenderObjClass picture)
    {
        var random = Manager.Random;
        for (int i = 0; i < Tries; i++)
        {
            float lift = random.Degrees(30f, 30f);
            float side = random.Degrees(315f, 45f);
            var m = ship.GetTransform28(true);
            side = (float)(Math.Atan2(m.M21, m.M11) + side);
            float cosLift = (float)Math.Cos(lift), sinLift = (float)Math.Sin(lift), sinSide = (float)Math.Sin(side), cosSide = (float)Math.Cos(side);
            var way = new Vector3(cosSide * cosLift + 0f, sinSide * cosLift + 0f, 0f * cosLift + sinLift);
            _far = new Vector3(way.X * Far + _high.X, way.Y * Far + _high.Y, way.Z * Far + _high.Z);

            EnbAABoxClass box = default;
            picture.GetObjectBox(ref box);
            m = ship.GetTransform28(true);
            // The box has the size of the picture's, but its middle is that of the ship.
            var start = new EnbOBBoxClass { M11 = m.M11, M12 = m.M12, M13 = m.M13, M21 = m.M21, M22 = m.M22, M23 = m.M23, M31 = m.M31, M32 = m.M32, M33 = m.M33, Center = _high, Extent = box.Extent };
            var end = start;
            end.Center = _far;
            var result = new EnbCastResultStruct { Fraction = 1f };
            Client.MainView1354?.GetWorldScene()?.CollideSweptOBBox(in start, in end, new Vector3(way.X * 1000000f, way.Y * 1000000f, way.Z * 1000000f), ref result, picture, false);
            if (!(result.Fraction < 1f)) return;
        }

        _far = new Vector3(_high.X, _high.Y, _high.Z + Far);
    }

    // 00796FF2..00797077 from below, 007965E5..00796671 from ahead.
    private static Vector3 Beside(in Matrix4x4 m, float angle, float radius, float ahead, bool fromAhead)
    {
        using var scope = new EnbRetailLineArithmetic.Scope(EnbRetailLinePrecision.Single24, true);
        float sine = (float)R.Sine(EnbCameraModule.Load(angle)), cosine = (float)R.Cosine(EnbCameraModule.Load(angle));
        R side = fromAhead ? EnbCameraModule.Load(cosine) * EnbCameraModule.Load(1.5f) * EnbCameraModule.Load(radius) : EnbCameraModule.Load((float)(EnbCameraModule.Load(cosine) * EnbCameraModule.Load(radius) * EnbCameraModule.Load(1.5f)));
        float up = (float)(fromAhead ? EnbCameraModule.Load(sine) * EnbCameraModule.Load(1.5f) * EnbCameraModule.Load(radius) : EnbCameraModule.Load(sine) * EnbCameraModule.Load(radius) * EnbCameraModule.Load(1.5f));
        float Row(float vertical, float lateral, float forward, float translation)
        {
            R sum = EnbCameraModule.Load(vertical) * EnbCameraModule.Load(up) + EnbCameraModule.Load(lateral) * side;
            if (fromAhead) sum += EnbCameraModule.Load(forward) * EnbCameraModule.Load(ahead);
            return (float)(sum + EnbCameraModule.Load(translation));
        }

        return new Vector3(Row(m.M31, m.M21, m.M11, m.M41), Row(m.M32, m.M22, m.M12, m.M42), Row(m.M33, m.M23, m.M13, m.M43));
    }
}
