using System.Buffers.Binary;
using System.Runtime.InteropServices;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A radio station the player has added.</summary>
internal sealed record EnbRadioStation(Guid Id, string Name, string Address)
{
    public const int NameLength = 40, AddressLength = 300, Most = 50;
    internal const string NotHttp = "Only addresses that begin with http:// or https:// work.", WithName = "Leave out the name and password in the address.";

    /// <summary>What is said of an address before anybody is asked; null: it can be tried.</summary>
    public static string? Refuses(string address)
        => !Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || uri.Host.Length == 0 ? NotHttp : uri.UserInfo.Length != 0 ? WithName : null;
}

/// <summary>The stations of the player, which all his clients share.</summary>
internal interface IEnbRadioStations
{
    /// <summary>Another list with each change.</summary>
    IReadOnlyList<EnbRadioStation> Now { get; }

    /// <summary>Another client may have changed them.</summary>
    void Look();

    void Keep(IReadOnlyList<EnbRadioStation> all);
}

/// <summary>What a radio station is doing. <paramref name="Generation"/>: another one whenever its sound has to be begun anew, 0 while there is none. <paramref name="Again"/>: in so many seconds it is tried again.</summary>
internal sealed record EnbRadioNow(EnbRadioState State, int Generation = 0, int Rate = 0, string? Title = null, string? Problem = null, int Again = 0)
{
    public static readonly EnbRadioNow Off = new(EnbRadioState.Off);
}

internal enum EnbRadioState
{
    Off,
    /// <summary>It is asked for, or has not sent enough yet.</summary>
    Connecting,
    Playing,
    /// <summary>It does not answer, or has stopped; it is tried again.</summary>
    Waiting,
    /// <summary>Nothing that could be played, and it is not tried again.</summary>
    Refused,
}

/// <summary>Who receives a station. Nothing of it waits: the work is on a thread of its own.</summary>
internal interface IEnbRadioReceiver : IDisposable
{
    /// <summary>As it is now; another object with each change. From any thread.</summary>
    EnbRadioNow Now { get; }

    /// <summary>What was received.</summary>
    EnbRadioRing Sound { get; }

    /// <summary>That address from now on; null: nothing.</summary>
    void Tune(string? address);
}

/// <summary>The decoded sound of a station, 16 bits and two channels, in memory of a fixed size: one thread puts in, the mixing thread takes out, and neither waits for the other. Where nothing is, there is silence, until enough is there again.</summary>
internal sealed unsafe class EnbRadioRing
{
    /// <summary>Frames: about eleven seconds.</summary>
    public const int Capacity = 1 << 19;

    private readonly int* _frames = (int*)NativeMemory.AllocZeroed(Capacity, sizeof(int));
    private long _written, _taken, _from;
    private int _enough = Capacity / 8, _generation;
    private volatile bool _runs;

    // The mixing thread may still read when nobody else knows it any more: the memory goes with the object.
    ~EnbRadioRing() => NativeMemory.Free(_frames);

    public int Waiting => (int)(Volatile.Read(ref _written) - Math.Max(Volatile.Read(ref _taken), Volatile.Read(ref _from)));
    public int Room => Capacity - Waiting;

    /// <summary>It runs: enough was there, and it has not come to its end since.</summary>
    public bool IsRunning => _runs;

    /// <summary>For the thread that puts in. What is there is passed over, only who asks for this generation hears what comes now, and so much has to be there before he does.</summary>
    public void Restart(int generation, int enough)
    {
        Volatile.Write(ref _generation, 0);
        Volatile.Write(ref _enough, Math.Clamp(enough, 1, Capacity / 2));
        Volatile.Write(ref _from, _written);
        _runs = false;
        Volatile.Write(ref _generation, generation);
    }

    /// <summary>For the same thread: as many frames as there is room for; how many.</summary>
    public int Put(ReadOnlySpan<float> samples, int channels)
    {
        int count = Math.Min(samples.Length / channels, Room);
        long at = _written;
        for (int i = 0; i < count; i++)
        {
            ushort left = (ushort)Pcm(samples[i * channels]), right = (ushort)Pcm(samples[i * channels + channels - 1]);
            _frames[(at + i) & (Capacity - 1)] = left | right << 16;
        }

        Volatile.Write(ref _written, at + count);
        return count;
    }

    private static short Pcm(float value) => (short)Math.Clamp(MathF.Round(value * 32768f), short.MinValue, short.MaxValue);

    /// <summary>For the mixing thread: all of it is filled.</summary>
    public void Take(int generation, Span<byte> to)
    {
        if (Volatile.Read(ref _generation) != generation)
        {
            to.Clear();
            return;
        }

        long from = Volatile.Read(ref _from), written = Volatile.Read(ref _written), at = Math.Max(_taken, from);
        int wanted = to.Length / 4, there = (int)(written - at);
        if (!_runs && there >= Volatile.Read(ref _enough)) _runs = true;
        int count = _runs ? Math.Min(wanted, there) : 0;
        for (int i = 0; i < count; i++) BinaryPrimitives.WriteInt32LittleEndian(to[(i * 4)..], _frames[(at + i) & (Capacity - 1)]);
        to[(count * 4)..].Clear();
        if (count < wanted) _runs = false;
        Volatile.Write(ref _taken, at + count);
    }
}

/// <summary>A station as the sound engine reads it: a WAVE of some twenty minutes that is played for ever. Its places mean nothing but in its head, so the sound goes on over its end.</summary>
internal sealed class EnbRadioFile(EnbRadioRing sound, int generation, int rate) : IEnbFileClass
{
    private const int Head = 44, Whole = Head + (1 << 28);
    private int _at;

    public bool IsAvailable(int forced) => true;
    public bool IsOpen { get; private set; }

    public int Open(int mode)
    {
        (_at, IsOpen) = (0, true);
        return 1;
    }

    public int Read(Span<byte> buffer)
    {
        int count = Math.Min(buffer.Length, Whole - _at);
        if (count <= 0) return 0;
        var to = buffer[..count];
        if (_at < Head)
        {
            // Who looks at the head may ask for more than it has; that is none of the sound.
            Span<byte> all = stackalloc byte[Head];
            WriteHead(all);
            int head = Math.Min(Head - _at, count);
            all.Slice(_at, head).CopyTo(to);
            to[head..].Clear();
        }
        else sound.Take(generation, to);
        _at += count;
        return count;
    }

    private void WriteHead(Span<byte> to)
    {
        "RIFF"u8.CopyTo(to);
        BinaryPrimitives.WriteInt32LittleEndian(to[4..], Whole - 8);
        "WAVEfmt "u8.CopyTo(to[8..]);
        BinaryPrimitives.WriteInt32LittleEndian(to[16..], 16);
        BinaryPrimitives.WriteInt16LittleEndian(to[20..], 1);
        BinaryPrimitives.WriteInt16LittleEndian(to[22..], 2);
        BinaryPrimitives.WriteInt32LittleEndian(to[24..], rate);
        BinaryPrimitives.WriteInt32LittleEndian(to[28..], rate * 4);
        BinaryPrimitives.WriteInt16LittleEndian(to[32..], 4);
        BinaryPrimitives.WriteInt16LittleEndian(to[34..], 16);
        "data"u8.CopyTo(to[36..]);
        BinaryPrimitives.WriteInt32LittleEndian(to[40..], Whole - Head);
    }

    public int Seek(int offset, int origin) => _at = Math.Clamp(origin switch { 1 => _at + offset, 2 => Whole + offset, _ => offset }, 0, Whole);
    public int Write(ReadOnlySpan<byte> buffer) => 0;
    public int Tell() => _at;
    public int Size() => Whole;
    public void Close() => IsOpen = false;
    public string FileName() => "";
    public uint GetDateTime() => 0;
    public bool SetDateTime(uint value) => false;
    public int Create() => 0;
    public int Delete() => 0;
    public void Bias(int start, int length) { }
}
