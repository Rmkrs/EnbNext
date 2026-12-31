using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Compression;
using EnbNext.Net7.Retail;
using System.Runtime.InteropServices;

namespace EnbNext.App;

/// <summary>The black box: the last ten minutes of play, in memory alone, until the player wants a file of them. <see cref="NextRecording"/> fills it as it fills a file, on its own thread and never on the game's; here a second of pictures is laid out by columns, packed and put
/// behind the others, and what is too old goes. <para>No name and no chat comes in here (<see cref="EnbNext.Net7.Retail.EnbFrameTexts"/>), so a file has none.</para> <para>Two stores, each with a fixed maximum. The numbers go back ten minutes. The server's messages go back to the
/// last entry into a sector that lies before those, for a playing begins there; when they are more than their store holds, the oldest go and the file says that it cannot be played from its beginning.</para> <para>The file: 64 bytes ("ENBBOX1\n"; version, length of this head, flags:
/// 1 can be played, milliseconds, 4 bytes each; its beginning, ticks of UTC, and the length of what is packed, 8 each; 0), then all else packed with gzip: "ENBREC2\n" and the pieces of a recording, those of <see cref="Columns"/> with 0x80 in their kind and many in
/// one.</para></summary>
internal sealed class NextBlackBox : IDisposable
{
    internal static readonly TimeSpan Back = TimeSpan.FromMinutes(10);
    internal const int HeadSize = 64, Version = 1, CanBePlayed = 1, Columns = 0x80;
    internal static ReadOnlySpan<byte> Magic => "ENBBOX1\n"u8;
    private const int MostNumbers = 32 << 20, MostMessages = 8 << 20, MostTexts = 256 << 10, MostTogether = 64 << 10;

    /// <summary>A piece of one of the stores: packed there, so long when it is not.</summary>
    private readonly record struct Chunk(long At, int Packed, int Plain, long From, long To, bool Begins);

    /// <summary>Packed pieces, one behind the other, in pages that are used again. The oldest go when it is full.</summary>
    private sealed class Store(int most)
    {
        private const int Page = 256 << 10;
        public readonly Queue<Chunk> Chunks = [];
        private readonly Queue<byte[]> _pages = [];
        private readonly Stack<byte[]> _free = [];
        private byte[][] _all = [];
        private long _first, _end; // of the first page, and behind the last byte

        public long Bytes => (long)(_pages.Count + _free.Count) * Page;

        public void Add(ReadOnlySpan<byte> packed, int plain, long from, long to, bool begins)
        {
            while (Chunks.Count > 0 && _end + packed.Length - Chunks.Peek().At > most - Page) Drop();
            long at = _end;
            for (var rest = packed; rest.Length > 0;)
            {
                if (_end == _first + (long)_pages.Count * Page)
                {
                    _pages.Enqueue(_free.TryPop(out var free) ? free : GC.AllocateUninitializedArray<byte>(Page));
                    _all = [.. _pages];
                }

                int offset = (int)((_end - _first) % Page), part = Math.Min(rest.Length, Page - offset);
                rest[..part].CopyTo(_all[(int)((_end - _first) / Page)].AsSpan(offset));
                _end += part;
                rest = rest[part..];
            }

            Chunks.Enqueue(new(at, packed.Length, plain, from, to, begins));
        }

        public void Drop()
        {
            Chunks.Dequeue();
            long keep = Chunks.TryPeek(out var next) ? next.At : _end;
            bool gone = false;
            for (; _pages.Count > 0 && _first + Page <= keep; _first += Page, gone = true) _free.Push(_pages.Dequeue());
            if (gone) _all = [.. _pages];
        }

        /// <summary>False: it has gone meanwhile.</summary>
        public bool Read(in Chunk chunk, Span<byte> to)
        {
            if (!Chunks.TryPeek(out var first) || chunk.At < first.At) return false;
            int done = 0;
            while (done < chunk.Packed)
            {
                long at = chunk.At + done - _first;
                int offset = (int)(at % Page), part = Math.Min(chunk.Packed - done, Page - offset);
                _all[(int)(at / Page)].AsSpan(offset, part).CopyTo(to[done..]);
                done += part;
            }

            return true;
        }
    }

    /// <summary>Pieces of one kind and one length: each a row of words, the time first.</summary>
    private sealed class Rows
    {
        public byte[] Bytes = [];
        public int Count, Body;
        public long From;
        public int Row => 8 + (Body + 3 & ~3);

        public bool Add(long when, ReadOnlySpan<byte> body)
        {
            if (Count == 0) (Body, From) = (body.Length, when);
            else if (body.Length != Body) return false;
            int at = Count * Row;
            if (Bytes.Length < at + Row) Array.Resize(ref Bytes, Math.Max(at + Row, Bytes.Length * 2));
            var row = Bytes.AsSpan(at, Row);
            BinaryPrimitives.WriteInt64LittleEndian(row, when);
            body.CopyTo(row[8..]);
            row[(8 + body.Length)..].Clear();
            Count++;
            return true;
        }

        // Each word less that of the row before, the sign in the lowest bit; then the first bytes of all of them, the second ones and on. Most of it is 0 then.
        public void Lay(Span<byte> to)
        {
            int count = Count, words = Row / 4;
            var from = MemoryMarshal.Cast<byte, int>(Bytes.AsSpan(0, count * Row));
            for (int w = 0; w < words; w++)
            {
                var column = to.Slice(w * 4 * count, 4 * count);
                int last = 0;
                for (int i = 0, at = w; i < count; i++, at += words)
                {
                    int less = from[at] - last;
                    last = from[at];
                    uint one = (uint)(less << 1 ^ less >> 31);
                    column[i] = (byte)one;
                    column[count + i] = (byte)(one >> 8);
                    column[2 * count + i] = (byte)(one >> 16);
                    column[3 * count + i] = (byte)(one >> 24);
                }
            }
        }
    }

    /// <summary>Bytes that grow, and are used again.</summary>
    private sealed class Heap
    {
        public byte[] Bytes = [];
        public int Length;
        public long From;
        public ReadOnlySpan<byte> Span => Bytes.AsSpan(0, Length);

        public Span<byte> Add(int count)
        {
            if (Bytes.Length < Length + count) Array.Resize(ref Bytes, Math.Max(Math.Max(Length + count, 4096), Bytes.Length * 2));
            var to = Bytes.AsSpan(Length, count);
            Length += count;
            return to;
        }
    }

    // What the recorder writes into: blocks of whole pieces.
    private sealed class Sink(NextBlackBox box) : Stream
    {
        private bool _begun;
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> bytes)
        {
            lock (box._gate)
            {
                if (!_begun)
                {
                    _begun = true;
                    box.Begin(this, bytes);
                }
                else if (box._sink == this) box.Take(bytes); // a session that is over speaks no more when the next one has begun
            }
        }
    }

    private readonly object _gate = new();
    private readonly Dictionary<byte, Rows> _rows = new() { [(byte)NextRecording.Kind.Picture] = new(), [(byte)NextRecording.Kind.Turn] = new(), [(byte)NextRecording.Kind.Event] = new() };
    private readonly Heap _others = new(), _messages = new(), _plain = new();
    private Heap _texts = new();
    private byte[] _packed = [];
    private Store _numbersKept = new(MostNumbers), _messagesKept = new(MostMessages);
    private Sink? _sink;
    private long _clock, _utc, _now, _cut, _frequency = Stopwatch.Frequency;
    private bool _begins;
    private int _saves;

    /// <summary>How long it goes back; the tests do not wait ten minutes.</summary>
    internal TimeSpan Keeps { get; init; } = Back;

    /// <summary>The recorder that fills it: each session begins it anew.</summary>
    internal NextRecording Recording { get; }

    /// <param name="log">Hears of faults alone.</param>
    public NextBlackBox(Action<string> log)
    {
        Recording = new("", line => { if (line.Contains("it ends here", StringComparison.Ordinal)) log("BLACK BOX: " + line); }) { WithoutNames = true, Make = _ => new Sink(this), Wanted = Wanted, Ended = Forget };
    }

    public void Dispose() => Recording.Dispose();

    /// <summary>The player's option; off until he says otherwise. Off, there is nothing of it: no memory, no thread, nothing is measured. Without a host, in tests: on.</summary>
    internal bool Wanted() => Recording.Host is not { } host || host.Window.Preferences.QualityOfLife?.BlackBox == true;

    // He has turned it off: nothing of it stays.
    private void Forget()
    {
        lock (_gate)
        {
            (_sink, _numbersKept, _messagesKept, _texts, _packed) = (null, new(MostNumbers), new(MostMessages), new(), []);
            EnbFrameTexts.Forget();
            foreach (var heap in (ReadOnlySpan<Heap>)[_others, _messages, _plain]) (heap.Bytes, heap.Length) = ([], 0);
            foreach (var rows in _rows.Values) (rows.Bytes, rows.Count) = ([], 0);
        }
    }

    /// <summary>What it holds in memory now.</summary>
    internal long Bytes { get { lock (_gate) return _numbersKept.Bytes + _messagesKept.Bytes + _texts.Bytes.Length + _others.Bytes.Length + _messages.Bytes.Length + _plain.Bytes.Length + _packed.Length + _rows.Values.Sum(static r => (long)r.Bytes.Length); } }

    /// <summary>There is something to save.</summary>
    internal bool HasAny { get { lock (_gate) return _sink is not null; } }

    // ---- under the lock

    private void Begin(Sink sink, ReadOnlySpan<byte> head)
    {
        (_sink, _begins) = (sink, !Recording.InTheMiddle);
        (_numbersKept, _messagesKept, _texts) = (new(MostNumbers), new(MostMessages), new());
        foreach (var rows in _rows.Values) rows.Count = 0;
        _others.Length = _messages.Length = 0;
        _frequency = BinaryPrimitives.ReadInt64LittleEndian(head[8..]);
        _utc = BinaryPrimitives.ReadInt64LittleEndian(head[16..]);
        _clock = _now = _cut = Stopwatch.GetTimestamp();
    }

    private void Take(ReadOnlySpan<byte> pieces)
    {
        while (pieces.Length >= NextRecording.HeadSize)
        {
            int length = BinaryPrimitives.ReadInt32LittleEndian(pieces[1..]);
            var piece = pieces[..(NextRecording.HeadSize + length)];
            pieces = pieces[piece.Length..];
            _now = Math.Max(_now, BinaryPrimitives.ReadInt64LittleEndian(piece[5..]));
            One(piece);
        }

        if (_now - _cut < _frequency) return;
        CutNumbers();
        if (_messages.Length > 0 && (_messages.Length > MostTogether || _now - _messages.From > 5 * _frequency)) CutMessages();
        LetGo();
    }

    private void One(ReadOnlySpan<byte> piece)
    {
        var kind = (NextRecording.Kind)piece[0];
        long when = BinaryPrimitives.ReadInt64LittleEndian(piece[5..]);
        switch (kind)
        {
            case NextRecording.Kind.Picture or NextRecording.Kind.Turn or NextRecording.Kind.Event:
                if (!_rows[(byte)kind].Add(when, piece[NextRecording.HeadSize..])) Into(_others, piece, when);
                break;
            case NextRecording.Kind.Text:
                if (_texts.Length + piece.Length > MostTexts) ForgetTexts();
                if (_texts.Length + piece.Length <= MostTexts) Into(_texts, piece, when);
                break;
            case NextRecording.Kind.Frame or NextRecording.Kind.Out:
                // An entry into another sector: a playing can begin here.
                if (kind == NextRecording.Kind.Frame && BinaryPrimitives.ReadUInt16LittleEndian(piece[(NextRecording.HeadSize + 2)..]) == 0x3A)
                {
                    CutMessages();
                    _begins = true;
                }

                Into(_messages, piece, when);
                if (_messages.Length > MostTogether) CutMessages();
                break;
            default:
                Into(_others, piece, when);
                break;
        }
    }

    private static void Into(Heap to, ReadOnlySpan<byte> piece, long when)
    {
        if (to.Length == 0) to.From = when;
        piece.CopyTo(to.Add(piece.Length));
    }

    // The names of the threads and of the kinds of things are said once and stay; which windows were open, and what was slow, only as long as the pictures.
    private void ForgetTexts()
    {
        var kept = new Heap();
        for (var rest = _texts.Span; rest.Length > 0;)
        {
            var piece = rest[..(NextRecording.HeadSize + BinaryPrimitives.ReadInt32LittleEndian(rest[1..]))];
            rest = rest[piece.Length..];
            long when = BinaryPrimitives.ReadInt64LittleEndian(piece[5..]);
            var text = piece[NextRecording.HeadSize..];
            if (when >= _now - Ticks || !text.StartsWith("windows "u8) && !text.StartsWith("slow "u8)) Into(kept, piece, when);
        }

        _texts = kept;
    }

    private long Ticks => (long)(Keeps.TotalSeconds * _frequency);

    private void CutNumbers()
    {
        _plain.Length = 0;
        long from = _cut;
        foreach (var (kind, rows) in _rows)
        {
            if (rows.Count == 0) continue;
            int size = rows.Count * rows.Row;
            var to = _plain.Add(NextRecording.HeadSize + 8 + size);
            to[0] = (byte)(kind | Columns);
            BinaryPrimitives.WriteInt32LittleEndian(to[1..], 8 + size);
            BinaryPrimitives.WriteInt64LittleEndian(to[5..], rows.From);
            BinaryPrimitives.WriteInt32LittleEndian(to[13..], rows.Count);
            BinaryPrimitives.WriteInt32LittleEndian(to[17..], rows.Body);
            rows.Lay(to[21..]);
            rows.Count = 0;
        }

        _others.Span.CopyTo(_plain.Add(_others.Length));
        _others.Length = 0;
        _cut = _now;
        if (_plain.Length > 0) Pack(_numbersKept, _plain.Span, from, _now, true);
    }

    private void CutMessages()
    {
        if (_messages.Length == 0) return;
        Pack(_messagesKept, _messages.Span, _messages.From, _now, _begins);
        _messages.Length = 0;
        _begins = false;
    }

    private void Pack(Store to, ReadOnlySpan<byte> plain, long from, long until, bool begins)
    {
        int most = BrotliEncoder.GetMaxCompressedLength(plain.Length);
        if (_packed.Length < most) _packed = new byte[most];
        if (!BrotliEncoder.TryCompress(plain, _packed, out int packed, quality: 1, window: 18)) return;
        to.Add(_packed.AsSpan(0, packed), plain.Length, from, until, begins);
    }

    private void LetGo()
    {
        long old = _now - Ticks;
        while (_numbersKept.Chunks.TryPeek(out var first) && first.To < old) _numbersKept.Drop();
        int before = 0, at = 0;
        foreach (var chunk in _messagesKept.Chunks)
        {
            if (chunk.From > old) break;
            if (chunk.Begins) before = at;
            at++;
        }

        for (; before > 0; before--) _messagesKept.Drop();
    }

    // ---- a file, on a thread of its own

    /// <summary>A file and what is in it.</summary>
    internal readonly record struct Saved(string Path, long Size, TimeSpan Length, bool CanBePlayed);

    /// <summary>A new file in this folder; not on the client's thread, which goes on meanwhile. Null: there is nothing yet. It has its name when it is whole.</summary>
    public Saved? Save(string folder)
    {
        Directory.CreateDirectory(folder);
        string name = System.IO.Path.Combine(folder, "blackbox-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture)), part = name + "." + Interlocked.Increment(ref _saves) + ".part";
        try
        {
            (TimeSpan Length, bool Plays, long Size)? made;
            using (var file = new FileStream(part, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None)) made = Write(file);
            if (made is not { } one)
            {
                File.Delete(part);
                return null;
            }

            for (int i = 1; ; i++)
            {
                string path = name + (i == 1 ? "" : "-" + i) + ".enbrec";
                if (File.Exists(path)) continue;
                File.Move(part, path);
                return new(path, one.Size, one.Length, one.Plays);
            }
        }
        catch
        {
            File.Delete(part);
            throw;
        }
    }

    // The numbers of players that were not known as such when their message came.
    private static void Players(Span<byte> pieces, EnbFrameTexts.Known? players)
    {
        while (pieces.Length >= NextRecording.HeadSize)
        {
            int length = BinaryPrimitives.ReadInt32LittleEndian(pieces[1..]), head = (NextRecording.Kind)pieces[0] == NextRecording.Kind.Out ? 12 : 4;
            if (length > head) EnbFrameTexts.Players(pieces.Slice(NextRecording.HeadSize + head, length - head), players);
            pieces = pieces[(NextRecording.HeadSize + length)..];
        }
    }

    /// <summary>All of it into a stream that can go back to its beginning. Each piece is taken out by itself, so the recorder waits for no more than one.</summary>
    internal (TimeSpan Length, bool Plays, long Size)? Write(Stream file)
    {
        Store numbers, messages;
        Chunk[] pictures, talk;
        byte[] texts;
        long from, until, utc;
        EnbFrameTexts.Known? players;
        lock (_gate)
        {
            if (_sink is null) return null;
            CutNumbers();
            CutMessages();
            LetGo();
            (numbers, messages, pictures, talk) = (_numbersKept, _messagesKept, [.. _numbersKept.Chunks], [.. _messagesKept.Chunks]);
            texts = _texts.Span.ToArray();
            players = EnbFrameTexts.Numbers;
            (from, until, utc) = (pictures.Length == 0 ? _now : pictures[0].From, _now, _utc);
        }

        bool plays = talk.Length > 0 && talk[0].Begins;
        long start = file.Position, plain = 0;
        file.Write(new byte[HeadSize]);
        using (var to = new GZipStream(file, CompressionLevel.Optimal, leaveOpen: true))
        {
            void Out(ReadOnlySpan<byte> bytes)
            {
                to.Write(bytes);
                plain += bytes.Length;
            }

            Span<byte> head = stackalloc byte[24];
            "ENBREC2\n"u8.CopyTo(head);
            BinaryPrimitives.WriteInt64LittleEndian(head[8..], _frequency);
            BinaryPrimitives.WriteInt64LittleEndian(head[16..], utc);
            Out(head);
            Out(texts);
            byte[] packed = [], whole = [];
            foreach (var (store, chunks) in new[] { (messages, talk), (numbers, pictures) })
                foreach (var chunk in chunks)
                {
                    if (packed.Length < chunk.Packed) packed = new byte[chunk.Packed];
                    if (whole.Length < chunk.Plain) whole = new byte[chunk.Plain];
                    bool there;
                    lock (_gate) there = store.Read(chunk, packed);
                    if (!there)
                    {
                        if (store == messages) plays = false; // it has gone meanwhile
                        continue;
                    }

                    if (!BrotliDecoder.TryDecompress(packed.AsSpan(0, chunk.Packed), whole, out int length) || length != chunk.Plain) throw new InvalidDataException("a piece of the black box");
                    if (store == messages) Players(whole.AsSpan(0, length), players);
                    Out(whole.AsSpan(0, length));
                }
        }

        long end = file.Position;
        var lasts = TimeSpan.FromSeconds((until - from) / (double)_frequency);
        Span<byte> first = stackalloc byte[HeadSize];
        first.Clear();
        Magic.CopyTo(first);
        BinaryPrimitives.WriteInt32LittleEndian(first[8..], Version);
        BinaryPrimitives.WriteInt32LittleEndian(first[12..], HeadSize);
        BinaryPrimitives.WriteInt32LittleEndian(first[16..], plays ? CanBePlayed : 0);
        BinaryPrimitives.WriteInt32LittleEndian(first[20..], (int)lasts.TotalMilliseconds);
        BinaryPrimitives.WriteInt64LittleEndian(first[24..], utc + (long)((from - _clock) / (double)_frequency * TimeSpan.TicksPerSecond));
        BinaryPrimitives.WriteInt64LittleEndian(first[32..], plain);
        file.Position = start;
        file.Write(first);
        file.Position = end;
        return (lasts, plays, end - start);
    }
}
