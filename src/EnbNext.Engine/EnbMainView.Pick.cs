using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A node of the client's game-object list (client +0x24) as 00512BB0 walks it: +4 the next node, +0x10 the
/// object; the last node (its next null) is the tail and holds no object.</summary>
public interface IEnbClientObjectListNode
{
    /// <summary>+4</summary>
    IEnbClientObjectListNode? Next { get; }
    /// <summary>+0x10</summary>
    IEnbMainViewGameObject? Object { get; }
}

/// <summary>The client (MainView +0x4C) as the world pick 00512BB0 reads it.</summary>
public interface IEnbMainViewPickClient : IEnbMainViewClient
{
    /// <summary>vt+0x28 (the client's 00B02D7C and the sclient's 00B03240): ClientGetPlayerObject 00726940, the player's own object
    /// (null: none).</summary>
    IEnbMainViewGameObject? GetPlayerObject();
    /// <summary>+0x24: the head of the game-object list.</summary>
    IEnbClientObjectListNode? ObjectList { get; }
    /// <summary>+0x112C: the object id a type-0 object is skipped by.</summary>
    uint Id112C { get; }
}

public sealed partial class EnbMainView
{
    /// <summary>One slot of the static pick table BE71E0 (0x20 bytes): +0 the unit direction from the camera, +0xC the
    /// squared distance, +0x10 the cosine to the screen ray, +0x14 the angular size (-1.0f for a plain object), +0x18
    /// the object, +0x1C set for a sized object (types 2 / 3 / 10).</summary>
    public struct PickInfo
    {
        public Vector3 Direction;
        public float Distance2;
        public float Cos;
        public float Size;
        public IEnbMainViewGameObject? Object;
        public bool Occluder;
    }

    /// <summary>BE71E0: the 64 pick slots.</summary>
    public static readonly PickInfo[] PickInfos = new PickInfo[64];

    /// <summary>BE79E0: the slots in use.</summary>
    public static int PickInfoCount;

    /// <summary>+0x88: the 0x24-byte intersection 00512BB0 runs 00966500 on (inline in MainView: a value field).</summary>
    public EnbIntersectionClass Intersection88;

    private static readonly double Cone30 = BitConverter.Int64BitsToDouble(0x3FEFFFE6F53C543EL); // 00AED030
    private static readonly double Cone40 = BitConverter.Int64BitsToDouble(0x3FE6A09E667F3A21L); // 00AED040
    private static readonly double Cone50 = BitConverter.Int64BitsToDouble(0x3F740449E3801EF4L); // 00AED050
    private static readonly double Cone60 = BitConverter.Int64BitsToDouble(0x3FEFE0D3B4181408L); // 00AED060

    /// <summary>0040980E -> 007196C0(a, b): d = Distance2[b] - Distance2[a]; 0 (FCOM, TEST AH,0x40: unordered too)
    /// -> 0; above 0 -> 1; else -1.</summary>
    public static readonly Func<int, int, int> CompareDistance = (a, b) =>
    {
        float d = PickInfos[b].Distance2 - PickInfos[a].Distance2;
        if (d == 0f || float.IsNaN(d)) return 0;
        return d > 0f ? 1 : -1;
    };

    /// <summary>0040A213 -> 00719730(a, b): the same on Cos.</summary>
    public static readonly Func<int, int, int> CompareCos = (a, b) =>
    {
        float d = PickInfos[b].Cos - PickInfos[a].Cos;
        if (d == 0f || float.IsNaN(d)) return 0;
        return d > 0f ? 1 : -1;
    };

    /// <summary>MainViewPickWorldObjectAtScreenPoint 00512BB0(x, y, flag) (thiscall, RET 0x10). Flag clear: a
    /// RenderBinding (009679F0: the game scene +0x10C, the camera +0x12C, 0, 0, zeros) on the stack; the client's (+0x4C)
    /// player object (vt+0x28) not null and 00966500 on +0x88 (x, y, the binding, the player's +0xAC, no result) hit ->
    /// the binding released (00967A50), the player. Else the flag is set (and the binding released). The camera (+0x12C)
    /// vt+0x4C, its rotation copied; c = its translation (00941E60); the projection bounds (00944860); a = ((+0x90 - x) +
    /// 0.5) * (max.x - min.x) * -1.0, b = ((y - 0.5) - +0x94) * (max.y - min.y) * -1.0; the ray R per row (M.r1 * b + M.r0
    /// * a) - M.r2 * 1.0; its (y*y + z*z) + x*x not 0 (or unordered: TEST AH,0x40) -> R scaled by 00447C40 of (z*z + y*y)
    /// + x*x. rr = zfar (+0xB8) squared; BE79E0 = 0. The client's list (+0x24; a head whose next is null counts as empty)
    /// to its tail, by the type byte (+0x94, signed): 0 with the flag and +0x90 equal to the client's +0x112C, and 5..9,
    /// are skipped; 2 / 3 / 10 are sized; any other plain. Each: p = vt+0x24, d = p - c, l2 = (dz*dz + dy*dy) + dx*dx, s =
    /// 00447C40(l2) stored, d scaled; l2 above rr -> out. Plain: dot = (dz*Rz + dy*Ry) + dx*Rx; below 00AED060 (or
    /// unordered) -> out; vt+0x30 * s below 00AED050 (or unordered) -> out; else the slot (d, l2, dot, -1.0f, object, 0).
    /// Sized: dot = (Rz*dz + Ry*dy) + dx*Rx; below 00AED040 (or unordered) -> out; w = sqrt(l2 - r*r) * s (r = vt+0x30); w
    /// above 00AED030 -> out; m = w when below 00AED060 (or unordered) else 00AED060; m above dot -> out; else the slot
    /// (d, l2, dot, w, object, 1). The table full (64) ends the walk. Two index arrays 0..n-1 on the stack sorted by
    /// 00A29387: by distance (0040980E) and by cosine (0040A213), both descending. For each index k in cosine order: its
    /// place i in the distance order (past n: the assert "cam_dist_idx &lt; InfoCount", line 0x751); the later entries j
    /// of the distance order (the nearer ones), until one occludes: a sized j (+0x1C) with a = its +0x14 (not above 0: the
    /// assert "cos_occluder_size &gt; 0.0f", line 0x75E), b = k's +0x14: when b is not above 0 (or unordered) or a is not
    /// above b (or unordered), the cosine (k.z*j.z + k.y*j.y) + j.x*k.x above a occludes. Not occluded (or no later entry)
    /// -> k's object. All occluded -> null.</summary>
    public IEnbMainViewGameObject? PickWorldObjectAtScreenPoint(float x, float y, bool flag)
    {
        // Nobody calls the slot (vt+0x60, 00AECFD8 is the only word that names 00512BB0): the click into space is the gadget 006B56A0 (EnbSpaceGadget). So the sclient does not declare what only this function asks.
        if (Client is not IEnbMainViewPickClient client) return null;
        var camera = Camera!;
        if (!flag)
        {
            var player = client.GetPlayerObject();
            if (player is not null)
            {
                var robj = player.RenderObject!;
                if (Intersection88.IntersectScreenPointRenderObject(x, y, camera, robj)) return player;
            }
            flag = true;
        }

        camera.ValidateTransform();
        EnbMatrix3D m = camera.Transform;
        camera.ValidateTransform(); // 00941E60
        var c = new Vector3(camera.Transform.M14, camera.Transform.M24, camera.Transform.M34);
        camera.GetProjectionBounds(out Vector2 min, out Vector2 max);
        float a = camera.ViewportMin.X - x;
        a = a + 0.5f;
        a = a * (max.X - min.X);
        a = a * -1f;
        float b = y - 0.5f;
        b = b - camera.ViewportMin.Y;
        b = b * (max.Y - min.Y);
        b = b * -1f;
        float rx = m.M12 * b + m.M11 * a;
        rx = rx - m.M13 * 1f;
        float ry = m.M22 * b + m.M21 * a;
        ry = ry - m.M23 * 1f;
        float rz = m.M32 * b + m.M31 * a;
        rz = rz - m.M33 * 1f;
        float xx = rx * rx;
        float t = ry * ry + rz * rz;
        t = t + xx;
        if (!(t == 0f || float.IsNaN(t)))
        {
            float l = rz * rz + ry * ry;
            l = l + xx;
            float k = EnbCollisionMath.InvSqrt(l);
            rx = rx * k;
            ry = ry * k;
            rz = rz * k;
        }
        float zfar = camera.ZFar;
        float rr = zfar * zfar;
        PickInfoCount = 0;

        var head = client.ObjectList!;
        for (var node = head.Next is not null ? head : null; node is not null && node.Next is not null; node = node.Next)
        {
            var obj = node.Object!;
            sbyte type = (sbyte)obj.ObjectType;
            bool sized;
            switch (type)
            {
                case 0:
                    if (flag && obj.ObjectId == client.Id112C) continue;
                    sized = false;
                    break;
                case 2:
                case 3:
                case 10:
                    sized = true;
                    break;
                case 5:
                case 6:
                case 7:
                case 8:
                case 9:
                    continue;
                default:
                    sized = false;
                    break;
            }
            Vector3 p = obj.GetPosition();
            float dx = p.X - c.X;
            float dy = p.Y - c.Y;
            float dz = p.Z - c.Z;
            float l2 = dz * dz + dy * dy;
            l2 = l2 + dx * dx;
            float s = EnbCollisionMath.InvSqrt(l2);
            dx = dx * s;
            dy = dy * s;
            dz = dz * s;
            if (l2 > rr) continue;
            ref var slot = ref PickInfos[PickInfoCount];
            if (!sized)
            {
                float dot = dz * rz + dy * ry;
                dot = dot + dx * rx;
                if (!((double)dot >= Cone60)) continue;
                float size = obj.GetDistanceRadius() * s;
                if (!((double)size >= Cone50)) continue;
                slot = new PickInfo
                {
                    Direction = new Vector3(dx, dy, dz), Distance2 = l2, Cos = dot, Size = -1f, Object = obj, Occluder = false,
                };
            }
            else
            {
                float dot = rz * dz + ry * dy;
                dot = dot + dx * rx;
                if (!((double)dot >= Cone40)) continue;
                float r = obj.GetDistanceRadius();
                float w = MathF.Sqrt(l2 - r * r) * s;
                if ((double)w > Cone30) continue;
                double lim = (double)w < Cone60 || float.IsNaN(w) ? w : Cone60;
                if (lim > dot) continue;
                slot = new PickInfo
                {
                    Direction = new Vector3(dx, dy, dz), Distance2 = l2, Cos = dot, Size = w, Object = obj, Occluder = true,
                };
            }
            PickInfoCount++;
            if (PickInfoCount == 0x40) break;
        }

        int n = PickInfoCount;
        // aiStack_20c (ESP+0xB0) and aiStack_10c (ESP+0x1B0) are adjacent: the cam_dist_idx walk can run from one into the
        // other (the unwritten tail of the distance array is 0, nothing in the call writes it).
        Span<int> frame = stackalloc int[128];
        Span<int> byDistance = frame[..64];
        Span<int> byCos = frame[64..];
        for (int i = 0; i < n; i++)
        {
            byDistance[i] = i;
            byCos[i] = i;
        }
        EnbCrtQsort.Sort(byDistance[..n], 4, CompareDistance);
        EnbCrtQsort.Sort(byCos[..n], 4, CompareCos);
        for (int kk = 0; kk < n; kk++)
        {
            int cand = byCos[kk];
            int at = 0;
            while (frame[at] != cand)
            {
                if (at >= n) client.ReportAssertionFailure(0x00B76620, 0x00B762D0, 0x751);
                at++;
            }
            bool occluded = false;
            for (int j = at + 1; j < n && !occluded; j++)
            {
                ref readonly var o = ref PickInfos[byDistance[j]];
                if (!o.Occluder) continue;
                ref readonly var e = ref PickInfos[cand];
                float oa = o.Size;
                float eb = e.Size;
                if (!(oa > 0f)) client.ReportAssertionFailure(0x00B76600, 0x00B762D0, 0x75E);
                if (!(eb > 0f) || !(oa > eb))
                {
                    float cos = e.Direction.Z * o.Direction.Z + e.Direction.Y * o.Direction.Y;
                    cos = cos + o.Direction.X * e.Direction.X;
                    if (cos > oa) occluded = true;
                }
            }
            if (!occluded) return PickInfos[cand].Object;
        }
        return null;
    }
}
