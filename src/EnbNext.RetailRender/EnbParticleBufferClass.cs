using System.Numerics;
using System.Runtime.CompilerServices;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>ParticlePropertyStruct&lt;T&gt; as the buffer's setters read it and its getter 00962AC0 fills it: the start, the
/// random (a T), the key count, the key times in seconds and the key values (count each).</summary>
public sealed class EnbParticleProperty<T> where T : struct
{
    public T Start;
    public T Rand;
    public uint NumKeyFrames;
    public float[]? KeyTimes;
    public T[]? Values;
}

/// <summary>The emitter line properties 009BE950 reads (7 words): +0 the flags (bits 0..3, the mapping mode in the top
/// byte), +4 the subdivision level, +8 the noise amplitude, +0xC the merge abort factor, +0x10 the texture tile factor,
/// +0x14 / +0x18 the U / V offset rates per second.</summary>
public struct EnbParticleLineProperties
{
    public uint Flags;
    public uint SubdivisionLevel;
    public float NoiseAmplitude;
    public float MergeAbortFactor;
    public float TextureTileFactor;
    public float UPerSec;
    public float VPerSec;

    /// <summary>00B11DF0: {0, 0, 0, 1.5f, 1.0f, 0, 0}.</summary>
    public static EnbParticleLineProperties Default => new() { MergeAbortFactor = 1.5f, TextureTileFactor = 1f };
}

/// <summary>The 0x5C line group of render modes 3 / 4 (vtable 00B12CB0; constructor 0097B6D0): +4..+0x1C the counted
/// arrays, +0x24 the texture, +0x28 the shader, +0x2C the flags, +0x34..+0x40 1.0f, +0x58 the mode.</summary>
public sealed unsafe class EnbLineGroupClass
{
    /// <summary>The fields without a reference, at their places in retail's object: one block of the retail heap from the constructor to the destructor. The names below lead there; after the
    /// destructor there is none, and a look at one is a fault.</summary>
    private struct State
    {
        /// <summary>+4..+0x1C: the counted arrays the destructor releases, 0 after the constructor.</summary>
        public EnbShareBuffer<Vector3> Positions, Tails;
        public EnbShareBuffer<Vector4> Colours, Words;
        public EnbShareBuffer<int> Table;
        public EnbShareBuffer<float> Sizes, Us;
        /// <summary>+0x20: the count Set_Arrays 0097B820 stores, 0 after the constructor (the destructor does not
        /// release it).</summary>
        public int Field20;
        /// <summary>+0x28: the preset DAT_00C010F8 after the constructor.</summary>
        public uint Shader;
        /// <summary>+0x2C.</summary>
        public int Flags;
        /// <summary>+0x30: the size used without a size array (0097B940), 0 after the constructor.</summary>
        public float DefaultSize;
        /// <summary>+0x34..+0x3C: the colour used without a colour array (0097B960); +0x40: the alpha used without an
        /// alpha array (0097B9E0); 1.0f each after the constructor.</summary>
        public EnbInline4<float> Field34;
        /// <summary>+0x44: the u used without a u array (0097BA00), 0 after the constructor.</summary>
        public float DefaultU;
        /// <summary>+0x48..+0x54: the four dwords 0097B9A0 copies, 0 after the constructor.</summary>
        public EnbInline4<int> Field48;
        /// <summary>+0x58 (0097BAD0).</summary>
        public int Mode;
    }

    private State* _state = MakeState();

    private static State* MakeState()
    {
        var state = EnbRetailHeap.AllocateMemory<State>();
        *state = default;
        state->Shader = EnbPointGroupClass.PresetShaderC010F8;
        return state;
    }

    private void FreeState()
    {
        EnbRetailHeap.FreeMemory(_state);
        _state = null;
    }

    public ref EnbShareBuffer<Vector3> Positions => ref _state->Positions;
    public ref EnbShareBuffer<Vector3> Tails => ref _state->Tails;
    public ref EnbShareBuffer<Vector4> Colours => ref _state->Colours;
    public ref EnbShareBuffer<Vector4> Words => ref _state->Words;
    public ref EnbShareBuffer<int> Table => ref _state->Table;
    public ref EnbShareBuffer<float> Sizes => ref _state->Sizes;
    public ref EnbShareBuffer<float> Us => ref _state->Us;
    public ref int Field20 => ref _state->Field20;
    public ref uint Shader => ref _state->Shader;
    public ref int Flags => ref _state->Flags;
    public ref float DefaultSize => ref _state->DefaultSize;
    public ref EnbInline4<float> Field34 => ref _state->Field34;
    public ref float DefaultU => ref _state->DefaultU;
    public ref EnbInline4<int> Field48 => ref _state->Field48;
    public ref int Mode => ref _state->Mode;

    /// <summary>+0x24 (a reference).</summary>
    public EnbTextureClass? Texture;
    /// <summary>Set when the scalar deleting destructor ran with bit 0.</summary>
    public bool Freed { get; private set; }

    public EnbLineGroupClass() => Field34.AsSpan().Fill(1f);

    /// <summary>0097BA20(bit, on): bit (mod 32) of +0x2C set or cleared.</summary>
    public void SetFlag(byte bit, bool on) => Flags = on ? Flags | (1 << (bit & 31)) : Flags & ~(1 << (bit & 31));

    /// <summary>0097BA60(texture): the new one gains a reference (when not null), the old one is released, then +0x24.</summary>
    public void SetTexture(EnbTextureClass? texture)
    {
        texture?.AddRef();
        Texture?.ReleaseRef();
        Texture = texture;
    }

    /// <summary>0097BA90: +0x24, which gains a reference when not null.</summary>
    public EnbTextureClass? GetTexture()
    {
        Texture?.AddRef();
        return Texture;
    }

    /// <summary>0097B940(size): +0x30 = size (a dword copy).</summary>
    public void SetDefaultSize(float size) => DefaultSize = size;

    /// <summary>0097B960(&amp;colour): +0x34..+0x3C = the three dwords.</summary>
    public void SetDefaultColor(Vector3 color)
    {
        Field34[0] = color.X;
        Field34[1] = color.Y;
        Field34[2] = color.Z;
    }

    /// <summary>0097B9E0(alpha): +0x40 = alpha (a dword copy).</summary>
    public void SetDefaultAlpha(float alpha) => Field34[3] = alpha;

    /// <summary>0097BA00(u): +0x44 = u (a dword copy).</summary>
    public void SetDefaultU(float u) => DefaultU = u;

    /// <summary>0097B9A0(&amp;four): +0x48..+0x54 = the four dwords.</summary>
    public void SetField48(ReadOnlySpan<int> four) => four[..4].CopyTo(Field48.AsSpan());

    /// <summary>Set_Arrays 0097B820(positions, tails, colours, +0x1F8 words, active point table, sizes, u, count): for
    /// +4..+0x1C in that order the new array gains a reference (when not null), the old one is released, the slot is
    /// stored; then +0x20 = count, except that without a table (+0x14) a negative count becomes the positions' count
    /// (+4's +0xC, read without a null test).</summary>
    public void SetArrays(EnbShareBuffer<Vector3> positions, EnbShareBuffer<Vector3> tails, EnbShareBuffer<Vector4> colors, EnbShareBuffer<Vector4> words, EnbShareBuffer<int> table,
        EnbShareBuffer<float> sizes, EnbShareBuffer<float> us, int count)
    {
        EnbShareBuffer.Assign(ref Positions, positions);
        EnbShareBuffer.Assign(ref Tails, tails);
        EnbShareBuffer.Assign(ref Colours, colors);
        EnbShareBuffer.Assign(ref Words, words);
        EnbShareBuffer.Assign(ref Table, table);
        EnbShareBuffer.Assign(ref Sizes, sizes);
        EnbShareBuffer.Assign(ref Us, us);
        if (Table.IsNull && count < 0) count = Positions.IsNull ? throw new InvalidOperationException("no points") : Positions.Length;
        Field20 = count;
    }

    // 00AEA8AC: the opacity limit of the colour constants.
    private static readonly float OpaqueLimit = BitConverter.UInt32BitsToSingle(0x3F7F0069);

    // The static directions 0097BAF0 builds once (guard bits 1 / 2 / 4 of 00C076C8): (FCOS a, FSIN a, 0) of the float
    // angles 0x3FC90FDB (pi / 2), 0x406A9280 (7 pi / 6), 0x40B84E89 (11 pi / 6), each stored as floats.
    private static Vector3 Direction(uint angleBits)
    {
        float a = BitConverter.UInt32BitsToSingle(angleBits);
        return new Vector3((float)Math.Cos(a), (float)Math.Sin(a), 0f);
    }

    /// <summary>00C07658 / 00C07668 / 00C07678.</summary>
    public static readonly Vector3 Direction0 = Direction(0x3FC90FDB), Direction1 = Direction(0x406A9280),
        Direction2 = Direction(0x40B84E89);

    /// <summary>Render 0097BAF0(rinfo, transform) (RET 8; rinfo is not read): nothing without a count (+0x20). +0x28
    /// gains 0x80000; any of +0x34..+0x40 not above 00AEA8AC makes the colour not opaque; with no colour array (+0xC),
    /// opaque and a texture the shader loses 0x1C00, else 0x1800 off and 0x400 on; 0x10000 follows the texture. The
    /// material preset 0 (00930F60(0), its reference released after), the shader, stage 0's texture. Sorting = shader
    /// 0xE0, not 0x40000, and triangle sorting. The static directions copied; the view cache (or the identity with
    /// 0x80000) saved; 0097C900. Mode 0: 4 vertices, 12 indices, 4 triangles a line; mode 1: 6, 24, 8. A dynamic IB
    /// (type 2 + sorting) filled by 0097C1D0, a dynamic VB (same type, 0x252) by 0097C360; 00924FF0(ib, 0), 00924F60(vb);
    /// DrawTriangleList(0, triangles, 0, vertices) or 009832B0 (InsertTriangles with a zero sphere). The saved view
    /// written back (0x80000 off, 2 on); the VB then the IB retired.</summary>
    public void Render(ref EnbRenderInfoClass rinfo, in EnbMatrix3D transform)
    {
        if (Field20 == 0) return;
        Shader |= 0x80000u;
        bool opaque = Field34[0] > OpaqueLimit && Field34[1] > OpaqueLimit && Field34[2] > OpaqueLimit
            && Field34[3] > OpaqueLimit;
        if (Colours.IsNull && opaque && Texture is not null) Shader &= 0xFFFFE3FFu;
        else Shader = Shader & 0xFFFFE7FFu | 0x400u;
        Shader = Texture is null ? Shader & 0xFFFEFFFFu : Shader | 0x10000u;

        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        var material = EnbVertexMaterialPresets.Get(0);
        dx8.SetMaterial(material);
        dx8.SetShader(Shader);
        dx8.SetTexture(0, Texture);
        material.ReleaseRef();
        bool sorting = (Shader & 0xE0) != 0 && (Shader & 0x40000) == 0 && (EnbWW3D.MeshRenderer?.TriangleSorting ?? false);

        Span<Vector3> dirs = [Direction0, Direction1, Direction2];
        var savedView = (dx8.Dirty & EnbDX8DirtyMask.ViewIdentity) == 0 ? dx8.View : Matrix4x4.Identity;
        SetTransforms(dx8, savedView, transform, dirs);

        int vertices = 0, indices = 0, triangles = 0;
        if (Mode == 0)
        {
            vertices = Field20 * 4;
            indices = Field20 * 0xC;
            triangles = vertices;
        }
        else if (Mode == 1)
        {
            vertices = Field20 * 6;
            indices = Field20 * 0x18;
            triangles = Field20 * 8;
        }
        int type = (sorting ? 1 : 0) + 2;
        var ib = new EnbDynamicIBAccess(dx8, type, (ushort)indices);
        FillIndices(ib.Lock());
        ib.Unlock();
        var vb = new EnbDynamicVBAccess(dx8, type, 0x252, (ushort)vertices);
        FillVertices(vb.Lock(), dirs);
        vb.Unlock();
        dx8.SetDynamicIndexBuffer(ib, 0);
        dx8.SetDynamicVertexBuffer(vb);
        if (!sorting) dx8.DrawTriangleList(0, triangles, 0, vertices);
        else
            EnbWW3D.SortingRenderer!
                .InsertTriangles(dx8, true, new EnbSphereClass(), 0, triangles, 0, vertices);
        dx8.SetViewTransform(savedView);
        vb.Retire();
        ib.Retire();
    }

    /// <summary>0097C900(&amp;saved view, transform, directions): with +0x2C bit 0 the directions go through A = the
    /// transform's 3x3 (008C3AA0) and B = the saved view's transposed 3x3 (008C3AE0) in the asm's sum order
    /// (0097CA00..0097CB37), and the world becomes the transform (dirty 1 on, 0x40000 off); otherwise world and view
    /// the identity (00C07688; dirty 3 on, 0x40000 / 0x80000 off).</summary>
    public void SetTransforms(EnbDX8Wrapper dx8, in Matrix4x4 view, in EnbMatrix3D t, Span<Vector3> dirs)
    {
        if ((Flags & 1) == 0)
        {
            dx8.RestoreWorldAndView(Matrix4x4.Identity, Matrix4x4.Identity);
            return;
        }
        TransformDirections(dirs, view, t);
        dx8.SetWorldTransform(new Matrix4x4(t.M11, t.M21, t.M31, 0f, t.M12, t.M22, t.M32, 0f, t.M13, t.M23, t.M33, 0f,
            t.M14, t.M24, t.M34, 1f));
    }

    /// <summary>The direction loop of 0097C900 (the three loaded first, then x, y, z stored).</summary>
    public static void TransformDirections(Span<Vector3> dirs, in Matrix4x4 v, in EnbMatrix3D t)
    {
        float a00 = t.M11, a01 = t.M12, a02 = t.M13, a10 = t.M21, a11 = t.M22, a12 = t.M23, a20 = t.M31, a21 = t.M32,
            a22 = t.M33;
        float b00 = v.M11, b01 = v.M21, b02 = v.M31, b10 = v.M12, b11 = v.M22, b12 = v.M32, b20 = v.M13, b21 = v.M23,
            b22 = v.M33;
        float c18 = ((b11 * a10) + (a00 * b10)) + (b12 * a20);
        float c1c = ((a01 * b10) + (b12 * a21)) + (b11 * a11);
        float c20 = ((b12 * a22) + (b11 * a12)) + (a02 * b10);
        float c08 = ((b01 * a10) + (b00 * a00)) + (b02 * a20);
        float c0c = ((a01 * b00) + (b02 * a21)) + (b01 * a11);
        float c10 = ((b02 * a22) + (b01 * a12)) + (b00 * a02);
        float zx = ((a00 * b20) + (b21 * a10)) + (b22 * a20);
        float zy = ((b21 * a11) + (b22 * a21)) + (a01 * b20);
        float zz = ((b20 * a02) + (b22 * a22)) + (b21 * a12);
        for (int k = 0; k < 3; k++)
        {
            var d = dirs[k];
            float x = ((d.X * c08) + (d.Y * c18)) + (d.Z * zx);
            float y = ((d.X * c0c) + (d.Z * zy)) + (d.Y * c1c);
            float z = ((d.X * c10) + (zz * d.Z)) + (d.Y * c20);
            dirs[k] = new Vector3(x, y, z);
        }
    }

    /// <summary>0097C1D0: mode 0, per line b = 4k: (b, b+2, b+1) (b, b+3, b+2) (b, b+1, b+3) (b+1, b+2, b+3); mode 1,
    /// b = 6k: (b, b+1, b+2) (b, b+3, b+1) (b+1, b+3, b+4) (b+1, b+4, b+5) (b+1, b+5, b+2) (b, b+2, b+5) (b, b+5, b+3)
    /// (b+3, b+5, b+4); a 16-bit counter compared with +0x20, 16-bit indices.</summary>
    public void FillIndices(Span<ushort> ib)
    {
        int at = 0;
        if (Mode == 0)
        {
            if (0 < Field20)
            {
                ushort k = 0, b = 0;
                do
                {
                    ReadOnlySpan<ushort> q = [b, (ushort)(b + 2), (ushort)(b + 1), b, (ushort)(b + 3), (ushort)(b + 2), b,
                        (ushort)(b + 1), (ushort)(b + 3), (ushort)(b + 1), (ushort)(b + 2), (ushort)(b + 3)];
                    q.CopyTo(ib[at..]);
                    at += 12;
                    b += 4;
                    k++;
                } while (k < Field20);
            }
        }
        else if (Mode == 1 && 0 < Field20)
        {
            ushort k = 0, b = 0;
            do
            {
                ushort b1 = (ushort)(b + 1), b2 = (ushort)(b + 2), b3 = (ushort)(b + 3), b4 = (ushort)(b + 4),
                    b5 = (ushort)(b + 5);
                ReadOnlySpan<ushort> q = [b, b1, b2, b, b3, b1, b1, b3, b4, b1, b4, b5, b1, b5, b2, b, b2, b5, b, b5, b3, b3, b5, b4];
                q.CopyTo(ib[at..]);
                at += 24;
                b += 6;
                k++;
            } while (k < Field20);
        }
    }

    /// <summary>0097C360(vb, directions): the constants first (size +0x30, u +0x44 and the tail colour +0x48..+0x54
    /// copied by MOV, the head colour +0x34..+0x40 by FLD / FSTP); per line i the index (+0x14 table, else i), then size
    /// (+0x18, FLD / FSTP), head colour (+0xC, MOV), u (+0x1C, FLD / FSTP) and tail colour (+0x10, MOV) from their
    /// arrays when present, the tail point (+8) and the point (+4). The FLD / FSTP copies go through
    /// <see cref="EnbX87.FldFstp"/> on the int bits (a signalling NaN is stored quiet); u reaches the vertex by MOV. Mode 0:
    /// the tail point (tail colour, v 1.0) then point + size * direction k for k = 0..2 (head colour, v 0); mode 1:
    /// the three head vertices (v 0) then tail point + size * direction k (tail colour, v 1.0). Stride 0x2C; colour at
    /// +0x18 packed under chop (B | A &lt;&lt; 24 | R &lt;&lt; 16 | G &lt;&lt; 8), u at +0x1C, v at +0x20; the normal is
    /// not written.</summary>
    public void FillVertices(Span<byte> vb, ReadOnlySpan<Vector3> dirs)
    {
        int sizeBits = BitConverter.SingleToInt32Bits(DefaultSize), uBits = BitConverter.SingleToInt32Bits(DefaultU);
        var head = new Vector4(HeadWord(0), HeadWord(1), HeadWord(2), HeadWord(3));
        var tail = new Vector4(BitConverter.Int32BitsToSingle(Field48[0]), BitConverter.Int32BitsToSingle(Field48[1]),
            BitConverter.Int32BitsToSingle(Field48[2]), BitConverter.Int32BitsToSingle(Field48[3]));
        Span<Vector3> points = Positions, tails = Tails;
        Span<Vector4> colours = Colours, words = Words;
        Span<int> table = Table;
        Span<float> sizes = Sizes, us = Us;
        int at = 0;
        for (int i = 0; i < Field20; i++)
        {
            int idx = Table.IsNull ? i : table[i];
            if (!Sizes.IsNull) sizeBits = EnbX87.FldFstp(BitConverter.SingleToInt32Bits(sizes[idx]));
            if (!Colours.IsNull) head = colours[idx];
            if (!Us.IsNull) uBits = EnbX87.FldFstp(BitConverter.SingleToInt32Bits(us[idx]));
            float size = BitConverter.Int32BitsToSingle(sizeBits);
            if (!Words.IsNull) tail = words[idx];
            var tailPoint = tails[idx];
            var point = points[idx];
            if (Mode == 0)
            {
                WriteVertex(vb, ref at, tailPoint, tail, uBits, 1f);
                for (int k = 0; k < 3; k++) WriteVertex(vb, ref at, Spread(point, dirs[k], size), head, uBits, 0f);
            }
            else if (Mode == 1)
            {
                for (int k = 0; k < 3; k++) WriteVertex(vb, ref at, Spread(point, dirs[k], size), head, uBits, 0f);
                for (int k = 0; k < 3; k++) WriteVertex(vb, ref at, Spread(tailPoint, dirs[k], size), tail, uBits, 1f);
            }
        }
    }

    // x = size * d.x + p.x; y = p.y + size * d.y; z = p.z + size * d.z (each product rounded first).
    private static Vector3 Spread(Vector3 p, Vector3 d, float size)
    {
        float x = size * d.X + p.X, sy = size * d.Y, sz = size * d.Z;
        return new Vector3(x, p.Y + sy, p.Z + sz);
    }

    // 0097C37D..0097C3BB: FLD [+0x34 + 4k] / FSTP into the head colour local.
    private float HeadWord(int k) => BitConverter.Int32BitsToSingle(EnbX87.FldFstp(BitConverter.SingleToInt32Bits(Field34[k])));

    private static void WriteVertex(Span<byte> vb, ref int at, Vector3 p, Vector4 c, int uBits, float v)
    {
        var s = vb[at..];
        System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(s, p.X);
        System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(s[4..], p.Y);
        System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(s[8..], p.Z);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(s[0x18..],
            EnbBoxRenderObjClass.PackColour(new Vector3(c.X, c.Y, c.Z), c.W));
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(s[0x1C..], uBits);
        System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(s[0x20..], v);
        at += 0x2C;
    }

    /// <summary>0097BAB0(&amp;shader): +0x28 = *shader.</summary>
    public void SetShader(uint shader) => Shader = shader;

    /// <summary>0097C1B0: the triangles: four for each line, eight in mode 1, none in a mode there is not.</summary>
    public int GetNumPolys() => Mode switch { 0 => Field20 << 2, 1 => Field20 << 3, _ => 0 };

    /// <summary>0097BAD0: +0x58 = mode.</summary>
    public void SetMode(int mode) => Mode = mode;

    /// <summary>0097B730(flags): 0097B750 (+4..+0x1C released in order and cleared, then the texture +0x24), then
    /// FreeMemory when bit 0 is set.</summary>
    public void ScalarDeletingDestructor(byte flags)
    {
        EnbShareBuffer.Release(ref Positions);
        EnbShareBuffer.Release(ref Tails);
        EnbShareBuffer.Release(ref Colours);
        EnbShareBuffer.Release(ref Words);
        EnbShareBuffer.Release(ref Table);
        EnbShareBuffer.Release(ref Sizes);
        EnbShareBuffer.Release(ref Us);
        Texture?.ReleaseRef();
        Texture = null;
        FreeState();
        if ((flags & 1) != 0) Freed = true;
    }
}

/// <summary>ParticleBufferClass (0x2B8 bytes, Class_ID 0x10; vtables 00B11E64 / 00B11E50 at +8 / 00B11E4C at +0x10; the
/// object a particle emitter keeps at +0xF8). +0x8C the new-particle queue (0x20 a particle), +0x9C the render mode (0
/// / 1 point group, 2 segment line, 3 / 4 line group), +0xA0 the frame mode, +0xA4 the acceleration, +0xB0 its flag,
/// +0xB4 the maximum age (ms), +0xB8 the update time, +0xBC the emitter-dead byte, +0xC0 the maximum size, +0xC4 the
/// particle count, +0xC8..+0xD8 the ring indices and counts, +0xDC..+0xF0 the box, +0xF4 its dirty byte; the key tables
/// +0xF8 (colour), +0x108 (opacity), +0x118 (size), +0x128 (rotation), +0x13C (frame), +0x14C (blur time); their random
/// tables +0x16C..+0x1A0; the randoms +0x1A4..+0x1C4; the renderers +0x1C8 / +0x1CC / +0x1D0; the share buffers
/// +0x1D4..+0x204; +0x208 the ping-pong byte, +0x20C the velocities, +0x210 the time stamps, +0x214 the emitter, +0x218
/// the LOD level, +0x21C the LOD count (0x11), +0x220 the costs, +0x264 the values, +0x2AC the LOD bias, +0x2B0 the
/// projected area. (the slots of 00B11E64, 0095EF40, 00962AC0, 0095ED60, 0095E8B0), 0095F550, 0095F970, 0095FE50,
/// 0095D430, the renderers' setters, 008C8F30 (raw 0095EF40 / 0095F550, the refs of DAT_00C06A88) (raw 0095BA90 /
/// 0095F970 / 0095FE50 / 00962AC0 / 0095ED60, 009C2B50, 009BE930), 0097B730 / 0097B750, 0095BA90, 00960470, 00960920.
/// 00B11E64 ends with vt+0x1C4 (00942090); the dwords from 00B12028 on are the vtables of 0095DDE0's three static lists
/// (00B12028 the group ids: scalar deleting destructor 00963BF0, then 00963A20 / 009639F0; 00B12034 the colours:
/// 00963B50, 009638B0; 00B12040 the points: 00963AF0), whose resizes always return true (<see
/// cref="SegLinePoints"/>).</summary>
public sealed unsafe class EnbParticleBufferClass : EnbRenderObjClass
{
    /// <summary>+0x220 and +0x264 stand inside the object, as in retail.</summary>
    [InlineArray(0x11)]
    public struct CostArray { private float _first; }

    [InlineArray(0x12)]
    public struct ValueArray { private float _first; }

    /// <summary>DAT_00C06A88: the particles' own generator, seeded with 0x1105 by its CRT initializer 0095BA80 (009D03B0).</summary>
    public static readonly EnbRandomGenerator Random = new(0x1105);
    /// <summary>DAT_00C07470: constructions minus destructions.</summary>
    public static int LiveCount;

    /// <summary>00AE73B4.</summary>
    private const float Thousand = 1000f;
    /// <summary>00AE7930.</summary>
    private const float Half = 0.5f;
    /// <summary>00AE7E14 (0x3A83126F).</summary>
    private static readonly float Milliseconds = BitConverter.UInt32BitsToSingle(0x3A83126F);
    /// <summary>00B11DE8 / 00B12064 (0x30000000): 2^-31.</summary>
    private static readonly float RandomScale = BitConverter.UInt32BitsToSingle(0x30000000);
    /// <summary>00B12068 (0x2B03126F): 0.001f * 2^-31.</summary>
    private static readonly float RotationRandomScale = BitConverter.UInt32BitsToSingle(0x2B03126F);
    /// <summary>00B11E30 / 00B11E34 (0x3B79096C): the colour and opacity random thresholds.</summary>
    private static readonly float ColorThreshold = BitConverter.UInt32BitsToSingle(0x3B79096C);
    /// <summary>00B11E38 (0x2B8CBCCC).</summary>
    private static readonly float SizeThreshold = BitConverter.UInt32BitsToSingle(0x2B8CBCCC);
    /// <summary>00B11E3C / 00B11E40 (0x3991A2B4).</summary>
    private static readonly float RotationThreshold = BitConverter.UInt32BitsToSingle(0x3991A2B4);
    /// <summary>00B11E44 (0x3DCCCCCD).</summary>
    private static readonly float FrameThreshold = BitConverter.UInt32BitsToSingle(0x3DCCCCCD);
    /// <summary>00B11E48 (0x3727C5AC).</summary>
    private static readonly float BlurThreshold = BitConverter.UInt32BitsToSingle(0x3727C5AC);
    /// <summary>00AE7928 (0x358637BD).</summary>
    private static readonly float MinCost = BitConverter.UInt32BitsToSingle(0x358637BD);
    /// <summary>00AE7840 (0x38D1B717).</summary>
    private static readonly float MinCostForValue = BitConverter.UInt32BitsToSingle(0x38D1B717);

    /// <summary>The fields without a reference, at their places in retail's object: one block of the retail heap from the constructor to the destructor. The names below lead there; after the
    /// destructor there is none, and a look at one is a fault.</summary>
    private struct State
    {
        /// <summary>+0x8C: AllocateMemory(count * 0x20).</summary>
        public EnbHeapArray<byte> NewParticleQueue;
        /// <summary>+0x90 / +0x94 / +0x98: 0.</summary>
        public int NewParticleQueueStart, NewParticleQueueEnd, NewParticleQueueCount;
        /// <summary>+0x9C.</summary>
        public int RenderMode;
        /// <summary>+0xA0.</summary>
        public int FrameMode;
        /// <summary>+0xA4..+0xAC.</summary>
        public Vector3 Accel;
        /// <summary>+0xB0: the acceleration is not (0, 0, 0).</summary>
        public bool HasAccel;
        /// <summary>+0xB4: ftol(max age * 1000.0f).</summary>
        public uint MaxAge;
        /// <summary>+0xB8: BFAE3C at construction.</summary>
        public uint LastUpdateTime;
        /// <summary>+0xBC.</summary>
        public bool IsEmitterDead;
        /// <summary>+0xC0.</summary>
        public float MaxSize;
        /// <summary>+0xC4.</summary>
        public int MaxNum;
        /// <summary>+0xC8 / +0xCC / +0xD0 / +0xD4 / +0xD8: 0.</summary>
        public int Start, End, NewEnd, NonNewNum, NewNum;
        /// <summary>+0xDC..+0xE4: the box centre; +0xE8..+0xF0: its extent (00961D10); 0 at construction.</summary>
        public Vector3 BoxCenter, BoxExtent;
        /// <summary>+0xF4: 1 after the constructor.</summary>
        public bool BoundingBoxDirty;
        /// <summary>+0xF8..+0x104.</summary>
        public uint NumColorKeyFrames;
        public EnbHeapArray<uint> ColorKeyFrameTimes;
        public EnbHeapArray<Vector3> ColorKeyFrameValues;
        public EnbHeapArray<Vector3> ColorKeyFrameDeltas;
        /// <summary>+0x108..+0x114.</summary>
        public uint NumAlphaKeyFrames;
        public EnbHeapArray<uint> AlphaKeyFrameTimes;
        public EnbHeapArray<float> AlphaKeyFrameValues;
        public EnbHeapArray<float> AlphaKeyFrameDeltas;
        /// <summary>+0x118..+0x124.</summary>
        public uint NumSizeKeyFrames;
        public EnbHeapArray<uint> SizeKeyFrameTimes;
        public EnbHeapArray<float> SizeKeyFrameValues;
        public EnbHeapArray<float> SizeKeyFrameDeltas;
        /// <summary>+0x128..+0x138: the values in rotations per ms, the half deltas, the integrated orientations.</summary>
        public uint NumRotationKeyFrames;
        public EnbHeapArray<uint> RotationKeyFrameTimes;
        public EnbHeapArray<float> RotationKeyFrameValues;
        public EnbHeapArray<float> HalfRotationKeyFrameDeltas;
        public EnbHeapArray<float> OrientationKeyFrameValues;
        /// <summary>+0x13C..+0x148.</summary>
        public uint NumFrameKeyFrames;
        public EnbHeapArray<uint> FrameKeyFrameTimes;
        public EnbHeapArray<float> FrameKeyFrameValues;
        public EnbHeapArray<float> FrameKeyFrameDeltas;
        /// <summary>+0x14C..+0x158.</summary>
        public uint NumBlurTimeKeyFrames;
        public EnbHeapArray<uint> BlurTimeKeyFrameTimes;
        public EnbHeapArray<float> BlurTimeKeyFrameValues;
        public EnbHeapArray<float> BlurTimeKeyFrameDeltas;
        /// <summary>+0x15C..+0x168: 0 after the constructor, copied by the copy constructor; 0095E500 writes them by the
        /// line colour mode when +0x1F8 is not kept.</summary>
        public EnbInline4<int> Words15C;
        /// <summary>+0x16C / +0x170 .. +0x19C / +0x1A0: each random table's last index and the table.</summary>
        public uint NumRandomColorEntriesMinus1;
        public EnbHeapArray<Vector3> RandomColorEntries;
        public uint NumRandomAlphaEntriesMinus1;
        public EnbHeapArray<float> RandomAlphaEntries;
        public uint NumRandomSizeEntriesMinus1;
        public EnbHeapArray<float> RandomSizeEntries;
        public uint NumRandomRotationEntriesMinus1;
        public EnbHeapArray<float> RandomRotationEntries;
        public uint NumRandomOrientationEntriesMinus1;
        public EnbHeapArray<float> RandomOrientationEntries;
        public uint NumRandomFrameEntriesMinus1;
        public EnbHeapArray<float> RandomFrameEntries;
        public uint NumRandomBlurTimeEntriesMinus1;
        public EnbHeapArray<float> RandomBlurTimeEntries;
        /// <summary>+0x1A4..+0x1AC.</summary>
        public Vector3 ColorRandom;
        /// <summary>+0x1B0.</summary>
        public float OpacityRandom;
        /// <summary>+0x1B4.</summary>
        public float SizeRandom;
        /// <summary>+0x1B8: the rotation random * 0.001f.</summary>
        public float RotationRandom;
        /// <summary>+0x1BC.</summary>
        public float FrameRandom;
        /// <summary>+0x1C0.</summary>
        public float BlurTimeRandom;
        /// <summary>+0x1C4.</summary>
        public float InitialOrientationRandom;
        /// <summary>+0x1D4 / +0x1D8 (the second only with ping-pong).</summary>
        public EnbShareBuffer<Vector3> Position0, Position1;
        /// <summary>+0x1DC: 0 after the constructor.</summary>
        public EnbShareBuffer<Vector4> Buffer1DC;
        /// <summary>+0x1E0.</summary>
        public EnbShareBuffer<Vector3> Color;
        /// <summary>+0x1E4.</summary>
        public EnbShareBuffer<float> Alpha;
        /// <summary>+0x1E8.</summary>
        public EnbShareBuffer<float> Size;
        /// <summary>+0x1EC (modes other than 3 / 4).</summary>
        public EnbShareBuffer<byte> Frame;
        /// <summary>+0x1F0 (modes 3 / 4).</summary>
        public EnbShareBuffer<float> UCoord;
        /// <summary>+0x1F4 (modes 3 / 4).</summary>
        public EnbShareBuffer<Vector3> TailPosition;
        /// <summary>+0x1F8: the 0x10-a-particle words the line group draw 0095E500 keeps (+0xC4 of them), 0 after the
        /// constructor.</summary>
        public EnbShareBuffer<Vector4> Buffer1F8;
        /// <summary>+0x1FC.</summary>
        public EnbShareBuffer<byte> Orientation;
        /// <summary>+0x200.</summary>
        public EnbShareBuffer<int> APT;
        /// <summary>+0x204.</summary>
        public EnbShareBuffer<byte> GroupID;
        /// <summary>+0x208.</summary>
        public bool PingPongPosition;
        /// <summary>+0x20C: count * 0xC.</summary>
        public EnbHeapArray<Vector3> Velocity;
        /// <summary>+0x210: count * 4.</summary>
        public EnbHeapArray<uint> TimeStamp;
        /// <summary>+0x218.</summary>
        public int LodLevel;
        /// <summary>+0x21C: 0x11.</summary>
        public uint LodCount;
        /// <summary>+0x220: 0x11 costs.</summary>
        public CostArray Cost;
        /// <summary>+0x264: 0x12 values.</summary>
        public ValueArray Value;
        /// <summary>+0x2AC: 1.0f.</summary>
        public float LodBias;
        /// <summary>+0x2B0.</summary>
        public float ProjectedArea;
        /// <summary>+0x2B4.</summary>
        public byte Byte2B4;
        /// <summary>Not in the original client: what the emitter belongs to is outside of the budget (IsOutsideBudget); it stays so for the particles that are left when the emitter is gone.</summary>
        public bool IsOutside;
    }

    private State* _state = MakeState();

    private static State* MakeState()
    {
        var state = EnbRetailHeap.AllocateMemory<State>();
        *state = default;
        state->BoundingBoxDirty = true;
        state->LodCount = 0x11;
        state->LodBias = 1f;
        return state;
    }

    private void FreeState()
    {
        EnbRetailHeap.FreeMemory(_state);
        _state = null;
    }

    public ref EnbHeapArray<byte> NewParticleQueue => ref _state->NewParticleQueue;
    public ref int NewParticleQueueStart => ref _state->NewParticleQueueStart;
    public ref int NewParticleQueueEnd => ref _state->NewParticleQueueEnd;
    public ref int NewParticleQueueCount => ref _state->NewParticleQueueCount;
    public ref int RenderMode => ref _state->RenderMode;
    public ref int FrameMode => ref _state->FrameMode;
    public ref Vector3 Accel => ref _state->Accel;
    public ref bool HasAccel => ref _state->HasAccel;
    public ref uint MaxAge => ref _state->MaxAge;
    public ref uint LastUpdateTime => ref _state->LastUpdateTime;
    public ref bool IsEmitterDead => ref _state->IsEmitterDead;
    public ref float MaxSize => ref _state->MaxSize;
    public ref int MaxNum => ref _state->MaxNum;
    public ref int Start => ref _state->Start;
    public ref int End => ref _state->End;
    public ref int NewEnd => ref _state->NewEnd;
    public ref int NonNewNum => ref _state->NonNewNum;
    public ref int NewNum => ref _state->NewNum;
    public ref Vector3 BoxCenter => ref _state->BoxCenter;
    public ref Vector3 BoxExtent => ref _state->BoxExtent;
    public ref bool BoundingBoxDirty => ref _state->BoundingBoxDirty;
    public ref uint NumColorKeyFrames => ref _state->NumColorKeyFrames;
    public ref EnbHeapArray<uint> ColorKeyFrameTimes => ref _state->ColorKeyFrameTimes;
    public ref EnbHeapArray<Vector3> ColorKeyFrameValues => ref _state->ColorKeyFrameValues;
    public ref EnbHeapArray<Vector3> ColorKeyFrameDeltas => ref _state->ColorKeyFrameDeltas;
    public ref uint NumAlphaKeyFrames => ref _state->NumAlphaKeyFrames;
    public ref EnbHeapArray<uint> AlphaKeyFrameTimes => ref _state->AlphaKeyFrameTimes;
    public ref EnbHeapArray<float> AlphaKeyFrameValues => ref _state->AlphaKeyFrameValues;
    public ref EnbHeapArray<float> AlphaKeyFrameDeltas => ref _state->AlphaKeyFrameDeltas;
    public ref uint NumSizeKeyFrames => ref _state->NumSizeKeyFrames;
    public ref EnbHeapArray<uint> SizeKeyFrameTimes => ref _state->SizeKeyFrameTimes;
    public ref EnbHeapArray<float> SizeKeyFrameValues => ref _state->SizeKeyFrameValues;
    public ref EnbHeapArray<float> SizeKeyFrameDeltas => ref _state->SizeKeyFrameDeltas;
    public ref uint NumRotationKeyFrames => ref _state->NumRotationKeyFrames;
    public ref EnbHeapArray<uint> RotationKeyFrameTimes => ref _state->RotationKeyFrameTimes;
    public ref EnbHeapArray<float> RotationKeyFrameValues => ref _state->RotationKeyFrameValues;
    public ref EnbHeapArray<float> HalfRotationKeyFrameDeltas => ref _state->HalfRotationKeyFrameDeltas;
    public ref EnbHeapArray<float> OrientationKeyFrameValues => ref _state->OrientationKeyFrameValues;
    public ref uint NumFrameKeyFrames => ref _state->NumFrameKeyFrames;
    public ref EnbHeapArray<uint> FrameKeyFrameTimes => ref _state->FrameKeyFrameTimes;
    public ref EnbHeapArray<float> FrameKeyFrameValues => ref _state->FrameKeyFrameValues;
    public ref EnbHeapArray<float> FrameKeyFrameDeltas => ref _state->FrameKeyFrameDeltas;
    public ref uint NumBlurTimeKeyFrames => ref _state->NumBlurTimeKeyFrames;
    public ref EnbHeapArray<uint> BlurTimeKeyFrameTimes => ref _state->BlurTimeKeyFrameTimes;
    public ref EnbHeapArray<float> BlurTimeKeyFrameValues => ref _state->BlurTimeKeyFrameValues;
    public ref EnbHeapArray<float> BlurTimeKeyFrameDeltas => ref _state->BlurTimeKeyFrameDeltas;
    public ref EnbInline4<int> Words15C => ref _state->Words15C;
    public ref uint NumRandomColorEntriesMinus1 => ref _state->NumRandomColorEntriesMinus1;
    public ref EnbHeapArray<Vector3> RandomColorEntries => ref _state->RandomColorEntries;
    public ref uint NumRandomAlphaEntriesMinus1 => ref _state->NumRandomAlphaEntriesMinus1;
    public ref EnbHeapArray<float> RandomAlphaEntries => ref _state->RandomAlphaEntries;
    public ref uint NumRandomSizeEntriesMinus1 => ref _state->NumRandomSizeEntriesMinus1;
    public ref EnbHeapArray<float> RandomSizeEntries => ref _state->RandomSizeEntries;
    public ref uint NumRandomRotationEntriesMinus1 => ref _state->NumRandomRotationEntriesMinus1;
    public ref EnbHeapArray<float> RandomRotationEntries => ref _state->RandomRotationEntries;
    public ref uint NumRandomOrientationEntriesMinus1 => ref _state->NumRandomOrientationEntriesMinus1;
    public ref EnbHeapArray<float> RandomOrientationEntries => ref _state->RandomOrientationEntries;
    public ref uint NumRandomFrameEntriesMinus1 => ref _state->NumRandomFrameEntriesMinus1;
    public ref EnbHeapArray<float> RandomFrameEntries => ref _state->RandomFrameEntries;
    public ref uint NumRandomBlurTimeEntriesMinus1 => ref _state->NumRandomBlurTimeEntriesMinus1;
    public ref EnbHeapArray<float> RandomBlurTimeEntries => ref _state->RandomBlurTimeEntries;
    public ref Vector3 ColorRandom => ref _state->ColorRandom;
    public ref float OpacityRandom => ref _state->OpacityRandom;
    public ref float SizeRandom => ref _state->SizeRandom;
    public ref float RotationRandom => ref _state->RotationRandom;
    public ref float FrameRandom => ref _state->FrameRandom;
    public ref float BlurTimeRandom => ref _state->BlurTimeRandom;
    public ref float InitialOrientationRandom => ref _state->InitialOrientationRandom;
    public ref EnbShareBuffer<Vector3> Position0 => ref _state->Position0;
    public ref EnbShareBuffer<Vector3> Position1 => ref _state->Position1;
    public ref EnbShareBuffer<Vector4> Buffer1DC => ref _state->Buffer1DC;
    public ref EnbShareBuffer<Vector3> Color => ref _state->Color;
    public ref EnbShareBuffer<float> Alpha => ref _state->Alpha;
    public ref EnbShareBuffer<float> Size => ref _state->Size;
    public ref EnbShareBuffer<byte> Frame => ref _state->Frame;
    public ref EnbShareBuffer<float> UCoord => ref _state->UCoord;
    public ref EnbShareBuffer<Vector3> TailPosition => ref _state->TailPosition;
    public ref EnbShareBuffer<Vector4> Buffer1F8 => ref _state->Buffer1F8;
    public ref EnbShareBuffer<byte> Orientation => ref _state->Orientation;
    public ref EnbShareBuffer<int> APT => ref _state->APT;
    public ref EnbShareBuffer<byte> GroupID => ref _state->GroupID;
    public ref bool PingPongPosition => ref _state->PingPongPosition;
    public ref EnbHeapArray<Vector3> Velocity => ref _state->Velocity;
    public ref EnbHeapArray<uint> TimeStamp => ref _state->TimeStamp;
    public ref int LodLevel => ref _state->LodLevel;
    public ref uint LodCount => ref _state->LodCount;
    public ref CostArray Cost => ref _state->Cost;
    public ref ValueArray Value => ref _state->Value;
    public ref float LodBias => ref _state->LodBias;
    public ref float ProjectedArea => ref _state->ProjectedArea;
    public ref byte Byte2B4 => ref _state->Byte2B4;

    /// <summary>+0x1C8: render modes 0 / 1.</summary>
    public EnbPointGroupClass? PointGroup;
    /// <summary>+0x1CC: render mode 2.</summary>
    public EnbSegLineRendererClass? LineRenderer;
    /// <summary>+0x1D0: render modes 3 / 4.</summary>
    public EnbLineGroupClass? LineGroup;
    /// <summary>+0x214: the emitter (not counted).</summary>
    public EnbRenderObjClass? Emitter;

    /// <summary>0095BA90(emitter, count, colour, opacity, size, rotation, orientation random, frame, blur time, accel x /
    /// y / z, max age, texture, shader, ping-pong, render mode, frame mode, line properties) (thiscall, the base
    /// 00941880): the fields above, +0xB4 = ftol(max age * 1000.0f), +0xB8 = BFAE3C; the setters 0095EF40 / 0095F550 /
    /// 0095F970 / 0095FE50 / 00960470 / 00960920 in that order; +0x8C; the acceleration and its flag; the shader through
    /// 0093B3C0; the renderer by the mode; the share buffers +0x1D4 (+0x1D8 with ping-pong) / +0x200 / +0x204, +0x20C /
    /// +0x210; then 0095ED60(1.0f, +0x264, +0x220) = r and, when (+0x21C - +0x218 - 1) &lt; r (signed), r clamped to
    /// 0..+0x21C and +0x218 = +0x21C - r - 1; DAT_00C07470 + 1.</summary>
    public EnbParticleBufferClass(EnbRenderObjClass? emitter, int maxNum, EnbParticleProperty<Vector3> color,
        EnbParticleProperty<float> opacity, EnbParticleProperty<float> size, EnbParticleProperty<float> rotation,
        float orientationRandom, EnbParticleProperty<float> frame, EnbParticleProperty<float> blurTime, Vector3 accel,
        float maxAge, EnbTextureClass? texture, uint shader, bool pingPong, int renderMode, int frameMode,
        EnbParticleLineProperties? lineProperties)
    {
        try
        {
            Build(emitter, maxNum, color, opacity, size, rotation, orientationRandom, frame, blurTime, accel, maxAge, texture, shader, pingPong, renderMode, frameMode, lineProperties);
        }
        catch
        {
            FreeArrays();
            FreeState();
            FreeFields();
            throw;
        }
    }

    private void Build(EnbRenderObjClass? emitter, int maxNum, EnbParticleProperty<Vector3> color, EnbParticleProperty<float> opacity, EnbParticleProperty<float> size,
        EnbParticleProperty<float> rotation, float orientationRandom, EnbParticleProperty<float> frame, EnbParticleProperty<float> blurTime, Vector3 accel, float maxAge,
        EnbTextureClass? texture, uint shader, bool pingPong, int renderMode, int frameMode, EnbParticleLineProperties? lineProperties)
    {
        RenderMode = renderMode;
        FrameMode = frameMode;
        MaxAge = (uint)EnbX87.Ftol(maxAge * Thousand);
        LastUpdateTime = EnbTextureMapperClass.ConstructionTime();
        MaxNum = maxNum;
        Emitter = emitter;
        PingPongPosition = pingPong;
        SetColorKeyFrames(color);
        SetOpacityKeyFrames(opacity);
        SetSizeKeyFrames(size);
        SetRotationKeyFrames(rotation, orientationRandom);
        SetFrameKeyFrames(frame);
        SetBlurTimeKeyFrames(blurTime);
        NewParticleQueue.Make(MaxNum << 5);
        Accel = accel;
        HasAccel = !(accel.X == 0f && accel.Y == 0f && accel.Z == 0f);
        shader = EnbMeshModelClass.FogShader(shader);
        switch (RenderMode)
        {
            case 0:
            case 1:
                PointGroup = new EnbPointGroupClass();
                PointGroup.SetFlag(0, true);
                PointGroup.SetTexture(texture);
                PointGroup.SetShader(shader);
                PointGroup.SetFrameLog2Width((byte)frameMode);
                PointGroup.SetPointMode(RenderMode);
                break;
            case 2:
                LineRenderer = new EnbSegLineRendererClass();
                LineRenderer.SetProperties(lineProperties!.Value);
                LineRenderer.SetTexture(texture);
                LineRenderer.SetShader(shader);
                LineRenderer.Width = SizeKeyFrameValues[0];
                LineRenderer.SetProperties(lineProperties ?? EnbParticleLineProperties.Default);
                break;
            case 3:
            case 4:
                LineGroup = new EnbLineGroupClass();
                LineGroup.SetFlag(0, true);
                LineGroup.SetTexture(texture);
                LineGroup.SetShader(shader);
                LineGroup.SetMode(RenderMode - 3);
                TailPosition = EnbShareBuffer<Vector3>.MakeZeroed(MaxNum);
                Bits |= (EnbRenderObjBits)0x800;
                break;
        }
        Position0 = EnbShareBuffer<Vector3>.MakeZeroed(MaxNum);
        if (PingPongPosition) Position1 = EnbShareBuffer<Vector3>.MakeZeroed(MaxNum);
        APT = EnbShareBuffer<int>.MakeZeroed(MaxNum);
        GroupID = EnbShareBuffer<byte>.MakeZeroed(MaxNum);
        Velocity.Make(MaxNum);
        TimeStamp.Make(MaxNum);
        int r = CalculateCostValueArrays(1f, Value, Cost);
        int n = (int)LodCount;
        if (n - LodLevel - 1 < r)
        {
            if (r < 0) r = 0;
            else if (n < r) r = n;
            LodLevel = n - r - 1;
        }
        LiveCount++;
    }

    /// <summary>0095C360(source) (the base 00941970): +0x8C..+0x98 = 0, +0x9C / +0xA0 / +0xB4 / +0xC0 / +0xC4 copied,
    /// +0xB8 = BFAE3C, +0xBC = 0, the ring and box zero, +0xF4 = 1, the six key counts, +0x15C..+0x168, the randoms
    /// +0x1A4..+0x1BC and +0x1C4 (+0x1C0 and +0x2B4 are not written), +0x208 / +0x214 / +0x218 copied, +0x2B0 = 0, +0x21C
    /// = +0xC4 (0x11 above 0x10), +0x2AC copied. Each key table: its share buffer in the source (+0x1E0 / +0x1E4 / +0x1E8)
    /// absent -> one value copied; else a new share buffer of +0xC4 entries and the times, values and deltas copied (count
    /// each), with the random table (index + 1 entries) when the source has one. Rotation only with the source's +0x1FC
    /// (both tables). Frame: the source's +0x1EC -> a new byte buffer, else its +0x1F0 -> a new float buffer, else one
    /// value. Blur: the copied count 0 -> one value, else copied. Then +0x8C, the acceleration and +0xB0; the renderer by
    /// mode (point group: flag 0, the source's texture and shader, then the mode and the source's frame width; segment
    /// line: 009BE830 over the source's; line group: flag 0, texture, shader, mode, +0x1F4 and bit 0x800); the share
    /// buffers, +0x20C / +0x210, 0095ED60 and the +0x218 clamp, DAT_00C07470 + 1.</summary>
    public EnbParticleBufferClass(EnbParticleBufferClass s) : base(s)
    {
        try
        {
            Copy(s);
        }
        catch
        {
            FreeArrays();
            FreeState();
            FreeFields();
            throw;
        }
    }

    private void Copy(EnbParticleBufferClass s)
    {
        RenderMode = s.RenderMode;
        FrameMode = s.FrameMode;
        MaxAge = s.MaxAge;
        LastUpdateTime = EnbTextureMapperClass.ConstructionTime();
        MaxSize = s.MaxSize;
        MaxNum = s.MaxNum;
        NumColorKeyFrames = s.NumColorKeyFrames;
        NumAlphaKeyFrames = s.NumAlphaKeyFrames;
        NumSizeKeyFrames = s.NumSizeKeyFrames;
        NumRotationKeyFrames = s.NumRotationKeyFrames;
        NumFrameKeyFrames = s.NumFrameKeyFrames;
        NumBlurTimeKeyFrames = s.NumBlurTimeKeyFrames;
        Words15C = s.Words15C;
        ColorRandom = s.ColorRandom;
        OpacityRandom = s.OpacityRandom;
        SizeRandom = s.SizeRandom;
        RotationRandom = s.RotationRandom;
        FrameRandom = s.FrameRandom;
        InitialOrientationRandom = s.InitialOrientationRandom;
        PingPongPosition = s.PingPongPosition;
        Emitter = s.Emitter;
        LodLevel = s.LodLevel;
        LodCount = (uint)MaxNum > 0x10 ? 0x11 : (uint)MaxNum;
        LodBias = s.LodBias;

        NumRandomColorEntriesMinus1 = s.NumRandomColorEntriesMinus1;
        if (s.Color.IsNull) ColorKeyFrameValues.CopyFrom(s.ColorKeyFrameValues, 1);
        else
        {
            Color = EnbShareBuffer<Vector3>.MakeZeroed(MaxNum);
            ColorKeyFrameTimes.CopyFrom(s.ColorKeyFrameTimes, NumColorKeyFrames);
            ColorKeyFrameValues.CopyFrom(s.ColorKeyFrameValues, NumColorKeyFrames);
            ColorKeyFrameDeltas.CopyFrom(s.ColorKeyFrameDeltas, NumColorKeyFrames);
            if (!s.RandomColorEntries.IsNull)
                RandomColorEntries.CopyFrom(s.RandomColorEntries, NumRandomColorEntriesMinus1 + 1);
        }
        NumRandomAlphaEntriesMinus1 = s.NumRandomAlphaEntriesMinus1;
        if (s.Alpha.IsNull) AlphaKeyFrameValues.CopyFrom(s.AlphaKeyFrameValues, 1);
        else
        {
            Alpha = EnbShareBuffer<float>.MakeZeroed(MaxNum);
            AlphaKeyFrameTimes.CopyFrom(s.AlphaKeyFrameTimes, NumAlphaKeyFrames);
            AlphaKeyFrameValues.CopyFrom(s.AlphaKeyFrameValues, NumAlphaKeyFrames);
            AlphaKeyFrameDeltas.CopyFrom(s.AlphaKeyFrameDeltas, NumAlphaKeyFrames);
            if (!s.RandomAlphaEntries.IsNull)
                RandomAlphaEntries.CopyFrom(s.RandomAlphaEntries, NumRandomAlphaEntriesMinus1 + 1);
        }
        NumRandomSizeEntriesMinus1 = s.NumRandomSizeEntriesMinus1;
        if (s.Size.IsNull) SizeKeyFrameValues.CopyFrom(s.SizeKeyFrameValues, 1);
        else
        {
            Size = EnbShareBuffer<float>.MakeZeroed(MaxNum);
            SizeKeyFrameTimes.CopyFrom(s.SizeKeyFrameTimes, NumSizeKeyFrames);
            SizeKeyFrameValues.CopyFrom(s.SizeKeyFrameValues, NumSizeKeyFrames);
            SizeKeyFrameDeltas.CopyFrom(s.SizeKeyFrameDeltas, NumSizeKeyFrames);
            if (!s.RandomSizeEntries.IsNull)
                RandomSizeEntries.CopyFrom(s.RandomSizeEntries, NumRandomSizeEntriesMinus1 + 1);
        }
        NumRandomRotationEntriesMinus1 = s.NumRandomRotationEntriesMinus1;
        NumRandomOrientationEntriesMinus1 = s.NumRandomOrientationEntriesMinus1;
        if (!s.Orientation.IsNull)
        {
            Orientation = EnbShareBuffer<byte>.MakeZeroed(MaxNum);
            RotationKeyFrameTimes.CopyFrom(s.RotationKeyFrameTimes, NumRotationKeyFrames);
            RotationKeyFrameValues.CopyFrom(s.RotationKeyFrameValues, NumRotationKeyFrames);
            HalfRotationKeyFrameDeltas.CopyFrom(s.HalfRotationKeyFrameDeltas, NumRotationKeyFrames);
            OrientationKeyFrameValues.CopyFrom(s.OrientationKeyFrameValues, NumRotationKeyFrames);
            if (!s.RandomRotationEntries.IsNull)
                RandomRotationEntries.CopyFrom(s.RandomRotationEntries, NumRandomRotationEntriesMinus1 + 1);
            if (!s.RandomOrientationEntries.IsNull)
                RandomOrientationEntries.CopyFrom(s.RandomOrientationEntries, NumRandomOrientationEntriesMinus1 + 1);
        }
        NumRandomFrameEntriesMinus1 = s.NumRandomFrameEntriesMinus1;
        if (s.Frame.IsNull && s.UCoord.IsNull) FrameKeyFrameValues.CopyFrom(s.FrameKeyFrameValues, 1);
        else
        {
            if (!s.Frame.IsNull) Frame = EnbShareBuffer<byte>.MakeZeroed(MaxNum);
            else UCoord = EnbShareBuffer<float>.MakeZeroed(MaxNum);
            FrameKeyFrameTimes.CopyFrom(s.FrameKeyFrameTimes, NumFrameKeyFrames);
            FrameKeyFrameValues.CopyFrom(s.FrameKeyFrameValues, NumFrameKeyFrames);
            FrameKeyFrameDeltas.CopyFrom(s.FrameKeyFrameDeltas, NumFrameKeyFrames);
            if (!s.RandomFrameEntries.IsNull)
                RandomFrameEntries.CopyFrom(s.RandomFrameEntries, NumRandomFrameEntriesMinus1 + 1);
        }
        NumRandomBlurTimeEntriesMinus1 = s.NumRandomBlurTimeEntriesMinus1;
        if (NumBlurTimeKeyFrames == 0) BlurTimeKeyFrameValues.CopyFrom(s.BlurTimeKeyFrameValues, 1);
        else
        {
            BlurTimeKeyFrameTimes.CopyFrom(s.BlurTimeKeyFrameTimes, NumBlurTimeKeyFrames);
            BlurTimeKeyFrameValues.CopyFrom(s.BlurTimeKeyFrameValues, NumBlurTimeKeyFrames);
            BlurTimeKeyFrameDeltas.CopyFrom(s.BlurTimeKeyFrameDeltas, NumBlurTimeKeyFrames);
            if (!s.RandomBlurTimeEntries.IsNull)
                RandomBlurTimeEntries.CopyFrom(s.RandomBlurTimeEntries, NumRandomBlurTimeEntriesMinus1 + 1);
        }
        NewParticleQueue.Make(MaxNum << 5);
        Accel = s.Accel;
        HasAccel = s.HasAccel;
        switch (RenderMode)
        {
            case 0:
            case 1:
                PointGroup = new EnbPointGroupClass();
                PointGroup.SetFlag(0, true);
                PointGroup.SetTexture(s.PointGroup!.Texture);
                PointGroup.SetShader(s.PointGroup.Shader);
                PointGroup.SetPointMode(RenderMode);
                PointGroup.SetFrameLog2Width(s.PointGroup.FrameLog2Width);
                break;
            case 2:
                LineRenderer = new EnbSegLineRendererClass(s.LineRenderer!);
                break;
            case 3:
            case 4:
                LineGroup = new EnbLineGroupClass();
                LineGroup.SetFlag(0, true);
                LineGroup.SetTexture(s.LineGroup!.Texture);
                LineGroup.SetShader(s.LineGroup.Shader);
                LineGroup.SetMode(RenderMode - 3);
                TailPosition = EnbShareBuffer<Vector3>.MakeZeroed(MaxNum);
                Bits |= (EnbRenderObjBits)0x800;
                break;
        }
        Position0 = EnbShareBuffer<Vector3>.MakeZeroed(MaxNum);
        if (PingPongPosition) Position1 = EnbShareBuffer<Vector3>.MakeZeroed(MaxNum);
        APT = EnbShareBuffer<int>.MakeZeroed(MaxNum);
        GroupID = EnbShareBuffer<byte>.MakeZeroed(MaxNum);
        Velocity.Make(MaxNum);
        TimeStamp.Make(MaxNum);
        int r = CalculateCostValueArrays(1f, Value, Cost);
        int n = (int)LodCount;
        if (n - LodLevel - 1 < r)
        {
            if (r < 0) r = 0;
            else if (n < r) r = n;
            LodLevel = n - r - 1;
        }
        LiveCount++;
    }

    /// <summary>vt+4 = 0095C340, the scalar deleting destructor: 0095D430, then the object freed when the flag's bit 0 is
    /// set (the GC's job here). 0095D430: the raw arrays freed in offset order (+0x8C, the key tables, the random tables),
    /// the point group's and the line group's scalar deleting destructors (1), the segment line's 009BE930 and FreeMemory,
    /// the share buffers released in the order +0x1D4, +0x1D8, +0x1DC, +0x1F8, +0x1E0, +0x1E4, +0x1E8, +0x1FC, +0x1EC,
    /// +0x1F0, +0x1F4, +0x200, +0x204, +0x20C / +0x210 freed, +0x214 cleared, DAT_00C07470 - 1, then the base.</summary>
    protected override void Destruct()
    {
        FreeArrays();
        Emitter = null;
        LiveCount--;
        base.Destruct();
        FreeState();
    }

    // What 0095D430 frees, in its order; what is not there is passed over.
    private void FreeArrays()
    {
        NewParticleQueue.Free();
        ColorKeyFrameTimes.Free();
        ColorKeyFrameValues.Free();
        ColorKeyFrameDeltas.Free();
        AlphaKeyFrameTimes.Free();
        AlphaKeyFrameValues.Free();
        AlphaKeyFrameDeltas.Free();
        SizeKeyFrameTimes.Free();
        SizeKeyFrameValues.Free();
        SizeKeyFrameDeltas.Free();
        RotationKeyFrameTimes.Free();
        RotationKeyFrameValues.Free();
        HalfRotationKeyFrameDeltas.Free();
        OrientationKeyFrameValues.Free();
        FrameKeyFrameTimes.Free();
        FrameKeyFrameValues.Free();
        FrameKeyFrameDeltas.Free();
        BlurTimeKeyFrameTimes.Free();
        BlurTimeKeyFrameValues.Free();
        BlurTimeKeyFrameDeltas.Free();
        RandomColorEntries.Free();
        RandomAlphaEntries.Free();
        RandomSizeEntries.Free();
        RandomRotationEntries.Free();
        RandomOrientationEntries.Free();
        RandomFrameEntries.Free();
        RandomBlurTimeEntries.Free();
        PointGroup?.ScalarDeletingDestructor(1);
        if (LineRenderer is not null)
        {
            LineRenderer.ReleaseTexture();
            LineRenderer = null;
        }
        LineGroup?.ScalarDeletingDestructor(1);
        EnbShareBuffer.Release(ref Position0);
        EnbShareBuffer.Release(ref Position1);
        EnbShareBuffer.Release(ref Buffer1DC);
        EnbShareBuffer.Release(ref Buffer1F8);
        EnbShareBuffer.Release(ref Color);
        EnbShareBuffer.Release(ref Alpha);
        EnbShareBuffer.Release(ref Size);
        EnbShareBuffer.Release(ref Orientation);
        EnbShareBuffer.Release(ref Frame);
        EnbShareBuffer.Release(ref UCoord);
        EnbShareBuffer.Release(ref TailPosition);
        EnbShareBuffer.Release(ref APT);
        EnbShareBuffer.Release(ref GroupID);
        Velocity.Free();
        TimeStamp.Free();
    }

    /// <summary>vt+0x8 = 0095D890: a new 0x2B8 buffer through the copy constructor 0095C360.</summary>
    public override EnbRenderObjClass Clone() => new EnbParticleBufferClass(this);

    /// <summary>vt+0xC = 0095C2D0.</summary>
    public override int GetClassId() => 0x10;

    /// <summary>0095C2E0(bias): +0x2AC = bias when above 0 (00AE7244), else 0.</summary>
    public override void SetLodBias(float bias) => LodBias = bias > 0f ? bias : 0f;

    /// <summary>vt+0x10C = 0095EC70: +0x218 - 1 when not 0 (+0x218 counts down as the LOD level rises).</summary>
    public override void IncrementLod()
    {
        if (LodLevel != 0) LodLevel--;
    }

    /// <summary>00960D40: the next new-particle slot (its byte offset in +0x8C): the tail +0x94 moves forward (wrapping
    /// at +0xC4) and +0x98 counts up; a full queue (+0x98 past +0xC4) drops its oldest instead (+0x90 forward, +0x98
    /// kept).</summary>
    public int NewParticleSlot()
    {
        int end = NewParticleQueueEnd;
        int max = MaxNum;
        NewParticleQueueEnd = end + 1;
        if (end + 1 == max) NewParticleQueueEnd = 0;
        int count = NewParticleQueueCount;
        NewParticleQueueCount = count + 1;
        if (count + 1 == max + 1)
        {
            NewParticleQueueStart++;
            if (NewParticleQueueStart == max) NewParticleQueueStart = 0;
            NewParticleQueueCount = count;
        }
        return end * 0x20;
    }

    /// <summary>vt+0x1A8 Is_Complete 0095C310: +0xBC set and +0xD4 / +0xD8 both 0.</summary>
    public override bool IsComplete() => IsEmitterDead && NonNewNum == 0 && NewNum == 0;

    /// <summary>008C8F30(n): the smallest power of two at or above n (1 for 0): the highest set bit's index, plus one when
    /// more than one bit is set.</summary>
    public static uint NextPowerOfTwo(uint n)
    {
        int high = 0, count = 0, index = 0;
        while (n != 0)
        {
            if ((n & 1) != 0) { count++; high = index; }
            n = (uint)((int)n >> 1);
            index++;
        }
        if (count > 1) high++;
        return 1u << (high & 31);
    }

    // The random table size: 008C8F30(+0xC4), 0x20 when above 0x1F.
    private uint RandomTableSize()
    {
        uint n = NextPowerOfTwo((uint)MaxNum);
        return n > 0x1F ? 0x20 : n;
    }

    // The common count step: the keys below the maximum age (ftol(time * 1000.0f), unsigned) plus the start.
    private uint KeysBelowMaxAge(EnbParticleProperty<float> p, out uint found) => KeysBelowMaxAge(p.NumKeyFrames, p.KeyTimes, out found);

    private uint KeysBelowMaxAge(uint n, ReadOnlySpan<float> times, out uint found)
    {
        found = 0;
        while (found < n && (uint)EnbX87.Ftol(times[(int)found] * Thousand) < MaxAge) found++;
        return found + 1;
    }

    /// <summary>0095EF40(props): +0x1A4 = the random; when |r.x|, |r.y| and |r.z| are all below 0.0038f (00B11E30) and
    /// there are no keys: +0x1E0 released, +0xFC / +0x104 freed, +0x100 one entry (kept when it holds fewer than 2),
    /// +0xF8 = +0x16C = 0, +0x100[0] = the start. Otherwise +0x1E0 made when missing, the count the keys below the age
    /// plus one (the tables remade when it changes), times[0] = 0, values[0] = the start, times[k] = ftol(key time *
    /// 1000.0f), values[k] = key value; deltas[i] = (v[i+1] - v[i]) * (1.0f / dt) (dt the unsigned time step, FILD
    /// qword; FDIVR 1.0), the last 0 when every key is below the age, else (key - v) * (1.0f / (key time * 1000.0f -
    /// t)) (FISUB). The random table: all below the threshold, one zero entry; else 008C8F30(+0xC4) (at most 0x20)
    /// entries, each x = draw2 * (2^-31 * r.x), y = draw1 * (2^-31 * r.y), z = draw3 * (2^-31 * r.z) (signed FILD,
    /// rounded once).</summary>
    public void SetColorKeyFrames(EnbParticleProperty<Vector3> p)
    {
        ColorRandom = p.Rand;
        bool small = MathF.Abs(p.Rand.X) < ColorThreshold && MathF.Abs(p.Rand.Y) < ColorThreshold
            && MathF.Abs(p.Rand.Z) < ColorThreshold;
        if (small && p.NumKeyFrames == 0)
        {
            Color.ReleaseRef();
            Color = default;
            ColorKeyFrameTimes.Free();
            ColorKeyFrameDeltas.Free();
            if (ColorKeyFrameValues.IsNull || NumColorKeyFrames > 1) ColorKeyFrameValues.Make(1);
            NumColorKeyFrames = 0;
            NumRandomColorEntriesMinus1 = 0;
            ColorKeyFrameValues[0] = p.Start;
            return;
        }
        if (Color.IsNull) Color = EnbShareBuffer<Vector3>.MakeZeroed(MaxNum);
        uint count = KeysBelowMaxAge(p.NumKeyFrames, p.KeyTimes, out uint found);
        if (count != NumColorKeyFrames)
        {
            NumColorKeyFrames = count;
            ColorKeyFrameTimes.Make(count);
            ColorKeyFrameValues.Make(count);
            ColorKeyFrameDeltas.Make(count);
        }
        var t = ColorKeyFrameTimes;
        EnbHeapArray<Vector3> v = ColorKeyFrameValues, d = ColorKeyFrameDeltas;
        t[0] = 0;
        v[0] = p.Start;
        for (uint k = 1; k < NumColorKeyFrames; k++)
        {
            t[k] = (uint)EnbX87.Ftol(p.KeyTimes![k - 1] * Thousand);
            v[k] = p.Values![k - 1];
        }
        uint i = 0;
        for (; i < NumColorKeyFrames - 1; i++)
        {
            float dx = v[i + 1].X - v[i].X, dy = v[i + 1].Y - v[i].Y, dz = v[i + 1].Z - v[i].Z;
            float inv = EnbX87.DivByU32(1f, t[i + 1] - t[i]);
            d[i] = new Vector3(dx * inv, dy * inv, dz * inv);
        }
        if (found == p.NumKeyFrames) d[i] = Vector3.Zero;
        else
        {
            Vector3 key = p.Values![i];
            float dx = key.X - v[i].X, dy = key.Y - v[i].Y, dz = key.Z - v[i].Z;
            float inv = 1f / EnbX87.SubI32(p.KeyTimes![i] * Thousand, (int)t[i]);
            d[i] = new Vector3(dx * inv, dy * inv, dz * inv);
        }
        if (small)
        {
            if (RandomColorEntries.IsNull || NumRandomColorEntriesMinus1 != 0) RandomColorEntries.Make(1);
            NumRandomColorEntriesMinus1 = 0;
            RandomColorEntries[0] = Vector3.Zero;
            return;
        }
        uint size = RandomTableSize();
        if (RandomColorEntries.IsNull || NumRandomColorEntriesMinus1 != size - 1) RandomColorEntries.Make(size);
        NumRandomColorEntriesMinus1 = size - 1;
        float sx = RandomScale * p.Rand.X, sy = RandomScale * p.Rand.Y, sz = RandomScale * p.Rand.Z;
        for (uint e = 0; e <= NumRandomColorEntriesMinus1; e++)
        {
            int r1 = (int)Random.NextUInt32();
            int r2 = (int)Random.NextUInt32();
            float x = EnbX87.MulI32(r2, sx);
            float y = EnbX87.MulI32(r1, sy);
            int r3 = (int)Random.NextUInt32();
            RandomColorEntries[e] = new Vector3(x, y, EnbX87.MulI32(r3, sz));
        }
    }

    /// <summary>00962AC0(out props): n = +0xF8 - 1 (0 for 0), plus one when +0x104 is set and its last delta is not (0, 0, 0); start = values[0], random = +0x1A4,
    /// count n, times n floats, values n entries (none when n is 0; a NaN component counts as 0, FCOMP setting C3): times[k - 1] = t[k] * 0.001f (unsigned FILD,
    /// rounded once), values[k - 1] = v[k]; the extra key at the maximum age * 0.001f with v + (age - t) * delta per component (the product rounded, then the
    /// sum).</summary>
    public EnbParticleProperty<Vector3> GetColorKeyFrames()
    {
        uint f8 = NumColorKeyFrames;
        uint n = f8 == 0 ? 0 : f8 - 1;
        bool extra = false;
        if (!ColorKeyFrameDeltas.IsNull && (OrderedNonZero(ColorKeyFrameDeltas[f8 - 1].X)
            || OrderedNonZero(ColorKeyFrameDeltas[f8 - 1].Y) || OrderedNonZero(ColorKeyFrameDeltas[f8 - 1].Z)))
        {
            n++;
            extra = true;
        }
        var p = new EnbParticleProperty<Vector3>
        {
            Start = ColorKeyFrameValues[0],
            Rand = ColorRandom,
            NumKeyFrames = n,
        };
        if ((int)n > 0)
        {
            p.KeyTimes = new float[n];
            p.Values = new Vector3[n];
            uint k = 1;
            for (; k < f8; k++)
            {
                p.KeyTimes[k - 1] = EnbX87.MulU32(ColorKeyFrameTimes[k], Milliseconds);
                p.Values[k - 1] = ColorKeyFrameValues[k];
            }
            if (extra)
            {
                p.KeyTimes[k - 1] = EnbX87.MulU32(MaxAge, Milliseconds);
                uint dt = MaxAge - ColorKeyFrameTimes[k - 1];
                Vector3 v = ColorKeyFrameValues[k - 1], d = ColorKeyFrameDeltas[f8 - 1];
                float x = EnbX87.MulU32(dt, d.X), y = EnbX87.MulU32(dt, d.Y), z = EnbX87.MulU32(dt, d.Z);
                p.Values[k - 1] = new Vector3(v.X + x, v.Y + y, v.Z + z);
            }
        }
        return p;
    }

    /// <summary>The getters' last-delta test (FCOMP 0.0 (00AE7244), TEST AH,0x40): C3 set, equal or unordered, counts as
    /// zero, so only an ordered non-zero value adds the extra key.</summary>
    private static bool OrderedNonZero(float v) => v < 0f || v > 0f;

    /// <summary>The scalar key getters 00962CE0 / 00962E20 / 009630D0 / 00963210 (one body): n = count - 1 (0 for 0),
    /// plus one when the deltas are set and the last (deltas[count - 1]) is an ordered non-zero; start = values[0],
    /// random as stored, count n, times / values n floats (none when n is 0): times[k - 1] = t[k] * 0.001f (00AEDC40;
    /// unsigned FILD, one rounding), values[k - 1] = v[k]; the extra key at the maximum age * 0.001f with (FILD(age -
    /// t[k - 1]) * the last delta) + v[k - 1], each step rounded.</summary>
    private EnbParticleProperty<float> GetFloatKeyFrames(uint count, EnbHeapArray<uint> times, EnbHeapArray<float> values, EnbHeapArray<float> deltas,
        float random)
    {
        uint n = count == 0 ? 0 : count - 1;
        bool extra = false;
        if (!deltas.IsNull && OrderedNonZero(deltas[count - 1]))
        {
            n++;
            extra = true;
        }
        var p = new EnbParticleProperty<float> { Start = values[0], Rand = random, NumKeyFrames = n };
        if ((int)n > 0)
        {
            p.KeyTimes = new float[n];
            p.Values = new float[n];
            uint k = 1;
            for (; k < count; k++)
            {
                p.KeyTimes[k - 1] = EnbX87.MulU32(times[k], Milliseconds);
                p.Values[k - 1] = values[k];
            }
            if (extra)
            {
                p.KeyTimes[k - 1] = EnbX87.MulU32(MaxAge, Milliseconds);
                p.Values[k - 1] = EnbX87.MulU32(MaxAge - times[k - 1], deltas[count - 1]) + values[k - 1];
            }
        }
        return p;
    }

    /// <summary>00962CE0(out props): the opacity keys (+0x108 count, +0x10C times, +0x110 values, +0x114 deltas, +0x1B0
    /// random).</summary>
    public EnbParticleProperty<float> GetOpacityKeyFrames() =>
        GetFloatKeyFrames(NumAlphaKeyFrames, AlphaKeyFrameTimes, AlphaKeyFrameValues, AlphaKeyFrameDeltas, OpacityRandom);

    /// <summary>00962E20(out props): the size keys (+0x118..+0x124, random +0x1B4).</summary>
    public EnbParticleProperty<float> GetSizeKeyFrames() =>
        GetFloatKeyFrames(NumSizeKeyFrames, SizeKeyFrameTimes, SizeKeyFrameValues, SizeKeyFrameDeltas, SizeRandom);

    /// <summary>009630D0(out props): the frame keys (+0x13C..+0x148, random +0x1BC).</summary>
    public EnbParticleProperty<float> GetFrameKeyFrames() =>
        GetFloatKeyFrames(NumFrameKeyFrames, FrameKeyFrameTimes, FrameKeyFrameValues, FrameKeyFrameDeltas, FrameRandom);

    /// <summary>00963210(out props): the blur time keys (+0x14C..+0x158, random +0x1C0).</summary>
    public EnbParticleProperty<float> GetBlurTimeKeyFrames() =>
        GetFloatKeyFrames(NumBlurTimeKeyFrames, BlurTimeKeyFrameTimes, BlurTimeKeyFrameValues, BlurTimeKeyFrameDeltas,
            BlurTimeRandom);

    /// <summary>00962F60(out props): the rotation keys (+0x128 count, +0x12C times, +0x130 values, +0x134 the half
    /// deltas) as the scalar getters, but start = values[0] * 1000.0f (00AE73B4; 0.0f when +0x130 is null), random =
    /// +0x1B8 * 1000.0f, values[k - 1] = v[k] * 1000.0f, and the extra value ((FILD(age - t[k - 1]) * (d + d)) + v[k -
    /// 1]) * 1000.0f (FADD ST0,ST0 then FMULP), each step rounded.</summary>
    public EnbParticleProperty<float> GetRotationKeyFrames()
    {
        uint count = NumRotationKeyFrames;
        uint n = count == 0 ? 0 : count - 1;
        bool extra = false;
        if (!HalfRotationKeyFrameDeltas.IsNull && OrderedNonZero(HalfRotationKeyFrameDeltas[count - 1]))
        {
            n++;
            extra = true;
        }
        var values = RotationKeyFrameValues;
        var p = new EnbParticleProperty<float>
        {
            Start = !values.IsNull ? values[0] * Thousand : 0f,
            Rand = RotationRandom * Thousand,
            NumKeyFrames = n,
        };
        if ((int)n > 0)
        {
            p.KeyTimes = new float[n];
            p.Values = new float[n];
            uint k = 1;
            for (; k < count; k++)
            {
                p.KeyTimes[k - 1] = EnbX87.MulU32(RotationKeyFrameTimes[k], Milliseconds);
                p.Values[k - 1] = values[k] * Thousand;
            }
            if (extra)
            {
                p.KeyTimes[k - 1] = EnbX87.MulU32(MaxAge, Milliseconds);
                float d = HalfRotationKeyFrameDeltas[count - 1];
                float product = EnbX87.MulU32(MaxAge - RotationKeyFrameTimes[k - 1], d + d);
                p.Values[k - 1] = (product + values[k - 1]) * Thousand;
            }
        }
        return p;
    }

    /// <summary>00963690(out shader): the point group's (+0x1C8, 00954890), else the line group's (+0x1D0, 0097BAC0),
    /// else the segment line's (+0x1CC) +4, else DAT_00C01140.</summary>
    public uint GetShader() => PointGroup is not null ? PointGroup.Shader
        : LineGroup is not null ? LineGroup.Shader
        : LineRenderer is not null ? LineRenderer.Shader
        : EnbLandClass.PresetShaderC01140;

    /// <summary>00963390: the segment line's (+0x1CC) +0x40 &gt;&gt; 24 (the texture mapping mode), 0 without one.</summary>
    public uint GetLineTextureMappingMode() => LineRenderer is not null ? LineRenderer.Bits >> 24 : 0;
    /// <summary>009633B0: its +0x40 &amp; 1 (merge intersections), 0 without one.</summary>
    public uint GetLineMergeIntersections() => LineRenderer is not null ? LineRenderer.Bits & 1 : 0;
    /// <summary>009633D0: its +0x40 &amp; 2 (freeze random), 0 without one.</summary>
    public uint GetLineFreezeRandom() => LineRenderer is not null ? LineRenderer.Bits & 2 : 0;
    /// <summary>009633F0: its +0x40 &amp; 4, 0 without one.</summary>
    public uint GetLineBit2() => LineRenderer is not null ? LineRenderer.Bits & 4 : 0;
    /// <summary>00963410: its +0x40 &amp; 8, 0 without one.</summary>
    public uint GetLineBit3() => LineRenderer is not null ? LineRenderer.Bits & 8 : 0;
    /// <summary>00963430: its +0x1C, 0 without one.</summary>
    public uint GetLineSubdivisionLevel() => LineRenderer is not null ? LineRenderer.Word1C : 0;
    /// <summary>00963450: FLD its +0x20 (0.0f, 00AE7244, without one); returned on the x87 stack.</summary>
    public float GetLineNoiseAmplitude() => LineRenderer is not null ? LineRenderer.NoiseAmplitude : 0f;
    /// <summary>00963470: FLD its +0x24 (0.0f without one).</summary>
    public float GetLineMergeAbortFactor() => LineRenderer is not null ? LineRenderer.MergeAbortFactor : 0f;
    /// <summary>00963490: FLD its +0x28 (1.0f, 00AE7240, without one).</summary>
    public float GetLineTextureTileFactor() => LineRenderer is not null ? LineRenderer.TextureTileFactor : 1f;

    /// <summary>009634B0(out uv): its +0x38 * 1000.0f and +0x3C * 1000.0f (each rounded), (0, 0) without one.</summary>
    public Vector2 GetLineUVOffsetRate() => LineRenderer is not null
        ? new Vector2(LineRenderer.UVOffsetDeltaPerMS.X * Thousand, LineRenderer.UVOffsetDeltaPerMS.Y * Thousand)
        : Vector2.Zero;

    // The float key step of 0095F550 / 0095F970 / 00960470 / 00960920: times[0] = 0, values[0] = start, the keys below
    // the age; deltas (v[i+1] - v[i]) FIDIV the signed time step; the last 0 or (key - v) / (key time * 1000.0f FISUB t).
    private static void FillFloatKeys(EnbParticleProperty<float> p, uint count, uint found, EnbHeapArray<uint> t, EnbHeapArray<float> v, EnbHeapArray<float> d)
    {
        t[0] = 0;
        v[0] = p.Start;
        for (uint k = 1; k < count; k++)
        {
            t[k] = (uint)EnbX87.Ftol(p.KeyTimes![k - 1] * Thousand);
            v[k] = p.Values![k - 1];
        }
        uint i = 0;
        for (; i < count - 1; i++)
            d[i] = EnbX87.DivByI32(v[i + 1] - v[i], (int)(t[i + 1] - t[i]));
        d[i] = found == p.NumKeyFrames ? 0f : (p.Values![i] - v[i]) / EnbX87.SubI32(p.KeyTimes![i] * Thousand, (int)t[i]);
    }

    // A float random table: one zero entry when the random is small, else 008C8F30(+0xC4) (at most 0x20) entries of
    // draw * scale (signed FILD, rounded once).
    private void FillFloatRandom(bool small, float scale, ref uint minus1, ref EnbHeapArray<float> table)
    {
        if (small)
        {
            if (table.IsNull || minus1 != 0) table.Make(1);
            minus1 = 0;
            table[0] = 0f;
            return;
        }
        uint size = RandomTableSize();
        if (table.IsNull || minus1 != size - 1) table.Make(size);
        minus1 = size - 1;
        for (uint e = 0; e <= minus1; e++) table[e] = EnbX87.MulI32((int)Random.NextUInt32(), scale);
    }

    /// <summary>0095F550(props): +0x1B0 = the random; below 0.0038f (00B11E34) with no keys: +0x1E4 released, +0x10C
    /// / +0x114 freed, +0x110 one entry (kept below 2), +0x108 = +0x174 = 0, +0x110[0] = the start. Otherwise +0x1E4
    /// made when missing and the keys as the float key step; the random table +0x174 / +0x178 with 2^-31 *
    /// random.</summary>
    public void SetOpacityKeyFrames(EnbParticleProperty<float> p)
    {
        OpacityRandom = p.Rand;
        bool small = MathF.Abs(p.Rand) < ColorThreshold;
        if (small && p.NumKeyFrames == 0)
        {
            Alpha.ReleaseRef();
            Alpha = default;
            AlphaKeyFrameTimes.Free();
            AlphaKeyFrameDeltas.Free();
            if (AlphaKeyFrameValues.IsNull || NumAlphaKeyFrames > 1) AlphaKeyFrameValues.Make(1);
            NumAlphaKeyFrames = 0;
            NumRandomAlphaEntriesMinus1 = 0;
            AlphaKeyFrameValues[0] = p.Start;
            return;
        }
        if (Alpha.IsNull) Alpha = EnbShareBuffer<float>.MakeZeroed(MaxNum);
        uint count = KeysBelowMaxAge(p, out uint found);
        if (count != NumAlphaKeyFrames)
        {
            NumAlphaKeyFrames = count;
            AlphaKeyFrameTimes.Make(count);
            AlphaKeyFrameValues.Make(count);
            AlphaKeyFrameDeltas.Make(count);
        }
        FillFloatKeys(p, NumAlphaKeyFrames, found, AlphaKeyFrameTimes, AlphaKeyFrameValues, AlphaKeyFrameDeltas);
        FillFloatRandom(small, RandomScale * p.Rand, ref NumRandomAlphaEntriesMinus1, ref RandomAlphaEntries);
    }

    /// <summary>0095F970(props): as 0095F550 on +0x118..+0x124 / +0x1E8 / +0x17C / +0x180 with the threshold 00B11E38 and
    /// +0x1B4 the random; the no-key branch also sets +0xC0 = values[0]. After the keys +0xC0 = the largest value (each
    /// step: +0xC0 &lt;= v[k] takes v[k]), then e = (age - t[last]) * delta[last] (unsigned FILD, rounded) + v[last],
    /// taken when not below +0xC0, then +0xC0 = |random| + +0xC0.</summary>
    public void SetSizeKeyFrames(EnbParticleProperty<float> p)
    {
        SizeRandom = p.Rand;
        bool small = MathF.Abs(p.Rand) < SizeThreshold;
        if (small && p.NumKeyFrames == 0)
        {
            Size.ReleaseRef();
            Size = default;
            SizeKeyFrameTimes.Free();
            SizeKeyFrameDeltas.Free();
            if (SizeKeyFrameValues.IsNull || NumSizeKeyFrames > 1) SizeKeyFrameValues.Make(1);
            NumSizeKeyFrames = 0;
            NumRandomSizeEntriesMinus1 = 0;
            SizeKeyFrameValues[0] = p.Start;
            MaxSize = SizeKeyFrameValues[0];
            return;
        }
        if (Size.IsNull) Size = EnbShareBuffer<float>.MakeZeroed(MaxNum);
        uint count = KeysBelowMaxAge(p, out uint found);
        if (count != NumSizeKeyFrames)
        {
            NumSizeKeyFrames = count;
            SizeKeyFrameTimes.Make(count);
            SizeKeyFrameValues.Make(count);
            SizeKeyFrameDeltas.Make(count);
        }
        var t = SizeKeyFrameTimes;
        EnbHeapArray<float> v = SizeKeyFrameValues, d = SizeKeyFrameDeltas;
        FillFloatKeys(p, NumSizeKeyFrames, found, t, v, d);
        uint n = NumSizeKeyFrames;
        MaxSize = v[0];
        for (uint k = 1; k < n; k++) MaxSize = MaxSize <= v[k] ? v[k] : MaxSize;
        float e = EnbX87.MulU32(MaxAge - t[n - 1], d[n - 1]) + v[n - 1];
        if (e < MaxSize) e = MaxSize;
        MaxSize = e;
        MaxSize = MathF.Abs(p.Rand) + MaxSize;
        FillFloatRandom(small, RandomScale * p.Rand, ref NumRandomSizeEntriesMinus1, ref RandomSizeEntries);
    }

    /// <summary>0095FE50(props, orientation random): +0x1C4 = the orientation random, +0x1B8 = random * 0.001f; with
    /// neither random at 0.000278f (00B11E3C / 00B11E40) or more, no keys and |start| below it: +0x1FC released, +0x12C
    /// / +0x134 / +0x130 / +0x138 freed, +0x128 = +0x184 = +0x18C = 0. Otherwise +0x1FC made when missing; values[0] =
    /// start * 0.001f, values[k] = key * 0.001f; half deltas ((v[i+1] - v[i]) FIDIV dt) * 0.5f, the last 0 or ((key *
    /// 0.001f - v) * 0.5f) / (key time * 1000.0f FISUB t); orientations o[0] = 0, o[i] = ((dt * h[i-1] + v[i-1]) * dt) +
    /// o[i-1] (dt the unsigned step, FILD qword). The tables +0x184 / +0x188 (random * 00B12068) and +0x18C / +0x190
    /// (orientation random * 2^-31).</summary>
    public void SetRotationKeyFrames(EnbParticleProperty<float> p, float orientationRandom)
    {
        float rr = p.Rand * Milliseconds;
        InitialOrientationRandom = orientationRandom;
        RotationRandom = rr;
        bool orientBig = RotationThreshold <= MathF.Abs(orientationRandom);
        bool randBig = RotationThreshold <= MathF.Abs(p.Rand);
        if (!orientBig && !randBig && p.NumKeyFrames == 0 && MathF.Abs(p.Start) < RotationThreshold)
        {
            Orientation.ReleaseRef();
            Orientation = default;
            RotationKeyFrameTimes.Free();
            HalfRotationKeyFrameDeltas.Free();
            RotationKeyFrameValues.Free();
            OrientationKeyFrameValues.Free();
            NumRotationKeyFrames = 0;
            NumRandomRotationEntriesMinus1 = 0;
            NumRandomOrientationEntriesMinus1 = 0;
            return;
        }
        if (Orientation.IsNull) Orientation = EnbShareBuffer<byte>.MakeZeroed(MaxNum);
        uint count = KeysBelowMaxAge(p, out uint found);
        if (count != NumRotationKeyFrames)
        {
            NumRotationKeyFrames = count;
            RotationKeyFrameTimes.Make(count);
            RotationKeyFrameValues.Make(count);
            HalfRotationKeyFrameDeltas.Make(count);
            OrientationKeyFrameValues.Make(count);
        }
        var t = RotationKeyFrameTimes;
        EnbHeapArray<float> v = RotationKeyFrameValues, h = HalfRotationKeyFrameDeltas, o = OrientationKeyFrameValues;
        t[0] = 0;
        v[0] = p.Start * Milliseconds;
        for (uint k = 1; k < NumRotationKeyFrames; k++)
        {
            t[k] = (uint)EnbX87.Ftol(p.KeyTimes![k - 1] * Thousand);
            v[k] = p.Values![k - 1] * Milliseconds;
        }
        uint i = 0;
        for (; i < NumRotationKeyFrames - 1; i++)
            h[i] = EnbX87.DivByI32(v[i + 1] - v[i], (int)(t[i + 1] - t[i])) * Half;
        h[i] = found == p.NumKeyFrames ? 0f
            : (p.Values![i] * Milliseconds - v[i]) * Half / EnbX87.SubI32(p.KeyTimes![i] * Thousand, (int)t[i]);
        o[0] = 0f;
        for (uint k = 1; k < NumRotationKeyFrames; k++)
        {
            uint dt = t[k] - t[k - 1];
            float a = EnbX87.MulU32(dt, h[k - 1]) + v[k - 1];
            o[k] = EnbX87.MulU32(dt, a) + o[k - 1];
        }
        FillFloatRandom(!randBig, p.Rand * RotationRandomScale, ref NumRandomRotationEntriesMinus1, ref RandomRotationEntries);
        FillFloatRandom(!orientBig, orientationRandom * RandomScale, ref NumRandomOrientationEntriesMinus1,
            ref RandomOrientationEntries);
    }

    /// <summary>00960470(props): +0x1BC = the random; below 0.1f (00B11E44) with no keys: +0x1EC and +0x1F0 released,
    /// +0x140 / +0x148 freed, +0x144 one entry (kept below 2), +0x13C = +0x194 = 0, +0x144[0] = the start. Otherwise
    /// render modes 3 / 4 make +0x1F0 (floats), the others +0x1EC (bytes), when missing; the float key step; the table
    /// +0x194 / +0x198 with random * 2^-31.</summary>
    public void SetFrameKeyFrames(EnbParticleProperty<float> p)
    {
        FrameRandom = p.Rand;
        bool small = MathF.Abs(p.Rand) < FrameThreshold;
        if (small && p.NumKeyFrames == 0)
        {
            Frame.ReleaseRef();
            Frame = default;
            UCoord.ReleaseRef();
            UCoord = default;
            FrameKeyFrameTimes.Free();
            FrameKeyFrameDeltas.Free();
            if (FrameKeyFrameValues.IsNull || NumFrameKeyFrames > 1) FrameKeyFrameValues.Make(1);
            NumFrameKeyFrames = 0;
            NumRandomFrameEntriesMinus1 = 0;
            FrameKeyFrameValues[0] = p.Start;
            return;
        }
        if (RenderMode == 3 || RenderMode == 4)
        {
            if (UCoord.IsNull) UCoord = EnbShareBuffer<float>.MakeZeroed(MaxNum);
        }
        else if (Frame.IsNull) Frame = EnbShareBuffer<byte>.MakeZeroed(MaxNum);
        uint count = KeysBelowMaxAge(p, out uint found);
        if (count != NumFrameKeyFrames)
        {
            NumFrameKeyFrames = count;
            FrameKeyFrameTimes.Make(count);
            FrameKeyFrameValues.Make(count);
            FrameKeyFrameDeltas.Make(count);
        }
        FillFloatKeys(p, NumFrameKeyFrames, found, FrameKeyFrameTimes, FrameKeyFrameValues, FrameKeyFrameDeltas);
        FillFloatRandom(small, p.Rand * RandomScale, ref NumRandomFrameEntriesMinus1, ref RandomFrameEntries);
    }

    /// <summary>00960920(props): +0x1C0 = the random; below 1e-5f (00B11E48) with no keys: +0x150 / +0x158 freed,
    /// +0x154 one entry (kept below 2), +0x14C = +0x19C = 0, +0x154[0] = the start. Otherwise the float key step and
    /// the table +0x19C / +0x1A0 with random * 2^-31 (no share buffer).</summary>
    public void SetBlurTimeKeyFrames(EnbParticleProperty<float> p)
    {
        BlurTimeRandom = p.Rand;
        bool small = MathF.Abs(p.Rand) < BlurThreshold;
        if (small && p.NumKeyFrames == 0)
        {
            BlurTimeKeyFrameTimes.Free();
            BlurTimeKeyFrameDeltas.Free();
            if (BlurTimeKeyFrameValues.IsNull || NumBlurTimeKeyFrames > 1) BlurTimeKeyFrameValues.Make(1);
            NumBlurTimeKeyFrames = 0;
            NumRandomBlurTimeEntriesMinus1 = 0;
            BlurTimeKeyFrameValues[0] = p.Start;
            return;
        }
        uint count = KeysBelowMaxAge(p, out uint found);
        if (count != NumBlurTimeKeyFrames)
        {
            NumBlurTimeKeyFrames = count;
            BlurTimeKeyFrameTimes.Make(count);
            BlurTimeKeyFrameValues.Make(count);
            BlurTimeKeyFrameDeltas.Make(count);
        }
        FillFloatKeys(p, NumBlurTimeKeyFrames, found, BlurTimeKeyFrameTimes, BlurTimeKeyFrameValues, BlurTimeKeyFrameDeltas);
        FillFloatRandom(small, p.Rand * RandomScale, ref NumRandomBlurTimeEntriesMinus1, ref RandomBlurTimeEntries);
    }

    /// <summary>vt+0x130 = 0095ED60(area, values, costs): f = +0xC4 (unsigned FILD) * 0.0625f / 0.125f / 0.25f / 0.5f by
    /// render mode 0 / 1 / 3 / 4, (2 * +0xC4 - 1) * 0.0625f for mode 2, 0 otherwise; costs[i] = i * f (unsigned FILD,
    /// rounded), 1e-6f (00AE7928) when 0. r = the first i whose BBB148[i] (FLT_MAX each) is not below the area (+0x21C
    /// when none), values[0..r] = FLT_MAX (r = +0x21C - 1 when none was found); values[j] for j past r = (s * +0x2AC *
    /// area) / costs[j], s = 1.0f - 0.5f / (c * c) when the cost is above 1e-4f (00AE7840), else 0; values[+0x21C] =
    /// -1.0f (00B11560). Returns r.</summary>
    public override int CalculateCostValueArrays(float screenArea, Span<float> values, Span<float> costs)
    {
        uint n = LodCount;
        uint c4 = (uint)MaxNum;
        float f = RenderMode switch
        {
            0 => EnbX87.MulU32(c4, 0.0625f),
            1 => EnbX87.MulU32(c4, 0.125f),
            2 => EnbX87.MulU32(c4 * 2 - 1, 0.0625f),
            3 => EnbX87.MulU32(c4, 0.25f),
            4 => EnbX87.MulU32(c4, Half),
            _ => 0f,
        };
        for (uint i = 0; i < n; i++)
        {
            float c = EnbX87.MulU32(i, f);
            costs[(int)i] = c == 0f ? MinCost : c;
        }
        uint r = 0;
        while (r < n && !(screenArea <= float.MaxValue))
        {
            values[(int)r] = float.MaxValue;
            r++;
        }
        if (r < n) values[(int)r] = float.MaxValue;
        else r = n - 1;
        for (uint j = r + 1; j < n; j++)
        {
            float c = costs[(int)j];
            float s = MinCostForValue < c ? 1f - Half / (c * c) : 0f;
            values[(int)j] = s * LodBias * screenArea / c;
        }
        values[(int)n] = -1f;
        return (int)r;
    }

    /// <summary>00AE78F8.</summary>
    private static readonly float Pi = BitConverter.UInt32BitsToSingle(0x40490FDB);
    /// <summary>00AE74F8 (0x3DCCCCCD).</summary>
    private static readonly float NewAreaWeight = BitConverter.UInt32BitsToSingle(0x3DCCCCCD);
    /// <summary>00AEEDD4 (0x3F666666).</summary>
    private static readonly float OldAreaWeight = BitConverter.UInt32BitsToSingle(0x3F666666);
    /// <summary>00AFE98C (0x43800000).</summary>
    private const float OrientationScale = 256f;

    // DAT_00BFAE3C, the WW3D sync time.
    private static uint SyncNow() => EnbTextureMapperClass.ConstructionTime();

    // The position share buffer the frame uses: +0x1D4 without ping-pong, else +0x1D4 + (00BFAE58 & 1) * 4.
    private EnbShareBuffer<Vector3> CurrentPositions() => !PingPongPosition || (EnbWW3D.FrameCount & 1) == 0 ? Position0 : Position1;

    // The other one of the pair: +0x1D4 + ((00BFAE58 & 1) ^ 1) * 4.
    private EnbShareBuffer<Vector3> PreviousPositions() => (EnbWW3D.FrameCount & 1) == 0 ? Position1 : Position0;

    /// <summary>00961D10: when the sync time moved on since +0xB8: 00962070, 009623E0, 009624A0(elapsed) when +0xD4 is
    /// above 0; then +0xCC = +0xD0, +0xD4 += +0xD8, +0xD8 = 0, +0xB8 = now, +0xF4 = 1. When +0xF4 is set: no live
    /// particles clears the box; else the min / max of the live positions (Start..End, wrapping when End is not past
    /// Start), widened by +0xC0, gives the centre (min + max) * 0.5 and the extent (max - min) * 0.5; +0xF4 = 0.</summary>
    public void UpdateBounds()
    {
        AdvanceParticles();
        if (!BoundingBoxDirty) return;
        if (NonNewNum == 0)
        {
            BoxCenter = Vector3.Zero;
            BoxExtent = Vector3.Zero;
            BoundingBoxDirty = false;
            return;
        }
        var pos = CurrentPositions();
        uint start = (uint)Start, end = (uint)End;
        var first = pos[start];
        float maxX = first.X, maxY = first.Y, maxZ = first.Z, minX = first.X, minY = first.Y, minZ = first.Z;
        uint hi = end, lo = end;
        if (end <= start)
        {
            hi = (uint)MaxNum;
            lo = 0;
        }
        void Take(uint from, uint to)
        {
            for (uint i = from; i < to; i++)
            {
                var p = pos[i];
                if (maxX < p.X) maxX = p.X;
                if (maxY < p.Y) maxY = p.Y;
                if (maxZ < p.Z) maxZ = p.Z;
                if (p.X < minX) minX = p.X;
                if (p.Y < minY) minY = p.Y;
                if (p.Z < minZ) minZ = p.Z;
            }
        }
        Take(start, hi);
        Take(lo, end);
        maxX = MaxSize + maxX;
        maxY = MaxSize + maxY;
        maxZ = MaxSize + maxZ;
        minX = minX - MaxSize;
        minY = minY - MaxSize;
        minZ = minZ - MaxSize;
        BoxCenter = new Vector3((minX + maxX) * Half, (minY + maxY) * Half, (minZ + maxZ) * Half);
        BoxExtent = new Vector3((maxX - minX) * Half, (maxY - minY) * Half, (maxZ - minZ) * Half);
        BoundingBoxDirty = false;
    }

    /// <summary>The step 00961D10 and Render 0095D8E0 both inline: when the sync time moved on since +0xB8: 00962070,
    /// 009623E0, 009624A0(elapsed) when +0xD4 is above 0; +0xCC = +0xD0, +0xD4 += +0xD8, +0xD8 = 0, +0xB8 = now, +0xF4 =
    /// 1.</summary>
    public void AdvanceParticles()
    {
        uint elapsed = SyncNow() - LastUpdateTime;
        if (elapsed == 0) return;
        AddNewParticles();
        KillOldParticles();
        if (NonNewNum > 0) UpdateKinematicState(elapsed);
        int newNum = NewNum;
        End = NewEnd;
        NewNum = 0;
        NonNewNum += newNum;
        LastUpdateTime = SyncNow();
        BoundingBoxDirty = true;
    }

    /// <summary>00962070: each queued particle (+0x8C entries of 0x20: position, velocity, time stamp, group byte; head
    /// +0x90, count +0x98) is taken off the queue; its stamp goes to +0x210[+0xD0]; when younger than +0xB4 (age t as a
    /// float): position t * v + p (with +0xB0: ((a * 0.5) * t + v) * t + p) and velocity v (with +0xB0: t * a + v) at
    /// +0xD0; ping-pong also copies p to the other buffer; the group byte; +0xD0 wraps forward, +0xD8 + 1, and a full
    /// buffer drops its oldest (+0xC8 forward, +0xD4 - 1; past empty: +0xCC forward, +0xD4 = 0, +0xD8 back).</summary>
    public void AddNewParticles()
    {
        uint now = SyncNow();
        var pos = CurrentPositions();
        var prev = PingPongPosition ? PreviousPositions() : default;
        var groups = GroupID;
        var queue = NewParticleQueue;
        while (NewParticleQueueCount != 0)
        {
            int q = NewParticleQueueStart << 5;
            NewParticleQueueStart++;
            if (NewParticleQueueStart == MaxNum) NewParticleQueueStart = 0;
            NewParticleQueueCount--;
            TimeStamp[NewEnd] = BitConverter.ToUInt32(queue.AsSpan(q + 0x18));
            int i = NewEnd;
            uint age = now - TimeStamp[i];
            if (age >= MaxAge) continue;
            float t = age;
            float px = BitConverter.ToSingle(queue.AsSpan(q)), py = BitConverter.ToSingle(queue.AsSpan(q + 4)), pz = BitConverter.ToSingle(queue.AsSpan(q + 8));
            float vx = BitConverter.ToSingle(queue.AsSpan(q + 0xC)), vy = BitConverter.ToSingle(queue.AsSpan(q + 0x10)), vz = BitConverter.ToSingle(queue.AsSpan(q + 0x14));
            if (!HasAccel)
            {
                pos[i] = new Vector3(t * vx + px, t * vy + py, t * vz + pz);
                Velocity[i] = new Vector3(vx, vy, vz);
            }
            else
            {
                float y = (Accel.Y * Half * t + vy) * t + py;
                float z = (Accel.Z * Half * t + vz) * t + pz;
                float x = (Accel.X * Half * t + vx) * t + px;
                pos[i] = new Vector3(x, y, z);
                Velocity[i] = new Vector3(t * Accel.X + vx, t * Accel.Y + vy, t * Accel.Z + vz);
            }
            if (PingPongPosition) prev[i] = new Vector3(px, py, pz);
            groups[NewEnd] = queue[q + 0x1C];
            NewEnd++;
            if (NewEnd == MaxNum) NewEnd = 0;
            int newNum = NewNum;
            NewNum = newNum + 1;
            if (NonNewNum + NewNum == MaxNum + 1)
            {
                Start++;
                if (Start == MaxNum) Start = 0;
                NonNewNum--;
                if (NonNewNum == -1)
                {
                    End++;
                    if (End == MaxNum) End = 0;
                    NonNewNum = 0;
                    NewNum = newNum;
                }
            }
        }
    }

    // The live range: [Start, hi) then [lo, End); it wraps (hi = +0xC4, lo = 0) when End is not past Start and the
    // buffer is not empty.
    private void LiveRange(out uint hi, out uint lo)
    {
        uint start = (uint)Start, end = (uint)End;
        hi = end;
        lo = end;
        if (end <= start && (start != end || NonNewNum != 0))
        {
            lo = 0;
            hi = (uint)MaxNum;
        }
    }

    /// <summary>009623E0: from +0xC8 over the live range, each particle at or past +0xB4 old is dropped (+0xD4 - 1)
    /// until the first younger one; +0xC8 = where it stopped.</summary>
    public void KillOldParticles()
    {
        uint now = SyncNow();
        LiveRange(out uint hi, out uint lo);
        uint end = (uint)End;
        uint i = (uint)Start;
        for (; i < hi; i++)
        {
            if (now - TimeStamp[i] < MaxAge)
            {
                Start = (int)i;
                return;
            }
            NonNewNum--;
        }
        for (i = lo; i < end; i++)
        {
            if (now - TimeStamp[i] < MaxAge) break;
            NonNewNum--;
        }
        Start = (int)i;
    }

    /// <summary>009624A0(dt): over the live range with t = dt as a float: position t * v + p; with +0xB0 also (t * v +
    /// p) + (t * t * 0.5) * a and velocity t * a + v. Ping-pong without +0xB0 works in the current buffer; with +0xB0
    /// it reads the other one.</summary>
    public void UpdateKinematicState(uint dt)
    {
        LiveRange(out uint hi, out uint lo);
        float t = dt;
        var cur = CurrentPositions();
        var src = PingPongPosition && HasAccel ? PreviousPositions() : cur;
        var vel = Velocity;
        float vx = 0f, vy = 0f, vz = 0f, cx = 0f, cy = 0f, cz = 0f;
        if (HasAccel)
        {
            vx = t * Accel.X;
            vy = t * Accel.Y;
            vz = t * Accel.Z;
            float tt = t * t * Half;
            cx = tt * Accel.X;
            cy = tt * Accel.Y;
            cz = tt * Accel.Z;
        }
        void Step(uint from, uint to)
        {
            for (uint i = from; i < to; i++)
            {
                var v = vel[i];
                var p = src[i];
                if (!HasAccel) cur[i] = new Vector3(t * v.X + p.X, t * v.Y + p.Y, t * v.Z + p.Z);
                else
                {
                    cur[i] = new Vector3(t * v.X + p.X + cx, t * v.Y + p.Y + cy, t * v.Z + p.Z + cz);
                    vel[i] = new Vector3(vx + v.X, vy + v.Y, vz + v.Z);
                }
            }
        }
        Step((uint)Start, hi);
        Step(lo, (uint)End);
    }

    /// <summary>00960F80: when any of colour / alpha / size / orientation / frame / u (+0x1E0..+0x1FC) is present or
    /// the mode is 3 / 4: over the live range, each channel's key cursor walks down to the key at or below the age
    /// (t = age - key time, an exact FILD): colour (t * d + v) + random, alpha and size (t * d + random) + v (size
    /// clamped at 0), orientation __ftol(((((t * hd + v) * t + age * rr) + ro) + o) * 256), frame __ftol((t * d +
    /// random) + v), u (t * d + random) + v on the frame cursor; the tail (+0x1F4) is p - (b * v) * 1000 per axis
    /// with b the blur time (its first value without keys).</summary>
    public void UpdateVisualState()
    {
        uint now = SyncNow();
        bool lines = RenderMode == 3 || RenderMode == 4;
        if (Color.IsNull && Alpha.IsNull && Size.IsNull && Orientation.IsNull && Frame.IsNull && UCoord.IsNull && !lines) return;
        LiveRange(out uint hi, out uint lo);
        int ck = (int)NumColorKeyFrames - 1, ak = (int)NumAlphaKeyFrames - 1, sk = (int)NumSizeKeyFrames - 1;
        int rk = (int)NumRotationKeyFrames - 1, fk = (int)NumFrameKeyFrames - 1, bk = (int)NumBlurTimeKeyFrames - 1;
        var col = Color;
        var alpha = Alpha;
        var size = Size;
        var orient = Orientation;
        var frame = Frame;
        var u = UCoord;
        var tail = TailPosition;
        var pos = CurrentPositions();
        void One(uint i)
        {
            uint age = now - TimeStamp[i];
            if (!col.IsNull)
            {
                while (age < ColorKeyFrameTimes[ck]) ck--;
                uint t = age - ColorKeyFrameTimes[ck];
                var d = ColorKeyFrameDeltas[ck];
                var v = ColorKeyFrameValues[ck];
                var r = RandomColorEntries[NumRandomColorEntriesMinus1 & i];
                float y = EnbX87.MulU32(t, d.Y) + v.Y + r.Y;
                float x = EnbX87.MulU32(t, d.X) + v.X + r.X;
                float z = EnbX87.MulU32(t, d.Z) + v.Z + r.Z;
                col[i] = new Vector3(x, y, z);
            }
            if (!alpha.IsNull)
            {
                while (age < AlphaKeyFrameTimes[ak]) ak--;
                uint t = age - AlphaKeyFrameTimes[ak];
                alpha[i] = EnbX87.MulU32(t, AlphaKeyFrameDeltas[ak]) + RandomAlphaEntries[NumRandomAlphaEntriesMinus1 & i]
                    + AlphaKeyFrameValues[ak];
            }
            if (!size.IsNull)
            {
                while (age < SizeKeyFrameTimes[sk]) sk--;
                uint t = age - SizeKeyFrameTimes[sk];
                float s = EnbX87.MulU32(t, SizeKeyFrameDeltas[sk]) + RandomSizeEntries[NumRandomSizeEntriesMinus1 & i]
                    + SizeKeyFrameValues[sk];
                if (s < 0f) s = 0f;
                size[i] = s;
            }
            if (!orient.IsNull)
            {
                while (age < RotationKeyFrameTimes[rk]) rk--;
                uint t = age - RotationKeyFrameTimes[rk];
                float a = EnbX87.MulU32(t, EnbX87.MulU32(t, HalfRotationKeyFrameDeltas[rk]) + RotationKeyFrameValues[rk]);
                a = a + EnbX87.MulU32(age, RandomRotationEntries[NumRandomRotationEntriesMinus1 & i]);
                a = a + RandomOrientationEntries[NumRandomOrientationEntriesMinus1 & i];
                a = (a + OrientationKeyFrameValues[rk]) * OrientationScale;
                orient[i] = (byte)EnbX87.Ftol(a);
            }
            if (!frame.IsNull)
            {
                while (age < FrameKeyFrameTimes[fk]) fk--;
                uint t = age - FrameKeyFrameTimes[fk];
                float f = EnbX87.MulU32(t, FrameKeyFrameDeltas[fk]) + RandomFrameEntries[NumRandomFrameEntriesMinus1 & i]
                    + FrameKeyFrameValues[fk];
                frame[i] = (byte)EnbX87.Ftol(f);
            }
            if (!u.IsNull)
            {
                while (age < FrameKeyFrameTimes[fk]) fk--;
                uint t = age - FrameKeyFrameTimes[fk];
                u[i] = EnbX87.MulU32(t, FrameKeyFrameDeltas[fk]) + RandomFrameEntries[NumRandomFrameEntriesMinus1 & i]
                    + FrameKeyFrameValues[fk];
            }
            if (!tail.IsNull)
            {
                float b = BlurTimeKeyFrameValues[0];
                if (!BlurTimeKeyFrameTimes.IsNull)
                {
                    while (age < BlurTimeKeyFrameTimes[bk]) bk--;
                    uint t = age - BlurTimeKeyFrameTimes[bk];
                    b = EnbX87.MulU32(t, BlurTimeKeyFrameDeltas[bk]) + RandomBlurTimeEntries[NumRandomBlurTimeEntriesMinus1 & i]
                        + BlurTimeKeyFrameValues[bk];
                }
                var v = Velocity[i];
                float bx = b * v.X, by = b * v.Y, bz = b * v.Z;
                float ox = bx * Thousand, oy = by * Thousand, oz = bz * Thousand;
                var p = pos[i];
                tail[i] = new Vector3(p.X - ox, p.Y - oy, p.Z - oz);
            }
        }
        for (uint i = (uint)Start; i < hi; i++) One(i);
        for (uint i = lo; i < (uint)End; i++) One(i);
    }

    /// <summary>DAT_00B11DA8: the decimation rank of each slot by its index &amp; 0xF; 0095DA60 keeps a slot whose rank is at
    /// or above +0x218.</summary>
    private static readonly uint[] DecimationRank = [0xB, 3, 7, 0xE, 0, 0xD, 1, 2, 5, 0xC, 0xF, 6, 9, 8, 4, 0xA];

    /// <summary>0095DA60(&amp;apt, &amp;count): with +0xD4 at or above +0xC4 (unsigned) and +0x218 at 0 the count is +0xD4
    /// and no table is given. Otherwise the slots in [lo, End) then [Start, hi) (lo = Start and hi = End, or 0 and +0xC4
    /// when the live range wraps) whose rank (DAT_00B11DA8) is at or above +0x218 are listed in +0x200 from the count
    /// on, and the table is +0x200.</summary>
    public EnbShareBuffer<int> FillActivePointTable(ref int count)
    {
        int nonNew = NonNewNum;
        if ((uint)MaxNum <= (uint)nonNew && LodLevel == 0)
        {
            count = nonNew;
            return default;
        }
        uint end = (uint)End, start = (uint)Start;
        uint a = start, b = end, c = end;
        if (end <= start && (start != end || nonNew != 0))
        {
            a = 0;
            b = start;
            c = (uint)MaxNum;
        }
        var table = APT;
        for (; a < end; a++)
            if ((uint)LodLevel <= DecimationRank[a & 0xF]) table[count++] = (int)a;
        for (; b < c; b++)
            if ((uint)LodLevel <= DecimationRank[b & 0xF]) table[count++] = (int)b;
        return APT;
    }

    /// <summary>0095DB30: without colour (+0x1E0) and alpha (+0x1E4) the RGBA buffer +0x1DC is released and cleared.
    /// Otherwise it is made (0x10 per particle, +0xC4 of them) when missing and filled: colour and alpha 008D3470,
    /// colour with alpha 1.0 008D34C0, white (1, 1, 1) with alpha 008D3500; then clamped in place to 0..1 (008D36C0).</summary>
    public void UpdateColorBuffer()
    {
        if (Color.IsNull && Alpha.IsNull)
        {
            Buffer1DC.ReleaseRef();
            Buffer1DC = default;
            return;
        }
        int n = MaxNum;
        if (Buffer1DC.IsNull) Buffer1DC = EnbShareBuffer<Vector4>.MakeZeroed(MaxNum);
        var dst = Buffer1DC;
        if (!Color.IsNull)
        {
            if (!Alpha.IsNull) GatherColorAlpha(dst, Color, Alpha, n);
            else GatherColorConstantAlpha(dst, Color, 1f, n);
        }
        else GatherConstantColorAlpha(dst, Vector3.One, Alpha, n);
        ClampInPlace(dst, 0f, 1f, n);
    }

    /// <summary>008D3470(dst, rgb, alpha, n): dst[i] = (rgb[i], alpha[i]).</summary>
    public static void GatherColorAlpha(Span<Vector4> dst, ReadOnlySpan<Vector3> rgb, ReadOnlySpan<float> alpha, int n)
    {
        for (int i = 0; i < n; i++) dst[i] = new Vector4(rgb[i], alpha[i]);
    }

    /// <summary>008D34C0(dst, rgb, a, n): dst[i] = (rgb[i], a).</summary>
    public static void GatherColorConstantAlpha(Span<Vector4> dst, ReadOnlySpan<Vector3> rgb, float a, int n)
    {
        for (int i = 0; i < n; i++) dst[i] = new Vector4(rgb[i], a);
    }

    /// <summary>008D3500(dst, &amp;rgb, alpha, n): dst[i] = (rgb, alpha[i]).</summary>
    public static void GatherConstantColorAlpha(Span<Vector4> dst, Vector3 rgb, ReadOnlySpan<float> alpha, int n)
    {
        for (int i = 0; i < n; i++) dst[i] = new Vector4(rgb, alpha[i]);
    }

    /// <summary>008D36C0(dst, src, lo, hi, n) with dst = src, as 0095DB30 calls it: per component the value becomes lo
    /// unless lo &lt;= v, is stored, and is read back for v &lt;= hi, else hi.</summary>
    public static void ClampInPlace(Span<Vector4> v, float lo, float hi, int n)
    {
        for (int i = 0; i < n; i++)
        {
            var e = v[i];
            e.X = lo <= e.X ? e.X : lo;
            e.X = e.X <= hi ? e.X : hi;
            e.Y = lo <= e.Y ? e.Y : lo;
            e.Y = e.Y <= hi ? e.Y : hi;
            e.Z = lo <= e.Z ? e.Z : lo;
            e.Z = e.Z <= hi ? e.Z : hi;
            e.W = lo <= e.W ? e.W : lo;
            e.W = e.W <= hi ? e.W : hi;
            v[i] = e;
        }
    }

    /// <summary>0095DC90(rinfo), modes 0 / 1: 0095DA60; the point group's constants for each absent channel (colour =
    /// the first colour value 00954730, +0x44 = the first alpha 00954770, +0x34 = the first size 00954710, +0x48 = 0
    /// 00954790, +0x49 = __ftol(the first frame value) 009547B0); 0095DB30; Set_Arrays 00954600(the frame's positions,
    /// +0x1DC, the table, +0x1E8, +0x1FC, +0x1EC, count, 0, 0, 0, 0); 00961D10; Render 00954960(rinfo, the
    /// transform).</summary>
    public void DrawPoints(ref EnbRenderInfoClass rinfo)
    {
        int count = 0;
        var table = FillActivePointTable(ref count);
        var group = PointGroup!;
        if (Color.IsNull)
        {
            var c = ColorKeyFrameValues[0];
            group.SetPointColor(c.X, c.Y, c.Z);
        }
        if (Alpha.IsNull) group.SetPointSize(AlphaKeyFrameValues[0]);
        if (Size.IsNull) group.Field34 = BitConverter.SingleToInt32Bits(SizeKeyFrameValues[0]);
        if (Orientation.IsNull) group.Byte48 = 0;
        if (Frame.IsNull) group.Byte49 = (byte)EnbX87.Ftol(FrameKeyFrameValues[0]);
        var positions = !PingPongPosition || (EnbWW3D.FrameCount & 1) == 0 ? Position0 : Position1;
        UpdateColorBuffer();
        group.SetArrays(positions, Buffer1DC, table, Size, Orientation, Frame, count, 0, 0, 0, 0);
        UpdateBounds();
        group.Render(ref rinfo, Transform);
    }

    /// <summary>0095DDE0's static lists (the vector classes at 00C06A78 points, 00C07460 colours and 00C07450 group
    /// ids, built on first use by 00963C50 / 00963D20 / 00963DF0 and freed by the exit handlers 0095E4B0 / 0095E460 /
    /// 0095E410). Emptying them keeps the block; an add at capacity grows it (00963CF0 / 00963DC0 / 00963E70).</summary>
    public static EnbHeapSimpleDynVec<Vector3> SegLinePoints;
    /// <summary>00C07460.</summary>
    public static EnbHeapSimpleDynVec<Vector4> SegLineColours;
    /// <summary>00C07450.</summary>
    public static EnbHeapSimpleDynVec<byte> SegLineGroups;

    /// <summary>0095DDE0(rinfo) (RET 4), mode 2. The renderer +0x1CC has its +0x40 bit 1 rewritten with its own value (no
    /// change; a null renderer is read through, so it throws here). The frame's positions (+0x1D4, or +0x1D8 with
    /// ping-pong on an odd 00BFAE58) and the group ids +0x204; 0095DB30; then the colour per particle from +0x1DC, or
    /// without it the constant (the first colour key +0x100, the first alpha key +0x110). The three lists emptied; the
    /// slots [+0xC8, +0xCC), or when the live range wraps (+0xCC at most +0xC8, and they differ or +0xD4 is not 0)
    /// [+0xC8, +0xC4) then [0, +0xCC), whose rank (DAT_00B11DA8) is at or above +0x218 add their position, colour and
    /// group id. With an emitter (+0x214) that is emitting (0097E180: +0xD8 set) and the last added group id (0 when none)
    /// equal to +0x2B4, the tail point 0097E260 (the origin with the emitter's +0xFD, else its transform's translation)
    /// is added with the last added colour (the constant when none) and that group id. With any point, vt+0xF8 (the
    /// object sphere) and each run of equal group ids longer than one point drawn by 009BEB20(rinfo, +0x1C, the run's
    /// length, its points, the sphere, its colours).</summary>
    public void DrawSegmentLines(ref EnbRenderInfoClass rinfo)
    {
        var line = LineRenderer!;
        var positions = CurrentPositions();
        var groups = GroupID;
        UpdateColorBuffer();
        Vector4 constant = default;
        var colours = Buffer1DC;
        if (colours.IsNull)
        {
            var c = ColorKeyFrameValues[0];
            constant = new Vector4(c.X, c.Y, c.Z, AlphaKeyFrameValues[0]);
        }
        uint start = (uint)Start, end = (uint)End;
        uint hi = end, lo = end;
        if (end <= start && (start != end || NonNewNum != 0))
        {
            hi = (uint)MaxNum;
            lo = 0;
        }
        SegLinePoints.Count = 0;
        SegLineColours.Count = 0;
        SegLineGroups.Count = 0;
        byte lastGroup = 0;
        Vector4 lastColour = constant;
        for (uint i = start; i < hi; i++) ListSlot(i, positions, colours, constant, groups, ref lastColour, ref lastGroup);
        for (uint i = lo; i < end; i++) ListSlot(i, positions, colours, constant, groups, ref lastColour, ref lastGroup);
        if (Emitter is not null)
        {
            var emitter = (EnbParticleEmitterClass)Emitter;
            if (emitter.Active && lastGroup == Byte2B4)
            {
                var t = emitter.Transform;
                SegLinePoints.Add(emitter.BufferFollowsTransform ? Vector3.Zero : new Vector3(t.M14, t.M24, t.M34));
                SegLineColours.Add(lastColour);
                SegLineGroups.Add(lastGroup);
            }
        }
        int n = SegLinePoints.Count;
        if (n <= 0) return;
        var sphere = new EnbSphereClass();
        GetObjectSphere(ref sphere);
        for (int i = 0, j; i < n; i = j)
        {
            j = i;
            while (j < n && SegLineGroups[j] == SegLineGroups[i]) j++;
            if (j - i > 1)
                line.Render(Transform, (uint)(j - i), SegLinePoints.Entries.Slice(i, j - i), sphere,
                    SegLineColours.Entries.Slice(i, j - i));
        }
    }

    private void ListSlot(uint i, EnbShareBuffer<Vector3> positions, EnbShareBuffer<Vector4> colours, Vector4 constant, EnbShareBuffer<byte> groups,
        ref Vector4 lastColour, ref byte lastGroup)
    {
        if ((uint)LodLevel > DecimationRank[i & 0xF]) return;
        SegLinePoints.Add(positions[i]);
        lastColour = colours.IsNull ? constant : colours[i];
        SegLineColours.Add(lastColour);
        lastGroup = groups[i];
        SegLineGroups.Add(lastGroup);
    }

    /// <summary>00963600: the renderer's texture with a reference added: the point group's (00954860), else the line
    /// group's (0097BA90), else the segment line's (009BEA80), else null.</summary>
    public EnbTextureClass? GetTexture()
    {
        if (PointGroup is not null) return PointGroup.GetTexture();
        if (LineGroup is not null) return LineGroup.GetTexture();
        if (LineRenderer is not null) return LineRenderer.GetTexture();
        return null;
    }

    /// <summary>00963640(texture): the point group's 00954830, else the line group's 0097BA60, else the segment
    /// line's 009BEA50 (each adds a reference to the new one and releases the old one).</summary>
    public void SetTexture(EnbTextureClass? texture)
    {
        if (PointGroup is not null)
        {
            PointGroup.SetTexture(texture);
            return;
        }
        if (LineGroup is not null)
        {
            LineGroup.SetTexture(texture);
            return;
        }
        LineRenderer?.SetTexture(texture);
    }

    /// <summary>009634F0: with a texture (00963600, its reference released again) 2. Otherwise by the renderer's
    /// shader (point group 00954890, else line group 0097BAC0, else the segment line's +4, else DAT_00C01140): bits
    /// 0xE0 of 0x40 give 1; with bits 0xC000 of 0x4000, 0xE0 bits of 0x20 or 0x60 give 0; with 0xC000 bits of 0x8000
    /// and 0xE0 bits of 0xA0, 3; else 3 with bit 0x40000, 2 without.</summary>
    public int LineColorMode()
    {
        var texture = GetTexture();
        if (texture is not null)
        {
            texture.ReleaseRef();
            return 2;
        }
        uint shader = PointGroup is not null ? PointGroup.Shader
            : LineGroup is not null ? LineGroup.Shader
            : LineRenderer is not null ? LineRenderer.Shader
            : EnbLandClass.PresetShaderC01140;
        uint blend = shader & 0xE0;
        if (blend == 0x40) return 1;
        if ((shader & 0xC000) == 0x4000 && (blend == 0x20 || blend == 0x60)) return 0;
        if ((shader & 0xC000) == 0x8000 && blend == 0xA0) return 3;
        return (shader & 0x40000) == 0x40000 ? 3 : 2;
    }

    private void ReleaseBuffer1F8()
    {
        Buffer1F8.ReleaseRef();
        Buffer1F8 = default;
    }

    /// <summary>0095E500(rinfo), modes 3 / 4: 0095DA60; the line group's constants for each absent channel (colour =
    /// the first colour value 0097B960, alpha 0097B9E0, size 0097B940, u = the first frame value 0097BA00 without
    /// +0x1EC); the frame's positions; 0095DB30; then by 009634F0: 0 or 1 release +0x1F8 and set +0x15C..+0x168 to 0
    /// or 1.0f; 2 copies the RGBA buffer +0x1DC into +0x1F8 (made, +0xC4 Vector4s, when missing; 008D3440 dword
    /// copies) or, without it, releases +0x1F8 and loads (the first colour, the first alpha) into +0x15C..+0x168
    /// through the x87 stack; 3 copies +0x1DC with w = 0 (x through the x87 stack) or loads (the first colour, 0).
    /// Without +0x1F8, 0097B9A0(+0x15C). Set_Arrays 0097B820(positions, +0x1F4, +0x1DC, +0x1F8, the table, +0x1E8,
    /// +0x1F0, count); 00961D10; the line group's Render 0097BAF0(rinfo, the transform).</summary>
    public void DrawLineGroup(ref EnbRenderInfoClass rinfo)
    {
        int count = 0;
        var table = FillActivePointTable(ref count);
        var group = LineGroup!;
        if (Color.IsNull) group.SetDefaultColor(ColorKeyFrameValues[0]);
        if (Alpha.IsNull) group.SetDefaultAlpha(AlphaKeyFrameValues[0]);
        if (Size.IsNull) group.SetDefaultSize(SizeKeyFrameValues[0]);
        if (Frame.IsNull) group.SetDefaultU(FrameKeyFrameValues[0]);
        var positions = !PingPongPosition || (EnbWW3D.FrameCount & 1) == 0 ? Position0 : Position1;
        UpdateColorBuffer();
        switch (LineColorMode())
        {
            case 0:
                ReleaseBuffer1F8();
                Words15C[0] = Words15C[1] = Words15C[2] = Words15C[3] = 0;
                break;
            case 1:
                ReleaseBuffer1F8();
                Words15C[0] = Words15C[1] = Words15C[2] = Words15C[3] = 0x3F800000;
                break;
            case 2:
                if (Buffer1DC.IsNull)
                {
                    ReleaseBuffer1F8();
                    float alpha = AlphaKeyFrameValues[0];
                    var c = ColorKeyFrameValues[0];
                    Words15C[0] = EnbX87.FldFstp(BitConverter.SingleToInt32Bits(c.X));
                    Words15C[1] = EnbX87.FldFstp(BitConverter.SingleToInt32Bits(c.Y));
                    Words15C[2] = EnbX87.FldFstp(BitConverter.SingleToInt32Bits(c.Z));
                    Words15C[3] = EnbX87.FldFstp(BitConverter.SingleToInt32Bits(alpha));
                }
                else
                {
                    if (Buffer1F8.IsNull) Buffer1F8 = EnbShareBuffer<Vector4>.MakeZeroed(MaxNum);
                    Buffer1DC.AsSpan(0, MaxNum).CopyTo(Buffer1F8);
                }
                break;
            case 3:
                if (Buffer1DC.IsNull)
                {
                    ReleaseBuffer1F8();
                    var c = ColorKeyFrameValues[0];
                    Words15C[0] = EnbX87.FldFstp(BitConverter.SingleToInt32Bits(c.X));
                    Words15C[3] = 0;
                    Words15C[1] = EnbX87.FldFstp(BitConverter.SingleToInt32Bits(c.Y));
                    Words15C[2] = EnbX87.FldFstp(BitConverter.SingleToInt32Bits(c.Z));
                }
                else
                {
                    if (Buffer1F8.IsNull) Buffer1F8 = EnbShareBuffer<Vector4>.MakeZeroed(MaxNum);
                    for (uint i = 0; i < (uint)MaxNum; i++)
                    {
                        var s = Buffer1DC[i];
                        Buffer1F8[i] = new Vector4(BitConverter.Int32BitsToSingle(EnbX87.FldFstp(BitConverter.SingleToInt32Bits(s.X))), s.Y, s.Z, 0f);
                    }
                }
                break;
        }
        if (Buffer1F8.IsNull) group.SetField48(Words15C.AsSpan());
        group.SetArrays(positions, TailPosition, Buffer1DC, Buffer1F8, table, Size, UCoord, count);
        UpdateBounds();
        group.Render(ref rinfo, Transform);
    }

    /// <summary>vt+0x24 Render 0095D8E0(rinfo): with triangle sorting (00BB9644) off the static-sort level 0093CE90 of
    /// the renderer's shader (point group 00954890, else line group 0097BAC0, else the segment line's +4, else
    /// DAT_00C01140); admission on (00BFAE50) and a level -> 00919000. Otherwise the particle step of 00961D10 (when the
    /// sync time moved), 00960F80 when +0x218 is below +0x21C - 1 (unsigned), then the draw by mode: 0 / 1 0095DC90, 2
    /// 0095DDE0, 3 / 4 0095E500.</summary>
    public override void Render(ref EnbRenderInfoClass rinfo)
    {
        int level = 0;
        if (!(EnbWW3D.MeshRenderer?.TriangleSorting ?? false))
        {
            uint shader = PointGroup is not null ? PointGroup.Shader
                : LineGroup is not null ? LineGroup.Shader
                : LineRenderer is not null ? LineRenderer.Shader
                : EnbLandClass.PresetShaderC01140;
            level = EnbSphereRenderObjClass.StaticSortLevel(shader);
        }
        if (EnbWW3D.StaticSortAdmissionEnabled && level != 0)
        {
            EnbWW3D.StaticSortList!
                .Add(this, (uint)level);
            return;
        }
        AdvanceParticles();
        if ((uint)LodLevel < LodCount - 1) UpdateVisualState();
        switch (RenderMode)
        {
            case 0:
            case 1:
                DrawPoints(ref rinfo);
                break;
            case 2:
                DrawSegmentLines(ref rinfo);
                break;
            case 3:
            case 4:
                DrawLineGroup(ref rinfo);
                break;
        }
    }

    /// <summary>vt+0x20 = 0095D8C0: __ftol of vt+0x114.</summary>
    public override int GetNumPolys() => (int)EnbX87.Ftol(GetCost());

    /// <summary>vt+0x2C On_Frame_Update 0095E990: Bits &amp;= ~0x2000; the emitter (+0x214) gets its vt+0x1C4 (0097E330);
    /// when complete (vt+0x1A8 = 0095C310) the scene registers this with type 2.</summary>
    public override void OnFrameUpdate()
    {
        Bits &= ~EnbRenderObjBits.BoundsValid;
        if (Emitter is not null) ((EnbParticleEmitterClass)Emitter).Emit();
        if (IsComplete()) Scene!.Register(this, 2);
    }

    /// <summary>vt+0x58 = 0095E9D0(scene): the base 00942190, then scene vt+0x3C Register(this, 0).</summary>
    public override void SetSceneField(IEnbSceneClass? scene)
    {
        SetSceneFieldBase(scene);
        scene!.Register(this, 0);
    }

    /// <summary>vt+0x5C = 0095E9F0(scene): scene vt+0x40 Unregister(this, 0), then the base 009421A0.</summary>
    public override void ClearSceneField(IEnbSceneClass? scene)
    {
        scene!.Unregister(this, 0);
        ClearSceneFieldBase();
    }

    /// <summary>vt+0xF8 = 0095EA10: 00961D10, then the box centre and the radius sqrt((x * x + y * y) + z * z) of the
    /// extent.</summary>
    public override void GetObjectSphere(ref EnbSphereClass sphere)
    {
        UpdateBounds();
        sphere.Center = BoxCenter;
        var e = BoxExtent;
        float sum = e.X * e.X + e.Y * e.Y + e.Z * e.Z;
        sphere.Radius = MathF.Sqrt(sum);
    }

    /// <summary>vt+0xFC = 0095EA80: 00961D10, then the box centre and extent.</summary>
    public override void GetObjectBox(ref EnbAABoxClass box)
    {
        UpdateBounds();
        box.Center = BoxCenter;
        box.Extent = BoxExtent;
    }

    /// <summary>vt+0x1BC = 00960DB0: 00961D10; the radius sqrt((x * x + y * y) + z * z) of the extent (unscaled); vt+0x4C;
    /// the sphere centre ((m1 * c.y + m2 * c.z) + m0 * c.x) + m3 per row; vt+0x4C; the box through TransformBoundingBox
    /// 008C2F30; Bits |= 0x2000.</summary>
    public override void UpdateCachedBoundingVolumes()
    {
        UpdateBounds();
        var e = BoxExtent;
        float sum = e.X * e.X + e.Y * e.Y + e.Z * e.Z;
        Sphere.Radius = MathF.Sqrt(sum);
        ValidateTransform();
        var c = BoxCenter;
        var m = Transform;
        float y = m.M22 * c.Y + m.M23 * c.Z + m.M21 * c.X + m.M24;
        float z = m.M32 * c.Y + m.M33 * c.Z + m.M31 * c.X + m.M34;
        float x = m.M12 * c.Y + m.M13 * c.Z + m.M11 * c.X + m.M14;
        Sphere.Center = new Vector3(x, y, z);
        Box.Center = c;
        Box.Extent = e;
        ValidateTransform();
        Box = EnbAABoxClass.TransformBoundingBox(Transform, Box);
        Bits |= EnbRenderObjBits.BoundsValid;
    }

    /// <summary>vt+0x104 = 0095EAD0 (asm): when visible (vt+0x174): the camera position, its viewport and projection
    /// bounds give sx / sy; d = sqrt((dz * dz + dy * dy) + dx * dx) to the bounding sphere centre (vt+0xF0); a = r / d and
    /// b = +0xC0 / d (0 when d is 0); m = min(a * a, (+0xC4 * b) * b); +0x2B0 = (((m * sy) * sx) * pi) * 0.1 + +0x2B0 *
    /// 0.9; vt+0x130(+0x2B0, +0x264, +0x220); a level above vt+0x124 is set (vt+0x120); then 0096F0C0.</summary>
    public override void PrepareLod(EnbCameraClass camera)
    {
        if (!IsNotHiddenAtAll()) return;
        var p = new Vector3(camera.Transform.M14, camera.Transform.M24, camera.Transform.M34);
        var vpMin = camera.ViewportMin;
        var vpMax = camera.ViewportMax;
        camera.GetProjectionBounds(out var min, out var max);
        float sx = (vpMax.X - vpMin.X) / (max.X - min.X);
        float sy = (vpMax.Y - vpMin.Y) / (max.Y - min.Y);
        ref readonly var s = ref GetBoundingSphere();
        float dz = s.Center.Z - p.Z, dy = s.Center.Y - p.Y, dx = s.Center.X - p.X;
        float sum = dz * dz + dy * dy + dx * dx;
        float d = MathF.Sqrt(sum);
        float a = 0f, b = 0f;
        if (d != 0f)
        {
            float inv = 1f / d;
            a = inv * s.Radius;
            b = inv * MaxSize;
        }
        float aa = a * a;
        float c = EnbX87.MulU32((uint)MaxNum, b) * b;
        float m = aa < c ? aa : c;
        float area = m * sy * sx * Pi * NewAreaWeight + ProjectedArea * OldAreaWeight;
        ProjectedArea = area;
        if (Emitter is not null)
        {
            _state->IsOutside = false;
            for (var on = Emitter; on is not null && !_state->IsOutside; on = on.Container) _state->IsOutside = on.IsOutsideBudget;
        }

        if (_state->IsOutside)     // not in retail
        {
            ShowBest();
            return;
        }

        int r = CalculateCostValueArrays(area, Value, Cost);
        if (GetLodLevel() < r) SetLodLevel(r);
        EnbPredictiveLodOptimizer.Add(this);
    }

    /// <summary>vt+0x110 = 0095EC90: +0x218 + 1 while below +0x21C.</summary>
    public override void DecrementLod()
    {
        if ((uint)LodLevel < LodCount) LodLevel++;
    }

    // The float at the given offset of the LOD block: +0x21C (the count's bits), the costs +0x220..+0x260, the values
    // +0x264..+0x2A8, the bias +0x2AC and the area +0x2B0 (+0x218 reaches -1 and +0x21C, so the slots read past both
    // arrays).
    private float LodSlot(int offset) => offset switch
    {
        0x21C => BitConverter.UInt32BitsToSingle(LodCount),
        < 0x264 => Cost[(offset - 0x220) >> 2],
        < 0x2AC => Value[(offset - 0x264) >> 2],
        0x2AC => LodBias,
        _ => ProjectedArea,
    };

    /// <summary>vt+0x114 = 0095ECB0: the float at +0x21C + (+0x21C - +0x218) * 4.</summary>
    public override float GetCost() => LodSlot(0x21C + ((int)LodCount - LodLevel) * 4);

    /// <summary>vt+0x118 = 0095ECD0: the float at +0x260 + (+0x21C - +0x218) * 4.</summary>
    public override float GetValue() => LodSlot(0x260 + ((int)LodCount - LodLevel) * 4);

    /// <summary>vt+0x11C = 0095ECF0: the float at +0x264 + (+0x21C - +0x218) * 4.</summary>
    public override float GetPostIncrementValue() => LodSlot(0x264 + ((int)LodCount - LodLevel) * 4);

    /// <summary>vt+0x120 = 0095ED10(level): +0x218 = +0x21C - 1 below 0, else +0x21C - min(level, +0x21C) - 1.</summary>
    public override void SetLodLevel(int level)
    {
        int n = (int)LodCount;
        if (level < 0)
        {
            LodLevel = n - 1;
            return;
        }
        if (n < level) level = n;
        LodLevel = n - level - 1;
    }

    /// <summary>vt+0x124 = 0095ED40: +0x21C - +0x218 - 1.</summary>
    public override int GetLodLevel() => (int)LodCount - LodLevel - 1;

    /// <summary>vt+0x128 = 0095ED50: +0x21C.</summary>
    public override int GetLodCount() => (int)LodCount;

    /// <summary>Scale 0095E8B0(scale): no size keys: values[0] *= scale; else each size value and delta; each size
    /// random entry (0..+0x17C) when +0x180 is set; the segment line's 009C2B50; then +0xC0, +0x1B4 and the acceleration
    /// +0xA4..+0xAC.</summary>
    public override void Scale(float scale)
    {
        if (NumSizeKeyFrames == 0) SizeKeyFrameValues[0] = scale * SizeKeyFrameValues[0];
        else
            for (uint i = 0; i < NumSizeKeyFrames; i++)
            {
                SizeKeyFrameValues[i] = scale * SizeKeyFrameValues[i];
                SizeKeyFrameDeltas[i] = scale * SizeKeyFrameDeltas[i];
            }
        if (!RandomSizeEntries.IsNull)
            for (uint i = 0; i <= NumRandomSizeEntriesMinus1; i++) RandomSizeEntries[i] = scale * RandomSizeEntries[i];
        LineRenderer?.Scale(scale);
        MaxSize = scale * MaxSize;
        SizeRandom = scale * SizeRandom;
        Accel = new Vector3(scale * Accel.X, scale * Accel.Y, scale * Accel.Z);
    }
}
