using System.Buffers.Binary;
using EnbNext.Assets;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>A RECT as D3DX8 reads it (left, top, right, bottom).</summary>
public struct EnbD3DXRect
{
    public int Left, Top, Right, Bottom;
    public EnbD3DXRect(int left, int top, int right, int bottom) { Left = left; Top = top; Right = right; Bottom = bottom; }
}

/// <summary>The 0x4C-byte pixel block 008E3B36 fills for each side of a blit and hands to the codec factory 008F5164:
/// +0 the bits, +4 the D3DFORMAT, +8 the row pitch, +0xC the slice pitch, +0x10..+0x24 the whole surface's box (008E3B36: 0, 0, the
/// desc width, the desc height, 0, 1 on the destination; never written on the source), +0x28..+0x3C the box (left,
/// top, right, bottom, front, back), +0x40 the dither flag (set by 008EC251 on the destination), +0x44 the colour key, +0x48 the
/// palette (256 PALETTEENTRY bytes). The bits are a memory block and the byte offset of the block's pointer in it. It lies on
/// the caller's stack.</summary>
public struct EnbD3DXPixelBlock
{
    public Memory<byte> Bits;
    public int BitsOffset;
    public uint Format;
    public int Pitch;
    public int SlicePitch;
    /// <summary>+0x10..+0x24: the whole surface's box; 008F4300 reads +0x18 (SurfaceRight) and +0x1C (SurfaceBottom).</summary>
    public int SurfaceLeft, SurfaceTop, SurfaceRight, SurfaceBottom, SurfaceFront, SurfaceBack;
    public int Left, Top, Right, Bottom, Front, Back;
    public uint Dither;
    public uint ColorKey;
    public byte[]? Palette;
}

/// <summary>The two 32-float tables a codec's +0x2C points at: 00BB8308 (all 0.5, no dither) and 00BB8388 (the
/// ordered-dither offsets), read at run time from the installed client.exe (sha256 checked).</summary>
public sealed class EnbD3DXDitherTables
{
    public const uint TableVa = 0x00BB8308, DitherVa = 0x00BB8388;
    private const int ReadLength = 0x100;
    private const string ReadSha256 = "bc2a0662dcc0fe1ed22293c8219dd0301fea4d41999b8b35cb69b714863ce7c2";

    /// <summary>00BB8308.</summary>
    public float[] Plain { get; }
    /// <summary>00BB8388.</summary>
    public float[] Dither { get; }

    /// <summary>The two as the pointers a codec's +0x2C holds; the arrays never move.</summary>
    internal unsafe float* PlainPointer => (float*)System.Runtime.CompilerServices.Unsafe.AsPointer(ref Plain[0]);
    internal unsafe float* DitherPointer => (float*)System.Runtime.CompilerServices.Unsafe.AsPointer(ref Dither[0]);

    private EnbD3DXDitherTables(float[] plain, float[] dither) { Plain = plain; Dither = dither; }

    private static EnbD3DXDitherTables? s_installed;

    /// <summary>The tables read from the installed client.exe (EnbInstalledAssetLocator).</summary>
    public static EnbD3DXDitherTables Installed => LazyInitializer.EnsureInitialized(ref s_installed, static () => Load(
        EnbInstalledAssetLocator.TryLocate()?.ClientExecutablePath
        ?? throw new InvalidOperationException("008F1E74: no installed client.exe to read the D3DX dither tables 00BB8308 from")));

    /// <summary>The 0x100 bytes at 00BB8308 of the client executable, checked against their sha256 from the trace.</summary>
    public static EnbD3DXDitherTables Load(string clientExecutablePath)
    {
        var bytes = EnbClientImage.Read(clientExecutablePath, TableVa, ReadLength, ReadSha256, "the D3DX dither tables");
        var plain = GC.AllocateArray<float>(32, pinned: true);
        var dither = GC.AllocateArray<float>(32, pinned: true);
        for (int i = 0; i < 32; i++)
        {
            plain[i] = BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(i * 4));
            dither[i] = BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(0x80 + i * 4));
        }
        return new EnbD3DXDitherTables(plain, dither);
    }
}

/// <summary>The DXTn compressor's tables at 00BB8428, read at run time from the installed client.exe (sha256 checked):
/// 00BB8428 the three channel weights (b, g, r) of 008FB835 / 008FB867, 00BB8434 the index of each of the four steps
/// along the colour line (four-colour blocks), 00BB8444 of the three steps (three-colour blocks).</summary>
public sealed class EnbD3DXDxtTables
{
    public const uint TableVa = 0x00BB8428;
    private const int ReadLength = 0x28;
    private const string ReadSha256 = "7262ea901a6d167f523d167564749ce1fb126eafc761ccb7e06a69ebef730d0c";

    /// <summary>00BB8428: b, g, r.</summary>
    public float[] Weights { get; }
    /// <summary>00BB8434.</summary>
    public uint[] Steps4 { get; }
    /// <summary>00BB8444.</summary>
    public uint[] Steps3 { get; }

    private EnbD3DXDxtTables(float[] weights, uint[] steps4, uint[] steps3) { Weights = weights; Steps4 = steps4; Steps3 = steps3; }

    private static EnbD3DXDxtTables? s_installed;

    /// <summary>The tables read from the installed client.exe (EnbInstalledAssetLocator).</summary>
    public static EnbD3DXDxtTables Installed => LazyInitializer.EnsureInitialized(ref s_installed, static () => Load(
        EnbInstalledAssetLocator.TryLocate()?.ClientExecutablePath
        ?? throw new InvalidOperationException("008FBBD6: no installed client.exe to read the DXTn compressor tables 00BB8428 from")));

    /// <summary>The 0x28 bytes at 00BB8428 of the client executable.</summary>
    public static EnbD3DXDxtTables Load(string clientExecutablePath)
    {
        var bytes = EnbClientImage.Read(clientExecutablePath, TableVa, ReadLength, ReadSha256, "the DXTn compressor tables");
        var weights = new float[3];
        var steps4 = new uint[4];
        var steps3 = new uint[3];
        for (int i = 0; i < 3; i++) weights[i] = BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(i * 4));
        for (int i = 0; i < 4; i++) steps4[i] = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(0xC + i * 4));
        for (int i = 0; i < 3; i++) steps3[i] = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(0x1C + i * 4));
        return new EnbD3DXDxtTables(weights, steps4, steps3);
    }
}

/// <summary>The vtable of a codec (three slots).</summary>
public unsafe struct EnbD3DXCodecVt
{
    /// <summary>+0: the scalar deleting destructor, called with flags 1 by 008EC251.</summary>
    public delegate*<EnbD3DXCodec*, uint, EnbD3DXCodec*> ScalarDeletingDestructor;
    /// <summary>+4: row y of slice z into Width float4 pixels at buffer[at].</summary>
    public delegate*<EnbD3DXCodec*, uint, uint, Span<float>, int, void> ReadRow;
    /// <summary>+8: Width float4 pixels from buffer[at] into row y of slice z.</summary>
    public delegate*<EnbD3DXCodec*, uint, uint, Span<float>, int, void> WriteRow;
}

/// <summary>The locked bits a codec points at (+0x18), with their length, so a read or write past them throws. The surface is
/// locked, and its array held in place by the caller, as long as the codec lives.</summary>
public unsafe struct EnbD3DXBits(byte* bits, int length)
{
    private readonly byte* _bits = bits;
    private readonly int _length = length;
    public readonly Span<byte> Span => new(_bits, _length);
}

/// <summary>The D3DX8 pixel codec base on the retail heap (0x1064 bytes, made and freed for every blit; vtable 00B0D29C: 008F205D
/// destructor, 008F1A6C / 008F1A6F empty row read / write), built by 008F1E74(block, bits per pixel, kind). A row is read into /
/// written from float4 (r, g, b, a) pixels.</summary>
public unsafe struct EnbD3DXCodec
{
    /// <summary>+0x00.</summary>
    public EnbD3DXCodecVt* Vt;

    /// <summary>DAT_00B0D2A8: 1/255.</summary>
    internal static readonly float Inv255 = BitConverter.Int32BitsToSingle(0x3B808081);

    /// <summary>+0x04 the D3DFORMAT.</summary>
    public uint Format;
    /// <summary>+0x08 the kind (1 direct, 2 palette, 3 ...; 2 is stored as 1 with +0x14 set).</summary>
    public int Kind;
    /// <summary>+0x0C: bits per pixel is not 0 (the bits are addressed by pixel).</summary>
    public uint HasBits;
    /// <summary>+0x10: the colour key is not 0.</summary>
    public uint HasColorKey;
    /// <summary>+0x14: a palette was built.</summary>
    public uint HasPalette;
    /// <summary>+0x18 the bits.</summary>
    public EnbD3DXBits Bits;
    public int BitsOffset;
    /// <summary>+0x1C..+0x28 the colour key as a float4 (008F1A72).</summary>
    public fixed float ColorKey[4];
    /// <summary>+0x2C the dither table: 00BB8388 when the block's dither flag is set, else 00BB8308.</summary>
    public float* DitherTable;
    /// <summary>+0x30 the palette as 256 float4.</summary>
    public fixed float Palette[0x400];
    /// <summary>+0x1030..+0x1044 the box (left, top, right, bottom, front, back).</summary>
    public int Left, Top, Right, Bottom, Front, Back;
    /// <summary>+0x1048 the row pitch, +0x104C the slice pitch.</summary>
    public int Pitch, SlicePitch;
    /// <summary>+0x1050 width, +0x1054 height, +0x1058 depth, +0x105C bytes per row.</summary>
    public uint Width, Height, Depth, RowBytes;
    /// <summary>+0x1060 bytes per pixel.</summary>
    public uint BytesPerPixel;

    internal static EnbD3DXCodecVt* MakeTable(Type owner, delegate*<EnbD3DXCodec*, uint, EnbD3DXCodec*> delete,
        delegate*<EnbD3DXCodec*, uint, uint, Span<float>, int, void> read, delegate*<EnbD3DXCodec*, uint, uint, Span<float>, int, void> write)
    {
        var table = EnbRetailHeap.StaticTable<EnbD3DXCodecVt>(owner);
        table->ScalarDeletingDestructor = delete;
        table->ReadRow = read;
        table->WriteRow = write;
        return table;
    }

    /// <summary>A case of 008F5164: AllocateMemory(0x1064), 008F1E74(block, bits per pixel, kind), then the format's vtable.</summary>
    internal static EnbD3DXCodec* Make(in EnbD3DXPixelBlock block, EnbD3DXBits bits, uint bitsPerPixel, int kind, EnbD3DXCodecVt* table)
    {
        var codec = EnbRetailHeap.AllocateMemory<EnbD3DXCodec>();
        try { codec->Construct(block, bits, bitsPerPixel, kind); }
        catch { EnbRetailHeap.FreeMemory(codec); throw; }
        codec->Vt = table;
        return codec;
    }

    /// <summary>008F1E74(this, block, bits per pixel, kind). The palette is written only with kind 2 and holds else what the memory
    /// held.</summary>
    internal void Construct(in EnbD3DXPixelBlock block, EnbD3DXBits bits, uint bitsPerPixel, int kind)
    {
        Bits = bits;
        BitsOffset = block.BitsOffset;
        Format = block.Format;
        Pitch = block.Pitch;
        SlicePitch = block.SlicePitch;
        Left = block.Left; Top = block.Top; Right = block.Right; Bottom = block.Bottom; Front = block.Front; Back = block.Back;
        ColorKeyToFloat(block.ColorKey);
        HasColorKey = block.ColorKey != 0 ? 1u : 0u;
        var tables = EnbD3DXDitherTables.Installed;
        DitherTable = block.Dither == 0 ? tables.PlainPointer : tables.DitherPointer;
        BytesPerPixel = bitsPerPixel >> 3;
        HasBits = bitsPerPixel != 0 ? 1u : 0u;
        Kind = kind;
        if (kind == 2)
        {
            Kind = 1;
            HasPalette = 1;
            float scale = Inv255;
            if (block.Palette == null)
            {
                for (int i = 0; i < 0x400; i++) Palette[i] = 1.0f;
            }
            else
            {
                for (int i = 0; i < 0x400; i++) Palette[i] = block.Palette[i] * scale;
            }
        }
        else HasPalette = 0;
        int w = Right - Left;
        Height = unchecked((uint)(Bottom - Top));
        Depth = unchecked((uint)(Back - Front));
        Width = unchecked((uint)w);
        RowBytes = unchecked(BytesPerPixel * Width);
        if (HasBits != 0)
        {
            BitsOffset = unchecked(BitsOffset + SlicePitch * Front + Pitch * Top + (int)BytesPerPixel * Left);
            Left = 0;
            Top = 0;
            Front = 0;
            Right = (int)Width;
            Bottom = (int)Height;
            Back = (int)Depth;
        }
    }

    /// <summary>008F1A72: the A8R8G8B8 colour key as float4 (r, g, b, a), each byte times 1/255.</summary>
    private void ColorKeyToFloat(uint key)
    {
        float scale = Inv255;
        ColorKey[0] = (float)((key >> 16) & 0xFF) * scale;
        ColorKey[1] = (float)((key >> 8) & 0xFF) * scale;
        ColorKey[2] = (float)(key & 0xFF) * scale;
        ColorKey[3] = (float)(key >> 24) * scale;
    }

    /// <summary>vt+0 of the codecs without a row cache (raw 008F4A07): 008F1A65 (the vtable 00B0D29C back) and FreeMemory when
    /// flags &amp; 1; returns this.</summary>
    internal static EnbD3DXCodec* Delete(EnbD3DXCodec* self, uint flags)
    {
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    // A codec lies on the retail heap, so its address stays.
    private EnbD3DXCodec* This => (EnbD3DXCodec*)System.Runtime.CompilerServices.Unsafe.AsPointer(ref this);

    /// <summary>vt+0.</summary>
    public void ScalarDeletingDestructor(uint flags) => Vt->ScalarDeletingDestructor(This, flags);

    /// <summary>vt+4: row y of slice z into Width float4 pixels at buffer[at] (base 008F1A6C: nothing).</summary>
    public void ReadRow(uint y, uint z, Span<float> buffer, int at) => Vt->ReadRow(This, y, z, buffer, at);

    /// <summary>vt+8: Width float4 pixels from buffer[at] into row y of slice z (base 008F1A6F: nothing).</summary>
    public void WriteRow(uint y, uint z, Span<float> buffer, int at) => Vt->WriteRow(This, y, z, buffer, at);

    /// <summary>008F2079: every pixel of the row equal to the colour key in all four channels becomes 0.</summary>
    internal void ApplyColorKey(Span<float> buffer, int at)
    {
        int end = at + (int)Width * 4;
        for (int p = at; p < end; p += 4)
        {
            if (buffer[p] == ColorKey[0] && buffer[p + 1] == ColorKey[1] && buffer[p + 2] == ColorKey[2] && buffer[p + 3] == ColorKey[3])
            {
                buffer[p + 3] = 0f;
                buffer[p + 2] = 0f;
                buffer[p + 1] = 0f;
                buffer[p] = 0f;
            }
        }
    }

    /// <summary>A reader's / writer's first byte of row y of slice z: +0x1048 * y + +0x104C * z + +0x18.</summary>
    internal int RowStart(uint y, uint z) => unchecked(Pitch * (int)y + SlicePitch * (int)z + BitsOffset);

    /// <summary>A writer's dither row in the +0x2C table: (z &amp; 3) + (y &amp; 3) * 8 (the column is x &amp; 3).</summary>
    internal static int DitherRow(uint y, uint z) => (int)((z & 3) + (y & 3) * 8);

    /// <summary>FISTP under 008F1E32's control word (chop): out of the int range gives the integer indefinite.</summary>
    internal static int Chop(float value)
        => float.IsNaN(value) || value >= 2147483648f || value < -2147483648f ? int.MinValue : (int)value;
}

/// <summary>The L8 (D3DFMT 0x32) codec, vtable 00B0D3E8: 008F4E1A destructor, 008F3B04 read, 008F2BEE write; built by
/// 008F1E74(block, 8, 1).</summary>
public static unsafe class EnbD3DXL8Codec
{
    // vt+0 008F4E1A: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    private static readonly float LumR = BitConverter.Int32BitsToSingle(0x3E59999A);   // DAT_00B0CA04 0.2125
    private static readonly float LumB = BitConverter.Int32BitsToSingle(0x3D93A92A);   // DAT_00B0CA00 0.0721
    private static readonly float LumG = BitConverter.Int32BitsToSingle(0x3F372474);   // DAT_00B0C9FC 0.7154
    private const float Scale255 = 255.0f;                                             // DAT_00B0D2C4

    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 8, 1).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXL8Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F3B04: each byte times 1/255 into r, g and b, a = 1; then 008F2079 when there is a colour key.</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = unchecked(self->Pitch * (int)y + self->SlicePitch * (int)z + self->BitsOffset);
        int end = p + (int)self->Width;
        int o = at;
        for (; p < end; p++)
        {
            float v = (float)bits[p] * EnbD3DXCodec.Inv255;
            buffer[o + 2] = v;
            buffer[o + 1] = v;
            buffer[o] = v;
            buffer[o + 3] = 1.0f;
            o += 4;
        }
        if (self->HasColorKey != 0) self->ApplyColorKey(buffer, at);
    }

    /// <summary>008F2BEE: under the chop control word (008F1E32 / 008F1E64), each pixel's byte is
    /// fistp(((r * 0.2125 + b * 0.0721) + g * 0.7154) * 255 + table[(z &amp; 3) + (y &amp; 3) * 8 + (x &amp; 3)]).</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = unchecked(self->Pitch * (int)y + self->SlicePitch * (int)z + self->BitsOffset);
        int row = (int)((z & 3) + (y & 3) * 8);
        int o = at;
        for (uint x = 0; x < self->Width; x++)
        {
            float t = buffer[o] * LumR;
            t = t + buffer[o + 2] * LumB;
            t = t + buffer[o + 1] * LumG;
            t = t * Scale255;
            t = self->DitherTable[row + (int)(x & 3)] + t;
            bits[d] = unchecked((byte)EnbD3DXCodec.Chop(t));
            d++;
            o += 4;
        }
    }
}

/// <summary>The A8R8G8B8 (D3DFMT 0x15) codec, vtable 00B0D358: 008F4ACA destructor, 008F33D4 read, 008F21AA write;
/// built by 008F1E74(block, 0x20, 1).</summary>
public static unsafe class EnbD3DXA8R8G8B8Codec
{
    // vt+0 008F4ACA: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    private const float Scale255 = 255.0f;                                             // DAT_00B0D2C4

    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 0x20, 1).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXA8R8G8B8Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F33D4: per dword r = byte 2, g = byte 1, b = byte 0, a = byte 3, each times 1/255; then 008F2079
    /// when there is a colour key.</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = unchecked(self->Pitch * (int)y + self->SlicePitch * (int)z + self->BitsOffset);
        int end = p + (int)self->Width * 4;
        float scale = EnbD3DXCodec.Inv255;
        int o = at;
        for (; p < end; p += 4)
        {
            buffer[o] = (float)bits[p + 2] * scale;
            buffer[o + 1] = (float)bits[p + 1] * scale;
            buffer[o + 2] = (float)bits[p] * scale;
            buffer[o + 3] = (float)bits[p + 3] * scale;
            o += 4;
        }
        if (self->HasColorKey != 0) self->ApplyColorKey(buffer, at);
    }

    /// <summary>008F21AA: under the chop word (008F1E32 / 008F1E64), with d = table[(z &amp; 3) + (y &amp; 3) * 8 + (x
    /// &amp; 3)] each channel c = fistp(v * 255 + d) stored through a float, and the dword ((((a &lt;&lt; 8) | r) &lt;&lt;
    /// 8) | g) &lt;&lt; 8 | b without masking.</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = unchecked(self->Pitch * (int)y + self->SlicePitch * (int)z + self->BitsOffset);
        int row = (int)((z & 3) + (y & 3) * 8);
        int o = at;
        for (uint x = 0; x < self->Width; x++)
        {
            float dither = self->DitherTable[row + (int)(x & 3)];
            float t = buffer[o] * Scale255 + dither;
            int r = EnbD3DXCodec.Chop(t);
            t = buffer[o + 1] * Scale255 + dither;
            int g = EnbD3DXCodec.Chop(t);
            t = buffer[o + 2] * Scale255 + dither;
            int b = EnbD3DXCodec.Chop(t);
            t = buffer[o + 3] * Scale255 + dither;
            int a = EnbD3DXCodec.Chop(t);
            int v = unchecked((((a << 8) | r) << 8 | g) << 8 | b);
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bits[d..], v);
            d += 4;
            o += 4;
        }
    }
}

/// <summary>The R8G8B8 (D3DFMT 0x14) codec, vtable 00B0D34C: 008F4A07 destructor, 008F3348 read, 008F20E9 write;
/// built by 008F1E74(block, 0x18, 1) (008F5164's case 0x14).</summary>
public static unsafe class EnbD3DXR8G8B8Codec
{
    // vt+0 008F4A07: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    private const float Scale255 = 255.0f;                                             // DAT_00B0D2C4

    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 0x18, 1).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXR8G8B8Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F3348: from the row's first byte to it + RowBytes (+0x105C), per three bytes r = byte 2, g = byte 1,
    /// b = byte 0, each times 1/255 (DAT_00B0D2A8), a = 1 (FLD1); then 008F2079 when there is a colour key.</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = unchecked(self->Pitch * (int)y + self->SlicePitch * (int)z + self->BitsOffset);
        int end = unchecked(p + (int)self->RowBytes);
        float scale = EnbD3DXCodec.Inv255;
        int o = at;
        if ((uint)p < (uint)end)
        {
            do
            {
                buffer[o] = (float)bits[p + 2] * scale;
                buffer[o + 1] = (float)bits[p + 1] * scale;
                buffer[o + 2] = (float)bits[p] * scale;
                buffer[o + 3] = 1.0f;
                o += 4;
                p += 3;
            }
            while ((uint)p < (uint)end);
        }
        if (self->HasColorKey != 0) self->ApplyColorKey(buffer, at);
    }

    /// <summary>008F20E9: under the chop word (008F1E32 / 008F1E64), with d = table[(z &amp; 3) + (y &amp; 3) * 8 + (x
    /// &amp; 3)] (the same index as the A8R8G8B8 writer) each channel c = fistp(v * 255 + d) stored through a float, the
    /// low bytes b, g, r at +0, +1, +2; three bytes a pixel.</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = unchecked(self->Pitch * (int)y + self->SlicePitch * (int)z + self->BitsOffset);
        int row = (int)((z & 3) + (y & 3) * 8);
        int o = at;
        for (uint x = 0; x < self->Width; x++)
        {
            float dither = self->DitherTable[row + (int)(x & 3)];
            float t = buffer[o + 2] * Scale255 + dither;
            bits[d] = unchecked((byte)EnbD3DXCodec.Chop(t));
            t = buffer[o + 1] * Scale255 + dither;
            bits[d + 1] = unchecked((byte)EnbD3DXCodec.Chop(t));
            t = buffer[o] * Scale255 + dither;
            bits[d + 2] = unchecked((byte)EnbD3DXCodec.Chop(t));
            d += 3;
            o += 4;
        }
    }
}

/// <summary>The R5G6B5 (D3DFMT 0x17) codec, vtable 00B0D370: 008F4BB8 destructor, 008F350E read, 008F237A write;
/// built by 008F1E74(block, 0x10, 1) (008F5164's case 0x17).</summary>
public static unsafe class EnbD3DXR5G6B5Codec
{
    // vt+0 008F4BB8: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    private static readonly float Inv31 = BitConverter.Int32BitsToSingle(0x3D042108);  // DAT_00B0D2F0
    private static readonly float Inv63 = BitConverter.Int32BitsToSingle(0x3C820821);  // DAT_00B0D2B0
    private static readonly float Scale31 = BitConverter.Int32BitsToSingle(0x41F80000); // DAT_00B0D2CC 31.0
    private static readonly float Scale63 = BitConverter.Int32BitsToSingle(0x427C0000); // DAT_00B0D2C8 63.0

    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 0x10, 1).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXR5G6B5Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F350E: from the row's first word to it + Width (+0x1050) words (unsigned compare), per word
    /// r = (w &gt;&gt; 11) * 1/31 (DAT_00B0D2F0), g = ((w &gt;&gt; 5) &amp; 0x3F) * 1/63 (DAT_00B0D2B0), b = (w &amp; 0x1F) * 1/31, a =
    /// 1 (FLD1); then 008F2079 when there is a colour key.</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = unchecked(self->Pitch * (int)y + self->SlicePitch * (int)z + self->BitsOffset);
        int end = unchecked(p + (int)self->Width * 2);
        int o = at;
        if ((uint)p < (uint)end)
        {
            do
            {
                int w = bits[p] | bits[p + 1] << 8;
                buffer[o] = (float)(w >> 11) * Inv31;
                buffer[o + 1] = (float)(w >> 5 & 0x3F) * Inv63;
                buffer[o + 2] = (float)(w & 0x1F) * Inv31;
                buffer[o + 3] = 1.0f;
                o += 4;
                p += 2;
            }
            while ((uint)p < (uint)end);
        }
        if (self->HasColorKey != 0) self->ApplyColorKey(buffer, at);
    }

    /// <summary>008F237A: under the chop word (008F1E32 / 008F1E64), with d = table[(z &amp; 3) + (y &amp; 3) * 8 + (x
    /// &amp; 3)], r = fistp(v.r * 31 + d), g = fistp(v.g * 63 + d), b = fistp(v.b * 31 + d), each sum stored through a
    /// float; the word ((r &lt;&lt; 6 | g) &lt;&lt; 5) | b (no masks), two bytes a pixel.</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = unchecked(self->Pitch * (int)y + self->SlicePitch * (int)z + self->BitsOffset);
        int row = (int)((z & 3) + (y & 3) * 8);
        int o = at;
        for (uint x = 0; x < self->Width; x++)
        {
            float dither = self->DitherTable[row + (int)(x & 3)];
            float t = buffer[o] * Scale31 + dither;
            int r = EnbD3DXCodec.Chop(t);
            t = buffer[o + 1] * Scale63 + dither;
            int g = EnbD3DXCodec.Chop(t);
            t = buffer[o + 2] * Scale31 + dither;
            int b = EnbD3DXCodec.Chop(t);
            int word = unchecked((r << 6 | g) << 5 | b);
            bits[d] = unchecked((byte)word);
            bits[d + 1] = unchecked((byte)(word >> 8));
            d += 2;
            o += 4;
        }
    }
}

/// <summary>The constants the 008F1E74-family readers and writers load (DAT_00B0D2xx / DAT_00B0C9xx), bit
/// exact.</summary>
internal static class EnbD3DXCodecConstants
{
    internal static readonly float Inv255 = BitConverter.Int32BitsToSingle(0x3B808081);  // DAT_00B0D2A8
    internal const float Inv128 = 0.0078125f;                                          // DAT_00B0D2AC
    internal static readonly float Inv63 = BitConverter.Int32BitsToSingle(0x3C820821);   // DAT_00B0D2B0
    internal const float Inv16 = 0.0625f;                                              // DAT_00B0D2B4
    internal const float Inv32768 = 3.0517578125E-05f;                                 // DAT_00B0D2B8
    internal const float Inv512 = 0.001953125f;                                        // DAT_00B0D2BC
    internal const float Inv1024 = 0.0009765625f;                                      // DAT_00B0D2C0
    internal const float Scale255 = 255.0f;                                            // DAT_00B0D2C4
    internal const float Scale63 = 63.0f;                                              // DAT_00B0D2C8
    internal const float Scale31 = 31.0f;                                              // DAT_00B0D2CC
    internal const float Scale15 = 15.0f;                                              // DAT_00B0D2D0
    internal const float Scale7 = 7.0f;                                                // DAT_00B0D2D4
    internal const float FloatMax = float.MaxValue;                                    // DAT_00B0D2D8 0x7F7FFFFF
    internal const float Scale128 = 128.0f;                                            // DAT_00B0D2DC
    internal const float Scale16 = 16.0f;                                              // DAT_00B0D2E0
    internal const float Scale32768 = 32768.0f;                                        // DAT_00B0D2E4
    internal const float Scale1024 = 1024.0f;                                          // DAT_00B0D2E8
    internal const float Scale512 = 512.0f;                                            // DAT_00B0D2EC
    internal static readonly float Inv31 = BitConverter.Int32BitsToSingle(0x3D042108);   // DAT_00B0D2F0
    internal static readonly float Inv15 = BitConverter.Int32BitsToSingle(0x3D888889);   // DAT_00B0D2F4
    internal static readonly float Inv3 = BitConverter.Int32BitsToSingle(0x3EAAAAAB);    // DAT_00B0D2F8
    internal static readonly float Inv7 = BitConverter.Int32BitsToSingle(0x3E124925);    // DAT_00B0D2FC
    internal const float Scale3 = 3.0f;                                                // DAT_00B0C9D8
    internal static readonly float LumG = BitConverter.Int32BitsToSingle(0x3F372474);    // DAT_00B0C9FC 0.7154
    internal static readonly float LumB = BitConverter.Int32BitsToSingle(0x3D93A92A);    // DAT_00B0CA00 0.0721
    internal static readonly float LumR = BitConverter.Int32BitsToSingle(0x3E59999A);    // DAT_00B0CA04 0.2125
}

/// <summary>The X8R8G8B8 (D3DFMT 0x16) codec, vtable 00B0D364: 008F3476 read, 008F22A3 write; built by
/// 008F1E74(block, 0x20, 1).</summary>
public static unsafe class EnbD3DXX8R8G8B8Codec
{
    // vt+0 008F4B7B: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 0x20, 1).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXX8R8G8B8Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F3476: per dword r = byte 2, g = byte 1, b = dword &amp; 0xFF, each times 1/255, a = 1; then
    /// 008F2079 when there is a colour key.</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = self->RowStart(y, z);
        int end = unchecked(p + (int)self->Width * 4);
        float s = EnbD3DXCodecConstants.Inv255;
        int o = at;
        for (; (uint)p < (uint)end; p += 4)
        {
            buffer[o] = (float)bits[p + 2] * s;
            buffer[o + 1] = (float)bits[p + 1] * s;
            buffer[o + 2] = (float)bits[p] * s;
            buffer[o + 3] = 1.0f;
            o += 4;
        }
        if (self->HasColorKey != 0) self->ApplyColorKey(buffer, at);
    }

    /// <summary>008F22A3: under the chop word, c = fistp(v * 255 + d) stored through a float; the dword
    /// (r &lt;&lt; 8 | g) &lt;&lt; 8 | b without masks.</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = self->RowStart(y, z);
        int row = EnbD3DXCodec.DitherRow(y, z);
        int o = at;
        for (uint x = 0; x < self->Width; x++)
        {
            float dither = self->DitherTable[row + (int)(x & 3)];
            int r = EnbD3DXCodec.Chop(buffer[o] * EnbD3DXCodecConstants.Scale255 + dither);
            int g = EnbD3DXCodec.Chop(buffer[o + 1] * EnbD3DXCodecConstants.Scale255 + dither);
            int b = EnbD3DXCodec.Chop(buffer[o + 2] * EnbD3DXCodecConstants.Scale255 + dither);
            BinaryPrimitives.WriteInt32LittleEndian(bits[d..], unchecked((r << 8 | g) << 8 | b));
            d += 4;
            o += 4;
        }
    }
}

/// <summary>The X1R5G5B5 (D3DFMT 0x18) codec, vtable 00B0D37C: 008F35B3 read, 008F2451 write; built by
/// 008F1E74(block, 0x10, 1).</summary>
public static unsafe class EnbD3DXX1R5G5B5Codec
{
    // vt+0 008F4BF5: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 0x10, 1).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXX1R5G5B5Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F35B3: per word r = (w &gt;&gt; 10) &amp; 0x1F, g = (w &gt;&gt; 5) &amp; 0x1F, b = w &amp; 0x1F, each
    /// times 1/31 (DAT_00B0D2F0), a = 1; then 008F2079 when there is a colour key.</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = self->RowStart(y, z);
        int end = unchecked(p + (int)self->Width * 2);
        float s = EnbD3DXCodecConstants.Inv31;
        int o = at;
        for (; (uint)p < (uint)end; p += 2)
        {
            int w = BinaryPrimitives.ReadUInt16LittleEndian(bits[p..]);
            buffer[o] = (float)(w >> 10 & 0x1F) * s;
            buffer[o + 1] = (float)(w >> 5 & 0x1F) * s;
            buffer[o + 2] = (float)(w & 0x1F) * s;
            buffer[o + 3] = 1.0f;
            o += 4;
        }
        if (self->HasColorKey != 0) self->ApplyColorKey(buffer, at);
    }

    /// <summary>008F2451: under the chop word, c = fistp(v * 31 + d); the word (r &lt;&lt; 5 | g) &lt;&lt; 5 | b without
    /// masks.</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = self->RowStart(y, z);
        int row = EnbD3DXCodec.DitherRow(y, z);
        int o = at;
        for (uint x = 0; x < self->Width; x++)
        {
            float dither = self->DitherTable[row + (int)(x & 3)];
            int r = EnbD3DXCodec.Chop(buffer[o] * EnbD3DXCodecConstants.Scale31 + dither);
            int g = EnbD3DXCodec.Chop(buffer[o + 1] * EnbD3DXCodecConstants.Scale31 + dither);
            int b = EnbD3DXCodec.Chop(buffer[o + 2] * EnbD3DXCodecConstants.Scale31 + dither);
            BinaryPrimitives.WriteUInt16LittleEndian(bits[d..], unchecked((ushort)((r << 5 | g) << 5 | b)));
            d += 2;
            o += 4;
        }
    }
}

/// <summary>The A1R5G5B5 (D3DFMT 0x19) codec, vtable 00B0D388: 008F3655 read, 008F2528 write; built by
/// 008F1E74(block, 0x10, 1).</summary>
public static unsafe class EnbD3DXA1R5G5B5Codec
{
    // vt+0 008F4C32: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 0x10, 1).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXA1R5G5B5Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F3655: as X1R5G5B5 with a = w &gt;&gt; 15 (not scaled); then 008F2079 when there is a colour
    /// key.</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = self->RowStart(y, z);
        int end = unchecked(p + (int)self->Width * 2);
        float s = EnbD3DXCodecConstants.Inv31;
        int o = at;
        for (; (uint)p < (uint)end; p += 2)
        {
            int w = BinaryPrimitives.ReadUInt16LittleEndian(bits[p..]);
            buffer[o] = (float)(w >> 10 & 0x1F) * s;
            buffer[o + 1] = (float)(w >> 5 & 0x1F) * s;
            buffer[o + 2] = (float)(w & 0x1F) * s;
            buffer[o + 3] = (float)(w >> 15);
            o += 4;
        }
        if (self->HasColorKey != 0) self->ApplyColorKey(buffer, at);
    }

    /// <summary>008F2528: under the chop word, r / g / b = fistp(v * 31 + d), a = fistp(d + v.a) (no scale); the word
    /// ((a &lt;&lt; 5 | r) &lt;&lt; 5 | g) &lt;&lt; 5 | b without masks.</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = self->RowStart(y, z);
        int row = EnbD3DXCodec.DitherRow(y, z);
        int o = at;
        for (uint x = 0; x < self->Width; x++)
        {
            float dither = self->DitherTable[row + (int)(x & 3)];
            int r = EnbD3DXCodec.Chop(buffer[o] * EnbD3DXCodecConstants.Scale31 + dither);
            int g = EnbD3DXCodec.Chop(buffer[o + 1] * EnbD3DXCodecConstants.Scale31 + dither);
            int b = EnbD3DXCodec.Chop(buffer[o + 2] * EnbD3DXCodecConstants.Scale31 + dither);
            int a = EnbD3DXCodec.Chop(dither + buffer[o + 3]);
            BinaryPrimitives.WriteUInt16LittleEndian(bits[d..], unchecked((ushort)(((a << 5 | r) << 5 | g) << 5 | b)));
            d += 2;
            o += 4;
        }
    }
}

/// <summary>The A4R4G4B4 (D3DFMT 0x1A) codec, vtable 00B0D394: 008F3705 read, 008F261B write; built by
/// 008F1E74(block, 0x10, 1).</summary>
public static unsafe class EnbD3DXA4R4G4B4Codec
{
    // vt+0 008F4C6F: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 0x10, 1).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXA4R4G4B4Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F3705: r = byte 1 &amp; 0xF, g = byte 0 &gt;&gt; 4, b = byte 0 &amp; 0xF, a = w &gt;&gt; 12, each
    /// times 1/15 (DAT_00B0D2F4); then 008F2079 when there is a colour key.</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = self->RowStart(y, z);
        int end = unchecked(p + (int)self->Width * 2);
        float s = EnbD3DXCodecConstants.Inv15;
        int o = at;
        for (; (uint)p < (uint)end; p += 2)
        {
            buffer[o] = (float)(bits[p + 1] & 0xF) * s;
            buffer[o + 1] = (float)(bits[p] >> 4) * s;
            buffer[o + 2] = (float)(bits[p] & 0xF) * s;
            buffer[o + 3] = (float)(BinaryPrimitives.ReadUInt16LittleEndian(bits[p..]) >> 12) * s;
            o += 4;
        }
        if (self->HasColorKey != 0) self->ApplyColorKey(buffer, at);
    }

    /// <summary>008F261B: under the chop word, c = fistp(v * 15 + d); the word ((a &lt;&lt; 4 | r) &lt;&lt; 4 | g) &lt;&lt; 4
    /// | b without masks.</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = self->RowStart(y, z);
        int row = EnbD3DXCodec.DitherRow(y, z);
        int o = at;
        for (uint x = 0; x < self->Width; x++)
        {
            float dither = self->DitherTable[row + (int)(x & 3)];
            int r = EnbD3DXCodec.Chop(buffer[o] * EnbD3DXCodecConstants.Scale15 + dither);
            int g = EnbD3DXCodec.Chop(buffer[o + 1] * EnbD3DXCodecConstants.Scale15 + dither);
            int b = EnbD3DXCodec.Chop(buffer[o + 2] * EnbD3DXCodecConstants.Scale15 + dither);
            int a = EnbD3DXCodec.Chop(buffer[o + 3] * EnbD3DXCodecConstants.Scale15 + dither);
            BinaryPrimitives.WriteUInt16LittleEndian(bits[d..], unchecked((ushort)(((a << 4 | r) << 4 | g) << 4 | b)));
            d += 2;
            o += 4;
        }
    }
}

/// <summary>The R3G3B2 (D3DFMT 0x1B) codec, vtable 00B0D3A0: 008F37B4 read, 008F2714 write; built by
/// 008F1E74(block, 8, 1).</summary>
public static unsafe class EnbD3DXR3G3B2Codec
{
    // vt+0 008F4CAC: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 8, 1).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXR3G3B2Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F37B4: r = (v &gt;&gt; 5) / 7, g = ((v &gt;&gt; 2) &amp; 7) / 7 (DAT_00B0D2FC), b = (v &amp; 3) / 3
    /// (DAT_00B0D2F8), a = 1; then 008F2079 when there is a colour key.</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = self->RowStart(y, z);
        int end = unchecked(p + (int)self->Width);
        int o = at;
        for (; (uint)p < (uint)end; p++)
        {
            buffer[o] = (float)(bits[p] >> 5) * EnbD3DXCodecConstants.Inv7;
            buffer[o + 1] = (float)(bits[p] >> 2 & 7) * EnbD3DXCodecConstants.Inv7;
            buffer[o + 2] = (float)(bits[p] & 3) * EnbD3DXCodecConstants.Inv3;
            buffer[o + 3] = 1.0f;
            o += 4;
        }
        if (self->HasColorKey != 0) self->ApplyColorKey(buffer, at);
    }

    /// <summary>008F2714: under the chop word, r / g = fistp(v * 7 + d), b = fistp(v * 3 + d); the byte
    /// (r &lt;&lt; 3 | g) &lt;&lt; 2 | b.</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = self->RowStart(y, z);
        int row = EnbD3DXCodec.DitherRow(y, z);
        int o = at;
        for (uint x = 0; x < self->Width; x++)
        {
            float dither = self->DitherTable[row + (int)(x & 3)];
            int r = EnbD3DXCodec.Chop(buffer[o] * EnbD3DXCodecConstants.Scale7 + dither);
            int g = EnbD3DXCodec.Chop(buffer[o + 1] * EnbD3DXCodecConstants.Scale7 + dither);
            int b = EnbD3DXCodec.Chop(buffer[o + 2] * EnbD3DXCodecConstants.Scale3 + dither);
            bits[d] = unchecked((byte)((r << 3 | g) << 2 | b));
            d++;
            o += 4;
        }
    }
}

/// <summary>The A8 (D3DFMT 0x1C) codec, vtable 00B0D3AC: 008F3856 read, 008F27E5 write; built by
/// 008F1E74(block, 8, 1).</summary>
public static unsafe class EnbD3DXA8Codec
{
    // vt+0 008F4CE9: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 8, 1).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXA8Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F3856: r = g = b = 1 (0x3F800000), a = v / 255; then 008F2079 when there is a colour key.</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = self->RowStart(y, z);
        int end = unchecked(p + (int)self->Width);
        int o = at;
        for (; (uint)p < (uint)end; p++)
        {
            buffer[o] = 1.0f;
            buffer[o + 1] = 1.0f;
            buffer[o + 2] = 1.0f;
            buffer[o + 3] = (float)bits[p] * EnbD3DXCodecConstants.Inv255;
            o += 4;
        }
        if (self->HasColorKey != 0) self->ApplyColorKey(buffer, at);
    }

    /// <summary>008F27E5: under the chop word, the byte fistp(v.a * 255 + d).</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = self->RowStart(y, z);
        int row = EnbD3DXCodec.DitherRow(y, z);
        int o = at;
        for (uint x = 0; x < self->Width; x++)
        {
            bits[d] = unchecked((byte)EnbD3DXCodec.Chop(buffer[o + 3] * EnbD3DXCodecConstants.Scale255 + self->DitherTable[row + (int)(x & 3)]));
            d++;
            o += 4;
        }
    }
}

/// <summary>The A8R3G3B2 (D3DFMT 0x1D) codec, vtable 00B0D3B8: 008F38C8 read, 008F2867 write; built by
/// 008F1E74(block, 0x10, 1).</summary>
public static unsafe class EnbD3DXA8R3G3B2Codec
{
    // vt+0 008F4D26: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 0x10, 1).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXA8R3G3B2Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F38C8: byte 0 as R3G3B2 (008F37B4), a = byte 1 / 255; then 008F2079 when there is a colour
    /// key.</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = self->RowStart(y, z);
        int end = unchecked(p + (int)self->Width * 2);
        int o = at;
        for (; (uint)p < (uint)end; p += 2)
        {
            buffer[o] = (float)(bits[p] >> 5) * EnbD3DXCodecConstants.Inv7;
            buffer[o + 1] = (float)(bits[p] >> 2 & 7) * EnbD3DXCodecConstants.Inv7;
            buffer[o + 2] = (float)(bits[p] & 3) * EnbD3DXCodecConstants.Inv3;
            buffer[o + 3] = (float)bits[p + 1] * EnbD3DXCodecConstants.Inv255;
            o += 4;
        }
        if (self->HasColorKey != 0) self->ApplyColorKey(buffer, at);
    }

    /// <summary>008F2867: under the chop word, a = fistp(v * 255 + d), r / g = fistp(v * 7 + d), b = fistp(v * 3 + d);
    /// the word ((a &lt;&lt; 3 | r) &lt;&lt; 3 | g) &lt;&lt; 2 | b without masks.</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = self->RowStart(y, z);
        int row = EnbD3DXCodec.DitherRow(y, z);
        int o = at;
        for (uint x = 0; x < self->Width; x++)
        {
            float dither = self->DitherTable[row + (int)(x & 3)];
            int r = EnbD3DXCodec.Chop(buffer[o] * EnbD3DXCodecConstants.Scale7 + dither);
            int g = EnbD3DXCodec.Chop(buffer[o + 1] * EnbD3DXCodecConstants.Scale7 + dither);
            int b = EnbD3DXCodec.Chop(buffer[o + 2] * EnbD3DXCodecConstants.Scale3 + dither);
            int a = EnbD3DXCodec.Chop(buffer[o + 3] * EnbD3DXCodecConstants.Scale255 + dither);
            BinaryPrimitives.WriteUInt16LittleEndian(bits[d..], unchecked((ushort)(((a << 3 | r) << 3 | g) << 2 | b)));
            d += 2;
            o += 4;
        }
    }
}

/// <summary>The X4R4G4B4 (D3DFMT 0x1E) codec, vtable 00B0D3C4: 008F397A read, 008F2960 write; built by
/// 008F1E74(block, 0x10, 1).</summary>
public static unsafe class EnbD3DXX4R4G4B4Codec
{
    // vt+0 008F4D63: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 0x10, 1).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXX4R4G4B4Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F397A: r = byte 1 &amp; 0xF, g = byte 0 &gt;&gt; 4, b = byte 0 &amp; 0xF, each times 1/15, a = 1;
    /// then 008F2079 when there is a colour key.</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = self->RowStart(y, z);
        int end = unchecked(p + (int)self->Width * 2);
        float s = EnbD3DXCodecConstants.Inv15;
        int o = at;
        for (; (uint)p < (uint)end; p += 2)
        {
            buffer[o] = (float)(bits[p + 1] & 0xF) * s;
            buffer[o + 1] = (float)(bits[p] >> 4) * s;
            buffer[o + 2] = (float)(bits[p] & 0xF) * s;
            buffer[o + 3] = 1.0f;
            o += 4;
        }
        if (self->HasColorKey != 0) self->ApplyColorKey(buffer, at);
    }

    /// <summary>008F2960: under the chop word, c = fistp(v * 15 + d); the word (r &lt;&lt; 4 | g) &lt;&lt; 4 | b without
    /// masks.</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = self->RowStart(y, z);
        int row = EnbD3DXCodec.DitherRow(y, z);
        int o = at;
        for (uint x = 0; x < self->Width; x++)
        {
            float dither = self->DitherTable[row + (int)(x & 3)];
            int r = EnbD3DXCodec.Chop(buffer[o] * EnbD3DXCodecConstants.Scale15 + dither);
            int g = EnbD3DXCodec.Chop(buffer[o + 1] * EnbD3DXCodecConstants.Scale15 + dither);
            int b = EnbD3DXCodec.Chop(buffer[o + 2] * EnbD3DXCodecConstants.Scale15 + dither);
            BinaryPrimitives.WriteUInt16LittleEndian(bits[d..], unchecked((ushort)((r << 4 | g) << 4 | b)));
            d += 2;
            o += 4;
        }
    }
}

/// <summary>The A8P8 (D3DFMT 0x28) codec, vtable 00B0D3D0: 008F3A19 read, 008F2A37 write; built by
/// 008F1E74(block, 0x10, 2) (the +0x30 palette).</summary>
public static unsafe class EnbD3DXA8P8Codec
{
    // vt+0 008F4DA0: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 0x10, 2).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXA8P8Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F3A19: the palette entry of byte 0 (+0x30 + index * 0x10), then a = byte 1 / 255; then 008F2079
    /// when there is a colour key.</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = self->RowStart(y, z);
        int end = unchecked(p + (int)self->Width * 2);
        int o = at;
        for (; (uint)p < (uint)end; p += 2)
        {
            int e = bits[p] * 4;
            buffer[o] = self->Palette[e];
            buffer[o + 1] = self->Palette[e + 1];
            buffer[o + 2] = self->Palette[e + 2];
            buffer[o + 3] = self->Palette[e + 3];
            buffer[o + 3] = (float)bits[p + 1] * EnbD3DXCodecConstants.Inv255;
            o += 4;
        }
        if (self->HasColorKey != 0) self->ApplyColorKey(buffer, at);
    }

    /// <summary>008F2A37: under the chop word, per pixel the index is the last palette entry i (0..255) whose
    /// ((e2 * e2 + e1 * e1) + e0 * e0) &lt; DAT_00B0D2D8 (FLT_MAX), e = 008F1DC6(the row's FIRST source pixel - entry i):
    /// retail passes the row argument without advancing it, so every pixel matches the first one; 0 when none is
    /// below. The word (fistp(v.a * 255 + d) &amp; 0xFF) &lt;&lt; 8 | index.</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = self->RowStart(y, z);
        int row = EnbD3DXCodec.DitherRow(y, z);
        int a3 = at + 3;
        for (uint x = 0; x < self->Width; x++)
        {
            int index = 0;
            float dither = self->DitherTable[row + (int)(x & 3)];
            for (int i = 0; i < 0x100; i++)
            {
                int e = i * 4;
                float e0 = buffer[at] - self->Palette[e];
                float e1 = buffer[at + 1] - self->Palette[e + 1];
                float e2 = buffer[at + 2] - self->Palette[e + 2];
                float sum = e2 * e2 + e1 * e1;
                sum = sum + e0 * e0;
                if (sum < EnbD3DXCodecConstants.FloatMax) index = i;
            }
            int a = EnbD3DXCodec.Chop(buffer[a3] * EnbD3DXCodecConstants.Scale255 + dither);
            BinaryPrimitives.WriteUInt16LittleEndian(bits[d..], unchecked((ushort)((a & 0xFF) << 8 | index)));
            a3 += 4;
            d += 2;
        }
    }
}

/// <summary>The P8 (D3DFMT 0x29) codec, vtable 00B0D3DC: 008F3AA0 read, 008F2B34 write; built by
/// 008F1E74(block, 8, 2) (the +0x30 palette).</summary>
public static unsafe class EnbD3DXP8Codec
{
    // vt+0 008F4DDD: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 8, 2).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXP8Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F3AA0: the palette entry of each byte; then 008F2079 when there is a colour key.</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = self->RowStart(y, z);
        int end = unchecked(p + (int)self->Width);
        int o = at;
        for (; (uint)p < (uint)end; p++)
        {
            int e = bits[p] * 4;
            buffer[o] = self->Palette[e];
            buffer[o + 1] = self->Palette[e + 1];
            buffer[o + 2] = self->Palette[e + 2];
            buffer[o + 3] = self->Palette[e + 3];
            o += 4;
        }
        if (self->HasColorKey != 0) self->ApplyColorKey(buffer, at);
    }

    /// <summary>008F2B34 (no control word, no dither): per pixel the first palette entry with the least
    /// (((e3 * e3 + e2 * e2) + e1 * e1) + e0 * e0), e = 008F1DC6(pixel - entry), the best starting at FLT_MAX (0 when
    /// none is below it).</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = self->RowStart(y, z);
        int o = at;
        for (uint x = 0; x < self->Width; x++)
        {
            int index = 0;
            float best = EnbD3DXCodecConstants.FloatMax;
            for (int i = 0; i < 0x100; i++)
            {
                int e = i * 4;
                float e0 = buffer[o] - self->Palette[e];
                float e1 = buffer[o + 1] - self->Palette[e + 1];
                float e2 = buffer[o + 2] - self->Palette[e + 2];
                float e3 = buffer[o + 3] - self->Palette[e + 3];
                float sum = e3 * e3 + e2 * e2;
                sum = sum + e1 * e1;
                sum = sum + e0 * e0;
                if (sum < best)
                {
                    index = i;
                    best = sum;
                }
            }
            o += 4;
            bits[d] = unchecked((byte)index);
            d++;
        }
    }
}

/// <summary>The A8L8 (D3DFMT 0x33) codec, vtable 00B0D3F4: 008F3B72 read, 008F2C8C write; built by
/// 008F1E74(block, 0x10, 1).</summary>
public static unsafe class EnbD3DXA8L8Codec
{
    // vt+0 008F4E57: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 0x10, 1).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXA8L8Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F3B72: r = g = b = byte 0 / 255, a = byte 1 / 255; then 008F2079 when there is a colour key.</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = self->RowStart(y, z);
        int end = unchecked(p + (int)self->Width * 2);
        float s = EnbD3DXCodecConstants.Inv255;
        int o = at;
        for (; (uint)p < (uint)end; p += 2)
        {
            float l = (float)bits[p] * s;
            buffer[o + 2] = l;
            buffer[o + 1] = l;
            buffer[o] = l;
            buffer[o + 3] = (float)bits[p + 1] * s;
            o += 4;
        }
        if (self->HasColorKey != 0) self->ApplyColorKey(buffer, at);
    }

    /// <summary>008F2C8C: under the chop word, l = fistp(((r * 0.2125 + b * 0.0721) + g * 0.7154) * 255 + d), a =
    /// fistp(v.a * 255 + d); the word (a &amp; 0xFF) &lt;&lt; 8 | l (l not masked).</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = self->RowStart(y, z);
        int row = EnbD3DXCodec.DitherRow(y, z);
        int o = at;
        for (uint x = 0; x < self->Width; x++)
        {
            float dither = self->DitherTable[row + (int)(x & 3)];
            float t = buffer[o] * EnbD3DXCodecConstants.LumR;
            t = t + buffer[o + 2] * EnbD3DXCodecConstants.LumB;
            t = t + buffer[o + 1] * EnbD3DXCodecConstants.LumG;
            int l = EnbD3DXCodec.Chop(t * EnbD3DXCodecConstants.Scale255 + dither);
            int a = EnbD3DXCodec.Chop(buffer[o + 3] * EnbD3DXCodecConstants.Scale255 + dither);
            BinaryPrimitives.WriteUInt16LittleEndian(bits[d..], unchecked((ushort)((a & 0xFF) << 8 | l)));
            d += 2;
            o += 4;
        }
    }
}

/// <summary>The A4L4 (D3DFMT 0x34) codec, vtable 00B0D400: 008F3BFB read, 008F2D5C write; built by
/// 008F1E74(block, 8, 1).</summary>
public static unsafe class EnbD3DXA4L4Codec
{
    // vt+0 008F4E94: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 8, 1).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXA4L4Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F3BFB: r = g = b = (v &amp; 0xF) / 15, a = (v &gt;&gt; 4) / 15; then 008F2079 when there is a colour
    /// key.</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = self->RowStart(y, z);
        int end = unchecked(p + (int)self->Width);
        float s = EnbD3DXCodecConstants.Inv15;
        int o = at;
        for (; (uint)p < (uint)end; p++)
        {
            float l = (float)(bits[p] & 0xF) * s;
            buffer[o + 2] = l;
            buffer[o + 1] = l;
            buffer[o] = l;
            buffer[o + 3] = (float)(bits[p] >> 4) * s;
            o += 4;
        }
        if (self->HasColorKey != 0) self->ApplyColorKey(buffer, at);
    }

    /// <summary>008F2D5C: under the chop word, l = fistp(((r * 0.2125 + b * 0.0721) + g * 0.7154) * 15 + d), a =
    /// fistp(v.a * 15 + d); the byte (a &lt;&lt; 4) | l.</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = self->RowStart(y, z);
        int row = EnbD3DXCodec.DitherRow(y, z);
        int o = at;
        for (uint x = 0; x < self->Width; x++)
        {
            float dither = self->DitherTable[row + (int)(x & 3)];
            float t = buffer[o] * EnbD3DXCodecConstants.LumR;
            t = t + buffer[o + 2] * EnbD3DXCodecConstants.LumB;
            t = t + buffer[o + 1] * EnbD3DXCodecConstants.LumG;
            int l = EnbD3DXCodec.Chop(t * EnbD3DXCodecConstants.Scale15 + dither);
            int a = EnbD3DXCodec.Chop(buffer[o + 3] * EnbD3DXCodecConstants.Scale15 + dither);
            bits[d] = unchecked((byte)(a << 4 | l));
            d++;
            o += 4;
        }
    }
}

/// <summary>The V8U8 (D3DFMT 0x3C) codec, vtable 00B0D40C: 008F1AC8 read, 008F2E24 write; built by
/// 008F1E74(block, 0x10, 3).</summary>
public static unsafe class EnbD3DXV8U8Codec
{
    // vt+0 008F4ED1: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 0x10, 3).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXV8U8Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F1AC8: r = (sbyte)byte 0 / 128, g = (sbyte)byte 1 / 128, b = 0, a = 1 (no colour key).</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = self->RowStart(y, z);
        int end = unchecked(p + (int)self->Width * 2);
        int o = at;
        for (; (uint)p < (uint)end; p += 2)
        {
            buffer[o] = (float)(sbyte)bits[p] * EnbD3DXCodecConstants.Inv128;
            buffer[o + 1] = (float)(sbyte)bits[p + 1] * EnbD3DXCodecConstants.Inv128;
            buffer[o + 2] = 0.0f;
            buffer[o + 3] = 1.0f;
            o += 4;
        }
    }

    /// <summary>008F2E24: under the chop word, byte 0 = fistp(r * 128 + d), byte 1 = fistp(g * 128 + d).</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = self->RowStart(y, z);
        int row = EnbD3DXCodec.DitherRow(y, z);
        int o = at;
        for (uint x = 0; x < self->Width; x++)
        {
            float dither = self->DitherTable[row + (int)(x & 3)];
            int u = EnbD3DXCodec.Chop(buffer[o] * EnbD3DXCodecConstants.Scale128 + dither);
            int v = EnbD3DXCodec.Chop(buffer[o + 1] * EnbD3DXCodecConstants.Scale128 + dither);
            bits[d] = unchecked((byte)u);
            bits[d + 1] = unchecked((byte)v);
            d += 2;
            o += 4;
        }
    }
}

/// <summary>The L6V5U5 (D3DFMT 0x3D) codec, vtable 00B0D418: 008F1B31 read, 008F2ED4 write; built by
/// 008F1E74(block, 0x10, 3).</summary>
public static unsafe class EnbD3DXL6V5U5Codec
{
    // vt+0 008F4F0E: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 0x10, 3).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXL6V5U5Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F1B31: r = the low 5 bits sign extended (SHL BL, 3 / SAR BL, 3) / 16, g = bits 5..9 the same way,
    /// b = 0, a = (w &gt;&gt; 10) / 63 (DAT_00B0D2B0) (no colour key).</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = self->RowStart(y, z);
        int end = unchecked(p + (int)self->Width * 2);
        int o = at;
        for (; (uint)p < (uint)end; p += 2)
        {
            int w = BinaryPrimitives.ReadUInt16LittleEndian(bits[p..]);
            int u = unchecked((sbyte)(byte)(bits[p] << 3)) >> 3;
            int v = unchecked((sbyte)(byte)((w >> 5) << 3)) >> 3;
            buffer[o] = (float)u * EnbD3DXCodecConstants.Inv16;
            buffer[o + 1] = (float)v * EnbD3DXCodecConstants.Inv16;
            buffer[o + 2] = 0.0f;
            buffer[o + 3] = (float)(w >> 10) * EnbD3DXCodecConstants.Inv63;
            o += 4;
        }
    }

    /// <summary>008F2ED4: under the chop word, u = fistp(r * 16 + d), v = fistp(g * 16 + d), l = fistp(a * 63 + d); the
    /// word ((v &amp; 0x1F | l &lt;&lt; 5) &lt;&lt; 5) | u &amp; 0x1F.</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = self->RowStart(y, z);
        int row = EnbD3DXCodec.DitherRow(y, z);
        int o = at;
        for (uint x = 0; x < self->Width; x++)
        {
            float dither = self->DitherTable[row + (int)(x & 3)];
            int u = EnbD3DXCodec.Chop(buffer[o] * EnbD3DXCodecConstants.Scale16 + dither);
            int v = EnbD3DXCodec.Chop(buffer[o + 1] * EnbD3DXCodecConstants.Scale16 + dither);
            int l = EnbD3DXCodec.Chop(buffer[o + 3] * EnbD3DXCodecConstants.Scale63 + dither);
            BinaryPrimitives.WriteUInt16LittleEndian(bits[d..], unchecked((ushort)((v & 0x1F | l << 5) << 5 | u & 0x1F)));
            d += 2;
            o += 4;
        }
    }
}

/// <summary>The X8L8V8U8 (D3DFMT 0x3E) codec, vtable 00B0D424: 008F1BC7 read, 008F2FB3 write; built by
/// 008F1E74(block, 0x20, 3).</summary>
public static unsafe class EnbD3DXX8L8V8U8Codec
{
    // vt+0 008F4F4B: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 0x20, 3).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXX8L8V8U8Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F1BC7: r = (sbyte)byte 0 / 128, g = (sbyte)byte 1 / 128, b = 0, a = byte 2 / 255 (no colour
    /// key).</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = self->RowStart(y, z);
        int end = unchecked(p + (int)self->Width * 4);
        int o = at;
        for (; (uint)p < (uint)end; p += 4)
        {
            buffer[o] = (float)(sbyte)bits[p] * EnbD3DXCodecConstants.Inv128;
            buffer[o + 1] = (float)(sbyte)bits[p + 1] * EnbD3DXCodecConstants.Inv128;
            buffer[o + 2] = 0.0f;
            buffer[o + 3] = (float)bits[p + 2] * EnbD3DXCodecConstants.Inv255;
            o += 4;
        }
    }

    /// <summary>008F2FB3: under the chop word, u = fistp(r * 128 + d), v = fistp(g * 128 + d), l = fistp(a * 255 + d);
    /// the dword ((l &amp; 0xFF) &lt;&lt; 8 | v &amp; 0xFF) &lt;&lt; 8 | u &amp; 0xFF.</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = self->RowStart(y, z);
        int row = EnbD3DXCodec.DitherRow(y, z);
        int o = at;
        for (uint x = 0; x < self->Width; x++)
        {
            float dither = self->DitherTable[row + (int)(x & 3)];
            int u = EnbD3DXCodec.Chop(buffer[o] * EnbD3DXCodecConstants.Scale128 + dither);
            int v = EnbD3DXCodec.Chop(buffer[o + 1] * EnbD3DXCodecConstants.Scale128 + dither);
            int l = EnbD3DXCodec.Chop(buffer[o + 3] * EnbD3DXCodecConstants.Scale255 + dither);
            BinaryPrimitives.WriteInt32LittleEndian(bits[d..], unchecked(((l & 0xFF) << 8 | v & 0xFF) << 8 | u & 0xFF));
            d += 4;
            o += 4;
        }
    }
}

/// <summary>The Q8W8V8U8 (D3DFMT 0x3F) codec, vtable 00B0D430: 008F1C3F read, 008F309A write; built by
/// 008F1E74(block, 0x20, 3).</summary>
public static unsafe class EnbD3DXQ8W8V8U8Codec
{
    // vt+0 008F4F88: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 0x20, 3).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXQ8W8V8U8Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F1C3F: each of the four bytes as sbyte / 128 (no colour key).</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = self->RowStart(y, z);
        int end = unchecked(p + (int)self->Width * 4);
        float s = EnbD3DXCodecConstants.Inv128;
        int o = at;
        for (; (uint)p < (uint)end; p += 4)
        {
            buffer[o] = (float)(sbyte)bits[p] * s;
            buffer[o + 1] = (float)(sbyte)bits[p + 1] * s;
            buffer[o + 2] = (float)(sbyte)bits[p + 2] * s;
            buffer[o + 3] = (float)(sbyte)bits[p + 3] * s;
            o += 4;
        }
    }

    /// <summary>008F309A: under the chop word, c = fistp(v * 128 + d); the dword ((b &amp; 0xFF | a &lt;&lt; 8) &lt;&lt; 8 |
    /// g &amp; 0xFF) &lt;&lt; 8 | r &amp; 0xFF.</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = self->RowStart(y, z);
        int row = EnbD3DXCodec.DitherRow(y, z);
        int o = at;
        for (uint x = 0; x < self->Width; x++)
        {
            float dither = self->DitherTable[row + (int)(x & 3)];
            int r = EnbD3DXCodec.Chop(buffer[o] * EnbD3DXCodecConstants.Scale128 + dither);
            int g = EnbD3DXCodec.Chop(buffer[o + 1] * EnbD3DXCodecConstants.Scale128 + dither);
            int b = EnbD3DXCodec.Chop(buffer[o + 2] * EnbD3DXCodecConstants.Scale128 + dither);
            int a = EnbD3DXCodec.Chop(buffer[o + 3] * EnbD3DXCodecConstants.Scale128 + dither);
            BinaryPrimitives.WriteInt32LittleEndian(bits[d..], unchecked(((b & 0xFF | a << 8) << 8 | g & 0xFF) << 8 | r & 0xFF));
            d += 4;
            o += 4;
        }
    }
}

/// <summary>The V16U16 (D3DFMT 0x40) codec, vtable 00B0D43C: 008F1CBD read, 008F31AB write; built by
/// 008F1E74(block, 0x20, 3).</summary>
public static unsafe class EnbD3DXV16U16Codec
{
    // vt+0 008F4FC5: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 0x20, 3).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXV16U16Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F1CBD: r = short 0 / 32768, g = short 1 / 32768 (DAT_00B0D2B8), b = 0, a = 1 (no colour key).</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = self->RowStart(y, z);
        int end = unchecked(p + (int)self->Width * 4);
        int o = at;
        for (; (uint)p < (uint)end; p += 4)
        {
            buffer[o] = (float)BinaryPrimitives.ReadInt16LittleEndian(bits[p..]) * EnbD3DXCodecConstants.Inv32768;
            buffer[o + 1] = (float)BinaryPrimitives.ReadInt16LittleEndian(bits[(p + 2)..]) * EnbD3DXCodecConstants.Inv32768;
            buffer[o + 2] = 0.0f;
            buffer[o + 3] = 1.0f;
            o += 4;
        }
    }

    /// <summary>008F31AB: under the chop word, u = fistp(r * 32768 + d), v = fistp(g * 32768 + d); the dword
    /// v &lt;&lt; 16 | u &amp; 0xFFFF.</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = self->RowStart(y, z);
        int row = EnbD3DXCodec.DitherRow(y, z);
        int o = at;
        for (uint x = 0; x < self->Width; x++)
        {
            float dither = self->DitherTable[row + (int)(x & 3)];
            int u = EnbD3DXCodec.Chop(buffer[o] * EnbD3DXCodecConstants.Scale32768 + dither);
            int v = EnbD3DXCodec.Chop(buffer[o + 1] * EnbD3DXCodecConstants.Scale32768 + dither);
            BinaryPrimitives.WriteInt32LittleEndian(bits[d..], unchecked(v << 16 | u & 0xFFFF));
            d += 4;
            o += 4;
        }
    }
}

/// <summary>The W11V11U10 (D3DFMT 0x41) codec, vtable 00B0D448: 008F1D27 read, 008F325C write; built by
/// 008F1E74(block, 0x20, 3).</summary>
public static unsafe class EnbD3DXW11V11U10Codec
{
    // vt+0 008F5002: thunk 008F1A65 (the base vtable 00B0D29C back), then the memory freed when flags & 1.
    /// <summary>The vtable 008F5164 writes after 008F1E74(block, 0x20, 3).</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXW11V11U10Codec), &EnbD3DXCodec.Delete, &ReadRow, &WriteRow);

    /// <summary>008F1D27: r = bits 0..9 sign extended (SHL / SAR BX, 6) / 512, g = bits 10..20 (SHR 10, SHL / SAR SI,
    /// 5) / 1024, b = bits 21..31 (SHR 0x15, SHL / SAR CX, 5) / 1024, a = 1 (no colour key).</summary>
    private static void ReadRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int p = self->RowStart(y, z);
        int end = unchecked(p + (int)self->Width * 4);
        int o = at;
        for (; (uint)p < (uint)end; p += 4)
        {
            uint w = BinaryPrimitives.ReadUInt32LittleEndian(bits[p..]);
            int u = unchecked((short)(ushort)(w << 6)) >> 6;
            int v = unchecked((short)(ushort)((w >> 10) << 5)) >> 5;
            int q = unchecked((short)(ushort)((w >> 0x15) << 5)) >> 5;
            buffer[o] = (float)u * EnbD3DXCodecConstants.Inv512;
            buffer[o + 1] = (float)v * EnbD3DXCodecConstants.Inv1024;
            buffer[o + 2] = (float)q * EnbD3DXCodecConstants.Inv1024;
            buffer[o + 3] = 1.0f;
            o += 4;
        }
    }

    /// <summary>008F325C: under the chop word, u = fistp(r * 512 + d), v = fistp(g * 1024 + d), w = fistp(b * 1024 +
    /// d); the dword ((w &amp; 0xFFFFFFFE) &lt;&lt; 11 | v &amp; 0x7FF) &lt;&lt; 10 | u &amp; 0x3FF.</summary>
    private static void WriteRow(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at)
    {
        var bits = self->Bits.Span;
        int d = self->RowStart(y, z);
        int row = EnbD3DXCodec.DitherRow(y, z);
        int o = at;
        for (uint x = 0; x < self->Width; x++)
        {
            float dither = self->DitherTable[row + (int)(x & 3)];
            int u = EnbD3DXCodec.Chop(buffer[o] * EnbD3DXCodecConstants.Scale512 + dither);
            int v = EnbD3DXCodec.Chop(buffer[o + 1] * EnbD3DXCodecConstants.Scale1024 + dither);
            int w = EnbD3DXCodec.Chop(buffer[o + 2] * EnbD3DXCodecConstants.Scale1024 + dither);
            BinaryPrimitives.WriteInt32LittleEndian(bits[d..], unchecked(((w & -2) << 11 | v & 0x7FF) << 10 | u & 0x3FF));
            d += 4;
            o += 4;
        }
    }
}

/// <summary>The UYVY (D3DFMT 0x59565955) and YUY2 (0x32595559) codecs: a 0x1094 codec built by 008F3C84(block) (which
/// sets the interim vtable 00B0D300), then given by 008F5164 the vtable 00B0D454 (UYVY) / 00B0D460 (YUY2); both hold
/// 008F4291 (read) and 008F4219 (write), with 008F57AC / 008F57CD as destructor. Rows go through a cache of one row of
/// pixel pairs over the box's pair columns, loaded by 008F3F48 and written back by the flush 008F3D55.</summary>
public unsafe struct EnbD3DXYuvCodec
{
    /// <summary>+0x00..+0x1060: the base codec.</summary>
    public EnbD3DXCodec Base;
    private readonly EnbD3DXBits Bits => Base.Bits;
    private readonly int BitsOffset => Base.BitsOffset;
    private readonly uint Format => Base.Format;
    private readonly int Pitch => Base.Pitch;
    private readonly int SlicePitch => Base.SlicePitch;
    private readonly int Left => Base.Left;
    private readonly int Top => Base.Top;
    private readonly int Right => Base.Right;
    private readonly int Front => Base.Front;
    private readonly uint Width => Base.Width;
    private readonly uint HasColorKey => Base.HasColorKey;

    /// <summary>00B0D454 / 00B0D460.</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXYuvCodec), &Delete, &Read, &Write);

    private static void Read(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at) => ((EnbD3DXYuvCodec*)self)->ReadRow(y, z, buffer, at);
    private static void Write(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at) => ((EnbD3DXYuvCodec*)self)->WriteRow(y, z, buffer, at);

    /// <summary>E_OUTOFMEMORY.</summary>
    private const int OutOfMemory = unchecked((int)0x8007000E);

    private const float LumaBias = 16.0f;                                               // DAT_00B0D2E0
    private const float ChromaBias = 128.0f;                                            // DAT_00B0D2DC
    private const float Half = 0.5f;                                                    // DAT_00B0C9DC
    private static readonly float YScale = BitConverter.Int32BitsToSingle(0x3B95A025);  // DAT_00B0D338
    private static readonly float VToR = BitConverter.Int32BitsToSingle(0x3BCD17B6);    // DAT_00B0D33C
    private static readonly float UToG = BitConverter.Int32BitsToSingle(0x3AC95E58);    // DAT_00B0D334
    private static readonly float VToG = BitConverter.Int32BitsToSingle(0x3B50EF9C);    // DAT_00B0D330
    private static readonly float UToB = BitConverter.Int32BitsToSingle(0x3C019BEC);    // DAT_00B0D32C
    private static readonly float RToY = BitConverter.Int32BitsToSingle(0x4282F646);    // DAT_00B0D328
    private static readonly float BToY = BitConverter.Int32BitsToSingle(0x41C7BA5E);    // DAT_00B0D324
    private static readonly float GToY = BitConverter.Int32BitsToSingle(0x43008D91);    // DAT_00B0D320
    private const float Scale112 = 112.0f;                                              // DAT_00B0D31C (B to U, R to V)
    private static readonly float GToU = BitConverter.Int32BitsToSingle(0x429467F0);    // DAT_00B0D318
    private static readonly float RToU = BitConverter.Int32BitsToSingle(0x42173021);    // DAT_00B0D314
    private static readonly float GToV = BitConverter.Int32BitsToSingle(0x42BB926F);    // DAT_00B0D310
    private static readonly float BToV = BitConverter.Int32BitsToSingle(0x4191B646);    // DAT_00B0D30C

    /// <summary>+0x1064: the cached row, +0x1080 float4 pixels (AllocateMemory(+0x1080 &lt;&lt; 4)).</summary>
    public float* Cache;
    /// <summary>+0x1068: the box's left rounded down to a pair (left &amp; ~1).</summary>
    public uint CacheLeft;
    /// <summary>+0x106C / +0x1074: the cached row and one past it.</summary>
    public uint CacheTop, CacheBottom;
    /// <summary>+0x1070: the box's right rounded up to a pair ((right + 1) &amp; ~1).</summary>
    public uint CacheRight;
    /// <summary>+0x1078 / +0x107C: the cached slice and one past it.</summary>
    public uint CacheFront, CacheBack;
    /// <summary>+0x1080: +0x1070 - +0x1068, the cached pixels.</summary>
    public uint CacheWidth;
    /// <summary>+0x1084: the cache holds written pixels not yet flushed.</summary>
    public uint Dirty;
    /// <summary>+0x1088: the row buffer was allocated.</summary>
    public uint Allocated;
    /// <summary>+0x108C / +0x1090: the shift of Y / of U and V inside each 16-bit word (UYVY 8 / 0, YUY2 0 / 8).</summary>
    public uint LumaShift, ChromaShift;

    /// <summary>008F3C84(this, block): 008F1E74(block, 0, 1) (no per-pixel bits, so the box stays absolute), the pair
    /// columns of the box, one row of +0x1080 float4 pixels (a failed AllocateMemory clears +0x1088), and the shifts by the
    /// block's format.</summary>
    internal static EnbD3DXYuvCodec* Make(in EnbD3DXPixelBlock block, EnbD3DXBits bits)
    {
        var codec = EnbRetailHeap.AllocateMemory<EnbD3DXYuvCodec>();
        try { codec->Construct(block, bits); }
        catch { EnbRetailHeap.FreeMemory(codec); throw; }
        codec->Base.Vt = Table;
        return codec;
    }

    private void Construct(in EnbD3DXPixelBlock block, EnbD3DXBits bits)
    {
        Base.Construct(block, bits, 0, 1);
        uint left = unchecked((uint)Left) & 0xFFFFFFFE;
        uint right = unchecked((uint)Right + 1) & 0xFFFFFFFE;
        CacheRight = right;
        CacheWidth = unchecked(right - left);
        CacheLeft = left;
        CacheTop = 0;
        CacheFront = 0;
        CacheBottom = 0;
        CacheBack = 0;
        Dirty = 0;
        Allocated = 1;
        Cache = (float*)EnbRetailHeap.AllocateMemory(unchecked(CacheWidth << 4));
        if (block.Format == 0x59565955)
        {
            LumaShift = 8;
            ChromaShift = 0;
        }
        else
        {
            LumaShift = 0;
            ChromaShift = 8;
        }
    }

    /// <summary>vt+0 008F57AC (UYVY) / 008F57CD (YUY2) (008F5774 for the interim vtable): 008F5023 sets the interim vtable
    /// 00B0D300, flushes (008F3D55: written pixels are encoded into the bits), frees the row and runs 008F1A65; the memory
    /// is freed when flags &amp; 1.</summary>
    private static EnbD3DXCodec* Delete(EnbD3DXCodec* codec, uint flags)
    {
        var self = (EnbD3DXYuvCodec*)codec;
        try { self->Flush(); }
        finally
        {
            EnbRetailHeap.FreeMemory(self->Cache);
            EnbD3DXCodec.Delete(codec, flags);
        }
        return codec;
    }

    // The cached row from the box's left on.
    private Span<float> CachedRow => new Span<float>(Cache, (int)CacheWidth * 4)[((int)unchecked((uint)Left - CacheLeft) * 4)..];

    /// <summary>008F4291: row y + top of slice z + front through 008F3F48(.., 1); when it succeeds the Width float4 pixels
    /// from the cached row at (left - +0x1068) copied out, then 008F2079 when there is a colour key.</summary>
    private void ReadRow(uint y, uint z, Span<float> buffer, int at)
    {
        if (LoadRow(unchecked(y + (uint)Top), unchecked(z + (uint)Front), 1) >= 0)
        {
            CachedRow[..((int)(Width & 0xFFFFFFF) * 4)].CopyTo(buffer[at..]);
            if (HasColorKey != 0) Base.ApplyColorKey(buffer, at);
        }
    }

    /// <summary>008F4219: row y + top of slice z + front through 008F3F48(.., +0x1080 != Width: the row is decoded first
    /// unless it covers the whole cache); when it succeeds the Width float4 pixels copied into the cached row and +0x1084
    /// set. Encoding happens in the flush.</summary>
    private void WriteRow(uint y, uint z, Span<float> buffer, int at)
    {
        if (LoadRow(unchecked(y + (uint)Top), unchecked(z + (uint)Front), CacheWidth != Width ? 1u : 0u) >= 0)
        {
            buffer.Slice(at, (int)(Width & 0xFFFFFFF) * 4).CopyTo(CachedRow);
            Dirty = 1;
        }
    }

    /// <summary>008F3F48(row, slice, decode): E_OUTOFMEMORY without the buffer; a row / slice outside the cached one is
    /// flushed first (008F3D55, its failure returned) and becomes the cached one; with decode each pair from +0x1068 to
    /// +0x1070 is read from the bits: per 16-bit word w0 / w1 Y = ((w &gt;&gt; +0x108C) &amp; 0xFF) - 16, U from w0 and V
    /// from w1 = ((w &gt;&gt; +0x1090) &amp; 0xFF) - 128, and for each Y (ys = Y * k338): r = ys + V * k33C, g = (ys - U
    /// * k334) - V * k330, b = U * k32C + ys, a = 1, r / g / b below 0 made 0 and above 1 made 1 (NaN kept), in the asm's
    /// float order.</summary>
    public int LoadRow(uint row, uint slice, uint decode)
    {
        if (Allocated == 0) return OutOfMemory;
        if (row < CacheTop || row >= CacheBottom || slice < CacheFront || slice >= CacheBack)
        {
            int hr = Flush();
            if (hr < 0) return hr;
            CacheBottom = unchecked(row + 1);
            CacheTop = row;
            CacheFront = slice;
            CacheBack = unchecked(slice + 1);
            if (decode != 0)
            {
                var bits = Bits.Span;
                int p = unchecked(Pitch * (int)row + SlicePitch * (int)slice + (int)CacheLeft * 2 + BitsOffset);
                int o = 0;
                int luma = (int)(LumaShift & 0x1F);
                int chroma = (int)(ChromaShift & 0x1F);
                for (uint x = CacheLeft; x < CacheRight; x += 2)
                {
                    int w0 = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(bits[p..]);
                    int w1 = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(bits[(p + 2)..]);
                    float y0 = (float)((w0 >> luma) & 0xFF) - LumaBias;
                    float u = (float)((w0 >> chroma) & 0xFF) - ChromaBias;
                    float y1 = (float)((w1 >> luma) & 0xFF) - LumaBias;
                    float v = (float)((w1 >> chroma) & 0xFF) - ChromaBias;
                    float vr = v * VToR;
                    float ys = y0 * YScale;
                    float r = ys + vr;
                    float ug = u * UToG;
                    float vg = v * VToG;
                    float g = (ys - ug) - vg;
                    float ub = u * UToB;
                    float b = ub + ys;
                    Cache[o] = Clamp01(r);
                    Cache[o + 1] = Clamp01(g);
                    Cache[o + 2] = Clamp01(b);
                    Cache[o + 3] = 1.0f;
                    ys = y1 * YScale;
                    r = ys + vr;
                    g = (ys - ug) - vg;
                    b = ys + ub;
                    Cache[o + 4] = Clamp01(r);
                    Cache[o + 5] = Clamp01(g);
                    Cache[o + 6] = Clamp01(b);
                    Cache[o + 7] = 1.0f;
                    p += 4;
                    o += 8;
                }
            }
        }
        return 0;
    }

    /// <summary>008F3F48's clamp: FCOM against 0 (DAT_00B0C9F0), below gives 0; else FCOM against 1 (DAT_00B0C9D4),
    /// above gives 1; equal or unordered keeps the value.</summary>
    private static float Clamp01(float c) => c < 0.0f ? 0.0f : c > 1.0f ? 1.0f : c;

    /// <summary>008F3D55: with +0x1084 and +0x1088 set, each pair from +0x1068 to +0x1070 of the cached row is encoded
    /// into the bits: Y = fistp(((r * k328 + g * k320) + b * k324) + 0.5) + 16 per pixel (the second pixel's sum as (r *
    /// k328 + b * k324) + g * k320), U = fistp(((b0 * 112 - g0 * k318) - r0 * k314) + 0.5) + 128 and V = fistp((r0 * 112
    /// - (g0 * k310 + b0 * k30C)) + 0.5) + 128 from the first pixel, each clamped to 0..255, and the words (Y &lt;&lt;
    /// +0x108C) | (U or V &lt;&lt; +0x1090); +0x1084 cleared. No FLDCW: FISTP rounds to nearest. Always 0.</summary>
    public int Flush()
    {
        if (Dirty == 0 || Allocated == 0) return 0;
        var bits = Bits.Span;
        int p = unchecked(SlicePitch * (int)CacheFront + Pitch * (int)CacheTop + (int)CacheLeft * 2 + BitsOffset);
        int o = 0;
        int luma = (int)(LumaShift & 0x1F);
        int chroma = (int)(ChromaShift & 0x1F);
        for (uint x = CacheLeft; x < CacheRight; x += 2)
        {
            float y1 = (Cache[o + 4] * RToY + Cache[o + 6] * BToY) + Cache[o + 5] * GToY;
            float u = (Cache[o + 2] * Scale112 - Cache[o + 1] * GToU) - Cache[o] * RToU;
            float v = Cache[o] * Scale112 - (Cache[o + 1] * GToV + Cache[o + 2] * BToV);
            float y0 = ((Cache[o] * RToY + Cache[o + 1] * GToY) + Cache[o + 2] * BToY) + Half;
            int iy0 = unchecked(FistpNearest(y0) + 0x10);
            y1 = y1 + Half;
            int iy1 = unchecked(FistpNearest(y1) + 0x10);
            u = u + Half;
            int iu = unchecked(FistpNearest(u) + 0x80);
            v = v + Half;
            int iv = unchecked(FistpNearest(v) + 0x80);
            iy0 = iy0 < 0 ? 0 : iy0 > 0xFF ? 0xFF : iy0;
            iy1 = iy1 < 0 ? 0 : iy1 > 0xFF ? 0xFF : iy1;
            iu = iu < 0 ? 0 : iu > 0xFF ? 0xFF : iu;
            iv = iv < 0 ? 0 : iv > 0xFF ? 0xFF : iv;
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(bits[p..], unchecked((ushort)((iy0 << luma) | (iu << chroma))));
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(bits[(p + 2)..], unchecked((ushort)((iy1 << luma) | (iv << chroma))));
            p += 4;
            o += 8;
        }
        Dirty = 0;
        return 0;
    }

    /// <summary>FISTP dword under the default control word (round to nearest even); out of the int range the integer
    /// indefinite.</summary>
    internal static int FistpNearest(float value)
    {
        double r = Math.Round((double)value, MidpointRounding.ToEven);
        return double.IsNaN(r) || r >= 2147483648.0 || r < -2147483648.0 ? int.MinValue : (int)r;
    }
}

/// <summary>The DXT1..DXT5 codecs (D3DFMT 0x31545844..0x35545844): a 0x10A8 codec built by 008F4300(block) (which
/// sets the interim vtable 00B0D340), then given by 008F5164 the vtable 00B0D46C / 00B0D478 / 00B0D484 / 00B0D490 /
/// 00B0D49C; all five hold 008F57EE (destructor), 008F4AEB (read), 008F4A28 (write), 008F580F. Rows go through a cache
/// of one row of 4x4 blocks over the box's block columns, loaded by 008F4744 and written back by the flush 008F4417.</summary>
public unsafe struct EnbD3DXDxtCodec
{
    /// <summary>+0x00..+0x1060: the base codec.</summary>
    public EnbD3DXCodec Base;
    private readonly EnbD3DXBits Bits => Base.Bits;
    private readonly int BitsOffset => Base.BitsOffset;
    private readonly uint Format => Base.Format;
    private readonly int Pitch => Base.Pitch;
    private readonly int SlicePitch => Base.SlicePitch;
    private readonly int Left => Base.Left;
    private readonly int Top => Base.Top;
    private readonly int Right => Base.Right;
    private readonly int Front => Base.Front;
    private readonly uint Width => Base.Width;
    private readonly uint HasColorKey => Base.HasColorKey;

    /// <summary>00B0D46C / 00B0D478 / 00B0D484 / 00B0D490 / 00B0D49C: the same functions in all five.</summary>
    public static readonly EnbD3DXCodecVt* Table = EnbD3DXCodec.MakeTable(typeof(EnbD3DXDxtCodec), &Delete, &Read, &Write);

    private static void Read(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at) => ((EnbD3DXDxtCodec*)self)->ReadRow(y, z, buffer, at);
    private static void Write(EnbD3DXCodec* self, uint y, uint z, Span<float> buffer, int at) => ((EnbD3DXDxtCodec*)self)->WriteRow(y, z, buffer, at);

    /// <summary>E_OUTOFMEMORY.</summary>
    private const int OutOfMemory = unchecked((int)0x8007000E);

    /// <summary>+0x1064..+0x1070: the four cached rows, +0x108C float4 pixels each (AllocateMemory(+0x108C &lt;&lt; 4)).</summary>
    public CachedRows Rows;
    /// <summary>The four pointers.</summary>
    public struct CachedRows
    {
        private fixed ulong _rows[4];
        public float* this[uint row]
        {
            readonly get => (float*)_rows[row];
            set => _rows[row] = (ulong)value;
        }
    }
    /// <summary>+0x1074: the box's left rounded down to a block (left &amp; ~3).</summary>
    public uint CacheLeft;
    /// <summary>+0x1078 / +0x1080: the cached block row's first row and one past its last.</summary>
    public uint CacheTop, CacheBottom;
    /// <summary>+0x107C: the box's right rounded up to a block ((right + 3) &amp; ~3).</summary>
    public uint CacheRight;
    /// <summary>+0x1084 / +0x1088: the cached slice and one past it.</summary>
    public uint CacheFront, CacheBack;
    /// <summary>+0x108C: +0x107C - +0x1074, the cached pixels per row.</summary>
    public uint CacheWidth;
    /// <summary>+0x1090: the cache holds written pixels not yet flushed.</summary>
    public uint Dirty;
    /// <summary>+0x1094: the four row buffers were allocated.</summary>
    public uint Allocated;
    /// <summary>+0x1098: the surface (pixel block +0x18 / +0x1C) is 1 or 2 pixels wide or high.</summary>
    public uint SmallSurface;
    /// <summary>+0x109C / +0x10A0: the last column / row used in a block: 0 for a surface 1 wide / high, 1 for 2, else 3.</summary>
    public uint LastColumn, LastRow;
    /// <summary>+0x10A4: the highest block row loaded so far; a write to a block row below it decodes it first.</summary>
    public uint Highest;

    /// <summary>008F4300(this, block): 008F1E74(block, 0, 1) (no per-pixel bits, so the box stays absolute), the block's
    /// +0x18 / +0x1C into +0x109C / +0x10A0 and +0x1098, the block columns of the box, and four rows of +0x108C float4
    /// pixels (a failed AllocateMemory clears +0x1094).</summary>
    internal static EnbD3DXDxtCodec* Make(in EnbD3DXPixelBlock block, EnbD3DXBits bits)
    {
        var codec = EnbRetailHeap.AllocateMemory<EnbD3DXDxtCodec>();
        try { codec->Construct(block, bits); }
        catch { EnbRetailHeap.FreeMemory(codec); throw; }
        codec->Base.Vt = Table;
        return codec;
    }

    private void Construct(in EnbD3DXPixelBlock block, EnbD3DXBits bits)
    {
        Base.Construct(block, bits, 0, 1);
        SmallSurface = 0;
        int width = block.SurfaceRight;
        if (width == 1)
        {
            LastColumn = 0;
            SmallSurface = 1;
        }
        else if (width == 2)
        {
            LastColumn = 1;
            SmallSurface = 1;
        }
        else LastColumn = 3;
        int height = block.SurfaceBottom;
        if (height == 1)
        {
            LastRow = 0;
            SmallSurface = 1;
        }
        else if (height == 2)
        {
            LastRow = 1;
            SmallSurface = 1;
        }
        else LastRow = 3;
        uint right = unchecked((uint)Right + 3) & 0xFFFFFFFC;
        CacheRight = right;
        Allocated = 1;
        CacheLeft = unchecked((uint)Left) & 0xFFFFFFFC;
        CacheTop = 0;
        CacheFront = 0;
        CacheBottom = 0;
        CacheBack = 0;
        Highest = 0;
        CacheWidth = unchecked(right - CacheLeft);
        Dirty = 0;
        for (uint i = 0; i < 4; i++) Rows[i] = (float*)EnbRetailHeap.AllocateMemory(unchecked(CacheWidth << 4));
    }

    /// <summary>vt+0 008F57EE / 008F580F / 008F5830 / 008F5851 / 008F5872 (008F5790 for the interim vtable): 008F5068 sets
    /// the interim vtable 00B0D340, flushes (008F4417: dirty blocks are encoded into the bits), frees the four rows and
    /// runs 008F1A65; the memory is freed when flags &amp; 1.</summary>
    private static EnbD3DXCodec* Delete(EnbD3DXCodec* codec, uint flags)
    {
        var self = (EnbD3DXDxtCodec*)codec;
        try { self->Flush(); }
        finally
        {
            for (uint i = 0; i < 4; i++) EnbRetailHeap.FreeMemory(self->Rows[i]);
            EnbD3DXCodec.Delete(codec, flags);
        }
        return codec;
    }

    // A cached row from the box's left on.
    private Span<float> CachedRow(uint row) => new Span<float>(Rows[row], (int)CacheWidth * 4)[((int)unchecked((uint)Left - CacheLeft) * 4)..];

    /// <summary>008F4AEB: row y + top of slice z + front through 008F4744(.., 1); when it succeeds the Width float4
    /// pixels from the cached row at (left - +0x1074) copied out, then 008F2079 when there is a colour key.</summary>
    private void ReadRow(uint y, uint z, Span<float> buffer, int at)
    {
        uint row = unchecked(y + (uint)Top);
        if (LoadBlockRow(row, unchecked(z + (uint)Front), 1) >= 0)
        {
            CachedRow(unchecked(row - CacheTop))[..((int)(Width & 0xFFFFFFF) * 4)].CopyTo(buffer[at..]);
            if (HasColorKey != 0) Base.ApplyColorKey(buffer, at);
        }
    }

    /// <summary>008F4A28: row y + top of slice z + front through 008F4744(.., +0x108C != Width: the block row is decoded
    /// first unless the row covers the whole cache); when it succeeds the Width float4 pixels copied into the cached row
    /// and +0x1090 set. Encoding happens in the flush.</summary>
    private void WriteRow(uint y, uint z, Span<float> buffer, int at)
    {
        uint row = unchecked(y + (uint)Top);
        if (LoadBlockRow(row, unchecked(z + (uint)Front), CacheWidth != Width ? 1 : 0) >= 0)
        {
            buffer.Slice(at, (int)(Width & 0xFFFFFFF) * 4).CopyTo(CachedRow(unchecked(row - CacheTop)));
            Dirty = 1;
        }
    }

    /// <summary>008F4417: with +0x1090 and +0x1094 set, each block column from +0x1074 to +0x107C: under the chop word
    /// (008F1E32 / 008F1E64) its 16 pixels packed as A8R8G8B8 dwords, each channel fistp(c * 255 + 0.5) stored through a
    /// float (DXT2 / DXT4: r, g, b times a first), packed ((a &lt;&lt; 8 | r) &lt;&lt; 8 | g) &lt;&lt; 8 | b unmasked;
    /// with +0x1098 each pixel (x, y) taken from (x &amp; +0x109C, y &amp; +0x10A0); then encoded into the bits of the
    /// cached block row (DXT1 008FB7A6, DXT2 / DXT3 008FC2D6, DXT4 / DXT5 008FC32F); +0x1090 cleared. Always 0.</summary>
    public int Flush()
    {
        if (Dirty == 0 || Allocated == 0) return 0;
        bool premultiplied = Format == 0x32545844 || Format == 0x34545844;
        Span<uint> block = stackalloc uint[16];
        var bits = Bits.Span;
        for (uint x = CacheLeft; x < CacheRight; x += 4)
        {
            int p = 0;
            for (int r = 0; r < 4; r++)
            {
                var src = Rows[(uint)r];
                int o = (int)unchecked(x - CacheLeft) * 4;
                for (int c = 0; c < 4; c++)
                {
                    int red, green, blue, alpha;
                    if (premultiplied)
                    {
                        red = EnbD3DXCodec.Chop(src[o] * src[o + 3] * EnbD3DXCodecConstants.Scale255 + Half);
                        green = EnbD3DXCodec.Chop(src[o + 1] * src[o + 3] * EnbD3DXCodecConstants.Scale255 + Half);
                        blue = EnbD3DXCodec.Chop(src[o + 3] * src[o + 2] * EnbD3DXCodecConstants.Scale255 + Half);
                    }
                    else
                    {
                        red = EnbD3DXCodec.Chop(src[o] * EnbD3DXCodecConstants.Scale255 + Half);
                        green = EnbD3DXCodec.Chop(src[o + 1] * EnbD3DXCodecConstants.Scale255 + Half);
                        blue = EnbD3DXCodec.Chop(src[o + 2] * EnbD3DXCodecConstants.Scale255 + Half);
                    }
                    alpha = EnbD3DXCodec.Chop(src[o + 3] * EnbD3DXCodecConstants.Scale255 + Half);
                    block[p] = unchecked((uint)((((alpha << 8) | red) << 8 | green) << 8 | blue));
                    p++;
                    o += 4;
                }
            }
            if (SmallSurface != 0)
            {
                for (uint y = 0; y < 4; y++)
                    for (uint c = 0; c < 4; c++)
                        block[(int)(y * 4 + c)] = block[(int)((LastColumn & c) + (LastRow & y) * 4)];
            }
            int rowAt = unchecked((int)((CacheTop >> 2) * (uint)Pitch + CacheFront * (uint)SlicePitch) + BitsOffset);
            uint format = Format;
            if (format == 0x31545844) EncodeDxt1(block, bits[unchecked(rowAt + (int)(x >> 2) * 8)..]);
            else if (format == 0x32545844 || format == 0x33545844) EncodeDxt3(block, bits[unchecked(rowAt + (int)(x >> 2) * 0x10)..]);
            else if (format == 0x34545844 || format == 0x35545844) EncodeDxt5(block, bits[unchecked(rowAt + (int)(x >> 2) * 0x10)..]);
        }
        Dirty = 0;
        return 0;
    }

    /// <summary>DAT_00B0C9DC.</summary>
    private const float Half = 0.5f;

    /// <summary>__ftol (00A264EC): truncation to a 64-bit integer; NaN gives the integer indefinite (low dword 0).</summary>
    internal static long Ftol(float value) => float.IsNaN(value) || value >= 9.2233720368547758E18f || value < -9.2233720368547758E18f ? long.MinValue : (long)value;

    /// <summary>008FB835(out, bytes): out[k] = (byte k * weight k) * 1/255 for b, g, r.</summary>
    internal static void Expand(ReadOnlySpan<byte> bytes, Span<float> into)
    {
        var w = EnbD3DXDxtTables.Installed.Weights;
        for (int k = 0; k < 3; k++) into[k] = (float)(int)bytes[k] * w[k] * EnbD3DXCodec.Inv255;
    }

    /// <summary>008FB867(in, bytes): byte k = ftol((in[k] / weight k) * 255), its low byte.</summary>
    internal static void Shrink(ReadOnlySpan<float> from, Span<byte> into)
    {
        var w = EnbD3DXDxtTables.Installed.Weights;
        for (int k = 0; k < 3; k++) into[k] = unchecked((byte)Ftol(from[k] / w[k] * EnbD3DXCodecConstants.Scale255));
    }

    /// <summary>008FB89C(bytes): ((r &gt;&gt; 3) &lt;&lt; 6 | g &gt;&gt; 2) &lt;&lt; 5 | b &gt;&gt; 3.</summary>
    internal static ushort Pack565(ReadOnlySpan<byte> bytes)
        => unchecked((ushort)((((bytes[2] >> 3) << 6) | (bytes[1] >> 2)) << 5 | (bytes[0] >> 3)));

    /// <summary>008FB919(in, out): the square of the symmetric 3x3 matrix whose upper triangle sits at 0, 1, 2, 4, 5, 8
    /// (row stride 3), in the asm's sum order; out[3], out[6], out[7] are not written.</summary>
    internal static void Square(ReadOnlySpan<float> m, Span<float> o)
    {
        o[0] = m[0] * m[0] + m[1] * m[1] + m[2] * m[2];
        o[1] = (m[4] + m[0]) * m[1] + m[5] * m[2];
        o[2] = (m[8] + m[0]) * m[2] + m[5] * m[1];
        o[4] = m[5] * m[5] + m[4] * m[4] + m[1] * m[1];
        o[5] = (m[8] + m[4]) * m[5] + m[2] * m[1];
        o[8] = m[8] * m[8] + m[5] * m[5] + m[2] * m[2];
    }

    /// <summary>008FBA43(a, b): per channel k, the segment a..b clipped at 0 and at weight k: where exactly one end is
    /// below 0, f = -(a / (b - a)) moves a (a &lt; 0) or, with f - 1, b along b - a (channels 2, 1, 0); then likewise
    /// where exactly one end is above the weight, f = (w - a) / (b - a).</summary>
    internal static void Clip(Span<float> a, Span<float> b)
    {
        var w = EnbD3DXDxtTables.Installed.Weights;
        for (int k = 0; k < 3; k++)
        {
            if (a[k] < 0f != b[k] < 0f)
            {
                float f = -(a[k] / (b[k] - a[k]));
                Span<float> target = a;
                if (!(a[k] < 0f))
                {
                    f = f - 1f;
                    target = b;
                }
                target[2] = (b[2] - a[2]) * f + target[2];
                target[1] = (b[1] - a[1]) * f + target[1];
                target[0] = (b[0] - a[0]) * f + target[0];
            }
            float wk = w[k];
            if (a[k] > wk != b[k] > wk)
            {
                float f = (wk - a[k]) / (b[k] - a[k]);
                Span<float> target = a;
                if (!(a[k] > wk))
                {
                    f = f - 1f;
                    target = b;
                }
                target[2] = (b[2] - a[2]) * f + target[2];
                target[1] = (b[1] - a[1]) * f + target[1];
                target[0] = (b[0] - a[0]) * f + target[0];
            }
        }
    }

    /// <summary>008FB9B8(a, b, count) on the block: words 0 / 1 from a / b (008FB867, 008FB89C), swapped when (word 1 &lt;
    /// word 0) differs from count == 16; a / b re-expanded from the words (008FB8CC, 008FB835).</summary>
    internal static void Quantize(Span<float> a, Span<float> b, int count, Span<byte> dest)
    {
        Span<byte> bytes = stackalloc byte[4];
        Shrink(a, bytes);
        ushort w0 = Pack565(bytes);
        Shrink(b, bytes);
        ushort w1 = Pack565(bytes);
        if (w1 < w0 != (count == 0x10))
        {
            (w0, w1) = (w1, w0);
        }
        BinaryPrimitives.WriteUInt16LittleEndian(dest, w0);
        BinaryPrimitives.WriteUInt16LittleEndian(dest[2..], w1);
        Expand565(w0, bytes);
        Expand(bytes, a);
        Expand565(w1, bytes);
        Expand(bytes, b);
    }

    /// <summary>008FBB75(mask) on the block: both words the colour (008FB89C) of the last pixel in the mask (pixel 0
    /// when the mask is 0xFFFF), every pixel outside the mask index 3.</summary>
    internal static void Single(ReadOnlySpan<uint> pixels, Span<byte> dest, uint mask)
    {
        Span<byte> bytes = stackalloc byte[4];
        uint last = pixels[0];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, last);
        ushort w = Pack565(bytes);
        BinaryPrimitives.WriteUInt16LittleEndian(dest[2..], w);
        BinaryPrimitives.WriteUInt16LittleEndian(dest, w);
        uint indices = 0;
        if ((ushort)mask != 0xFFFF)
        {
            uint three = 3, bit = 1;
            for (int i = 0; i < 0x10; i++)
            {
                if ((ushort)(bit & mask) == 0) indices |= three;
                else last = pixels[i];
                bit <<= 1;
                three <<= 2;
            }
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, last);
            w = Pack565(bytes);
            BinaryPrimitives.WriteUInt16LittleEndian(dest, w);
            BinaryPrimitives.WriteUInt16LittleEndian(dest[2..], w);
        }
        BinaryPrimitives.WriteUInt32LittleEndian(dest[4..], indices);
    }

    /// <summary>008FBBD6(pixels, block, lo, hi): the colour block of 16 A8R8G8B8 pixels; a pixel whose r, g and b all lie
    /// in lo..hi (bytewise) is keyed out (index 3). No pixel left: words 0 / 0xFFFF, indices all 3. All 16 of one colour:
    /// 008FBB75. Else the principal axis of the weighted (008FB835) colours of the kept pixels (mean, covariance, nine
    /// rounds of squaring the matrix twice and scaling its trace to 3, the column of the largest diagonal), the end points
    /// at the extreme projections, clipped (008FBA43) and quantised (008FB9B8), and each kept pixel's index from its
    /// projection onto the quantised segment (four steps 00BB8434 when all 16 are kept, else three steps 00BB8444).
    /// Zero trace, zero axis, or a zero segment with all 16 kept: 008FBB75. Float order from the raw.</summary>
    internal static void CompressColor(Span<uint> pixels, Span<byte> dest, uint lo, uint hi)
    {
        uint mask = 0;
        int count = 0;
        for (int i = 15; i >= 0; i--)
        {
            mask <<= 1;
            uint p = pixels[i];
            byte r = (byte)(p >> 16), g = (byte)(p >> 8), b = (byte)p;
            if ((byte)(lo >> 16) > r || r > (byte)(hi >> 16) || (byte)(lo >> 8) > g || g > (byte)(hi >> 8) || (byte)lo > b || b > (byte)hi)
            {
                mask |= 1;
                count++;
            }
            else mask &= 0xFFFE;
        }
        if (count == 0)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(dest, 0);
            BinaryPrimitives.WriteUInt16LittleEndian(dest[2..], 0xFFFF);
            BinaryPrimitives.WriteUInt32LittleEndian(dest[4..], 0xFFFFFFFF);
            return;
        }
        bool same = true;
        for (int i = 1; i < 0x10; i++)
        {
            if (same && (pixels[i] & 0xFFFFFF) != (pixels[i - 1] & 0xFFFFFF)) same = false;
        }
        if (same)
        {
            Single(pixels, dest, mask);
            return;
        }
        var tables = EnbD3DXDxtTables.Installed;
        Span<float> pts = stackalloc float[0x40];
        Span<byte> bytes = stackalloc byte[4];
        for (int i = 0; i < 0x10; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, pixels[i]);
            Expand(bytes, pts[(i * 4)..]);
        }
        float inv = 1f / (float)count;
        Span<float> mean = stackalloc float[3];
        for (int k = 0; k < 3; k++)
        {
            mean[k] = 0f;
            for (int i = 0; i < 0x10; i++)
                if ((ushort)((1u << i) & mask) != 0) mean[k] = pts[i * 4 + k] + mean[k];
            mean[k] = inv * mean[k];
        }
        for (int k = 0; k < 3; k++)
            for (int i = 0; i < 0x10; i++)
                pts[i * 4 + k] = pts[i * 4 + k] - mean[k];
        Span<float> m = stackalloc float[9];
        Span<float> t = stackalloc float[9];
        for (int r = 0; r < 3; r++)
        {
            for (int j = 0; j < 3 - r; j++)
            {
                float acc = 0f;
                for (int i = 0; i < 0x10; i++)
                    if ((ushort)((1u << i) & mask) != 0) acc = pts[i * 4 + r + j] * pts[i * 4 + r] + acc;
                m[r * 4 + j] = acc;
            }
        }
        for (int round = 0; round < 9; round++)
        {
            Square(m, t);
            Square(t, m);
            float trace = m[8] + m[4] + m[0];
            if (trace == 0f)
            {
                Single(pixels, dest, mask);
                return;
            }
            float s = 3f / trace;
            for (int r = 0; r < 3; r++)
                for (int j = 0; j < 3 - r; j++)
                    m[r * 4 + j] = s * m[r * 4 + j];
        }
        m[3] = m[1];
        m[6] = m[2];
        m[7] = m[5];
        // With no diagonal above 0 retail indexes the matrix with the block pointer (a wild read); -1 faults here.
        int column = -1;
        float max = 0f;
        for (int d = 0; d < 3; d++)
        {
            if (max < m[d * 4])
            {
                max = m[d * 4];
                column = d;
            }
        }
        float scale = 1f / MathF.Sqrt(max);
        Span<float> axis = stackalloc float[3];
        for (int c = 0; c < 3; c++) axis[c] = scale * m[column + c * 3];
        float norm = 0f;
        for (int c = 0; c < 3; c++) norm = norm + axis[c] * axis[c];
        if (norm == 0f)
        {
            Single(pixels, dest, mask);
            return;
        }
        float low = BitConverter.Int32BitsToSingle(0x47C34F80);   // 99999
        float high = BitConverter.Int32BitsToSingle(unchecked((int)0xC7C34F80));  // -99999
        for (int i = 0; i < 0x10; i++)
        {
            if ((ushort)((1u << i) & mask) == 0) continue;
            float dot = 0f;
            for (int c = 0; c < 3; c++) dot = dot + axis[c] * pts[i * 4 + c];
            float u = dot / norm;
            if (u < low) low = u;
            if (u > high) high = u;
        }
        Span<float> a = stackalloc float[3];
        Span<float> b2 = stackalloc float[3];
        for (int c = 0; c < 3; c++)
        {
            a[c] = low * axis[c] + mean[c];
            b2[c] = high * axis[c] + mean[c];
        }
        Clip(a, b2);
        Quantize(a, b2, count, dest);
        float length = 0f;
        for (int c = 0; c < 3; c++)
        {
            float d = b2[c] - a[c];
            length = length + d * d;
        }
        if (length == 0f && count == 0x10)
        {
            Single(pixels, dest, mask);
            return;
        }
        uint indices = BinaryPrimitives.ReadUInt32LittleEndian(dest[4..]);
        uint pixelBit = 0x8000;
        for (int i = 15; i >= 0; i--)
        {
            if ((ushort)(pixelBit & mask) == 0) indices = indices << 2 | 3;
            else
            {
                float acc = 0f;
                for (int c = 0; c < 3; c++)
                {
                    float v = mean[c] + pts[i * 4 + c];
                    pts[i * 4 + c] = v;
                    acc = acc + (b2[c] - a[c]) * (v - a[c]);
                }
                float u = acc / length;
                if (count == 0x10)
                {
                    u = u * 4f;
                    if (u < 0f) u = 0f;
                    else if (u >= 4f) u = 3f;
                    indices = indices << 2 | tables.Steps4[(int)Ftol(u)];
                }
                else
                {
                    u = u * 3f;
                    if (u < 0f) u = 0f;
                    else if (u >= 3f) u = 2f;
                    indices = indices << 2 | tables.Steps3[(int)Ftol(u)];
                }
            }
            pixelBit >>= 1;
        }
        BinaryPrimitives.WriteUInt32LittleEndian(dest[4..], indices);
    }

    /// <summary>008FC2A4(pixels, block): 008FBBD6 with the empty key range lo 0xFFFFFF, hi 0 (every pixel kept).</summary>
    internal static void CompressOpaque(Span<uint> pixels, Span<byte> dest) => CompressColor(pixels, dest, 0x00FFFFFF, 0);

    /// <summary>008FB7A6(pixels, block): all 16 alphas &gt;= 0x80: 008FC2A4; else the least key k no opaque pixel's
    /// colour equals, every pixel with alpha &lt; 0x80 set to k, and 008FBBD6(pixels, block, k, k).</summary>
    internal static void EncodeDxt1(Span<uint> pixels, Span<byte> dest)
    {
        int i = 0;
        while (i < 0x10 && (int)pixels[i] < 0) i++;
        if (i == 0x10)
        {
            CompressOpaque(pixels, dest);
            return;
        }
        uint key = 0;
        while (true)
        {
            int j = 0;
            for (; j < 0x10; j++)
                if ((int)pixels[j] < 0 && (pixels[j] & 0xFFFFFF) == key) break;
            if (j == 0x10) break;
            key++;
        }
        for (int j = 0; j < 0x10; j++)
            if ((int)pixels[j] >= 0) pixels[j] = key;
        CompressColor(pixels, dest, key, key);
    }

    /// <summary>008FC2D6(pixels, block): word r of the alpha block the top nibbles of row r's alphas (pixel 0 lowest),
    /// then 008FC2A4 on the colour block at +8.</summary>
    internal static void EncodeDxt3(Span<uint> pixels, Span<byte> dest)
    {
        for (int r = 0; r < 4; r++)
        {
            ushort w = BinaryPrimitives.ReadUInt16LittleEndian(dest[(r * 2)..]);
            for (int k = 3; k >= 0; k--)
            {
                w = unchecked((ushort)(w << 4));
                w = (ushort)((pixels[r * 4 + k] >> 28) | w);
            }
            BinaryPrimitives.WriteUInt16LittleEndian(dest[(r * 2)..], w);
        }
        CompressOpaque(pixels, dest[8..]);
    }

    /// <summary>008FC32F(pixels, block): a0 / a1 the largest / least alpha (eight-step mode), or, when those are 0xFF and 0
    /// and the least alpha above 0 is below the largest under 0xFF, those two (six-step mode, 0 and 0xFF as indices 6 /
    /// 7); equal ends give zero indices; else each index from q = ((a0 - alpha) * steps + (range &gt;&gt; 1)) / range
    /// (range = a0 - a1, signed): q &gt;= steps 1, q &gt; 0 q + 1, else 0, packed from pixel 15 down into the two 24-bit
    /// groups; then 008FC2A4 on the colour block at +8.</summary>
    internal static void EncodeDxt5(Span<uint> pixels, Span<byte> dest)
    {
        byte max = (byte)(pixels[0] >> 24), min = max;
        for (int i = 1; i < 0x10; i++)
        {
            byte v = (byte)(pixels[i] >> 24);
            if (v > max) max = v;
            if (v < min) min = v;
        }
        bool six = false;
        if (max == 0xFF && min == 0)
        {
            for (int i = 0; i < 0x10; i++)
            {
                byte v = (byte)(pixels[i] >> 24);
                if (v < max && v != 0) max = v;
                if (v > min && v != 0xFF) min = v;
            }
            if (max < min) six = true;
            else
            {
                max = 0xFF;
                min = 0;
            }
        }
        dest[0] = max;
        dest[1] = min;
        if (max == min)
        {
            dest[7] = 0;
            dest[6] = 0;
            dest[5] = 0;
            dest[4] = 0;
            dest[3] = 0;
            dest[2] = 0;
        }
        else
        {
            int top = max;
            int range = top - min;
            int half = range >> 1;
            int steps = six ? 5 : 7;
            uint acc = 0;
            for (int i = 15; i >= 0; i--)
            {
                acc <<= 3;
                byte alpha = (byte)(pixels[i] >> 24);
                if (six && alpha == 0) acc |= 6;
                else if (six && alpha == 0xFF) acc |= 7;
                else
                {
                    int q = ((top - alpha) * steps + half) / range;
                    if (q >= steps) acc |= 1;
                    else if (q > 0) acc |= unchecked((uint)(q + 1));
                }
                if ((i & 7) == 0)
                {
                    int at = i == 8 ? 5 : 2;
                    dest[at] = (byte)acc;
                    dest[at + 1] = (byte)(acc >> 8);
                    dest[at + 2] = (byte)(acc >> 16);
                    acc >>= 16;
                }
            }
        }
        CompressOpaque(pixels, dest[8..]);
    }

    /// <summary>008F4744(this, y, z, read): E_OUTOFMEMORY without +0x1094; when (y, z) is outside the cached block row:
    /// the flush (its failure returned), the block row of y in slice z made current, and, when that block row is below
    /// +0x10A4 or (+0x10A4 raised to it) read is set, every block column from +0x1074 to +0x107C decoded (DXT1 008FB80F,
    /// DXT2 / DXT3 008FC156, DXT4 / DXT5 008FC1A4) into the four rows as float4 times 1/255, DXT2 / DXT4 un-premultiplied
    /// (a = 0: r, g, b = 0; a &lt; 1: each c = c &lt; a ? c / a : 1); 0.</summary>
    public int LoadBlockRow(uint y, uint z, int read)
    {
        if (Allocated == 0) return OutOfMemory;
        if (y < CacheTop || CacheBottom <= y || z < CacheFront || CacheBack <= z)
        {
            int hr = Flush();
            if (hr < 0) return hr;
            uint top = y & 0xFFFFFFFC;
            CacheBottom = top + 4;
            CacheBack = z + 1;
            CacheTop = top;
            CacheFront = z;
            bool decode;
            if (top < Highest) decode = true;
            else
            {
                Highest = top;
                decode = read != 0;
            }
            if (decode)
            {
                bool premultiplied = Format == 0x32545844 || Format == 0x34545844;
                var bits = Bits.Span;
                Span<uint> pixels = stackalloc uint[16];
                for (uint x = CacheLeft; x < CacheRight; x += 4)
                {
                    int rowAt = unchecked((int)((y >> 2) * (uint)Pitch + (uint)SlicePitch * z) + BitsOffset);
                    uint format = Format;
                    if (format == 0x31545844) DecodeDxt1(bits[unchecked(rowAt + (int)(x >> 2) * 8)..], pixels);
                    else if (format == 0x32545844 || format == 0x33545844) DecodeDxt3(bits[unchecked(rowAt + (int)(x >> 2) * 0x10)..], pixels);
                    else if (format == 0x34545844 || format == 0x35545844) DecodeDxt5(bits[unchecked(rowAt + (int)(x >> 2) * 0x10)..], pixels);
                    int p = 0;
                    for (int r = 0; r < 4; r++)
                    {
                        var dest = Rows[(uint)r];
                        int o = (int)unchecked(x - CacheLeft) * 4;
                        for (int c = 0; c < 4; c++)
                        {
                            uint v = pixels[p];
                            dest[o + 3] = (float)(int)(v >> 24) * EnbD3DXCodec.Inv255;
                            dest[o] = (float)(int)((v >> 16) & 0xFF) * EnbD3DXCodec.Inv255;
                            dest[o + 1] = (float)(int)((v >> 8) & 0xFF) * EnbD3DXCodec.Inv255;
                            dest[o + 2] = (float)(int)(v & 0xFF) * EnbD3DXCodec.Inv255;
                            if (premultiplied)
                            {
                                float a = dest[o + 3];
                                if (a == 0f)
                                {
                                    dest[o] = 0f;
                                    dest[o + 1] = 0f;
                                    dest[o + 2] = 0f;
                                }
                                else if (!(1f <= a))
                                {
                                    dest[o] = dest[o] < a ? dest[o] / a : 1f;
                                    dest[o + 1] = dest[o + 1] < a ? dest[o + 1] / a : 1f;
                                    dest[o + 2] = dest[o + 2] < a ? dest[o + 2] / a : 1f;
                                }
                            }
                            o += 4;
                            p++;
                        }
                    }
                }
            }
        }
        return 0;
    }

    /// <summary>008FB8CC: an R5G6B5 word as the bytes b, g, r with each field's top bits repeated below it (the fourth
    /// byte is left unset; 008FC06D sets it).</summary>
    internal static void Expand565(ushort v, Span<byte> into)
    {
        into[0] = unchecked((byte)((byte)(v << 3) | ((v & 0x1F) >> 2)));
        byte g = unchecked((byte)(v >> 5));
        into[1] = unchecked((byte)((byte)(g << 2) | ((g & 0x3F) >> 4)));
        byte hi = unchecked((byte)(v >> 8));
        into[2] = unchecked((byte)((hi & 0xF8) | (hi >> 5)));
    }

    /// <summary>008FC06D(colour block, 16 BGRA dwords): the two end colours (008FB8CC, alpha 0xFF); with word 0 above
    /// word 1 (unsigned) colour 2 = (c1 + 2 c0 + 1) / 3 and colour 3 = (c0 + 2 c1 + 1) / 3 per channel, alpha 0xFF; else
    /// colour 2 = (c0 + c1) / 2 (alpha 0xFF) and colour 3 = 0; each pixel takes the colour of its two index bits (the
    /// dword at +4, low bits first).</summary>
    internal static void DecodeColor(ReadOnlySpan<byte> block, Span<uint> pixels)
    {
        Span<byte> colors = stackalloc byte[16];
        ushort c0 = BinaryPrimitives.ReadUInt16LittleEndian(block);
        ushort c1 = BinaryPrimitives.ReadUInt16LittleEndian(block[2..]);
        Expand565(c0, colors);
        Expand565(c1, colors[4..]);
        colors[11] = 0xFF;
        colors[7] = 0xFF;
        colors[3] = 0xFF;
        if (c0 > c1)
        {
            for (int i = 0; i < 3; i++)
            {
                int a = colors[i], b = colors[4 + i];
                colors[8 + i] = unchecked((byte)((b + a * 2 + 1) / 3));
                colors[12 + i] = unchecked((byte)((a + b * 2 + 1) / 3));
            }
            colors[15] = 0xFF;
        }
        else
        {
            for (int i = 0; i < 3; i++)
            {
                colors[8 + i] = unchecked((byte)((colors[i] + colors[4 + i]) / 2));
                colors[12 + i] = 0;
            }
            colors[15] = 0;
        }
        uint indices = BinaryPrimitives.ReadUInt32LittleEndian(block[4..]);
        for (int i = 0; i < 16; i++)
        {
            pixels[i] = BinaryPrimitives.ReadUInt32LittleEndian(colors[(int)((indices & 3) * 4)..]);
            indices >>= 2;
        }
    }

    /// <summary>008FB80F: 008FC06D, then every pixel whose alpha is 0 becomes 0.</summary>
    internal static void DecodeDxt1(ReadOnlySpan<byte> block, Span<uint> pixels)
    {
        DecodeColor(block, pixels);
        for (int i = 0; i < 16; i++)
            if ((pixels[i] & 0xFF000000) == 0) pixels[i] = 0;
    }

    /// <summary>008FC156: 008FC06D on the colour block at +8, then each pixel's alpha the 4-bit field n of the four words
    /// at +0 (low bits first) as n | n &lt;&lt; 4.</summary>
    internal static void DecodeDxt3(ReadOnlySpan<byte> block, Span<uint> pixels)
    {
        DecodeColor(block[8..], pixels);
        int p = 0;
        for (int i = 0; i < 4; i++)
        {
            uint word = BinaryPrimitives.ReadUInt16LittleEndian(block[(i * 2)..]);
            for (int k = 0; k < 4; k++)
            {
                uint n = word & 0xF;
                word >>= 4;
                pixels[p] = (pixels[p] & 0x00FFFFFF) | (n | (n << 4)) << 24;
                p++;
            }
        }
    }

    /// <summary>008FC1A4: 008FC06D on the colour block at +8; the alpha table from a0 = byte 0, a1 = byte 1: with a0 &gt;
    /// a1 the six (6a0 + a1, 5a0 + 2a1, 4a0 + 3a1, 3a0 + 4a1, 2a0 + 5a1, a0 + 6a1) / 7, else the four (4a0 + a1, 3a0 + 2a1,
    /// 2a0 + 3a1, a0 + 4a1) / 5, 0 and 0xFF; each pixel's alpha the entry of its 3-bit index (two 24-bit groups at +2 and
    /// +5, low bits first).</summary>
    internal static void DecodeDxt5(ReadOnlySpan<byte> block, Span<uint> pixels)
    {
        DecodeColor(block[8..], pixels);
        Span<int> table = stackalloc int[8];
        int a0 = block[0], a1 = block[1];
        table[0] = a0;
        table[1] = a1;
        if (a0 > a1)
        {
            table[2] = (a0 * 6 + a1) / 7;
            table[3] = (a0 * 5 + a1 * 2) / 7;
            table[4] = (a1 * 3 + a0 * 4) / 7;
            table[5] = (a0 * 3 + a1 * 4) / 7;
            table[6] = (a1 * 5 + a0 * 2) / 7;
            table[7] = (a0 + a1 * 6) / 7;
        }
        else
        {
            table[7] = 0xFF;
            table[2] = (a1 + a0 * 4) / 5;
            table[3] = (a0 * 3 + a1 * 2) / 5;
            table[4] = (a1 * 3 + a0 * 2) / 5;
            table[5] = (a0 + a1 * 4) / 5;
            table[6] = 0;
        }
        uint bitsLeft = 0;
        for (int i = 0; i < 16; i++)
        {
            if ((i & 7) == 0)
            {
                int g = i == 0 ? 2 : 5;
                bitsLeft = (uint)(block[g + 2] << 16 | block[g + 1] << 8 | block[g]);
            }
            uint alpha = (uint)(byte)table[(int)(bitsLeft & 7)];
            bitsLeft >>= 3;
            pixels[i] = (pixels[i] & 0x00FFFFFF) | alpha << 24;
        }
    }
}

/// <summary>The statically linked D3DX8 surface loading and texture filtering: D3DXFilterTexture 008E4435,
/// D3DXLoadSurfaceFromSurface 008E41E3, D3DXLoadSurfaceFromMemory 008E3B36, the blit 008EC251 and its filters, and the
/// codec factory 008F5164.</summary>
public static unsafe class EnbD3DXSurface
{
    /// <summary>E_FAIL.</summary>
    public const int Fail = unchecked((int)0x80004005);

    /// <summary>D3DFMT DXT1..DXT5, UYVY and YUY2: 008E41E3 / 008E3B36 lock these whole.</summary>
    internal static bool LockedWhole(uint format)
        => format is 0x31545844 or 0x32545844 or 0x32595559 or 0x33545844 or 0x34545844 or 0x35545844 or 0x59565955;

    /// <summary>008F5164: the codec of the block's format, a 0x1064 codec through 008F1E74(block, bits, kind) and its vtable for
    /// 0x14..0x1E, 0x28, 0x29, 0x32..0x34 and 0x3C..0x41; a format 008F5164 does not know gives no codec (null); DXT1..DXT5 a
    /// 0x10A8 codec through 008F4300; UYVY / YUY2 a 0x1094 codec through 008F3C84.</summary> <param name="block">The pixel
    /// block; its Bits are not read.</param> <param name="bits">The block's bits, held in place.</param>
    public static EnbD3DXCodec* CreateCodec(in EnbD3DXPixelBlock block, EnbD3DXBits bits)
    {
        switch (block.Format)
        {
            case 0x32: return EnbD3DXCodec.Make(block, bits, 8, 1, EnbD3DXL8Codec.Table);
            case 0x15: return EnbD3DXCodec.Make(block, bits, 0x20, 1, EnbD3DXA8R8G8B8Codec.Table);
            case 0x14: return EnbD3DXCodec.Make(block, bits, 0x18, 1, EnbD3DXR8G8B8Codec.Table);
            case 0x17: return EnbD3DXCodec.Make(block, bits, 0x10, 1, EnbD3DXR5G6B5Codec.Table);
            case 0x16: return EnbD3DXCodec.Make(block, bits, 0x20, 1, EnbD3DXX8R8G8B8Codec.Table);
            case 0x18: return EnbD3DXCodec.Make(block, bits, 0x10, 1, EnbD3DXX1R5G5B5Codec.Table);
            case 0x19: return EnbD3DXCodec.Make(block, bits, 0x10, 1, EnbD3DXA1R5G5B5Codec.Table);
            case 0x1A: return EnbD3DXCodec.Make(block, bits, 0x10, 1, EnbD3DXA4R4G4B4Codec.Table);
            case 0x1B: return EnbD3DXCodec.Make(block, bits, 8, 1, EnbD3DXR3G3B2Codec.Table);
            case 0x1C: return EnbD3DXCodec.Make(block, bits, 8, 1, EnbD3DXA8Codec.Table);
            case 0x1D: return EnbD3DXCodec.Make(block, bits, 0x10, 1, EnbD3DXA8R3G3B2Codec.Table);
            case 0x1E: return EnbD3DXCodec.Make(block, bits, 0x10, 1, EnbD3DXX4R4G4B4Codec.Table);
            case 0x28: return EnbD3DXCodec.Make(block, bits, 0x10, 2, EnbD3DXA8P8Codec.Table);
            case 0x29: return EnbD3DXCodec.Make(block, bits, 8, 2, EnbD3DXP8Codec.Table);
            case 0x33: return EnbD3DXCodec.Make(block, bits, 0x10, 1, EnbD3DXA8L8Codec.Table);
            case 0x34: return EnbD3DXCodec.Make(block, bits, 8, 1, EnbD3DXA4L4Codec.Table);
            case 0x3C: return EnbD3DXCodec.Make(block, bits, 0x10, 3, EnbD3DXV8U8Codec.Table);
            case 0x3D: return EnbD3DXCodec.Make(block, bits, 0x10, 3, EnbD3DXL6V5U5Codec.Table);
            case 0x3E: return EnbD3DXCodec.Make(block, bits, 0x20, 3, EnbD3DXX8L8V8U8Codec.Table);
            case 0x3F: return EnbD3DXCodec.Make(block, bits, 0x20, 3, EnbD3DXQ8W8V8U8Codec.Table);
            case 0x40: return EnbD3DXCodec.Make(block, bits, 0x20, 3, EnbD3DXV16U16Codec.Table);
            case 0x41: return EnbD3DXCodec.Make(block, bits, 0x20, 3, EnbD3DXW11V11U10Codec.Table);
            case 0x31545844 or 0x32545844 or 0x33545844 or 0x34545844 or 0x35545844: return (EnbD3DXCodec*)EnbD3DXDxtCodec.Make(block, bits);
            case 0x59565955 or 0x32595559: return (EnbD3DXCodec*)EnbD3DXYuvCodec.Make(block, bits);
            default: return null;
        }
    }

    /// <summary>008E4435 D3DXFilterTexture(texture, palette, srcLevel, filter): filter -1 becomes 5 (box), or 2 (point)
    /// when level 0's format kind (008E36B0, desc vt+0x38) is 3; srcLevel -1 is 0; each level from srcLevel + 1 below
    /// vt+0x34 is loaded by 008E41E3(level, palette, null, source, palette, null, filter, 0) from the previous level when
    /// filter &amp; 0xFF is 2 or 5, else from srcLevel; surfaces (vt+0x3C) are released (vt+8) as the asm does.</summary>
    public static int FilterTexture(IEnbDX8Texture? texture, byte[]? palette, uint srcLevel, uint filter)
    {
        if (texture == null) return EnbD3DX.InvalidCall;
        if (filter == uint.MaxValue)
        {
            var desc = texture.GetLevelDesc(0);
            var entry = EnbD3DXFormatTable.Installed.Find(desc.Format);
            filter = unchecked(((entry.Kind != 3 ? 1u : 0u) - 1 & 0xFFFFFFFD) + 5);
        }
        uint levels = (uint)texture.GetLevelCount();
        uint level = srcLevel == uint.MaxValue ? 0 : srcLevel;
        if (level >= levels) return EnbD3DX.InvalidCall;
        bool chain = (filter & 0xFF) == 2 || (filter & 0xFF) == 5;
        IEnbDX8Surface? source = null, target = null;
        int hr;
        try
        {
            source = texture.GetSurfaceLevel((int)level);
            for (uint i = level + 1; i < levels; i++)
            {
                target = texture.GetSurfaceLevel((int)i);
                hr = LoadSurfaceFromSurface(target, palette, null, source, palette, null, filter, 0);
                if (hr < 0) return hr;
                if (chain)
                {
                    source?.Release();
                    source = target;
                }
                else target.Release();
                target = null;
            }
            return 0;
        }
        finally // by the end, an error or an exception
        {
            source?.Release();
            target?.Release();
        }
    }

    /// <summary>008E41E3 D3DXLoadSurfaceFromSurface(dst, dstPalette, dstRect, src, srcPalette, srcRect, filter,
    /// colorKey): the source desc (vt+0x20), its rect checked (absent: the whole surface); DXTn / YUV locked whole, others
    /// locked at the rect (vt+0x24, D3DLOCK_READONLY 0x10) and the rect made relative; 008E3B36 from the locked bits;
    /// unlock (vt+0x28).</summary>
    public static int LoadSurfaceFromSurface(IEnbDX8Surface? dst, byte[]? dstPalette, EnbD3DXRect? dstRect, IEnbDX8Surface? src,
        byte[]? srcPalette, EnbD3DXRect? srcRect, uint filter, uint colorKey)
    {
        if (dst == null || src == null) return EnbD3DX.InvalidCall;
        var desc = src.GetDesc();
        uint width = unchecked((uint)desc.Width), height = unchecked((uint)desc.Height);
        int left, top, right, bottom;
        if (srcRect == null)
        {
            right = (int)width;
            left = 0;
            top = 0;
            bottom = (int)height;
        }
        else
        {
            var r = srcRect.Value;
            left = r.Left; top = r.Top; right = r.Right; bottom = r.Bottom;
            if (left < 0 || width < unchecked((uint)right) || right < left || top < 0 || height < unchecked((uint)bottom) || bottom < top)
                return EnbD3DX.InvalidCall;
        }
        Memory<byte> bits;
        int pitch;
        if (LockedWhole(desc.Format))
        {
            bits = src.LockRect(null, 0x10, out pitch);
        }
        else
        {
            bits = src.LockRect(new EnbD3DXRect(left, top, right, bottom), 0x10, out pitch);
            right -= left;
            bottom -= top;
            left = 0;
            top = 0;
        }
        int hr;
        try
        {
            hr = LoadSurfaceFromMemory(dst, dstPalette, dstRect, bits, desc.Format, pitch, srcPalette,
                new EnbD3DXRect(left, top, right, bottom), filter, colorKey);
        }
        finally { src.UnlockRect(); }
        return hr >= 0 ? 0 : hr;
    }

    /// <summary>008E3B36 D3DXLoadSurfaceFromMemory(dst, dstPalette, dstRect, srcBits, srcFormat, srcPitch, srcPalette,
    /// srcRect, filter, colorKey): filter -1 becomes 0x80002 + 2 * (srcFormat's kind != 3); the destination desc
    /// (vt+0x20), its rect checked; DXTn / YUV locked whole, others locked at the rect (vt+0x24, flags 0) and the rect
    /// made relative; the two pixel blocks filled (the source slice pitch 0, box front 0 / back 1; the destination's
    /// colour key 0); 008EC251; unlock (vt+0x28).</summary>
    public static int LoadSurfaceFromMemory(IEnbDX8Surface? dst, byte[]? dstPalette, EnbD3DXRect? dstRect, Memory<byte> srcBits,
        uint srcFormat, int srcPitch, byte[]? srcPalette, EnbD3DXRect? srcRect, uint filter, uint colorKey)
    {
        if (dst == null || srcBits.IsEmpty || srcRect == null) return EnbD3DX.InvalidCall;
        if (filter == uint.MaxValue)
        {
            var entry = EnbD3DXFormatTable.Installed.Find(srcFormat);
            filter = (entry.Kind != 3 ? 1u : 0u) * 2 + 0x80002;
        }
        var desc = dst.GetDesc();
        uint width = unchecked((uint)desc.Width), height = unchecked((uint)desc.Height);
        int left, top, right, bottom;
        if (dstRect == null)
        {
            right = (int)width;
            left = 0;
            top = 0;
            bottom = (int)height;
        }
        else
        {
            var r = dstRect.Value;
            left = r.Left; top = r.Top; right = r.Right; bottom = r.Bottom;
            if (left < 0 || width < unchecked((uint)right) || right < left || top < 0 || height < unchecked((uint)bottom) || bottom < top)
                return EnbD3DX.InvalidCall;
        }
        Memory<byte> bits;
        int pitch;
        if (LockedWhole(desc.Format))
        {
            bits = dst.LockRect(null, 0, out pitch);
        }
        else
        {
            bits = dst.LockRect(new EnbD3DXRect(left, top, right, bottom), 0, out pitch);
            right -= left;
            bottom -= top;
            left = 0;
            top = 0;
        }
        var s = srcRect.Value;
        var source = new EnbD3DXPixelBlock
        {
            Bits = srcBits, Format = srcFormat, Pitch = srcPitch, SlicePitch = 0,
            // +0x10..+0x24 of the source block are never written by 008E3B36 (uninitialised stack): 0.
            SurfaceLeft = 0, SurfaceTop = 0, SurfaceRight = 0, SurfaceBottom = 0, SurfaceFront = 0, SurfaceBack = 0,
            Left = s.Left, Top = s.Top, Right = s.Right, Bottom = s.Bottom, Front = 0, Back = 1,
            // +0x40 of the source block is never written by 008E3B36; only a destination codec reads its dither table.
            Dither = 0,
            ColorKey = colorKey, Palette = srcPalette,
        };
        var target = new EnbD3DXPixelBlock
        {
            Bits = bits, Format = desc.Format, Pitch = pitch, SlicePitch = 0,
            SurfaceLeft = 0, SurfaceTop = 0, SurfaceRight = (int)width, SurfaceBottom = (int)height, SurfaceFront = 0, SurfaceBack = 1,
            Left = left, Top = top, Right = right, Bottom = bottom, Front = 0, Back = 1,
            ColorKey = 0, Palette = dstPalette,
        };
        int hr;
        try { hr = Blit(target, source, filter); }
        finally { dst.UnlockRect(); }
        return hr >= 0 ? 0 : hr;
    }

    /// <summary>008EC251 (the context: +0 source codec, +4 destination codec, +8 filter): a filter whose low word is
    /// 0 or above 5, or with any of the bits 0xFFF00000, gives D3DERR_INVALIDCALL; the destination block's dither flag is
    /// filter &amp; 0x80000; the destination codec, then (when there is one) the source codec (008F5164; either missing
    /// skips the filters); with equal kinds (+8) the first of
    /// 008EABD5, 008EAD07, 008EADA9, 008EAF1E, 008EB0B4, 008EB449, 008EB8C3, 008EBC04, 008E9299, 008E964F that does not
    /// fail gives 0, else E_FAIL; then the destination codec and the source codec are deleted (vt+0, flags 1).</summary>
    public static int Blit(EnbD3DXPixelBlock target, EnbD3DXPixelBlock source, uint filter)
    {
        if ((filter & 0xFFFF) == 0 || (filter & 0xFFFF) > 5 || (filter & 0xFFF00000) != 0) return EnbD3DX.InvalidCall;
        target.Dither = filter & 0x80000;
        fixed (byte* targetBits = target.Bits.Span, sourceBits = source.Bits.Span)
            return Blit(target, new(targetBits, target.Bits.Length), source, new(sourceBits, source.Bits.Length), filter);
    }

    private static int Blit(in EnbD3DXPixelBlock target, EnbD3DXBits targetBits, in EnbD3DXPixelBlock source, EnbD3DXBits sourceBits, uint filter)
    {
        var ctx = new EnbD3DXBlit { Filter = filter };
        int hr = Fail;
        // Retail has no exception here: it reads and writes past the bits. The port throws, and the blocks go back all the same.
        try
        {
            var dst = CreateCodec(target, targetBits);
            ctx.DstCodec = dst;
            if (dst != null)
            {
                var src = CreateCodec(source, sourceBits);
                ctx.SrcCodec = src;
                if (src != null && dst->Kind == src->Kind
                    && (ctx.Copy() >= 0 || ctx.Convert() >= 0 || ctx.FilterNone() >= 0 || ctx.FilterPoint() >= 0 || ctx.BoxHalf2D() >= 0
                        || ctx.BoxHalf3D() >= 0 || ctx.Linear2D() >= 0 || ctx.Linear3D() >= 0 || ctx.Triangle2D() >= 0 || ctx.Triangle3D() >= 0))
                    hr = 0;
            }
        }
        finally
        {
            // 008EC251 deletes the destination codec, then the source codec, through vt+0 with flags 1.
            try
            {
                if (ctx.DstCodec != null) ctx.DstCodec->ScalarDeletingDestructor(1);
            }
            finally
            {
                if (ctx.SrcCodec != null) ctx.SrcCodec->ScalarDeletingDestructor(1);
            }
        }
        return hr;
    }
}

/// <summary>The blit context of 008EC251 and its filters (each __fastcall on the context; E_FAIL when it does not
/// apply).</summary>
public unsafe struct EnbD3DXBlit
{
    private const int Fail = unchecked((int)0x80004005);
    private static readonly float Quarter = BitConverter.Int32BitsToSingle(0x3E800000);   // DAT_00B0C9EC 0.25
    private static readonly float Eighth = BitConverter.Int32BitsToSingle(0x3E000000);    // DAT_00B0CD10 0.125
    private static readonly float Half = BitConverter.Int32BitsToSingle(0x3F000000);      // DAT_00B0C9DC 0.5
    private static readonly float One = BitConverter.Int32BitsToSingle(0x3F800000);       // DAT_00B0C9D4 1.0
    private static readonly float Epsilon = BitConverter.Int32BitsToSingle(0x3727C5AC);   // DAT_00B0C9CC 1e-5

    /// <summary>+0 the source codec.</summary>
    public EnbD3DXCodec* SrcCodec;
    private readonly ref EnbD3DXCodec Src => ref *SrcCodec;
    /// <summary>+4 the destination codec.</summary>
    public EnbD3DXCodec* DstCodec;
    private readonly ref EnbD3DXCodec Dst => ref *DstCodec;
    /// <summary>+8 the filter.</summary>
    public uint Filter;

    // A row of so many float4 pixels: a block of AllocateMemory(pixels << 4), which holds what the memory held.
    private static Span<float> NewRow(uint pixels) => new(EnbRetailHeap.AllocateMemory(unchecked(pixels << 4)), unchecked((int)(pixels * 4)));
    private static void FreeRow(Span<float> row) => EnbRetailHeap.FreeMemory(System.Runtime.CompilerServices.Unsafe.AsPointer(ref System.Runtime.InteropServices.MemoryMarshal.GetReference(row)));

    /// <summary>008EABD5: same format, no source colour key and the same size: the rows copied byte for byte (a
    /// destination without per-pixel bits goes to 008E9B9E; with a palette the first 0x100 dwords of both palettes must
    /// match).</summary>
    public int Copy()
    {
        ref var d = ref Dst;
        ref var s = ref Src;
        if (d.Format != s.Format || s.HasColorKey != 0 || d.Width != s.Width) return Fail;
        uint height = d.Height;
        if (height != s.Height || d.Depth != s.Depth) return Fail;
        if (d.HasBits == 0) return CopyBlocks();
        if (d.HasPalette != 0)
        {
            for (int i = 0; i < 0x100; i++)
                if (BitConverter.SingleToInt32Bits(d.Palette[i]) != BitConverter.SingleToInt32Bits(s.Palette[i])) return Fail;
        }
        for (uint z = 0; z < d.Depth; z++)
        {
            int to = unchecked(d.SlicePitch * (int)z + d.BitsOffset);
            int from = unchecked(s.SlicePitch * (int)z + s.BitsOffset);
            for (uint y = 0; y < height; y++)
            {
                int n = (int)d.RowBytes;
                s.Bits.Span.Slice(from, n).CopyTo(d.Bits.Span.Slice(to, n));
                from += s.Pitch;
                to += d.Pitch;
                height = d.Height;
            }
        }
        return 0;
    }

    /// <summary>008E9B9E (+0 source, +4 destination): both boxes on 4-pixel block bounds and a DXT1 (8-byte) or DXT2..DXT5
    /// (16-byte) destination, else E_FAIL; per slice of the destination, its block rows (the box height in steps of 4)
    /// copied from the source's block at (left, top, front) as (width &gt;&gt; 2) * block bytes rounded down to dwords;
    /// the destination advances per slice by both slice pitches and the source restarts at its own front slice, as the
    /// asm does.</summary>
    public int CopyBlocks()
    {
        ref var s = ref Src;
        uint left = unchecked((uint)s.Left), top = unchecked((uint)s.Top);
        if (((unchecked((uint)s.Bottom | (uint)s.Right) | left | top) & 3) != 0) return Fail;
        ref var d = ref Dst;
        if ((unchecked((uint)d.Bottom | (uint)d.Right | (uint)d.Left | (uint)d.Top) & 3) != 0) return Fail;
        uint blockBytes;
        if (d.Format == 0x31545844) blockBytes = 8;
        else if (d.Format == 0x32545844 || d.Format == 0x33545844 || d.Format == 0x34545844 || d.Format == 0x35545844) blockBytes = 0x10;
        else return Fail;
        uint width = d.Width;
        int to = unchecked((int)(((uint)d.Top >> 2) * (uint)d.Pitch + (uint)d.SlicePitch * (uint)d.Front + ((uint)d.Left >> 2) * blockBytes) + d.BitsOffset);
        int count = (int)(((width >> 2) * blockBytes >> 2) * 4);
        for (uint z = 0; z < d.Depth; z++)
        {
            int into = to;
            int from = unchecked((int)((top >> 2) * (uint)s.Pitch + (uint)s.SlicePitch * (uint)s.Front + (left >> 2) * blockBytes) + s.BitsOffset);
            for (uint y = 0; y < d.Height; y += 4)
            {
                s.Bits.Span.Slice(from, count).CopyTo(d.Bits.Span.Slice(into, count));
                into += d.Pitch;
                from += s.Pitch;
            }
            to = unchecked(to + d.SlicePitch + s.SlicePitch);
        }
        return 0;
    }

    /// <summary>008EAD07: the same size: each row read by the source (vt+4) and written by the destination (vt+8)
    /// through one float4 row of the source width.</summary>
    public int Convert()
    {
        if (Dst.Width != Src.Width || Dst.Height != Src.Height || Dst.Depth != Src.Depth) return Fail;
        var row = NewRow(Dst.Width);
        try
        {
            for (uint z = 0; z < Dst.Depth; z++)
            {
                uint height = Dst.Height;
                for (uint y = 0; y < height; y++)
                {
                    Src.ReadRow(y, z, row, 0);
                    Dst.WriteRow(y, z, row, 0);
                    height = Dst.Height;
                }
            }
        }
        finally
        {
            FreeRow(row);
        }
        return 0;
    }

    /// <summary>008EADA9 (filter byte 1, NONE): the overlap copied row by row through a zeroed row of the larger width;
    /// the destination rows and slices beyond the source written from a zeroed row.</summary>
    public int FilterNone()
    {
        if ((byte)Filter != 1) return Fail;
        ref var d = ref Dst;
        ref var s = ref Src;
        uint wide = s.Width;
        if (s.Width < d.Width) wide = d.Width;
        uint rows = d.Height;
        if (s.Height <= d.Height) rows = s.Height;
        uint slices = d.Depth;
        if (s.Depth <= d.Depth) slices = s.Depth;
        var row = NewRow(wide);
        var zero = NewRow(d.Width);
        try
        {
            row.Clear();
            zero.Clear();
            uint z = 0;
            for (; z < slices; z++)
            {
                uint y = 0;
                for (; y < rows; y++)
                {
                    s.ReadRow(y, z, row, 0);
                    d.WriteRow(y, z, row, 0);
                }
                for (uint r = rows; r < d.Height; r++) d.WriteRow(r, z, zero, 0);
            }
            uint sz = slices;
            while (sz < d.Depth)
            {
                uint height = d.Height;
                for (uint y = 0; y < height; y++)
                {
                    d.WriteRow(y, sz, zero, 0);
                    height = d.Height;
                }
                sz++;
            }
        }
        finally
        {
            FreeRow(row);
            FreeRow(zero);
        }
        return 0;
    }

    /// <summary>008EAF1E (filter byte 2, POINT): 16.16 steps (source size &lt;&lt; 16) / destination size per axis; a
    /// source row is read again only when the integer part of y changes (and at each slice).</summary>
    public int FilterPoint()
    {
        if ((byte)Filter != 2) return Fail;
        ref var d = ref Dst;
        ref var s = ref Src;
        var srcRow = NewRow(s.Width);
        var dstRow = NewRow(d.Width);
        try
        {
            unchecked
            {
                uint srcWidth = s.Width;
                uint dstWidth = d.Width;
                uint dstHeight = d.Height;
                uint dstDepth = d.Depth;
                uint zAcc = 0, z = 0;
                uint stepY = (s.Height << 16) / dstHeight;
                uint srcDepth = s.Depth;
                if (dstDepth != 0)
                {
                    do
                    {
                        uint last = 0xFFFFFFFF, yAcc = 0, y = 0;
                        if (dstHeight != 0)
                        {
                            do
                            {
                                uint xAcc = 0, x = 0;
                                if (((last ^ yAcc) & 0xFFFF0000) != 0)
                                {
                                    s.ReadRow(yAcc >> 16, zAcc >> 16, srcRow, 0);
                                    last = yAcc;
                                }
                                int o = 0;
                                if (d.Width != 0)
                                {
                                    do
                                    {
                                        int from = (int)((xAcc >> 16) * 4);
                                        x++;
                                        dstRow[o] = srcRow[from];
                                        dstRow[o + 1] = srcRow[from + 1];
                                        dstRow[o + 2] = srcRow[from + 2];
                                        dstRow[o + 3] = srcRow[from + 3];
                                        o += 4;
                                        xAcc += (srcWidth << 16) / dstWidth;
                                    } while (x < d.Width);
                                }
                                d.WriteRow(y, z, dstRow, 0);
                                yAcc += stepY;
                                y++;
                                dstHeight = d.Height;
                            } while (y < dstHeight);
                        }
                        zAcc += (srcDepth << 16) / dstDepth;
                        z++;
                    } while (z < d.Depth);
                }
            }
        }
        finally
        {
            FreeRow(srcRow);
            FreeRow(dstRow);
        }
        return 0;
    }

    /// <summary>008EB0B4 (filter byte 5, BOX, both kinds 1): a 2:1 surface reduction (each axis halves, or stays 1),
    /// depth 1. Without dither (filter bit 0x80000), the same format and both sides at least 2 it takes the format's fast
    /// path (L8: 008EA5F4); otherwise the float path: two source rows per destination row (one when the source height is
    /// 1; the right neighbour is the pixel itself when the source width is 1), each channel
    /// (((p01 + p00) + p10) + p11) * 0.25.</summary>
    public int BoxHalf2D()
    {
        if ((byte)Filter != 5 || Dst.Kind != 1 || Src.Kind != 1) return Fail;
        ref var d = ref Dst;
        ref var s = ref Src;
        uint srcWidth = s.Width;
        if (d.Width != srcWidth >> 1 && (d.Width != 1 || srcWidth != d.Width)) return Fail;
        uint srcHeight = s.Height;
        if (d.Height != srcHeight >> 1 && (d.Height != 1 || srcHeight != d.Height)) return Fail;
        if (d.Depth != 1 || s.Depth != 1) return Fail;
        if ((Filter & 0x80000) == 0 && s.Format == d.Format && srcWidth >= 2 && srcHeight >= 2)
        {
            int hr;
            switch (s.Format)
            {
                case 0x1C:
                case 0x32:
                    hr = BoxHalfBytes();
                    break;
                case 0x15:
                    hr = BoxHalfA8R8G8B8();
                    break;
                case 0x14:
                    // 008E9D1F: MOV EAX, 0x80004001 (E_NOTIMPL); RET - R8G8B8 takes the float path.
                    hr = unchecked((int)0x80004001);
                    break;
                case 0x16:
                    hr = BoxHalfPacked(0x16, 4);   // 008E9E83
                    break;
                case 0x17:                         // 008E9F9F
                case 0x18:                         // 008EA0EF
                case 0x19:                         // 008EA213
                case 0x1A:                         // 008EA362
                case 0x1D:                         // 008EA68F
                case 0x1E:                         // 008EA7DB
                case 0x33:                         // 008EA908
                    hr = BoxHalfPacked(s.Format, 2);
                    break;
                case 0x1B:                         // 008EA4B5
                case 0x34:                         // 008EAA54
                    hr = BoxHalfPacked(s.Format, 1);
                    break;
                case 0x28:
                case 0x29:
                    // 008EA8FC / 008EA902: MOV EAX, 0x80004001 (E_NOTIMPL); RET - A8P8 / P8 take the float path.
                    hr = unchecked((int)0x80004001);
                    break;
                default:
                    hr = -1;
                    break;
            }
            if (hr >= 0) return 0;
        }
        var outRow = NewRow(d.Width);
        Span<float> rows;
        int row0 = 0, row1;
        if (s.Height == 1)
        {
            rows = NewRow(s.Width);
            row1 = 0;
        }
        else
        {
            rows = NewRow(s.Width * 2);
            row1 = (int)s.Width * 4;
        }
        try
        {
            int right0 = row0, right1 = row1;
            if (s.Width != 1)
            {
                right0 = row0 + 4;
                right1 = row1 + 4;
            }
            float q = Quarter;
            for (uint y = 0; y < d.Height; y++)
            {
                s.ReadRow(y * 2, 0, rows, row0);
                if (row1 != row0) s.ReadRow(y * 2 + 1, 0, rows, row1);
                int o = 0;
                for (uint x = 0; x < d.Width; x++)
                {
                    int off = (int)x * 8;
                    for (int c = 0; c < 4; c++)
                    {
                        float a = rows[right0 + off + c] + rows[row0 + off + c];
                        float b = a + rows[row1 + off + c];
                        float sum = b + rows[right1 + off + c];
                        outRow[o + c] = sum * q;
                    }
                    o += 4;
                }
                d.WriteRow(y, 0, outRow, 0);
            }
        }
        finally
        {
            FreeRow(rows);
            FreeRow(outRow);
        }
        return 0;
    }

    /// <summary>008E9D25, the A8R8G8B8 fast path of 008EB0B4: over every second source row (while below height * pitch)
    /// and every second dword of it (while below the source width), with a / b the row's pair and c / d the next row's,
    /// hi = sum of (p &gt;&gt; 2) &amp; 0xFFC03FC0 (first) or 0x3FC03FC0, lo = (sum of p &amp; 0x00FF00FF) + 0x20002:
    /// dst = ((((hi + 0xFF800080) ^ (lo &gt;&gt; 2)) &amp; 0x00FF00FF) ^ (hi + 0x800080)); the destination advances by
    /// its pitch per row.</summary>
    private int BoxHalfA8R8G8B8()
    {
        var src = Src.Bits.Span;
        var dst = Dst.Bits.Span;
        int to = Dst.BitsOffset;
        int row = Src.BitsOffset;
        int end = row + (int)Src.Height * Src.Pitch;
        unchecked
        {
            while (row < end)
            {
                int rowEnd = row + (int)Src.Width * 4;
                int next = row + Src.Pitch;
                int o = to;
                for (int p = row; p < rowEnd; p += 8)
                {
                    uint b = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(src[(p + 4)..]);
                    uint a = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(src[p..]);
                    uint d = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(src[(next + 4)..]);
                    uint c = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(src[next..]);
                    uint hi = ((a >> 2) & 0xFFC03FC0u) + ((c >> 2) & 0xFFC03FC0u) + ((b >> 2) & 0xFFC03FC0u) + ((d >> 2) & 0xFFC03FC0u) + 0xFF800080u;
                    uint lo = (a & 0x00FF00FFu) + (c & 0x00FF00FFu) + (b & 0x00FF00FFu) + (d & 0x00FF00FFu) + 0x20002u;
                    hi ^= lo >> 2;
                    uint hi2 = ((a >> 2) & 0x3FC03FC0u) + ((c >> 2) & 0x3FC03FC0u) + ((b >> 2) & 0x3FC03FC0u) + ((d >> 2) & 0x3FC03FC0u) + 0x800080u;
                    uint v = (hi & 0x00FF00FFu) ^ hi2;
                    System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(dst[o..], v);
                    o += 4;
                    next += 8;
                }
                to += Dst.Pitch;
                row += Src.Pitch * 2;
            }
        }
        return 0;
    }

    /// <summary>The packed fast paths of 008EB0B4 (008E9E83, 008E9F9F, 008EA0EF, 008EA213, 008EA362, 008EA4B5,
    /// 008EA68F, 008EA7DB, 008EA908, 008EAA54): over every second source row (while below height * pitch) and every
    /// second pixel of it (while below width * size), with p0 / p1 the row's pair and n0 / n1 the next row's (zero
    /// extended), one pixel of BoxPixel; the destination advances by its pitch per row.</summary>
    private int BoxHalfPacked(uint format, int size)
    {
        var src = Src.Bits.Span;
        var dst = Dst.Bits.Span;
        int to = Dst.BitsOffset;
        int row = Src.BitsOffset;
        int end = row + (int)Src.Height * Src.Pitch;
        unchecked
        {
            while (row < end)
            {
                int rowEnd = row + (int)Src.Width * size;
                int next = row + Src.Pitch;
                int o = to;
                for (int p = row; p < rowEnd; p += size * 2)
                {
                    uint p0 = ReadPacked(src, p, size), p1 = ReadPacked(src, p + size, size);
                    uint n0 = ReadPacked(src, next, size), n1 = ReadPacked(src, next + size, size);
                    uint v = BoxPixel(format, p0, p1, n0, n1);
                    if (size == 4) System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(dst[o..], v);
                    else if (size == 2) System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(dst[o..], (ushort)v);
                    else dst[o] = (byte)v;
                    o += size;
                    next += size * 2;
                }
                to += Dst.Pitch;
                row += Src.Pitch * 2;
            }
        }
        return 0;
    }

    private static uint ReadPacked(ReadOnlySpan<byte> bits, int at, int size) => size switch
    {
        4 => System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bits[at..]),
        2 => System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(bits[at..]),
        _ => bits[at],
    };

    /// <summary>One destination pixel of a packed box fast path: per format two rounded quarter sums
    /// A = (sum of x &amp; maskA + biasA) &gt;&gt; 2 and B = (sum of x &amp; maskB + biasB) &gt;&gt; 2 merged as retail does.</summary>
    public static uint BoxPixel(uint format, uint p0, uint p1, uint n0, uint n1)
    {
        unchecked
        {
            uint Sum(uint mask, uint bias) => (n1 & mask) + (p0 & mask) + (n0 & mask) + bias + (p1 & mask);
            switch (format)
            {
                case 0x16:   // 008E9E83
                    return (Sum(0xFF00FF, 0x20002) & 0x3FC03FC | Sum(0xFF00, 0x200) & 0x3FC00) >> 2;
                case 0x17:   // 008E9F9F
                {
                    uint a = Sum(0xF81F, 0x1002) >> 2, b = Sum(0x07E0, 0x40) >> 2;
                    return (a ^ b) & 0x7E0 ^ a;
                }
                case 0x18:   // 008EA0EF
                    return Sum(0x03E0, 0x40) >> 2 & 0x3E0 | Sum(0x7C1F, 0x802) >> 2 & 0x7C1F;
                case 0x19:   // 008EA213
                {
                    uint a = Sum(0x83E0, 0x10040) >> 2, b = Sum(0x7C1F, 0x802) >> 2;
                    return (a ^ b) & 0x7C1F ^ a;
                }
                case 0x1A:   // 008EA362
                {
                    uint a = Sum(0xF0F0, 0x2020) >> 2, b = Sum(0x0F0F, 0x202) >> 2;
                    return (a ^ b) & 0x0F0F ^ a;
                }
                case 0x1B:   // 008EA4B5
                {
                    uint b = Sum(0x1C, 8) >> 2, a = Sum(0xE3, 0x42) >> 2;
                    return (b ^ a) & 0x1C ^ a;
                }
                case 0x1D:   // 008EA68F
                {
                    uint a = Sum(0xE3, 0x42) >> 2, b = Sum(0xFF1C, 0x208) >> 2;
                    return (a ^ b) & 0xE3 ^ b;
                }
                case 0x1E:   // 008EA7DB
                    return Sum(0xF0, 0x20) >> 2 & 0xF0 | Sum(0xF0F, 0x202) >> 2 & 0xF0F;
                case 0x33:   // 008EA908
                {
                    uint a = Sum(0xFF, 2) >> 2, b = Sum(0xFF00, 0x200) >> 2;
                    return (a ^ b) & 0xFF ^ b;
                }
                default:     // 0x34, 008EAA54
                {
                    uint b = Sum(0xF, 2) >> 2, a = Sum(0xF0, 0x20) >> 2;
                    return (b ^ a) & 0xF ^ a;
                }
            }
        }
    }

    /// <summary>008EA5F4, the 8-bit fast path of 008EB0B4 (L8 0x32, A8 0x1C): over every second source row (while below
    /// height * pitch) and every second byte of it (while below the source width), dst = (n[1] + p[1] + n[0] + 2 + p[0])
    /// &gt;&gt; 2 with n the row below; the destination advances by its pitch per row.</summary>
    private int BoxHalfBytes()
    {
        var src = Src.Bits.Span;
        var dst = Dst.Bits.Span;
        int to = Dst.BitsOffset;
        int row = Src.BitsOffset;
        int pitch = Src.Pitch;
        int end = row + (int)Src.Height * pitch;
        for (; row < end; row += pitch * 2)
        {
            int width = (int)Src.Width;
            int next = row + pitch;
            int o = to;
            for (int p = row; p < row + width; p += 2)
            {
                dst[o] = (byte)((uint)(src[next + 1] + src[p + 1] + src[next] + 2 + src[p]) >> 2);
                next += 2;
                o++;
            }
            to += Dst.Pitch;
            pitch = Src.Pitch;
        }
        return 0;
    }

    /// <summary>008EB449 (filter byte 5, both kinds 1): a 2:1 volume reduction (depth must halve, so never a surface
    /// from 008E3B36, whose depth is 1). One destination row of float4 pixels; four source rows in one block of
    /// source width * 64 bytes: (2y, 2z) at the base, (2y, 2z + 1) at +0x10 * width, (2y + 1, 2z) at +0x20 * width,
    /// (2y + 1, 2z + 1) at +0x30 * width; with a source height of 1 the block is width * 32 bytes, the y + 1 rows
    /// alias the y rows and are not read again. The right neighbour is +0x10 (the pixel itself when the source width
    /// is 1). Each channel ((((((p00 + p01) + q00) + q01) + r00) + r01) + t00) + t01, times 0.125 (00B0CD10).</summary>
    public int BoxHalf3D()
    {
        if ((byte)Filter != 5 || Dst.Kind != 1 || Src.Kind != 1) return Fail;
        ref var d = ref Dst;
        ref var s = ref Src;
        if (!(d.Width == s.Width >> 1 || (d.Width == 1 && s.Width == 1))) return Fail;
        if (!(d.Height == s.Height >> 1 || (d.Height == 1 && s.Height == 1))) return Fail;
        if (d.Depth != s.Depth >> 1) return Fail;
        var outRow = NewRow(d.Width);
        int w = (int)s.Width * 4;
        Span<float> rows;
        int z0y0 = 0, z1y0, z0y1, z1y1;
        if (s.Height == 1)
        {
            rows = NewRow(s.Width * 2);
            z1y0 = w;
            z0y1 = 0;
            z1y1 = w;
        }
        else
        {
            rows = NewRow(s.Width * 4);
            z1y0 = w;
            z0y1 = w * 2;
            z1y1 = w * 3;
        }
        try
        {
            int step = s.Width == 1 ? 0 : 4;
            float eighth = Eighth;
            for (uint z = 0; z < d.Depth; z++)
            {
                for (uint y = 0; y < d.Height; y++)
                {
                    uint sz = z * 2;
                    s.ReadRow(y * 2, sz, rows, z0y0);
                    if (z1y0 != z0y0) s.ReadRow(y * 2, sz + 1, rows, z1y0);
                    if (z0y1 != z0y0) s.ReadRow(y * 2 + 1, sz, rows, z0y1);
                    if (z1y1 != z1y0 && z1y1 != z0y1) s.ReadRow(y * 2 + 1, sz + 1, rows, z1y1);
                    int o = 0;
                    for (uint x = 0; x < d.Width; x++)
                    {
                        int off = (int)x * 8;
                        for (int c = 0; c < 4; c++)
                        {
                            float sum = rows[z0y0 + off + c] + rows[z0y0 + step + off + c];
                            sum = sum + rows[z1y0 + off + c];
                            sum = sum + rows[z1y0 + step + off + c];
                            sum = sum + rows[z0y1 + off + c];
                            sum = sum + rows[z0y1 + step + off + c];
                            sum = sum + rows[z1y1 + off + c];
                            sum = sum + rows[z1y1 + step + off + c];
                            outRow[o + c] = sum * eighth;
                        }
                        o += 4;
                    }
                    d.WriteRow(y, z, outRow, 0);
                }
            }
        }
        finally
        {
            FreeRow(rows);
            FreeRow(outRow);
        }
        return 0;
    }

    /// <summary>One entry of the 008EB7F2 weight table: the two source indices and their weights.</summary>
    public struct LinearTap
    {
        public int I0;
        public float W0;
        public int I1;
        public float W1;
    }

    /// <summary>The taps of 008EB7F2 for one axis: a heap block of 0x10 bytes a tap, which 008EB8C3 and 008EBC04 free.</summary>
    public readonly struct LinearTapBlock(uint count)
    {
        private readonly LinearTap* _taps = (LinearTap*)EnbRetailHeap.AllocateMemory(unchecked(count << 4));
        public int Length => (int)count;
        public ref LinearTap this[uint i] => ref new Span<LinearTap>(_taps, (int)count)[(int)i];
        public void Free() => EnbRetailHeap.FreeMemory(_taps);
    }

    /// <summary>008EB7F2 (EBX the destination size, EDI the source size, the argument wrap): step = source / destination
    /// (FILD qword each, FDIVP, stored as float); under the chop word (008EAB93, restored by 008EABC5) for each i below
    /// the destination size f = i * step - 0.5 (00B0C9DC) in float, r = (float)floor(f) (00A26D75), i0 = FISTP r and i1 =
    /// i0 + 1; i0 below 0 becomes source - 1 with wrap, else 0; i1 at least the source size becomes 0 with wrap, else
    /// source - 1; w0 = 1.0 (00B0C9D4) - (f - r), w1 = 1 - w0.</summary>
    public static LinearTapBlock LinearTaps(uint dstSize, uint srcSize, bool wrap)
    {
        var taps = new LinearTapBlock(dstSize);
        float step = (float)srcSize / (float)dstSize;
        for (uint i = 0; i < dstSize; i++)
        {
            float f = (float)i * step;
            f = f - Half;
            float r = (float)EnbX87.CrtFloor(f);
            int i0 = Chop(r);
            int i1 = unchecked(i0 + 1);
            if (i0 < 0) i0 = wrap ? unchecked((int)(srcSize - 1)) : 0;
            if (unchecked((uint)i1) >= srcSize) i1 = wrap ? 0 : unchecked((int)(srcSize - 1));
            float w0 = One - (f - r);
            taps[i].I0 = i0;
            taps[i].I1 = i1;
            taps[i].W0 = w0;
            taps[i].W1 = 1f - w0;
        }
        return taps;
    }

    /// <summary>FISTP under the chop word: out of the int range gives the integer indefinite.</summary>
    private static int Chop(float value) => EnbD3DXCodec.Chop(value);

    /// <summary>008EB8C3 (both kinds 1, filter byte 3, LINEAR; no depth test, so slice 0 only): the x taps from
    /// 008EB7F2(destination width, source width, wrap = filter bit 0x10000 clear), the y taps (heights, bit 0x20000);
    /// two source rows of float4, A for i0 and B for i1: a row already held is kept (A's row equal to B's swaps the
    /// two, B then holds none), the others read (vt+4, slice 0). Each channel ((w0x * A[x0] + w1x * A[x1]) * w0y) +
    /// ((w0x * B[x0] + w1x * B[x1]) * w1y) in float, the row written (vt+8, slice 0).</summary>
    public int Linear2D()
    {
        if (Dst.Kind != 1 || Src.Kind != 1 || (byte)Filter != 3) return Fail;
        ref var d = ref Dst;
        ref var s = ref Src;
        var xs = LinearTaps(d.Width, s.Width, ((Filter >> 16) & 1) == 0);
        var ys = LinearTaps(d.Height, s.Height, ((Filter >> 17) & 1) == 0);
        var outRow = NewRow(d.Width);
        int w = (int)s.Width * 4;
        var rows = NewRow(s.Width * 2);
        try
        {
            int a = 0, b = w;
            uint heldA = 0xFFFFFFFF, heldB = 0xFFFFFFFF;
            for (uint y = 0; y < d.Height; y++)
            {
                uint y0 = unchecked((uint)ys[y].I0);
                if (y0 != heldA)
                {
                    if (y0 == heldB)
                    {
                        (a, b) = (b, a);
                        heldA = heldB;
                        heldB = 0xFFFFFFFF;
                    }
                    else
                    {
                        heldA = y0;
                        s.ReadRow(heldA, 0, rows, a);
                    }
                }
                uint y1 = unchecked((uint)ys[y].I1);
                if (y1 != heldB)
                {
                    heldB = y1;
                    s.ReadRow(y1, 0, rows, b);
                }
                float wy0 = ys[y].W0, wy1 = ys[y].W1;
                int o = 0;
                for (uint x = 0; x < d.Width; x++)
                {
                    var t = xs[x];
                    int x0 = t.I0 * 4, x1 = t.I1 * 4;
                    for (int c = 0; c < 4; c++)
                    {
                        float bs = t.W0 * rows[b + x0 + c] + t.W1 * rows[b + x1 + c];
                        float bw = bs * wy1;
                        float As = t.W0 * rows[a + x0 + c] + t.W1 * rows[a + x1 + c];
                        float aw = As * wy0;
                        outRow[o + c] = aw + bw;
                    }
                    o += 4;
                }
                d.WriteRow(y, 0, outRow, 0);
            }
        }
        finally
        {
            xs.Free();
            ys.Free();
            FreeRow(outRow);
            FreeRow(rows);
        }
        return 0;
    }

    /// <summary>008EBC04 (both kinds 1, filter byte 3, LINEAR): the volume form of 008EB8C3, reached from the blit
    /// only when 008EB8C3 could not allocate. Taps per axis from 008EB7F2 (wrap = filter bit 0x10000 / 0x20000 / 0x40000
    /// clear); four source rows of float4: A0 (y0, z0) at the base, B0 (y1, z0) at +0x10 * width, A1 (y0, z1) at +0x20 *
    /// width, B1 (y1, z1) at +0x30 * width. Per slice the held rows start at none; a held y0 is kept, y0 held as y1
    /// swaps A0 / B0 and A1 / B1 (y1 then held as none), others read (vt+4: (y0, z0), (y0, z1); then (y1, z0), (y1,
    /// z1)). Each channel ((((w0x * A0[x0] + w1x * A0[x1]) * w0y) + ((w0x * B0[x0] + w1x * B0[x1]) * w1y)) * w0z) +
    /// ((((w0x * A1[x0] + w1x * A1[x1]) * w0y) + ((w0x * B1[x0] + w1x * B1[x1]) * w1y)) * w1z) in float, the row
    /// written (vt+8) at (y, z).</summary>
    public int Linear3D()
    {
        if (Dst.Kind != 1 || Src.Kind != 1 || (byte)Filter != 3) return Fail;
        ref var d = ref Dst;
        ref var s = ref Src;
        var xs = LinearTaps(d.Width, s.Width, ((Filter >> 16) & 1) == 0);
        var ys = LinearTaps(d.Height, s.Height, ((Filter >> 17) & 1) == 0);
        var zs = LinearTaps(d.Depth, s.Depth, ((Filter >> 18) & 1) == 0);
        var outRow = NewRow(d.Width);
        int w = (int)s.Width * 4;
        var rows = NewRow(s.Width * 4);
        try
        {
            int a0 = 0, b0 = w, a1 = w * 2, b1 = w * 3;
            for (uint z = 0; z < d.Depth; z++)
            {
                uint heldA = 0xFFFFFFFF, heldB = 0xFFFFFFFF;
                uint z0 = unchecked((uint)zs[z].I0), z1 = unchecked((uint)zs[z].I1);
                for (uint y = 0; y < d.Height; y++)
                {
                    uint y0 = unchecked((uint)ys[y].I0);
                    if (y0 != heldA)
                    {
                        if (y0 == heldB)
                        {
                            (a0, b0) = (b0, a0);
                            (a1, b1) = (b1, a1);
                            heldA = heldB;
                            heldB = 0xFFFFFFFF;
                        }
                        else
                        {
                            s.ReadRow(y0, z0, rows, a0);
                            s.ReadRow(y0, z1, rows, a1);
                            heldA = y0;
                        }
                    }
                    uint y1 = unchecked((uint)ys[y].I1);
                    if (y1 != heldB)
                    {
                        s.ReadRow(y1, z0, rows, b0);
                        s.ReadRow(y1, z1, rows, b1);
                        heldB = y1;
                    }
                    float wy0 = ys[y].W0, wy1 = ys[y].W1, wz0 = zs[z].W0, wz1 = zs[z].W1;
                    int o = 0;
                    for (uint x = 0; x < d.Width; x++)
                    {
                        var t = xs[x];
                        int x0 = t.I0 * 4, x1 = t.I1 * 4;
                        for (int c = 0; c < 4; c++)
                        {
                            float near = (t.W0 * rows[a0 + x0 + c] + t.W1 * rows[a0 + x1 + c]) * wy0
                                + (t.W0 * rows[b0 + x0 + c] + t.W1 * rows[b0 + x1 + c]) * wy1;
                            float far = (t.W0 * rows[a1 + x0 + c] + t.W1 * rows[a1 + x1 + c]) * wy0
                                + (t.W0 * rows[b1 + x0 + c] + t.W1 * rows[b1 + x1 + c]) * wy1;
                            outRow[o + c] = near * wz0 + far * wz1;
                        }
                        o += 4;
                    }
                    d.WriteRow(y, z, outRow, 0);
                }
            }
        }
        finally
        {
            xs.Free();
            ys.Free();
            zs.Free();
            FreeRow(outRow);
            FreeRow(rows);
        }
        return 0;
    }

    /// <summary>One tap of 008E8FF8: +0 the destination index, +4 its weight.</summary>
    public struct ResampleTap
    {
        public int Index;
        public float Weight;
    }

    /// <summary>The block 008E8FF8 makes on the retail heap: +0 its bytes in use, then per source index the bytes of its part (this dword
    /// included) and its taps. The caller frees it.</summary>
    public readonly unsafe struct ResampleBlock(byte* block)
    {
        public readonly byte* Block = block;

        /// <summary>The part of the first source index.</summary>
        public byte* First => Block + 4;

        /// <summary>The taps of the part, and the next part.</summary>
        public static ReadOnlySpan<ResampleTap> Taps(byte* part, out byte* next)
        {
            int size = *(int*)part;
            next = part + size;
            return new(part + 4, (size - 4) / sizeof(ResampleTap));
        }

        public void Free() => EnbRetailHeap.FreeMemory(Block);
    }

    /// <summary>The accumulator 008E9299 / 008E964F keep per destination row or slice: +0 the float4 buffer, +4 the
    /// weight gathered so far, +8 the next on the free list (008E8FBA frees a chain).</summary>
    private sealed class ResampleAccumulator
    {
        public float[] Buffer = null!;
        public float Weight;
        public ResampleAccumulator? Next;
    }

    /// <summary>008E8FF8(source size n, destination size m, wrap): null when either is 0. scale = (float)m / n (stored
    /// float), inv = 0.5 / scale. For each source index i a list of (destination index, weight) taps; the weight w
    /// starts at 0 and the current index carries over from the previous record (0 at first). For the two halves h:
    /// t = (h + (float)i) - 0.5, s0 = t * scale, e = scale + s0; without wrap s0 below 0 is 0 and e above m is m; k =
    /// __ftol(floor(s0)) and while (float)k &lt; e: hi = 1 + k; the index k (+ m below 0, - m at m or above); a new index
    /// emits the current one when w &gt; 1e-5 (00B0C9CC), w = 0; lo = max(k, s0), hi = min(hi, e); frac = (hi + lo) *
    /// inv - t, but without wrap 1 when t &lt; 0 and 0 when not t + 1 &lt; n; the second half takes 1 - frac; w = (hi
    /// - lo) * frac + w. At the record's end the current index is emitted when w &gt; 1e-5. The block is asked for with room for the most
    /// taps there can be: 0x10, and per source index 0xC and 0x10 times __ftol((s0 + scale) - s0 + wrap + 1) (008E9067..008E9094).</summary>
    public static unsafe ResampleBlock? ResampleTaps(uint srcSize, uint dstSize, bool wrap)
    {
        if (srcSize == 0 || dstSize == 0) return null;
        float fm = (float)dstSize;
        float fn = (float)srcSize;
        float scale = fm / fn;
        float inv = Half / scale;
        float extra = wrap ? 1f : 0f;
        int size = 0x10;
        for (uint i = 0; i < srcSize; i++)
        {
            float s0 = ((float)i - Half) * scale;
            float reach = s0 + scale;
            reach -= s0;
            reach += extra;
            reach += One;
            size += (int)EnbX87.Ftol(reach) * 16 + 0xC;
        }
        byte* block = (byte*)EnbRetailHeap.AllocateMemory((uint)size);
        byte* at = block + 4;
        int current = 0;
        for (uint i = 0; i < srcSize; i++)
        {
            byte* part = at;
            at += 4;
            float w = 0f;
            float fi = (float)i;
            for (int h = 0; h < 2; h++)
            {
                float t = ((float)h + fi) - Half;
                float s0 = t * scale;
                float e = scale + s0;
                if (!wrap)
                {
                    if (s0 < 0f) s0 = 0f;
                    if (e > fm) e = fm;
                }
                int k = (int)EnbX87.Ftol(EnbX87.CrtFloor(s0));
                float fk = (float)k;
                while (fk < e)
                {
                    float hi = One + fk;
                    int index = k < 0 ? k + (int)dstSize : k < (int)dstSize ? k : k - (int)dstSize;
                    if (index != current)
                    {
                        if (w > Epsilon) at = PutTap(at, current, w);
                        w = 0f;
                        current = index;
                    }
                    float lo = fk;
                    if (fk < s0) lo = s0;
                    if (hi > e) hi = e;
                    float frac;
                    if (!wrap && t < 0f) frac = 1f;
                    else if (!wrap && t + One >= fn) frac = 0f;
                    else frac = (hi + lo) * inv - t;
                    if (h != 0) frac = 1f - frac;
                    w = (hi - lo) * frac + w;
                    k++;
                    fk = (float)k;
                }
            }
            if (w > Epsilon) at = PutTap(at, current, w);
            *(int*)part = (int)(at - part);
        }
        *(int*)block = (int)(at - block);
        return new ResampleBlock(block);
    }

    private static unsafe byte* PutTap(byte* at, int index, float weight)
    {
        *(ResampleTap*)at = new ResampleTap { Index = index, Weight = weight };
        return at + sizeof(ResampleTap);
    }

    private static ResampleAccumulator TakeAccumulator(ref ResampleAccumulator? free, int floats)
    {
        ResampleAccumulator a;
        if (free == null) a = new ResampleAccumulator { Buffer = new float[floats] };
        else
        {
            a = free;
            free = free.Next;
            Array.Clear(a.Buffer);
        }
        a.Weight = 0f;
        a.Next = null;
        return a;
    }

    /// <summary>008E9299 (both kinds 1, both depths 1): the general surface resampler. x taps from 008E8FF8(source
    /// width, destination width, wrap = filter bit 0x10000 clear), y taps (heights, bit 0x20000). For each source row
    /// with taps: an accumulator row (destination width float4, zeroed; from the free list or new) for each tapped
    /// destination row that has none; the source row read (vt+4); per source pixel, per y tap, per x tap each channel
    /// acc += (wx * wy) * src; then per y tap the accumulator's weight += wy and once 1e-5 + weight is at least 1 the row
    /// is written (vt+8) and the accumulator goes to the free list. Rows still open at the end are written in
    /// destination order.</summary>
    public int Triangle2D()
    {
        if (Dst.Kind != 1 || Src.Kind != 1 || Dst.Depth != 1 || Src.Depth != 1) return Fail;
        ref var d = ref Dst;
        ref var s = ref Src;
        var xs = ResampleTaps(s.Width, d.Width, ((Filter >> 16) & 1) == 0);
        if (xs is not { } xb) return Fail;
        var ys = ResampleTaps(s.Height, d.Height, ((Filter >> 17) & 1) == 0);
        if (ys is not { } yb)
        {
            xb.Free();
            return Fail;
        }
        try
        {
            var open = new ResampleAccumulator?[d.Height];
            ResampleAccumulator? free = null;
            int live = 0;
            var row = new float[s.Width * 4];
            byte* yPart = yb.First;
            for (uint sy = 0; sy < s.Height; sy++)
            {
                var yt = ResampleBlock.Taps(yPart, out yPart);
                if (yt.Length == 0) continue;
                foreach (var ye in yt)
                {
                    if (open[ye.Index] != null) continue;
                    var a = TakeAccumulator(ref free, (int)d.Width * 4);
                    live++;
                    open[ye.Index] = a;
                }
                s.ReadRow(sy, 0, row, 0);
                byte* xPart = xb.First;
                for (int sx = 0; sx < s.Width; sx++)
                {
                    var xt = ResampleBlock.Taps(xPart, out xPart);
                    int p = sx * 4;
                    foreach (var ye in yt)
                    {
                        var buf = open[ye.Index]!.Buffer;
                        foreach (var xe in xt)
                        {
                            float wt = xe.Weight * ye.Weight;
                            int o = xe.Index * 4;
                            buf[o] = wt * row[p] + buf[o];
                            buf[o + 1] = wt * row[p + 1] + buf[o + 1];
                            buf[o + 2] = wt * row[p + 2] + buf[o + 2];
                            buf[o + 3] = wt * row[p + 3] + buf[o + 3];
                        }
                    }
                }
                foreach (var ye in yt)
                {
                    var a = open[ye.Index]!;
                    float sum = ye.Weight + a.Weight;
                    a.Weight = sum;
                    if (Epsilon + sum >= One)
                    {
                        d.WriteRow((uint)ye.Index, 0, a.Buffer, 0);
                        open[ye.Index] = null;
                        live--;
                        a.Next = free;
                        free = a;
                    }
                }
            }
            if (live != 0)
            {
                for (uint y = 0; y < d.Height; y++)
                {
                    var a = open[y];
                    if (a == null) continue;
                    d.WriteRow(y, 0, a.Buffer, 0);
                    live--;
                    if (live == 0) break;
                }
            }
        }
        finally
        {
            yb.Free();
            xb.Free();
        }
        return 0;
    }

    /// <summary>008E964F (both kinds 1): the general volume resampler, 008E9299 with slices: z taps (depths, filter bit
    /// 0x40000) pick the accumulators (destination height * width float4); every source row of every source slice is
    /// read (vt+4); per source pixel, per z tap, per y tap, per x tap each channel acc[y][x] += ((wx * wz) * wy) * src;
    /// per z tap the weight += wz and at 1e-5 + weight of at least 1 the slice's rows are written (vt+8). Slices still
    /// open at the end are written in destination order, as retail does, each from the buffer of the accumulator its
    /// register last held (the last z tap's), and freed.</summary>
    public int Triangle3D()
    {
        if (Dst.Kind != 1 || Src.Kind != 1) return Fail;
        ref var d = ref Dst;
        ref var s = ref Src;
        var xs = ResampleTaps(s.Width, d.Width, ((Filter >> 16) & 1) == 0);
        if (xs is not { } xb) return Fail;
        var ys = ResampleTaps(s.Height, d.Height, ((Filter >> 17) & 1) == 0);
        if (ys is not { } yb)
        {
            xb.Free();
            return Fail;
        }
        var zs = ResampleTaps(s.Depth, d.Depth, ((Filter >> 18) & 1) == 0);
        if (zs is not { } zb)
        {
            yb.Free();
            xb.Free();
            return Fail;
        }
        try
        {
            var open = new ResampleAccumulator?[d.Depth];
            ResampleAccumulator? free = null;
            ResampleAccumulator? last = null;
            int live = 0;
            int rowFloats = (int)d.Width * 4;
            var row = new float[s.Width * 4];
            byte* zPart = zb.First;
            for (uint sz = 0; sz < s.Depth; sz++)
            {
                var zt = ResampleBlock.Taps(zPart, out zPart);
                foreach (var ze in zt)
                {
                    if (open[ze.Index] != null) continue;
                    var a = TakeAccumulator(ref free, (int)(d.Height * d.Width) * 4);
                    last = a;
                    live++;
                    open[ze.Index] = a;
                }
                byte* yPart = yb.First;
                for (uint sy = 0; sy < s.Height; sy++)
                {
                    var yt = ResampleBlock.Taps(yPart, out yPart);
                    s.ReadRow(sy, sz, row, 0);
                    byte* xPart = xb.First;
                    for (int sx = 0; sx < s.Width; sx++)
                    {
                        var xt = ResampleBlock.Taps(xPart, out xPart);
                        int p = sx * 4;
                        foreach (var ze in zt)
                        {
                            var buf = open[ze.Index]!.Buffer;
                            foreach (var ye in yt)
                            {
                                int rowAt = rowFloats * ye.Index;
                                foreach (var xe in xt)
                                {
                                    float wt = xe.Weight * ze.Weight * ye.Weight;
                                    int o = rowAt + xe.Index * 4;
                                    buf[o] = wt * row[p] + buf[o];
                                    buf[o + 1] = wt * row[p + 1] + buf[o + 1];
                                    buf[o + 2] = wt * row[p + 2] + buf[o + 2];
                                    buf[o + 3] = wt * row[p + 3] + buf[o + 3];
                                }
                            }
                        }
                    }
                }
                foreach (var ze in zt)
                {
                    var a = open[ze.Index]!;
                    last = a;
                    float sum = ze.Weight + a.Weight;
                    a.Weight = sum;
                    if (Epsilon + sum >= One)
                    {
                        for (uint y = 0; y < d.Height; y++) d.WriteRow(y, (uint)ze.Index, a.Buffer, rowFloats * (int)y);
                        open[ze.Index] = null;
                        live--;
                        a.Next = free;
                        free = a;
                    }
                }
            }
            if (live != 0)
            {
                for (uint z = 0; z < d.Depth; z++)
                {
                    if (open[z] == null) continue;
                    for (uint y = 0; y < d.Height; y++) d.WriteRow(y, z, last!.Buffer, rowFloats * (int)y);
                    live--;
                    if (live == 0) break;
                }
            }
        }
        finally
        {
            zb.Free();
            yb.Free();
            xb.Free();
        }
        return 0;
    }
}
