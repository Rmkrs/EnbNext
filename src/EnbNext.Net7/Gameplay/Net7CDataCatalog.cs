using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace EnbNext.Net7.Gameplay;

/// <summary>
/// Safe native decoder for the cdata.dat format. The file is kept in one native block
/// (its encoded data region is read in place) and indexed by one native table; a record
/// is decoded on request into storage the caller owns.
/// </summary>
public sealed unsafe class Net7CDataCatalog
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Entry
    {
        public uint Id;
        public int Offset;
        public int Length;
    }

    private byte* _file;
    private readonly int _dataLength;
    // Record entries in first-index order, and an open-addressed ID table of entry numbers (-1: empty).
    private Entry* _entries;
    private int* _table;
    private readonly int _mask, _shift;
    private int _count;

    private Net7CDataCatalog(byte* file, int dataLength, int capacity)
    {
        _file = file;
        _dataLength = dataLength;
        int size = 1, bits = 0;
        while (size < Math.Max(2, capacity * 2)) { size <<= 1; bits++; }
        _mask = size - 1;
        _shift = 32 - bits;
        _entries = (Entry*)NativeMemory.Alloc((nuint)Math.Max(1, capacity), (nuint)sizeof(Entry));
        _table = (int*)NativeMemory.Alloc((nuint)size, sizeof(int));
        new Span<int>(_table, size).Fill(-1);
    }

    ~Net7CDataCatalog() => Release();

    private void Release()
    {
        NativeMemory.Free(_file); _file = null;
        NativeMemory.Free(_entries); _entries = null;
        NativeMemory.Free(_table); _table = null;
    }

    public int RecordCount => _count;

    /// <summary>The record ID at <paramref name="index"/> (0..RecordCount-1), in index order (the Next item catalogue reads them all).</summary>
    public uint RecordIdAt(int index)
    {
        if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(index));
        uint id = _entries[index].Id;
        GC.KeepAlive(this);
        return id;
    }

    public static Net7CDataCatalog Load(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("CData path is required.", nameof(path));
        using var handle = File.OpenHandle(EnbNext.Installation.EnbPathCase.Resolve(path), FileMode.Open, FileAccess.Read, FileShare.Read);
        long size = RandomAccess.GetLength(handle);
        if (size > int.MaxValue)
            throw new InvalidDataException("cdata.dat exceeds supported process memory size.");
        int length = (int)size;
        byte* file = (byte*)NativeMemory.Alloc((nuint)Math.Max(1, length));
        try
        {
            var span = new Span<byte>(file, length);
            for (int read = 0; read < length;)
            {
                int n = RandomAccess.Read(handle, span[read..], read);
                if (n <= 0) throw new EndOfStreamException("cdata.dat ended before its reported length.");
                read += n;
            }
        }
        catch
        {
            NativeMemory.Free(file);
            throw;
        }
        return Index(file, length);
    }

    public static Net7CDataCatalog Decode(ReadOnlySpan<byte> file)
    {
        byte* copy = (byte*)NativeMemory.Alloc((nuint)Math.Max(1, file.Length));
        file.CopyTo(new Span<byte>(copy, file.Length));
        return Index(copy, file.Length);
    }

    // Takes ownership of the file block.
    private static Net7CDataCatalog Index(byte* block, int length)
    {
        Net7CDataCatalog? catalog = null;
        try
        {
            ReadOnlySpan<byte> file = new(block, length);
            if (file.Length < 8)
                throw new InvalidDataException("cdata.dat is shorter than its two encoded header fields.");

            Span<byte> decoded4 = stackalloc byte[4];
            DecodeBlock(file[..4], decoded4);
            uint dataLengthRaw = BinaryPrimitives.ReadUInt32LittleEndian(decoded4);
            if (dataLengthRaw > int.MaxValue)
                throw new InvalidDataException("cdata.dat data region exceeds supported process memory size.");
            int dataLength = checked((int)dataLengthRaw);
            int countOffset = checked(4 + dataLength);
            if (countOffset + 4 > file.Length)
                throw new InvalidDataException("cdata.dat encoded data length runs past EOF.");

            DecodeBlock(file.Slice(countOffset, 4), decoded4);
            uint recordCountRaw = BinaryPrimitives.ReadUInt32LittleEndian(decoded4);
            if (recordCountRaw > int.MaxValue)
                throw new InvalidDataException("cdata.dat record count exceeds supported process memory size.");
            int recordCount = checked((int)recordCountRaw);
            int indexOffset = checked(countOffset + 4);
            long indexEnd = (long)indexOffset + (long)recordCount * 8;
            if (indexEnd > file.Length)
                throw new InvalidDataException(
                    $"cdata.dat index runs past EOF: index end {indexEnd}, file {file.Length}.");
            if (recordCount == 0 && dataLength != 0)
                throw new InvalidDataException("cdata.dat has encoded record data but no index entries.");

            catalog = new Net7CDataCatalog(block, dataLength, recordCount);
            block = null;

            Span<byte> decoded8 = stackalloc byte[8];
            uint previousId = 0;
            int previousOffset = 0, lastOffset = 0;
            for (int i = 0; i < recordCount; i++)
            {
                DecodeBlock(file.Slice(indexOffset + i * 8, 8), decoded8);
                uint id = BinaryPrimitives.ReadUInt32LittleEndian(decoded8[..4]);
                uint offsetRaw = BinaryPrimitives.ReadUInt32LittleEndian(decoded8[4..]);
                if (offsetRaw > dataLengthRaw)
                    throw new InvalidDataException(
                        $"cdata.dat record {id} offset {offsetRaw} does not identify a byte inside data length {dataLengthRaw}.");
                int offset = (int)offsetRaw;

                // Net7Proxy 00404ECC writes the pointer before 00404EE2 writes
                // the preceding positive ID's length. These are independent writes,
                // including when an ID repeats or ID zero appears in the index.
                catalog._entries[catalog.FindOrAdd(id)].Offset = offset;
                if (unchecked((int)previousId) > 0)
                {
                    catalog._entries[catalog.Find(previousId)].Length = offset - previousOffset;
                    previousOffset = offset;
                }
                previousId = id;
                lastOffset = offset;
            }
            if (recordCount != 0)
                catalog._entries[catalog.Find(previousId)].Length = dataLength - lastOffset;
            return catalog;
        }
        catch
        {
            if (catalog is not null) { catalog.Release(); GC.SuppressFinalize(catalog); }
            throw;
        }
        finally
        {
            if (block != null) NativeMemory.Free(block);
        }
    }

    private int Slot(uint id) => (int)((id * 0x9E3779B1u) >> _shift) & _mask;

    private int Find(uint id)
    {
        for (int slot = Slot(id); ; slot = (slot + 1) & _mask)
        {
            int entry = _table[slot];
            if (entry < 0 || _entries[entry].Id == id) return entry;
        }
    }

    private int FindOrAdd(uint id)
    {
        int slot = Slot(id);
        for (; _table[slot] >= 0; slot = (slot + 1) & _mask)
            if (_entries[_table[slot]].Id == id) return _table[slot];
        int entry = _count++;
        _entries[entry] = new Entry { Id = id };
        _table[slot] = entry;
        return entry;
    }

    /// <summary>The decoded payload length of a present, non-empty record.</summary>
    public bool TryGetRecordLength(uint recordId, out int length)
    {
        int entry = Find(recordId);
        bool there = entry >= 0 && IsInside(_entries[entry]);
        length = there ? _entries[entry].Length : 0;
        GC.KeepAlive(this);
        return there;
    }

    // A record has at least one byte, all of them in the data region. An index with an ID twice, or with offsets that go back, can give one
    // that has not: such a record is not there.
    private bool IsInside(in Entry record) =>
        record.Length > 0 && record.Offset >= 0 && (long)record.Offset + record.Length <= _dataLength;

    /// <summary>Decodes a present, non-empty record into the start of <paramref name="destination"/>.</summary>
    public bool TryDecodeRecord(uint recordId, Span<byte> destination, out int length)
    {
        int entry = Find(recordId);
        if (entry < 0 || !IsInside(_entries[entry]))
        {
            length = 0;
            GC.KeepAlive(this);
            return false;
        }
        Entry record = _entries[entry];
        if (destination.Length < record.Length)
            throw new ArgumentException("CData record does not fit the destination.", nameof(destination));
        DecodeBlock(new ReadOnlySpan<byte>(_file + 4 + record.Offset, record.Length), destination[..record.Length]);
        GC.KeepAlive(this);
        length = record.Length;
        return true;
    }

    /// <summary>A copied record (tests and tools); the session decodes into its own storage.</summary>
    public bool TryGetRecord(uint recordId, out Net7CDataRecord? record)
    {
        if (!TryGetRecordLength(recordId, out int length))
        {
            record = null;
            return false;
        }

        byte[] payload = new byte[length];
        TryDecodeRecord(recordId, payload, out _);
        record = new Net7CDataRecord(recordId, payload);
        return true;
    }

    public static void DecodeBlock(ReadOnlySpan<byte> encoded, Span<byte> decoded)
    {
        if (decoded.Length != encoded.Length)
            throw new ArgumentException("CData decode destination length must equal encoded length.", nameof(decoded));
        for (int i = 0; i < encoded.Length; i++)
            decoded[i] = unchecked((byte)(encoded[encoded.Length - 1 - i] + i + 0x6A));
    }
}

public sealed record Net7CDataRecord(uint RecordId, byte[] Payload);
