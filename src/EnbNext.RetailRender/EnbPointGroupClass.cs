using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>PointGroupClass (W3D; 0x5C bytes, vtable 00B11D18 with the one slot 00954520, its scalar deleting
/// destructor). The constructor 009544C0, the setters the star items call and the destructor 00954540, and Set_Arrays
/// 00954600; Render 00954960 and its statics in EnbPointGroupRender.cs.</summary>
public sealed unsafe partial class EnbPointGroupClass
{
    /// <summary>DAT_00C010F8, which its static initializer 0093B2D0 sets to 0x94033.</summary>
    public const uint PresetShaderC010F8 = 0x94033;

    /// <summary>The fields without a reference, at their places in retail's object: one block of the retail heap from the constructor to the destructor. The names below lead there; after the
    /// destructor there is none, and a look at one is a fault.</summary>
    private struct State
    {
        /// <summary>+4, +8, +0xC, +0x10, +0x14, +0x18: the counted arrays of Set_Arrays (+4 the points), 0 after the
        /// constructor; the destructor releases each in that order.</summary>
        public EnbShareBuffer<Vector3> Points;
        public EnbShareBuffer<Vector4> Colours;
        public EnbShareBuffer<int> Table;
        public EnbShareBuffer<float> Sizes;
        public EnbShareBuffer<byte> Orientations, Frames;
        /// <summary>+0x1C: the point count (Set_Arrays), 0 after the constructor.</summary>
        public int Count;
        /// <summary>+0x20: the frame grid's log2 width (009548B0, at most 4).</summary>
        public byte FrameLog2Width;
        /// <summary>+0x28: the shader, DAT_00C010F8 after the constructor.</summary>
        public uint Shader;
        /// <summary>+0x2C: the point mode (009547D0).</summary>
        public int PointMode;
        /// <summary>+0x30 (bit 0: Render transforms the points), +0x34 (the size without a size array, a float): 0.</summary>
        public int Field30, Field34;
        /// <summary>+0x38..+0x40: the colour, (1, 1, 1) after the constructor.</summary>
        public Vector3 Color;
        /// <summary>+0x44: 1.0 after the constructor; Render reads +0x38..+0x44 as the colour's r, g, b, a.</summary>
        public float PointSize;
        /// <summary>+0x48 the orientation and +0x49 the frame without their arrays: 0.</summary>
        public byte Byte48, Byte49;
        /// <summary>+0x4C..+0x58: 0.</summary>
        public int Field4C, Field50, Field54, Field58;
    }

    private State* _state = MakeState();

    private static State* MakeState()
    {
        var state = EnbRetailHeap.AllocateMemory<State>();
        *state = default;
        state->Shader = PresetShaderC010F8;
        state->Color = Vector3.One;
        state->PointSize = 1f;
        return state;
    }

    private void FreeState()
    {
        EnbRetailHeap.FreeMemory(_state);
        _state = null;
    }

    public ref EnbShareBuffer<Vector3> Points => ref _state->Points;
    public ref EnbShareBuffer<Vector4> Colours => ref _state->Colours;
    public ref EnbShareBuffer<int> Table => ref _state->Table;
    public ref EnbShareBuffer<float> Sizes => ref _state->Sizes;
    public ref EnbShareBuffer<byte> Orientations => ref _state->Orientations;
    public ref EnbShareBuffer<byte> Frames => ref _state->Frames;
    public ref int Count => ref _state->Count;
    public ref byte FrameLog2Width => ref _state->FrameLog2Width;
    public ref uint Shader => ref _state->Shader;
    public ref int PointMode => ref _state->PointMode;
    public ref int Field30 => ref _state->Field30;
    public ref int Field34 => ref _state->Field34;
    public ref Vector3 Color => ref _state->Color;
    public ref float PointSize => ref _state->PointSize;
    public ref byte Byte48 => ref _state->Byte48;
    public ref byte Byte49 => ref _state->Byte49;
    public ref int Field4C => ref _state->Field4C;
    public ref int Field50 => ref _state->Field50;
    public ref int Field54 => ref _state->Field54;
    public ref int Field58 => ref _state->Field58;

    /// <summary>+0x24: the texture (counted).</summary>
    public EnbTextureClass? Texture;

    /// <summary>Set when the scalar deleting destructor ran with bit 0 (FreeMemory).</summary>
    public bool Freed { get; private set; }

    /// <summary>00954600 Set_Arrays(a4, a8, aC, a10, a14, a18, count, f4C, f50, f54, f58): per slot +4..+0x18 in
    /// order the new array gains a reference (when not null), the old one is released, then the slot; with +0xC null
    /// and count below 0 the count is the +4 array's +0xC; +0x1C = count; +0x4C..+0x58 = the last four.</summary>
    public void SetArrays(EnbShareBuffer<Vector3> a4, EnbShareBuffer<Vector4> a8, EnbShareBuffer<int> aC, EnbShareBuffer<float> a10, EnbShareBuffer<byte> a14, EnbShareBuffer<byte> a18,
        int count, int f4C, int f50, int f54, int f58)
    {
        EnbShareBuffer.Assign(ref Points, a4);
        EnbShareBuffer.Assign(ref Colours, a8);
        EnbShareBuffer.Assign(ref Table, aC);
        EnbShareBuffer.Assign(ref Sizes, a10);
        EnbShareBuffer.Assign(ref Orientations, a14);
        EnbShareBuffer.Assign(ref Frames, a18);
        if (Table.IsNull && count < 0) count = Points.IsNull ? throw new InvalidOperationException("no points") : Points.Length;     // retail reads it with no test
        Count = count;
        Field4C = f4C;
        Field50 = f50;
        Field54 = f54;
        Field58 = f58;
    }

    /// <summary>009547F0(bit, on): bit (mod 32) of +0x30 set or cleared.</summary>
    public void SetFlag(byte bit, bool on) =>
        Field30 = on ? Field30 | (1 << (bit & 31)) : Field30 & ~(1 << (bit & 31));

    /// <summary>00954880: +0x28 = shader.</summary>
    public void SetShader(uint shader) => Shader = shader;

    /// <summary>00954710(size): +0x34, the size of all of them without a size array.</summary>
    public void SetDefaultSize(float size) => Field34 = BitConverter.SingleToInt32Bits(size);

    /// <summary>009548D0: the triangles: one for each point, two in mode 1, none in a mode there is not.</summary>
    public int GetNumPolys() => PointMode switch { 0 or 2 => Count, 1 => Count << 1, _ => 0 };

    /// <summary>00954770: +0x44 = size.</summary>
    public void SetPointSize(float size) => PointSize = size;

    /// <summary>00954730(r, g, b): +0x38 / +0x3C / +0x40.</summary>
    public void SetPointColor(float r, float g, float b) => Color = new Vector3(r, g, b);

    /// <summary>00954860: +0x24, which gains a reference when not null.</summary>
    public EnbTextureClass? GetTexture()
    {
        Texture?.AddRef();
        return Texture;
    }

    /// <summary>00954830(texture): the new one gains a reference (when not null), the old one is released, then +0x24.</summary>
    public void SetTexture(EnbTextureClass? texture)
    {
        texture?.AddRef();
        Texture?.ReleaseRef();
        Texture = texture;
    }

    /// <summary>009548B0(byte): below 4 stored as given, otherwise 4.</summary>
    public void SetFrameLog2Width(byte value) => FrameLog2Width = value < 4 ? value : (byte)4;

    /// <summary>009547D0: +0x2C = mode.</summary>
    public void SetPointMode(int mode) => PointMode = mode;

    /// <summary>00954520(flags): the destructor 00954540 (+4, +8, +0xC, +0x10, +0x14, +0x18 and the texture +0x24 each
    /// released when not null and cleared), then FreeMemory when bit 0 is set.</summary>
    public void ScalarDeletingDestructor(byte flags)
    {
        EnbShareBuffer.Release(ref Points);
        EnbShareBuffer.Release(ref Colours);
        EnbShareBuffer.Release(ref Table);
        EnbShareBuffer.Release(ref Sizes);
        EnbShareBuffer.Release(ref Orientations);
        EnbShareBuffer.Release(ref Frames);
        if (Texture is { } t)
        {
            t.ReleaseRef();
            Texture = null;
        }
        FreeState();
        if ((flags & 1) != 0) Freed = true;
    }
}
