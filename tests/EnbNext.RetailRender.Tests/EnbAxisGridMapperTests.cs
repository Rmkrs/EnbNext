using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// The mappers stamp the sync time (DAT_00BFAE3C) from the asset manager global that other tests set.
[Collection("RetailRenderStatics")]
public sealed class EnbAxisGridMapperTests
{
    private static EnbDX8Wrapper Dx8(uint now, RecordingDX8Device? device = null)
    {
        var dx8 = new EnbDX8Wrapper(device ?? new RecordingDX8Device()) { Caps = TestCaps.Make() };
        dx8.SetSyncTime(now);
        return dx8;
    }

    private static EnbAxisGridMapperClass Make(string axis)
        => new(EnbMapperArgs.FromText("FPS=10\nLog2Width=1" + axis), 0, 0);

    [Theory]
    [InlineData("", 2)]
    [InlineData("\nAxis=x", 0)]
    [InlineData("\nAxis=Yes", 1)]
    [InlineData("\nAxis=W", 2)]
    public void TheAxisIsTheFirstCharacterOfItsKey(string axis, int expected)
    {
        var m = Make(axis);
        Assert.Equal(expected, m.Axis);
        Assert.Equal((4u, 100, 0.5f), (m.Last, m.Period, m.Step));
        Assert.True(m.NeedsNormals());
        Assert.Equal(expected, Assert.IsType<EnbAxisGridMapperClass>(m.Clone()).Axis);
    }

    [Theory]
    [InlineData("\nAxis=X", 0f, 0.25f, 0f, 0f, 0f, 0.25f)]
    [InlineData("\nAxis=Y", 0.25f, 0f, 0f, 0f, 0f, 0.25f)]
    [InlineData("\nAxis=Z", 0.25f, 0f, 0f, 0f, 0.25f, 0f)]
    public void WithAnIdentityViewEachAxisProjectsTheOtherTwo(string axis, float m11, float m12, float m13, float m21, float m22, float m23)
    {
        var matrix = Make(axis).ComputeTextureMatrix(Dx8(100));
        // Frame 1 of 4: column 1, row 0; half a cell is 0.25.
        var expected = new Matrix4x4(m11, m12, m13, 0.75f, m21, m22, m23, 0.25f, 0, 0, 1f, 0, 0, 0, 0, 1f);
        Assert.Equal(expected, matrix);
    }

    [Fact]
    public void TheCachedViewRotatesTheProjectionUnlessItsIdentityBitIsSet()
    {
        var view = Matrix4x4.CreateRotationZ(0.5f) * Matrix4x4.CreateTranslation(3, 4, 5);
        var dx8 = Dx8(0);
        dx8.SetViewTransform(view);
        var matrix = Make("\nAxis=Z").ComputeTextureMatrix(dx8);
        Assert.Equal((view.M11 * 0.25f, view.M12 * 0.25f, view.M13 * 0.25f), (matrix.M11, matrix.M12, matrix.M13));
        Assert.Equal((view.M21 * 0.25f, view.M22 * 0.25f, view.M23 * 0.25f), (matrix.M21, matrix.M22, matrix.M23));
        Assert.Equal((view.M31, view.M32, view.M33, 0f), (matrix.M31, matrix.M32, matrix.M33, matrix.M34));
        Assert.Equal(new Vector4(0, 0, 0, 1f), new Vector4(matrix.M41, matrix.M42, matrix.M43, matrix.M44));
        dx8.Dirty |= EnbDX8DirtyMask.ViewIdentity;
        var identity = Make("\nAxis=Z").ComputeTextureMatrix(dx8);
        Assert.Equal((0.25f, 0f, 0.25f), (identity.M11, identity.M12, identity.M22));
    }

    [Fact]
    public void ApplySetsTheReflectionSourceWhateverTheArgument()
    {
        var device = new RecordingDX8Device();
        var dx8 = Dx8(0, device);
        new EnbAxisGridMapperClass(EnbMapperArgs.Empty, 1, 0).Apply(dx8, 5);
        Assert.Contains("SetTextureStageState 1 B 30000", device.Calls);
        Assert.Contains("SetTextureStageState 1 18 2", device.Calls);
    }

    [Fact]
    public void TheAttrMakesTheAxisGridMapper()
    {
        var info = new byte[0x20];
        BinaryPrimitives.WriteUInt32LittleEndian(info, 0x140000);
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Container(0x2B, ByteFile.Chunk(0x2D, info))));
        Assert.True(loader.OpenChunk());
        var vm = new EnbVertexMaterialClass();
        Assert.Equal(0, vm.Load(loader));
        Assert.Equal(2, Assert.IsType<EnbAxisGridMapperClass>(vm.Mappers[0]).Axis);
    }
}
