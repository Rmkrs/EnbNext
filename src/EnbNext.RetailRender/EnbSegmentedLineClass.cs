using System.Buffers.Binary;
using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>SegLineRendererClass (0x44, SegmentedLineClass +0xA4; constructor 009BE7E0): +0 the texture, +4 the shader,
/// +8 the width, +0xC..+0x14 the colour, +0x18 the opacity, +0x1C the level it splits to, +0x20 the noise amplitude, +0x24 1.5f, +0x28 the
/// texture tile factor, +0x2C the sync time (BFAE3C) at construction, +0x30 / +0x34 the current UV offset, +0x38 /
/// +0x3C the UV offset rate per ms, +0x40 the bits (1 merge intersections, 2 freeze random, the texture mapping mode
/// in the top byte).</summary>
public sealed unsafe class EnbSegLineRendererClass
{
    /// <summary>The fields without a reference, at their places in retail's object: one block of the retail heap from the constructor to the destructor. The names below lead there; after the
    /// destructor there is none, and a look at one is a fault.</summary>
    private struct State
    {
        /// <summary>+0x04: the ShaderClass bits.</summary>
        public uint Shader;
        /// <summary>+0x08.</summary>
        public float Width;
        /// <summary>+0x0C..+0x14.</summary>
        public Vector3 Color;
        /// <summary>+0x18.</summary>
        public float Opacity;
        /// <summary>+0x1C: the level 009C2390 splits each segment to; 0 from the constructor. In a segmented line this is its +0xC0,
        /// the current level of detail (<see cref="EnbSegmentedLineClass.SetLodLevel"/>).</summary>
        public uint Word1C;
        /// <summary>+0x20.</summary>
        public float NoiseAmplitude;
        /// <summary>+0x24: 1.5f from the constructor.</summary>
        public float MergeAbortFactor;
        /// <summary>+0x28.</summary>
        public float TextureTileFactor;
        /// <summary>+0x2C: BFAE3C at construction.</summary>
        public uint LastUsedSyncTime;
        /// <summary>+0x30 / +0x34.</summary>
        public Vector2 CurrentUVOffset;
        /// <summary>+0x38 / +0x3C.</summary>
        public Vector2 UVOffsetDeltaPerMS;
        /// <summary>+0x40.</summary>
        public uint Bits;
    }

    private State* _state = MakeState();

    private static State* MakeState()
    {
        var state = EnbRetailHeap.AllocateMemory<State>();
        *state = default;
        return state;
    }

    private void FreeState()
    {
        EnbRetailHeap.FreeMemory(_state);
        _state = null;
    }

    public ref uint Shader => ref _state->Shader;
    public ref float Width => ref _state->Width;
    public ref Vector3 Color => ref _state->Color;
    public ref float Opacity => ref _state->Opacity;
    public ref uint Word1C => ref _state->Word1C;
    public ref float NoiseAmplitude => ref _state->NoiseAmplitude;
    public ref float MergeAbortFactor => ref _state->MergeAbortFactor;
    public ref float TextureTileFactor => ref _state->TextureTileFactor;
    public ref uint LastUsedSyncTime => ref _state->LastUsedSyncTime;
    public ref Vector2 CurrentUVOffset => ref _state->CurrentUVOffset;
    public ref Vector2 UVOffsetDeltaPerMS => ref _state->UVOffsetDeltaPerMS;
    public ref uint Bits => ref _state->Bits;

    /// <summary>+0x00 (a reference).</summary>
    public EnbTextureClass? Texture;

    /// <summary>009BE7E0: +0 = 0, +4 = the preset C010F8, +8 = 0, +0xC..+0x18 = 1.0f, +0x1C / +0x20 = 0, +0x24 = 1.5f,
    /// +0x28 = 1.0f, +0x2C = BFAE3C, +0x30..+0x3C = 0, +0x40 = 1.</summary>
    public EnbSegLineRendererClass()
    {
        Texture = null;
        Shader = EnbRenderStateEffectPass.ShaderPresets[1];
        Width = 0f;
        Color = new Vector3(1f, 1f, 1f);
        Opacity = 1f;
        Word1C = 0;
        NoiseAmplitude = 0f;
        MergeAbortFactor = 1.5f;
        TextureTileFactor = 1f;
        LastUsedSyncTime = EnbTextureMapperClass.ConstructionTime();
        CurrentUVOffset = Vector2.Zero;
        UVOffsetDeltaPerMS = Vector2.Zero;
        Bits = 1;
    }

    /// <summary>009BEA80: +0, which gains a reference (+4 + 1) when not null.</summary>
    public EnbTextureClass? GetTexture()
    {
        Texture?.AddRef();
        return Texture;
    }

    /// <summary>009BEA50(texture): the new one referenced (+4 + 1), the old one released (+4 - 1), +0 = texture.</summary>
    public void SetTexture(EnbTextureClass? texture)
    {
        if (texture is not null) texture.RefCount++;
        if (Texture is not null) Texture.ReleaseRef();
        Texture = texture;
    }

    /// <summary>009BEAB0(factor) (asm): above 256.0f (00B14468, an ordered FCOMP with C0|C3 clear) -> 256.0f; else not
    /// above 0.0 (C0|C3, NaN too) -> 0; else the factor.</summary>
    public void SetTextureTileFactor(float factor)
    {
        const float Max = 256f;
        if (factor > Max) TextureTileFactor = Max;
        else if (!(factor > 0f)) TextureTileFactor = 0f;
        else TextureTileFactor = factor;
    }

    /// <summary>009BE830(source): the constructor's values with +0x2C = the source's, then 009BE890.</summary>
    public EnbSegLineRendererClass(EnbSegLineRendererClass source)
    {
        Shader = EnbRenderStateEffectPass.ShaderPresets[1];
        Color = new Vector3(1f, 1f, 1f);
        Opacity = 1f;
        MergeAbortFactor = 1.5f;
        TextureTileFactor = 1f;
        LastUsedSyncTime = source.LastUsedSyncTime;
        Bits = 1;
        Assign(source);
    }

    /// <summary>009BE890(source): unless the same object, the source's texture gains a reference, the own one is released,
    /// then the 17 words +0..+0x40 copied.</summary>
    public void Assign(EnbSegLineRendererClass source)
    {
        if (ReferenceEquals(this, source)) return;
        source.Texture?.AddRef();
        Texture?.ReleaseRef();
        Texture = source.Texture;
        Shader = source.Shader;
        Width = source.Width;
        Color = source.Color;
        Opacity = source.Opacity;
        Word1C = source.Word1C;
        NoiseAmplitude = source.NoiseAmplitude;
        MergeAbortFactor = source.MergeAbortFactor;
        TextureTileFactor = source.TextureTileFactor;
        LastUsedSyncTime = source.LastUsedSyncTime;
        CurrentUVOffset = source.CurrentUVOffset;
        UVOffsetDeltaPerMS = source.UVOffsetDeltaPerMS;
        Bits = source.Bits;
    }

    /// <summary>0095C2C0(shader): +4 = shader.</summary>
    public void SetShader(uint shader) => Shader = shader;

    /// <summary>009BE950(props): the bits 0..3 of +0x40 from the flags' bits 0..3; the top byte of the flags 0 / 1 / 2 sets
    /// the mapping mode (+0x40's top byte; any other value leaves it); +0x1C / +0x20 / +0x24 the next three words; +0x28
    /// the tile factor (not at most 256.0f (00B14468) -> 256.0f; else not above 0 -> 0); +0x38 = U * 0.001f, +0x3C =
    /// V * 0.001f (00AE7E14; V first).</summary>
    public void SetProperties(in EnbParticleLineProperties props)
    {
        const float Max = 256f;
        float ms = BitConverter.UInt32BitsToSingle(0x3A83126F);
        for (int bit = 0; bit < 4; bit++)
            Bits = (props.Flags & (1u << bit)) == 0 ? Bits & ~(1u << bit) : Bits | (1u << bit);
        switch (props.Flags >> 24)
        {
            case 0: Bits &= 0xFFFFFF; break;
            case 1: Bits = (Bits & 0xFFFFFF) | 0x1000000; break;
            case 2: Bits = (Bits & 0xFFFFFF) | 0x2000000; break;
        }
        Word1C = props.SubdivisionLevel;
        NoiseAmplitude = props.NoiseAmplitude;
        MergeAbortFactor = props.MergeAbortFactor;
        float tile = Max;
        if (props.TextureTileFactor <= Max)
        {
            tile = props.TextureTileFactor;
            if (props.TextureTileFactor <= 0f) tile = 0f;
        }
        TextureTileFactor = tile;
        float v = props.VPerSec * ms;
        UVOffsetDeltaPerMS = new Vector2(props.UPerSec * ms, v);
    }

    /// <summary>009C2B50(scale) (asm): +8 = scale * +8, +0x20 = scale * +0x20.</summary>
    public void Scale(float scale)
    {
        Width = scale * Width;
        NoiseAmplitude = scale * NoiseAmplitude;
    }

    /// <summary>009BE930: the texture released and cleared.</summary>
    public void ReleaseTexture()
    {
        Texture?.ReleaseRef();
        Texture = null;
        FreeState();
    }

    /// <summary>009C2390's frame on its explicit stack (0x48 bytes): +0 / +0xC the end points, +0x18 / +0x1C the u
    /// values, +0x20 / +0x30 the colours, +0x40 the noise amplitude, +0x44 the level.</summary>
    private struct SubdivisionFrame
    {
        public Vector3 P0, P1;
        public float U0, U1;
        public Vector4 C0, C1;
        public float Amplitude;
        public int Level;
    }

    /// <summary>009C2390's stack holds 14 frames (0x3F0 bytes from ESP+0xEC); retail has no bound check.</summary>
    public const int SubdivisionStackFrames = 14;

    /// <summary>009C2390(count, points, us, &amp;outCount, outPoints, outUs, colours, outColours) (decompile
    /// The midpoint subdivision with noise of each segment (i, i + 1) down to the level +0x1C on a fixed
    /// explicit stack, writing the left end point of every leaf, then the last input point. Per call a local
    /// Random3Class (0, 0) (009D0230) and a local solid box randomizer of extents (1, 1, 1) (00A159D0); the noise vector
    /// starts at 0 and persists across segments. Per split: with +0x40 bit 1 (freeze random) three draws of the local
    /// generator give x = second * 2^-31 (00B12064), y = first * 2^-31, z = third * 2^-31 (FILD / FMUL), else the box
    /// randomizer's Get_Vector 00A15AE0 (the global generator). The pushed frame (the left half) gets p0, the midpoint
    /// ((p1 + p0) * 0.5f (00AE7930)) + amplitude * noise, u0 and (u1 + u0) * 0.5f, c0 and (c0 + c1) * 0.5f, amplitude
    /// * 0.5f and level + 1; the current frame (the right half) takes that midpoint, u, amplitude and level, but keeps
    /// its own c0 (retail does not write the right half's first colour). A frame at the level emits p0, u0, c0 and is
    /// popped. Colours: the per-point colours (MOV copies) when given, else +0xC..+0x18 through FLD / FSTP for both
    /// ends and for the last point. 009C2380 (the function next to it) only returns its ECX: nothing to port.
    /// A count of 0 wraps count - 1 and walks on past the points as retail; more than 14 frames (retail
    /// overruns its stack) fault on the frame index.</summary>
    public void Subdivide(int count, ReadOnlySpan<Vector3> points, ReadOnlySpan<float> us, out int outCount, Span<Vector3> outPoints,
        Span<float> outUs, ReadOnlySpan<Vector4> colours, Span<Vector4> outColours)
    {
        const float Half = 0.5f;
        bool frozen = (Bits & 2) != 0;
        int draw = 0; // the index of the local Random3Class (0, 0), which lies on retail's stack
        var box = new Vector3(1f, 1f, 1f); // the extents of the local box randomizer
        Vector3 noise = Vector3.Zero;
        Span<SubdivisionFrame> frames = stackalloc SubdivisionFrame[SubdivisionStackFrames];
        int n = 0;
        // count - 1 tested with JBE (009C240F) and stepped down by DEC / JNZ (009C2A67): 1 walks nothing, 0 wraps and the
        // walk reads on past the points (the port's index faults there, as retail runs off its array).
        for (int seg = 0, left = count - 1; left != 0; seg++, left--)
        {
            ref SubdivisionFrame root = ref frames[0];
            root.P0 = points[seg];
            root.P1 = points[seg + 1];
            root.U0 = us[seg];
            root.U1 = us[seg + 1];
            if (colours.IsEmpty)
            {
                Vector4 c = OwnColour();
                root.C0 = c;
                root.C1 = c;
            }
            else
            {
                root.C0 = colours[seg];
                root.C1 = colours[seg + 1];
            }
            root.Amplitude = NoiseAmplitude;
            root.Level = 0;
            int top = 0;
            while (top >= 0)
            {
                ref SubdivisionFrame cur = ref frames[top];
                if (cur.Level == (int)Word1C)
                {
                    outPoints[n] = cur.P0;
                    outUs[n] = cur.U0;
                    outColours[n] = cur.C0;
                    n++;
                    top--;
                    continue;
                }
                if (frozen)
                {
                    int a = EnbRandom3Class.Word(0, draw++);
                    int b = EnbRandom3Class.Word(0, draw++);
                    int d = EnbRandom3Class.Word(0, draw++);
                    float z = EnbX87.MulI32(d, EnbVector3Randomizer.IntScale);
                    noise.X = EnbX87.MulI32(b, EnbVector3Randomizer.IntScale);
                    noise.Y = EnbX87.MulI32(a, EnbVector3Randomizer.IntScale);
                    noise.Z = z;
                }
                else
                {
                    EnbSolidBoxRandomizer.GetVector(box, ref noise);
                }
                ref SubdivisionFrame next = ref frames[top + 1];
                next.P0 = cur.P0;
                float amp = cur.Amplitude;
                float ax = amp * noise.X;
                float ay = noise.Y * amp;
                float az = amp * noise.Z;
                float sx = cur.P1.X + cur.P0.X;
                float sy = cur.P1.Y + cur.P0.Y;
                float sz = cur.P1.Z + cur.P0.Z;
                float hx = sx * Half;
                float hy = sy * Half;
                float hz = sz * Half;
                next.P1 = new Vector3(hx + ax, hy + ay, hz + az);
                next.U0 = cur.U0;
                next.U1 = (cur.U1 + cur.U0) * Half;
                next.C0 = cur.C0;
                float r = cur.C0.X + cur.C1.X;
                float g = cur.C1.Y + cur.C0.Y;
                float bl = cur.C1.Z + cur.C0.Z;
                float al = cur.C1.W + cur.C0.W;
                next.C1 = new Vector4(r * Half, g * Half, bl * Half, al * Half);
                next.Amplitude = cur.Amplitude * Half;
                next.Level = cur.Level + 1;
                cur.P0 = next.P1;
                cur.U0 = next.U1;
                cur.Amplitude = next.Amplitude;
                cur.Level = next.Level;
                top++;
            }
        }
        outPoints[n] = points[count - 1];
        outUs[n] = us[count - 1];
        outColours[n] = colours.IsEmpty ? OwnColour() : colours[count - 1];
        outCount = n + 1;
    }

    /// <summary>009BEB20's strip capacity: 0x82 per-point frames (9 floats each) and 0x104 records of 0x38 bytes (two
    /// per point).</summary>
    public const int MaxStripPoints = 0x82;

    /// <summary>009BEB20 head (009BEF1E..009BEF93): elapsed = BFAE3C - +0x2C (zero-extended, FILD qword); u =
    /// (elapsed * +0x38, one rounding) + +0x30 and v = (elapsed * +0x3C) + +0x34, each minus its CRT floor (00A26D75)
    /// and stored to +0x30 / +0x34; +0x2C = BFAE3C. The double v (before its floor) is left in the frame slot that
    /// the strip later reads as the two cap u values when the mapping mode is above 2: its low and high words come
    /// back in <paramref name="capU0"/> / <paramref name="capU1"/>.</summary>
    public Vector2 AdvanceUVOffset(uint now, out float capU0, out float capU1)
    {
        uint elapsed = now - LastUsedSyncTime;
        float du = EnbX87.MulU32(elapsed, UVOffsetDeltaPerMS.X);
        float v = EnbX87.MulU32(elapsed, UVOffsetDeltaPerMS.Y) + CurrentUVOffset.Y;
        double u = du + CurrentUVOffset.X;
        float fu = (float)(u - EnbX87.CrtFloor(u));
        double vd = v;
        float fv = (float)(vd - EnbX87.CrtFloor(vd));
        long bits = BitConverter.DoubleToInt64Bits(vd);
        capU0 = BitConverter.Int32BitsToSingle((int)bits);
        capU1 = BitConverter.Int32BitsToSingle((int)(bits >> 32));
        CurrentUVOffset = new Vector2(fu, fv);
        LastUsedSyncTime = now;
        return CurrentUVOffset;
    }

    /// <summary>009BEB20 (009BEF9E..009BEFBD): the points per chunk, (0x80 SAR (+0x1C &amp; 31)) + 1, at most the count
    /// (unsigned compare).</summary>
    public uint ChunkPointCount(uint count)
    {
        uint chunk = (uint)((0x80 >> (int)(Word1C & 0x1F)) + 1);
        return chunk <= count ? chunk : count;
    }

    /// <summary>009BEB20 (009BF2A0..009BF35B): the input u of a chunk by the mapping mode (+0x40 top byte): 0 all 0
    /// (REP STOSD), 1 / 2 (start + k) * +0x28 (FILD qword, one rounding). Modes 0 and 2 then set the cap u pair to
    /// (0, 1), mode 1 to (0, 0); any other mode writes no u and keeps the pair.</summary>
    public void ChunkUs(uint start, uint n, Span<float> us, ref float capU0, ref float capU1)
    {
        uint mode = Bits >> 24;
        if (mode == 0)
        {
            for (uint k = 0; k < n; k++) us[(int)k] = 0f;
            capU0 = 0f;
            capU1 = 1f;
        }
        else if (mode == 1 || mode == 2)
        {
            for (uint k = 0; k < n; k++) us[(int)k] = EnbX87.MulU32(k + start, TextureTileFactor);
            capU0 = 0f;
            capU1 = mode == 2 ? 1f : 0f;
        }
    }

    /// <summary>009BEB20's per-point frame loop (009BF3EB..009BFA2B), for i = 1 .. n - 1 over the line-space
    /// points p (the camera at the origin): d = p[i] - p[i-1], |d|^2 = (dz*dz + dx*dx) + dy*dy, scaled by 00447C40
    /// unless 0 or unordered (TEST AH,0x40); t = -(((dy*p0.y) + p0.x*dx) + dz*p0.z), q = t*d + p0; c1 = q x d (qz*dy -
    /// qy*dz, qx*dz - qz*dx, qy*dx - qx*dy) normalised; h = +8 * 0.5f; A = c1*h + p0, B = c1*(-h) + p0; c2 = A x d, c3
    /// = B x d (the same component form), each normalised. From i = 2: n1 = p[i-2] x p0 and n2 = p0 x p1 normalised,
    /// and ((n2z*n1z) + n2y*n1y) + n2x*n1x below 0 or unordered (FCOMP, TEST AH,0x1) toggles the running flip and marks
    /// the point (the +0x34 byte of both of its records), else clears the mark. While the flip is on, side A = -c3 and
    /// side B = -c2, else side A = c2 and side B = c3. Entry 0 is left for the end records.</summary>
    public void BuildSegmentFrames(ReadOnlySpan<Vector3> p, int n, Span<Vector3> dir, Span<Vector3> sideA, Span<Vector3> sideB,
        Span<bool> marked)
    {
        float h = Width * 0.5f;
        float nh = -h;
        bool flip = false;
        for (int i = 1; i < n; i++)
        {
            Vector3 p0 = p[i - 1], p1 = p[i];
            float dx = p1.X - p0.X, dy = p1.Y - p0.Y, dz = p1.Z - p0.Z;
            float len = ((dz * dz) + (dx * dx)) + (dy * dy);
            if (!(len == 0f || float.IsNaN(len)))
            {
                float k = EnbCollisionMath.InvSqrt(len);
                dx = k * dx;
                dy = k * dy;
                dz = k * dz;
            }
            float t = -(((dy * p0.Y) + (p0.X * dx)) + (dz * p0.Z));
            float qz = (t * dz) + p0.Z;
            float qy = (t * dy) + p0.Y;
            float qx = (t * dx) + p0.X;
            float c1x = (qz * dy) - (qy * dz);
            float c1y = (qx * dz) - (qz * dx);
            float c1z = (qy * dx) - (qx * dy);
            Normalise(ref c1x, ref c1y, ref c1z);
            float az = (c1z * h) + p0.Z, ay = (c1y * h) + p0.Y, ax = (c1x * h) + p0.X;
            float bx = (c1x * nh) + p0.X, by = (c1y * nh) + p0.Y, bz = (c1z * nh) + p0.Z;
            float c2x = (ay * dz) - (az * dy);
            float c2y = (az * dx) - (ax * dz);
            float c2z = (ax * dy) - (ay * dx);
            Normalise(ref c2x, ref c2y, ref c2z);
            float c3x = (bz * dy) - (by * dz);
            float c3y = (bx * dz) - (bz * dx);
            float c3z = (by * dx) - (bx * dy);
            Normalise(ref c3x, ref c3y, ref c3z);
            if (i > 1)
            {
                Vector3 pm = p[i - 2];
                float n1x = (p0.Z * pm.Y) - (p0.Y * pm.Z);
                float n1y = (p0.X * pm.Z) - (p0.Z * pm.X);
                float n1z = (p0.Y * pm.X) - (p0.X * pm.Y);
                Normalise(ref n1x, ref n1y, ref n1z);
                float n2x = (p1.Z * p0.Y) - (p1.Y * p0.Z);
                float n2y = (p1.X * p0.Z) - (p1.Z * p0.X);
                float n2z = (p1.Y * p0.X) - (p0.Y * p1.X);
                Normalise(ref n2x, ref n2y, ref n2z);
                float dot = ((n2z * n1z) + (n2y * n1y)) + (n2x * n1x);
                if (!(dot >= 0f))
                {
                    flip = !flip;
                    marked[i] = true;
                }
                else marked[i] = false;
            }
            dir[i] = new Vector3(dx, dy, dz);
            if (flip)
            {
                sideA[i] = new Vector3(-c3x, -c3y, -c3z);
                sideB[i] = new Vector3(-c2x, -c2y, -c2z);
            }
            else
            {
                sideA[i] = new Vector3(c2x, c2y, c2z);
                sideB[i] = new Vector3(c3x, c3y, c3z);
            }
        }
    }

    /// <summary>009BEB20's end records and joins (009BFA2B..009C0BC2), over the line-space points p[0..n-1],
    /// their u and colours (009C2390's outputs) and the frames of <see cref="BuildSegmentFrames"/>. Pair k (records A /
    /// B at k * 0x70 and k * 0x70 + 0x38) holds point k - 1. Pair 0: +0 / +4 = 0, normal (1, 0, 0), the rest 0, +0x34 =
    /// 1, +0x35 = 0 (both records). Pair 1 (p[0]) and pair n (p[n-1]): +0 = 1, +4 = 1 / n, the point, u, colour, +0x34 =
    /// 1, +0x35 = 0; the end normals: t = the point along the side vector of frame 1 (A: ((sz*pz) + sy*py) + sx*px, B
    /// the same) / frame n - 1 (A: ((sx*px) + py*sy) + pz*sz, B: ((sz*pz) + sy*py) + px*sx), normal = the point - t *
    /// side, normalised ((x*x + y*y) + z*z); d = p[1] - p[0] / p[n-1] - p[n-2] normalised the same way; c = B x A (bz*ay
    /// - by*az, bx*az - bz*ax, by*ax - bx*ay) normalised, negated unless ((cz*dz) + cy*dy) + cx*dx is above 0 (TEST
    /// AH,0x41); the start writes c to frame 0 (direction and both sides) and to frame 1's direction, the end to frame n
    /// (all three). Joins k = 2 .. n - 1 (point k - 1, between frames k - 1 and k): +0 = 1, +4 = k, the point, u,
    /// colour; +0x34 keeps the frame loop's mark. Record A from the side A vectors a0 / a1: dot = ((a1x*a0x) + a0z*a1z)
    /// + a0y*a1y; |dot| below 0.9f (double 00B14470, or unordered): normal = a0 x a1 (a0y*a1z - a0z*a1y, a0z*a1x -
    /// a1z*a0x, a1y*a0x - a0y*a1x) normalised, negated when ((py*ny) + px*nx) + pz*nz is below 0 or unordered, +0x35 =
    /// 0; else v = a0 + a1 (dot above 0) or a0 - a1, normalised, t = ((vz*pz) + vy*py) + vx*px, normal = p - t * v
    /// normalised, +0x35 = 1. Record B the same from the side B vectors with dot = ((b0x*b1x) + b0y*b1y) + b0z*b1z and t
    /// = ((vx*px) + vz*pz) + vy*py. Then c = B x A normalised, and frame k's direction becomes c when ((cz*dz) + cy*dy)
    /// + cx*dx (d = frame k's direction) is above 0, else -c.</summary>
    public void BuildRecords(ReadOnlySpan<Vector3> p, ReadOnlySpan<float> us, ReadOnlySpan<Vector4> colours, int n, Span<Vector3> dir,
        Span<Vector3> sideA, Span<Vector3> sideB, ReadOnlySpan<bool> marked, Span<EnbSegLineRecord> recA, Span<EnbSegLineRecord> recB)
    {
        var sentinel = new EnbSegLineRecord { Normal = new Vector3(1f, 0f, 0f), Flag34 = 1 };
        recA[0] = sentinel;
        recB[0] = sentinel;
        for (int k = 2; k < n; k++)
        {
            byte m = marked[k] ? (byte)1 : (byte)0;
            recA[k].Flag34 = m;
            recB[k].Flag34 = m;
        }

        // The start (pair 1).
        Vector3 p0 = p[0];
        recA[1] = EndRecord(1, p0, us[0], colours[0]);
        recB[1] = EndRecord(1, p0, us[0], colours[0]);
        Vector3 s = sideA[1];
        float t = ((s.Z * p0.Z) + (s.Y * p0.Y)) + (s.X * p0.X);
        float ax = p0.X - (t * s.X), ay = p0.Y - (s.Y * t), az = p0.Z - (s.Z * t);
        NormaliseXyz(ref ax, ref ay, ref az);
        recA[1].Normal = new Vector3(ax, ay, az);
        s = sideB[1];
        t = ((s.Z * p0.Z) + (s.Y * p0.Y)) + (s.X * p0.X);
        float bx = p0.X - (t * s.X), by = p0.Y - (s.Y * t), bz = p0.Z - (s.Z * t);
        NormaliseXyz(ref bx, ref by, ref bz);
        recB[1].Normal = new Vector3(bx, by, bz);
        Vector3 c = CapNormal(ax, ay, az, bx, by, bz, p[1], p0);
        dir[0] = c;
        sideA[0] = c;
        sideB[0] = c;
        dir[1] = c;

        // The end (pair n).
        Vector3 pe = p[n - 1];
        recA[n] = EndRecord(n, pe, us[n - 1], colours[n - 1]);
        recB[n] = EndRecord(n, pe, us[n - 1], colours[n - 1]);
        s = sideA[n - 1];
        t = ((s.X * pe.X) + (pe.Y * s.Y)) + (pe.Z * s.Z);
        ax = pe.X - (t * s.X); ay = pe.Y - (t * s.Y); az = pe.Z - (t * s.Z);
        NormaliseXyz(ref ax, ref ay, ref az);
        recA[n].Normal = new Vector3(ax, ay, az);
        s = sideB[n - 1];
        t = ((s.Z * pe.Z) + (s.Y * pe.Y)) + (pe.X * s.X);
        bx = pe.X - (t * s.X); by = pe.Y - (t * s.Y); bz = pe.Z - (t * s.Z);
        NormaliseXyz(ref bx, ref by, ref bz);
        recB[n].Normal = new Vector3(bx, by, bz);
        c = CapNormal(ax, ay, az, bx, by, bz, pe, p[n - 2 < 0 ? 0 : n - 2]);
        dir[n] = c;
        sideA[n] = c;
        sideB[n] = c;

        // The joins.
        for (int k = 2; k < n; k++)
        {
            Vector3 pt = p[k - 1];
            byte mark = recA[k].Flag34;
            recA[k] = new EnbSegLineRecord { Live = 1, Index = k, Point = pt, U = us[k - 1], Colour = colours[k - 1], Flag34 = mark };
            recB[k] = new EnbSegLineRecord { Live = 1, Index = k, Point = pt, U = us[k - 1], Colour = colours[k - 1], Flag34 = recB[k].Flag34 };

            Vector3 a0 = sideA[k - 1], a1 = sideA[k];
            float dot = ((a1.X * a0.X) + (a0.Z * a1.Z)) + (a0.Y * a1.Y);
            if (!(MathF.Abs(dot) >= JoinParallel))
            {
                ax = (a0.Y * a1.Z) - (a0.Z * a1.Y);
                ay = (a0.Z * a1.X) - (a1.Z * a0.X);
                az = (a1.Y * a0.X) - (a0.Y * a1.X);
                Normalise(ref ax, ref ay, ref az);
                float f = ((pt.Y * ay) + (pt.X * ax)) + (pt.Z * az);
                if (!(f >= 0f)) { ax = -ax; ay = -ay; az = -az; }
                recA[k].Flag35 = 0;
            }
            else
            {
                float vz, vy, vx;
                if (dot > 0f) { vz = a0.Z + a1.Z; vy = a0.Y + a1.Y; vx = a0.X + a1.X; }
                else { vz = a0.Z - a1.Z; vy = a0.Y - a1.Y; vx = a0.X - a1.X; }
                Normalise(ref vx, ref vy, ref vz);
                float tv = ((vz * pt.Z) + (vy * pt.Y)) + (vx * pt.X);
                az = pt.Z - (vz * tv);
                ay = pt.Y - (vy * tv);
                ax = pt.X - (tv * vx);
                Normalise(ref ax, ref ay, ref az);
                recA[k].Flag35 = 1;
            }
            recA[k].Normal = new Vector3(ax, ay, az);

            Vector3 b0 = sideB[k - 1], b1 = sideB[k];
            dot = ((b0.X * b1.X) + (b0.Y * b1.Y)) + (b0.Z * b1.Z);
            if (!(MathF.Abs(dot) >= JoinParallel))
            {
                bx = (b0.Y * b1.Z) - (b0.Z * b1.Y);
                by = (b0.Z * b1.X) - (b1.Z * b0.X);
                bz = (b1.Y * b0.X) - (b0.Y * b1.X);
                Normalise(ref bx, ref by, ref bz);
                float f = ((by * pt.Y) + (bx * pt.X)) + (bz * pt.Z);
                if (!(f >= 0f)) { bx = -bx; by = -by; bz = -bz; }
                recB[k].Flag35 = 0;
            }
            else
            {
                float vz, vy, vx;
                if (dot > 0f) { vz = b0.Z + b1.Z; vy = b0.Y + b1.Y; vx = b1.X + b0.X; }
                else { vz = b0.Z - b1.Z; vy = b0.Y - b1.Y; vx = b0.X - b1.X; }
                Normalise(ref vx, ref vy, ref vz);
                float tv = ((vx * pt.X) + (vz * pt.Z)) + (vy * pt.Y);
                bz = pt.Z - (vz * tv);
                by = pt.Y - (tv * vy);
                bx = pt.X - (tv * vx);
                Normalise(ref bx, ref by, ref bz);
                recB[k].Flag35 = 1;
            }
            recB[k].Normal = new Vector3(bx, by, bz);

            float cx = (bz * ay) - (by * az);
            float cy = (bx * az) - (bz * ax);
            float cz = (by * ax) - (bx * ay);
            Normalise(ref cx, ref cy, ref cz);
            Vector3 d = dir[k];
            float side = ((cz * d.Z) + (cy * d.Y)) + (cx * d.X);
            dir[k] = side > 0f ? new Vector3(cx, cy, cz) : new Vector3(-cx, -cy, -cz);
        }
    }

    /// <summary>009BEB20's intersection merge (009C0BC2..009C149A): with +0x40 bit 0, per side (A with the side A
    /// vectors, then B with side B) the records 1 .. counts[side] (the two counts start at n) are compacted in place,
    /// and the whole pass repeats while any pair merged. Per side: j = w = 1; when 1 &lt; count, for cur = j, next = j +
    /// 1, with fc = frame[cur's +4] (taken once per cur), fn = frame[next's +4] and fp = frame[the +4 of slot w - 1]:
    /// the pair merges when (next's +0x34 is 0, ((nz*dz) + ny*dy) + nx*dx above 0 for cur's normal n and fn's direction
    /// d, and ((nz*sz) + ny*sy) + sx*nx above 0 for fn's side s) or (cur's +0x34 is 0, ((-dy*my) + -dz*mz) + -dx*mx
    /// above 0 for next's normal m and fc's direction, and ((mz*sz) + my*sy) + mx*sx above 0 for fp's side). The merge:
    /// w = (1.0f 00AE7240 / (cur's +0 + next's +0), FILD qword) * cur's +0 (FIMUL), and the point, u and colour become w
    /// * cur + w * next (the same weight on both, as retail); from the sides s0 = fp's and s1 = fn's: dot = ((s1z*s0z) +
    /// s1y*s0y) + s0x*s1x; |dot| below 0.9f (or unordered): normal = (s1z*s0y - s0z*s1y, s1x*s0z - s0x*s1z, s0x*s1y -
    /// s1x*s0y) normalised, negated when ((nz*pz) + ny*py) + nx*px is below 0 or unordered, +0x35 = 0; else v = s0 +/-
    /// s1 (by the sign of dot) normalised and +0x35 = 1, with the normal either (cur's +0x35 set) o - t * v for t =
    /// ((vz*oz) + vx*ox) + vy*oy, normalised by ((x*x + z*z) + y*y), where o is the frame slot EBP-0x18 (the previous
    /// candidate normal: <paramref name="lastNormal"/>; never written before the first candidate of a Render, so (0, 0,
    /// 0) then), or v x fc's side (vz*sy - vy*sz, vx*sz - vz*sx, vy*sx - vx*sy) normalised. Every candidate normal is
    /// left in that slot. With +0x24 above 0, the merge is dropped when cur's or next's point lies farther than (+8 *
    /// 0.5f * +0x24) from the plane (((rx*rx) + ry*ry) + rz*rz above the square, r = p - (((nz*pz) + ny*py) + nx*px) *
    /// n). A merge writes cur's normal, +0x35, point, u, colour, +0 = the sum, +4 = next's +4, +0x34 = cur's or next's,
    /// decrements the side's count, and moves next on (j + 1); at j = the pass's first count cur is done. A finished cur
    /// is copied to slot w (+0..+0x34 without +0x35), and j and w step on while j is below that count; when j ends on
    /// it, slot j is copied to w the same way.</summary>
    public void MergeRecords(Span<EnbSegLineRecord> recA, Span<EnbSegLineRecord> recB, Span<int> counts, ReadOnlySpan<Vector3> dir,
        ReadOnlySpan<Vector3> sideA, ReadOnlySpan<Vector3> sideB, ref Vector3 lastNormal)
    {
        if ((Bits & 1) == 0) return;
        float h = Width * 0.5f;
        bool merged;
        do
        {
            merged = false;
            for (int side = 0; side < 2; side++)
            {
                Span<EnbSegLineRecord> rec = side == 0 ? recA : recB;
                ReadOnlySpan<Vector3> sd = side == 0 ? sideA : sideB;
                uint count0 = (uint)counts[side];
                int j = 1, w = 1;
                if (1 < count0)
                {
                    while (true)
                    {
                        int cur = j, nx = j + 1;
                        int fc = rec[cur].Index;
                        int fp = rec[w - 1].Index;
                        while (true)
                        {
                            int fn = rec[nx].Index;
                            Vector3 n = rec[cur].Normal, m = rec[nx].Normal;
                            bool ok = false;
                            if (rec[nx].Flag34 == 0)
                            {
                                Vector3 d = dir[fn], s = sd[fn];
                                if (((n.Z * d.Z) + (n.Y * d.Y)) + (n.X * d.X) > 0f
                                    && ((n.Z * s.Z) + (n.Y * s.Y)) + (s.X * n.X) > 0f) ok = true;
                            }
                            if (!ok && rec[cur].Flag34 == 0)
                            {
                                Vector3 d = dir[fc], s = sd[fp];
                                if (((-d.Y * m.Y) + (-d.Z * m.Z)) + (-d.X * m.X) > 0f
                                    && ((m.Z * s.Z) + (m.Y * s.Y)) + (m.X * s.X) > 0f) ok = true;
                            }
                            if (!ok) break;

                            EnbSegLineRecord c = rec[cur], x = rec[nx];
                            uint sum = (uint)(x.Live + c.Live);
                            float wt = (1f / (float)sum) * (float)c.Live;
                            var mp = new Vector3((wt * c.Point.X) + (wt * x.Point.X), (wt * x.Point.Y) + (wt * c.Point.Y),
                                (wt * x.Point.Z) + (wt * c.Point.Z));
                            float mu = (wt * x.U) + (wt * c.U);
                            var mc = new Vector4((wt * c.Colour.X) + (wt * x.Colour.X), (wt * c.Colour.Y) + (wt * x.Colour.Y),
                                (wt * c.Colour.Z) + (wt * x.Colour.Z), (wt * c.Colour.W) + (wt * x.Colour.W));

                            Vector3 s0 = sd[fp], s1 = sd[fn];
                            float dot = ((s1.Z * s0.Z) + (s1.Y * s0.Y)) + (s0.X * s1.X);
                            float ox, oy, oz;
                            byte par;
                            if (!(MathF.Abs(dot) >= JoinParallel))
                            {
                                ox = (s1.Z * s0.Y) - (s0.Z * s1.Y);
                                oy = (s1.X * s0.Z) - (s0.X * s1.Z);
                                oz = (s0.X * s1.Y) - (s1.X * s0.Y);
                                Normalise(ref ox, ref oy, ref oz);
                                float fd = ((oz * mp.Z) + (oy * mp.Y)) + (ox * mp.X);
                                if (!(fd >= 0f)) { ox = -ox; oy = -oy; oz = -oz; }
                                par = 0;
                            }
                            else
                            {
                                float vz, vy, vx;
                                if (dot > 0f) { vz = s0.Z + s1.Z; vy = s0.Y + s1.Y; vx = s0.X + s1.X; }
                                else { vz = s0.Z - s1.Z; vy = s0.Y - s1.Y; vx = s0.X - s1.X; }
                                Normalise(ref vx, ref vy, ref vz);
                                if (c.Flag35 != 0)
                                {
                                    Vector3 o = lastNormal;
                                    float t = ((vz * o.Z) + (vx * o.X)) + (vy * o.Y);
                                    ox = o.X - (t * vx);
                                    oy = o.Y - (t * vy);
                                    oz = o.Z - (vz * t);
                                    NormaliseXzy(ref ox, ref oy, ref oz);
                                }
                                else
                                {
                                    Vector3 s = sd[fc];
                                    ox = (vz * s.Y) - (vy * s.Z);
                                    oy = (vx * s.Z) - (vz * s.X);
                                    oz = (vy * s.X) - (vx * s.Y);
                                    Normalise(ref ox, ref oy, ref oz);
                                }
                                par = 1;
                            }
                            lastNormal = new Vector3(ox, oy, oz);

                            if (MergeAbortFactor > 0f)
                            {
                                float hf = h * MergeAbortFactor;
                                float lim = hf * hf;
                                if (OffPlane(c.Point, ox, oy, oz) > lim || OffPlane(x.Point, ox, oy, oz) > lim) break;
                            }

                            merged = true;
                            rec[cur].Normal = new Vector3(ox, oy, oz);
                            rec[cur].Flag35 = par;
                            rec[cur].Point = mp;
                            rec[cur].U = mu;
                            rec[cur].Colour = mc;
                            rec[cur].Live = (int)sum;
                            rec[cur].Index = x.Index;
                            rec[cur].Flag34 = c.Flag34 != 0 || x.Flag34 != 0 ? (byte)1 : (byte)0;
                            counts[side]--;
                            j++;
                            nx = j + 1;
                            if (j == count0) break;
                        }
                        CopyKeepFlag35(rec, cur, w);
                        j++;
                        w++;
                        if (!((uint)j < count0)) break;
                    }
                }
                if (j == count0) CopyKeepFlag35(rec, j, w);
            }
        }
        while (merged);
    }

    /// <summary>009BEB20's strip build (009C149A..009C1E6E): the vertex block (counts[0] + counts[1]) * 0x18 bytes (AllocateMemory 0041066D,
    /// <paramref name="verts"/>) and the 16-bit triangle list on the stack (EBP-0x6D4C, 768 words). Each vertex is the normal n of its entry,
    /// times t = n. p for the chunk's subdivided point p (not the entry's point), the record colour chop-packed (FLDCW 0xC00, ARGB of 255 *
    /// colour), +0x10 the cap u of its side plus the UV offset u (<paramref name="capU0"/> for A, <paramref name="capU1"/> for B) and +0x14
    /// the UV offset v plus the entry's u. Vertices 0 / 1: entries A1 / B1 at p[0] (t = ((nz*pz) + ny*py) + nx*px for A, ((nz*pz) + nx*px) +
    /// ny*py for B). Then m = min(A1 +0, B1 +0) - 1, remA = A1 +0 - m, remB = B1 +0 - m, last A = 0, last B = 1, v = 2, and per step (t =
    /// ((py*ny) + pz*nz) + nx*px with p = p[m]): remA 1 and remB 1: triangles (last A, last B, v) and (last B, v + 1, v), both sides move to
    /// their next entry (rem = its +0), m + 1, A at v and B at v + 1; remA above 1: triangle (last A, last B, v), remA - 1, B moves on (remB
    /// = its +0), m + 1, B at v; otherwise: the same with the sides swapped (remB - 1, A moves on). Then k = min(remA, remB) - 1 comes off
    /// both and goes onto m (unsigned, as retail). The walk ends once (A's pair index reached counts[0] and remA is 1) or (B's reached
    /// counts[1] and remB is 1), checked after each step.</summary>
    public void BuildStrip(ReadOnlySpan<Vector3> p, ReadOnlySpan<EnbSegLineRecord> recA, ReadOnlySpan<EnbSegLineRecord> recB,
        ReadOnlySpan<int> counts, float capU0, float capU1, Vector2 uvOffset, Span<EnbSegLineVertex> verts, Span<ushort> indices,
        out int vertexCount, out int triangleCount)
    {
        uint countA = (uint)counts[0], countB = (uint)counts[1];
        float capA = capU0 + uvOffset.X;
        float capB = capU1 + uvOffset.X;
        EnbSegLineRecord a = recA[1], b = recB[1];
        Vector3 p0 = p[0];
        float t = ((a.Normal.Z * p0.Z) + (a.Normal.Y * p0.Y)) + (a.Normal.X * p0.X);
        verts[0] = StripVertex(a, t, capA, uvOffset.Y);
        t = ((b.Normal.Z * p0.Z) + (b.Normal.X * p0.X)) + (b.Normal.Y * p0.Y);
        verts[1] = StripVertex(b, t, capB, uvOffset.Y);

        int lastA = 0, lastB = 1, v = 2, ai = 1, bi = 1;
        int tri = 0, w = 0;
        uint la = (uint)a.Live, lb = (uint)b.Live;
        uint m = (la < lb ? la : lb) - 1;
        uint remA = la - m, remB = lb - m;
        while (true)
        {
            indices[w++] = (ushort)lastA;
            indices[w++] = (ushort)lastB;
            indices[w++] = (ushort)v;
            tri++;
            if (remA == 1 && remB == 1)
            {
                indices[w++] = (ushort)lastB;
                indices[w++] = (ushort)(v + 1);
                indices[w++] = (ushort)v;
                tri++;
                ai++;
                bi++;
                remA = (uint)recA[ai].Live;
                remB = (uint)recB[bi].Live;
                m++;
                lastA = v;
                lastB = v + 1;
                verts[v] = StripVertex(recA[ai], LoopT(recA[ai].Normal, p[(int)m]), capA, uvOffset.Y);
                verts[v + 1] = StripVertex(recB[bi], LoopT(recB[bi].Normal, p[(int)m]), capB, uvOffset.Y);
                v += 2;
            }
            else if (remA > 1)
            {
                remA--;
                bi++;
                remB = (uint)recB[bi].Live;
                m++;
                lastB = v;
                verts[v] = StripVertex(recB[bi], LoopT(recB[bi].Normal, p[(int)m]), capB, uvOffset.Y);
                v++;
            }
            else
            {
                remB--;
                ai++;
                remA = (uint)recA[ai].Live;
                m++;
                lastA = v;
                verts[v] = StripVertex(recA[ai], LoopT(recA[ai].Normal, p[(int)m]), capA, uvOffset.Y);
                v++;
            }
            uint k = (remA < remB ? remA : remB) - 1;
            remB -= k;
            remA -= k;
            m += k;
            if ((uint)ai >= countA && remA == 1) break;
            if ((uint)bi >= countB && remB == 1) break;
        }
        vertexCount = v;
        triangleCount = tri;
    }

    /// <summary>009BEB20's subdivision buffers (the chunk's line-space points EBP-0x2E6C, u EBP-0x7FC, and 009C2390's
    /// points, u and colours): 0x81 entries each on retail's stack.</summary>
    public const int ChunkCapacity = 0x81;

    /// <summary>SegLineRendererClass Render 009BEB20(rinfo, transform, count, points, sphere, colours) (RET 0x18; rinfo is
    /// not read). The view cache (or the identity with dirty 0x80000) saved; the world cache and then the view cache set to
    /// the identity inline (dirty 1 on and 0x40000 off, then 2 on and 0x80000 off); <see cref="AdvanceUVOffset"/> with
    /// BFAE3C; <see cref="ChunkPointCount"/>; the line-space 3x4 L of <see cref="LineSpace"/>. Chunks from start 0 while
    /// start is below count - 1 (unsigned), the next start = start + chunk - 1 (neighbouring chunks share an end point): n =
    /// min(count - start, chunk); the points from start through L (008D3260, <see cref="EnbMeshDeform.Transform3x4"/>); <see
    /// cref="ChunkUs"/>; 009C2390 (<see cref="Subdivide"/>) with the colours from start; <see cref="BuildSegmentFrames"/>;
    /// <see cref="BuildRecords"/>; both counts = the subdivided count; <see cref="MergeRecords"/> (its slot EBP-0x18 unset
    /// at the start of the Render and carried across the chunks); <see cref="BuildStrip"/>; <see cref="DrawChunk"/>. The
    /// buffers are retail's stack arrays, which persist across the chunks; the vertex block of each chunk is
    /// AllocateMemory's (0041066D) and freed after its draw. Last the saved view written back (dirty 0x80000 off, 2 on). As
    /// retail: a mapping mode above 2 writes no u (009C2390 reads the buffer EBP-0x7FC as the previous chunk left it, 0
    /// before any); no colours with a chunk past the first reads through the null (retail hands 009C2390 the address start *
    /// 16 and faults); a chunk of one point (+0x1C &amp; 31 at least 8) with count above 1 never advances the start (retail
    /// loops forever).</summary>
    public unsafe void Render(in EnbMatrix3D transform, uint count, ReadOnlySpan<Vector3> points, in EnbSphereClass sphere,
        ReadOnlySpan<Vector4> colours)
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        Matrix4x4 savedView = (dx8.Dirty & EnbDX8DirtyMask.ViewIdentity) != 0 ? Matrix4x4.Identity : dx8.View;
        dx8.SetWorldTransform(Matrix4x4.Identity);
        dx8.SetViewTransform(Matrix4x4.Identity);
        Vector2 uvOffset = AdvanceUVOffset(dx8.TextureClock, out float capU0, out float capU1);
        uint chunk = ChunkPointCount(count);
        EnbMatrix3D lineSpace = LineSpace(savedView, transform);

        Span<Vector3> linePoints = stackalloc Vector3[ChunkCapacity];
        Span<float> us = stackalloc float[ChunkCapacity];
        Span<Vector3> outPoints = stackalloc Vector3[ChunkCapacity];
        Span<float> outUs = stackalloc float[ChunkCapacity];
        Span<Vector4> outColours = stackalloc Vector4[ChunkCapacity];
        Span<Vector3> dir = stackalloc Vector3[MaxStripPoints];
        Span<Vector3> sideA = stackalloc Vector3[MaxStripPoints];
        Span<Vector3> sideB = stackalloc Vector3[MaxStripPoints];
        Span<bool> marked = stackalloc bool[MaxStripPoints];
        Span<EnbSegLineRecord> recA = stackalloc EnbSegLineRecord[MaxStripPoints];
        Span<EnbSegLineRecord> recB = stackalloc EnbSegLineRecord[MaxStripPoints];
        Span<ushort> indices = stackalloc ushort[0x300];
        Span<int> counts = stackalloc int[2];
        Vector3 lastNormal = default; // EBP-0x18: 0 until the first candidate

        uint last = count - 1;
        for (uint start = 0; start < last; start = start + chunk - 1)
        {
            uint n = count - start;
            if (n >= chunk) n = chunk;
            EnbMeshDeform.Transform3x4(linePoints, points.Slice((int)start, (int)n), lineSpace, (int)n);
            ChunkUs(start, n, us, ref capU0, ref capU1);
            var chunkColours = start != 0 ? colours[(int)start..] : colours;
            Subdivide((int)n, linePoints, us, out int sub, outPoints, outUs, chunkColours, outColours);
            BuildSegmentFrames(outPoints, sub, dir, sideA, sideB, marked);
            BuildRecords(outPoints, outUs, outColours, sub, dir, sideA, sideB, marked, recA, recB);
            counts[0] = sub;
            counts[1] = sub;
            MergeRecords(recA, recB, counts, dir, sideA, sideB, ref lastNormal);
            int vertices = counts[0] + counts[1];
            var block = (EnbSegLineVertex*)EnbRetailHeap.AllocateMemory((uint)(vertices * sizeof(EnbSegLineVertex)));
            var verts = new Span<EnbSegLineVertex>(block, vertices);
            BuildStrip(outPoints, recA, recB, counts, capU0, capU1, uvOffset, verts, indices, out _, out int triangles);
            DrawChunk(dx8, verts, indices, triangles, sphere);
            EnbRetailHeap.FreeMemory(block);
        }
        dx8.SetViewTransform(savedView);
    }

    /// <summary>009BEB20's line-space 3x4 (009BEFDA..009BF1F8): V = the saved view as rows (row i = the D3D
    /// cache's column i), T the transform. Row 0: ((V02*T2j) + V01*T1j) + V00*T0j; rows 1 and 2: ((Vi0*T0j) + Vi1*T1j)
    /// + Vi2*T2j; the translation column then adds Vi3.</summary>
    public static EnbMatrix3D LineSpace(in Matrix4x4 view, in EnbMatrix3D t)
    {
        float v00 = view.M11, v01 = view.M21, v02 = view.M31, v03 = view.M41;
        float v10 = view.M12, v11 = view.M22, v12 = view.M32, v13 = view.M42;
        float v20 = view.M13, v21 = view.M23, v22 = view.M33, v23 = view.M43;
        return new EnbMatrix3D
        {
            M11 = ((v02 * t.M31) + (v01 * t.M21)) + (v00 * t.M11),
            M12 = ((v02 * t.M32) + (v01 * t.M22)) + (v00 * t.M12),
            M13 = ((v02 * t.M33) + (v01 * t.M23)) + (v00 * t.M13),
            M14 = (((v02 * t.M34) + (v01 * t.M24)) + (v00 * t.M14)) + v03,
            M21 = ((v10 * t.M11) + (v11 * t.M21)) + (v12 * t.M31),
            M22 = ((v10 * t.M12) + (v11 * t.M22)) + (v12 * t.M32),
            M23 = ((v10 * t.M13) + (v11 * t.M23)) + (v12 * t.M33),
            M24 = (((v10 * t.M14) + (v11 * t.M24)) + (v12 * t.M34)) + v13,
            M31 = ((v20 * t.M11) + (v21 * t.M21)) + (v22 * t.M31),
            M32 = ((v20 * t.M12) + (v21 * t.M22)) + (v22 * t.M32),
            M33 = ((v20 * t.M13) + (v21 * t.M23)) + (v22 * t.M33),
            M34 = (((v20 * t.M14) + (v21 * t.M24)) + (v22 * t.M34)) + v23,
        };
    }

    /// <summary>009BEB20's draw of one chunk (009C1E6E..009C21ED). Sorting = not +0x40 bit 2, the shader's 0xE0 bits and not
    /// 0x40000 (no triangle-sorting test here; 00982C50 makes its own). The shader is a local copy: +4 without 0x80000, 0x1800 off
    /// and 0x400 on (retail's other arm, 0x1C00 off, needs the packed colour of +0xC..+0x18 both 0xFFFFFFFF and 0, so it is never
    /// taken and the pack has no effect), 0x10000 with a texture and without one off; the material preset 0 (00930F60(0)). A
    /// dynamic VB (type 2 + sorting, FVF 0x252, counts[0] + counts[1] vertices) filled with the position, the colour and the two
    /// texture coordinates of each vertex (the normal not written); a dynamic IB (same type, triangles * 3) from the triangle
    /// list; 00924FF0(ib, 0), 00924F60(vb); the material, stage 0's texture (+0) and the shader set; EnbDX8DrawTriangleList
    /// 00925460(0, triangles, 0, vertices) or, sorting, 00982C50(sphere, 0, triangles, 0, vertices); the material's reference
    /// released; the IB then the VB retired. Retail frees the vertex block (00412B7A) before it retires the two; here <see
    /// cref="Render"/> frees it after them.</summary>
    public void DrawChunk(EnbDX8Wrapper dx8, ReadOnlySpan<EnbSegLineVertex> verts, ReadOnlySpan<ushort> indices, int triangles, in EnbSphereClass sphere)
    {
        bool sorting = (Bits & 4) == 0 && (Shader & 0xE0) != 0 && (Shader & 0x40000) == 0;
        uint shader = (Shader & 0xFFF7E7FFu) | 0x400u;
        var material = EnbVertexMaterialPresets.Get(0);
        shader = Texture is not null ? shader | 0x10000u : shader & 0xFFFEFFFFu;
        int type = (sorting ? 1 : 0) + 2;
        int vertices = verts.Length;
        var vb = new EnbDynamicVBAccess(dx8, type, 0x252, (ushort)vertices);
        FillVertices(vb.Lock(), verts);
        vb.Unlock();
        var ib = new EnbDynamicIBAccess(dx8, type, (ushort)(triangles * 3));
        indices[..(triangles * 3)].CopyTo(ib.Lock());
        ib.Unlock();
        dx8.SetDynamicIndexBuffer(ib, 0);
        dx8.SetDynamicVertexBuffer(vb);
        dx8.SetMaterial(material);
        dx8.SetTexture(0, Texture);
        dx8.SetShader(shader);
        if (!sorting) dx8.DrawTriangleList(0, triangles, 0, vertices);
        else
            EnbWW3D.SortingRenderer!
                .InsertTriangles(dx8, EnbWW3D.MeshRenderer?.TriangleSorting ?? false, sphere, 0, triangles, 0, vertices);
        material.ReleaseRef();
        ib.Retire();
        vb.Retire();
    }

    /// <summary>009BEB20's VB fill (FVF 0x252, stride 0x2C): +0 the position, +0x18 the colour, +0x1C / +0x20 u and v.</summary>
    public static void FillVertices(Span<byte> dest, ReadOnlySpan<EnbSegLineVertex> verts)
    {
        const int Stride = EnbDynamicVBAccess.StagingStride;
        for (int i = 0; i < verts.Length; i++)
        {
            var at = dest.Slice(i * Stride, Stride);
            BinaryPrimitives.WriteSingleLittleEndian(at, verts[i].Position.X);
            BinaryPrimitives.WriteSingleLittleEndian(at[4..], verts[i].Position.Y);
            BinaryPrimitives.WriteSingleLittleEndian(at[8..], verts[i].Position.Z);
            BinaryPrimitives.WriteUInt32LittleEndian(at[0x18..], verts[i].Colour);
            BinaryPrimitives.WriteSingleLittleEndian(at[0x1C..], verts[i].U);
            BinaryPrimitives.WriteSingleLittleEndian(at[0x20..], verts[i].V);
        }
    }

    /// <summary>The strip walk's t = ((py*ny) + pz*nz) + nx*px.</summary>
    private static float LoopT(Vector3 n, Vector3 p) => ((p.Y * n.Y) + (p.Z * n.Z)) + (n.X * p.X);

    private static EnbSegLineVertex StripVertex(in EnbSegLineRecord r, float t, float cap, float offsetV) => new()
    {
        Position = new Vector3(t * r.Normal.X, t * r.Normal.Y, t * r.Normal.Z),
        Colour = EnbBoxRenderObjClass.PackColour(new Vector3(r.Colour.X, r.Colour.Y, r.Colour.Z), r.Colour.W),
        U = cap,
        V = offsetV + r.U,
    };

    /// <summary>The merge's plane distance: t = ((nz*pz) + ny*py) + nx*px, r = p - t * n, ((rx*rx) + ry*ry) +
    /// rz*rz.</summary>
    private static float OffPlane(Vector3 p, float nx, float ny, float nz)
    {
        float t = ((nz * p.Z) + (ny * p.Y)) + (nx * p.X);
        float rz = p.Z - (t * nz);
        float ry = p.Y - (t * ny);
        float rx = p.X - (t * nx);
        return ((rx * rx) + (ry * ry)) + (rz * rz);
    }

    /// <summary>The merge's copy of one slot (009C1383 / 009C1402): +0, +4, +0x14..+0x30, +8..+0x10 and the +0x34 byte;
    /// the +0x35 byte of the target stays.</summary>
    private static void CopyKeepFlag35(Span<EnbSegLineRecord> rec, int from, int to)
    {
        byte keep = rec[to].Flag35;
        rec[to] = rec[from];
        rec[to].Flag35 = keep;
    }

    /// <summary>009BEB20's merge normalisation: ((x*x + z*z) + y*y) equal to 0 or unordered keeps the vector, else
    /// each component times 00447C40 of it.</summary>
    private static void NormaliseXzy(ref float x, ref float y, ref float z)
    {
        float len = ((x * x) + (z * z)) + (y * y);
        if (len == 0f || float.IsNaN(len)) return;
        float k = EnbCollisionMath.InvSqrt(len);
        x = x * k;
        y = y * k;
        z = z * k;
    }

    /// <summary>The join threshold (double 00B14470 = (double)0.9f).</summary>
    private const float JoinParallel = 0.9f;

    private static EnbSegLineRecord EndRecord(int index, Vector3 point, float u, Vector4 colour) =>
        new() { Live = 1, Index = index, Point = point, U = u, Colour = colour, Flag34 = 1, Flag35 = 0 };

    /// <summary>The end normal: c = B x A normalised, d = <paramref name="to"/> - <paramref name="from"/> normalised
    /// ((x*x + y*y) + z*z), c negated unless ((cz*dz) + cy*dy) + cx*dx is above 0.</summary>
    private static Vector3 CapNormal(float ax, float ay, float az, float bx, float by, float bz, Vector3 to, Vector3 from)
    {
        float dz = to.Z - from.Z, dy = to.Y - from.Y, dx = to.X - from.X;
        NormaliseXyz(ref dx, ref dy, ref dz);
        float cx = (bz * ay) - (by * az);
        float cy = (bx * az) - (bz * ax);
        float cz = (by * ax) - (bx * ay);
        Normalise(ref cx, ref cy, ref cz);
        float dot = ((cz * dz) + (cy * dy)) + (cx * dx);
        return dot > 0f ? new Vector3(cx, cy, cz) : new Vector3(-cx, -cy, -cz);
    }

    /// <summary>009BEB20's end normalisation: ((x*x + y*y) + z*z) equal to 0 or unordered keeps the vector, else each
    /// component times 00447C40 of it.</summary>
    private static void NormaliseXyz(ref float x, ref float y, ref float z)
    {
        float len = ((x * x) + (y * y)) + (z * z);
        if (len == 0f || float.IsNaN(len)) return;
        float k = EnbCollisionMath.InvSqrt(len);
        x = x * k;
        y = y * k;
        z = z * k;
    }

    /// <summary>009BEB20's normalisation: ((y*y + z*z) + x*x) equal to 0 or unordered (TEST AH,0x40) keeps the vector,
    /// else each component times 00447C40 of it.</summary>
    private static void Normalise(ref float x, ref float y, ref float z)
    {
        float len = ((y * y) + (z * z)) + (x * x);
        if (len == 0f || float.IsNaN(len)) return;
        float k = EnbCollisionMath.InvSqrt(len);
        x = x * k;
        y = y * k;
        z = z * k;
    }

    /// <summary>+0xC..+0x18 as 009C2390 loads them (FLD / FSTP each).</summary>
    private Vector4 OwnColour() => new(Fld(Color.X), Fld(Color.Y), Fld(Color.Z), Fld(Opacity));

    private static float Fld(float v) => BitConverter.Int32BitsToSingle(EnbX87.FldFstp(BitConverter.SingleToInt32Bits(v)));
}

/// <summary>009BEB20's per-point stack record (0x38 bytes; two per point, A at k * 0x70 and B at k * 0x70 + 0x38
/// from EBP-0x674C, 0x104 in all; 009C2380 constructs nothing).</summary>
public struct EnbSegLineRecord
{
    /// <summary>+0x00: 1 for a live point, 0 in pair 0.</summary>
    public int Live;
    /// <summary>+0x04: the pair index (n for the end).</summary>
    public int Index;
    /// <summary>+0x08..+0x10: the plane normal.</summary>
    public Vector3 Normal;
    /// <summary>+0x14..+0x1C: the line-space point.</summary>
    public Vector3 Point;
    /// <summary>+0x20.</summary>
    public float U;
    /// <summary>+0x24..+0x30.</summary>
    public Vector4 Colour;
    /// <summary>+0x34: 1 at the ends and in pair 0, the frame loop's flip mark at a join.</summary>
    public byte Flag34;
    /// <summary>+0x35: 1 when the join took the near-parallel path.</summary>
    public byte Flag35;
}

/// <summary>009BEB20's strip vertex (0x18 bytes in the AllocateMemory block: +0 position, +0xC the packed colour, +0x10 /
/// +0x14 the texture coordinates).</summary>
public struct EnbSegLineVertex
{
    /// <summary>+0x00..+0x08.</summary>
    public Vector3 Position;
    /// <summary>+0x0C: ARGB.</summary>
    public uint Colour;
    /// <summary>+0x10.</summary>
    public float U;
    /// <summary>+0x14.</summary>
    public float V;
}

/// <summary>SegmentedLineClass (0xE8; vtables 00B121BC / 00B121A8 at +8 / 00B121A4 at +0x10; constructor 00968BF0):
/// +0x8C the subdivision level, +0x90 the screen size, +0x94 the point vector (DynamicVectorClass of Vector3, vtable 00B12040: +0x98
/// the array, +0x9C its size, +0xA0 the count), +0xA4 the renderer (<see cref="EnbSegLineRendererClass"/>).</summary>
public class EnbSegmentedLineClass : EnbRenderObjClass
{
    /// <summary>+0x8C.</summary>
    public uint SubdivisionLevel;
    /// <summary>+0x90: 0 from the constructor; <see cref="PrepareLod"/> writes it.</summary>
    public float ScreenSize;
    /// <summary>+0x94..+0xA0: SimpleDynVecClass&lt;Vector3&gt; (vtable 00B12040; vt+4 Resize 009637F0): +0x98 the block,
    /// +0x9C its size, +0xA0 the count; the block on the retail heap.</summary>
    public EnbHeapSimpleDynVec<Vector3> PointLocations;
    /// <summary>+0xA4..+0xE7.</summary>
    public readonly EnbSegLineRendererClass LineRenderer;

    /// <summary>00968BF0: the RenderObjClass base, +0x8C / +0x90 = 0, the empty point vector, the renderer 009BE7E0.</summary>
    public EnbSegmentedLineClass()
    {
        SubdivisionLevel = 0;
        ScreenSize = 0f;
        LineRenderer = new EnbSegLineRendererClass();
    }

    /// <summary>The body of Clone 009694E0 after RenderTransformBaseCtor (the base's own values: nothing of the source's
    /// RenderObjClass part is copied): +0x8C, +0x90, the point vector, +0x94 the vtable 00B12040, then 009BE830 copies the renderer
    /// +0xA4. Retail copies the vector's words +0x98 / +0x9C / +0xA0 as they are, so both lines free one block; here the clone gets
    /// a block of its own with the same capacity and points. Of the port's callers of Clone only the AttachEffect (006EC570) could
    /// meet a line, and no installed one does.</summary>
    private EnbSegmentedLineClass(EnbSegmentedLineClass source)
    {
        SubdivisionLevel = source.SubdivisionLevel;
        ScreenSize = source.ScreenSize;
        PointLocations.Resize(source.PointLocations.Capacity);
        PointLocations.Count = source.PointLocations.Count;
        source.PointLocations.Entries.CopyTo(PointLocations.Entries);
        LineRenderer = new EnbSegLineRendererClass(source.LineRenderer);
    }

    /// <summary>vt+0xC = 007B3E80 (thunk 00417B34): 0x1C.</summary>
    public override int GetClassId() => 0x1C;

    /// <summary>vt+8 = 009694E0 (Clone): AllocateMemory(0xE8) and the copy above (vtables 00B121BC / 00B121A8 /
    /// 00B121A4, this class's).</summary>
    public override EnbRenderObjClass Clone() => new EnbSegmentedLineClass(this);

    /// <summary>vt+0 = 00968C10 over the destructor 00968C50: the renderer's 009BE930 (its texture released), the point block
    /// freed, then the base.</summary>
    protected override void Destruct()
    {
        LineRenderer.ReleaseTexture();
        PointLocations.Free();
        base.Destruct();
    }

    /// <summary>vt+0x20 = 00969580: ((1 &lt;&lt; +0xC0) * (count - 1)) &lt;&lt; 1, two triangles for each piece.</summary>
    public override int GetNumPolys() => ((1 << (int)LineRenderer.Word1C) * (PointLocations.Count - 1)) << 1;

    /// <summary>vt+0x24 = 009695A0: nothing unless visible (vt+0x174). With triangle sorting (00BB9644) off the static-sort
    /// level 0093CE90 of the shader (+0xA8); admission on (00BFAE50) and a level -> 00919000 and return. With at least 2
    /// points (signed): the object sphere (vt+0xF8), then the renderer's 009BEB20(rinfo, +0x1C, count, points, sphere, no
    /// colours).</summary>
    public override void Render(ref EnbRenderInfoClass rinfo)
    {
        if (!IsNotHiddenAtAll()) return;
        int level = 0;
        if (!(EnbWW3D.MeshRenderer?.TriangleSorting ?? false)) level = EnbSphereRenderObjClass.StaticSortLevel(LineRenderer.Shader);
        if (EnbWW3D.StaticSortAdmissionEnabled && level != 0)
        {
            EnbWW3D.StaticSortList!.Add(this, (uint)level);
            return;
        }
        if (PointLocations.Count < 2) return;
        var sphere = new EnbSphereClass();
        GetObjectSphere(ref sphere);
        LineRenderer.Render(Transform, (uint)PointLocations.Count, PointLocations.Entries, sphere, default);
    }

    /// <summary>vt+0xF8 = 00969640: the object box (vt+0xFC); its centre, and the radius FSQRT((ey*ey + ez*ez) + ex*ex) of
    /// its extents.</summary>
    public override void GetObjectSphere(ref EnbSphereClass sphere)
    {
        var box = new EnbAABoxClass();
        GetObjectBox(ref box);
        sphere.Center = box.Center;
        float square = ((box.Extent.Y * box.Extent.Y) + (box.Extent.Z * box.Extent.Z)) + (box.Extent.X * box.Extent.X);
        sphere.Radius = MathF.Sqrt(square);
    }

    /// <summary>vt+0xFC = 009696A0: fewer than 2 points -> centre 0, extents 1. Else the range of the points widened by
    /// h = width * 0.5f. With a subdivision level the range of the midpoints of neighbouring points ((p[i] + p[i+1]) * 0.5f),
    /// widened by (noise + noise) + h, is taken in as well. Centre (min + max) * 0.5f, extents (max - min) * 0.5f. A value goes
    /// in as the new maximum when above it, as the new minimum when below it or unordered (the points' z: only when
    /// below).</summary>
    public override void GetObjectBox(ref EnbAABoxClass box)
    {
        const float Half = 0.5f;
        int count = PointLocations.Count;
        if ((uint)count < 2)
        {
            box.Center = Vector3.Zero;
            box.Extent = Vector3.One;
            return;
        }
        Vector3 first = PointLocations[0];
        float maxX = first.X, maxY = first.Y, maxZ = first.Z;
        float minX = first.X, minY = first.Y, minZ = first.Z;
        for (int i = 1; i < count; i++)
        {
            ref Vector3 p = ref PointLocations[i];
            if (p.X > maxX) maxX = p.X;
            if (p.Y > maxY) maxY = p.Y;
            if (p.Z > maxZ) maxZ = p.Z;
            if (!(p.X >= minX)) minX = p.X;
            if (!(p.Y >= minY)) minY = p.Y;
            if (minZ > p.Z) minZ = p.Z;
        }
        float h = LineRenderer.Width * Half;
        maxX = maxX + h;
        maxY = maxY + h;
        maxZ = maxZ + h;
        minX = minX - h;
        minY = minY - h;
        minZ = minZ - h;
        if (SubdivisionLevel != 0)
        {
            Vector3 second = PointLocations[1];
            float midMaxX = (first.X + second.X) * Half, midMaxY = (first.Y + second.Y) * Half, midMaxZ = (first.Z + second.Z) * Half;
            float midMinX = midMaxX, midMinY = midMaxY, midMinZ = midMaxZ;
            for (int i = 1; i < count - 1; i++)
            {
                ref Vector3 a = ref PointLocations[i];
                ref Vector3 b = ref PointLocations[i + 1];
                float x = (b.X + a.X) * Half, y = (a.Y + b.Y) * Half, z = (b.Z + a.Z) * Half;
                if (x > midMaxX) midMaxX = x;
                if (y > midMaxY) midMaxY = y;
                if (z > midMaxZ) midMaxZ = z;
                if (!(x >= midMinX)) midMinX = x;
                if (!(y >= midMinY)) midMinY = y;
                if (!(z >= midMinZ)) midMinZ = z;
            }
            float pad = (LineRenderer.NoiseAmplitude + LineRenderer.NoiseAmplitude) + h;
            midMaxX = midMaxX + pad;
            midMaxY = midMaxY + pad;
            midMaxZ = midMaxZ + pad;
            midMinX = midMinX - pad;
            midMinY = midMinY - pad;
            midMinZ = midMinZ - pad;
            if (midMaxX > maxX) maxX = midMaxX;
            if (midMaxY > maxY) maxY = midMaxY;
            if (midMaxZ > maxZ) maxZ = midMaxZ;
            if (!(midMinX >= minX)) minX = midMinX;
            if (!(midMinY >= minY)) minY = midMinY;
            if (!(midMinZ >= minZ)) minZ = midMinZ;
        }
        box.Center = new Vector3((minX + maxX) * Half, (minY + maxY) * Half, (minZ + maxZ) * Half);
        box.Extent = new Vector3((maxX - minX) * Half, (maxY - minY) * Half, (maxZ - minZ) * Half);
    }

    /// <summary>vt+0x104 = 00969A90: +0x90 = the screen size (vt+0x15C); the level +0xC0 at most +0x8C (unsigned). With a
    /// subdivision level the object goes to the optimizer's list (0096F0C0), else its cost (vt+0x114) onto the total
    /// 00C0754C.</summary>
    public override void PrepareLod(EnbCameraClass camera)
    {
        ScreenSize = GetScreenSize(camera);
        if (LineRenderer.Word1C >= SubdivisionLevel) LineRenderer.Word1C = SubdivisionLevel;
        if (SubdivisionLevel != 0) EnbPredictiveLodOptimizer.Add(this);
        else EnbPredictiveLodOptimizer.TotalCost = EnbPredictiveLodOptimizer.TotalCost + GetCost();
    }

    /// <summary>vt+0x10C = 00969B00: the level + 1, at most +0x8C (unsigned).</summary>
    public override void IncrementLod()
    {
        uint level = LineRenderer.Word1C + 1;
        LineRenderer.Word1C = level >= SubdivisionLevel ? SubdivisionLevel : level;
    }

    /// <summary>vt+0x110 = 00969B20: the level - 1 unless it is 0.</summary>
    public override void DecrementLod()
    {
        if (LineRenderer.Word1C != 0) LineRenderer.Word1C--;
    }

    /// <summary>vt+0x114 = 00969B40: the polygon count (vt+0x20) as a float; 0 stays 0 (the base has 1e-6).</summary>
    public override float GetCost() => GetNumPolys();

    /// <summary>vt+0x118 = 00969B50: at level 0 FLT_MAX (00B1155C); else, n the polygon count, ((1.0 - 0.5 / (n * n)) * +0x90) /
    /// the cost.</summary>
    public override float GetValue()
    {
        if (LineRenderer.Word1C == 0) return EnbPredictiveLodOptimizer.AtMinLod;
        float n = GetNumPolys();
        float value = (1f - 0.5f / (n * n)) * ScreenSize;
        return value / GetCost();
    }

    /// <summary>vt+0x11C = 00969BB0: at the top level -1 (00B11560); else the same with twice the polygons, n = polys + polys, over
    /// n.</summary>
    public override float GetPostIncrementValue()
    {
        if (LineRenderer.Word1C == SubdivisionLevel) return EnbPredictiveLodOptimizer.AtMaxLod;
        float n = GetNumPolys();
        n = n + n;
        return (1f - 0.5f / (n * n)) * ScreenSize / n;
    }

    /// <summary>vt+0x120 = 00969C00(level): below 0 -> 0, at or above +0x8C (signed) -> +0x8C.</summary>
    public override void SetLodLevel(int level)
    {
        if (level < 0) level = 0;
        else if (level >= (int)SubdivisionLevel) level = (int)SubdivisionLevel;
        LineRenderer.Word1C = (uint)level;
    }

    /// <summary>vt+0x124 = 00969C30: +0xC0.</summary>
    public override int GetLodLevel() => (int)LineRenderer.Word1C;

    /// <summary>vt+0x128 = 00969C40: +0x8C.</summary>
    public override int GetLodCount() => (int)SubdivisionLevel;

    /// <summary>vt+0xD0 Cast_Ray = 00969CA0: false when the test's type (+4) and vt+0x1A0 share no bit. For each segment of the
    /// points, through the transform +0x1C as it is: the points nearest to each other of the ray's line and the segment's line (<see
    /// cref="EnbCollisionMath.FindIntersection"/>). Not farther apart than the width, the fraction of the ray not below 0 and below
    /// the result's (or unordered there) -> the result's fraction, the surface type 0xD, the collided object this, true: the first
    /// such segment ends the walk. The segment's own ends are not looked at.</summary>
    public override bool CastRay(ref EnbRayCollisionTest test)
    {
        if ((test.CollisionType & GetCollisionType()) == 0) return false;
        ref readonly var t = ref Transform;
        for (int i = 1; (uint)i < (uint)PointLocations.Count; i++)
        {
            EnbLineSegClass seg = default;
            seg.P0 = Place(t, PointLocations[i - 1]);
            seg.P1 = Place(t, PointLocations[i]);
            float dx = seg.P1.X - seg.P0.X;
            float dy = seg.P1.Y - seg.P0.Y;
            float dz = seg.P1.Z - seg.P0.Z;
            seg.Delta = new Vector3(dx, dy, dz);
            seg.Direction = EnbFrustumClass.Normalize(seg.Delta);
            float square = ((dy * dy) + (dx * dx)) + (dz * dz);
            seg.Length = MathF.Sqrt(square);
            float fraction = 1f;
            if (!EnbCollisionMath.FindIntersection(test.Ray, seg, out var onRay, ref fraction, out var onSegment)) continue;
            float ex = onRay.X - onSegment.X;
            float ey = onRay.Y - onSegment.Y;
            float ez = onRay.Z - onSegment.Z;
            float distance = MathF.Sqrt(((ez * ez) + (ey * ey)) + (ex * ex));
            if (!(LineRenderer.Width >= distance)) continue;
            if (!(fraction >= 0f)) continue;
            if (fraction >= test.Result.Fraction) continue;
            test.Result.Fraction = fraction;
            test.Result.SurfaceType = 0xD;
            test.CollidedRenderObj = this;
            return true;
        }
        return false;
    }

    /// <summary>00969CA0's point through the transform: x ((M13*z + M12*y) + M11*x) + M14; y and z ((Mi3*z + Mi1*x) + Mi2*y) +
    /// Mi4.</summary>
    private static Vector3 Place(in EnbMatrix3D t, Vector3 p) => new(
        (((t.M13 * p.Z) + (t.M12 * p.Y)) + (p.X * t.M11)) + t.M14,
        (((t.M23 * p.Z) + (t.M21 * p.X)) + (t.M22 * p.Y)) + t.M24,
        (((t.M33 * p.Z) + (t.M31 * p.X)) + (t.M32 * p.Y)) + t.M34);

    /// <summary>00968EF0(count, points): only for count &gt; 1 and points: the count (+0xA0) = 0 (and the vector emptied,
    /// vt+4(0), when its size / 4 is above 0), every point added (the vector grows by size / 4, at least 4, at least
    /// count), then Bits &amp;= ~0x2000.</summary>
    public void SetPoints(int count, ReadOnlySpan<Vector3> points)
    {
        if ((uint)count <= 1 || points.IsEmpty) return;
        PointLocations.Count = 0;
        if (PointLocations.Capacity / 4 > 0) PointLocations.Resize(0);
        for (int i = 0; i < count; i++)
        {
            if (PointLocations.Capacity <= PointLocations.Count)
            {
                int grown = PointLocations.Capacity / 4 + PointLocations.Capacity;
                if (grown <= PointLocations.Capacity + 4) grown = PointLocations.Capacity + 4;
                if (grown <= count) grown = count;
                PointLocations.Resize(grown);
            }
            PointLocations.Add(points[i]);
        }
        Bits &= ~EnbRenderObjBits.BoundsValid;
    }

    /// <summary>00968FD0(index, point): index below the count (+0xA0) -&gt; that point; Bits &amp;= ~0x2000 either way.</summary>
    public void SetPoint(uint index, Vector3 point)
    {
        if (index < (uint)PointLocations.Count) PointLocations[(int)index] = point;
        Bits &= ~EnbRenderObjBits.BoundsValid;
    }

    /// <summary>00969070(point) (RET 4): one more at the end; a full vector grows by a quarter, by 4 at least.</summary>
    protected void AddPoint(Vector3 point)
    {
        int capacity = PointLocations.Capacity;
        if (capacity <= PointLocations.Count) PointLocations.Resize(Math.Max(capacity / 4 + capacity, capacity + 4));
        PointLocations.Add(point);
    }

    /// <summary>009690E0(index) (RET 4): that point goes; fewer than a quarter of the vector's room: the room is given back.</summary>
    protected void DeletePoint(uint index)
    {
        int count = PointLocations.Count;
        if (index >= (uint)count) return;
        for (int i = (int)index; i < count - 1; i++) PointLocations[i] = PointLocations[i + 1];
        PointLocations.Count = --count;
        if (count < PointLocations.Capacity / 4) PointLocations.Resize(count);
    }

    /// <summary>00969200(out): (+0xDC * 1000.0f, +0xE0 * 1000.0f) (00AE73B4; y computed first).</summary>
    public Vector2 GetUVOffsetRate()
    {
        float y = LineRenderer.UVOffsetDeltaPerMS.Y * 1000f;
        float x = LineRenderer.UVOffsetDeltaPerMS.X * 1000f;
        return new Vector2(x, y);
    }

    /// <summary>009691F0: +0xCC (the renderer's tile factor).</summary>
    public float GetTextureTileFactor() => LineRenderer.TextureTileFactor;

    /// <summary>009691D0: +0x8C.</summary>
    public uint GetSubdivisionLevels() => SubdivisionLevel;

    /// <summary>009691B0: +0xC4 (the renderer's noise amplitude).</summary>
    public float GetNoiseAmplitude() => LineRenderer.NoiseAmplitude;

    /// <summary>009692B0: +0xAC (the renderer's width).</summary>
    public float GetWidth() => LineRenderer.Width;

    /// <summary>00969270: the renderer's 009BEA50.</summary>
    public void SetTexture(EnbTextureClass? texture) => LineRenderer.SetTexture(texture);

    /// <summary>00969290: the renderer's 0095C2C0 (+4 = shader).</summary>
    public void SetShader(uint shader) => LineRenderer.Shader = shader;

    /// <summary>009692C0: above 0.0 (00AE7244) the width, else 0.0; Bits &amp;= ~0x2000.</summary>
    public void SetWidth(float width)
    {
        LineRenderer.Width = 0f < width ? width : 0f;
        Bits &= ~EnbRenderObjBits.BoundsValid;
    }

    /// <summary>00969300: +0xB0..+0xB8.</summary>
    public void SetColor(Vector3 color) => LineRenderer.Color = color;

    /// <summary>00969330: +0xBC.</summary>
    public void SetOpacity(float opacity) => LineRenderer.Opacity = opacity;

    /// <summary>00969340: +0xC4 = the bits &amp; 0x7FFFFFFF; Bits &amp;= ~0x2000.</summary>
    public void SetNoiseAmplitude(float amplitude)
    {
        LineRenderer.NoiseAmplitude = BitConverter.UInt32BitsToSingle(BitConverter.SingleToUInt32Bits(amplitude) & 0x7FFFFFFF);
        Bits &= ~EnbRenderObjBits.BoundsValid;
    }

    /// <summary>00969380: above 6 (unsigned) -> 7; +0x8C; Bits &amp;= ~0x2000.</summary>
    public void SetSubdivisionLevels(uint levels)
    {
        if (levels > 6) levels = 7;
        SubdivisionLevel = levels;
        Bits &= ~EnbRenderObjBits.BoundsValid;
    }

    /// <summary>009693A0: +0xE4 = (+0xE4 &amp; 0xFFFFFF) | mode &lt;&lt; 24.</summary>
    public void SetTextureMappingMode(int mode)
        => LineRenderer.Bits = (LineRenderer.Bits & 0xFFFFFF) | (uint)mode << 24;

    /// <summary>009693C0: the renderer's 009BEAB0.</summary>
    public void SetTextureTileFactor(float factor) => LineRenderer.SetTextureTileFactor(factor);

    /// <summary>009693E0(rate): +0xDC = x * 0.001f, +0xE0 = y * 0.001f (00AE7E14; y computed first).</summary>
    public void SetUVOffsetRate(Vector2 rate)
    {
        float y = rate.Y * 0.001f;
        float x = rate.X * 0.001f;
        LineRenderer.UVOffsetDeltaPerMS = new Vector2(x, y);
    }

    /// <summary>00969420: +0xE4 bit 1 set or cleared.</summary>
    public void SetMergeIntersections(bool on)
    {
        if (on) LineRenderer.Bits |= 1; else LineRenderer.Bits &= ~1u;
    }

    /// <summary>00969450: +0xE4 bit 2 set or cleared.</summary>
    public void SetFreezeRandom(bool on)
    {
        if (on) LineRenderer.Bits |= 2; else LineRenderer.Bits &= ~2u;
    }

    /// <summary>The game's segment line loader as 006F51D0 runs it: 004981E0(holder, 1) makes the 0xE8 line (00968BF0,
    /// reference 1), 004983A0(holder, ini, section, scale, hsv) sets it up, the caller takes a reference and 00498320
    /// releases the holder's, so the line comes back with one. 004983A0 (asm 004983A0..004989CB): Width (00B72628,
    /// 009CA770, 0.0) * scale, one FMUL stored as a float. Texture (00B71C70, IniGetString 0xFF): non-empty -> the asset
    /// manager's 0048B7B0(name, hsv, 0). Shader (00B72620, 0): 0..6 pick the presets C0113C, C010F8, C01174, C0117C,
    /// C01184, C010F0, C01130, any other value C0113C. Color (00B72618, 009CBDE0, default 1,1,1) through
    /// ConvertRgbToHsl 0040D4B3, h &gt;= 0: h += hsv[0], s += hsv[1]; l = hsv[2] + l either way; h below 0 + 360.0
    /// (00AEA65C), above 360 - 360; s clamped (below or unordered 0 -> 0, above 1 -> 1); l clamped by 0048F3A0;
    /// ConvertHslToRgb 00406721. Opacity (00B7260C, 1.0). Any of r, g, b, opacity not above 0.99610 (00AEA8AC, C0|C3)
    /// -> shader = (shader &amp; 0xFFFFE7FF) | 0x400, else shader &amp;= 0xFFFFE3FF. UVMode (00B72604, 0): 0 -> 0, 1 -&gt; 2, 2
    /// -&gt; 1. UVTile (00B725FC, 1.0), UVRate (00B725F4, 009CBF60, 0,0), SubDivs (00B725E8, 0), Noise (00B725E0, 0.0) *
    /// scale, Freeze (00B725D8, 009CB860, 0). \"Point%d\" (00B725CC) from 0 while the key exists (009C8FD0), at most 32:
    /// each point (009CBDE0, default 0,0,0) times scale per component. Fewer than 2: (asserted unless none, line 0xBD)
    /// two zero points. Then 00968EF0, 00969270, 00969290, 009692C0, 00969300, 00969330, 00969340, 00969380,
    /// 009693A0, 009693C0, 009693E0, 00969420(1), 00969450(freeze), and the texture's reference released.</summary>
    public static EnbSegmentedLineClass LoadFromIni(EnbRetailIniDocument ini, string section, float scale, ReadOnlySpan<float> hsv)
    {
        var line = new EnbSegmentedLineClass();
        LoadInto(line, ini, section, scale, hsv);
        return line;
    }

    /// <summary>004983A0 for a line that is there.</summary>
    protected static void LoadInto(EnbSegmentedLineClass line, EnbRetailIniDocument ini, string section, float scale, ReadOnlySpan<float> hsv)
    {
        float width = EnbRetailIni.GetFloat(ini, section, "Width", 0f) * scale;
        EnbTextureClass? texture = null;
        string textureName = EnbRetailIni.GetString(ini, section, "Texture", "", 0xFF);
        if (textureName.Length != 0) texture = GetTextureWithHsv(textureName, hsv, 0);
        int shaderIndex = EnbRetailIni.GetInt(ini, section, "Shader", 0);
        uint shader = (uint)shaderIndex <= 6 ? EnbRenderStateEffectPass.ShaderPresets[shaderIndex] : EnbRenderStateEffectPass.ShaderPresets[0];
        var color = EnbRetailIni.GetVector3(ini, section, "Color", new Vector3(1f, 1f, 1f));
        Span<float> rgb = [color.X, color.Y, color.Z];
        // For finite channels 0040D4B3 / the adjust / 00406721 are 004904B0's arithmetic (EnbHslAdjust).
        EnbHslAdjust.ApplyHslColorAdjustment(rgb, hsv);
        float opacity = EnbRetailIni.GetFloat(ini, section, "Opacity", 1f);
        float Opaque = BitConverter.UInt32BitsToSingle(0x3F7F0069);
        if (!(rgb[0] > Opaque) || !(rgb[1] > Opaque) || !(rgb[2] > Opaque) || !(opacity > Opaque))
            shader = (shader & 0xFFFFE7FF) | 0x400;
        else
            shader &= 0xFFFFE3FF;
        int mode = EnbRetailIni.GetInt(ini, section, "UVMode", 0) switch
        {
            0 => 0,
            1 => 2,
            2 => 1,
            _ => 0, // iStack_3F0 is written only by the three cases: 0 otherwise
        };
        float tile = EnbRetailIni.GetFloat(ini, section, "UVTile", 1f);
        var rate = EnbRetailIni.GetVector2(ini, section, "UVRate", Vector2.Zero);
        int subdivs = EnbRetailIni.GetInt(ini, section, "SubDivs", 0);
        float noise = EnbRetailIni.GetFloat(ini, section, "Noise", 0f) * scale;
        bool freeze = EnbRetailIni.GetBool(ini, section, "Freeze", false);
        Span<Vector3> points = stackalloc Vector3[32];
        int count = 0;
        ini.TryGetSection(section, out var values);
        while (count < 32)
        {
            string key = "Point" + count.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (values is null || !values.ContainsKey(key)) break;
            var p = EnbRetailIni.GetVector3(ini, section, key, Vector3.Zero);
            points[count] = new Vector3(p.X * scale, p.Y * scale, p.Z * scale);
            count++;
        }
        if (count < 2)
        {
            points[0] = Vector3.Zero;
            points[1] = Vector3.Zero;
            count = 2;
        }
        line.SetPoints(count, points);
        line.SetTexture(texture);
        line.SetShader(shader);
        line.SetWidth(width);
        line.SetColor(new Vector3(rgb[0], rgb[1], rgb[2]));
        line.SetOpacity(opacity);
        line.SetNoiseAmplitude(noise);
        line.SetSubdivisionLevels((uint)subdivs);
        line.SetTextureMappingMode(mode);
        line.SetTextureTileFactor(tile);
        line.SetUVOffsetRate(rate);
        line.SetMergeIntersections(true);
        line.SetFreezeRandom(freeze);
        if (texture is not null) texture.ReleaseRef();
    }

    /// <summary>The asset manager's 0048B7B0(name, hsv, mips) (asm): each |hsv[i] - BE34C0[i]| (the neutral HSV, 0,0,0 from
    /// 0048AEA0) stored as a float and compared with 1.0 / 0.01 / 0.01 (00AEA590..00AEA598; C0|C3 counts as within):
    /// all within -> vt+0x30 Get_Texture(name, mips, 0, 1); else the HSV-shifted texture
    /// (<see cref="EnbW3DAssetManager.GetTextureWithHsv"/>).</summary>
    public static EnbTextureClass? GetTextureWithHsv(string name, ReadOnlySpan<float> hsv, int mips)
    {
        var manager = EnbW3DAssetManager.Instance!;
        if (MathF.Abs(hsv[0]) > 1f || MathF.Abs(hsv[1]) > 0.01f || MathF.Abs(hsv[2]) > 0.01f)
            return manager.GetTextureWithHsv(name, hsv, mips);
        return manager.GetTexture(name, mips, 0, true);
    }
}
