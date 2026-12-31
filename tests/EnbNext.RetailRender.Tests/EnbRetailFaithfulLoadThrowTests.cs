using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The FVF layout 009BA5D0 for every FVF, case 0x05 of 009BAD80 through the UV vector's grow 009B9970
/// (VertexCount entries written whatever the chunk's count), and 0048FE60's dword colour arrays.</summary>
public sealed unsafe class EnbRetailFaithfulLoadThrowTests
{
    private static (EnbMeshModelClass Model, EnbChunkLoadClass Loader) Load(int pairs)
    {
        var model = new EnbMeshModelClass();
        model.ResetGeometry(1, 2, 1);
        var payload = new byte[pairs * 8];
        for (int i = 0; i < pairs * 2; i++) BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(i * 4), 0.25f * (i + 1));
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Chunk(0x05, payload)));
        Assert.True(loader.OpenChunk());
        return (model, loader);
    }

    [Fact]
    public void MoreUVsThanVerticesWritesVertexCountEntries()
    {
        var (model, loader) = Load(3);
        var context = new EnbMeshLoadContext();
        Assert.Equal(0, model.ReadTexCoords(loader, ref context));
        Assert.Equal([new Vector2(0.25f, 0.5f), new Vector2(0.75f, 0f)], context.UVBuffer.Items()[..2]);
        Assert.Equal(3, context.UVBuffer.Size);
        Assert.Equal(0, model.DefaultMaterial.UVSetIndex[0]);
    }

    [Fact]
    public void FewerUVsThanVerticesStopsAtTheShortRead()
    {
        // count = 1 < VertexCount 2: the second 8-byte read runs past the chunk and is short before anything is written
        // beyond the one-entry block, so 2.
        var (model, loader) = Load(1);
        var context = new EnbMeshLoadContext();
        Assert.Equal(2, model.ReadTexCoords(loader, ref context));
        Assert.Equal([new Vector2(0.25f, 0.5f)], context.UVBuffer.Items());
    }

    [Fact]
    public void ABiggerBlockIsKeptAndNoBlockReadsNothing()
    {
        var (model, loader) = Load(2);
        var context = new EnbMeshLoadContext();
        context.UVBuffer.UninitialisedGrow(4);
        var block = context.UVBuffer.Data;
        Assert.Equal(0, model.ReadTexCoords(loader, ref context));
        Assert.True(block == context.UVBuffer.Data);
        Assert.Equal(new Vector2(0.25f, 0.5f), block[0]);

        var (empty, emptyLoader) = Load(0);
        var fresh = new EnbMeshLoadContext();
        Assert.Equal(0, empty.ReadTexCoords(emptyLoader, ref fresh));
        Assert.True(fresh.UVBuffer.Data == null);
        Assert.Equal(-1, empty.DefaultMaterial.UVSetIndex[0]);
    }

    [Fact]
    public void AnEmptyChunkWithAKeptBlockReadsShort()
    {
        var (model, loader) = Load(0);
        var context = new EnbMeshLoadContext();
        context.UVBuffer.UninitialisedGrow(2);
        Assert.Equal(2, model.ReadTexCoords(loader, ref context));
    }

    [Fact]
    public void EveryFvfHasALayout()
    {
        var info = new EnbFVFInfoClass(0x144);
        Assert.Equal(0x144u, info.Fvf);
        Assert.Equal(16 + 4 + 8, info.Stride);
        Assert.Equal(4, info.TexCoordOffsets[0]);
        Assert.Equal(12, info.TexCoordOffsets[1]);
    }
}
