using System.Buffers.Binary;

namespace EnbNext.RetailRender.Tests;

// The mappers stamp the sync time (DAT_00BFAE3C) from the asset manager global that other tests set.
[Collection("RetailRenderStatics")]
public sealed class EnbRandomMapperTests
{
    private static EnbDX8Wrapper Dx8(uint now)
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        dx8.SetSyncTime(now);
        return dx8;
    }

    [Fact]
    public void TheGeneratorSeededWith0x1105GivesTheReferenceSequence()
    {
        var random = new EnbRandomGenerator(0x1105);
        Assert.Equal(0x270, random.Index);
        Assert.Equal(new uint[] { 0xD13C8AF5, 0xFFC27482, 0x82A6958B, 0x21AC240A, 0x09110BBA },
            Enumerable.Range(0, 5).Select(_ => random.NextUInt32()).ToArray());
        for (int i = 5; i < 700; i++) random.NextUInt32();
        // The 701st draw comes from the second twist.
        Assert.Equal(0x0C571EB2u, random.NextUInt32());
    }

    [Fact]
    public void SeedZeroBecomes0x1117AndTheFloatIsTheDrawTimesTwoToTheMinus32()
    {
        var zero = new EnbRandomGenerator(0);
        var named = new EnbRandomGenerator(0x1117);
        Assert.Equal(named.NextUInt32(), zero.NextUInt32());
        var a = new EnbRandomGenerator(0x1105);
        Assert.Equal((float)0xD13C8AF5u * (1f / 4294967296f), a.NextFloat());
    }

    [Fact]
    public void TheConstructorReadsItsKeysAndDrawsThreeValues()
    {
        var m = new EnbRandomMapperClass(EnbMapperArgs.FromText("FPS=2\nUPerSec=1000\nVPerSec=-500\nUScale=2"), 3, 40);
        Assert.Equal((1u, 2f * 0.001f, 1f, -0.5f, 40u, 0f), (m.Stage, m.StepsPerMs, m.UPerMs, m.VPerMs, m.Time, m.Accumulated));
        Assert.InRange(m.Angle, 0f, 6.2831855f);
        Assert.InRange(m.U, 0f, 1f);
        Assert.InRange(m.V, 0f, 1f);
        Assert.True(m.IsTimeVariant());
        Assert.False(m.NeedsNormals());
    }

    [Fact]
    public void TheMatrixRotatesByTheAngleAndDriftsTheOffsetsModuloOne()
    {
        var m = new EnbRandomMapperClass(EnbMapperArgs.FromText("FPS=1\nUPerSec=1000\nVPerSec=-1000\nUScale=2\nVScale=3"), 0, 0);
        var (angle, u, v) = (m.Angle, m.U, m.V);
        var matrix = m.ComputeTextureMatrix(Dx8(400));
        // 0.4 of a step: no new draw.
        Assert.Equal((angle, 400f), (m.Angle, m.Accumulated));
        Assert.Equal((float)(Math.Cos(angle) * 2), matrix.M11);
        Assert.Equal(-(float)(Math.Sin(angle) * 3), matrix.M12);
        Assert.Equal((float)(Math.Sin(angle) * 2), matrix.M21);
        Assert.Equal((float)(Math.Cos(angle) * 3), matrix.M22);
        Assert.Equal((400f + u) % 1f, matrix.M13);
        Assert.Equal((-400f + v) % 1f, matrix.M23);
        m.ComputeTextureMatrix(Dx8(1500));
        // One whole step: three new draws, one step's ms taken off.
        Assert.Equal(1500f - EnbX87.DivI32(1, 0.001f), m.Accumulated);
        Assert.NotEqual((angle, u, v), (m.Angle, m.U, m.V));
        var drawn = (m.Angle, m.U, m.V);
        m.Reset(2000);
        Assert.Equal((0f, 2000u, drawn), (m.Accumulated, m.Time, (m.Angle, m.U, m.V)));
    }

    [Fact]
    public void AZeroRateNeverRedrawsAndACloneDrawsAfresh()
    {
        var m = new EnbRandomMapperClass(EnbMapperArgs.FromText("UScale=1"), 1, 0);
        var drawn = (m.Angle, m.U, m.V);
        m.ComputeTextureMatrix(Dx8(100000));
        Assert.Equal(drawn, (m.Angle, m.U, m.V));
        var clone = Assert.IsType<EnbRandomMapperClass>(m.Clone());
        Assert.Equal((1u, 0f), (clone.Stage, clone.Accumulated));
        Assert.NotEqual(drawn, (clone.Angle, clone.U, clone.V));
    }

    [Fact]
    public void TheAttrByteMakesTheRandomMapper()
    {
        var info = new byte[0x20];
        BinaryPrimitives.WriteUInt32LittleEndian(info, 0x1000);
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Container(0x2B, ByteFile.Chunk(0x2D, info))));
        Assert.True(loader.OpenChunk());
        var vm = new EnbVertexMaterialClass();
        Assert.Equal(0, vm.Load(loader));
        Assert.Equal(1u, Assert.IsType<EnbRandomMapperClass>(vm.Mappers[1]).Stage);
    }
}
