using System.Buffers.Binary;
using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Net7.Tests;

/// <summary>For the tests of the packet classes: the body of a frame, written field by field, and what comes out of the factory for it.
/// The classes that use it stand in <see cref="EnbSharedGlobalsCollection"/>, where nothing else runs, so the counts of the process's
/// retail heap are exact.</summary>
internal sealed unsafe class EnbPacketTestFrame
{
    private readonly List<byte> _body = [];

    public int Length => _body.Count;
    public byte[] ToArray() => [.. _body];

    public EnbPacketTestFrame Int(params int[] values) => Add(values, 4, BinaryPrimitives.WriteInt32LittleEndian);
    public EnbPacketTestFrame Short(params short[] values) => Add(values, 2, BinaryPrimitives.WriteInt16LittleEndian);
    public EnbPacketTestFrame Float(params float[] values) => Add(values, 4, BinaryPrimitives.WriteSingleLittleEndian);
    public EnbPacketTestFrame Net(params int[] values) => Add(values, 4, BinaryPrimitives.WriteInt32BigEndian);
    public EnbPacketTestFrame NetFloat(params float[] values) => Add(values, 4, BinaryPrimitives.WriteSingleBigEndian);
    public EnbPacketTestFrame NetShort(params short[] values) => Add(values, 2, BinaryPrimitives.WriteInt16BigEndian);
    public EnbPacketTestFrame Byte(params byte[] values) { _body.AddRange(values); return this; }
    public EnbPacketTestFrame Append(EnbPacketTestFrame other) { _body.AddRange(other._body); return this; }
    /// <summary>The characters and their 0.</summary>
    public EnbPacketTestFrame Text(string text) => Chars(text).Byte(0);
    public EnbPacketTestFrame Chars(string text) => Byte(Encoding.Latin1.GetBytes(text));
    /// <summary>A 2-byte length and the characters (0086EB50).</summary>
    public EnbPacketTestFrame Shared(string text) => Short((short)text.Length).Chars(text);

    private delegate void Writer<T>(Span<byte> to, T value);

    private EnbPacketTestFrame Add<T>(T[] values, int size, Writer<T> write)
    {
        Span<byte> bytes = stackalloc byte[size];
        foreach (var value in values)
        {
            write(bytes, value);
            foreach (byte b in bytes) _body.Add(b);
        }
        return this;
    }

    /// <summary>The packet of the first <paramref name="length"/> bytes (all of them without one).</summary>
    public EnbPacket* Make(short opcode, int length = -1)
    {
        if (length < 0) length = _body.Count;
        byte* frame = Frame(opcode, length);
        try { return EnbPacketFactory.FromFrame(frame); }
        finally { EnbRetailHeap.FreeMemory(frame); }
    }

    /// <summary>The frame itself, for the caller to free.</summary>
    public byte* Frame(short opcode, int length = -1)
    {
        if (length < 0) length = _body.Count;
        byte* frame = (byte*)EnbRetailHeap.AllocateMemory((uint)length + 4);
        *(short*)frame = (short)(length + 4);
        *(short*)(frame + 2) = opcode;
        for (int i = 0; i < length; i++) frame[4 + i] = _body[i];
        return frame;
    }

    public T* Make<T>(short opcode, int length = -1) where T : unmanaged => (T*)Make(opcode, length);

    /// <summary>Blocks of the small sizes go back to the heap filled with
    /// <paramref name="value"/>, so what a constructor leaves unset can be seen.</summary>
    public static void Dirty(byte value)
    {
        const int Each = 4;
        void** blocks = stackalloc void*[Each];
        for (uint size = 11; size < 0x400; size += 16)     // the most that each size class holds
        {
            for (int i = 0; i < Each; i++) blocks[i] = EnbRetailHeap.AllocateMemory(size);
            for (int i = 0; i < Each; i++)
            {
                new Span<byte>(blocks[i], (int)size).Fill(value);
                EnbRetailHeap.FreeMemory(blocks[i]);
            }
        }
    }

    /// <summary>At every length from nothing to the whole body: the packet is made and freed, the heap holds as many blocks and bytes
    /// as before, and the GC heap got nothing.</summary>
    public void EveryLengthLeavesBothHeapsAsTheyWere(short opcode)
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        byte* frame = (byte*)EnbRetailHeap.AllocateMemory((uint)_body.Count + 4);
        Round(opcode, frame);
        uint blocks = heap->GetUsedBlocks(), bytes = heap->GetUsedBytes();
        long managed = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20; i++) Round(opcode, frame);
        Assert.Equal(managed, GC.GetAllocatedBytesForCurrentThread());
        Assert.Equal((blocks, bytes), (heap->GetUsedBlocks(), heap->GetUsedBytes()));
        EnbRetailHeap.FreeMemory(frame);
    }

    private void Round(short opcode, byte* frame)
    {
        for (int length = 0; length <= _body.Count; length++)
        {
            *(short*)frame = (short)(length + 4);
            *(short*)(frame + 2) = opcode;
            for (int i = 0; i < length; i++) frame[4 + i] = _body[i];
            EnbPacket.Delete(EnbPacketFactory.FromFrame(frame));
        }
    }
}
