using System.Runtime.InteropServices;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>What a voice keeps between two pieces of the mix while its rate is changed.</summary>
public struct EnbMilesResampler
{
    public uint Fraction;            // 16 bits between the frame before and the next one
    public int Last0, Last1;         // the frame before (or, between two pieces, the sum so far): silence at first
    public int Next0, Next1;         // the next frame, read but not passed yet, when Fetched
    public int Fetched, Stage;
}

/// <summary>Gives a voice its frames one by one, 16 bits a channel; false when there is none now.</summary>
internal interface IEnbMilesSource
{
    bool Next(out int left, out int right);
}

/// <summary>One 2D sample of the software mixer: a native struct, so the mixing thread touches no managed object.</summary>
public unsafe struct EnbMilesSample
{
    public const int Done = 0, Playing = 1, Stopped = 2;

    public EnbMilesSample* Next;
    public int Is3D, Status;

    // The sound: the caller's memory, which stays the caller's.
    public byte* Data;
    public uint DataLength, BlockSize, FramesPerBlock, Frames;
    public int Format, Channels, Bits;

    // A sample that is fed (3D): the buffer behind the one that plays.
    public byte* Behind;
    public uint BehindFrames;
    public int IsFed;

    /// <summary>The frame that is read next; behind the end after a position that far.</summary>
    public uint Frame;
    public int Rate, Volume, Pan, LeftGain, RightGain;
    /// <summary>The passes left, 0 for ever: the one number Miles has, counted down as it plays.</summary>
    public int Loops;
    public EnbMilesResampler Resampler;

    // IMA ADPCM: the block that is decoded now. The room is made when the file is set, never while mixing.
    public short* Decoded;
    public uint DecodedRoom, DecodedBlock;

    public fixed long UserData[8];
}

/// <summary>An own software mixer for IEnbMilesDevice: any number of samples into 16-bit stereo at one rate. It is our own code; how it
/// behaves is Miles'.</summary>
public static unsafe class EnbMilesMixer
{
    public const int Pcm = 1, ImaAdpcm = 0x11;
    /// <summary>Preference 0: a rate this near the output's (of 65536) is played as it is.</summary>
    private const int RateTolerance = 131;
    private const int FullGain = 0x7FF, Unity = 0x800;
    /// <summary>Frames a second no sound file has more of. Ours: a damaged head is refused by it, where Miles would play noise or stop.</summary>
    private const uint MostRate = 384000;
    /// <summary>Source frames for one output frame, whatever rate is asked for: a bound on the work under the lock.</summary>
    private const uint MostStep = 256;

    /// <summary>A head whose numbers a sound can have. Only what is counted with is looked at: the bits of a format this mixer does not decode are not.</summary>
    public static bool IsSound(int format, int channels, int bits, uint rate) =>
        channels is 1 or 2 && rate is > 0 and <= MostRate && (format == Pcm ? bits is 8 or 16 : format != ImaAdpcm || bits == 4);

    /// <summary>The gain of a channel, 2048 for 1: position 127 - pan on the left and pan on the right. From 2032 on it is 2047,
    /// and when both are, the mix takes them as 1.</summary>
    public static int Gain(int position, int volume)
    {
        int weight = position >= 63 ? 128 : position * 2;
        int gain = weight * volume >> 3;
        return gain > 2031 ? FullGain : gain;
    }

    public static void SetGains(EnbMilesSample* s)
    {
        s->LeftGain = Gain(127 - s->Pan, s->Volume);
        s->RightGain = Gain(s->Pan, s->Volume);
    }

    /// <summary>The frames of a sample: its passes, or the buffers it is fed with.</summary>
    private readonly struct SampleSource(EnbMilesSample* s) : IEnbMilesSource
    {
        public bool Next(out int left, out int right)
        {
            while (s->Frame >= s->Frames)
            {
                if (s->IsFed != 0)
                {
                    if (s->BehindFrames == 0) { left = right = 0; return false; }   // it waits for the next buffer
                    byte* played = s->Data;
                    s->Data = s->Behind;
                    s->Behind = played;
                    s->Frames = s->BehindFrames;
                    s->BehindFrames = 0;
                }
                else
                {
                    if (s->Loops == 1 || s->Frames == 0) { s->Status = EnbMilesSample.Done; left = right = 0; return false; }
                    if (s->Loops != 0) s->Loops--;
                }
                s->Frame = 0;
            }
            Read(s, s->Frame++, out left, out right);
            return true;
        }
    }

    /// <summary>Adds up to <paramref name="frames"/> frames of the sample to the sums (left, right, ..), which are 2048 times the sound.</summary>
    public static void Add(EnbMilesSample* s, int* sums, int frames, int outputRate)
    {
        if (s->Status != EnbMilesSample.Playing) return;
        var source = new SampleSource(s);
        Resample(ref source, ref s->Resampler, sums, frames, s->Rate, outputRate, s->LeftGain, s->RightGain);
    }

    private static bool Fetch<T>(ref T source, ref EnbMilesResampler r) where T : struct, IEnbMilesSource
    {
        if (r.Fetched != 0) return true;
        if (!source.Next(out r.Next0, out r.Next1)) return false;
        r.Fetched = 1;
        return true;
    }

    private static void Pass(ref EnbMilesResampler r) { r.Last0 = r.Next0; r.Last1 = r.Next1; r.Fetched = 0; }

    /// <summary>The frames it gave: fewer when the source had none. A lower rate is drawn as lines from the frame before to the next one,
    /// so it sounds one frame late; a higher one is averaged over what each output frame covers. All of it wraps at 32 bits.</summary>
    internal static int Resample<T>(ref T source, ref EnbMilesResampler r, int* sums, int frames, int rate, int outputRate, int leftGain, int rightGain)
        where T : struct, IEnbMilesSource
    {
        uint step = (uint)Math.Clamp(Math.Round((double)rate * 65536 / outputRate), 0, MostStep << 16);
        bool full = leftGain == FullGain && rightGain == FullGain;
        if (full) leftGain = rightGain = Unity;
        if (step + RateTolerance >= 0x10000 && step <= 0x10000 + RateTolerance)
        {
            for (int i = 0; i < frames; i++)
            {
                if (!Fetch(ref source, ref r)) return i;
                sums[i * 2] += r.Next0 * leftGain;
                sums[i * 2 + 1] += r.Next1 * rightGain;
                r.Fetched = 0;
            }
            return frames;
        }
        if (step < 0x10000)
        {
            r.Fraction &= 0xFFFF;
            r.Stage = 0;
            for (int i = 0; i < frames; i++)
            {
                if (!Fetch(ref source, ref r)) return i;
                sums[i * 2] += (r.Last0 + ((r.Next0 - r.Last0) * (int)r.Fraction >> 16)) * leftGain;
                sums[i * 2 + 1] += (r.Last1 + ((r.Next1 - r.Last1) * (int)r.Fraction >> 16)) * rightGain;
                r.Fraction += step;
                if (r.Fraction >= 0x10000) { r.Fraction -= 0x10000; Pass(ref r); }
            }
            return frames;
        }
        int left = full ? (int)(0x8000000 / step) : (int)((uint)(0x10020 * leftGain) / step);
        int right = full ? left : (int)((uint)(0x10020 * rightGain) / step);
        for (int i = 0; i < frames; i++)
        {
            // Stage 0: the rest of the frame before; 1: the whole frames; 2: the part of the next one. A source that runs dry is
            // taken up again at the same stage.
            if (r.Stage == 0)
            {
                int rest = (int)(0x10000 - r.Fraction);
                r.Last0 = r.Last0 * rest >> 16;
                r.Last1 = r.Last1 * rest >> 16;
                r.Fraction += step;
                r.Stage = 1;
            }
            if (r.Stage == 1)
            {
                for (; r.Fraction >= 0x20000; r.Fraction -= 0x10000)
                {
                    if (!Fetch(ref source, ref r)) return i;
                    r.Last0 += r.Next0;
                    r.Last1 += r.Next1;
                    r.Fetched = 0;
                }
                r.Fraction &= 0xFFFF;
                r.Stage = 2;
            }
            if (!Fetch(ref source, ref r)) return i;
            sums[i * 2] += (r.Last0 + (r.Next0 * (int)r.Fraction >> 16)) * left;
            sums[i * 2 + 1] += (r.Last1 + (r.Next1 * (int)r.Fraction >> 16)) * right;
            Pass(ref r);
            r.Stage = 0;
        }
        return frames;
    }

    /// <summary>The sums as 16-bit samples, rounded down and held at the ends of the range.</summary>
    public static void Clip(int* sums, short* output, int samples)
    {
        for (int i = 0; i < samples; i++) output[i] = (short)Math.Clamp(sums[i] >> 11, short.MinValue, short.MaxValue);
    }

    // ---- Places in bytes of the sound, as Miles counts them: what is read, not what is heard. ----

    private static uint FrameBytes(EnbMilesSample* s) => (uint)(s->Channels * (s->Bits == 8 ? 1 : 2));

    /// <summary>Bytes a second at the rate it plays at now.</summary>
    public static uint BytesPerSecond(EnbMilesSample* s) =>
        s->Format == ImaAdpcm ? (s->FramesPerBlock == 0 ? 0 : (uint)s->Rate * s->BlockSize / s->FramesPerBlock) : (uint)s->Rate * FrameBytes(s);

    public static uint BytePosition(EnbMilesSample* s)
    {
        uint frame = s->Frame - (uint)(s->Resampler.Fetched != 0 && s->Frame != 0 ? 1 : 0);
        return s->Format == ImaAdpcm ? AdpcmBytes(frame, s->FramesPerBlock, s->BlockSize, s->Channels) : frame * FrameBytes(s);
    }

    /// <summary>The bytes read for this many frames: whole blocks, then the head and 4 bytes a channel for each 8 frames.</summary>
    public static uint AdpcmBytes(uint frames, uint framesPerBlock, uint blockSize, int channels)
    {
        if (framesPerBlock == 0) return 0;
        uint inside = frames % framesPerBlock, group = 4u * (uint)channels;
        return frames / framesPerBlock * blockSize + (inside == 0 ? 0 : group + (inside + 6) / 8 * group);
    }

    /// <summary>To the nearest place a frame (or a block) starts at.</summary>
    public static void SetBytePosition(EnbMilesSample* s, uint bytes)
    {
        uint unit = s->Format == ImaAdpcm ? s->BlockSize : FrameBytes(s);
        if (unit == 0) return;
        uint units = (bytes + unit / 2) / unit;
        s->Frame = s->Format == ImaAdpcm ? units * s->FramesPerBlock : units;
        s->Resampler.Fetched = 0;
    }

    public static int Milliseconds(uint bytes, uint bytesPerSecond) =>
        bytesPerSecond == 0 ? 0 : (int)(long)Math.Round(bytes * 1000.0 / bytesPerSecond);

    internal static void Read(EnbMilesSample* s, uint frame, out int left, out int right)
    {
        if (s->Format == ImaAdpcm)
        {
            uint block = frame / s->FramesPerBlock;
            if (block != s->DecodedBlock) { DecodeBlock(s, block); s->DecodedBlock = block; }
            short* at = s->Decoded + frame % s->FramesPerBlock * (uint)s->Channels;
            left = at[0];
            right = at[s->Channels - 1];
        }
        else if (s->Bits == 8)
        {
            byte* at = s->Data + frame * (uint)s->Channels;
            left = at[0] - 128 << 8;
            right = at[s->Channels - 1] - 128 << 8;
        }
        else
        {
            short* at = (short*)s->Data + frame * (uint)s->Channels;
            left = at[0];
            right = at[s->Channels - 1];
        }
    }

    // ---- IMA ADPCM, as the WAVE format 0x11 lays it out. ----

    private static ReadOnlySpan<short> Steps =>
    [
        7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97, 107, 118, 130,
        143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 876, 963, 1060, 1166, 1282,
        1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358, 5894, 6484, 7132, 7845, 8630,
        9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767,
    ];

    private static ReadOnlySpan<sbyte> IndexMoves => [-1, -1, -1, -1, 2, 4, 6, 8];

    /// <summary>The frames in this many bytes of a block. Two channels lie in groups of 8 bytes: a group cut short gives none.</summary>
    public static uint AdpcmFrames(uint blockBytes, int channels)
    {
        uint head = 4u * (uint)channels;
        if (blockBytes < head) return 0;
        uint codes = blockBytes - head;
        if (channels == 2) codes &= ~7u;
        return codes * 2 / (uint)channels + 1;
    }

    private static void DecodeBlock(EnbMilesSample* s, uint block)
    {
        uint start = block * s->BlockSize, bytes = Math.Min(s->BlockSize, s->DataLength - start);
        uint frames = AdpcmFrames(bytes, s->Channels);
        byte* data = s->Data + start;
        for (int c = 0; c < s->Channels; c++)
        {
            int value = *(short*)(data + c * 4), index = Math.Clamp((int)data[c * 4 + 2], 0, 88);
            s->Decoded[c] = (short)value;
            for (uint f = 1; f < frames; f++)
            {
                // Each channel has 4 bytes (8 frames) at a time, the low half of a byte first.
                uint n = f - 1;
                byte pair = data[4 * s->Channels + n / 8 * 4 * s->Channels + c * 4 + n % 8 / 2];
                int code = (n & 1) == 0 ? pair & 15 : pair >> 4;
                int step = Steps[index], move = step >> 3;
                if ((code & 4) != 0) move += step;
                if ((code & 2) != 0) move += step >> 1;
                if ((code & 1) != 0) move += step >> 2;
                value = Math.Clamp((code & 8) != 0 ? value - move : value + move, short.MinValue, short.MaxValue);
                index = Math.Clamp(index + IndexMoves[code & 7], 0, 88);
                s->Decoded[f * (uint)s->Channels + c] = (short)value;
            }
        }
    }

    /// <summary>Reads the head of a WAVE file in memory: 1 when it has a format and data, else 0. A chunk has to start before the number
    /// in the head, which counts from behind it, so 8 bytes early. No chunk is read behind <paramref name="size"/>; AIL_WAV_info
    /// has no size to give: there the head alone counts, as the call is made.</summary>
    public static int WavInfo(byte* file, EnbMilesSoundInfo* info, long size)
    {
        if (file == null || size < 12 || *(uint*)(file + 8) != 0x45564157) return 0;
        long end = Math.Min(*(uint*)(file + 4), size);
        byte* format = FindChunk(file, 0x20746D66, end, size), data = FindChunk(file, 0x61746164, end, size);
        if (format == null || data == null || format + 24 > file + size) return 0;
        *info = default;
        info->Format = *(ushort*)(format + 8);
        info->Channels = *(ushort*)(format + 10);
        info->Rate = *(uint*)(format + 12);
        info->BlockSize = *(ushort*)(format + 20);
        info->Bits = *(ushort*)(format + 22);
        if (!IsSound(info->Format, info->Channels, info->Bits, info->Rate)) return 0;
        info->DataPointer = data + 8;
        info->InitialPointer = data + 8;
        uint bytes = *(uint*)(data + 4);
        info->DataLength = bytes;
        if (info->Format == ImaAdpcm && info->Bits == 4)
        {
            byte* fact = FindChunk(file, 0x74636166, end, size);
            uint group = 4u * (uint)info->Channels;
            info->Samples = fact != null && fact + 12 <= file + size ? *(uint*)(fact + 8)
                : info->BlockSize < group ? 0 : ((info->BlockSize - group) * 8 / group + 1) * ((info->BlockSize - 1 + bytes) / info->BlockSize);
        }
        else info->Samples = info->Bits == 0 ? 0 : bytes * 8 / (uint)info->Bits;   // of all channels
        return 1;
    }

    private static byte* FindChunk(byte* file, uint name, long end, long size)
    {
        for (long at = 12; at + 8 <= size;)
        {
            if (*(uint*)(file + at) == name) return file + at;
            uint bytes = *(uint*)(file + at + 4);
            at += 8L + bytes + (bytes & 1);
            if (at >= end) break;
        }
        return null;
    }

    public static uint FrameCount(int format, int channels, int bits, uint blockSize, uint bytes)
    {
        if (channels is < 1 or > 2) return 0;
        if (format == ImaAdpcm)
            return blockSize == 0 ? 0 : bytes / blockSize * AdpcmFrames(blockSize, channels) + AdpcmFrames(bytes % blockSize, channels);
        return format == Pcm && bits is 8 or 16 ? bytes / (uint)(channels * bits / 8) : 0;
    }
}

/// <summary>timeGetTime (winmm), which steps by 1 ms once the client has asked for that; and WWAudio's time, the milliseconds
/// since its first reading (00C1FAD8, behind the flag 00C1FADC), one start for all of the sound code.</summary>
public static class EnbSoundClock
{
    private static readonly object s_lock = new();
    private static bool s_started;
    private static uint s_start;
    private static Func<uint> s_time = EnbSystemTimer.TimeGetTime;

    /// <summary>Tests only: another source, null for the system's; the next reading is the first again.</summary>
    internal static void Restart(Func<uint>? time)
    {
        lock (s_lock) { s_time = time ?? EnbSystemTimer.TimeGetTime; s_started = false; }
    }

    public static uint Now()
    {
        lock (s_lock)
        {
            uint now = s_time();
            if (!s_started) { s_start = now; s_started = true; }
            return now - s_start;
        }
    }
}
