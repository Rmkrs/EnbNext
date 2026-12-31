using System.Numerics;
using EnbNext.Rendering;
using EnbNext.RetailRender;
using R = EnbNext.Rendering.EnbRetailExtendedX87Register;

namespace EnbNext.Engine;

/// <summary>What gives the camera its place and its turn (cammod_chase.cpp, base vtable 00B054F8: +4 start, +8 the place, +0xC stop). The controllers and the manager hold one or two each, made once with
/// the camera. Start and stop of the base (0079BA50, 0079BAD0) send a signal of the map 00BE86A0; only the sclient connects to it, for the camera behind the ship (00741739), so only that one has a key and sends it.</summary>
public abstract class EnbCameraModule(EnbSClient client)
{
    /// <summary>00BE86A0 (0079B9E0): a module starts or stops.</summary>
    public static readonly EnbSignalMap Signals = new();

    /// <summary>+4</summary>
    protected readonly EnbSClient Client = client;

    /// <summary>vt+4</summary>
    public virtual void Start() { }

    /// <summary>vt+8: where the camera is and how it is turned (its axes are right, up, back). What it cannot tell stays as it is.</summary>
    public abstract void Compute(ref Vector3 place, ref Quaternion turn);

    /// <summary>vt+0xC</summary>
    public virtual void Stop() { }

    /// <summary>A stored number in a register of the x87.</summary>
    internal static R Load(float value) => R.FromFloatBits(BitConverter.SingleToUInt32Bits(value));

    /// <summary>1 / sqrt as the table of retail gives it; nothing for 0.</summary>
    internal static void Normalize(ref float x, ref float y, ref float z, float square)
    {
        if (square == 0f) return;
        float part = EnbRetailFloat.ReciprocalSquareRoot(square);
        x *= part;
        y *= part;
        z *= part;
    }

    /// <summary>The matrix of the game in the form of the camera's arithmetic.</summary>
    internal static Matrix4x4 Numeric(in EnbMatrix3D m) => new(m.M11, m.M21, m.M31, 0f, m.M12, m.M22, m.M32, 0f, m.M13, m.M23, m.M33, 0f, m.M14, m.M24, m.M34, 1f);

    /// <summary>00BFAE3C - 00BFAE40: the milliseconds of the picture.</summary>
    internal static uint Elapsed
    {
        get
        {
            var dx8 = EnbW3DAssetManager.Instance?.Dx8;
            return (dx8?.TextureClock ?? 0) - (dx8?.PreviousTextureClock ?? 0);
        }
    }
}

/// <summary>What a module says of itself: it starts (0079BA50) or it stops (0079BAD0).</summary>
public struct EnbCameraModuleEvent
{
    public bool IsOn;
}

/// <summary>It stands at a place and looks at the middle of an object, upright (0x1C bytes, vtable 00B05630, 0079C8E0). The branch in which it leans with the object (+0x14 is 0) is left out: 0079C8E0
/// and every user write 1.</summary>
public sealed class EnbCameraLook(EnbSClient client) : EnbCameraModule(client)
{
    /// <summary>+8</summary>
    public Vector3 Place;
    /// <summary>+0x18</summary>
    public uint ObjectId;

    /// <summary>vt+8 0079C970, with the middle 006FEC40. Without the object nothing changes.</summary>
    public override void Compute(ref Vector3 place, ref Quaternion turn)
    {
        if (Client.FindClientObjectByObjectId(ObjectId) is not { } target) return;
        var middle = EnbRetailCameraTargetCenter.Evaluate(Numeric(target.GetTransform28(false)), target.BoundingSphere.Center);
        (place, turn) = (Place, Toward(Place, middle));
    }

    // 0079C970: right is the way across the z of the world, up is right across the way.
    private static Quaternion Toward(Vector3 from, Vector3 to)
    {
        float fx = to.X - from.X, fy = to.Y - from.Y, fz = to.Z - from.Z;
        Normalize(ref fx, ref fy, ref fz, (fx * fx + fz * fz) + fy * fy);
        float rx = fy * 1f - 0f * fz, ry = fz * 0f - fx * 1f, rz = 0f * fx - fy * 0f;
        Normalize(ref rx, ref ry, ref rz, (rx * rx + rz * rz) + ry * ry);
        float ux = ry * fz - rz * fy, uy = rz * fx - fz * rx, uz = fy * rx - ry * fx;
        Normalize(ref ux, ref uy, ref uz, (ux * ux + uz * uz) + uy * uy);
        return EnbRetailQuaternionConversions.ExtractOrientation(new Matrix4x4(rx, ry, rz, 0f, ux, uy, uz, 0f, -fx, -fy, -fz, 0f, from.X, from.Y, from.Z, 1f));
    }
}

/// <summary>It stands at a place and turns slowly about one of its own axes (0x44 bytes, vtable 00B05594, 0079C4A0).</summary>
public sealed class EnbCameraSpin(EnbSClient client) : EnbCameraModule(client)
{
    private uint _start;        // +0x40

    /// <summary>+8</summary>
    public Matrix4x4 Transform = Matrix4x4.Identity;
    /// <summary>+0x38: radians in a millisecond.</summary>
    public float Rate;
    /// <summary>+0x3C: 0 up, 1 right, 2 back.</summary>
    public int Axis;

    /// <summary>vt+4 0079C560</summary>
    public override void Start() => _start = Client.FrameTime;

    /// <summary>vt+8 0079C590</summary>
    public override void Compute(ref Vector3 place, ref Quaternion turn)
    {
        place = Transform.Translation;
        turn = EnbRetailViewCamera.Rotate(Transform, unchecked(Client.FrameTime - _start), Rate, Axis);
    }
}

/// <summary>It stands behind an object (0x38 bytes, vtable 00B054E4, 0079BB80). The manager's own, for the ship.</summary>
public sealed class EnbCameraChase(EnbSClient client) : EnbCameraModule(client)
{
    private const uint ObjectText = 0x00B9E650, File = 0x00B9E658;
    private const float Unit = 75f;     // 00B053D0

    private EnbAccelerator _roll = NewRoll();       // +0x24

    /// <summary>Its place on the retail heap: the key of its signal.</summary>
    public nuint Key { get; private set; } = EnbSignalMap.NewKey(0x38);

    // 0079BA50, 0079BAD0
    private void Say(bool on)
    {
        var e = new EnbCameraModuleEvent { IsOn = on };
        Signals.Emit(Key, this, ref e);
    }

    /// <summary>0079BC90</summary>
    public void Destroy()
    {
        EnbSignalMap.FreeKey(Key);
        Key = 0;
    }

    /// <summary>+8 (0079BE00)</summary>
    public float Heading;
    /// <summary>+0xC (0079BE30), in 75 units (00B053D0).</summary>
    public float Distance = 1f;
    /// <summary>+0x10 (0079BE60)</summary>
    public float Tilt;
    /// <summary>+0x14 (0079BE90): it leans with the object; else it stands upright.</summary>
    public bool Follows = true;
    /// <summary>+0x18 (0079BEC0)</summary>
    public float ElevationOffset;
    /// <summary>+0x1C: its object is not seen.</summary>
    public bool Hides { get; private set; }
    /// <summary>+0x20</summary>
    public uint ObjectId { get; private set; } = uint.MaxValue;
    /// <summary>+0x34</summary>
    public bool IsOn { get; private set; }

    // 00498C10, 00498F00(0, 0, 0.001).
    private static EnbAccelerator NewRoll()
    {
        EnbAccelerator roll = default;
        roll.Construct(0f, 0f, 0.001f);
        return roll;
    }

    /// <summary>vt+4 0079BCE0</summary>
    public override void Start()
    {
        IsOn = true;
        if (Client.FindClientObjectByObjectId(ObjectId) is not { } target)
        {
            EnbRetailReport.ReportFailIfTriggered(ObjectText, File, 0x1E);
            return;
        }

        if (Hides) target.SetHidden(true);
        Say(true);
    }

    /// <summary>vt+0xC 0079BDC0</summary>
    public override void Stop()
    {
        IsOn = false;
        if (Hides) Client.FindClientObjectByObjectId(ObjectId)?.SetHidden(false);
        Say(false);
    }

    /// <summary>0079BEF0</summary>
    public void SetHides(bool hides)
    {
        if (Hides == hides) return;
        Hides = hides;
        if (IsOn) Client.FindClientObjectByObjectId(ObjectId)?.SetHidden(hides);
    }

    /// <summary>0079BF40: another object; the one before is seen again.</summary>
    public void SetObject(uint id)
    {
        if (ObjectId == id) return;
        if (Hides && IsOn) Client.FindClientObjectByObjectId(ObjectId)?.SetHidden(false);
        ObjectId = id;
        if (Hides && IsOn) Client.FindClientObjectByObjectId(id)?.SetHidden(true);
    }

    /// <summary>vt+8 0079BD50 with 0079BFC0. The lean of the object comes after it by a thousandth in a millisecond. Without the object: reported, and nothing changes.</summary>
    public override void Compute(ref Vector3 place, ref Quaternion turn)
    {
        if (Client.FindClientObjectByObjectId(ObjectId) is not { } target)
        {
            EnbRetailReport.ReportFailIfTriggered(ObjectText, File, 0x2B);
            return;
        }

        var m = target.GetTransform28(false);
        _roll.SetTarget(target.DesiredBankRate() * 0.25f);      // 00AE7A38
        if (_roll.Active) _roll.Update((float)Elapsed);
        Pose(in m, _roll.Current, ref place, ref turn);
    }

    // 0079BFC0 with 008D2710: the matrix of the object leans; upright it keeps of it only the way it looks on the plane; then the axes of a camera, the heading, the tilt, back by the distance, and up.
    private void Pose(in EnbMatrix3D at, float lean, ref Vector3 place, ref Quaternion turn)
    {
        using var scope = new EnbRetailLineArithmetic.Scope(EnbRetailLinePrecision.Single24, true);
        Span<float> m = [at.M11, at.M12, at.M13, at.M14, at.M21, at.M22, at.M23, at.M24, at.M31, at.M32, at.M33, at.M34];
        Rotate(m, 1, 2, (float)R.Sine((R)lean), R.Cosine((R)lean), true);
        if (!Follows)
        {
            float xx = (float)((R)m[0] * m[0]);
            R sum = (R)m[4] * m[4] + xx;
            if ((float)sum != 0f)
            {
                R part = Load(EnbRetailFloat.ReciprocalSquareRoot((float)sum));
                m[0] = (float)(part * m[0]);
                m[4] = (float)(part * m[4]);
            }

            (m[1], m[2], m[5], m[6], m[8], m[9], m[10]) = (-m[4], 0f, m[0], 0f, 0f, 0f, 1f);
        }

        R quarter = R.FromDoubleBits(0xBFF921FB60000000, 0x7F);
        Rotate(m, 0, 2, R.Sine(quarter), R.Cosine(quarter), false);
        Rotate(m, 0, 1, R.Sine((R)(-1.5707964f)), R.Cosine((R)(-1.5707964f)), true);
        Rotate(m, 0, 2, R.Sine((R)Heading), R.Cosine((R)Heading), false);
        Rotate(m, 1, 2, R.Sine((R)(-Tilt)), R.Cosine((R)(-Tilt)), true);
        R length = (R)Unit * Distance;
        for (int row = 0; row < 12; row += 4) m[row + 3] = (float)((R)m[row + 2] * length + m[row + 3]);
        Rotate(m, 1, 2, R.Sine((R)ElevationOffset), R.Cosine((R)ElevationOffset), true);
        var q = EnbRetailQuaternionConversions.ExtractOrientation(new Matrix4x4(m[0], m[4], m[8], 0f, m[1], m[5], m[9], 0f, m[2], m[6], m[10], 0f, m[3], m[7], m[11], 1f), EnbRetailLinePrecision.Single24);
        float square = (float)((R)q.X * q.X + (R)q.Y * q.Y + (R)q.Z * q.Z + (R)q.W * q.W);
        if (square != 0f)
        {
            R part = Load(EnbRetailFloat.ReciprocalSquareRoot(square));
            q = new Quaternion((float)(part * q.X), (float)(part * q.Y), (float)(part * q.Z), (float)(part * q.W));
        }

        (place, turn) = (new Vector3(m[3], m[7], m[11]), q);
    }

    // Two columns, turned into each other.
    private static void Rotate(Span<float> m, int a, int b, R sine, R cosine, bool positive)
    {
        for (int row = 0; row < 12; row += 4)
        {
            float x = m[row + a], y = m[row + b];
            m[row + a] = (float)(positive ? (R)x * cosine + (R)y * sine : (R)x * cosine - (R)y * sine);
            m[row + b] = (float)(positive ? (R)y * cosine - (R)x * sine : (R)y * cosine + (R)x * sine);
        }
    }
}
