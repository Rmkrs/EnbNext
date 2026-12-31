using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The game's dazzle visibility handler (8 bytes: vtable 00B03D38, one slot 00414A5B -> 0075DEE0; +4 the client;
/// constructor 0075DD00, destructor body 0075DE70; source "Client/enbda..."). InitializeMainViewRenderResources 0050BA60
/// stores it at MainView +0x128 and installs it through SetGlobalProviderOrDefault 0096B9B0.</summary>
public sealed class EnbClientDazzleVisibility : IEnbDazzleVisibilityHandler
{
    /// <summary>BE82C0: the 16 unit-sphere sample offsets (0xC0 bytes, 16 x 12), built by the first instance.</summary>
    public static Vector3[]? SamplePoints;

    /// <summary>BE82C4: the live instance count (the samples are freed when it reaches 0).</summary>
    public static int InstanceCount;

    /// <summary>+4: the client (its +0x1354 is the MainView the visibility query reads).</summary>
    public readonly object? Client;

    /// <summary>0075DD00(client): +4 = client; with no sample table (BE82C0 null) - a non-zero count there is reported
    /// ("Instances", line 0x32) and reset - the table is allocated and filled from a 2-dimensional Halton sequence
    /// (009D3CF0(seq, 2, 0) then 009D3D40 per point): for (u, v), s = sqrt((1 - v) * v) (FSQRT, stored), s2 = s + s,
    /// a = u * 6.2831855f (00AE9B28, stored as float), sin a and cos a (FSIN / FCOS of the stored float),
    /// point = (cos a * s2, sin a * s2, 1 - (v + v)); then the count + 1.</summary>
    public EnbClientDazzleVisibility(object? client)
    {
        Client = client;
        if (SamplePoints is null)
        {
            InstanceCount = 0;
            var points = new Vector3[16];
            var sequence = new EnbHaltonSequence(2);
            Span<float> uv = stackalloc float[2];
            for (int i = 0; i < 16; i++)
            {
                sequence.Next(uv);
                float u = uv[0], v = uv[1];
                float s = MathF.Sqrt((1f - v) * v);
                float s2 = s + s;
                float a = u * 6.2831855f;
                // FSIN / FCOS of a float argument below 2*pi: the extended result rounded once to float.
                float sin = (float)Math.Sin(a);
                float cos = (float)Math.Cos(a);
                float z = 1f - (v + v);
                points[i] = new Vector3(cos * s2, sin * s2, z);
            }
            SamplePoints = points;
        }
        InstanceCount++;
    }

    /// <summary>0075DE70: the count - 1; at 0 the sample table is freed (BE82C0 = 0).</summary>
    public void Destruct()
    {
        InstanceCount--;
        if (InstanceCount == 0) SamplePoints = null;
    }

    /// <summary>One entry of the candidate vector (8 bytes: the render object, the float key).</summary>
    public struct Candidate
    {
        public EnbRenderObjClass Obj;
        public float Distance;
    }

    /// <summary>BE82B0..BE82BC: the static candidate vector (made on first use, flag BE82A8 bit 0, exit handler 0075E6B0),
    /// emptied (erase(begin, end): 0075E9F0 / 0075E6E0) at every query; its storage only grows (0075E700, retail's
/// _Insert_n with the count + max(count, n) growth).</summary>
    public static readonly EnbStdVector<Candidate> Candidates = new();

    /// <summary>00AEC888: 0.0625f, one sample's share.</summary>
    private static readonly float SampleShare = BitConverter.UInt32BitsToSingle(0x3D800000);

    /// <summary>vt+0 0075DEE0(rinfo, dazzle, point), in its order: the client's (+4) MainView (+0x1354) and its
    /// OrbitalManager (+0x140); the dazzle's root (vt+0x48 until null); g = 004F5090(root); g equal to 0.0f (or unordered;
    /// TEST AH,0x40) -> g. r = the dazzle's bounding sphere (vt+0xF0) radius; c = the camera's (rinfo +0) translation
    /// (00941E60); d = point - c stored per axis; D2 = (dz*dz + dy*dy) + dx*dx (dx*dx stored first) stored; D2 equal to
    /// 0.0f (or unordered) -> 0.0f. ratio = (r*r) / D2, sinA = sqrt(ratio), cosA = sqrt(1 - ratio), each stored; d scaled
    /// by 00447C40(D2) (inv*dx, dy*inv, dz*inv) unless (dy*dy + dz*dz) + dx*dx is 0.0f or unordered. The candidates: the
    /// MainView's game scene (vt+0x64), its iterator (vt+0x14(0) = 00966370: the render list +0x38 from +0x40), emptied
    /// vector; per object: Class_ID (vt+0xC) 0x23 -> (obj, 0.0f); else when Is_Visible (vt+0x178): its bounding sphere
    /// (vt+0xF0), o = centre - c, rr = radius*radius stored, od2 = (oz*oz + oy*oy) + ox*ox stored; od2 not above rr (or
    /// unordered) -> (obj, od2); else dot = (oz*dz + oy*dy) + ox*dx stored; dot*dot not below od2*ratio and dot above 0.0f
    /// -> (obj, od2); else lat = sqrt(|od2 - dot*dot|) stored, f = lat*cosA + sinA*dot, f*f - rr*od2 below 0.0f (or
    /// unordered) or f below 0.0f (or unordered) -> skipped, else (obj, od2). The iterator released (vt+0x18). An empty
    /// vector -> g. More than 16 entries: 0075EA60 then 0075EC20 on the first 16 and the unguarded insertion of the rest;
    /// else 0075EC20 on all. Per sample i of BE82C0: s = r*S[i] + point per axis (stored); the camera's 00944890 not 0 ->
    /// counted; else the ray test (the result StartBad 0, Fraction 1.0f, the rest 0; mask 0x10; P0 c, P1 s, DP = s - c
    /// stored, the direction DP times 00447C40(len2) unless len2 = (dz*dz + dy*dy) + dx*dx is 0.0f or unordered, the
    /// length sqrt(len2) stored, byte +0x40 0) cast (vt+0xD0) through the candidates in order until a fraction below 1.0f
    /// (or unordered), which counts the sample. A count n &gt; 0 -> (1.0f - n * 0.0625f) * g; else g.</summary>
    public float ComputeDazzleVisibility(ref EnbRenderInfoClass rinfo, EnbDazzleRenderObjClass dazzle, Vector3 point)
    {
        var sclient = (IEnbMainViewSClient)Client!;
        var view = sclient.MainView1354!;
        var orbitals = view.OrbitalManager!;
        EnbRenderObjClass root = dazzle;
        while (root.GetContainer() is { } up) root = up;
        float gate = orbitals.GetUnoccluded(root);
        if (gate == 0f || float.IsNaN(gate)) return gate;

        float r = dazzle.GetBoundingSphere().Radius;
        var camera = rinfo.Camera;
        camera.ValidateTransform();
        var c = new Vector3(camera.Transform.M14, camera.Transform.M24, camera.Transform.M34);
        float dx = point.X - c.X;
        float dy = point.Y - c.Y;
        float dz = point.Z - c.Z;
        float dx2 = dx * dx;
        float d2 = dz * dz + dy * dy;
        d2 = d2 + dx2;
        if (d2 == 0f || float.IsNaN(d2)) return 0f;
        float ratio = r * r / d2;
        float sinA = MathF.Sqrt(ratio);
        float q = 1f - ratio;
        float cosA = MathF.Sqrt(q);
        float check = dy * dy + dz * dz;
        check = check + dx2;
        if (!(check == 0f || float.IsNaN(check)))
        {
            float inv = EnbCollisionMath.InvSqrt(d2);
            dx = inv * dx;
            dy = dy * inv;
            dz = dz * inv;
        }

        var scene = view.GetWorldScene()!;
        Candidates.Erase(0, Candidates.Count);
        foreach (var obj in scene.RenderList)
        {
            if (obj.GetClassId() == 0x23)
            {
                Candidates.PushBack(new Candidate { Obj = obj, Distance = 0f });
                continue;
            }
            if (!obj.IsVisible()) continue;
            ref readonly var sphere = ref obj.GetBoundingSphere();
            float ox = sphere.Center.X - c.X;
            float oy = sphere.Center.Y - c.Y;
            float oz = sphere.Center.Z - c.Z;
            float rr = sphere.Radius * sphere.Radius;
            float od2 = oz * oz + oy * oy;
            od2 = od2 + ox * ox;
            if (od2 > rr)
            {
                float dot = oz * dz + oy * dy;
                dot = dot + ox * dx;
                float dd = dot * dot;
                float lim = od2 * ratio;
                if (!(dd >= lim) || !(dot > 0f))
                {
                    float lat2 = MathF.Abs(od2 - dd);
                    float lat = MathF.Sqrt(lat2);
                    float fl = lat * cosA + sinA * dot;
                    float g2 = fl * fl - rr * od2;
                    if (!(g2 >= 0f)) continue;
                    if (!(fl >= 0f)) continue;
                }
            }
            Candidates.PushBack(new Candidate { Obj = obj, Distance = od2 });
        }
        int count = Candidates.Count;
        if (count == 0) return gate;
        var span = Candidates.AsWritableSpan();
        if (count <= 16) InsertionSort(span, 0, count);
        else
        {
            QuickSort(span, 0, count);
            InsertionSort(span, 0, 16);
            for (int i = 16; i < count; i++)
            {
                var v = span[i];
                int j = i;
                while (!(v.Distance >= span[j - 1].Distance))
                {
                    span[j] = span[j - 1];
                    j--;
                }
                span[j] = v;
            }
        }

        var samples = SamplePoints!;
        int occluded = 0;
        for (int i = 0; i < 16; i++)
        {
            var u = samples[i];
            float bx = r * u.X;
            float by = r * u.Y;
            float bz = r * u.Z;
            float sx = bx + point.X;
            float sy = by + point.Y;
            float sz = bz + point.Z;
            var s = new Vector3(sx, sy, sz);
            if (camera.ProjectWorld(out _, s) != 0)
            {
                occluded++;
                continue;
            }
            float ex = sx - c.X;
            float ey = sy - c.Y;
            float ez = sz - c.Z;
            float len2 = ez * ez + ey * ey;
            len2 = len2 + ex * ex;
            var dir = new Vector3(ex, ey, ez);
            if (!(len2 == 0f || float.IsNaN(len2)))
            {
                float inv = EnbCollisionMath.InvSqrt(len2);
                dir = new Vector3(inv * ex, ey * inv, ez * inv);
            }
            float length = MathF.Sqrt(len2);
            var test = new EnbRayCollisionTest
            {
                Result = new EnbCastResultStruct { Fraction = 1f },
                CollisionType = 0x10,
                Ray = new EnbLineSegClass { P0 = c, P1 = s, Delta = new Vector3(ex, ey, ez), Direction = dir, Length = length },
            };
            for (int k = 0; k < count; k++)
            {
                Candidates[k].Obj.CastRay(ref test);
                if (!(test.Result.Fraction >= 1f))
                {
                    occluded++;
                    break;
                }
            }
        }
        if (occluded != 0) return (1f - occluded * SampleShare) * gate;
        return gate;
    }

    /// <summary>0075EC20(first, last): the insertion sort on the float key: an entry not at or above the first (FCOMP,
    /// TEST AH,0x1: unordered too) moves to the front; else it moves down while not at or above the one before
    /// it.</summary>
    public static void InsertionSort(Span<Candidate> a, int first, int last)
    {
        if (first == last) return;
        for (int i = first + 1; i != last; i++)
        {
            var v = a[i];
            if (!(v.Distance >= a[first].Distance))
            {
                for (int j = i; j != first; j--) a[j] = a[j - 1];
                a[first] = v;
            }
            else
            {
                int j = i;
                while (!(v.Distance >= a[j - 1].Distance))
                {
                    a[j] = a[j - 1];
                    j--;
                }
                a[j] = v;
            }
        }
    }

    /// <summary>0075EA60(first, last): while more than 16 entries: the median of the first, the middle (first + n / 2)
    /// and the last keys by its compare tree (each FCOMP, TEST AH,0x1); the partition: i up while its key is not at or
    /// above the pivot, j down (pre-decrement) while the pivot is not at or above its key, j &lt;= i stops, else swap and
    /// i + 1; the smaller side (left when not larger) recursed, the loop going on with the other.</summary>
    public static void QuickSort(Span<Candidate> a, int first, int last)
    {
        while (last - first > 16)
        {
            int n = last - first;
            int mid = first + n / 2;
            float fa = a[first].Distance, fm = a[mid].Distance, fl = a[last - 1].Distance;
            float pivot;
            if (!(fa >= fm))
            {
                if (!(fm >= fl)) pivot = fm;
                else if (fa >= fl) pivot = fa;
                else pivot = fl;
            }
            else if (!(fa >= fl)) pivot = fa;
            else if (fm >= fl) pivot = fm;
            else pivot = fl;
            int i = first, j = last;
            while (true)
            {
                while (!(a[i].Distance >= pivot)) i++;
                do { j--; } while (!(pivot >= a[j].Distance));
                if (j <= i) break;
                (a[i], a[j]) = (a[j], a[i]);
                i++;
            }
            if (last - i > i - first)
            {
                QuickSort(a, first, i);
                first = i;
            }
            else
            {
                QuickSort(a, i, last);
                last = i;
            }
        }
    }
}

/// <summary>The Halton sequence generator (vtable 00B14A20; constructor 009D3CF0(dimensions, flag): +4 dimensions, +8 the
/// flag byte, +0xC the index 0; next 009D3D40).</summary>
public sealed class EnbHaltonSequence
{
    /// <summary>B1486C: the prime bases (2, 3, 5, 7, ...).</summary>
    private static readonly int[] Primes = [2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31, 37, 41, 43, 47, 53];

    /// <summary>+4</summary>
    public readonly int Dimensions;
    /// <summary>+0xC</summary>
    public int Index;

    /// <summary>009D3CF0 (the flag byte +8 is not read by 009D3D40).</summary>
    public EnbHaltonSequence(int dimensions) => Dimensions = dimensions;

    /// <summary>009D3D40: per dimension d the radical inverse of the index in base Primes[d]: f = 1.0f, r = 0.0f; while
    /// i != 0: f = f / (float)b, r = (float)(i % b) * f + r, i = i / b; then the index + 1.</summary>
    public void Next(Span<float> output)
    {
        for (int d = 0; d < Dimensions; d++)
        {
            int b = Primes[d];
            float f = 1f, r = 0f;
            for (int i = Index; i != 0; i /= b)
            {
                f = f / (float)b;
                r = (float)(i % b) * f + r;
            }
            output[d] = r;
        }
        Index++;
    }
}
