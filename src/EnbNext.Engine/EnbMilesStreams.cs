using System.Runtime.InteropServices;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>What a stream or a sample reads: a file through the client's four callbacks (009F40B0 open, 009F4100 close, 009F4130 seek, 009F4190 read), or the client's
/// own bytes. A part of its stream, without an object of its own.</summary>
internal unsafe struct EnbMilesFile
{
    private byte* _bytes;
    private nint _handle;
    private delegate*<nint, void> _close;
    private delegate*<nint, int, uint, int> _seek;
    private delegate*<nint, void*, uint, uint> _read;
    public long Length;
    public long Position;

    public static EnbMilesFile Of(byte* bytes, int length) => new() { _bytes = bytes, Length = bytes == null ? 0 : Math.Max(length, 0) };

    public static EnbMilesFile Of(nint handle, delegate*<nint, void> close, delegate*<nint, int, uint, int> seek, delegate*<nint, void*, uint, uint> read) =>
        new() { _handle = handle, _close = close, _seek = seek, _read = read };

    /// <summary>Asks the callbacks for the length, and goes to the start.</summary>
    public void Measure()
    {
        if (_seek == null) return;
        Length = Math.Max(_seek(_handle, 0, 2), 0);
        Position = _seek(_handle, 0, 0);
    }

    public int Read(Span<byte> to)
    {
        if (to.IsEmpty) return 0;
        int got;
        if (_read == null)
        {
            got = (int)Math.Clamp(Length - Position, 0, to.Length);
            new ReadOnlySpan<byte>(_bytes + Position, got).CopyTo(to);
        }
        else
        {
            fixed (byte* p = to) got = (int)Math.Min(_read(_handle, p, (uint)to.Length), (uint)to.Length);
        }
        Position += got;
        return got;
    }

    /// <summary>Reads until the room is full or the file gives nothing more.</summary>
    public int ReadAt(long offset, Span<byte> to)
    {
        if (offset < 0 || offset >= Length) return 0;
        if (Position != offset) Seek(offset);
        int got = 0;
        for (int n; got < to.Length && (n = Read(to[got..])) > 0;) got += n;
        return got;
    }

    public long Seek(long offset) => Position = _seek == null ? offset : _seek(_handle, (int)offset, 0);

    public void Close()
    {
        delegate*<nint, void> close = _close;
        _close = null;
        if (close != null) close(_handle);
    }
}

/// <summary>One open stream: a file, its decoder and a ring of decoded 16-bit frames. Everything here is changed under
/// the device's lock, except the file and the decoder: those are the mixing thread's once the stream is open. A call only
/// writes down what it wants (another place, the end), so no caller ever waits for the decoder.</summary>
/// <remarks>One block on the retail heap, with the ring, the block of a WAVE and the MP3 decoder beside it: all are taken in <see cref="Open"/> and freed together.</remarks>
internal unsafe struct EnbMilesStream
{
    private const int Capacity = 32768, Ahead = 16384, Chunk = 1152;

    public EnbMilesSample* Sample;
    public int Status;
    /// <summary>Started 1, paused 8, and 16 when the pause stopped a sound that played.</summary>
    private int _flags;
    private bool _loaded;              // something was decoded since the last place that was set
    /// <summary>A file so short that Miles reads it whole and plays it as a sample: a place that is set does not end its pause.</summary>
    private bool _whole;

    private EnbMilesFile _file;
    private EnbMp3Layer3* _mpeg;
    private short* _ring;
    private EnbMilesSample* _wave;     // the WAVE decoder: one block at a time, read into _block
    private byte* _block;
    private long _dataStart, _dataAt;
    private uint _blockFrames, _blockAt;

    private long _written, _taken;     // frames put into the ring, frames mixed out of it
    private long _first;               // the frame of the file that _taken counts from
    private int _passes;               // left, 0 for ever
    private bool _passEnded;
    private bool _passGave;            // whether this pass can be followed by another: it gave a frame, or did not start at 0
    private long _seekTo;              // the frame the file has to go to before the next piece
    private int _turn;                 // one more with each seek: a piece decoded before it is dropped
    private int _decoder;              // the thread that uses the file and the decoder just now, 0 for none
    private bool _closed;

    public int Rate, Channels;
    public long Frames;
    /// <summary>Bytes of the sound in the file, and its bytes a second: the length in milliseconds comes from these two.</summary>
    private uint _bytes, _bytesPerSecond;

    /// <summary>The sound of a 2D sample, an MP3 in the caller's memory, and no stream of the client's: it has no handle.</summary>
    public bool IsSamples;

    /// <summary>Reads the head. Null when this is no sound the mixer plays, or when the file throws, which is reported: then the file is closed and nothing is left.</summary>
    public static EnbMilesStream* Open(EnbMilesFile file, int streamMemory, bool isSamples = false)
    {
        var self = (EnbMilesStream*)EnbRetailHeap.AllocateMemory((uint)sizeof(EnbMilesStream));
        *self = default;
        self->_file = file;
        self->IsSamples = isSamples;
        self->Status = EnbMilesSample.Done;
        self->_passes = 1;
        self->_passGave = true;
        self->_seekTo = -1;
        bool isSound = false;
        try
        {
            self->_file.Measure();
            isSound = self->ReadHead(streamMemory);
        }
        catch (Exception e) { EnbProblemReports.Report("Sound file", e.ToString()); }
        if (isSound) return self;
        Free(self);
        return null;
    }

    private bool ReadHead(int streamMemory)
    {
        if (_file.Length == 0) return false;
        _wave = (EnbMilesSample*)EnbRetailHeap.AllocateMemory((uint)sizeof(EnbMilesSample));
        *_wave = default;
        if (!IsSamples && ReadWaveHead())
        {
            Rate = _wave->Rate;
            Channels = _wave->Channels;
            Frames = _wave->Frames;
            _block = (byte*)EnbRetailHeap.AllocateMemory(_wave->BlockSize);
            NativeMemory.Clear(_block, _wave->BlockSize);
            _wave->Data = _block;
            if (_wave->Format == EnbMilesMixer.ImaAdpcm)
                _wave->Decoded = (short*)EnbRetailHeap.AllocateMemory(_wave->FramesPerBlock * (uint)Channels * sizeof(short));
            _dataAt = _dataStart;
            _bytes = _wave->DataLength;
            if (_wave->Format == EnbMilesMixer.ImaAdpcm) _bytesPerSecond = (uint)Rate * _wave->BlockSize / _wave->FramesPerBlock;
            else _bytesPerSecond = (uint)(Rate * Channels * _wave->Bits / 8);
            _whole = ReadWhole(streamMemory);
        }
        else
        {
            uint bitRate = Mp3BitRate();
            _mpeg = EnbMp3Layer3.Open((EnbMilesFile*)System.Runtime.CompilerServices.Unsafe.AsPointer(ref _file));   // this stream is a block of the heap and stays where it is
            if (_mpeg == null) return false;
            Rate = _mpeg->SampleRate;
            Channels = _mpeg->Channels;
            Frames = _mpeg->Length;
            _bytes = (uint)Math.Min(_file.Length, int.MaxValue);
            _bytesPerSecond = bitRate / 8;
            _whole = IsSamples || ReadWhole(streamMemory);
        }
        _ring = (short*)EnbRetailHeap.AllocateMemory(Capacity * 2 * sizeof(short));
        return Frames > 0;
    }

    // The three buffers of a stream are streamMemory / 3 each, or a third of a second, in steps of 4096 bytes; a file that is no more than
    // 0x3000 bytes longer than the three is read whole. (The least buffer of the driver, which can make them larger, is left out.)
    private bool ReadWhole(int streamMemory)
    {
        long buffer = (streamMemory != 0 ? streamMemory / 3 : _bytesPerSecond / 3) + 0xFFF & ~0xFFF;
        return _bytes - Math.Max(buffer, 0x1000) * 3 < 0x3000;
    }

    private static ReadOnlySpan<short> KiloBits => [32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160];

    /// <summary>The bits a second the first layer III frame of the file names, behind an ID3v2 tag; 0 when there is none near the start.</summary>
    private uint Mp3BitRate()
    {
        const int Room = 4096;
        byte* data = stackalloc byte[Room];
        _file.Seek(0);
        int got = ReadUpTo(data, Room);
        if (got > 10 && data[0] == 'I' && data[1] == 'D' && data[2] == '3')
        {
            long behind = 10 + ((data[6] & 127) << 21 | (data[7] & 127) << 14 | (data[8] & 127) << 7 | data[9] & 127);
            if (behind >= _file.Length) return 0;
            _file.Seek(behind);
            got = ReadUpTo(data, Room);
        }
        for (int i = 0; i + 4 <= got; i++)
        {
            int version = data[i + 1] >> 3 & 3, rate = data[i + 2] >> 4;
            if (data[i] != 0xFF || (data[i + 1] & 0xE6) != 0xE2 || version == 1 || rate is 0 or 15 || (data[i + 2] & 12) == 12) continue;
            return (uint)KiloBits[(version == 3 ? 0 : 14) + rate - 1] * 1000;
        }
        return 0;
    }

    private bool ReadWaveHead()
    {
        byte* head = stackalloc byte[16];
        if (!ReadAll(head, 12) || *(uint*)head != 0x46464952 || *(uint*)(head + 8) != 0x45564157) return false;
        bool format = false;
        while (ReadAll(head, 8))
        {
            uint name = *(uint*)head, size = *(uint*)(head + 4);
            long body = _file.Position;
            if (name == 0x20746D66 && size >= 16)
            {
                if (!ReadAll(head, 16)) return false;
                _wave->Format = *(ushort*)head;
                _wave->Channels = *(ushort*)(head + 2);
                _wave->Rate = *(int*)(head + 4);
                _wave->BlockSize = *(ushort*)(head + 12);
                _wave->Bits = *(ushort*)(head + 14);
                format = true;
            }
            else if (name == 0x61746164)
            {
                if (!format) return false;
                _dataStart = body;
                _wave->DataLength = (uint)Math.Clamp(_file.Length - body, 0, size);
                _wave->Frames = EnbMilesMixer.FrameCount(_wave->Format, _wave->Channels, _wave->Bits, _wave->BlockSize, _wave->DataLength);
                if (_wave->Frames == 0 || !EnbMilesMixer.IsSound(_wave->Format, _wave->Channels, _wave->Bits, (uint)_wave->Rate)) return false;
                if (_wave->Format == EnbMilesMixer.ImaAdpcm) _wave->FramesPerBlock = EnbMilesMixer.AdpcmFrames(_wave->BlockSize, _wave->Channels);
                else
                {
                    _wave->FramesPerBlock = Chunk;
                    _wave->BlockSize = (uint)(Chunk * _wave->Channels * _wave->Bits / 8);
                }
                return true;
            }
            // The callback takes 31 bits; each step goes forward and stays inside the file.
            long next = body + size + (size & 1);
            if (next < body || next > _file.Length || _file.Seek(next) != next) return false;
        }
        return false;
    }

    private bool ReadAll(byte* to, int bytes) => ReadUpTo(to, bytes) == bytes;

    private int ReadUpTo(byte* to, int bytes)
    {
        int got = 0;
        for (int n; got < bytes && (n = _file.Read(new Span<byte>(to + got, bytes - got))) > 0;) got += n;
        return got;
    }

    // ---- Decoding ahead, on the mixing thread. ----

    /// <summary>Decodes until the ring is far enough ahead. The device's lock is only held between two pieces. A thread whose
    /// output was stopped touches nothing more: 009EF140 closes the driver, opens it and starts the sounds again under one
    /// AIL_lock, and then two mixing threads are there for a moment.</summary>
    public static void Fill(EnbMilesStream*[] streams, int index, object deviceLock, EnbOpenAlMilesDevice? owner)
    {
        while (true)
        {
            EnbMilesStream* self;
            long seek;
            int turn, at, room;
            lock (deviceLock)
            {
                self = streams[index];
                if (owner is { Stopped: true } || self == null || self->_closed || self->_decoder != 0 || self->Status != EnbMilesSample.Playing) return;
                if (self->_seekTo < 0)
                {
                    if (self->_written - self->_taken >= Ahead) return;
                    if (self->_passEnded)
                    {
                        if (self->_passes == 1) return;
                        // A whole pass without a frame: the next would give none either, so the sound ends here (assumed).
                        if (!self->_passGave) { self->_passes = 1; return; }
                        if (self->_passes > 1) self->_passes--;
                        self->_passEnded = false;
                        self->_passGave = false;
                        self->_seekTo = 0;
                    }
                }
                seek = self->_seekTo;
                self->_seekTo = -1;
                turn = self->_turn;
                at = (int)(self->_written % Capacity);
                room = Math.Min(Chunk, Capacity - at);
                self->_decoder = Environment.CurrentManagedThreadId;
            }
            int frames = 0;
            bool failed = false;
            try
            {
                if (seek >= 0) self->SeekFile(seek);
                frames = self->Decode(self->_ring + at * 2, room);
            }
            catch (Exception e)
            {
                EnbProblemReports.Report("Sound file", e.ToString());
                failed = true;
            }
            lock (deviceLock)
            {
                self->_decoder = 0;
                if (self->_closed) { Free(self); return; }   // closed while this thread decoded: it frees the stream
                if (failed) self->_passes = 1;               // a broken file: its sound ends with what it gave
                if (turn == self->_turn)
                {
                    if (frames == 0) self->_passEnded = true;
                    else self->_passGave = self->_loaded = true;
                    self->_written += frames;
                }
            }
        }
    }

    private int Decode(short* to, int frames)
    {
        if (_mpeg != null)
        {
            Span<float> floats = _mpeg->Output;
            int samples = _mpeg->ReadSamples(floats[..(frames * Channels)]);
            for (int i = 0; i < samples / Channels; i++)
            {
                to[i * 2] = Pcm(floats[i * Channels]);
                to[i * 2 + 1] = Pcm(floats[i * Channels + Channels - 1]);
            }
            return samples / Channels;
        }
        if (_blockAt == _blockFrames && !NextBlock()) return 0;
        int n = (int)Math.Min((uint)frames, _blockFrames - _blockAt);
        for (int i = 0; i < n; i++)
        {
            EnbMilesMixer.Read(_wave, _blockAt++, out int left, out int right);
            to[i * 2] = (short)left;
            to[i * 2 + 1] = (short)right;
        }
        return n;
    }

    private static short Pcm(float value) => (short)Math.Clamp(MathF.Round(value * 32768f), short.MinValue, short.MaxValue);

    private bool NextBlock()
    {
        long left = _dataStart + _wave->DataLength - _dataAt;
        int want = (int)Math.Min(left, _wave->BlockSize);
        if (want <= 0) return false;
        _file.Seek(_dataAt);
        int got = ReadUpTo(_block, want);
        _dataAt += want;
        _wave->DecodedBlock = uint.MaxValue;
        _blockAt = 0;
        _blockFrames = _wave->Format == EnbMilesMixer.ImaAdpcm
            ? EnbMilesMixer.AdpcmFrames((uint)got, Channels) : (uint)(got / (Channels * _wave->Bits / 8));
        return _blockFrames != 0;
    }

    private void SeekFile(long frame)
    {
        if (_mpeg != null)
        {
            _mpeg->Seek(frame);
            return;
        }
        _dataAt = _dataStart + frame / _wave->FramesPerBlock * _wave->BlockSize;
        _blockAt = _blockFrames = 0;
        uint inside = (uint)(frame % _wave->FramesPerBlock);
        if (inside != 0 && NextBlock()) _blockAt = Math.Min(inside, _blockFrames);
    }

    // ---- Under the device's lock. ----

    /// <summary>What is decoded is dropped; the mixing thread goes to this frame before it decodes on.</summary>
    public void Seek(long frame)
    {
        frame = Math.Clamp(frame, 0, Frames);
        _turn++;
        _seekTo = frame;
        _written = _taken = 0;
        _loaded = false;
        if (Sample != null) Sample->Resampler.Fetched = 0;
        _first = frame;
        _passEnded = false;
        _passGave = frame > 0;
    }

    /// <summary>Freed at once, or by the mixing thread when it is decoding just now. The caller has taken it off the list.</summary>
    public static void Close(EnbMilesStream* self)
    {
        self->_closed = true;
        self->Status = EnbMilesSample.Done;
        self->Sample = null;
        if (self->_decoder == 0) Free(self);
    }

    /// <summary>The passes the file is still read for, 0 for ever; it is counted down where the reading comes to the end.</summary>
    public int Passes { readonly get => _passes; set => _passes = value; }

    /// <summary>From the beginning, but only when something was decoded since the last place that was set: a place set before the start counts.</summary>
    public void Start()
    {
        if (_loaded) Seek(0);
        _flags = 1;
        if (Sample != null) Status = EnbMilesSample.Playing;
    }

    /// <summary>Going on starts a stream that was not started yet.</summary>
    public void Pause(bool on)
    {
        if (on)
        {
            if (Status != EnbMilesSample.Playing) { _flags |= 8; return; }
            Status = EnbMilesSample.Stopped;
            _flags |= 0x18;
        }
        else if ((_flags & 1) == 0) Start();
        else
        {
            if ((_flags & 0x10) != 0 && Status == EnbMilesSample.Stopped) Status = EnbMilesSample.Playing;
            _flags &= ~0x18;
        }
    }

    /// <summary>A stream that was started, has ended and gets another place plays on from there; one that is paused is no longer started.</summary>
    public void SetMilliseconds(int milliseconds)
    {
        double bytes = Math.Max(Math.Round(_bytesPerSecond * (double)milliseconds * 0.001), 0);
        long frame;
        if (_mpeg != null) frame = Math.Max(milliseconds, 0L) * Rate / 1000;
        else if (_wave->Format == EnbMilesMixer.ImaAdpcm)
        {
            long block = (long)bytes / _wave->BlockSize;   // the nearest one, the lower of two that are as near
            if ((long)bytes - block * _wave->BlockSize > _wave->BlockSize / 2) block++;
            frame = block * _wave->FramesPerBlock;
        }
        else frame = (long)bytes / (Channels * _wave->Bits / 8);
        Seek(frame);
        if (_whole) return;
        if (_flags != 1) { _flags = 0; Status = EnbMilesSample.Done; }
        else if (Sample != null) Status = EnbMilesSample.Playing;
    }

    /// <summary>The length by the file's own bytes a second (for an MP3 what its first frame names, tags and all), and the place in what is mixed.</summary>
    public void Milliseconds(int* total, int* current)
    {
        int length = _bytesPerSecond == 0 ? 1 : (int)Math.Round(_bytes * 1000.0 / _bytesPerSecond);
        if (total != null) *total = length;
        if (current == null) return;
        long frame = _first + _taken - (Sample != null && Sample->Resampler.Fetched != 0 && _taken > 0 ? 1 : 0);
        if (Status == EnbMilesSample.Done && _taken > 0) *current = length;
        else if (_mpeg != null) *current = (int)Math.Round(frame % Math.Max(Frames, 1) * 1000.0 / Rate);
        else
        {
            uint inside = (uint)(frame % Math.Max(Frames, 1));
            uint bytes = _wave->Format == EnbMilesMixer.ImaAdpcm ? EnbMilesMixer.AdpcmBytes(inside, _wave->FramesPerBlock, _wave->BlockSize, Channels)
                : inside * (uint)(Channels * _wave->Bits / 8);
            *current = EnbMilesMixer.Milliseconds(bytes, _bytesPerSecond);
        }
    }

    /// <summary>The frames of the ring. One that runs dry before the end is silence, not the end.</summary>
    private readonly struct RingSource(EnbMilesStream* stream) : IEnbMilesSource
    {
        public bool Next(out int left, out int right)
        {
            if (stream->_taken >= stream->_written)
            {
                if (stream->_passEnded && stream->_passes == 1) stream->Status = EnbMilesSample.Done;
                left = right = 0;
                return false;
            }
            short* at = stream->_ring + stream->_taken++ % Capacity * 2;
            left = at[0];
            right = at[1];
            return true;
        }
    }

    /// <summary>Adds up to <paramref name="frames"/> frames.</summary>
    public static void Add(EnbMilesStream* self, int* sums, int frames, int outputRate)
    {
        EnbMilesSample* sample = self->Sample;
        if (self->Status != EnbMilesSample.Playing || sample == null) return;
        var source = new RingSource(self);
        EnbMilesMixer.Resample(ref source, ref sample->Resampler, sums, frames, sample->Rate, outputRate, sample->LeftGain, sample->RightGain);
    }

    // Nobody reads it any more. A file that does not close is reported, and all else goes.
    private static void Free(EnbMilesStream* self)
    {
        try { self->_file.Close(); }
        finally
        {
            if (self->_mpeg != null) EnbMp3Layer3.Close(self->_mpeg);
            EnbRetailHeap.FreeMemory(self->_ring);
            EnbRetailHeap.FreeMemory(self->_block);
            if (self->_wave != null) EnbRetailHeap.FreeMemory(self->_wave->Decoded);
            EnbRetailHeap.FreeMemory(self->_wave);
            EnbRetailHeap.FreeMemory(self);
        }
    }
}

/// <summary>The stream calls. The client passes the handle 0 to all of them when a file did not open (00A03290 keeps what the open
/// answered): they do nothing then, and the ones that answer a number answer -1.</summary>
public sealed unsafe partial class EnbMilesSoftwareDevice
{
    private readonly EnbMilesStream*[] _streams = new EnbMilesStream*[MostSamples];
    private delegate*<byte*, nint*, uint> _openFile;
    private delegate*<nint, void> _closeFile;
    private delegate*<nint, int, uint, int> _seekFile;
    private delegate*<nint, void*, uint, uint> _readFile;

    public void AIL_set_file_callbacks(delegate*<byte*, nint*, uint> open, delegate*<nint, void> close,
        delegate*<nint, int, uint, int> seek, delegate*<nint, void*, uint, uint> read)
    {
        _openFile = open;
        _closeFile = close;
        _seekFile = seek;
        _readFile = read;
    }

    /// <summary>Opens the file and reads its head; the first frames are decoded with the first piece that is mixed.</summary>
    public nint AIL_open_stream_by_sample(nint driver, nint sample, byte* fileName, int streamMemory)
    {
        if (driver == 0 || driver != (nint)_driver || _openFile == null) return 0;
        lock (_lock) if (Find(sample) == null) return 0;
        nint handle = 0;
        if (_openFile(fileName, &handle) == 0) { SetError("The file could not be opened"); return 0; }
        EnbMilesStream* stream = EnbMilesStream.Open(EnbMilesFile.Of(handle, _closeFile, _seekFile, _readFile), streamMemory);
        lock (_lock)
        {
            EnbMilesSample* s = Find(sample);
            int free = SlotOf(null);
            if (stream == null || s == null || free < 0)
            {
                if (stream != null) EnbMilesStream.Close(stream);
                else ReportRefused(fileName);
                SetError("Not a sound this mixer plays");
                return 0;
            }
            LetMp3Go(s);
            Reset(s);
            s->Rate = stream->Rate;
            stream->Sample = s;
            _streams[free] = stream;
            return (nint)stream;
        }
    }

    private static void ReportRefused(byte* name) =>
        EnbProblemReports.Report("Sound file", (Marshal.PtrToStringAnsi((nint)name) ?? "A file") + " is not a sound this mixer plays; it stays silent.");

    private int SlotOf(EnbMilesStream* stream)
    {
        for (int i = 0; i < _streams.Length; i++) if (_streams[i] == stream) return i;
        return -1;
    }

    private EnbMilesStream* FindStream(nint stream) =>
        stream is 0 or -1 || SlotOf((EnbMilesStream*)stream) < 0 || ((EnbMilesStream*)stream)->IsSamples ? null : (EnbMilesStream*)stream;

    /// <summary>The decoding of all that plays, outside the lock the frame uses.</summary>
    private void FillStreams(EnbOpenAlMilesDevice? owner)
    {
        for (int i = 0; i < _streams.Length; i++)
        {
            if (owner is { Stopped: true }) return;
            EnbMilesStream.Fill(_streams, i, _lock, owner);
        }
    }

    private void AddStreams(int frames)
    {
        foreach (EnbMilesStream* s in _streams) if (s != null) EnbMilesStream.Add(s, _sums, frames, _rate);
    }

    private void DetachStreams(EnbMilesSample* sample)
    {
        LetMp3Go(sample);
        foreach (EnbMilesStream* s in _streams)
            if (s != null && s->Sample == sample) { s->Sample = null; s->Status = EnbMilesSample.Done; }
    }

    /// <summary>Tests only: the streams and the MP3s of samples there are.</summary>
    internal int Decoders
    {
        get
        {
            int count = 0;
            foreach (EnbMilesStream* s in _streams) if (s != null) count++;
            return count;
        }
    }

    // ---- An MP3 in memory as the sound of a 2D sample. ----

    // 211155A0: by the type name alone, which is the client's file name; the decoder (mp3dec.asi takes "*.mp3") finds the frames.
    private static bool IsMp3Name(byte* name)
    {
        if (name == null) return false;
        ReadOnlySpan<byte> text = MemoryMarshal.CreateReadOnlySpanFromNullTerminated(name);
        return text.Length >= 4 && System.Text.Ascii.EqualsIgnoreCase(text[^4..], ".mp3"u8);
    }

    /// <summary>The decoder of the sample's MP3, null when its sound is none.</summary>
    private EnbMilesStream* Mp3Of(EnbMilesSample* sample)
    {
        if (sample != null)
            foreach (EnbMilesStream* s in _streams) if (s != null && s->IsSamples && s->Sample == sample) return s;
        return null;
    }

    private void LetMp3Go(EnbMilesSample* sample)
    {
        EnbMilesStream* mp3 = Mp3Of(sample);
        if (mp3 == null) return;
        _streams[SlotOf(mp3)] = null;
        EnbMilesStream.Close(mp3);
    }

    // The bytes stay the caller's, and are read by the mixing thread while it decodes: the client lets them go 2000 ms after the sample (009FB8D0), a round of the
    // decoder takes a few.
    private int SetMp3(EnbMilesSample* s, byte* name, byte* file, int fileSize)
    {
        EnbMilesStream* mp3 = EnbMilesStream.Open(EnbMilesFile.Of(file, fileSize), 0, isSamples: true), old = Mp3Of(s);
        int status = old != null ? old->Status : s->Status, passes = LoopsOf(s);
        LetMp3Go(s);
        int free = SlotOf(null);
        if (mp3 == null || free < 0)
        {
            if (mp3 != null) EnbMilesStream.Close(mp3);
            else ReportRefused(name);
            SetError("Not a sound this mixer plays");
            return 0;
        }
        s->Status = EnbMilesSample.Done;
        s->Data = null;
        s->DataLength = s->Frames = s->Frame = 0;
        s->Resampler = default;
        s->Rate = mp3->Rate;
        mp3->Sample = s;
        mp3->Status = status;
        mp3->Passes = passes;
        _streams[free] = mp3;
        return 1;
    }

    // Counted down where the reading comes to the end, up to 16384 frames before that is heard; Miles counts it where the sound is mixed. The client never asks.
    private int LoopsOf(EnbMilesSample* s)
    {
        EnbMilesStream* mp3 = Mp3Of(s);
        return mp3 != null ? mp3->Passes : s->Loops;
    }

    private void CloseStreams()
    {
        for (int i = 0; i < _streams.Length; i++)
        {
            EnbMilesStream* stream = _streams[i];
            _streams[i] = null;
            if (stream != null) EnbMilesStream.Close(stream);
        }
    }

    public void AIL_close_stream(nint stream)
    {
        lock (_lock)
        {
            EnbMilesStream* s = FindStream(stream);
            if (s == null) return;
            _streams[SlotOf(s)] = null;
            EnbMilesStream.Close(s);
        }
    }

    public void AIL_start_stream(nint stream) { lock (_lock) { EnbMilesStream* s = FindStream(stream); if (s != null) s->Start(); } }
    public void AIL_pause_stream(nint stream, int onOff) { lock (_lock) { EnbMilesStream* s = FindStream(stream); if (s != null) s->Pause(onOff != 0); } }

    private nint SampleOf(nint stream)
    {
        EnbMilesStream* s = FindStream(stream);
        return s != null ? (nint)s->Sample : 0;
    }

    public void AIL_set_stream_pan(nint stream, int pan) { lock (_lock) AIL_set_sample_pan(SampleOf(stream), pan); }
    public int AIL_stream_pan(nint stream) { lock (_lock) return FindStream(stream) != null ? AIL_sample_pan(SampleOf(stream)) : -1; }
    public void AIL_set_stream_volume(nint stream, int volume) { lock (_lock) AIL_set_sample_volume(SampleOf(stream), volume); }
    public int AIL_stream_volume(nint stream) { lock (_lock) return FindStream(stream) != null ? AIL_sample_volume(SampleOf(stream)) : -1; }
    public void AIL_set_stream_playback_rate(nint stream, int rate) { lock (_lock) AIL_set_sample_playback_rate(SampleOf(stream), rate); }
    public int AIL_stream_playback_rate(nint stream) { lock (_lock) return FindStream(stream) != null ? AIL_sample_playback_rate(SampleOf(stream)) : -1; }

    /// <summary>The loop is always the whole file: the client only ever asks for 0 .. -1 (use: 00A033C0). Any other block is not made.</summary>
    public void AIL_set_stream_loop_block(nint stream, int start, int end) { }

    public void AIL_set_stream_loop_count(nint stream, int count) { lock (_lock) { EnbMilesStream* s = FindStream(stream); if (s != null) s->Passes = count; } }
    public int AIL_stream_loop_count(nint stream) { lock (_lock) { EnbMilesStream* s = FindStream(stream); return s != null ? s->Passes : -1; } }

    public void AIL_set_stream_ms_position(nint stream, int milliseconds) { lock (_lock) { EnbMilesStream* s = FindStream(stream); if (s != null) s->SetMilliseconds(milliseconds); } }

    /// <summary>At the file's own rate, so a pitch does not change the length. Nothing is written without a stream.</summary>
    public void AIL_stream_ms_position(nint stream, int* total, int* current) { lock (_lock) { EnbMilesStream* s = FindStream(stream); if (s != null) s->Milliseconds(total, current); } }
}
