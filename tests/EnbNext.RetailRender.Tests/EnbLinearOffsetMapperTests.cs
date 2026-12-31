using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace EnbNext.RetailRender.Tests;

// The mappers stamp the sync time (DAT_00BFAE3C) from the asset manager global that other tests set.
[Collection("RetailRenderStatics")]
public sealed class EnbLinearOffsetMapperTests
{
    private static EnbDX8Wrapper Dx8(uint now)
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        dx8.SetSyncTime(now);
        return dx8;
    }

    private static EnbMapperArgs Args(string text) => EnbMapperArgs.FromText(text);

    [Fact]
    public void TheConstructorReadsItsKeys()
    {
        var m = new EnbLinearOffsetMapperClass(Args("UPerSec=-1000\nVPerSec=500\nUOffset=-0.5\nVOffset=0.75\nClampFix=yes\nUScale=3"), 4, 100);
        Assert.Equal((1u, 3f, 1f), (m.Stage, m.UScale, m.VScale));
        Assert.Equal((1f, -0.5f), (m.UPerMs, m.VPerMs));
        Assert.Equal((-0.5f, 0.75f, -0.5f, 0.75f), (m.UOffset, m.VOffset, m.UCurrent, m.VCurrent));
        Assert.Equal((100u, true), (m.Time, m.ClampFix));
        Assert.Equal(-0.001f, BitConverter.UInt32BitsToSingle(0xBA83126F));
        Assert.True(m.IsTimeVariant());
    }

    [Fact]
    public void TheMatrixWrapsTheOffsetsWithFloor()
    {
        var m = new EnbLinearOffsetMapperClass(Args("UPerSec=-1000\nVPerSec=500\nUOffset=-0.5\nVOffset=0.75"), 0, 100);
        var matrix = m.ComputeTextureMatrix(Dx8(103));
        // u = 3 * 1 - 0.5 = 2.5, floor 2: 0.5; v = 3 * -0.5 + 0.75 = -0.75, floor -1: 0.25.
        Assert.Equal((0.5f, 0.25f, 103u), (m.UCurrent, m.VCurrent, m.Time));
        var expected = Matrix4x4.Identity;
        expected.M13 = 0.5f;
        expected.M23 = 0.25f;
        Assert.Equal(expected, matrix);
    }

    [Fact]
    public void ClampFixHoldsTheOffsetsInsideTheScales()
    {
        var m = new EnbLinearOffsetMapperClass(Args("UPerSec=-1000\nVPerSec=1000\nUScale=2\nClampFix=1"), 0, 0);
        m.ComputeTextureMatrix(Dx8(10));
        Assert.Equal((2f, -1f), (m.UCurrent, m.VCurrent));
    }

    [Fact]
    public void ResetZeroesTheRunningOffsetsAndACloneStartsFromTheConfiguredOnes()
    {
        var m = new EnbLinearOffsetMapperClass(Args("UOffset=0.25\nVOffset=0.5\nUPerSec=-1000"), 1, 0);
        m.ComputeTextureMatrix(Dx8(2));
        var clone = Assert.IsType<EnbLinearOffsetMapperClass>(m.Clone());
        Assert.Equal((0.25f, 0.5f, 0u, 1u), (clone.UCurrent, clone.VCurrent, clone.Time, clone.Stage));
        m.Reset(50);
        Assert.Equal((0f, 0f, 50u), (m.UCurrent, m.VCurrent, m.Time));
    }

    [Fact]
    public void TheScreenMapperProjectsThroughTheDevicesProjection()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(1f, 1.5f, 1f, 100f);
        dx8.SetTransformCached(3, projection);
        var m = new EnbScreenMapperClass(Args("UScale=2\nVScale=4\nUOffset=0.25\nClampFix=1"), 0, 0);
        int calls = dx8.CallCount;
        var matrix = m.ComputeTextureMatrix(dx8);
        Assert.Equal(1, dx8.CallCount - calls);
        // The device holds the transpose of what 00511E00 was given; 00938840 transposes it back.
        for (int j = 0; j < 4; j++)
        {
            Assert.Equal(projection[3, j] * 0.25f + 2f * projection[0, j], matrix[0, j]);
            Assert.Equal(projection[3, j] * 0f + 4f * projection[1, j], matrix[1, j]);
            Assert.Equal(projection[2, j], matrix[2, j]);
        }
        device.Calls.Clear();
        m.Apply(dx8, 0);
        Assert.Contains("SetTextureStageState 0 B 20000", device.Calls);
        Assert.Contains("SetTextureStageState 0 18 103", device.Calls);
    }

    [Fact]
    public void TheAttrBytesMakeTheScreenAndLinearOffsetMappers()
    {
        var info = new byte[0x20];
        BinaryPrimitives.WriteUInt32LittleEndian(info, 0x30000 | 0x400);
        var chunks = ByteFile.Chunk(0x2F, Encoding.ASCII.GetBytes("VPerSec=-2000\0"))
            .Concat(ByteFile.Chunk(0x2D, info)).ToArray();
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Container(0x2B, chunks)));
        Assert.True(loader.OpenChunk());
        var vm = new EnbVertexMaterialClass();
        Assert.Equal(0, vm.Load(loader));
        Assert.IsType<EnbScreenMapperClass>(vm.Mappers[0]);
        var stage1 = Assert.IsType<EnbLinearOffsetMapperClass>(vm.Mappers[1]);
        Assert.Equal((1u, 2f), (stage1.Stage, stage1.VPerMs));
    }

    [Fact]
    public void MulU32RoundsTheExactProductOnce()
    {
        Assert.Equal(1.5f, EnbX87.MulU32(3, 0.5f));
        Assert.Equal(2147483648f, EnbX87.MulU32(0x80000001, 1f));
        // 0xFFFFFFFF * 1.5f = 6442450942.5, nearest float 6442450944.
        Assert.Equal(6442450944f, EnbX87.MulU32(0xFFFFFFFF, 1.5f));
        Assert.Equal(-6442450944f, EnbX87.MulU32(0xFFFFFFFF, -1.5f));
    }
}
