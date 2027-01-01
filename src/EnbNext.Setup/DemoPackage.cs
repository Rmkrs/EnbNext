using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace EnbNext.Setup;

/// <summary>A piece of a Wise installer: a raw deflate stream.</summary>
/// <param name="At">Where it begins in the file.</param>
/// <param name="Packed">Its length there; the CRC-32 of what comes out stands behind it.</param>
internal sealed record WisePiece(string Name, long At, long Packed, long Length);

/// <param name="Inner">The name inside the cabinets.</param>
/// <param name="Path">Below the folder of the game, with "/".</param>
internal sealed record DemoFile(string Inner, string Path, long Length, uint Crc);

/// <summary>The demo of Earth &amp; Beyond, which has the whole game. Its installer, a Wise one of 1999, has EA's own setup with the game in cabinets. None of it is run here: the pieces are where this table says, in the one file that has this checksum, and the files come out of the
/// cabinets as they are read, with nothing written down in between.</summary>
internal sealed class DemoPackage(long length, string sha256, WisePiece[] cabinets, DemoFile[] files)
{
    public static readonly Uri Address = new("https://downloads.net-7.org/eandb_demo.exe");

    public long Length => length;
    public string Sha256 => sha256;
    public IReadOnlyList<DemoFile> Files => files;
    public long Unpacked { get; } = files.Sum(static f => f.Length);

    private static readonly Lazy<DemoPackage> s_known = new(static () =>
    {
        using var text = new StreamReader(typeof(DemoPackage).Assembly.GetManifestResourceStream("demo.txt")!);
        string[] head = text.ReadLine()!.Split('\t');
        var cabinets = new List<WisePiece>();
        var files = new List<DemoFile>();
        while (text.ReadLine() is { } line)
        {
            string[] part = line.Split('\t');
            if (part[0] == "*") cabinets.Add(new(part[1], long.Parse(part[2]), long.Parse(part[3]), long.Parse(part[4])));
            else files.Add(new(part[0], part[1], long.Parse(part[2]), Convert.ToUInt32(part[3], 16)));
        }

        return new(long.Parse(head[0]), head[1], [.. cabinets], [.. files]);
    });

    /// <summary>The one that is known.</summary>
    public static DemoPackage Known => s_known.Value;

    /// <summary>All files of the game into a folder. Each is held against its length and its checksum; the first that is not right, or is not there at the end, ends it.</summary>
    /// <exception cref="InvalidDataException">The package is not as it has to be.</exception>
    /// <param name="done">Hears of each file, with its length.</param>
    public void Unpack(Stream package, string folder, Action<long> done, CancellationToken stop)
    {
        // Two inner names differ in capitals alone.
        var wanted = files.ToDictionary(static f => f.Inner, StringComparer.Ordinal);
        foreach (var piece in cabinets)
        {
            using var packed = new Part(package, piece.At, piece.Packed);
            using var inflated = new DeflateStream(packed, CompressionMode.Decompress);
            var whole = new Counted(inflated);
            Cabinet.Read(whole, (name, size, date, write) =>
            {
                stop.ThrowIfCancellationRequested();
                if (!wanted.Remove(name, out var file)) throw new InvalidDataException($"{piece.Name} has a file that is not known: {name}.");
                if (size != file.Length) throw new InvalidDataException($"{file.Path} has another length.");
                string path = System.IO.Path.Combine(folder, file.Path);
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
                uint crc;
                using (var into = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None)) crc = write(into);
                if (crc != file.Crc) throw new InvalidDataException($"{file.Path} has another checksum.");
                File.SetLastWriteTime(path, date);
                done(file.Length);
            });
            whole.Finish();
            byte[] sum = new byte[4];
            package.Position = piece.At + piece.Packed;
            package.ReadExactly(sum);
            if (whole.Count != piece.Length || whole.Crc != BinaryPrimitives.ReadUInt32LittleEndian(sum)) throw new InvalidDataException($"{piece.Name} is damaged.");
        }

        if (wanted.Count > 0) throw new InvalidDataException($"{wanted.Count} files are not in the package, {wanted.Values.First().Path} among them.");
    }

    // A part of a file, forwards only.
    private sealed class Part(Stream all, long at, long length) : Stream
    {
        private long _done;

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            all.Position = at + _done;
            int read = all.Read(buffer[..(int)Math.Min(buffer.Length, length - _done)]);
            _done += read;
            return read;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => length;
        public override long Position { get => _done; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}

/// <summary>What was read so far of a stream, and its CRC-32.</summary>
internal sealed class Counted(Stream from)
{
    private readonly byte[] _rest = new byte[1 << 15];

    public long Count { get; private set; }
    public uint Crc { get; private set; }

    public void Read(Span<byte> into)
    {
        try { from.ReadExactly(into); }
        catch (EndOfStreamException) { throw new InvalidDataException("It ends too early."); }
        Take(into);
    }

    public void Skip(long count)
    {
        if (count < 0) throw new InvalidDataException("Its parts are not in their order.");
        for (; count > 0; count -= Math.Min(count, _rest.Length)) Read(_rest.AsSpan(0, (int)Math.Min(count, _rest.Length)));
    }

    public void Finish()
    {
        for (int read; (read = from.Read(_rest)) > 0;) Take(_rest.AsSpan(0, read));
    }

    private void Take(ReadOnlySpan<byte> bytes)
    {
        Count += bytes.Length;
        Crc = EnbNext.App.EnbUpdateFile.CrcOf(bytes, Crc);
    }
}

/// <summary>A cabinet of Microsoft's, read forwards once. Only what EA's have: one file for each cabinet, nothing reserved, packed as MSZIP.</summary>
internal static class Cabinet
{
    /// <summary>The bytes of the file into a stream; its CRC-32.</summary>
    public delegate uint Write(Stream into);

    private const int Window = 1 << 15;

    private sealed record Folder(long At, int Blocks);
    private sealed record Entry(string Name, long Length, long At, int Folder, DateTime Date);

    public static void Read(Counted from, Action<string, long, DateTime, Write> file)
    {
        Span<byte> head = stackalloc byte[36];
        from.Read(head);
        if (!head[..4].SequenceEqual("MSCF"u8)) throw new InvalidDataException("It is no cabinet.");
        int folders = BinaryPrimitives.ReadUInt16LittleEndian(head[26..]), count = BinaryPrimitives.ReadUInt16LittleEndian(head[28..]);
        if (BinaryPrimitives.ReadUInt16LittleEndian(head[30..]) != 0) throw new InvalidDataException("It is a cabinet of another kind.");
        var places = new Folder[folders];
        Span<byte> entry = stackalloc byte[16];
        for (int i = 0; i < folders; i++)
        {
            from.Read(entry[..8]);
            if (BinaryPrimitives.ReadUInt16LittleEndian(entry[6..]) != 1) throw new InvalidDataException("It is packed in another way.");
            places[i] = new(BinaryPrimitives.ReadUInt32LittleEndian(entry), BinaryPrimitives.ReadUInt16LittleEndian(entry[4..]));
        }

        from.Skip(BinaryPrimitives.ReadUInt32LittleEndian(head[16..]) - from.Count);
        var entries = new Entry[count];
        var name = new List<byte>();
        Span<byte> one = stackalloc byte[1];
        for (int i = 0; i < count; i++)
        {
            from.Read(entry);
            name.Clear();
            for (from.Read(one); one[0] != 0; from.Read(one)) name.Add(one[0]);
            entries[i] = new(Encoding.Latin1.GetString([.. name]), BinaryPrimitives.ReadUInt32LittleEndian(entry), BinaryPrimitives.ReadUInt32LittleEndian(entry[4..]), BinaryPrimitives.ReadUInt16LittleEndian(entry[8..]),
                DateOf(BinaryPrimitives.ReadUInt16LittleEndian(entry[10..]), BinaryPrimitives.ReadUInt16LittleEndian(entry[12..])));
        }

        for (int i = 0; i < folders; i++)
        {
            from.Skip(places[i].At - from.Count);
            var blocks = new Blocks(from, places[i].Blocks);
            long at = 0;
            foreach (var e in entries.Where(e => e.Folder == i).OrderBy(static e => e.At).ThenBy(static e => e.Length))
            {
                if (e.At != at) throw new InvalidDataException("Its files are not one behind the other.");
                at += e.Length;
                file(e.Name, e.Length, e.Date, into => blocks.Copy(into, e.Length));
            }

            blocks.Finish();
        }
    }

    private static DateTime DateOf(int date, int time)
    {
        try { return new((date >> 9) + 1980, date >> 5 & 15, date & 31, time >> 11, time >> 5 & 63, (time & 31) * 2, DateTimeKind.Local); }
        catch (ArgumentOutOfRangeException) { return new(2002, 9, 1, 0, 0, 0, DateTimeKind.Local); }
    }

    // The blocks of a folder as one stream. Each is a deflate stream of its own that may point back into the 32 KB before it: they go before it as a block that is not packed.
    private sealed class Blocks(Counted from, int count)
    {
        private readonly byte[] _packed = new byte[5 + Window + (1 << 16)], _plain = new byte[Window], _window = new byte[Window];
        private int _length, _at, _had, _done;

        public uint Copy(Stream into, long length)
        {
            uint crc = 0;
            while (length > 0)
            {
                if (_at == _length) Next();
                var part = _plain.AsSpan(_at, (int)Math.Min(length, _length - _at));
                into.Write(part);
                crc = EnbNext.App.EnbUpdateFile.CrcOf(part, crc);
                _at += part.Length;
                length -= part.Length;
            }

            return crc;
        }

        /// <summary>What no file has.</summary>
        public void Finish()
        {
            while (_done < count) Next();
        }

        private void Next()
        {
            Span<byte> head = stackalloc byte[10];
            if (_done++ == count) throw new InvalidDataException("It has too few blocks.");
            from.Read(head);
            int packed = BinaryPrimitives.ReadUInt16LittleEndian(head[4..]) - 2, plain = BinaryPrimitives.ReadUInt16LittleEndian(head[6..]);
            if (packed <= 0 || plain is 0 or > Window || head[8] != 'C' || head[9] != 'K') throw new InvalidDataException("A block is damaged.");
            int before = 0;
            if (_had > 0)
            {
                _packed[0] = 0; // one that is not the last, and not packed
                BinaryPrimitives.WriteUInt16LittleEndian(_packed.AsSpan(1), (ushort)_had);
                BinaryPrimitives.WriteUInt16LittleEndian(_packed.AsSpan(3), (ushort)~_had);
                _window.AsSpan(Window - _had).CopyTo(_packed.AsSpan(5));
                before = 5 + _had;
            }

            from.Read(_packed.AsSpan(before, packed));
            using (var inflate = new DeflateStream(new MemoryStream(_packed, 0, before + packed, false), CompressionMode.Decompress))
                try
                {
                    if (_had > 0) inflate.ReadExactly(_window.AsSpan(Window - _had));
                    inflate.ReadExactly(_plain.AsSpan(0, plain));
                }
                catch (EndOfStreamException) { throw new InvalidDataException("A block is too short."); }

            if (plain == Window) _plain.CopyTo(_window, 0);
            else
            {
                _window.AsSpan(plain).CopyTo(_window);
                _plain.AsSpan(0, plain).CopyTo(_window.AsSpan(Window - plain));
            }

            (_length, _at, _had) = (plain, 0, Math.Min(Window, _had + plain));
        }
    }
}
