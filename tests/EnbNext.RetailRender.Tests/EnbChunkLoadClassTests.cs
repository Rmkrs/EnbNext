using System.Buffers.Binary;

namespace EnbNext.RetailRender.Tests;

/// <summary>A FileClass over a byte array that records its seeks.</summary>
internal sealed class ByteFile(byte[] bytes) : IEnbFileClass
{
    public int Create() => 0;
    public int Delete() => 0;
    public void Error(int error, int canRetry, string? name) { }
    public bool SetDateTime(uint stamp) => false;
    public void Bias(int start, int length) { }
    public readonly List<(int Offset, int Origin)> Seeks = [];
    public int Position;
    public int Closes, Opens;
    public bool Available = true;
    public int OpenResult = 1;
    public bool IsAvailable(int forced) => Available;
    /// <summary>The modes Open was called with.</summary>
    public readonly List<int> OpenModes = [];
    public bool IsOpen { get; private set; }
    public int Open(int mode) { Opens++; OpenModes.Add(mode); Position = 0; IsOpen = OpenResult != 0; return OpenResult; }
    /// <summary>Reads that come back empty without moving, as a failed read would.</summary>
    public int ShortReads;
    /// <summary>A read that begins just here throws, as a damaged picture can make a reader throw.</summary>
    public int ThrowsAt = -1;
    public int Read(Span<byte> buffer)
    {
        if (Position == ThrowsAt) throw new IOException("damaged");
        if (ShortReads > 0) { ShortReads--; return 0; }
        int n = Math.Min(buffer.Length, bytes.Length - Position);
        bytes.AsSpan(Position, n).CopyTo(buffer);
        Position += n;
        return n;
    }
    public int Seek(int offset, int origin)
    {
        Seeks.Add((offset, origin));
        Position = origin switch { 0 => offset, 2 => Math.Max(0, bytes.Length + offset), _ => Position + offset };
        return Tell();
    }
    public int Write(ReadOnlySpan<byte> buffer) => 0;
    public void Close() { IsOpen = false; Closes++; }
    public int Tell() => Math.Min(Position, bytes.Length);
    public int Size() => bytes.Length;
    /// <summary>What vt+0x3C answers; DateCalls counts the asks.</summary>
    public uint DateTime;
    public int DateCalls;
    public uint GetDateTime() { DateCalls++; return DateTime; }
    /// <summary>What vt+4 File_Name answers.</summary>
    public string Name = "";
    public string FileName() => Name;

    public static byte[] Chunk(uint id, params byte[] payload)
    {
        var bytes = new byte[8 + payload.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, id);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), (uint)payload.Length);
        payload.CopyTo(bytes, 8);
        return bytes;
    }

    public static byte[] Container(uint id, params byte[] payload)
    {
        var bytes = Chunk(id, payload);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), (uint)payload.Length | 0x80000000);
        return bytes;
    }
}

public sealed class EnbChunkLoadClassTests
{
    private static byte[] TwoChunks() => [.. ByteFile.Chunk(0x1F, 1, 2, 3, 4), .. ByteFile.Container(0x20, ByteFile.Chunk(0x02, 9, 8))];

    [Fact]
    public void WalksTopChunksAndANestedOne()
    {
        var loader = new EnbChunkLoadClass(new ByteFile(TwoChunks()));
        Assert.Equal(0, loader.CurChunkDepth());
        Assert.True(loader.OpenChunk());
        Assert.Equal(1, loader.CurChunkDepth()); Assert.Equal(0x1Fu, loader.CurChunkId()); Assert.Equal(4u, loader.CurChunkLength());
        var four = new byte[4];
        Assert.Equal(4, loader.Read(four));
        Assert.Equal([1, 2, 3, 4], four);
        Assert.True(loader.CloseChunk());
        Assert.True(loader.OpenChunk());
        Assert.Equal(0x20u, loader.CurChunkId());
        Assert.Equal(0x8000000Au, loader.ChunkLengths[1]);
        Assert.Equal(10u, loader.CurChunkLength());
        Assert.True(loader.OpenChunk());
        Assert.Equal(2, loader.CurChunkDepth()); Assert.Equal(0x02u, loader.CurChunkId());
        Assert.True(loader.CloseChunk());
        Assert.Equal(10, loader.PositionInChunk[1]);
        Assert.False(loader.OpenChunk());
        Assert.True(loader.CloseChunk());
        Assert.False(loader.OpenChunk());
    }

    [Fact]
    public void CloseWithoutReadingSeeksTheRest()
    {
        var file = new ByteFile(TwoChunks());
        var loader = new EnbChunkLoadClass(file);
        loader.OpenChunk(); loader.CloseChunk();
        loader.OpenChunk(); loader.OpenChunk();
        Assert.Equal(1, loader.Read(new byte[1]));
        loader.CloseChunk();
        Assert.Equal([(4, 1), (1, 1)], file.Seeks);
        Assert.Equal(10, loader.PositionInChunk[1]);
    }

    [Fact]
    public void ReadPastTheChunkEndReadsNothing()
    {
        var file = new ByteFile(TwoChunks());
        var loader = new EnbChunkLoadClass(file);
        loader.OpenChunk();
        Assert.Equal(0, loader.Read(new byte[5]));
        Assert.Equal(0, loader.PositionInChunk[1]);
        Assert.Equal(8, file.Position);
    }

    [Fact]
    public void OpenChunkAtTheParentsEndReadsNothing()
    {
        var file = new ByteFile(ByteFile.Container(0x20, ByteFile.Chunk(0x02, 9, 8)));
        var loader = new EnbChunkLoadClass(file);
        loader.OpenChunk(); loader.OpenChunk(); loader.CloseChunk();
        int position = file.Position;
        Assert.False(loader.OpenChunk());
        Assert.Equal(position, file.Position);
    }

    [Fact]
    public void MicroChunkReadsStopAtItsLength()
    {
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Chunk(0x30, 0x05, 2, 7, 7, 7, 7)));
        loader.OpenChunk();
        Assert.True(loader.OpenMicroChunk());
        Assert.True(loader.MicroChunkMode); Assert.Equal(5, loader.MicroChunkId); Assert.Equal(2, loader.MicroChunkLength);
        Assert.Equal(0, loader.Read(new byte[3]));
        Assert.Equal(2, loader.Read(new byte[2]));
        Assert.Equal(2, loader.MicroPosition);
    }

    [Fact]
    public void CloseMicroChunkSkipsItsRest()
    {
        var file = new ByteFile(ByteFile.Chunk(0x30, 0x05, 3, 7, 7, 7, 9));
        var loader = new EnbChunkLoadClass(file);
        loader.OpenChunk(); loader.OpenMicroChunk();
        Assert.Equal(5, loader.CurMicroChunkId()); Assert.Equal(3, loader.CurMicroChunkLength());
        Assert.Equal(1, loader.Read(new byte[1]));
        Assert.True(loader.CloseMicroChunk());
        Assert.False(loader.MicroChunkMode);
        Assert.Equal([(2, 1)], file.Seeks);
        Assert.Equal(5, loader.PositionInChunk[1]);
        Assert.Equal(1, loader.MicroPosition);
        var last = new byte[1];
        Assert.Equal(1, loader.Read(last)); Assert.Equal(9, last[0]);
    }

    [Fact]
    public void SeekStaysInsideTheChunk()
    {
        var file = new ByteFile(ByteFile.Chunk(0x1F, 1, 2, 3, 4));
        var loader = new EnbChunkLoadClass(file);
        loader.OpenChunk();
        Assert.Equal(0, loader.Seek(5));
        Assert.Equal(3, loader.Seek(3));
        Assert.Equal(3, loader.PositionInChunk[1]);
        var last = new byte[1];
        Assert.Equal(1, loader.Read(last)); Assert.Equal(4, last[0]);
    }
}
