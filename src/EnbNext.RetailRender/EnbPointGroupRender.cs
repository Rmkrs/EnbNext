using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;

namespace EnbNext.RetailRender;

/// <summary>PointGroupClass Render 00954960, its vertex expansion 00955FE0, the gathers 008D35B0 / 008D3600 /
/// 008D3690 / 008D3650, the colour clamp 00490070, and the statics: _Init 00957370 (from the device create 00921EF0),
/// _Shutdown 009579F0 (from 00921DA0) and the screen-space corner table 00C06970 (static initializer 009542B0).</summary>
public sealed partial class EnbPointGroupClass
{
    /// <summary>00C04508: per orientation (256) the three triangle corners (x, y, z), built by 00957370.</summary>
    public static readonly float[] TriCorners = new float[256 * 9];
    /// <summary>00C014B8: per orientation (256) the four quad corners (x, y, z), built by 00957370.</summary>
    public static readonly float[] QuadCorners = new float[256 * 12];
    /// <summary>00C069BC[log2]: per frame of the 2^log2 square grid the triangle's (u, v) x 3 (00957370).</summary>
    public static readonly float[]?[] TriFrameUVs = new float[]?[5];
    /// <summary>00C069D0[log2]: per frame the quad's (u, v) x 4 (00957370).</summary>
    public static readonly float[]?[] QuadFrameUVs = new float[]?[5];
    /// <summary>00C06948: the triangle index buffer (1200 indices 0..1199, 009512C0(0x4B0, 0)).</summary>
    public static EnbIndexBufferClass? TriIndices;
    /// <summary>00C044E8: the quad index buffer (1800 indices, 009512C0(0x708, 0)).</summary>
    public static EnbIndexBufferClass? QuadIndices;
    /// <summary>00C04500: the sorting triangle index buffer (00951490(0x4B0)).</summary>
    public static EnbIndexBufferClass? TriSortIndices;
    /// <summary>00C014B0: the sorting quad index buffer (00951490(0x708)).</summary>
    public static EnbIndexBufferClass? QuadSortIndices;
    /// <summary>00C069E4: the vertex material preset 0 (00930F60(0)).</summary>
    public static EnbVertexMaterialClass? PointMaterial;
    /// <summary>00C1EC94 (the CMOV bit 009D6240 reads, EnbCpuDetect.HasCmov): selects 00490070's integer clamp; the two
    /// clamps differ only for NaN.</summary>
    public static bool ClampByBits = EnbCpuDetect.HasCmov;

    /// <summary>00C06970: two screen-space triangles (x, y, z) x 3, as the static initializer 009542B0 writes them.</summary>
    public static readonly float[] ScreenTriangles =
    [
        0.5f, 0f, -1f, 1f, 1f, -1f, 0f, 1f, -1f,
        1f, -0.5f, -1f, 2.7f, 2f, -1f, -0.7f, 2f, -1f,
    ];

    /// <summary>A function-static vector of 00954960 / 00955FE0 (vtable, array, capacity, flags): grown to twice the
    /// need when the capacity is below it, the old entries copied up to the smaller capacity.</summary>
    public sealed class StaticArray<T> where T : unmanaged
    {
        private EnbHeapSimpleVec<T> _block;
        public int Capacity;

        /// <summary>The array, on the retail heap; its capacity times the values of an entry.</summary>
        public Span<T> Data => _block.Span;

        /// <summary>The destructor at the end of the process (00955FA0, 009543A0): the array freed, the capacity 0.</summary>
        public void Free()
        {
            _block.Free();
            Capacity = 0;
        }

        public void Grow(int need, int perEntry)
        {
            if (Capacity < need) GrowTo(need * 2, perEntry);
        }

        /// <summary>The growth with no copy test on the old array (00955FE0 grows its three on the position test).</summary>
        public void GrowTo(int cap, int perEntry)
        {
            _block.Resize(checked(cap * perEntry));
            Capacity = cap;
        }
    }

    // 00954960's statics: C06918 gathered points, C06960 gathered colours, C06938 gathered sizes, C044F0 / C044D8
    // gathered bytes, C06950 the transformed points.
    public static readonly StaticArray<float> GatheredPoints = new(), GatheredColours = new(), GatheredSizes = new(),
        TransformedPoints = new();
    public static readonly StaticArray<byte> GatheredOrientations = new(), GatheredFrames = new();
    // 00955FE0's statics: C06928 positions (x, y, z), C044C8 texture coordinates (u, v), C06908 colours (r, g, b, a).
    public static readonly StaticArray<float> VertexPositions = new(), VertexUVs = new(), VertexColours = new();

    /// <summary>+0x34 read as a float: the size when there is no size array.</summary>
    public float DefaultSize => BitConverter.Int32BitsToSingle(Field34);

    /// <summary>_Init 00957370. Per orientation a = 0, 2pi/256 (00B11D38, added in float), ..: c = the fast sine of
    /// (a + 1.5707964 (00AEC884)) * 162.97466 (00B0C654), s = that of a * 162.97466 (EnbFastSineTable.Lookup); the
    /// triangle (0, -2, 0), (-1.732, 1, 0), (1.732, 1, 0) and the quad (-0.5, 0.5, 0), (-0.5, -0.5, 0), (0.5, -0.5, 0),
    /// (0.5, 0.5, 0) rotated: x' = c x - s y, y' = s x + c y (the quad's c y + s x), z kept. Per log2 0..4 with n = 2^log2
    /// and step = 1 / n: row v and column u (each from 0, step added in float) give the triangle (u + step 0.5
    /// (00AE7930), v), (u, v + step 0.866 (00B11D34)), (u + step, v + step 0.866) and the quad (u, v), (u, v +
    /// step), (u + step, v + step), (u + step, v). The index buffers: 1200 indices i, and 300 quads (4k, 4k + 1, 4k + 2,
    /// 4k + 2, 4k + 3, 4k), each made and written whole (00951160 / 009511D0); last the material preset 0.</summary>
    public static void StaticInit(EnbDX8Wrapper dx8)
    {
        ReadOnlySpan<float> tri = [0f, -2f, 0f, -1.732f, 1f, 0f, 1.732f, 1f, 0f];
        ReadOnlySpan<float> quad = [-0.5f, 0.5f, 0f, -0.5f, -0.5f, 0f, 0.5f, -0.5f, 0f, 0.5f, 0.5f, 0f];
        const float Step = 0.024543693f; // 00B11D38
        const float QuarterTurn = 1.5707964f; // 00AEC884
        const float ToTable = 162.97466f; // 00B0C654
        float angle = 0f;
        for (int o = 0; o < 256; o++)
        {
            float c = EnbFastSineTable.Lookup((angle + QuarterTurn) * ToTable);
            float s = EnbFastSineTable.Lookup(angle * ToTable);
            for (int k = 0; k < 3; k++)
            {
                float x = tri[3 * k], y = tri[3 * k + 1];
                TriCorners[o * 9 + 3 * k] = c * x - s * y;
                TriCorners[o * 9 + 3 * k + 1] = s * x + c * y;
                TriCorners[o * 9 + 3 * k + 2] = tri[3 * k + 2];
            }
            for (int k = 0; k < 4; k++)
            {
                float x = quad[3 * k], y = quad[3 * k + 1];
                QuadCorners[o * 12 + 3 * k] = c * x - s * y;
                QuadCorners[o * 12 + 3 * k + 1] = c * y + s * x;
                QuadCorners[o * 12 + 3 * k + 2] = quad[3 * k + 2];
            }
            angle += Step;
        }
        for (int log2 = 0; log2 < 5; log2++)
        {
            int n = 1 << log2;
            var triUv = new float[n * n * 6];
            var quadUv = new float[n * n * 8];
            TriFrameUVs[log2] = triUv;
            QuadFrameUVs[log2] = quadUv;
            float step = 1f / n;
            float v = 0f;
            int t = 0, q = 0;
            for (int row = 0; row < n; row++)
            {
                float half = step * 0.5f;
                float high = step * 0.866f;
                float vHigh = high + v;
                float u = 0f;
                for (int col = 0; col < n; col++)
                {
                    triUv[t] = half + u; triUv[t + 1] = v; triUv[t + 2] = u; triUv[t + 3] = vHigh;
                    triUv[t + 4] = step + u; triUv[t + 5] = high + v;
                    quadUv[q] = u; quadUv[q + 1] = v; quadUv[q + 2] = u; quadUv[q + 3] = step + v;
                    quadUv[q + 4] = step + u; quadUv[q + 5] = step + v; quadUv[q + 6] = step + u;
                    u += step;
                    quadUv[q + 7] = v;
                    t += 6;
                    q += 8;
                }
                v += step;
            }
        }
        TriIndices = EnbIndexBufferClass.CreateDevice(dx8, 0x4B0, 0);
        QuadIndices = EnbIndexBufferClass.CreateDevice(dx8, 0x708, 0);
        TriSortIndices = EnbIndexBufferClass.CreateSorting(0x4B0);
        QuadSortIndices = EnbIndexBufferClass.CreateSorting(0x708);
        FillList(TriIndices);
        FillQuads(QuadIndices);
        FillList(TriSortIndices);
        FillQuads(QuadSortIndices);
        PointMaterial = EnbVertexMaterialPresets.Get(0);
    }

    private static void FillList(EnbIndexBufferClass ib)
    {
        var w = ib.Lock(0, ib.IndexCount);
        for (int i = 0; i < 0x4B0; i++) w[i] = (ushort)i;
        ib.Unlock();
    }

    private static void FillQuads(EnbIndexBufferClass ib)
    {
        var w = ib.Lock(0, ib.IndexCount);
        for (int k = 0, s = 2; k < 300; k++, s += 4)
        {
            w[6 * k] = (ushort)(s - 2); w[6 * k + 1] = (ushort)(s - 1); w[6 * k + 2] = (ushort)s;
            w[6 * k + 3] = (ushort)s; w[6 * k + 4] = (ushort)(s + 1); w[6 * k + 5] = (ushort)(s - 2);
        }
        ib.Unlock();
    }

    /// <summary>_Shutdown 009579F0: the ten frame tables freed; the material, then the quad sorting, triangle sorting,
    /// quad and triangle index buffers each lose a reference and are cleared.</summary>
    public static void StaticShutdown()
    {
        for (int i = 0; i < 5; i++) { TriFrameUVs[i] = null; QuadFrameUVs[i] = null; }
        PointMaterial?.ReleaseRef(); PointMaterial = null;
        QuadSortIndices?.ReleaseRef(); QuadSortIndices = null;
        TriSortIndices?.ReleaseRef(); TriSortIndices = null;
        QuadIndices?.ReleaseRef(); QuadIndices = null;
        TriIndices?.ReleaseRef(); TriIndices = null;
    }

    /// <summary>00490070(rgba): with 00C1EC94 each word negative -> 0 by its bits, above 0x3F7FFFFF -> 1.0; otherwise each
    /// below 0.0 (00AE7244) or unordered -> 0, above 1.0 (00AE7240) -> 1.</summary>
    public static void ClampColour(Span<float> c)
    {
        for (int i = 0; i < 4; i++)
        {
            if (ClampByBits)
            {
                uint b = BitConverter.SingleToUInt32Bits(c[i]);
                b &= ~(uint)((int)b >> 31);
                if (b > 0x3F7FFFFF) b = 0x3F800000;
                c[i] = BitConverter.UInt32BitsToSingle(b);
            }
            else
            {
                float x = c[i], r = 0f;
                if (0f <= x) { r = x; if (1f < x) r = 1f; }
                c[i] = r;
            }
        }
    }

    /// <summary>The pack of 00954960 (asm 00955AC5..00955B47) under FLDCW 0xC00: b | g &lt;&lt; 8 | r &lt;&lt; 16 | a
    /// &lt;&lt; 24, each the clamped word times 255 (0x437F0000) through FISTP.</summary>
    public static uint PackClamped(Span<float> c)
    {
        ClampColour(c);
        return (uint)(EnbHslAdjust.Chop255(c[2]) | EnbHslAdjust.Chop255(c[3]) << 24 | EnbHslAdjust.Chop255(c[0]) << 16
            | EnbHslAdjust.Chop255(c[1]) << 8);
    }

    /// <summary>008D35B0(dest, points, indices, n): dest[i] = points[indices[i]] (12 bytes).</summary>
    public static void GatherVectors(Span<float> dest, ReadOnlySpan<Vector3> source, ReadOnlySpan<int> indices, int n)
    {
        for (int i = 0; i < n; i++)
        {
            var v = source[indices[i]];
            dest[3 * i] = v.X; dest[3 * i + 1] = v.Y; dest[3 * i + 2] = v.Z;
        }
    }

    /// <summary>008D3600(dest, colours, indices, n): dest[i] = colours[indices[i]] (16 bytes).</summary>
    public static void GatherColours(Span<float> dest, ReadOnlySpan<Vector4> source, ReadOnlySpan<int> indices, int n)
    {
        for (int i = 0; i < n; i++)
        {
            var v = source[indices[i]];
            dest[4 * i] = v.X; dest[4 * i + 1] = v.Y; dest[4 * i + 2] = v.Z; dest[4 * i + 3] = v.W;
        }
    }

    /// <summary>008D3690(dest, floats, indices, n): dest[i] = floats[indices[i]].</summary>
    public static void GatherFloats(Span<float> dest, ReadOnlySpan<float> source, ReadOnlySpan<int> indices, int n)
    {
        for (int i = 0; i < n; i++) dest[i] = source[indices[i]];
    }

    /// <summary>008D3650(dest, bytes, indices, n): dest[i] = bytes[indices[i]].</summary>
    public static void GatherBytes(Span<byte> dest, ReadOnlySpan<byte> source, ReadOnlySpan<int> indices, int n)
    {
        for (int i = 0; i < n; i++) dest[i] = source[indices[i]];
    }

    /// <summary>00955FE0(points, colours, sizes, orientations, frames, count, capacity, &amp;vertices, &amp;polygons):
    /// k = 4 corners for the quad mode (+0x2C == 1), else 3; vertices = k count, polygons = (2 for quads, else 1) count.
    /// When 00C06930 is below k capacity the positions, texture coordinates and colours all grow to 2 k capacity. The
    /// positions by case (sizes != 0) + 2 (orientations != 0) + 4 mode: modes 0 / 1 corner = size * table[orientation]
    /// + point (the size +0x34 or sizes[i], the orientation +0x48 or orientations[i]); mode 2 (cases 8..11) the screen
    /// triangles of 00C06970 scaled by ((+0x54 - +0x4C) / width, (+0x58 - +0x50) / height) (009178D0), z kept, the
    /// second triangle where 1.0 &lt; size, each corner point + offset; other modes write none. The texture coordinates:
    /// the frame (+0x49 or frames[i]; an array that is not there is a span over null) masked to the grid, its entry of 00C069D0 (quads) or 00C069BC. The colours, when
    /// given: each point's colour for each of its k corners.</summary>
    public void Expand(ReadOnlySpan<float> points, ReadOnlySpan<float> colours, ReadOnlySpan<float> sizes, ReadOnlySpan<byte> orientations, ReadOnlySpan<byte> frames, int count,
        int capacity, out int vertices, out int polygons)
    {
        int k = PointMode != 1 ? 3 : 4;
        int need = k * capacity;
        vertices = k * count;
        polygons = (PointMode != 1 ? 1 : 2) * count;
        if (VertexPositions.Capacity < need)
        {
            int cap = need * 2;
            VertexPositions.GrowTo(cap, 3);
            VertexUVs.GrowTo(cap, 2);
            VertexColours.GrowTo(cap, 4);
        }
        var pos = VertexPositions.Data;
        int which = (!sizes.IsEmpty ? 1 : 0) + (!orientations.IsEmpty ? 2 : 0) + PointMode * 4;
        if (which is >= 0 and < 8)
        {
            var table = PointMode == 1 ? QuadCorners : TriCorners;
            int per = 3 * k;
            for (int i = 0; i < count; i++)
            {
                float size = (which & 1) != 0 ? sizes[i] : DefaultSize;
                int o = (which & 2) != 0 ? orientations[i] : Byte48;
                for (int c = 0; c < k; c++)
                    for (int j = 0; j < 3; j++)
                        pos[i * per + 3 * c + j] = size * table[o * per + 3 * c + j] + points[3 * i + j];
            }
        }
        else if (which is >= 8 and < 12)
        {
            EnbW3DAssetManager.Instance!.Dx8!.GetRenderTargetResolution(out int targetWidth, out int targetHeight);
            float sx = (BitConverter.Int32BitsToSingle(Field54) - BitConverter.Int32BitsToSingle(Field4C)) / (float)targetWidth;
            float sy = (BitConverter.Int32BitsToSingle(Field58) - BitConverter.Int32BitsToSingle(Field50)) / (float)targetHeight;
            Span<float> off = stackalloc float[18];
            for (int c = 0; c < 6; c++)
            {
                off[3 * c] = sx * ScreenTriangles[3 * c];
                off[3 * c + 1] = sy * ScreenTriangles[3 * c + 1];
                off[3 * c + 2] = ScreenTriangles[3 * c + 2];
            }
            for (int i = 0; i < count; i++)
            {
                float size = (which & 1) != 0 ? sizes[i] : DefaultSize;
                int t = 1f < size ? 9 : 0;
                for (int c = 0; c < 3; c++)
                    for (int j = 0; j < 3; j++)
                        pos[i * 9 + 3 * c + j] = points[3 * i + j] + off[t + 3 * c + j];
            }
        }
        int log2 = FrameLog2Width;
        int mask = ~(-1 << (log2 * 2 & 0x1F));
        var uvs = VertexUVs.Data;
        var grid = PointMode == 1 ? QuadFrameUVs[log2]! : TriFrameUVs[log2]!;
        int uvPer = 2 * k;
        bool framed = !frames.IsEmpty;
        for (int i = 0; i < count; i++)
        {
            int frame = (framed ? frames[i] : Byte49) & mask;
            grid.AsSpan(frame * uvPer, uvPer).CopyTo(uvs[(i * uvPer)..]);
        }
        if (!colours.IsEmpty)
        {
            var col = VertexColours.Data;
            for (int i = 0; i < count; i++)
                for (int c = 0; c < k; c++)
                    colours.Slice(4 * i, 4).CopyTo(col.Slice((i * k + c) * 4, 4));
        }
    }

    /// <summary>One batch of 00954960's vertex loop (FVF 0x252, stride 0x2C): per vertex i from first the position
    /// (+0), the colour (+0x18) and the first texture coordinate (+0x1C); the normal and the second set are not
    /// written. The colour: without a colour array (+8) the copy of +0x38..+0x44 clamped (00490070) and packed, else
    /// the expanded colour i clamped and packed.</summary>
    public void FillBatch(Span<byte> dest, int first, int count, bool hasColours)
    {
        var pos = VertexPositions.Data;
        var uvs = VertexUVs.Data;
        var cols = VertexColours.Data;
        Span<float> c = stackalloc float[4];
        for (int n = 0; n < count; n++)
        {
            int i = first + n;
            var at = dest.Slice(n * EnbDynamicVBAccess.StagingStride, EnbDynamicVBAccess.StagingStride);
            BinaryPrimitives.WriteSingleLittleEndian(at, pos[3 * i]);
            BinaryPrimitives.WriteSingleLittleEndian(at[4..], pos[3 * i + 1]);
            BinaryPrimitives.WriteSingleLittleEndian(at[8..], pos[3 * i + 2]);
            if (!hasColours)
            {
                c[0] = Color.X; c[1] = Color.Y; c[2] = Color.Z; c[3] = PointSize;
            }
            else
            {
                c[0] = cols[4 * i]; c[1] = cols[4 * i + 1]; c[2] = cols[4 * i + 2]; c[3] = cols[4 * i + 3];
            }
            BinaryPrimitives.WriteUInt32LittleEndian(at[0x18..], PackClamped(c));
            BinaryPrimitives.WriteSingleLittleEndian(at[0x1C..], uvs[2 * i]);
            BinaryPrimitives.WriteSingleLittleEndian(at[0x20..], uvs[2 * i + 1]);
        }
    }

    /// <summary>00954960 Render(rinfo, transform) (RET 8; rinfo is not read). +0x28 loses 0x80000; nothing more with no
    /// points (+0x1C). Any of +0x38..+0x44 not above 0.99610 (00AEA8AC) makes the colour not opaque; with no colour
    /// array (+8), opaque and a texture the shader loses 0x1C00, else 0x1800 off and 0x400 on; 0x10000 follows the
    /// texture. With no index array (+0xC) the arrays are used as they are, else gathered through it into the statics
    /// (008D35B0 / 008D3600 / 008D3690 / 008D3650, each grown to twice the count). The view cache (or the identity when
    /// 0x80000 is set) saved; with +0x30 bit 0 the points go through view (as a 3x4) * transform (007E6E40) into the
    /// static C06954, x' = ((m12 y + m13 z) + m11 x) + m14 per row (asm 009554F8..00955586). 00955FE0 with the +4
    /// array's +0xC as capacity. World and view the identity (00BFFE4C / 00BFFE8C, dirty bits 1 / 2 on, 0x40000 /
    /// 0x80000 off); the material C069E4, the shader, stage 0's texture. Sorting = shader 0xE0, not 0x40000, and
    /// EnbTriangleSortingEnabled. The quads take 2 vertices per triangle and the IB C044E8 (sorting C014B0), else 3 and
    /// C06948 (sorting C04500). Batches of at most 1200 vertices: a dynamic access (type 2 + sorting, 0x252), locked,
    /// filled (FillBatch), unlocked; the IB at base 0 (00924EC0), the access (00924F60); sorting: 009832B0 =
    /// EnbSortingInsertTriangles(a zero sphere, 0, n / k, 0, n), else EnbDX8DrawTriangleList(0, n / k, 0, n); the
    /// access retired. Last the saved view written back (dirty 0x80000 off, 2 on).</summary>
    public void Render(ref EnbRenderInfoClass rinfo, in EnbMatrix3D transform)
    {
        Shader &= 0xFFF7FFFFu;
        if (Count == 0) return;
        float limit = BitConverter.UInt32BitsToSingle(0x3F7F0069); // 00AEA8AC
        bool opaque = Color.X > limit && Color.Y > limit && Color.Z > limit && PointSize > limit;
        if (Colours.IsNull && opaque && Texture is not null) Shader &= 0xFFFFE3FFu;
        else Shader = Shader & 0xFFFFE7FFu | 0x400u;
        Shader = Texture is null ? Shader & 0xFFFEFFFFu : Shader | 0x10000u;

        ReadOnlySpan<float> points, colours = default, sizes = default;
        ReadOnlySpan<byte> orientations = default, frames = default;
        if (Table.IsNull)
        {
            points = MemoryMarshal.Cast<Vector3, float>(Points.Span);
            if (!Colours.IsNull) colours = MemoryMarshal.Cast<Vector4, float>(Colours.Span);
            sizes = Sizes;
            orientations = Orientations;
            frames = Frames;
        }
        else
        {
            var indices = Table.Span;
            GatheredPoints.Grow(Count, 3);
            GatherVectors(GatheredPoints.Data, Points, indices, Count);
            points = GatheredPoints.Data;
            if (!Colours.IsNull)
            {
                GatheredColours.Grow(Count, 4);
                GatherColours(GatheredColours.Data, Colours, indices, Count);
                colours = GatheredColours.Data;
            }
            if (!Sizes.IsNull)
            {
                GatheredSizes.Grow(Count, 1);
                GatherFloats(GatheredSizes.Data, Sizes, indices, Count);
                sizes = GatheredSizes.Data;
            }
            if (!Orientations.IsNull)
            {
                GatheredOrientations.Grow(Count, 1);
                GatherBytes(GatheredOrientations.Data, Orientations, indices, Count);
                orientations = GatheredOrientations.Data;
            }
            if (!Frames.IsNull)
            {
                GatheredFrames.Grow(Count, 1);
                GatherBytes(GatheredFrames.Data, Frames, indices, Count);
                frames = GatheredFrames.Data;
            }
        }

        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        var savedView = (dx8.Dirty & EnbDX8DirtyMask.ViewIdentity) == 0 ? dx8.View : Matrix4x4.Identity;
        if ((Field30 & 1) != 0)
        {
            TransformedPoints.Grow(Count, 3);
            var v = savedView;
            var view3 = new EnbMatrix3D
            {
                M11 = v.M11, M12 = v.M21, M13 = v.M31, M14 = v.M41,
                M21 = v.M12, M22 = v.M22, M23 = v.M32, M24 = v.M42,
                M31 = v.M13, M32 = v.M23, M33 = v.M33, M34 = v.M43,
            };
            var m = EnbMatrix3D.Multiply(view3, transform);
            var t = TransformedPoints.Data;
            for (int i = 0; i < Count; i++)
            {
                float x = points[3 * i], y = points[3 * i + 1], z = points[3 * i + 2];
                float ty = ((m.M22 * y + m.M23 * z) + m.M21 * x) + m.M24;
                float tz = ((m.M32 * y + m.M33 * z) + m.M31 * x) + m.M34;
                t[3 * i] = ((m.M12 * y + m.M13 * z) + m.M11 * x) + m.M14;
                t[3 * i + 1] = ty;
                t[3 * i + 2] = tz;
            }
            points = t;
        }
        Expand(points, colours, sizes, orientations, frames, Count, Points.Length, out int vertexTotal, out _);

        dx8.SetWorldTransform(Matrix4x4.Identity);
        dx8.SetViewTransform(Matrix4x4.Identity);
        dx8.SetMaterial(PointMaterial);
        dx8.SetShader(Shader);
        dx8.SetTexture(0, Texture);
        bool sorting = (Shader & 0xE0) != 0 && (Shader & 0x40000) == 0 && (EnbWW3D.MeshRenderer?.TriangleSorting ?? false);
        int perTriangle;
        EnbIndexBufferClass? ib;
        if (PointMode == 1)
        {
            perTriangle = 2;
            ib = sorting ? QuadSortIndices : QuadIndices;
        }
        else
        {
            perTriangle = 3;
            ib = sorting ? TriSortIndices : TriIndices;
        }
        for (int first = 0; first < vertexTotal;)
        {
            int n = vertexTotal - first;
            if (n >= 0x4B0) n = 0x4B0;
            var access = new EnbDynamicVBAccess(dx8, (sorting ? 1 : 0) + 2, 0x252, (ushort)n);
            FillBatch(access.Lock(), first, n, !colours.IsEmpty);
            access.Unlock();
            dx8.SetIndexBuffer(ib, 0);
            dx8.SetDynamicVertexBuffer(access);
            if (sorting)
                EnbWW3D.SortingRenderer!
                    .InsertTriangles(dx8, true, new EnbSphereClass(), 0, n / perTriangle, 0, n);
            else dx8.DrawTriangleList(0, n / perTriangle, 0, n);
            access.Retire();
            first += n;
        }
        dx8.SetViewTransform(savedView);
    }
}
