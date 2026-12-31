using System.Buffers.Binary;
using EnbNext.Assets;

namespace EnbNext.RetailRender;

// The lightmap compute 0046E670 after 0046EF60: the normal indices 0046F120, the horizons 00473290 (004733C0 / 00473780 /
// 00473BC0) and the vertex shades 00470F80 (00472F80). Every float step follows the asm (x87 at 24-bit precision, so each
// operation is a float operation in the asm's association); a symbolic trace of the asm gave the order where the
// decompile reassociates.
public sealed partial class EnbLandClass
{
    /// <summary>VA of the 0x100 unit normals (three floats each) 0046F120 copies into +0x1FC.</summary>
    public const uint NormalTableVa = 0x00AE8BC0;
    private const string NormalTableSha256 = "6fab6e5f8936a0f8e6cb0f54c76cd52da704b8891f7011c8ea3157a9413fd472";
    private static float[]? s_normalTable;

    /// <summary>00AE8BC0..00AE97C0, read at run time from the installed client.exe (EnbInstalledAssetLocator).</summary>
    public static float[] NormalTable => LazyInitializer.EnsureInitialized(ref s_normalTable, static () => LoadNormalTable(
        EnbInstalledAssetLocator.TryLocate()?.ClientExecutablePath
        ?? throw new InvalidOperationException("0046F120: no installed client.exe to read the normal table 00AE8BC0 from")));

    /// <summary>The 0xC00 bytes at 00AE8BC0 of the client executable (VA less ImageBase found in the section table),
    /// checked against their sha256 from the trace; a missing range or another hash throws naming the file.</summary>
    public static float[] LoadNormalTable(string clientExecutablePath)
    {
        var bytes = EnbClientImage.Read(clientExecutablePath, NormalTableVa, 0xC00, NormalTableSha256, "the normal table").AsSpan();
        var table = new float[0x300];
        for (int i = 0; i < 0x300; i++) table[i] = BinaryPrimitives.ReadSingleLittleEndian(bytes[(i * 4)..]);
        return table;
    }

    // 00463CD0 through its thunk 004014A6.
    private float H(uint x, uint y) => HeightField!.ScaledHeightAt(x, y);

    // One normal of 0046F120: unless the squared length is 0 or unordered (FCOMP 0.0, TEST AH,40) each component times
    // 00447C40(length); then the 0x100 entries of +0x1FC: best = -1.0, the dot (n.x * t.x + n.z * t.z) + n.y * t.y,
    // a strictly larger dot (FCOMP, TEST AH,41) takes the entry.
    private byte NearestNormal(float x, float y, float z, float length)
    {
        if (!(length == 0f || float.IsNaN(length)))
        {
            float r = EnbCollisionMath.InvSqrt(length);
            x = x * r;
            y = r * y;
            z = r * z;
        }
        var t = Field1FC;
        float best = -1f;
        int index = 0;
        for (int i = 0; i < 0x100; i++)
        {
            float d = x * t[i * 3] + z * t[i * 3 + 2] + y * t[i * 3 + 1];
            if (d > best) { best = d; index = i; }
        }
        return (byte)index;
    }

    /// <summary>0046F120 (from its asm): the table 00AE8BC0 into +0x1FC; then for each kind of vertex the summed triangle
    /// normals (s = +0x0C of the height field, heights through 00463CD0, x87 order as traced) matched to the nearest
    /// table entry into +0x1E4: the four corners (rows 0 and size, columns 0 and size, the same wrapped point), the
    /// odd and even samples of rows 0 / size, and for rows 2, 4 .. size - 2 the first / last columns and the 2x2 blocks.</summary>
    public void ComputeNormalIndices()
    {
        Array.Copy(NormalTable, Field1FC, 0x300);
        var o = Field1E4!;
        float s = HeightField!.ScaleX;
        int n = (int)HeightField.Size;
        int at = 0;
        // 0046F17A..0046F77B: rows 0 and size, columns 0 and size.
        if (0 < n + 1)
        {
            for (uint y = 0; (int)y < n + 1; y += (uint)n)
            {
                float l194 = -s, l114 = l194, l148 = s * s, l78 = l148, l14c = -(l114 * s);
                for (uint u = 1; (int)(u - 1) < n + 1; u += (uint)n)
                {
                    float c1 = H(u - 2, y - 1), c2 = H(u - 1, y - 1), c3 = H(u, y - 1), c4 = H(u - 2, y), c5 = H(u - 1, y);
                    float c6 = H(u, y), c7 = H(u - 2, y + 1), c8 = H(u - 1, y + 1);
                    float l158 = c1 - c5, l138 = c2 - c5, l100 = c3 - c5, l12c = c4 - c5, l48 = c6 - c5, l10c = c7 - c5, l3c = c8 - c5;
                    float c9 = H(u, y + 1);
                    float le4 = (l138 * l194) - (l158 * l194);
                    float le0 = 0f - (l138 * l194);
                    float ldc = l194 * l194;
                    float lf0 = (l100 * l194) - (l194 * l138);
                    float lec = (l138 * s) - 0f;
                    float le8 = -(l194 * s);
                    float lfc = (l48 * l194) - 0f;
                    float l17c = l48 * s;
                    float lf8 = (l100 * s) - l17c;
                    float lf4 = -(l194 * s);
                    float ld0 = l148;
                    float ld8 = 0f - l17c;
                    float ld4 = l17c - ((c9 - c5) * s);
                    float l19c = s * l3c;
                    float l7c = 0f - l19c;
                    float l154 = (s * l10c) - l19c;
                    float l150 = (l114 * l3c) - 0f;
                    float lcc = (s * l12c) - 0f;
                    float lc8 = (l194 * l10c) - (l114 * l12c);
                    float lc4 = -(l194 * s);
                    float lc0 = 0f - (l194 * l12c);
                    float lbc = (l194 * l12c) - (l158 * l194);
                    float lb8 = l194 * l194;
                    float la0 = lec + le0, l9c = le8 + ldc, l94 = lf8 + la0, l90 = l9c + lf4, l70 = l94 + ld4, l6c = l90 + ld0;
                    float l64 = l70 + l7c, l60 = l6c + l78, l58 = l64 + l150, l54 = l60 + l14c, l88 = l58 + lc8, l84 = l54 + lc4;
                    float x = ((((l19c - ((c9 - c5) * s)) + (((lf0 + le4) + lfc) + ld8)) + l154) + lcc) + lc0;
                    float yy = l88 + lbc, z = l84 + lb8;
                    o[at] = NearestNormal(x, yy, z, x * x + z * z + yy * yy);
                    at += n - 1;
                }
                at = (n - 1) * n;
            }
        }
        // 0046F781..0046FBE7: rows 0 and size, the samples between the corners in pairs.
        at = 1;
        if (0 < n + 1)
        {
            for (uint y = 0; (int)y < n + 1; y += (uint)n)
            {
                if (n - 2 >= 2)
                {
                    float l194 = -s, l114 = l194, lb8 = s * s;
                    uint u = 3;
                    int next;
                    do
                    {
                        float c11 = H(u - 2, y - 1), c12 = H(u, y - 1), c13 = H(u - 2, y), c14 = H(u - 1, y), c15 = H(u, y), c16 = H(u - 2, y + 1);
                        float l158 = c11 - c14, l100 = c12 - c14, l12c = c13 - c14, l48 = c15 - c14, l10c = c16 - c14;
                        float c17 = H(u, y + 1);
                        float lcc = l48 * l194;
                        float lc8 = (l100 * s) - (l48 * s);
                        float lc4 = -(l194 * s);
                        float lc0 = -(l48 * s);
                        float lbc = (l48 * s) - (s * (c17 - c14));
                        float l94 = (l194 * l10c) - (l114 * l12c);
                        float l90 = -(l194 * s);
                        float la0 = (l194 * l12c) - (l158 * l194);
                        float l9c = l194 * l194;
                        float x1 = -(l194 * l12c) + (s * l12c), y1 = la0 + l94, z1 = l9c + l90;
                        o[at] = NearestNormal(x1, y1, z1, x1 * x1 + z1 * z1 + y1 * y1);
                        float x2 = lc0 + lcc, y2 = lbc + lc8, z2 = lb8 + lc4;
                        o[at + 1] = NearestNormal(x2, y2, z2, x2 * x2 + z2 * z2 + y2 * y2);
                        at += 2;
                        next = (int)u + 1;
                        u += 2;
                    } while (next <= n - 2);
                }
                at = (n - 1) * n + 1;
            }
        }
        // 0046FBED..004708DF: rows 2, 4 .. size - 2.
        at = n;
        if (1 < n - 2)
        {
            uint y = 2;
            do
            {
                if (0 < n + 1)
                {
                    float l194 = -s, l114 = l194, l1c = s * s, l10 = -(l114 * s);
                    for (uint u = 0; (int)u < n + 1; u += (uint)n)
                    {
                        float c20 = H(u - 1, y - 1), c21 = H(u, y - 1), c22 = H(u + 1, y - 1), c23 = H(u, y), c24 = H(u - 1, y + 1), c25 = H(u, y + 1);
                        float l158 = c20 - c23, l138 = c21 - c23, l100 = c22 - c23, l10c = c24 - c23, l3c = c25 - c23;
                        float c26 = H(u + 1, y + 1);
                        float lcc = (l138 * l194) - (l158 * l194);
                        float lc8 = -(l138 * l194);
                        float lc4 = l194 * l194;
                        float lc0 = (l100 * l194) - (l194 * l138);
                        float lbc = l138 * s;
                        float lb8 = -(l194 * s);
                        float l19c = s * l3c;
                        float l24 = l19c - (s * (c26 - c23));
                        float l20 = -l19c;
                        float l18 = (s * l10c) - l19c;
                        float l14 = l114 * l3c;
                        float x1 = lc0 + lcc, y1 = lbc + lc8, z1 = lb8 + lc4;
                        o[at] = NearestNormal(x1, y1, z1, z1 * z1 + y1 * y1 + x1 * x1);
                        float x2 = l18 + l24, y2 = l14 + l20, z2 = l10 + l1c;
                        o[at + n] = NearestNormal(x2, y2, z2, z2 * z2 + y2 * y2 + x2 * x2);
                        at += n - 1;
                    }
                }
                at += 3 - 2 * n;
                if (1 < n - 2)
                {
                    float l194 = -s, l114 = l194, l148 = s * s, l90 = l148, l6c = -(l114 * s);
                    uint k = 3;
                    int next;
                    do
                    {
                        float c29 = H(k - 2, y - 1), c30 = H(k - 1, y - 1), c31 = H(k, y - 1), c32 = H(k - 2, y), c33 = H(k - 1, y);
                        float c34 = H(k, y), c35 = H(k - 2, y + 1), c36 = H(k - 1, y + 1);
                        float l158 = c29 - c33, l138 = c30 - c33, l100 = c31 - c33, l12c = c32 - c33, l48 = c34 - c33, l10c = c35 - c33, l3c = c36 - c33;
                        float c37 = H(k, y + 1);
                        float l8c = (l138 * l194) - (l158 * l194);
                        float l88 = 0f - (l138 * l194);
                        float l84 = l194 * l194;
                        float l68 = (l100 * l194) - (l194 * l138);
                        float l64 = (l138 * s) - 0f;
                        float l60 = -(l194 * s);
                        float l5c = (l48 * l194) - 0f;
                        float l17c = l48 * s;
                        float l58 = (l100 * s) - l17c;
                        float l54 = -(l194 * s);
                        float la4 = 0f - l17c;
                        float l9c = l148;
                        float la0 = l17c - ((c37 - c33) * s);
                        float l19c = s * l3c;
                        float l98 = l19c - ((c37 - c33) * s);
                        float l94 = 0f - l19c;
                        float l74 = (s * l10c) - l19c;
                        float l70 = (l114 * l3c) - 0f;
                        float l80 = (s * l12c) - 0f;
                        float l7c = (l194 * l10c) - (l114 * l12c);
                        float l78 = -(l194 * s);
                        float l8 = (l194 * l12c) - (l158 * l194);
                        float l4 = l194 * l194;
                        float x1 = (0f - (l194 * l12c)) + l8c, y1 = l8 + l88, z1 = l4 + l84;
                        o[at] = NearestNormal(x1, y1, z1, x1 * x1 + z1 * z1 + y1 * y1);
                        float x2 = l5c + l68, y2 = l58 + l64, z2 = l54 + l60;
                        o[at + 1] = NearestNormal(x2, y2, z2, x2 * x2 + z2 * z2 + y2 * y2);
                        float x3 = l80 + l74, y3 = l7c + l70, z3 = l78 + l6c;
                        o[at + n] = NearestNormal(x3, y3, z3, x3 * x3 + z3 * z3 + y3 * y3);
                        float x4 = l98 + la4, y4 = l94 + la0, z4 = l90 + l9c;
                        o[at + n + 1] = NearestNormal(x4, y4, z4, x4 * x4 + z4 * z4 + y4 * y4);
                        at += 2;
                        next = (int)k + 1;
                        k += 2;
                    } while (next <= n - 2);
                }
                y += 2;
                at += n + 1;
            } while ((int)y <= n - 2);
        }
    }

    // 004733C0's word: max not below 255.96875 (00AE9AB4) gives 0x7FFF, above 1/256 (00AE9AAC) the bits >> 11 less 0x7000,
    // else 0 (unordered gives 0).
    private static ushort HorizonWord(float v)
        => v >= BitConverter.UInt32BitsToSingle(0x437FF800) ? (ushort)0x7FFF
            : v > BitConverter.UInt32BitsToSingle(0x3B800000) ? (ushort)((BitConverter.SingleToUInt32Bits(v) >> 11) - 0x7000) : (ushort)0;

    // 00473780 / 00473BC0 / 00472F80's byte: not below 248.0 (00AE9AB0) gives 0x7F, above 1/256 the bits >> 19 less 0x70.
    private static byte HorizonByte(float v)
        => v >= 248f ? (byte)0x7F
            : v > BitConverter.UInt32BitsToSingle(0x3B800000) ? (byte)((BitConverter.SingleToUInt32Bits(v) >> 19) - 0x70) : (byte)0;

    // The heights as 004733C0 reads them. Its right-hand pass starts one column past the sample unmasked, so the last
    // sample of the last row reads the word after the block (retail: heap slack of the +0x04 allocation, count * 2 + 0x3E
    // bytes, uninitialised). Deviation: that word reads as 0.
    private static int HeightWord(ushort[] h, uint index) => index < (uint)h.Length ? h[index] : 0;

    /// <summary>00473290(&amp;up, &amp;down, &amp;sides) (from its asm): count * 3 bytes each for up and down, count * 4 for
    /// sides; scale = +0x14 / +0x0C (FDIV); per row 004733C0(row, scale, sides) and 00473780(row, scale, down), then per
    /// row 00473BC0(row, scale, up).</summary>
    public void ComputeHorizons(out byte[] up, out byte[] down, out ushort[] sides)
    {
        var f = HeightField!;
        int n = (int)f.Size;
        up = new byte[f.Count * 3];
        down = new byte[f.Count * 3];
        sides = new ushort[f.Count * 2];
        float scale = f.ScaleZ / f.ScaleX;
        for (int row = 0; row < n; row++)
        {
            HorizonSides((uint)row, scale, sides, row * n * 2);
            HorizonRows((uint)row, scale, down, row * n * 3, false);
        }
        for (int row = 0; row < n; row++) HorizonRows((uint)row, scale, up, row * n * 3, true);
    }

    /// <summary>004733C0(row, scale, out) (from its asm): per sample of the row the four heights of its cell averaged
    /// (sum * 0.25), limit = (+0x08 - avg) * 2scale; then leftwards from the sample (c = col, col - 1 .. masked) and
    /// rightwards (c = col + 1 unmasked first, then masked) up to min(size, 0x80) steps: stop once k * max is not below
    /// the limit (k = 1, 3, 5 ..), v = ((h(r1, c) + h(r0, c)) * 0.5 - avg) * +0xE4[j - 1] * 2scale, max = 0.05 raised by
    /// any larger v; the two maxima as words.</summary>
    public void HorizonSides(uint row, float scale, ushort[] output, int at)
    {
        var f = HeightField!;
        var h = f.Heights;
        var e4 = FieldE4!;
        uint mask = f.Mask;
        int shift = f.Shift & 31;
        uint r0 = (mask & row) << shift, r1 = ((row + 1) & mask) << shift;
        uint steps = (f.Size > 0x80 ? 0x80u : f.Size) * 2;
        float twice = scale + scale;
        float start = BitConverter.UInt32BitsToSingle(0x3D4CCCCD);
        for (uint col = 0; col < f.Size; col++)
        {
            uint c1 = (col + 1) & mask;
            float avg = (float)(h[r1 + c1] + h[r0 + c1] + h[r1 + col] + h[r0 + col]) * 0.25f;
            float limit = ((float)f.MaxHeight - avg) * twice;
            float left = start, k = 1f;
            uint c = col;
            for (uint j = 1; j < steps; j += 2)
            {
                if (k * left >= limit) break;
                float v = (((float)(HeightWord(h, r1 + c) + HeightWord(h, r0 + c)) * 0.5f - avg) * e4[j - 1]) * twice;
                if (v > left) left = v;
                k = k + 2f;
                c = (c - 1) & mask;
            }
            output[at++] = HorizonWord(left);
            float right = start;
            k = 1f;
            c = col + 1;
            for (uint j = 1; j < steps; j += 2)
            {
                if (k * right >= limit) break;
                float v = (((float)(HeightWord(h, r1 + c) + HeightWord(h, r0 + c)) * 0.5f - avg) * e4[j - 1]) * twice;
                if (v > right) right = v;
                k = k + 2f;
                c = (c + 1) & f.Mask;
            }
            output[at++] = HorizonWord(right);
        }
    }

    /// <summary>00473780 (down, upward = false) and 00473BC0 (up, upward = true) (from their asm): per sample the cell
    /// average (sum * 0.25); then 12 rows from row + 1 (down, + size each step) or from row (up, - size each step), masked
    /// by +0x2C: the left diagonal h(r, (col - j) masked) and right h(r, (col + 1 + j) masked) as (h - avg) * 2scale *
    /// 0.70710683 (00AE9AE8) * +0xE4[2j], the centre (h(r, col + 1) + h(r, col)) * 0.5 as (c - avg) * 2scale * +0xE4[2j];
    /// three maxima from 0.05 as bytes (left, centre, right).</summary>
    public void HorizonRows(uint row, float scale, byte[] output, int at, bool upward)
    {
        var f = HeightField!;
        var h = f.Heights;
        var e4 = FieldE4!;
        uint mask = f.Mask, size = f.Size, last = (uint)f.LastIndex;
        int shift = f.Shift & 31;
        uint r0 = (mask & row) << shift, r1 = ((row + 1) & mask) << shift;
        float twice = scale + scale;
        float diagonal = twice * BitConverter.UInt32BitsToSingle(0x3F3504F4);
        float start = BitConverter.UInt32BitsToSingle(0x3D4CCCCD);
        for (uint col = 0; col < size; col++)
        {
            uint c1 = (col + 1) & mask;
            float avg = (float)(h[r1 + c1] + h[r0 + c1] + h[r1 + col] + h[r0 + col]) * 0.25f;
            float mL = start, mC = start, mR = start;
            uint left = col, right = c1, r = upward ? r0 : r1;
            for (int j = 0; j < 12; j++)
            {
                float e = e4[j * 2];
                float hL = h[r + (left & mask)];
                float centre = (float)(h[r + c1] + h[r + col]) * 0.5f;
                float hR = h[r + (right & mask)];
                float vL = ((hL - avg) * diagonal) * e;
                float vC = ((centre - avg) * twice) * e;
                float vR = ((hR - avg) * diagonal) * e;
                if (vL > mL) mL = vL;
                if (vC > mC) mC = vC;
                if (vR > mR) mR = vR;
                left--;
                right++;
                r = (upward ? r - size : r + size) & last;
            }
            output[at++] = HorizonByte(mL);
            output[at++] = HorizonByte(mC);
            output[at++] = HorizonByte(mR);
        }
    }

    // 00AE97C4 / 00AE97E4: the four direction pairs 00472F80 projects the normal on; 00472F80's stack constants per pair.
    private static readonly uint[] DirectionA = [0xBE95F61A, 0xBF3504F3, 0xBF3504F3, 0xBE95F61A];
    private static readonly uint[] DirectionB = [0x3F3504F3, 0x3E95F61A, 0xBE95F61A, 0xBF3504F3];
    private static readonly uint[] DirectionWeight = [0x3F8A8BD4, 0x40273D75, 0x40273D75, 0x3F8A8BD4];

    /// <summary>00472F80(&amp;r, &amp;g, &amp;b, horizons, normal, colour) (from its asm): the eight horizon bytes reordered
    /// (1, 5, 3, 6, 0, 4, 2, 7); the normal n = +0x1FC[normal]; per pair k: d = a * n.y - b * n.x, slot k when d &gt; 0
    /// (else k + 4), the byte of |d| / (|n.z * b| * w) raising that slot; the shade tables summed (slot k, its byte) per
    /// component in slot order; D = (sum.y * n.y + sum.z * n.z) + sum.x * n.x; per colour channel c: D / (1 - (1 - D) * c),
    /// the larger of it and 0.0019531... (00AE9AD8, double), plus 32768.0 (00AE9AD4), its low byte less 1.</summary>
    public void ShadeVertex(int i, ReadOnlySpan<byte> p, int normal, float c0, float c1, float c2)
    {
        Span<byte> b = [p[1], p[5], p[3], p[6], p[0], p[4], p[2], p[7]];
        var t = Field1FC;
        float nx = t[normal * 3], ny = t[normal * 3 + 1], nz = t[normal * 3 + 2];
        for (int k = 0; k < 4; k++)
        {
            float a = BitConverter.UInt32BitsToSingle(DirectionA[k]), bb = BitConverter.UInt32BitsToSingle(DirectionB[k]);
            float zb = nz * bb;
            float d = (a * ny) - (bb * nx);
            int slot = d > 0f ? k : k + 4;
            float r = MathF.Abs(d) / (MathF.Abs(zb) * BitConverter.UInt32BitsToSingle(DirectionWeight[k]));
            byte q = HorizonByte(r);
            if (b[slot] > q) q = b[slot];
            b[slot] = q;
        }
        float sx = 0f, sy = 0f, sz = 0f;
        for (int k = 0; k < 8; k++)
        {
            int e = k * 0x300 + b[k] * 3;
            sx = sx + ShadeTables[e];
            sy = sy + ShadeTables[e + 1];
            sz = sz + ShadeTables[e + 2];
        }
        float dd = (sy * ny + sz * nz) + sx * nx;
        float rest = 1f - dd;
        Field1F0![i] = ShadeByte(dd / (1f - rest * c0));
        Field1F4![i] = ShadeByte(dd / (1f - rest * c1));
        Field1F8![i] = ShadeByte(dd / (1f - rest * c2));
    }

    private static byte ShadeByte(float v)
    {
        double floor = BitConverter.UInt64BitsToDouble(0x3F6000080D9594D2);
        float sum = (double)v > floor ? v + 32768f : (float)(floor + 32768.0);
        return (byte)(BitConverter.SingleToUInt32Bits(sum) - 1);
    }

    // 00470F80's decode of an averaged horizon word: the float of bits ((w + 0x77000) << 11) | 0x7FF, FPATAN against 1.0
    // (extended), times 41720.875 (00AE9AD0 / 00AE9ACC float, 00AE9AC0 double: the same value), __ftol, the low word.
    private static ushort HorizonAngle(uint w)
    {
        float x = BitConverter.UInt32BitsToSingle(((w + 0x77000u) << 11) | 0x7FFu);
        float v = (float)(Math.Atan(x) * 41720.875);
        return (ushort)(long)v;
    }

    /// <summary>00470F80(up, down, sides) (from its asm and decompile): per vertex in row order (index i = y * size + x)
    /// the samples it averages: an inner vertex its own sample; on the borders the own sample and the wrapped one
    /// (columns 0 and +0x28, or size - 1 and +0x28 &amp; size; rows likewise), the corners four. The sides words averaged
    /// (sum &gt;&gt; 1 or 2) give +0x1E8 / +0x1EC (HorizonAngle) and the first two horizon bytes (their high bytes); up /
    /// down bytes averaged the same give bytes 2..7 (up[1], down[1], up[0], down[2], down[0], up[2]); the colour map
    /// pixel (y &lt;&lt; +0x1C) + x of +0x1210 as bytes 2, 1, 0 times 1/255 (00AE981C); then 00472F80 with +0x1E4[i].
    /// Size 1 (which retail runs past) is not covered.</summary>
    public void ShadeVertices(byte[] up, byte[] down, ushort[] sides)
    {
        var f = HeightField!;
        uint size = f.Size, mask = f.Mask, wrap = f.Mask & f.Size;
        int shift = f.Shift & 31;
        var rgb = ColorMapRgb!;
        float k255 = BitConverter.UInt32BitsToSingle(0x3B808080);
        Span<byte> p = stackalloc byte[8];
        Span<uint> cols = stackalloc uint[2], rows = stackalloc uint[2];
        int i = 0;
        for (uint y = 0; y < size; y++)
        {
            int nr;
            if (y == 0) { rows[0] = 0; rows[1] = mask; nr = 2; }
            else if (y == size - 1) { rows[0] = mask & (size - 1); rows[1] = wrap; nr = 2; }
            else { rows[0] = y; nr = 1; }
            for (uint x = 0; x < size; x++, i++)
            {
                int nc;
                if (x == 0) { cols[0] = 0; cols[1] = mask; nc = 2; }
                else if (x == size - 1) { cols[0] = size - 1; cols[1] = wrap; nc = 2; }
                else { cols[0] = x; nc = 1; }
                int shiftBy = (nr == 2 ? 1 : 0) + (nc == 2 ? 1 : 0);
                uint w0 = 0, w1 = 0, u0 = 0, u1 = 0, u2 = 0, d0 = 0, d1 = 0, d2 = 0;
                for (int ry = 0; ry < nr; ry++)
                    for (int cx = 0; cx < nc; cx++)
                    {
                        uint sIndex = (rows[ry] << shift) + cols[cx];
                        w0 += sides[sIndex * 2];
                        w1 += sides[sIndex * 2 + 1];
                        u0 += up[sIndex * 3];
                        u1 += up[sIndex * 3 + 1];
                        u2 += up[sIndex * 3 + 2];
                        d0 += down[sIndex * 3];
                        d1 += down[sIndex * 3 + 1];
                        d2 += down[sIndex * 3 + 2];
                    }
                w0 = (w0 >> shiftBy) & 0xFFFF;
                w1 = (w1 >> shiftBy) & 0xFFFF;
                BinaryPrimitives.WriteUInt16LittleEndian(Field1E8.AsSpan(i * 2), HorizonAngle(w0));
                BinaryPrimitives.WriteUInt16LittleEndian(Field1EC.AsSpan(i * 2), HorizonAngle(w1));
                p[0] = (byte)(w0 >> 8);
                p[1] = (byte)(w1 >> 8);
                p[2] = (byte)(u1 >> shiftBy);
                p[3] = (byte)(d1 >> shiftBy);
                p[4] = (byte)(u0 >> shiftBy);
                p[5] = (byte)(d2 >> shiftBy);
                p[6] = (byte)(d0 >> shiftBy);
                p[7] = (byte)(u2 >> shiftBy);
                int pixel = (int)(((y << shift) + x) * 3);
                float c0 = (float)rgb[pixel + 2] * k255, c1 = (float)rgb[pixel + 1] * k255, c2 = (float)rgb[pixel] * k255;
                ShadeVertex(i, p, Field1E4![i], c0, c1, c2);
            }
        }
    }
}
