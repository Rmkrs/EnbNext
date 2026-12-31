using System.Numerics;
using EnbNext.Rendering;
using EnbNext.RetailRender;
using R = EnbNext.Rendering.EnbRetailExtendedX87Register;

namespace EnbNext.Engine;

/// <summary>State 6: the ship flies into a dock or out of it (camctrl_dock.cpp, 0x1C bytes, vtable 00B04B1C, 00792320). It is told 0 for in and 1 for out. Dock.ini says for each model where its dock is;
/// the ship goes there in a straight line, and the camera stands before or behind that and looks at it. <para>A model without a bone in dock.ini has its dock at once, as in retail.</para></summary>
public sealed unsafe class EnbCameraDock(EnbCameraManager manager) : EnbCameraController(manager)
{
    private const uint File = 0x00B9E248, NoTargetText = 0x00B98A00, NoShipText = 0x00B91268, WrongText = 0x00B6E944;
    private const int NameLength = 100;
    private const float Speed = 0.4f, Lead = 1000f, FullAngle = 90f, Away = 1.5f, Radians = 0.01745329238474369f;      // 00B04AF0, 00B04AF4, 00B04AF8, 00B04AFC, 00AFDF14
    private const int GlowHidden = 3;

    // 00BE8670: loaded once.
    private static EnbIniClass? s_ini;

    private readonly EnbCameraLook _look = new(manager.Client);     // +0xC
    private uint _start;                // +0x10
    private bool _hasDock;              // +0x14
    private float _duration;            // +0x18

    /// <summary>Another dock.ini, for tests: it is read again.</summary>
    internal static void ForgetFile()
    {
        s_ini?.Dispose();
        s_ini = null;
    }

    /// <summary>vt+4 00792560</summary>
    public override void Start()
    {
        Place();
        _start = Client.FrameTime;
    }

    /// <summary>vt+0x14 00792490</summary>
    public override bool RunsEngine => true;

    /// <summary>vt+8 00792590: until the duration of dock.ini is over.</summary>
    public override void Update(ref Vector3 place, ref Quaternion turn, ref int mode, ref uint seen)
    {
        var ship = Client.GetPlayerObject();
        mode = 2;
        if (_hasDock)
        {
            _look.Compute(ref place, ref turn);
            if (!(Since(_start) > (double)_duration)) return;
        }

        End(ship);
    }

    private void End(EnbClientGameObject? ship)
    {
        if (IsTold(0))
        {
            Manager.QueueEvent(11);
            if (ship is not null) ship.GlowHiddenFrames = GlowHidden;
        }
        else if (IsTold(1)) Manager.QueueEvent(19);
    }

    /// <summary>vt+0xC 007926B0</summary>
    public override void Stop()
    {
        _look.Stop();
        if (Client.GetPlayerObject() is not { } ship)
        {
            EnbRetailReport.ReportFailIfTriggered(NoShipText, File, 0x6D);
            return;
        }

        TakeBackState(ship);
        Forget(0);
        Forget(1);
    }

    // 00792750
    private void Place()
    {
        var target = Client.FindClientObjectByObjectId(Client.DockTargetId13AC);
        if (target is null) EnbRetailReport.ReportFailIfTriggered(NoTargetText, File, 0x82);
        var ship = Client.GetPlayerObject();
        if (ship is null) EnbRetailReport.ReportFailIfTriggered(NoShipText, File, 0x88);
        if (ship is null || target is null)
        {
            End(ship);
            return;
        }

        if (IsTold(0))
        {
            ship.SetUnfolded(false, false);
            ship.GlowHiddenFrames = GlowHidden;
        }
        else if (IsTold(1)) ship.SetUnfolded(true, true);

        var to = target.GetPosition();
        var from = ship.GetPosition();
        float speed = Speed, lead = ShipRadius * 3f, full = FullAngle, away = Away;      // Without a picture of the target the angle is as good as any: retail takes the 90 for radians.
        _hasDock = false;
        if (target.RenderObject is { } picture)
        {
            var ini = s_ini ??= Load();
            Span<byte> room = stackalloc byte[NameLength], bone = stackalloc byte[NameLength], part = stackalloc byte[NameLength];
            var name = Name(picture.GetName(), room);
            var out0 = new Vector3(ini.GetFloat(name, "SX"u8, 0f), ini.GetFloat(name, "SY"u8, 0f), ini.GetFloat(name, "SZ"u8, 0f));
            var end = new Vector3(ini.GetFloat(name, "EX"u8, 0f), ini.GetFloat(name, "EY"u8, 0f), ini.GetFloat(name, "EZ"u8, 0f));
            full = ini.GetFloat(name, "Angle"u8, FullAngle) * Radians;
            away = ini.GetFloat(name, "Radius"u8, Away);
            if (ini.GetString(name, "Bone"u8, default, bone) != 0)
            {
                Span<char> boneText = stackalloc char[NameLength], partText = stackalloc char[NameLength];
                var boneName = Text(bone, boneText);
                var m = picture.GetBoneTransform(boneName);
                if (ini.GetString(name, "SubObject"u8, default, part) != 0 && picture.GetSubObjectByName(Text(part, partText)) is { } sub)
                {
                    m = sub.GetBoneTransform(boneName);
                    sub.ReleaseRef();
                }

                _hasDock = true;
                out0 = Turn(m, out0);
                var at = Turn(m, end);
                to = new Vector3(m.M14 + at.X, m.M24 + at.Y, m.M34 + at.Z);
            }

            from = new Vector3(to.X + out0.X, to.Y + out0.Y, to.Z + out0.Z);
            speed = ini.GetFloat(name, "Speed"u8, Speed);
            _duration = ini.GetFloat(name, "Duration"u8, 4f) * 1000f;
            if (IsTold(0)) lead = ini.GetFloat(name, "EnterLead"u8, Lead);
            else if (IsTold(1))
            {
                (from, to) = (to, from);
                lead = ini.GetFloat(name, "ExitLead"u8, Lead);
            }
            else EnbRetailReport.ReportAssertionFailure(WrongText, File, 0x102);
        }

        float angle = Manager.Random.Scale(full);
        if (Manager.Random.Next(0, 1) == 1) angle = MathF.PI - angle;
        _look.Place = Beside(from, to, lead, angle, away, ShipRadius);
        _look.ObjectId = Client.PlayerObjectId;
        _look.Start();
        ship.PositionState = EnbLinePositionState.New(from, to, speed, Client.FrameTime, ship.PositionState);
    }

    private static Vector3 Turn(in EnbMatrix3D m, Vector3 v)
        => new((m.M13 * v.Z + m.M12 * v.Y) + m.M11 * v.X, (m.M23 * v.Z + m.M22 * v.Y) + m.M21 * v.X, (m.M33 * v.Z + m.M32 * v.Y) + m.M31 * v.X);

    private static EnbIniClass Load()
    {
        var ini = new EnbIniClass();
        ini.LoadFile(EnbClientGameObject.Files!, "dock.ini");
        return ini;
    }

    // The section: the name of the picture in capitals.
    private static ReadOnlySpan<byte> Name(string? name, Span<byte> room)
    {
        int length = Math.Min(name?.Length ?? 0, room.Length);
        for (int i = 0; i < length; i++)
        {
            byte c = (byte)name![i];
            room[i] = c is >= (byte)'a' and <= (byte)'z' ? (byte)(c - 0x20) : c;
        }

        return room[..length];
    }

    private static ReadOnlySpan<char> Text(ReadOnlySpan<byte> buffer, Span<char> room)
    {
        int end = buffer.IndexOf((byte)0);
        return room[..System.Text.Encoding.Latin1.GetChars(end < 0 ? buffer : buffer[..end], room)];
    }

    // 00792D64..00792E1F
    private static Vector3 Beside(Vector3 from, Vector3 to, float ahead, float angle, float away, float radius)
    {
        using var scope = new EnbRetailLineArithmetic.Scope(EnbRetailLinePrecision.Single24, true);
        float sine = (float)R.Sine(EnbCameraModule.Load(angle)), cosine = (float)R.Cosine(EnbCameraModule.Load(angle));
        float side = (float)(EnbCameraModule.Load(cosine) * EnbCameraModule.Load(away) * EnbCameraModule.Load(radius)), up = (float)(EnbCameraModule.Load(sine) * EnbCameraModule.Load(away) * EnbCameraModule.Load(radius));
        var m = EnbRetailCameraLookAt.BetweenPoints(from, to);
        float Row(float vertical, float lateral, float forward, float translation)
            => (float)(EnbCameraModule.Load(forward) * EnbCameraModule.Load(ahead) + EnbCameraModule.Load(up) * EnbCameraModule.Load(vertical) + EnbCameraModule.Load(side) * EnbCameraModule.Load(lateral) + EnbCameraModule.Load(translation));
        return new Vector3(Row(m.M31, m.M21, m.M11, m.M41), Row(m.M32, m.M22, m.M12, m.M42), Row(m.M33, m.M23, m.M13, m.M43));
    }
}
