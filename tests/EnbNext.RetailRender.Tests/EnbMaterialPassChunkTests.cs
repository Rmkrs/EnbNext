using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbMaterialPassChunkTests
{
    private static byte[] Words(params uint[] values)
    {
        var bytes = new byte[values.Length * 4];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4), values[i]);
        return bytes;
    }

    private static byte[] Floats(params float[] values)
    {
        var bytes = new byte[values.Length * 4];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 4), values[i]);
        return bytes;
    }

    private static EnbChunkLoadClass Open(byte[] chunk)
    {
        var loader = new EnbChunkLoadClass(new ByteFile(chunk));
        Assert.True(loader.OpenChunk());
        return loader;
    }

    private static (EnbMeshModelClass Model, EnbMeshLoadContext Context) Setup()
    {
        var model = new EnbMeshModelClass();
        model.ResetGeometry(2, 3, 1);
        var context = new EnbMeshLoadContext();
        context.Material.Reset(2, 3, 1);
        return (model, context);
    }

    [Fact]
    public void OneShaderIdSetsTheDefaultPassShaderThenTheContexts()
    {
        var (model, context) = Setup();
        foreach (uint shader in new[] { 0x4000u, 0x20u }) context.Shaders.Add(shader);
        Assert.Equal(0, model.ReadShaderIds(Open(ByteFile.Chunk(0x3A, Words(1))), ref context));
        Assert.Equal(0x20u, model.DefaultMaterial.Shaders[0]);
        Assert.True((model.Bits & EnbMeshModelBits.Sort) != 0);
        Assert.Equal(0, model.ReadShaderIds(Open(ByteFile.Chunk(0x3A, Words(0))), ref context));
        Assert.Equal(0x4000u, context.Material.Shaders[0]);
        Assert.Equal(0x20u, model.DefaultMaterial.Shaders[0]);
    }

    [Fact]
    public void PerPolygonShaderIdsBuildTheArray()
    {
        var (model, context) = Setup();
        foreach (uint shader in new[] { 0x4000u, 0x40040u }) context.Shaders.Add(shader);
        Assert.Equal(0, model.ReadShaderIds(Open(ByteFile.Chunk(0x3A, Words(1, 0))), ref context));
        Assert.Equal(new uint[] { 0x40040, 0x4000 }, model.DefaultMaterial.PolygonShaders[0].ToArray());
        Assert.Equal(0u, (uint)model.Bits & 0x10);
    }

    [Fact]
    public void TextureIdsSkipMinusOne()
    {
        var (model, context) = Setup();
        var texture = EnbMaterialInfoClassTests.Tex();
        context.Textures.Add(texture);
        Assert.Equal(0, model.ReadTextureIds(Open(ByteFile.Chunk(0x49, Words(0, 0xFFFFFFFF))), ref context));
        Assert.Equal(new object?[] { texture, null }, model.DefaultMaterial.PolygonTextures[0].Items());
    }

    [Fact]
    public void StagesInstallUVsPerPassAndStage()
    {
        var (model, context) = Setup();
        byte[] Pass(float u) => ByteFile.Container(0x38, ByteFile.Container(0x48, ByteFile.Chunk(0x4A, Floats(u, 0.25f, 1, 1))));
        var loader = new EnbChunkLoadClass(new ByteFile([.. Pass(0.5f), .. Pass(0.75f)]));
        Assert.Equal(0, model.LoadSubChunks(loader, ref context));
        Assert.Equal(2, context.CurrentPass);
        Assert.Equal(1, context.CurrentStageCount);
        var mi = model.DefaultMaterial;
        Assert.Equal(0, mi.UVSetIndex[0]);
        Assert.Equal(1, mi.UVSetIndex[2]);
        Assert.Equal(new Vector2(0.5f, 0.75f), mi.UVArrays[0]![0]);
        Assert.Equal(new Vector2(0.75f, 0.75f), mi.UVArrays[1]![0]);
    }

    [Fact]
    public void AWrongPerFaceLengthReturnsTwo()
    {
        var (model, context) = Setup();
        var pass = ByteFile.Container(0x38, ByteFile.Container(0x48, ByteFile.Chunk(0x4B, new byte[12])));
        Assert.Equal(2, model.ReadMaterialPass(Open(pass), ref context));
        var (fine, fineContext) = Setup();
        var good = ByteFile.Container(0x38, ByteFile.Container(0x48, ByteFile.Chunk(0x4B, new byte[24])));
        Assert.Equal(0, fine.ReadMaterialPass(Open(good), ref fineContext));
        Assert.Equal(1, fineContext.CurrentPass);
    }

    [Fact]
    public void AnIdBeyondTheVectorsCountIsRefused()
    {
        // 009BBF80 reads [ctx +0xB0] + id * 4 with no test: a null read without a block, else a slot nobody filled (refused).
        var (model, context) = Setup();
        Assert.Throws<InvalidDataException>(() => model.ReadShaderIds(Open(ByteFile.Chunk(0x3A, Words(3))), ref context));
        context.Shaders.Add(0x4000u);
        Assert.Throws<InvalidDataException>(() => model.ReadShaderIds(Open(ByteFile.Chunk(0x3A, Words(1))), ref context));
        Assert.Equal(0, model.ReadShaderIds(Open(ByteFile.Chunk(0x3A, Words(0))), ref context));
        Assert.Equal(0x4000u, model.DefaultMaterial.GetShader(0, 0));
    }
}
