using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbTextureMapperBaseTests
{
    private static byte[] Info(uint attr)
    {
        var info = new byte[0x20];
        BinaryPrimitives.WriteUInt32LittleEndian(info, attr);
        return info;
    }

    private static EnbVertexMaterialClass Load(params byte[][] subChunks)
    {
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Container(0x2B, subChunks.SelectMany(c => c).ToArray())));
        Assert.True(loader.OpenChunk());
        var material = new EnbVertexMaterialClass();
        Assert.Equal(0, material.Load(loader));
        return material;
    }

    private static EnbDX8Wrapper Dx8() => new(new RecordingDX8Device()) { Caps = TestCaps.Make() };

    [Fact]
    public void TheStageIsClampedToOne()
    {
        Assert.Equal(0u, new EnbEnvironmentMapperClass(0).Stage);
        Assert.Equal(1u, new EnbEnvironmentMapperClass(1).Stage);
        Assert.Equal(1u, new EnbEnvironmentMapperClass(5).Stage);
        Assert.Equal(1u, new EnbEnvironmentMapperClass(0xFFFFFFF2).Stage);
        Assert.Equal(1, new EnbClassicEnvironmentMapperClass(0).RefCount);
    }

    [Fact]
    public void TheAttrBytesMakeTheStageMappers()
    {
        var m = Load(ByteFile.Chunk(0x2D, Info(0x10000 | 0x200)));
        var stage0 = Assert.IsType<EnbEnvironmentMapperClass>(m.Mappers[0]);
        var stage1 = Assert.IsType<EnbClassicEnvironmentMapperClass>(m.Mappers[1]);
        Assert.Equal((0u, 1u), (stage0.Stage, stage1.Stage));
        Assert.Equal((1, 1), (stage0.RefCount, stage1.RefCount));
        for (int i = 2; i < 8; i++) Assert.Null(m.Mappers[i]);
        Assert.True(m.Dirty);
    }

    [Fact]
    public void TheEnvironmentMatricesAreTheHalfBias()
    {
        var expected = new Matrix4x4(0.5f, 0, 0, 0.5f, 0, 0.5f, 0, 0.5f, 0, 0, 1, 0, 0, 0, 0, 1);
        Assert.Equal(expected, new EnbEnvironmentMapperClass(0).ComputeTextureMatrix(Dx8()));
        Assert.Equal(expected, new EnbClassicEnvironmentMapperClass(0).ComputeTextureMatrix(Dx8()));
        Assert.True(new EnbEnvironmentMapperClass(0).NeedsNormals());
        Assert.False(new EnbEnvironmentMapperClass(0).IsTimeVariant());
    }

    [Fact]
    public void ApplySendsTheTransposeToTheStagesTextureTransformAndCachesTheStates()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        var mapper = new EnbClassicEnvironmentMapperClass(0);
        mapper.Apply(dx8, 5);
        Assert.Equal(["SetTransform 10", "SetTextureStageState 0 B 10000", "SetTextureStageState 0 18 2"], device.Calls);
        Assert.Equal(Matrix4x4.Transpose(mapper.ComputeTextureMatrix(Dx8())), device.Transforms[0]);
        Assert.Equal(1, dx8.C00678);
        device.Calls.Clear();
        mapper.Apply(dx8, 5);
        // The two stage states are cached; the transform is sent every time.
        Assert.Equal(["SetTransform 10"], device.Calls);
    }

    [Fact]
    public void TheScaleBaseReadsItsScalesAndBuildsTheDiagonal()
    {
        var mapper = new EnbScaleTextureMapperClass(EnbMapperArgs.FromText("UScale=2\nVScale=50%\n"), 1);
        Assert.Equal((2f, 0.5f), (mapper.UScale, mapper.VScale));
        var m = mapper.ComputeTextureMatrix(Dx8());
        Assert.Equal((2f, 0.5f, 1f, 1f), (m.M11, m.M22, m.M33, m.M44));
        var copy = Assert.IsType<EnbScaleTextureMapperClass>(mapper.Clone());
        Assert.Equal((1u, 2f, 0.5f), (copy.Stage, copy.UScale, copy.VScale));
        var plain = new EnbScaleTextureMapperClass(EnbMapperArgs.Empty, 0);
        Assert.Equal((1f, 1f), (plain.UScale, plain.VScale));
    }

    [Fact]
    public void TheArgumentReadersFollowRetail()
    {
        var args = EnbMapperArgs.FromChunk(Encoding.ASCII.GetBytes("A= 1.5xyz\nB=abc\nC=$10\nD=yes\nE=0\nF=q\n\0G=7"));
        Assert.Equal(1.5f, args.GetFloat("A"u8, 9));
        Assert.Equal(9f, args.GetFloat("B"u8, 9));
        Assert.Equal(9f, args.GetFloat("Missing"u8, 9));
        Assert.Equal(16, args.GetInt("C"u8, 0));
        Assert.True(args.GetBool("D"u8, false));
        Assert.False(args.GetBool("E"u8, true));
        Assert.True(args.GetBool("F"u8, true));
        // %s stops at the NUL: G is not in the document.
        Assert.Equal(3, args.GetInt("G"u8, 3));
    }

    [Fact]
    public void ACopiedMaterialClonesItsMappers()
    {
        var source = new EnbVertexMaterialClass();
        source.Mappers[1] = new EnbEnvironmentMapperClass(1);
        var copy = EnbVertexMaterialClass.CopyFrom(source);
        Assert.IsType<EnbEnvironmentMapperClass>(copy.Mappers[1]);
        Assert.NotSame(source.Mappers[1], copy.Mappers[1]);
        Assert.NotEqual(source.Mappers[1]!.Id, copy.Mappers[1]!.Id);
    }
}
