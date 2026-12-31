using System.Runtime.InteropServices;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Retail;

/// <summary>Retail's linear buffer (Common/circb, 0x18 bytes): a ring the stream connection reads its frames from.</summary>
public unsafe struct EnbRingBuffer
{
    private const uint File = 0x00BA91F4;

    /// <summary>+0x00.</summary>
    public byte* Data;
    /// <summary>+0x04.</summary>
    public int Capacity;
    /// <summary>+0x08: the bytes to read.</summary>
    public int Used;
    /// <summary>+0x0C.</summary>
    public byte* ReadAt;
    /// <summary>+0x10.</summary>
    public byte* WriteAt;
    /// <summary>+0x14, bit 0: the data was given to <see cref="Construct"/>, so it is not freed here.</summary>
    public uint Flags;

    /// <summary>00830BF0. The other bits of +0x14 stay as they were.</summary>
    public void Construct(int capacity, byte* data)
    {
        Data = data;
        Capacity = capacity;
        Used = 0;
        Flags |= 1;
        if (data == null)
        {
            Flags &= ~1u;
            Data = (byte*)EnbRetailHeap.AllocateMemory((uint)capacity);
        }
        ReadAt = Data;
        WriteAt = Data;
    }

    /// <summary>The destructor.</summary>
    public readonly void Destruct()
    {
        if ((Flags & 1) == 0) EnbRetailHeap.FreeMemory(Data);
    }

    /// <summary>00830C80: at most <paramref name="count"/> bytes; answers how many.</summary>
    public int Read(byte* target, int count)
    {
        if (count > Used) count = Used;
        if (count == 0) return 0;
        int first = WriteAt > ReadAt ? Used : (int)(Data + Capacity - ReadAt);
        Used -= count;
        if (Used < 0) EnbRetailReport.ReportAssertionFailure(0x00BA91E0, File, 0x70);
        int second = count - first;
        if (second <= 0)
        {
            NativeMemory.Copy(ReadAt, target, (nuint)count);
            ReadAt += count;
            return count;
        }
        NativeMemory.Copy(ReadAt, target, (nuint)first);
        NativeMemory.Copy(Data, target + first, (nuint)second);
        ReadAt = Data + second;
        return count;
    }

    /// <summary>00830DA0: all of it, or nothing: with too little room it answers the room.</summary>
    public int Write(byte* source, int count)
    {
        int room = Capacity - Used;
        if (count > room) return room;
        int first = room == 0 ? 0 : WriteAt >= ReadAt ? (int)(Data + Capacity - WriteAt) : room;
        Used += count;
        if (Used > Capacity) EnbRetailReport.ReportAssertionFailure(0x00BA9224, File, 0xA6);
        int second = count - first;
        if (second <= 0)
        {
            NativeMemory.Copy(source, WriteAt, (nuint)count);
            WriteAt += count;
            return count;
        }
        NativeMemory.Copy(source, WriteAt, (nuint)first);
        NativeMemory.Copy(source + first, Data, (nuint)second);
        WriteAt = Data + second;
        return count;
    }

    /// <summary>00830EB0.</summary>
    public readonly int Room => Capacity - Used;

    /// <summary>00830EF0: the last <paramref name="count"/> bytes read are to be read again; false when they are overwritten.</summary>
    public bool StepBack(int count)
    {
        if (count > Capacity - Used) return false;
        if (count == 0) return true;
        int offset = (int)(ReadAt - Data) - count;
        ReadAt = offset > 0 ? Data + offset : Data + Capacity + offset;
        Used += count;
        return true;
    }
}

/// <summary>wwonline's vector of pointers (008BF620, 008BF7E0, 008BF8D0): +0 count, +4 room, +8 items.</summary>
internal unsafe struct EnbWwPointerVector
{
    public int Count;
    public int Room;
    public void** Items;

    /// <summary>008BF620, at the end. Without room: a new array of 2 * (count + 1), at least 10, its rest zeroed.</summary>
    public void Add(void* item)
    {
        if (Room <= Count) Resize(Math.Max((Count + 1) * 2, 10));
        Items[Count++] = item;
    }

    /// <summary>008BF7E0: answers the item (retail's callers read it first). At a third of the room or less the room is
    /// halved, not below 10 (008BF8D0). Not as in retail: without memory for the smaller array the larger one stays, and nobody hears of it.</summary>
    public void* RemoveAt(int index)
    {
        void* item = Items[index];
        Count--;
        new Span<nint>(Items + index + 1, Count - index).CopyTo(new Span<nint>(Items + index, Count - index));
        int half = Math.Max(Room / 2, 10);
        if (Count * 3 <= Room && half < Room)
        {
            try { Resize(half); }
            catch (OutOfMemoryException) { }
        }

        return item;
    }

    private void Resize(int room)
    {
        void** items = (void**)EnbRetailHeap.AllocateMemory((uint)(room * sizeof(void*)));
        new Span<nint>(items, room).Clear();
        if (Items != null) new Span<nint>(Items, Count).CopyTo(new Span<nint>(items, Count));
        EnbRetailHeap.FreeMemory(Items);
        Items = items;
        Room = room;
    }

    public void Destruct()
    {
        Count = 0;
        EnbRetailHeap.FreeMemory(Items);
        Items = null;
    }
}

/// <summary>The byte queue of a socket (libs/wwonline wnet, 0x1C bytes): chunks of 0x400 bytes, and up to five more emptied chunks than
/// used ones kept for the next bytes. It has no lock of its own. Not as in retail: what is taken out is cleared, for a ticket goes through it at a login and the chunks stay as long as the line.</summary>
public unsafe struct EnbByteChunkQueue
{
    private const uint File = 0x00BB7500;
    private const int ChunkBytes = 0x400;

    private struct Chunk
    {
        public byte* Data;     // +0
        public int Length;     // +4
    }

    private EnbWwPointerVector _chunks;    // +0x00
    /// <summary>+0x0C (008BEA10).</summary>
    public int ByteCount;
    private EnbWwPointerVector _spare;     // +0x10

    /// <summary>The emptied chunks at hand.</summary>
    public readonly int SpareChunks => _spare.Count;

    /// <summary>The constructor.</summary>
    public void Construct() => this = default;

    /// <summary>008BE890: 008BE980, then the two arrays.</summary>
    public void Destruct()
    {
        Clear();
        _spare.Destruct();
        _chunks.Destruct();
    }

    /// <summary>008BF1C0: answers the count, 0 (reported) without a source or with a negative count. Not as in retail, which ends there: when memory runs out half way none of the bytes stays, so that the other end of the queue never meets a part of a frame.</summary>
    public int Append(byte* source, int count)
    {
        if (source == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BB74F4, File, 0xBE);
            return 0;
        }
        if (count < 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BB7594, File, 0xBF);
            return 0;
        }
        Chunk* chunk = _chunks.Count != 0 ? (Chunk*)_chunks.Items[_chunks.Count - 1] : null;
        int chunks = _chunks.Count, length = chunk != null ? chunk->Length : 0, bytes = ByteCount;
        try { Fill(chunk, source, count); }
        catch
        {
            while (_chunks.Count > chunks)
            {
                var made = (Chunk*)_chunks.Items[--_chunks.Count];
                NativeMemory.Clear(made->Data, (nuint)made->Length);
                Free(made);
            }

            if (chunk != null)
            {
                NativeMemory.Clear(chunk->Data + length, (nuint)(chunk->Length - length));
                chunk->Length = length;
            }

            ByteCount = bytes;
            throw;
        }

        return count;
    }

    private void Fill(Chunk* chunk, byte* source, int count)
    {
        for (int left = count; left != 0;)
        {
            int n = Math.Min(left, ChunkBytes);
            if (chunk != null && chunk->Length < ChunkBytes) n = Math.Min(n, ChunkBytes - chunk->Length);
            else
            {
                chunk = _spare.Count == 0 ? Make() : (Chunk*)_spare.RemoveAt(0);
                try { _chunks.Add(chunk); }
                catch
                {
                    Free(chunk);
                    throw;
                }
            }
            EnbSecretBytes.Copy(source, chunk->Data + chunk->Length, n);
            source += n;
            ByteCount += n;
            chunk->Length += n;
            left -= n;
            chunk = null;
        }
    }

    private static Chunk* Make()
    {
        var chunk = EnbRetailHeap.AllocateMemory<Chunk>();
        try { chunk->Data = (byte*)EnbRetailHeap.AllocateMemory(ChunkBytes); }
        catch
        {
            EnbRetailHeap.FreeMemory(chunk);
            throw;
        }

        chunk->Length = 0;
        return chunk;
    }

    /// <summary>008BEAC0: takes at most <paramref name="count"/> bytes out, into the target when there is one; answers how many.
    /// A chunk that is not emptied moves its rest to its start.</summary>
    public int Consume(byte* target, int count)
    {
        if (count < 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BB7564, File, 0x42);
            return 0;
        }
        int taken = 0;
        while (count != 0 && ByteCount != 0)
        {
            if (_chunks.Count == 0)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00BB754C, File, 0x4C);
                return 0;
            }
            var chunk = (Chunk*)_chunks.Items[0];
            int n = Math.Min(count, chunk->Length);
            if (target != null)
            {
                EnbSecretBytes.Copy(chunk->Data, target, n);
                target += n;
            }
            taken += n;
            chunk->Length -= n;
            count -= n;
            ByteCount -= n;
            if (chunk->Length != 0)
            {
                EnbSecretBytes.Copy(chunk->Data + n, chunk->Data, chunk->Length);    // memmove
                NativeMemory.Clear(chunk->Data + chunk->Length, (nuint)n);
                continue;
            }
            NativeMemory.Clear(chunk->Data, (nuint)n);
            var empty = (Chunk*)_chunks.RemoveAt(0);
            try { _spare.Add(empty); }
            catch (OutOfMemoryException) { Free(empty); }       // not kept for the next bytes; what was read is read all the same
            while (_chunks.Count + 5 < _spare.Count) Free((Chunk*)_spare.RemoveAt(_spare.Count - 1));
        }
        return taken;
    }

    /// <summary>008BE980: all bytes and all spare chunks; the arrays stay.</summary>
    public void Clear()
    {
        while (Consume(null, 0xFFFFFF) != 0) { }
        for (int i = 0; i < _spare.Count; i++) Free((Chunk*)_spare.Items[i]);
        _spare.Count = 0;
    }

    private static void Free(Chunk* chunk)
    {
        EnbRetailHeap.FreeMemory(chunk->Data);
        EnbRetailHeap.FreeMemory(chunk);
    }
}
