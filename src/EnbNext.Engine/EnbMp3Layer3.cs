using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

// The MP3 decoder of the mixer: the layer III code of NLayer 3.0.1 with EnbNext's changes, moved into one block of memory. The licence of
// that code is at the head of EnbMp3Layer3.Decode.cs.

/// <summary>An array of a fixed length inside the block. Its index is checked by the compiler's own code, as that of a Span is.</summary>
[InlineArray(2)] internal struct EnbTwo<T> { private T _element; }
/// <inheritdoc cref="EnbTwo{T}"/>
[InlineArray(3)] internal struct EnbThree<T> { private T _element; }
/// <inheritdoc cref="EnbTwo{T}"/>
[InlineArray(4)] internal struct EnbFour<T> { private T _element; }
/// <inheritdoc cref="EnbTwo{T}"/>
[InlineArray(6)] internal struct EnbSix<T> { private T _element; }
/// <inheritdoc cref="EnbTwo{T}"/>
[InlineArray(8)] internal struct EnbEight<T> { private T _element; }
/// <inheritdoc cref="EnbTwo{T}"/>
[InlineArray(9)] internal struct EnbNine<T> { private T _element; }
/// <inheritdoc cref="EnbTwo{T}"/>
[InlineArray(16)] internal struct EnbSixteen<T> { private T _element; }
/// <inheritdoc cref="EnbTwo{T}"/>
[InlineArray(18)] internal struct EnbEighteen<T> { private T _element; }
/// <inheritdoc cref="EnbTwo{T}"/>
[InlineArray(23)] internal struct EnbBands<T> { private T _element; }
/// <inheritdoc cref="EnbTwo{T}"/>
[InlineArray(32)] internal struct EnbSubbands<T> { private T _element; }
/// <inheritdoc cref="EnbTwo{T}"/>
[InlineArray(36)] internal struct EnbWindow<T> { private T _element; }
/// <inheritdoc cref="EnbTwo{T}"/>
[InlineArray(54)] internal struct EnbScaleFactors<T> { private T _element; }
/// <inheritdoc cref="EnbTwo{T}"/>
[InlineArray(512)] internal struct EnbHalfK<T> { private T _element; }
/// <inheritdoc cref="EnbTwo{T}"/>
[InlineArray(579)] internal struct EnbGranule<T> { private T _element; }
/// <inheritdoc cref="EnbTwo{T}"/>
[InlineArray(1024)] internal struct EnbOneK<T> { private T _element; }
/// <inheritdoc cref="EnbTwo{T}"/>
[InlineArray(1152)] internal struct EnbFrameHalf<T> { private T _element; }
/// <inheritdoc cref="EnbTwo{T}"/>
[InlineArray(1441)] internal struct EnbFrameBytes<T> { private T _element; }
/// <inheritdoc cref="EnbTwo{T}"/>
[InlineArray(2304)] internal struct EnbFrameFloats<T> { private T _element; }
/// <inheritdoc cref="EnbTwo{T}"/>
[InlineArray(4096)] internal struct EnbFourK<T> { private T _element; }
/// <inheritdoc cref="EnbTwo{T}"/>
[InlineArray(8192)] internal struct EnbEightK<T> { private T _element; }

/// <summary>A decoder of layer III with all it holds, one block on the retail heap: taken when a sample or a stream gets its sound, freed with it. It reads the file through
/// a window of 4096 bytes, takes nothing from the GC heap and throws nothing: a frame that makes no sense is left out, and the sound goes on with the next one.
/// <para>Not moved from NLayer: layers I and II, frames of free format (bit rate 0) and a RIFF around the frames, which no MP3 of the installation nor of Next has; the
/// equalizer and the down mix, which the mixer does not use. A file that begins with one of those is refused, so nothing in it is taken for sound. Without free format a
/// frame has at most 1441 bytes.</para></summary>
internal unsafe partial struct EnbMp3Layer3
{

    private struct Frame
    {
        public int SyncBits, Length, Number;
        public long Offset, SampleOffset;
        /// <summary>Its checksum is wrong: it counts as a frame of zeros.</summary>
        public bool IsMuted;

        public readonly bool IsVersion1 => (SyncBits >> 19 & 3) == 3;
        public readonly bool IsVersion25 => (SyncBits >> 19 & 3) == 0;
        public readonly bool HasCrc => (SyncBits & 0x10000) == 0;
        public readonly int ChannelMode => SyncBits >> 6 & 3;
        public readonly int ModeExtension => SyncBits >> 4 & 3;
        public readonly bool IsMono => ChannelMode == 3;
        public readonly int Channels => IsMono ? 1 : 2;
        public readonly int SampleCount => IsVersion1 ? 1152 : 576;
        public readonly int BitRate => EnbMp3Layer3Tables.KiloBits[(IsVersion1 ? 0 : 15) + (SyncBits >> 12 & 15)] * 1000;
        public readonly int SideBytes => IsVersion1 ? IsMono ? 17 : 32 : IsMono ? 9 : 17;

        public readonly int SampleRate
        {
            get
            {
                int rate = (SyncBits >> 10 & 3) switch { 0 => 44100, 1 => 48000, _ => 32000 };
                return IsVersion1 ? rate : IsVersion25 ? rate / 4 : rate / 2;
            }
        }
    }

    // How far the frames of the file are found. The last one is the current one or the one after it.
    private struct Place
    {
        public Frame First, Current, Last;
        public long ReadOffset, TagOffset;
        public bool HasFirst, HasCurrent, HasNext, EndFound, IsMixed, HasTag, IsTagVersion2, HasHead;
        // The Xing, Info or VBRI head.
        public int HeadFrames, HeadSampleCount, HeadRate, HeadChannels, HeadDelay, HeadPadding;
    }

    private enum Found { Nothing, Frame, Tag }

    private EnbMilesFile* _file;
    private EnbFourK<byte> _window;
    private long _windowAt;
    private int _windowLength;

    private Place _at;
    private long _sampleCount;
    private int _encoderDelay, _encoderPadding;
    private bool _eofFound, _delaySkipped, _live;
    private long _position;            // values given, all channels together
    private EnbFrameFloats<float> _readBuf;
    private int _readBufLength, _readBufOffset;

    // The frame that is decoded.
    private Frame _frame;
    private EnbFrameBytes<byte> _saved;
    private int _frameOffset, _frameBits;
    private ulong _bitBucket;

    /// <summary>Room for what the caller reads.</summary>
    public EnbFrameFloats<float> Output;

    // The state of EnbMp3Layer3.Decode.cs, here because the fields of a struct stand in one declaration.
    private Fault _fault;
    private EnbFrameHalf<float> _channel0, _channel1;

    // What the head of the frame says, by granule and channel.
    private int _channels, _mainDataBegin;
    private EnbTwo<EnbFour<int>> _scfsi;               // channel, band
    private EnbTwo<EnbTwo<int>> _part23Length, _bigValues, _scalefacCompress, _blockType, _regionAddress1, _regionAddress2, _preflag, _count1TableSelect;
    private EnbTwo<EnbTwo<float>> _globalGain, _scalefacScale;
    private EnbTwo<EnbTwo<bool>> _blockSplitFlag, _mixedBlockFlag;
    private EnbTwo<EnbTwo<EnbThree<int>>> _tableSelect;     // region
    private EnbTwo<EnbTwo<EnbThree<float>>> _subblockGain;  // window

    // The bits of the frames, which reach over into the next ones: BitReservoir.
    private EnbEightK<byte> _bits;
    private int _start, _end, _bitsLeft;
    private bool _hasData;             // since the last reset
    private long _bitsRead;

    // The bands of the rate.
    private int _rate, _tableOf;       // the rate the tables are for, and which of the nine it is
    private EnbGranule<byte> _cbLookupL, _cbLookupS, _cbwLookupS;

    // Scale factors.
    private EnbTwo<EnbFour<EnbBands<int>>> _scalefac;       // channel, window (3: a long block), band
    private EnbFour<int> _lsfSlen;
    private EnbScaleFactors<int> _lsfScalefacBuf;

    // The values.
    private EnbTwo<EnbGranule<float>> _samples;             // three more than a granule has

    // Reorder and anti-alias.
    private EnbGranule<float> _reorderBuf;

    // The hybrid synthesis (from Fluendo's): HybridMDCT.
    private EnbTwo<EnbTwo<EnbGranule<float>>> _overlap;     // channel; the block before and the one that is written take turns
    private EnbTwo<int> _previous;
    private EnbEighteen<float> _imdctTemp, _longImdct_H, _longImdct_h;
    private EnbWindow<float> _imdctResult;
    private EnbNine<float> _longImdct_even, _longImdct_odd, _longImdct_evenIdct, _longImdct_oddIdct;
    private EnbSix<float> _imdct9pt_even_idct, _shortImdct_H, _shortImdct_h;
    private EnbFour<float> _imdct9pt_odd_idct;
    private EnbThree<float> _shortImdct_evenIdct, _shortImdct_oddIdct;

    // The synthesis: LayerDecoderBase.
    private EnbTwo<EnbOneK<float>> _synBuf;
    private EnbTwo<int> _bufOffset;
    private EnbSubbands<float> _polyPhase;
    private EnbHalfK<float> ippuv;
    private EnbSixteen<float> ei32, eo32, oi32, oo32;
    private EnbEight<float> ei16, eo16, oi16, oo16;
    private EnbFour<float> ei8, oi8, oo8;
    private EnbSix<float> tmp8;

    public readonly int SampleRate => _at.HasHead ? _at.HeadRate : _at.First.SampleRate;
    public readonly int Channels => _at.HasHead ? _at.HeadChannels : _at.First.Channels;
    /// <summary>Those of the frame that was decoded last: a live file may go over to others.</summary>
    public readonly int RateNow => _frame.SampleRate;
    public readonly int ChannelsNow => _frame.Channels;
    /// <summary>Frames of sound, without what the encoder put before and behind it. Below 0 when a damaged file says so.</summary>
    public readonly long Length => _sampleCount - _encoderDelay - _encoderPadding;

    /// <summary>Null when the file has no two frames that follow each other. The file stays the caller's.</summary>
    public static EnbMp3Layer3* Open(EnbMilesFile* file)
    {
        var self = (EnbMp3Layer3*)EnbRetailHeap.AllocateMemory((uint)sizeof(EnbMp3Layer3));
        bool opened = false;
        try
        {
            opened = Start(self, file);
        }
        finally
        {
            if (!opened) EnbRetailHeap.FreeMemory(self);
        }
        return opened ? self : null;
    }

    /// <summary>The same in memory of the caller's, which a test puts between two others.</summary>
    /// <param name="live">A file that comes while it is played: nobody knows its length, and it ends when it gives nothing more.</param>
    internal static bool Start(EnbMp3Layer3* self, EnbMilesFile* file, bool live = false)
    {
        NativeMemory.Clear(self, (nuint)sizeof(EnbMp3Layer3));
        self->_file = file;
        self->_live = live;
        return self->ReadStart();
    }

    public static void Close(EnbMp3Layer3* self) => EnbRetailHeap.FreeMemory(self);

    private bool ReadStart()
    {
        ResetReservoir();
        Found found = FindNextFrame();
        if (_at.HasTag && _at.IsTagVersion2) ReadTagDelays();
        while (found == Found.Tag) found = FindNextFrame();
        if (found == Found.Nothing || FindNextFrame() != Found.Frame) return false;
        _at.Current = _at.First;
        _at.HasCurrent = _at.HasNext = true;
        if (_live)
        {
            (_encoderDelay, _encoderPadding, _sampleCount) = (0, 0, long.MaxValue / 8);
            return true;
        }

        if (_at.HasHead)
        {
            if (_at.HeadDelay > 0) _encoderDelay = _at.HeadDelay;
            if (_at.HeadPadding > 0) _encoderPadding = _at.HeadPadding;
            _sampleCount = _at.HeadFrames * _at.HeadSampleCount;
            return true;
        }
        // Counted once by a pass over the whole file.
        Place start = _at;
        while (!_at.EndFound) FindNextFrame();
        _sampleCount = _at.Last.SampleCount + _at.Last.SampleOffset;
        start.IsMixed = _at.IsMixed;
        _at = start;
        return true;
    }

    // ---- The file. ----

    /// <summary>So many bytes from a place of the file; fewer at its end.</summary>
    private int ReadAt(long offset, Span<byte> to)
    {
        int got = 0;
        while (got < to.Length)
        {
            long inside = offset + got - _windowAt;
            if (inside < 0 || inside >= _windowLength)
            {
                _windowAt = offset + got;
                _windowLength = 0;
                _windowLength = _file->ReadAt(_windowAt, _window);
                if (_windowLength <= 0) break;
                inside = 0;
            }
            int n = (int)Math.Min(_windowLength - inside, to.Length - got);
            _window[(int)inside..((int)inside + n)].CopyTo(to[got..]);
            got += n;
        }
        return got;
    }

    // ---- The frames: MpegStreamReader. ----

    private static bool IsFrameHead(uint mark) => (mark & 0xFFE00000) == 0xFFE00000   // sync
        && (mark & 0x00180000) != 0x00080000     // not the version that is reserved
        && (mark & 0x00060000) == 0x00020000     // layer III
        && (mark & 0x0000F000) is not (0xF000 or 0)
        && (mark & 0x00000C00) != 0x00000C00
        && (mark >> 4 & 15) is 0 or 4 or 5 or 6 or 7 or 8 or 12;   // an extension only for joint stereo

    /// <summary>A file this decoder does not play: RIFF at its start, or a head of layer I or II or of free format with another of the same kind where the next one has to
    /// stand (for free format, whose length nothing tells, within the longest frame).</summary>
    private bool IsOfAnotherKind(uint mark)
    {
        if (_at.ReadOffset == 0 && mark == 0x52494646) return true;
        int layer = 4 - (int)(mark >> 17 & 3), rateOf = (int)(mark >> 12 & 15);
        if ((mark & 0xFFE00000) != 0xFFE00000 || (mark & 0x00180000) == 0x00080000 || layer == 4 || rateOf == 15 || (mark & 0xC00) == 0xC00) return false;
        var frame = new Frame { SyncBits = (int)mark };
        Span<byte> next = stackalloc byte[4];
        if (rateOf == 0)
        {
            for (int i = 24; i < 4608; i++)
            {
                if (ReadAt(_at.ReadOffset + i, next) != 4) return false;
                if (((BinaryPrimitives.ReadUInt32BigEndian(next) ^ mark) & 0xFFFEFC00) == 0) return true;
            }
            return false;
        }
        int bits = EnbMp3Layer3Tables.KiloBitsOfOthers[(frame.IsVersion1 ? layer - 1 : layer + 1) * 15 + rateOf] * 1000, padding = (int)(mark >> 9 & 1);
        int length = layer == 1 ? (12 * bits / frame.SampleRate + padding) * 4 : 144 * bits / frame.SampleRate + padding;
        return layer != 3 && ReadAt(_at.ReadOffset + length, next) == 4 && ((BinaryPrimitives.ReadUInt32BigEndian(next) ^ mark) & 0xFFFE0C00) == 0;
    }

    // A live file begins in the middle of a frame, where anything may look like a head: one is a head when two more of its kind stand where the next ones have to.
    private bool IsFollowed(uint mark)
    {
        Span<byte> next = stackalloc byte[4];
        long at = _at.ReadOffset;
        for (int i = 0; i < 2; i++)
        {
            at += LengthOf(new Frame { SyncBits = (int)mark });
            if (ReadAt(at, next) != 4) return false;
            uint other = BinaryPrimitives.ReadUInt32BigEndian(next);
            if (!IsFrameHead(other) || ((other ^ mark) & 0xFFFE0C00) != 0 || (other >> 6 & 3) == 3 != ((mark >> 6 & 3) == 3)) return false;
            mark = other;
        }

        return true;
    }

    private static int LengthOf(in Frame frame) => frame.SampleCount / 8 * frame.BitRate / frame.SampleRate + (frame.SyncBits >> 9 & 1);

    /// <summary>The next frame or tag behind ReadOffset; what is neither is skipped byte by byte. A frame becomes the last one.</summary>
    private Found FindNextFrame()
    {
        if (_at.EndFound) return Found.Nothing;
        Span<byte> sync = stackalloc byte[4];
        bool follows = _at.HasFirst;     // where the last frame ends the next one begins
        if (ReadAt(_at.ReadOffset, sync) == 4)
        {
            do
            {
                uint mark = BinaryPrimitives.ReadUInt32BigEndian(sync);
                if (!_at.HasTag || _at.HasFirst)
                {
                    int tag = TagLength(mark);
                    if (tag > 0)
                    {
                        if (!_at.HasTag)
                        {
                            _at.HasTag = true;
                            _at.IsTagVersion2 = sync[0] == 'I';
                            _at.TagOffset = _at.ReadOffset;
                        }
                        _at.ReadOffset += tag;
                        return Found.Tag;
                    }
                }
                if (IsFrameHead(mark) && (!_live || follows || IsFollowed(mark)))
                {
                    var frame = new Frame { SyncBits = (int)mark, Offset = _at.ReadOffset };
                    frame.Length = LengthOf(frame);
                    if (frame.HasCrc && !IsCrcRight(frame))
                    {
                        frame.IsMuted = true;
                        frame.Length = 6;        // the head and the checksum: the search goes on behind them
                    }
                    _at.ReadOffset += frame.Length;
                    if (!_at.HasFirst)
                    {
                        if (!_at.HasHead && ReadHead(frame))
                        {
                            _at.HasHead = true;   // this frame is no sound
                            return FindNextFrame();
                        }
                        _at.First = _at.Last = frame;
                        _at.HasFirst = true;
                        return Found.Frame;
                    }
                    if (frame.SampleCount != _at.First.SampleCount) _at.IsMixed = true;
                    frame.SampleOffset = _at.Last.SampleCount + _at.Last.SampleOffset;
                    frame.Number = _at.Last.Number + 1;
                    _at.Last = frame;
                    _at.HasNext = true;
                    return Found.Frame;
                }
                if (!_live && !_at.HasFirst && IsOfAnotherKind(mark)) break;
                follows = false;
                _at.ReadOffset++;
                sync[1..].CopyTo(sync);
            }
            while (ReadAt(_at.ReadOffset + 3, sync[3..]) == 1);
        }
        _at.EndFound = true;
        return Found.Nothing;
    }

    // Where the sound is read on: the frame after the current one is found with it.
    private void Advance()
    {
        while (!_at.HasNext && !_at.EndFound) FindNextFrame();
    }

    private void Step()
    {
        _at.HasCurrent = _at.HasNext;
        if (_at.HasNext) _at.Current = _at.Last;
        _at.HasNext = false;
    }

    private void RestartAfterFirst()
    {
        _at.Current = _at.Last = _at.First;
        _at.HasCurrent = true;
        _at.HasNext = _at.EndFound = false;
        _at.ReadOffset = _at.First.Offset + _at.First.Length;
    }

    /// <summary>The frame that holds the sample becomes the current one; the answer is its first sample, -1 when the file ends before.</summary>
    private long SeekTo(long sample)
    {
        long count = sample / _at.First.SampleCount;
        if (_at.HasCurrent && _at.Current.Number <= count && _at.Current.SampleOffset <= sample) count -= _at.Current.Number;
        else RestartAfterFirst();
        while (!_at.IsMixed && --count >= 0 && _at.HasCurrent)
        {
            Advance();
            if (_at.IsMixed) break;
            Step();
        }
        while (_at.HasCurrent && _at.Current.SampleOffset + _at.Current.SampleCount < sample)
        {
            Advance();
            Step();
        }
        return _at.HasCurrent ? _at.Current.SampleOffset : -1;
    }

    /// <summary>The current frame is taken, with its bytes, and the next one looked for.</summary>
    private bool NextFrame()
    {
        if (!_at.HasCurrent) return false;
        _frame = _at.Current;
        Span<byte> saved = _saved;
        saved[ReadAt(_frame.Offset, saved[.._frame.Length])..].Clear();   // one that is cut off ends with zeros
        _frameOffset = _frame.HasCrc ? 6 : 4;
        _frameBits = 0;
        _bitBucket = 0;
        Advance();
        Step();
        return true;
    }

    /// <summary>Bits of the head of the frame, 0 for a frame that counts as zeros.</summary>
    private int ReadBits(int count)
    {
        if (_frame.IsMuted) return 0;
        while (_frameBits < count)
        {
            if (_frameOffset >= _frame.Length) { _fault = Fault.End; return 0; }
            _bitBucket = _bitBucket << 8 | _saved[_frameOffset++];
            _frameBits += 8;
        }
        _frameBits -= count;
        return (int)(_bitBucket >> _frameBits & (1UL << count) - 1);
    }

    private static void UpdateCrc(int data, int length, ref uint crc)
    {
        for (uint mask = 1U << length - 1; mask != 0; mask >>= 1)
        {
            uint carry = crc & 0x8000;
            crc <<= 1;
            if (carry == 0 ^ (data & mask) == 0) crc ^= 0x8005;
        }
        crc &= 0xFFFF;
    }

    private bool IsCrcRight(in Frame frame)
    {
        Span<byte> head = stackalloc byte[6 + 32];
        head = head[..(6 + frame.SideBytes)];
        if (ReadAt(frame.Offset, head) != head.Length) return false;
        uint crc = 0xFFFF;
        UpdateCrc(frame.SyncBits, 16, ref crc);
        foreach (byte b in head[6..]) UpdateCrc(b, 8, ref crc);
        return BinaryPrimitives.ReadUInt16BigEndian(head[4..]) == crc;
    }

    // ---- The Xing, Info and VBRI heads: MpegFrame.ParseVBR. ----

    private bool ReadHead(in Frame frame)
    {
        long offset = frame.Offset + (frame.IsVersion1 && !frame.IsMono ? 36 : !frame.IsVersion1 && frame.IsMono ? 13 : 21);
        Span<byte> buf = stackalloc byte[26];
        Span<byte> four = buf[..4];
        if (ReadAt(offset, four) != 4) return false;
        _at.HeadSampleCount = frame.SampleCount;
        _at.HeadRate = frame.SampleRate;
        _at.HeadChannels = frame.Channels;
        if (four.SequenceEqual("Xing"u8) || four.SequenceEqual("Info"u8))
        {
            if (ReadAt(offset += 4, four) != 4) return false;
            uint flags = BinaryPrimitives.ReadUInt32BigEndian(four);
            offset += 4;
            _at.HeadFrames = 0;
            if ((flags & 1) != 0)
            {
                if (ReadAt(offset, four) != 4) return false;
                _at.HeadFrames = BinaryPrimitives.ReadInt32BigEndian(four);
                offset += 4;
            }
            if ((flags & 2) != 0) offset += 4;       // the bytes of the file
            if ((flags & 4) != 0) offset += 100;     // a table for seeking
            if ((flags & 8) != 0) offset += 4;       // the quality
            if ((flags & 14) != 0 && ReadAt(offset - 1, four[..1]) != 1) return false;
            if (ReadAt(offset, buf[..24]) == 24 && buf[..4].SequenceEqual("LAME"u8) && (buf[9] & 0xF0) <= 0x10)
            {
                _at.HeadDelay = buf[21] << 4 | buf[22] >> 4;
                _at.HeadPadding = (buf[22] & 15) << 8 | buf[23];
            }
            return true;
        }
        offset = frame.Offset + 36;
        if (ReadAt(offset, buf) != 26 || !four.SequenceEqual("VBRI"u8)) return false;
        _at.HeadFrames = BinaryPrimitives.ReadInt32BigEndian(buf[14..]);
        // The table behind it has to be there.
        long table = (long)BinaryPrimitives.ReadUInt16BigEndian(buf[18..]) * BinaryPrimitives.ReadUInt16BigEndian(buf[22..]);
        return offset + 26 + table <= _file->Length;
    }

    // ---- The tags: ID3Frame. ----

    /// <summary>The length of an ID3 tag at ReadOffset, 0 for none.</summary>
    private int TagLength(uint mark)
    {
        if ((mark & 0xFFFFFF00) == 0x54414700) return (mark & 0xFF) == '+' ? 227 + 128 : 128;   // "TAG"
        if ((mark & 0xFFFFFF00) != 0x49443300) return 0;                                       // "ID3"
        Span<byte> buf = stackalloc byte[7];
        if (ReadAt(_at.ReadOffset + 3, buf) != 7 || buf[0] is < 2 or > 4) return 0;
        int flags = buf[0] switch { 2 => 0x3F, 3 => 0x1F, _ => 0x0F };
        if ((buf[2] & flags) != 0 || ((buf[3] | buf[4] | buf[5] | buf[6]) & 0x80) != 0 || buf[1] == 0xFF) return 0;
        return SevenBits(buf[3..]) + 10;
    }

    private static int SevenBits(ReadOnlySpan<byte> b) => b[0] << 21 | b[1] << 14 | b[2] << 7 | b[3];

    /// <summary>A TXXX frame "iTunSMPB" of the first tag names the samples before and behind the sound.</summary>
    private void ReadTagDelays()
    {
        const int Room = 4096;
        Span<byte> head = stackalloc byte[10];
        if (ReadAt(_at.TagOffset, head) != 10 || head[3] is not (3 or 4)) return;
        bool isVersion4 = head[3] == 4;
        long end = SevenBits(head[6..]) + 10L;
        Span<byte> data = stackalloc byte[Room];
        for (long at = 10; at < end;)
        {
            if (ReadAt(_at.TagOffset + at, head) < 10 || head[0] == 0) return;
            int size = isVersion4 ? SevenBits(head[4..]) : BinaryPrimitives.ReadInt32BigEndian(head[4..]);
            if (size <= 0) return;
            if (size < Room && head[..4].SequenceEqual("TXXX"u8) && ReadAt(_at.TagOffset + at + 10, data[..size]) == size && ReadDelays(data[..size])) return;
            at += 10L + size;
        }
    }

    // The encoding, the name, a 0, the text " 00000000 DELAY PADDING ...", in one byte a character or two. True when one of the two is above 0.
    private bool ReadDelays(ReadOnlySpan<byte> data)
    {
        int step = data[0] is 1 or 2 ? 2 : 1;
        data = data[1..];
        Span<byte> text = stackalloc byte[4096];     // one byte a character, 0xFF for what is no ASCII
        int length = 0;
        for (int i = 0; i + step <= data.Length; i += step) text[length++] = step == 2 && data[i + 1] != 0 || data[i] > 0x7F ? (byte)0xFF : data[i];
        text = WithoutMark(text[..length], step);
        if (text.Length < 9 || !text[..9].SequenceEqual("iTunSMPB\0"u8)) return false;
        text = WithoutMark(text[9..], step);
        Span<int> number = stackalloc int[3];
        int words = 0;
        for (int i = 0; i < text.Length && words < 3;)
        {
            if (text[i] == ' ') { i++; continue; }
            int from = i;
            while (i < text.Length && text[i] != ' ') i++;
            if (!int.TryParse(text[from..i], System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out number[words]) && words != 0) return false;
            words++;
        }
        if (words < 3) return false;
        _encoderDelay = Math.Max(number[1], 0);
        _encoderPadding = Math.Max(number[2], 0);
        return _encoderDelay > 0 || _encoderPadding > 0;
    }

    // The mark of the byte order: FF FE is one character, EF BB BF three bytes.
    private static Span<byte> WithoutMark(Span<byte> text, int step)
    {
        int mark = step == 2 ? 1 : 3;
        if (text.Length < mark) return text;
        return text[..mark].ContainsAnyExcept((byte)0xFF) ? text : text[mark..];
    }

    // ---- The sound: MpegFile. ----

    /// <summary>The next values, all channels of a frame after each other; fewer only at the end.</summary>
    public int ReadSamples(Span<float> to)
    {
        int given = 0;
        long total = Length * Channels;
        while (given < to.Length)
        {
            if (_position >= total) { _eofFound = true; break; }
            int n = (int)Math.Min(Math.Min(_readBufLength - _readBufOffset, to.Length - given), total - _position);
            if (n > 0)
            {
                _readBuf[_readBufOffset..(_readBufOffset + n)].CopyTo(to[given..]);
                given += n;
                _position += n;
                _readBufOffset += n;
                if (_readBufOffset == _readBufLength) _readBufLength = _readBufOffset = 0;
            }
            if (_readBufLength == 0 && !FillReadBuffer()) break;
        }
        return given;
    }

    private bool FillReadBuffer()
    {
        while (!_eofFound)
        {
            if (!NextFrame()) break;
            _readBufLength = DecodeFrame();
            _readBufOffset = 0;
            if (_fault == Fault.End) { _readBufLength = 0; break; }
            if (_fault == Fault.Bad)
            {
                Reset();                     // a frame that makes no sense is left out
                _readBufLength = 0;
                continue;
            }
            if (!_delaySkipped)
            {
                long skip = (long)_encoderDelay * Channels;
                if (skip <= _readBufLength) _readBufOffset = (int)skip;
                _delaySkipped = true;
                if (_readBufOffset >= _readBufLength) _readBufLength = _readBufOffset = 0;
            }
            return true;
        }
        _eofFound = true;
        return false;
    }

    /// <summary>The next value read is that of this frame; the decoder starts with the frame of the file before the one that holds it. False when the file ends
    /// before, and nothing is read any more.</summary>
    public bool Seek(long frame)
    {
        int before = frame >= _at.First.SampleCount ? _at.First.SampleCount : 0;
        long at = SeekTo(frame - before);
        Reset();
        _readBufLength = _readBufOffset = 0;
        _eofFound = at < 0;
        if (at < 0) return false;
        if (before != 0)
        {
            if (NextFrame()) DecodeFrame();        // thrown away
            if (_fault != Fault.None) Reset();
            at += before;
        }
        _position = at * Channels;
        _delaySkipped = at > 0 || _encoderDelay == 0;
        return true;
    }

    /// <summary>The frame's values in the read buffer, one or two channels; how many.</summary>
    private int DecodeFrame()
    {
        _fault = Fault.None;
        int count = DecodeLayer3();
        if (_fault != Fault.None) return 0;
        Span<float> to = _readBuf, left = _channel0, right = _channel1;
        if (_frame.IsMono)
        {
            left[..count].CopyTo(to);
            return count;
        }
        for (int i = 0; i < count; i++)
        {
            to[i * 2] = left[i];
            to[i * 2 + 1] = right[i];
        }
        return count * 2;
    }
}
