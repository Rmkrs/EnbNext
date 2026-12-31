using System.Reflection;
using System.Runtime.InteropServices;

namespace EnbNext.RetailRender.Tests;

/// <summary>A D3DX codec (008F5164) for a test: it holds the block's bits in place for the rest of the test run, which 008EC251
/// does for the time of the blit, and names the codec's fields.</summary>
internal sealed unsafe class TestCodec
{
    private readonly EnbD3DXCodec* _codec;
    private readonly byte[] _bits;

    private TestCodec(EnbD3DXCodec* codec, byte[] bits) { _codec = codec; _bits = bits; }

    /// <summary>The codec of the block's format, null when 008F5164 has none.</summary>
    public static TestCodec? Make(EnbD3DXPixelBlock block)
    {
        Assert.True(MemoryMarshal.TryGetArray<byte>(block.Bits, out var bits) || block.Bits.IsEmpty);
        var array = bits.Array ?? [];
        var held = GCHandle.Alloc(array, GCHandleType.Pinned);
        var codec = EnbD3DXSurface.CreateCodec(block, new((byte*)held.AddrOfPinnedObject(), array.Length));
        if (codec == null) return null;
        var made = new TestCodec(codec, array);
        // A cached row holds what the memory held. A test that reads one before anything wrote it finds this, every time.
        if (made.IsDxt) for (uint row = 0; row < 4; row++) new Span<float>(made.Dxt->Rows[row], (int)made.Dxt->CacheWidth * 4).Fill(Unwritten);
        else if (made.IsYuv) new Span<float>(made.Yuv->Cache, (int)made.Yuv->CacheWidth * 4).Fill(Unwritten);
        return made;
    }

    public static implicit operator EnbD3DXCodec*(TestCodec codec) => codec._codec;

    private EnbD3DXDxtCodec* Dxt => (EnbD3DXDxtCodec*)_codec;
    private EnbD3DXYuvCodec* Yuv => (EnbD3DXYuvCodec*)_codec;
    private const float Unwritten = 0.7331f;
    private bool IsDxt => _codec->Format is 0x31545844 or 0x32545844 or 0x33545844 or 0x34545844 or 0x35545844;
    private bool IsYuv => _codec->Format is 0x59565955 or 0x32595559;

    /// <summary>Whether the codec has the vtable of this class.</summary>
    public bool Is(Type type) => _codec->Vt == (EnbD3DXCodecVt*)Pointer.Unbox(type.GetField("Table")!.GetValue(null)!);

    public uint Width => _codec->Width;
    public uint Height => _codec->Height;
    public int Kind => _codec->Kind;
    public uint HasBits => _codec->HasBits;
    public uint HasPalette => _codec->HasPalette;
    public uint BytesPerPixel => _codec->BytesPerPixel;
    public byte[] Bits => _bits;
    public float* DitherTable { set => _codec->DitherTable = value; }
    public uint CacheLeft => IsYuv ? Yuv->CacheLeft : Dxt->CacheLeft;
    public uint CacheRight => IsYuv ? Yuv->CacheRight : Dxt->CacheRight;
    public uint CacheWidth => IsYuv ? Yuv->CacheWidth : Dxt->CacheWidth;
    public uint CacheTop => IsYuv ? Yuv->CacheTop : Dxt->CacheTop;
    public uint CacheBottom => IsYuv ? Yuv->CacheBottom : Dxt->CacheBottom;
    public uint Allocated => IsYuv ? Yuv->Allocated : Dxt->Allocated;
    public uint Dirty => IsYuv ? Yuv->Dirty : Dxt->Dirty;
    public uint LumaShift => Yuv->LumaShift;
    public uint ChromaShift => Yuv->ChromaShift;
    public uint SmallSurface => Dxt->SmallSurface;
    public uint LastColumn => Dxt->LastColumn;
    public uint LastRow => Dxt->LastRow;
    /// <summary>The cached row of a YUV codec.</summary>
    public float[] Cache => new Span<float>(Yuv->Cache, (int)CacheWidth * 4).ToArray();
    /// <summary>A cached row of a DXT codec.</summary>
    public float[] Row(uint row) => new Span<float>(Dxt->Rows[row], (int)CacheWidth * 4).ToArray();

    public void ReadRow(uint y, uint z, Span<float> buffer, int at) => _codec->ReadRow(y, z, buffer, at);
    public void WriteRow(uint y, uint z, Span<float> buffer, int at) => _codec->WriteRow(y, z, buffer, at);
    public int Flush() => IsYuv ? Yuv->Flush() : Dxt->Flush();

    /// <summary>vt+0 with flags 0: the destructor without the free, so its fields can still be read.</summary>
    public void Destruct() => _codec->ScalarDeletingDestructor(0);
}
