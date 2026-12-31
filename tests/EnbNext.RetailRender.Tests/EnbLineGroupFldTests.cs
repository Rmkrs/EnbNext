using System.Buffers.Binary;
using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>0097C360: the FLD / FSTP copies (head colour constants, size and u from their arrays) store a signalling
/// NaN quiet; the MOV copies (size and u constants) keep its bits.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbLineGroupFldTests
{
    private const uint Signalling = 0x7F812345;
    private const uint Quiet = 0x7FC12345;

    private static EnbLineGroupClass Group(EnbShareBuffer<float> sizes, EnbShareBuffer<float> us)
    {
        var g = new EnbLineGroupClass();
        g.SetMode(0);
        var pos = EnbShareBuffer<Vector3>.MakeZeroed(1);
        var tails = EnbShareBuffer<Vector3>.MakeZeroed(1);
        pos[0] = new Vector3(1f, 2f, 3f);
        g.SetArrays(pos, tails, default, default, default, sizes, us, 1);
        g.SetDefaultSize(1f);
        g.SetDefaultU(0.5f);
        return g;
    }

    // The signalling NaN read from memory at run time (a folded constant could reach the code already quiet).
    private static readonly byte[] SignallingBytes = BitConverter.GetBytes(Signalling);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static float SNaN() => BinaryPrimitives.ReadSingleLittleEndian(SignallingBytes);

    private static uint Word(byte[] vb, int at) => BinaryPrimitives.ReadUInt32LittleEndian(vb.AsSpan(at));

    [Fact]
    public void FldFstpQuietsOnlySignallingNaN()
    {
        Assert.Equal(unchecked((int)Quiet), EnbX87.FldFstp(unchecked((int)Signalling)));
        Assert.Equal(unchecked((int)0xFF812345u | 0x400000), EnbX87.FldFstp(unchecked((int)0xFF812345u)));
        Assert.Equal(unchecked((int)Quiet), EnbX87.FldFstp(unchecked((int)Quiet)));
        Assert.Equal(0x7F800000, EnbX87.FldFstp(0x7F800000));
        Assert.Equal(1, EnbX87.FldFstp(1));
        Assert.Equal(0x3F800000, EnbX87.FldFstp(0x3F800000));
    }

    [Fact]
    public void SignallingNaNSizeGivesQuietNaNPositions()
    {
        var g = Group(default, default);
        g.SetDefaultSize(SNaN());
        var vb = new byte[4 * 0x2C];
        g.FillVertices(vb, [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ]);
        Assert.Equal(Quiet, Word(vb, 0x2C));
        Assert.Equal(Quiet, Word(vb, 0x2C + 4));
        Assert.Equal(Quiet, Word(vb, 0x2C + 8));
    }

    [Fact]
    public void SignallingNaNSizeFromTheArrayGivesQuietNaNPositions()
    {
        var sizes = EnbShareBuffer<float>.MakeZeroed(1);
        sizes[0] = SNaN();
        var g = Group(sizes, default);
        var vb = new byte[4 * 0x2C];
        g.FillVertices(vb, [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ]);
        Assert.Equal(Quiet, Word(vb, 0x2C));
        Assert.Equal(Quiet, Word(vb, 0x58 + 4));
    }

    [Fact]
    public void UFromTheArrayIsStoredQuiet()
    {
        var us = EnbShareBuffer<float>.MakeZeroed(1);
        us[0] = SNaN();
        var g = Group(default, us);
        var vb = new byte[4 * 0x2C];
        g.FillVertices(vb, [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ]);
        for (int v = 0; v < 4; v++) Assert.Equal(Quiet, Word(vb, v * 0x2C + 0x1C));
    }

    [Fact]
    public void UConstantIsCopiedByMov()
    {
        var g = Group(default, default);
        g.SetDefaultU(SNaN());
        var vb = new byte[4 * 0x2C];
        g.FillVertices(vb, [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ]);
        for (int v = 0; v < 4; v++) Assert.Equal(Signalling, Word(vb, v * 0x2C + 0x1C));
    }
}
