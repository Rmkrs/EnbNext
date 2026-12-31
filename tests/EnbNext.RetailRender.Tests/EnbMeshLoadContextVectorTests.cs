using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The mesh load context's five vectors (+0x94, +0xAC, +0xC4, +0xDC, +0xF4) and its UV vector
/// (+0x200).</summary>
[Collection("RetailRenderStatics")]
public sealed unsafe class EnbMeshLoadContextVectorTests
{
    private static void ReadStage(EnbMeshModelClass model, ref EnbMeshLoadContext context, params float[] values)
    {
        var payload = new byte[values.Length * 4];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(i * 4), values[i]);
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Chunk(0x4A, payload)));
        Assert.True(loader.OpenChunk());
        Assert.Equal(0, model.ReadStageTexCoords(loader, ref context));
    }

    [Fact]
    public void ANewShaderBlockHoldsConstructedShaders()
    {
        var context = new EnbMeshLoadContext();
        Assert.Equal(0, context.AddShader(7));
        Assert.Equal((1, 10), (context.Shaders.Count, context.Shaders.VectorMax));
        Assert.Equal((7u, 0x8441Bu, 0x8441Bu), (context.Shaders[0], context.Shaders[1], context.Shaders[9]));
    }

    [Fact]
    public void AShaderTheVectorCannotTakeStillHasTheNextIndex()
    {
        var context = new EnbMeshLoadContext();
        for (uint i = 0; i < 10; i++) context.AddMaterialRecord(i, null, null);
        context.Shaders.GrowthStep = 0;
        context.AddMaterialRecord(100, null, null);
        Assert.Equal((10, 11, 20), (context.Shaders.Count, context.MaterialRecords.Count, context.MaterialRecords.VectorMax));
        Assert.Equal(10, context.MaterialRecord(10).Shader);
    }

    [Fact]
    public void EqualVertexMaterialsShareTheChecksumsIndex()
    {
        var context = new EnbMeshLoadContext();
        EnbVertexMaterialClass a = new(), b = new();
        context.AddMaterialRecord(1, a, null);
        context.AddMaterialRecord(1, b, null);
        Assert.Equal((1, 1), (context.VertexMaterials.Count, context.VertexMaterialChecksums.Count));
        Assert.Equal((0, 0), (context.MaterialRecord(0).VertexMaterial, context.MaterialRecord(1).VertexMaterial));
        Assert.Equal((2, 1), (a.RefCount, b.RefCount));
    }

    [Fact]
    public void ASmallerUvSetIsReadIntoTheBlockTheLargerOneLeft()
    {
        var model = new EnbMeshModelClass();
        model.ResetGeometry(1, 3, 1);
        var context = new EnbMeshLoadContext();
        ReadStage(model, ref context, 1f, 0f, 2f, 0f, 3f, 0f);
        var block = context.UVBuffer.Data;
        Assert.Equal(3, context.UVBuffer.Size);
        context.CurrentStageCount = 1;
        ReadStage(model, ref context, 9f, 0f);
        Assert.True(block == context.UVBuffer.Data);
        Assert.Equal((3, new Vector2(9f, 1f), new Vector2(2f, 1f)), (context.UVBuffer.Size, block[0], block[1]));
        // Only the set's own pairs are installed.
        Assert.Equal([new Vector2(9f, 1f)], model.DefaultMaterial.UVArrays[model.DefaultMaterial.UVSetIndex[1]].ToArray());
    }

    [Fact]
    public void AnEmptyUvSetInstallsAnEmptyArray()
    {
        var model = new EnbMeshModelClass();
        model.ResetGeometry(1, 3, 1);
        var context = new EnbMeshLoadContext();
        ReadStage(model, ref context);
        Assert.True(context.UVBuffer.Data == null);
        Assert.Empty(model.DefaultMaterial.UVArrays[model.DefaultMaterial.UVSetIndex[0]].Items());
    }
}
