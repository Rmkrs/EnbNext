using System.Buffers.Binary;

namespace EnbNext.RetailRender.Tests;

/// <summary>The codecs' vt+0 scalar-deleting destructors (008F205D, the 008F1E74 family 008F4A07..008F5002, the DXTn
/// 008F57EE..008F5872 through 008F5068) called where 008EC251 deletes them, and the DXTn block copy 008E9B9E that
/// 008EABD5 takes for a destination without per-pixel bits.</summary>
public sealed unsafe class EnbRetailFaithfulD3DXDxtLifetimeTests
{
    private static EnbD3DXPixelBlock Block(uint format, byte[] bits, int pitch, int width = 4, int height = 4) => new()
    {
        Bits = bits, Format = format, Pitch = pitch, SlicePitch = bits.Length,
        SurfaceRight = width, SurfaceBottom = height, SurfaceBack = 1,
        Left = 0, Top = 0, Right = width, Bottom = height, Front = 0, Back = 1,
    };

    [Fact]
    public void DxtToDxtCopiesTheBlocks()
    {
        var from = new byte[16];
        for (int i = 0; i < 16; i++) from[i] = (byte)(i * 7 + 1);
        var to = new byte[16];
        // 8 x 4 DXT1: two blocks in one block row.
        int hr = EnbD3DXSurface.Blit(Block(0x31545844, to, 16, 8), Block(0x31545844, from, 16, 8), 1);
        Assert.Equal(0, hr);
        Assert.Equal(from, to);
    }

    [Fact]
    public void AMisalignedBoxIsNotABlockCopy()
    {
        var src = Block(0x31545844, new byte[8], 8);
        var dst = Block(0x31545844, new byte[8], 8);
        src.Left = 1;
        dst.Left = 1;
        var ctx = new EnbD3DXBlit { SrcCodec = TestCodec.Make(src)!, DstCodec = TestCodec.Make(dst)!, Filter = 1 };
        Assert.Equal(unchecked((int)0x80004005), ctx.CopyBlocks());
    }

    [Fact]
    public void DeletingTheDestinationFlushesTheConvertedRows()
    {
        var from = new byte[64];
        for (int i = 0; i < 16; i++) BinaryPrimitives.WriteUInt32LittleEndian(from.AsSpan(i * 4), 0xFFFF0000);
        var to = new byte[8];
        int hr = EnbD3DXSurface.Blit(Block(0x31545844, to, 8), Block(0x15, from, 16), 1);
        Assert.Equal(0, hr);
        Assert.Equal(new byte[] { 0x00, 0xF8, 0x00, 0xF8, 0, 0, 0, 0 }, to);
    }

    [Fact]
    public void TheDxtDestructorFlushesAndFreesTheRows()
    {
        var bits = new byte[8];
        var c = TestCodec.Make(Block(0x31545844, bits, 8))!;
        var row = new[] { 1f, 0f, 0f, 1f, 1f, 0f, 0f, 1f, 1f, 0f, 0f, 1f, 1f, 0f, 0f, 1f };
        for (uint y = 0; y < 4; y++) c.WriteRow(y, 0, row, 0);
        c.Destruct();
        Assert.Equal(0u, c.Dirty);
        Assert.Equal(new byte[] { 0x00, 0xF8, 0x00, 0xF8, 0, 0, 0, 0 }, bits);
    }

}
