using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>The D3DX linear volume filter 008EBC04. The blit reaches it only when 008EB8C3 cannot allocate, so these
/// call it on the blit context directly, on L8 volumes: with weights of 0.5 the result is the mean of the taps, which
/// the L8 codec writes back exactly when it is whole.</summary>
[Collection("RetailRenderStatics")]
public sealed unsafe class EnbD3DXLinearVolumeTests
{
    private static TestCodec Volume(byte[] bits, int width, int height, int depth) => TestCodec.Make(new EnbD3DXPixelBlock
    {
        Bits = bits,
        Format = 0x32,
        Pitch = width,
        SlicePitch = width * height,
        Right = width,
        Bottom = height,
        Back = depth,
    })!;

    private static int Run(byte[] dst, int dw, int dh, int dd, byte[] src, int sw, int sh, int sd, uint filter)
        => new EnbD3DXBlit { DstCodec = Volume(dst, dw, dh, dd), SrcCodec = Volume(src, sw, sh, sd), Filter = filter }.Linear3D();

    [Fact]
    public void ADepthOfFourHalvesThroughTheWrappedSliceTaps()
    {
        var dst = new byte[2];
        Assert.Equal(0, Run(dst, 1, 1, 2, [8, 20, 40, 100], 1, 1, 4, 3));
        Assert.Equal(new byte[] { 54, 30 }, dst);
    }

    [Fact]
    public void TheWMirrorBitClampsTheSliceTaps()
    {
        var dst = new byte[2];
        Assert.Equal(0, Run(dst, 1, 1, 2, [8, 20, 40, 100], 1, 1, 4, 3 | 0x40000));
        Assert.Equal(new byte[] { 8, 30 }, dst);
    }

    [Fact]
    public void RowsAndSlicesWeighTogether()
    {
        var dst = new byte[2];
        Assert.Equal(0, Run(dst, 1, 2, 1, [0, 8, 16, 24, 40, 48, 56, 100], 1, 4, 2, 3));
        Assert.Equal(new byte[] { 41, 32 }, dst);
    }

    /// <summary>A source whose bits end too early throws in its row: the rows and the tap tables of the three volume filters that
    /// lie on the heap (008EB449, 008EBC04, 008E964F) go back all the same.</summary>
    [Theory]
    [InlineData(5)]
    [InlineData(3)]
    [InlineData(4)]
    public void ARowThatThrowsLeavesNoBlock(uint filter)
    {
        // The first two rows are there, so it is on its way when it stops.
        var blit = new EnbD3DXBlit { DstCodec = Volume(new byte[2], 2, 1, 1), SrcCodec = Volume(new byte[8], 4, 2, 2), Filter = filter };
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint before = heap->GetUsedBlocks(), asked = heap->FrameBlocks;
        Assert.ThrowsAny<Exception>(() => { _ = filter switch { 5 => blit.BoxHalf3D(), 3 => blit.Linear3D(), _ => blit.Triangle3D() }; });
        Assert.True(heap->FrameBlocks >= asked + 2);
        Assert.Equal(before, heap->GetUsedBlocks());
    }

    [Fact]
    public void OtherFiltersFail()
        => Assert.Equal(EnbD3DXSurface.Fail, Run(new byte[1], 1, 1, 1, [0, 0], 1, 1, 2, 5));
}
