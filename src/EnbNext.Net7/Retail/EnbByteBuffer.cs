using System.Runtime.InteropServices;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Retail;

/// <summary>Retail's byte buffer (shared/auxdata, 0x1C bytes): the body of a packet being written, or a view over a received
/// frame, with one position for reading and writing. Its reports carry the addresses of retail's strings.</summary>
public unsafe struct EnbByteBuffer
{
    private const uint File = 0x00B73424;

    /// <summary>+0x00. (+0x04 is never written or read.)</summary>
    public byte* Data;
    /// <summary>+0x08.</summary>
    public int Length;
    /// <summary>+0x0C.</summary>
    public int Capacity;
    /// <summary>+0x10: the step the capacity grows by.</summary>
    public int Growth;
    /// <summary>+0x14. -1 for a view of no bytes (see <see cref="SetSize"/>): its first read then gets the byte before the data.</summary>
    public int Position;
    /// <summary>+0x18: the data is freed with the buffer.</summary>
    public bool Owns;
    /// <summary>Not in retail: the end of the memory that <see cref="ReadCString"/> may look at. Retail's search runs on past the
    /// length; here it reads the rest of the same heap block as it is, and 0 behind that.</summary>
    public byte* BlockEnd;

    /// <summary>004AAB60: an empty buffer with room.</summary>
    public void Construct(int capacity, int growth)
    {
        Clear(growth);
        if (capacity != 0)
        {
            Data = (byte*)EnbRetailHeap.AllocateMemory((uint)capacity);
            Owns = true;
            BlockEnd = Data + capacity;
        }
        Capacity = capacity;
    }

    /// <summary>004AABE0: over data that exists, or over a copy of it. No data or no size: reported, and empty.</summary>
    public void ConstructView(byte* data, int size, int growth, bool copy)
    {
        Clear(growth);
        if (data == null || size < 1)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B73460, File, 0x2A);
            return;
        }
        if (copy)
        {
            Data = (byte*)EnbRetailHeap.AllocateMemory((uint)size);
            Owns = true;
            NativeMemory.Copy(data, Data, (nuint)size);
        }
        else Data = data;
        Capacity = size;
        Length = size;
        BlockEnd = Data + size;
    }

    private void Clear(int growth)
    {
        Data = null;
        Length = 0;
        Capacity = 0;
        Position = 0;
        Owns = false;
        Growth = growth;
        BlockEnd = null;
    }

    /// <summary>004AACB0.</summary>
    public readonly void Destruct()
    {
        if (Owns) EnbRetailHeap.FreeMemory(Data);
    }

    /// <summary>004AB430: length and capacity. A position at or past the new length goes to the byte before the last, so with 0
    /// bytes it is -1.</summary>
    public void SetSize(int size)
    {
        Capacity = size;
        Length = size;
        if (Position >= size) Position = size - 1;
    }

    /// <summary>004AACE0: the bytes that are there, at most <paramref name="count"/>; the rest of the target stays as it was.
    /// Answers how many, 0 past the length, -1 (reported) without a target or with a negative count.</summary>
    public int Read(void* target, int count)
    {
        if (target == null || count < 0)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B7347C, File, 0x4B);
            return -1;
        }
        if (count == 0) return 0;
        if (Position > Length)
        {
            EnbFrameTexts.Short(); // Next's own
            return 0;
        }
        int n = Math.Min(count, Length - Position);
        if (n != count) EnbFrameTexts.Short(); // Next's own
        NativeMemory.Copy(Data + Position, target, (nuint)n);
        Position += n;
        return n;
    }

    /// <summary>004AADA0: <see cref="Read"/> from another position, which stays the buffer's.</summary>
    public int ReadAt(int position, void* target, int count)
    {
        if (position < 0)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B73498, File, 0xDF);
            return -1;
        }
        Position = position;
        return Read(target, count);
    }

    /// <summary>004AB2A0: a position below 0 is reported and answered with -1; the length is not looked at.</summary>
    public int SetPosition(int position)
    {
        if (position < 0)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B73498, File, 0xDF);
            return -1;
        }
        Position = position;
        return position;
    }

    /// <summary>004AB2E0: the position moved; the new one. Below 0: reported, and it stays.</summary>
    public int MovePosition(int by)
    {
        int position = by + Position;
        if (position < 0) EnbRetailReport.ReportAssertionFailure(0x00B73498, File, 0xDF);
        else Position = position;
        return Position;
    }

    /// <summary>004AAE90: a new heap copy of the text up to and with its 0, one more 0 behind it; null past the length. Without a 0
    /// before the length: reported, and what is there. AT the length the search does not meet it and runs on to a 0; nothing
    /// is copied then, and the text holds what its block held.</summary>
    public byte* ReadCString()
    {
        if (Position > Length) return null;
        int at = Position;
        if (ByteAt(at) != 0)
        {
            do
            {
                at++;
                if (at == Length)
                {
                    EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x76);
                    EnbFrameTexts.Short(); // Next's own
                    at = Length - 1;
                    break;
                }
            }
            while (ByteAt(at) != 0);
        }
        int count = at - Position + 1;
        if (count <= 0) return null;
        byte* text = (byte*)EnbRetailHeap.AllocateMemory((uint)(count + 1));
        int n = Math.Min(count, Length - Position);
        NativeMemory.Copy(Data + Position, text, (nuint)n);
        EnbFrameTexts.Text(Position, n); // Next's own
        Position += n;
        if (n != count)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B734A4, File, 0x82);
            EnbFrameTexts.Short(); // Next's own
        }
        text[count] = 0;
        return text;
    }

    private readonly byte ByteAt(int index) => Data + index < BlockEnd ? Data[index] : (byte)0;

    /// <summary>004AAFC0: writes at the position; the length follows when it ends behind it. Answers the count, or -1 (reported)
    /// without a source or with a negative count.</summary>
    public int Append(void* source, int count)
    {
        if (source == null || count < 0)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B7347C, File, 0x8E);
            return -1;
        }
        int end = Position + count;
        if (end > Capacity)
        {
            int capacity = Capacity;
            do capacity += Growth;
            while (capacity < end);
            if (Resize(capacity) == -1) return -1;
        }
        if (count == 0) return 0;
        EnbSecretBytes.Copy((byte*)source, Data + Position, count); // the ticket is written here too
        Position += count;
        if (Length <= Position) Length = Position;
        return count;
    }

    /// <summary>004AB140: the text with its 0.</summary>
    public void AppendCString(byte* text)
    {
        byte* end = text;
        while (*end != 0) end++;
        Append(text, (int)(end - text) + 1);
    }

    /// <summary>004AB460: another block of exactly <paramref name="capacity"/> bytes, the old bytes that fit moved over. Answers
    /// the capacity, or -1 (reported) when it is negative.</summary>
    public int Resize(int capacity)
    {
        if (capacity < 0)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B734E4, File, 299);
            return -1;
        }
        byte* block = capacity != 0 ? (byte*)EnbRetailHeap.AllocateMemory((uint)capacity) : null;
        if (capacity < Length)
        {
            Length = capacity;
            if (capacity < Position) Position = capacity;
        }
        if (block != null && Data != null) NativeMemory.Copy(Data, block, (nuint)Length);
        if (Owns) EnbRetailHeap.FreeMemory(Data);
        Data = block;
        Capacity = capacity;
        Owns = block != null;
        BlockEnd = block + capacity;
        return capacity;
    }
}
