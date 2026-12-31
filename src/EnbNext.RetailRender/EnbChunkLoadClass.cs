using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace EnbNext.RetailRender;

/// <summary>ChunkLoadClass (009D42B0): the W3D chunk reader over a FileClass. The per-depth arrays are indexed by depth;
/// entry 0 is never read or written, as in retail. Retail has the whole reader on the stack of whoever loads a file; here its arrays are one native
/// block, freed by Dispose (by the finalizer when nobody did).</summary>
public sealed unsafe class EnbChunkLoadClass : IDisposable
{
    private const int Depths = 257;
    private int* _depths = (int*)NativeMemory.AllocZeroed(Depths * 3, sizeof(int));

    /// <summary>The arrays are given back; the reader reads no more.</summary>
    public void Dispose()
    {
        NativeMemory.Free(_depths);
        _depths = null;
        GC.SuppressFinalize(this);
    }

    ~EnbChunkLoadClass() => NativeMemory.Free(_depths);

    private Span<int> Row(int row) => new(_depths == null ? null : _depths + row * Depths, _depths == null ? 0 : Depths);

    /// <summary>Bit 31 of a header length: the chunk holds sub-chunks. Every length test masks it off.</summary>
    public const uint ContainsSubChunksBit = 0x80000000;

    /// <summary>+0x000.</summary>
    public IEnbFileClass File;
    /// <summary>+0x004.</summary>
    public int Depth;
    /// <summary>+0x004 + d*4: the position inside the chunk open at depth d.</summary>
    public Span<int> PositionInChunk => Row(0);
    /// <summary>+0x400 + d*8: the id of the chunk open at depth d.</summary>
    public Span<uint> ChunkIds => MemoryMarshal.Cast<int, uint>(Row(1));
    /// <summary>+0x404 + d*8: its length as read (bit 31 kept).</summary>
    public Span<uint> ChunkLengths => MemoryMarshal.Cast<int, uint>(Row(2));
    /// <summary>+0xC08.</summary>
    public bool MicroChunkMode;
    /// <summary>+0xC0C.</summary>
    public int MicroPosition;
    /// <summary>+0xC10.</summary>
    public byte MicroChunkId;
    /// <summary>+0xC11.</summary>
    public byte MicroChunkLength;

    /// <summary>009D42B0: depth 0, every position and header 0, micro mode off.</summary>
    public EnbChunkLoadClass(IEnbFileClass file)
    {
        File = file;
        Depth = 0;
        MicroChunkMode = false; MicroPosition = 0; MicroChunkId = 0; MicroChunkLength = 0;
    }

    /// <summary>Open_Chunk 009D4310: false when the chunk open at this depth has no bytes left; else the next 8-byte
    /// header (id, length) is read into the next depth (false, depth unchanged, when fewer than 8 bytes come).</summary>
    public bool OpenChunk()
    {
        if (Depth > 0 && PositionInChunk[Depth] == (ChunkLengths[Depth] & 0x7FFFFFFF)) return false;
        Span<byte> header = stackalloc byte[8];
        if (File.Read(header) != 8) return false;
        ChunkIds[Depth + 1] = BinaryPrimitives.ReadUInt32LittleEndian(header);
        ChunkLengths[Depth + 1] = BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(4));
        PositionInChunk[Depth + 1] = 0;
        Depth++;
        return true;
    }

    /// <summary>Close_Chunk 009D4370: the rest of the chunk is skipped (Seek from the current position), the depth goes
    /// back and the parent's position advances by the chunk's length + 8. Not in retail: the skip ends with the file and the
    /// position stops at the largest number; with a damaged length retail's wraps, its next skip goes back and the file is read for
    /// ever.</summary>
    public bool CloseChunk()
    {
        int length = (int)(ChunkLengths[Depth] & 0x7FFFFFFF);
        if (PositionInChunk[Depth] < length) File.Seek((int)Math.Min(length - PositionInChunk[Depth], Math.Max((long)File.Size() - File.Tell(), 0)), 1);
        Depth--;
        if (Depth > 0) PositionInChunk[Depth] = (int)Math.Min((long)PositionInChunk[Depth] + length + 8, int.MaxValue);
        return true;
    }

    /// <summary>Cur_Chunk_ID 009D43C0.</summary>
    public uint CurChunkId() => ChunkIds[Depth];
    /// <summary>Cur_Chunk_Length 009D43D0: bit 31 masked off.</summary>
    public uint CurChunkLength() => ChunkLengths[Depth] & 0x7FFFFFFF;

    /// <summary>What can still be read from the place the reader is at: the rest of the open chunk (and micro chunk) or of the
    /// file, whichever is less. Not in retail.</summary>
    public long BytesLeft()
    {
        long left = (long)File.Size() - File.Tell();
        if (Depth > 0) left = Math.Min(left, (long)(ChunkLengths[Depth] & 0x7FFFFFFF) - PositionInChunk[Depth]);
        if (MicroChunkMode) left = Math.Min(left, MicroChunkLength - MicroPosition);
        return Math.Max(left, 0);
    }

    /// <summary>Whether that many entries, each of at least so many bytes, can still come. Not in retail, which makes the arrays of
    /// any count and any chunk length a file names: every loader asks this before it makes something of a size the file gives, and
    /// answers no as for a bad file. A no is reported with retail's function.</summary>
    public bool CanHold(long count, int size = 1)
    {
        long left = BytesLeft();
        if (count >= 0 && count <= left / size) return true;
        Report($"{count} entries of {size} bytes, {left} bytes are left");
        return false;
    }

    /// <summary>Whether the whole of the open chunk goes into so many bytes, where retail reads it into a buffer on its stack
    /// without a look at its length. A no is reported.</summary>
    public bool FitsInto(int room)
    {
        if (CurChunkLength() <= (uint)room) return true;
        Report($"{CurChunkLength()} bytes for a field of {room}");
        return false;
    }

    /// <summary>Back to the start of the chunk open at that depth, which began at that place of the file; the chunks inside it are left
    /// where they were. Not in retail.</summary>
    public void LeaveTo(int depth, int start)
    {
        MicroChunkMode = false;
        Depth = depth;
        PositionInChunk[depth] = 0;
        File.Seek(start, 0);
    }

    /// <summary>The top chunk that is open cannot be used: Load3DAssetsFromFile tells it and leaves it out, and what was made of it is given
    /// back on the way there. For a number that names what is not there, found where it is read. Not in retail.</summary>
    [System.Diagnostics.CodeAnalysis.DoesNotReturn]
    public static void Refuse(string what) => throw new InvalidDataException(what);

    /// <summary>Damaged data, told with ReportFailIfTriggered's message ("ERROR: %s"), the chunks that are open before it.</summary>
    public void Report(string what)
    {
        var path = new System.Text.StringBuilder("W3D chunk ");
        for (int d = 1; d <= Depth; d++) path.Append(d > 1 ? "/" : "").Append(ChunkIds[d].ToString("X"));
        path.Append(": ").Append(what);
        EnbRetailReport.LogErrorMessage(0x00BDA908, 0x00B750D4, 0x00BDA908, 0, 0x00B750E0, System.Text.Encoding.ASCII.GetBytes(path.ToString()));
    }
    /// <summary>Cur_Chunk_Depth 009D43E0.</summary>
    public int CurChunkDepth() => Depth;

    /// <summary>Read 009D4540: 0 when the read would pass the chunk's end (or the micro chunk's end in micro mode, unsigned
    /// compares) or fewer bytes come; else the positions advance and the count is returned.</summary>
    public int Read(Span<byte> buffer)
    {
        int n = buffer.Length;
        if ((ChunkLengths[Depth] & 0x7FFFFFFF) < (uint)(PositionInChunk[Depth] + n)) return 0;
        if (MicroChunkMode && MicroChunkLength < (uint)(MicroPosition + n)) return 0;
        if (File.Read(buffer) != n) return 0;
        PositionInChunk[Depth] += n;
        if (MicroChunkMode) MicroPosition += n;
        return n;
    }

    /// <summary>Open_Micro_Chunk 009D4400: a 2-byte header (id, length) is read, then micro mode starts at position 0.</summary>
    public bool OpenMicroChunk()
    {
        Span<byte> header = stackalloc byte[2];
        if (Read(header) != 2) return false;
        MicroChunkId = header[0]; MicroChunkLength = header[1];
        MicroPosition = 0;
        MicroChunkMode = true;
        return true;
    }

    /// <summary>Close_Micro_Chunk 009D4430: micro mode ends; an unread rest of the micro chunk is skipped (Seek from the
    /// current position) and, at depth &gt; 0, counted in the chunk's position. The micro position is not reset.</summary>
    public bool CloseMicroChunk()
    {
        MicroChunkMode = false;
        if (MicroPosition < MicroChunkLength)
        {
            int rest = MicroChunkLength - MicroPosition;
            File.Seek(rest, 1);
            if (Depth > 0) PositionInChunk[Depth] += rest;
        }
        return true;
    }

    /// <summary>Cur_Micro_Chunk_ID 009D4480.</summary>
    public byte CurMicroChunkId() => MicroChunkId;
    /// <summary>Cur_Micro_Chunk_Length 009D4490.</summary>
    public byte CurMicroChunkLength() => MicroChunkLength;

    /// <summary>Seek 009D44A0: the same end checks as Read (the chunk, then the micro chunk); the file's Tell before and
    /// after Seek(n, 1); 0 unless it moved by n; then the positions advance as Read's do and n is returned.</summary>
    public int Seek(int n)
    {
        if ((ChunkLengths[Depth] & 0x7FFFFFFF) < (uint)(PositionInChunk[Depth] + n)) return 0;
        if (MicroChunkMode && MicroChunkLength < (uint)(MicroPosition + n)) return 0;
        int before = File.Tell();
        File.Seek(n, 1);
        if (File.Tell() - before != n) return 0;
        PositionInChunk[Depth] += n;
        if (MicroChunkMode) MicroPosition += n;
        return n;
    }
}
