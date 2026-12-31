using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// The mappers stamp the sync time (DAT_00BFAE3C) from the asset manager global that other tests set.
[Collection("RetailRenderStatics")]
public sealed class EnbRemainingMapperTests
{
    private static EnbDX8Wrapper Dx8(uint now, RecordingDX8Device? device = null)
    {
        var dx8 = new EnbDX8Wrapper(device ?? new RecordingDX8Device()) { Caps = TestCaps.Make() };
        dx8.SetSyncTime(now);
        return dx8;
    }

    private static EnbMapperArgs Args(string text) => EnbMapperArgs.FromText(text);

    [Theory]
    [InlineData(0x10000u, typeof(EnbEnvironmentMapperClass))]
    [InlineData(0x20000u, typeof(EnbClassicEnvironmentMapperClass))]
    [InlineData(0x30000u, typeof(EnbScreenMapperClass))]
    [InlineData(0x40000u, typeof(EnbLinearOffsetMapperClass))]
    [InlineData(0x60000u, typeof(EnbScaleTextureMapperClass))]
    [InlineData(0x70000u, typeof(EnbGridMapperClass))]
    [InlineData(0x80000u, typeof(EnbRotateMapperClass))]
    [InlineData(0x90000u, typeof(EnbSineMapperClass))]
    [InlineData(0xA0000u, typeof(EnbStepMapperClass))]
    [InlineData(0xB0000u, typeof(EnbZigZagMapperClass))]
    [InlineData(0xC0000u, typeof(EnbAxisClassicEnvironmentMapperClass))]
    [InlineData(0xD0000u, typeof(EnbAxisEnvironmentMapperClass))]
    [InlineData(0xE0000u, typeof(EnbGridClassicEnvironmentMapperClass))]
    [InlineData(0xF0000u, typeof(EnbGridEnvironmentMapperClass))]
    [InlineData(0x100000u, typeof(EnbRandomMapperClass))]
    [InlineData(0x110000u, typeof(EnbScrollingEnvironmentMapperClass))]
    [InlineData(0x120000u, typeof(EnbBumpEnvironmentMapperClass))]
    [InlineData(0x130000u, typeof(EnbAxisGridClassicMapperClass))]
    [InlineData(0x140000u, typeof(EnbAxisGridMapperClass))]
    public void EveryIdTheSwitchKnowsMakesItsMapper(uint attr, Type type)
    {
        var info = new byte[0x20];
        BinaryPrimitives.WriteUInt32LittleEndian(info, attr | ((attr >> 8) & 0xFF00));
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Container(0x2B, ByteFile.Chunk(0x2D, info))));
        Assert.True(loader.OpenChunk());
        var vm = new EnbVertexMaterialClass();
        Assert.Equal(0, vm.Load(loader));
        Assert.IsType(type, vm.Mappers[0]);
        Assert.IsType(type, vm.Mappers[1]);
        Assert.Equal(1u, vm.Mappers[1]!.Stage);
    }

    [Theory]
    [InlineData("\nAxis=X", 0f, 0.5f, 0f, 0f, 0f, 0.5f)]
    [InlineData("\nAxis=y", 0.5f, 0f, 0f, 0f, 0f, 0.5f)]
    [InlineData("", 0.5f, 0f, 0f, 0f, 0.5f, 0f)]
    public void TheAxisProjectionHalfBiasesTheOtherTwoAxes(string axis, float m11, float m12, float m13, float m21, float m22, float m23)
    {
        var matrix = new EnbAxisEnvironmentMapperClass(Args("UScale=3" + axis), 0).ComputeTextureMatrix(Dx8(0));
        var expected = new Matrix4x4(m11, m12, m13, 0.5f, m21, m22, m23, 0.5f, 0, 0, 1f, 0, 0, 0, 0, 1f);
        Assert.Equal(expected, matrix);
    }

    [Fact]
    public void TheAxisProjectionTurnsThroughTheCachedView()
    {
        var view = Matrix4x4.CreateRotationY(0.75f) * Matrix4x4.CreateTranslation(1, 2, 3);
        var dx8 = Dx8(0);
        dx8.SetViewTransform(view);
        var m = new EnbAxisClassicEnvironmentMapperClass(Args("Axis=Z"), 0);
        var matrix = m.ComputeTextureMatrix(dx8);
        Assert.Equal((view.M11 * 0.5f, view.M12 * 0.5f, view.M13 * 0.5f), (matrix.M11, matrix.M12, matrix.M13));
        Assert.Equal((view.M21 * 0.5f, view.M22 * 0.5f, view.M23 * 0.5f), (matrix.M21, matrix.M22, matrix.M23));
        Assert.Equal((view.M31, view.M32, view.M33), (matrix.M31, matrix.M32, matrix.M33));
        Assert.Equal((0.5f, 0.5f, 0f, 1f), (matrix.M14, matrix.M24, matrix.M34, matrix.M44));
        Assert.False(m.IsTimeVariant());
        Assert.True(m.NeedsNormals());
        Assert.Equal(2, Assert.IsType<EnbAxisClassicEnvironmentMapperClass>(m.Clone()).Axis);
        var device = new RecordingDX8Device();
        var applyTo = Dx8(0, device);
        m.Apply(applyTo, 0);
        new EnbAxisEnvironmentMapperClass(Args(""), 1).Apply(applyTo, 0);
        Assert.Contains("SetTextureStageState 0 B 10000", device.Calls);
        Assert.Contains("SetTextureStageState 1 B 30000", device.Calls);
    }

    [Fact]
    public void TheScrollingMapperRunsVAndWrapsIt()
    {
        var m = new EnbScrollingEnvironmentMapperClass(Args("VPerSec=2\nVStart=0.25"), 0, 0);
        Assert.Equal((2f, 0.25f, false), (m.VPerSec, m.V, m.UseReflect));
        var matrix = m.ComputeTextureMatrix(Dx8(500));
        // 0.5 s * 2 + 0.25 = 1.25, floor 1: 0.25.
        Assert.Equal(0.25f, m.V);
        var expected = new Matrix4x4();
        expected.M13 = 0.5f;
        expected.M14 = 0.5f;
        expected.M24 = 0.25f;
        expected.M33 = 1f;
        expected.M44 = 1f;
        Assert.Equal(expected, matrix);
        Assert.Equal(0.25f, Assert.IsType<EnbScrollingEnvironmentMapperClass>(m.Clone()).V);
        m.Reset(700);
        Assert.Equal((0f, 700u), (m.V, m.Time));
        var device = new RecordingDX8Device();
        new EnbScrollingEnvironmentMapperClass(Args("UseReflect=yes"), 0, 0).Apply(Dx8(0, device), 0);
        new EnbScrollingEnvironmentMapperClass(Args(""), 1, 0).Apply(Dx8(0, device), 0);
        Assert.Contains("SetTextureStageState 0 B 30000", device.Calls);
        Assert.Contains("SetTextureStageState 1 B 10000", device.Calls);
    }

    [Fact]
    public void TheBumpMapperSetsItsRotatedBumpMatrix()
    {
        var device = new RecordingDX8Device();
        var dx8 = Dx8(0, device);
        var m = new EnbBumpEnvironmentMapperClass(Args("BumpRotation=0.25\nBumpScale=2\nUPerSec=1000"), 0, 0);
        Assert.Equal((0.25f * 6.2831855f, 2f, -1f), (m.BumpRotation, m.BumpScale, m.UPerMs));
        Assert.False(m.NeedsNormals());
        m.Apply(dx8, 3);
        Assert.Contains("SetTextureStageState 0 B 3", device.Calls);
        Assert.Contains("SetTextureStageState 0 7 40000000", device.Calls);
        Assert.Contains("SetTextureStageState 0 8 80000000", device.Calls);
        Assert.Contains("SetTextureStageState 0 A 40000000", device.Calls);
        dx8.SetSyncTime(1000);
        m.Apply(dx8, 3);
        Assert.Equal(EnbX87.MulU32(1000, m.BumpRotation) * 0.001f, m.BumpAngle);
        Assert.Equal((1000u, 1000u), (m.BumpTime, m.Time));
        var clone = Assert.IsType<EnbBumpEnvironmentMapperClass>(m.Clone());
        Assert.Equal((0f, 2f), (clone.BumpAngle, clone.BumpScale));
    }

    [Fact]
    public void TheAxisGridClassicMapperUsesTheCameraSpaceNormal()
    {
        var device = new RecordingDX8Device();
        var m = new EnbAxisGridClassicMapperClass(Args("Axis=y"), 0, 0);
        m.Apply(Dx8(0, device), 0);
        Assert.Contains("SetTextureStageState 0 B 10000", device.Calls);
        Assert.Equal(1, Assert.IsType<EnbAxisGridClassicMapperClass>(m.Clone()).Axis);
    }

    [Theory]
    [InlineData(2.5f, 2)]
    [InlineData(-2.5f, -3)]
    [InlineData(-2f, -2)]
    [InlineData(-0.25f, -1)]
    [InlineData(0.75f, 0)]
    [InlineData(0f, 0)]
    [InlineData(1023.75f, 1023)]
    public void TheInlinedFloorMatchesFloor(float value, int expected)
        => Assert.Equal(expected, EnbFastSineTable.FloatToIntFloor(value));

    [Fact]
    public void TheSineTableHoldsAQuarterTurnAt256()
    {
        Assert.Equal(1024, EnbFastSineTable.Sines.Length);
        Assert.Equal(0, EnbFastSineTable.FloatToIntFloor(-0f));
        Assert.Equal((0f, 1f), (EnbFastSineTable.Sines[0], EnbFastSineTable.Sines[256]));
        Assert.Equal(EnbFastSineTable.Sines[1] * 0.5f, EnbFastSineTable.Lookup(0.5f));
    }
}
