using System.Buffers.Binary;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbMeshModelShaderChunkTests
{
    private static byte[] Info(int shaders)
    {
        var info = new byte[16];
        BinaryPrimitives.WriteInt32LittleEndian(info, 1);
        BinaryPrimitives.WriteInt32LittleEndian(info.AsSpan(8), shaders);
        return ByteFile.Chunk(0x28, info);
    }

    private static readonly byte[] First = [1, 1, 0, 2, 0, 1, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0];
    private static readonly byte[] Second = [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0];

    [Fact]
    public void TwoRecordsAppendTwoConvertedWords()
    {
        var context = new EnbMeshLoadContext();
        var loader = new EnbChunkLoadClass(new ByteFile([.. Info(2), .. ByteFile.Chunk(0x29, [.. First, .. Second])]));
        Assert.Equal(0, new EnbMeshModelClass().LoadSubChunks(loader, ref context));
        Assert.Equal([EnbW3DUtil.ConvertShader(First, 0x8441B), EnbW3DUtil.ConvertShader(Second, 0x8441B)], context.Shaders.Items());
    }

    [Fact]
    public void AShortSecondRecordReturnsTwoWithOneWord()
    {
        var context = new EnbMeshLoadContext();
        var loader = new EnbChunkLoadClass(new ByteFile([.. Info(2), .. ByteFile.Chunk(0x29, [.. First, 0, 0, 0])]));
        Assert.Equal(2, new EnbMeshModelClass().LoadSubChunks(loader, ref context));
        Assert.Equal([EnbW3DUtil.ConvertShader(First, 0x8441B)], context.Shaders.Items());
    }

    [Fact]
    public void AnAcceptedPrelitChunkReadsItsShaders()
    {
        var context = new EnbMeshLoadContext { PrelitChunkId = 0x24 };
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Container(0x24, [.. Info(1), .. ByteFile.Chunk(0x29, First)])));
        Assert.Equal(0, new EnbMeshModelClass().LoadSubChunks(loader, ref context));
        Assert.Equal([EnbW3DUtil.ConvertShader(First, 0x8441B)], context.Shaders.Items());
    }
}
