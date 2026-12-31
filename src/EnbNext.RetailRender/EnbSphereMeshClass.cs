using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The sphere's direction value (+0x184..+0x194 of SphereRenderObjClass, a vector channel key without its time):
/// a rotation (x, y, z, w) and an intensity.</summary>
public struct EnbSphereVector
{
    /// <summary>+0x00..+0x0C.</summary>
    public Quaternion Rotation;
    /// <summary>+0x10.</summary>
    public float Intensity;

    public EnbSphereVector(Quaternion rotation, float intensity)
    {
        Rotation = rotation;
        Intensity = intensity;
    }
}

/// <summary>One LOD mesh of the sphere table BFA560 (0x58 bytes per level, 11 levels; level 0 is never built). +0 the
/// radius, +4 the slices, +8 the stacks, +0xC the face count, +0x10 the vertex count, +0x14 the positions, +0x18 the
/// normals, +0x1C the texture coordinates, +0x20 the vertex colours (4 floats), +0x24..+0x34 the direction it was coloured
/// for (rotation and intensity), +0x38 the inverse byte, +0x39 the alpha-mode byte it compares (never written), +0x3C the
/// strip count, +0x40 the strip length, +0x44 the strips, +0x48 the fan count (2), +0x4C the fan length, +0x50 the fans,
/// +0x54 the faces (3 words each). Functions: 0090E8E0, 0090E640, 0090EE00.</summary>
public sealed class EnbSphereMeshClass
{
    /// <summary>00AE78F8 (0x40490FDB).</summary>
    private static readonly float Pi = BitConverter.UInt32BitsToSingle(0x40490FDB);
    /// <summary>00AE9B28 (0x40C90FDB).</summary>
    private static readonly float TwoPi = BitConverter.UInt32BitsToSingle(0x40C90FDB);

    public float Radius;
    public int Slices;
    public int Stacks;
    public int FaceCount;
    public int VertexCount;
    public Vector3[] Positions = [];
    public Vector3[] Normals = [];
    public Vector2[] UVs = [];
    public Vector4[] Colors = [];
    /// <summary>+0x24..+0x30.</summary>
    public Quaternion Vector;
    /// <summary>+0x34.</summary>
    public float Intensity;
    /// <summary>+0x38.</summary>
    public bool Inverse;
    /// <summary>+0x39: compared by 0090E640, never written by the traced code.</summary>
    public bool AlphaModeByte;
    public int StripCount;
    public int StripLength;
    public int[] Strips = [];
    public int FanCount;
    public int FanLength;
    public int[] Fans = [];
    public ushort[] Faces = [];

    /// <summary>0090EE00: the seven arrays freed and cleared.</summary>
    public void Free()
    {
        Positions = [];
        Normals = [];
        UVs = [];
        Colors = [];
        Strips = [];
        Fans = [];
        Faces = [];
    }

    /// <summary>0090E8E0(radius, slices, stacks) in the asm's float order: the north pole (0, 0, r) with uv (0.5, 0); per
    /// stack i v = (i + 1) / (stacks + 1), phi = v * pi (sin stored as a float, cos kept extended); per slice j (0..slices)
    /// u = j / slices, theta = u * 2pi (cos stored, sin extended); x = -((0 - sin theta) * sin phi) * r, y = -((cos theta
    /// - 0) * sin phi) * r, z = (cos phi - (0 - 0) * sin phi) * r; the south pole (-0, -0, r * -1) with uv (0.5, 1). Each
    /// normal is the position times 00447C40((z * z + y * y) + x * x) unless (y * y + z * z) + x * x is 0 (then the
    /// position). Then the two fans, the strips, the faces from both and the colours (0090E640 forced).</summary>
    public void Generate(float radius, int slices, int stacks)
    {
        Free();
        Radius = radius;
        Slices = slices;
        Stacks = stacks;
        FaceCount = slices * stacks * 2;
        VertexCount = (slices + 1) * stacks + 2;
        Positions = new Vector3[VertexCount];
        Normals = new Vector3[VertexCount];
        UVs = new Vector2[VertexCount];
        Colors = new Vector4[VertexCount];
        Positions[0] = new Vector3(0f, 0f, radius);
        UVs[0] = new Vector2(0.5f, 0f);
        int p = 1;
        const float zero = 0f;
        for (int i = 0; i < stacks; i++)
        {
            float v = ((float)i + 1f) / ((float)stacks + 1f);
            float phi = v * Pi;
            float sinPhi = (float)Math.Sin(phi);
            double cosPhi = Math.Cos(phi);
            for (int j = 0; j <= Slices; j++)
            {
                float u = (float)j / (float)Slices;
                float theta = u * TwoPi;
                float cosTheta = (float)Math.Cos(theta);
                double sinTheta = Math.Sin(theta);
                float a0 = (float)(zero - sinTheta);
                float a28 = cosTheta - zero;
                float a18 = zero - zero;
                float x = -(a0 * sinPhi) * radius;
                float y = -(a28 * sinPhi) * radius;
                float z = (float)(cosPhi - (double)(a18 * sinPhi)) * radius;
                Positions[p] = new Vector3(x, y, z);
                UVs[p] = new Vector2(u, v);
                p++;
            }
        }
        Positions[p] = new Vector3(-0f, -0f, radius * -1f);
        UVs[p] = new Vector2(0.5f, 1f);

        for (int i = 0; i < VertexCount; i++)
        {
            var q = Positions[i];
            float x = q.X, y = q.Y, z = q.Z;
            float xx = x * x;
            var n = q;
            if (y * y + z * z + xx != 0f)
            {
                float inv = EnbCollisionMath.InvSqrt(z * z + y * y + xx);
                n = new Vector3(x * inv, y * inv, z * inv);
            }
            Normals[i] = n;
        }

        FanCount = 2;
        FanLength = slices + 2;
        Fans = new int[FanLength * 2];
        for (int i = 0; i < FanLength; i++) Fans[i] = i;
        int last = VertexCount;
        for (int i = FanLength; i < FanLength * 2; i++) Fans[i] = --last;

        StripLength = slices * 2 + 2;
        StripCount = stacks - 1;
        if (StripCount != 0)
        {
            Strips = new int[StripCount * StripLength];
            for (int r = 0; r < StripCount; r++)
            {
                int idx = (slices + 1) * r;
                for (int j = 0; j <= slices; j++)
                {
                    idx++;
                    Strips[r * StripLength + 2 * j] = slices + 1 + idx;
                    Strips[r * StripLength + 2 * j + 1] = idx;
                }
            }
        }

        Faces = new ushort[FaceCount * 3];
        int f = 0;
        void Add(int a, int b, int c)
        {
            Faces[f++] = (ushort)a;
            Faces[f++] = (ushort)b;
            Faces[f++] = (ushort)c;
        }
        for (int r = 0; r < StripCount; r++)
        {
            int s = r * StripLength;
            if (StripLength == 2 || StripLength - 2 < 0) continue;
            int j = 0;
            do
            {
                Add(Strips[s + j], Strips[s + j + 1], Strips[s + j + 2]);
                if (StripLength - 2 <= j + 1) break;
                Add(Strips[s + j + 1], Strips[s + j + 3], Strips[s + j + 2]);
                j += 2;
            } while (j < StripLength - 2);
        }
        for (int fan = 0; fan < FanCount; fan++)
        {
            int b = fan * FanLength;
            if (FanLength == 2 || FanLength - 2 < 0) continue;
            for (int k = 0; k < FanLength - 2; k++) Add(Fans[b], Fans[b + k + 2], Fans[b + k + 1]);
        }

        UpdateColors(new EnbSphereVector(Vector, Intensity), Inverse, AlphaModeByte, true);
    }

    /// <summary>0090E640(vector, inverse, alphaMode, force): nothing unless forced or the rotation's x / y / z, the
    /// intensity, the inverse byte or the alpha mode (against +0x39) differ (the rotation's w is not compared). Then +0x38,
    /// the rotation and intensity are stored; with X, Y, Z, W the rotation, a8 = (0 - 0) + W, a10 = 0 - (0 - Z), a4 = (0 -
    /// Y) + 0, m = -((0 + 0) + X), the axis cx = (((-Z * a10) - (-Y * a4)) + a8 * W) + -X * m, cy = (a10 * W + -Y * m) -
    /// ((-Z * a8) - (-X * a4)), cz = (((-Y * a8) - (-X * a10)) + a4 * W) + -Z * m; per vertex f = |((cz * n.z + cy * n.y) +
    /// cx * n.x) * intensity|, above 1.0 it is 1.0, without the inverse byte f = 1 - f; the colour (f, f, f, 0) in alpha
    /// mode, else (1, 1, 1, f).</summary>
    public void UpdateColors(EnbSphereVector vector, bool inverse, bool alphaMode, bool force)
    {
        var q = vector.Rotation;
        if (!force && Vector.X == q.X && Vector.Y == q.Y && Vector.Z == q.Z && Intensity == vector.Intensity
            && inverse == Inverse && alphaMode == AlphaModeByte) return;
        Inverse = inverse;
        Vector = q;
        Intensity = vector.Intensity;
        const float zero = 0f;
        float X = Vector.X, Y = Vector.Y, Z = Vector.Z, W = Vector.W;
        float a8 = (zero - zero) + W;
        float a10 = zero - (zero - Z);
        float a4 = (zero - Y) + zero;
        float m = -((zero + zero) + X);
        float cx = (-Z * a10 - -Y * a4 + a8 * W) + -X * m;
        float cy = (a10 * W + -Y * m) - (-Z * a8 - -X * a4);
        float cz = (-Y * a8 - -X * a10 + a4 * W) + -Z * m;
        float intensity = Intensity;
        for (int i = 0; i < VertexCount; i++)
        {
            var n = Normals[i];
            float f = MathF.Abs((cz * n.Z + cy * n.Y + cx * n.X) * intensity);
            if (f > 1f) f = 1f;
            if (!Inverse) f = 1f - f;
            Colors[i] = alphaMode ? new Vector4(f, f, f, 0f) : new Vector4(1f, 1f, 1f, f);
        }
    }
}
