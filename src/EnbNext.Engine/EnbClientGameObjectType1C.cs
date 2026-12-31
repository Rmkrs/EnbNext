using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The type 0x1C client object: what turns on a bone of the object it is mounted on and points at a target (ConstructSpecialClientGameObject_Type1C 0041052D,
/// 0x1D4 bytes: 006F2820 with type 0x1C, vtable 00B0230C). Its render part is the client game object's but for its destructor.</summary>
public sealed class EnbClientGameObjectType1C : EnbClientGameObject
{
    private const float QuarterTurn = 1.5707963705062866f;     // 00AEC884
    private const uint BadCall = 0x00B6E944, CoFile = 0x00B93B80;

    /// <summary>An object of the live view or a test, without a client.</summary>
    public EnbClientGameObjectType1C() { }

    /// <summary>0070E5A0: the object, then its fields.</summary>
    public EnbClientGameObjectType1C(IEnbGameObjectClient client, uint objectId) : base(client, 0x1C, objectId) { }

    /// <summary>+0x188: the id of what it points at (0070E750); -1 from the constructor and from 0070E7D0.</summary>
    public uint AimId { get; private set; } = uint.MaxValue;
    /// <summary>+0x18C: -1 from the constructor; the mount's object id (+0x90) while mounted (0070E780), 0 after
    /// 0070E7D0.</summary>
    public uint HolderId { get; private set; } = uint.MaxValue;
    /// <summary>+0x190: what it turned its bone by the last time.</summary>
    public EnbMatrix3D Turned { get; private set; } = EnbMatrix3D.Identity;
    /// <summary>+0x1C0: -1 from the constructor; the mount element's bone index while mounted.</summary>
    public int HolderSlot { get; private set; } = -1;
    /// <summary>+0x1C4: where the target was the last time (1, 0, 0 from the constructor). No reader was found.</summary>
    public Vector3 AimedAt { get; private set; } = Vector3.UnitX;

    // +0x1D0: 1 from the constructor, 0 from the first target on; nothing else is ever written there.
    private float _value1D0 = 1f;
    private bool _reported;

    /// <summary>0070E750(id), from packet 0x19 (007363E0): it points at that object from now on; -1 or an object that is not there: it stays as it is.</summary>
    public void AimAt(uint id)
    {
        _value1D0 = 0f;
        AimId = id;
        _reported = false;
    }

    /// <summary>vt+0x20 = 0070E850 (raw): it does not move by itself, so 006F3C60 is not called. The holder's bone as it is now less the last turn is the bone at rest. In
    /// it the way to the target is worked out; the new turn has that as its first axis, the second level and the third across both, and these two are as
    /// long as the level part of the first. The last turn is taken off by its transpose, which is its inverse only when all three have the length 1, so with a
    /// target above or below, the bone comes round to it over some frames, each time by the square of that length. It turns when none of the three angles of that matrix is a quarter turn or more, so to the front half only, and stays as it was
    /// for a target behind it.
    /// <para>Not as in retail: a holder that is not there or has no render object is reported once and nothing turns, where retail reads through the null; and a target
    /// exactly in the bone or exactly above it, or a distance that is no number, changes nothing: retail turns the bone by a matrix with axes of the length 0,
    /// keeps it as the last turn, and the bone never comes round again.</para></summary>
    public override void Process()
    {
        if (AimId == uint.MaxValue || HolderId == uint.MaxValue) return;
        var client = Client!;
        if (client.FindObject(AimId) is not { } target) return;
        if (client.FindObject(HolderId)?.RenderObject is not { } holder)
        {
            if (!_reported) ReportAssertionFailure?.Invoke(BadCall, CoFile, 0);
            _reported = true;
            return;
        }
        var place = target.GetPosition();
        var rest = EnbMatrix3D.MultiplyTransform(holder.GetBoneTransform(HolderSlot), Turned.OrthonormalInverse());
        float dx = place.X - rest.M14, dy = place.Y - rest.M24, dz = place.Z - rest.M34;
        float x = (rest.M31 * dz + rest.M11 * dx) + rest.M21 * dy;
        float y = (rest.M12 * dx + rest.M32 * dz) + rest.M22 * dy;
        float z = (rest.M13 * dx + rest.M33 * dz) + rest.M23 * dy;
        float square = (x * x + z * z) + y * y;
        if (!(square > 0f) || float.IsInfinity(square)) return;
        float inverse = EnbCollisionMath.InvSqrt(square);
        x *= inverse;
        y *= inverse;
        z *= inverse;
        if (x == 0f && y == 0f) return;
        float back = -y;
        var turn = new EnbMatrix3D
        {
            M11 = x, M12 = back, M13 = -(x * z),
            M21 = y, M22 = x, M23 = z * back,
            M31 = z, M32 = 0f, M33 = x * x - back * y,
        };
        // 008C2690, 008C26A0, 008C26B0: the last one is compared before it is rounded to a float.
        if ((float)Math.Abs(Math.Atan2(turn.M32, turn.M22)) >= QuarterTurn || (float)Math.Abs(Math.Atan2(turn.M13, turn.M33)) >= QuarterTurn
            || Math.Abs(Math.Atan2(turn.M21, turn.M11)) >= QuarterTurn) return;
        holder.ControlBone(HolderSlot, turn, false);
        Turned = turn;
        if (_value1D0 == 0f) AimedAt = place;
    }

    /// <summary>vt+0x14 = 0070E780 (thunk 0041671B): +0x18C = the mount's +0x90 (its object id); +0x1C0 = 00725A90(mount, mount
    /// index); the mount's render object (+0xAC, read without a test) vt+0xBC Capture_Bone(it).</summary>
    public override void OnMounted(EnbClientGameObject mount, int mountIndex, int ownIndex)
    {
        HolderId = mount.ObjectId;
        HolderSlot = mount.GetMountIndex(mountIndex);
        (mount.RenderObject!)
            .CaptureBone(HolderSlot);
    }

    /// <summary>vt+0x18 = 0070E7D0 (thunk 00412783): +0x18C not -1 -> FindClientObjectByObjectId(+0x7C, +0x18C); found:
    /// its render object (read without a test) vt+0xC0 Release_Bone(+0x1C0). Then +0x18C = 0, +0x188 = -1, +0x1C0 = -1.
    /// +0x190 stays, so on another bone the first turn is taken off that one too, as in retail.</summary>
    public override void OnUnmounted(EnbClientGameObject mount, int mountIndex, int ownIndex)
    {
        ReleaseHolderBone();
        HolderId = 0;
        AimId = uint.MaxValue;
        HolderSlot = -1;
    }

    // 0070E7D0 / 0070E6B0 read +0x7C and the holder's render object without a test: a null one faults there in retail, so
    // the port dereferences them plainly.
    private void ReleaseHolderBone()
    {
        if (HolderId == uint.MaxValue) return;
        var client = Client!;
        if (client.FindObject(HolderId) is { } holder)
            holder.RenderObject!.ReleaseBone(HolderSlot);
    }

    /// <summary>0070E6B0 (through vt+0 0070E680): +0x18C not -1 -> FindClientObjectByObjectId(+0x18C); found: its render
    /// object (+0xAC) vt+0xC0(+0x1C0); then DestroyClientGameObject 00409408.</summary>
    public override void Destroy()
    {
        ReleaseHolderBone();
        base.Destroy();
    }
}
