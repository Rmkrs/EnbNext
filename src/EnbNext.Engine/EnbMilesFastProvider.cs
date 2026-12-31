using System.Runtime.InteropServices;

namespace EnbNext.Engine;

/// <summary>A 3D sample: a 2D sample of the driver that is fed with two buffers from the sound, and gets its volume and pan from
/// where it is.</summary>
internal unsafe struct EnbMiles3DSample
{
    public const int Done = 2, Playing = 4, Stopped = 8;

    public EnbMilesSample Base;   // first: the handle is the address of both
    public int State, HasSound;
    public byte* Sound;
    public uint Length, Offset;   // in bytes; Offset is what was put into a buffer, ahead of what is mixed
    public int Loops, Volume, Rate, FrameBytes, EmptyBuffers;
    public float X, Y, Z, Maximum, Minimum;
}

/// <summary>The 3D calls and the filters: our own code that behaves as "Miles Fast 2D Positional Audio" (mssfast.m3d), the one provider that
/// opens on a PC of now. No filter file is installed beside the client, so the list of filters is empty, and with it go the reverb (effects
/// level, room) and the provider's own low pass.</summary>
public sealed unsafe partial class EnbMilesSoftwareDevice : IEnbMilesDevice
{
    private const nint Provider = 1;
    /// <summary>What the provider takes of the driver's samples at most (its attribute "Maximum supported samples").</summary>
    private const int Most3DSamples = 16;
    private const int BufferBytes = 0x8000 / 2;   // 0x8000 of both channels in Miles; here one, which is played on both
    private static readonly byte* s_providerName = (byte*)Marshal.StringToHGlobalAnsi("Miles Fast 2D Positional Audio");
    private static readonly byte[] s_pans = MakePans();

    private bool _providerOpen;
    private int _provider3DSamples;
    private byte* _listener;
    private readonly nint[] _listenerData = new nint[8];
    private float _listenerX, _listenerY, _listenerZ, _faceX, _faceY, _faceZ = 1, _rightX = 1, _rightY, _rightZ;

    /// <summary>The pan for the part of the direction along the right, -1 .. 1 in 2048 steps: the angle, from 0 on the left to 127.</summary>
    private static byte[] MakePans()
    {
        byte[] pans = new byte[2049];
        for (int i = 0; i < pans.Length; i++)
            pans[i] = (byte)Math.Clamp(127 - (int)Math.Ceiling(Math.Acos(i * (1 / 1024f) - 1) * 127 * 0.31830987732601135), 0, 127);
        return pans;
    }

    public int AIL_enumerate_filters(nint* next, nint* provider, byte** name)
    {
        if (provider != null) *provider = 0;
        if (name != null) *name = null;
        return 0;
    }

    /// <summary>There is no filter to put on a sample; 0 is the one before it.</summary>
    public nint AIL_set_sample_processor(nint sample, int stage, nint provider) => 0;
    public void AIL_set_filter_sample_preference(nint sample, byte* name, void* value) { }

    public int AIL_enumerate_3D_providers(nint* next, nint* provider, byte** name)
    {
        bool first = *next == 0;
        *next = 1;
        *provider = first ? Provider : 0;
        *name = first ? s_providerName : null;
        return first ? 1 : 0;
    }

    /// <summary>0 when it opened. It takes up to 16 of the driver's samples that are free now, and keeps them until it is closed.</summary>
    public int AIL_open_3D_provider(nint provider)
    {
        if (provider != Provider) return 1;
        lock (_lock)
        {
            if (_providerOpen) { SetError("M3D provider already activated"); return 2; }
            if (_driver == null) { SetError("2D subsystem invalid or uninitialized"); return 8; }
            int taken = 0;
            for (EnbMilesSample* s = _samples; s != null; s = s->Next) taken++;
            _provider3DSamples = Math.Min(Most3DSamples, MostSamples - taken);
            (_listenerX, _listenerY, _listenerZ, _faceX, _faceY, _faceZ, _rightX, _rightY, _rightZ) = (0, 0, 0, 0, 0, 1, 1, 0, 0);
            _providerOpen = true;
            return 0;
        }
    }

    public void AIL_close_3D_provider(nint provider)
    {
        if (provider != Provider) return;
        lock (_lock)
        {
            for (EnbMilesSample* s = _samples; s != null;)
            {
                EnbMilesSample* next = s->Next;
                if (s->Is3D != 0) FreeSample(s);
                s = next;
            }
            NativeMemory.Free(_listener);
            _listener = null;
            _provider3DSamples = 0;
            _providerOpen = false;
        }
    }

    /// <summary>The provider keeps the number and uses it nowhere: its output is two channels whatever the speakers are.</summary>
    public void AIL_set_3D_speaker_type(nint provider, int type) { }

    public nint AIL_open_3D_listener(nint provider)
    {
        if (provider != Provider || !_providerOpen) return 0;
        lock (_lock)
        {
            if (_listener == null) _listener = (byte*)NativeMemory.AllocZeroed(16);
            return (nint)_listener;
        }
    }

    public nint AIL_allocate_3D_sample_handle(nint provider)
    {
        if (provider != Provider || !_providerOpen) return 0;
        lock (_lock)
        {
            int count = 0;
            for (EnbMilesSample* s = _samples; s != null; s = s->Next) count += s->Is3D;
            if (count >= _provider3DSamples) return 0;
            var made = (EnbMiles3DSample*)NativeMemory.AllocZeroed((nuint)sizeof(EnbMiles3DSample));
            Reset(&made->Base);
            made->Base.Is3D = made->Base.IsFed = 1;
            made->Base.Decoded = (short*)NativeMemory.Alloc(BufferBytes * 2);   // the two buffers; no 3D sound is ADPCM
            made->State = EnbMiles3DSample.Done;
            made->Loops = 1;
            made->Volume = 127;
            made->Rate = 22050;
            made->Base.Next = _samples;
            _samples = &made->Base;
            return (nint)made;
        }
    }

    private EnbMiles3DSample* Find3D(nint sample)
    {
        EnbMilesSample* s = Find(sample);
        return s != null && s->Is3D != 0 ? (EnbMiles3DSample*)s : null;
    }

    /// <summary>Volume and pan of a sample. Twice as far is 6 dB less, from the minimum distance on; behind the listener it is 71 % of
    /// that; from the maximum distance on it is silent, but only while it plays: one that is just started is heard until
    /// something moves. There is no cone, and the way a sample looks counts for nothing.</summary>
    private void Place(EnbMiles3DSample* s)
    {
        if (s->HasSound == 0) return;
        float x = s->X - _listenerX, y = s->Y - _listenerY, z = s->Z - _listenerZ;
        float distance = MathF.Sqrt(z * z + y * y + x * x);
        if (s->State == EnbMiles3DSample.Playing && distance > s->Maximum)
        {
            if (s->Base.Status != EnbMilesSample.Stopped) { s->Base.Volume = 0; EnbMilesMixer.SetGains(&s->Base); }
            return;
        }
        float level = s->Volume < 1e-4f ? 0 : s->Volume;
        float quiet = (float)(Math.Log10(level * 0.007874016f) * -20);                                   // 20 dB for a tenth of 127
        float nearest = s->Minimum < 1e-4f ? 1e-4f : s->Minimum;
        float far = distance < nearest ? 0 : (float)(Math.Log(distance / nearest) * 1.442695036924675) * 6f;   // 6 dB for twice as far
        float under = (float)(127.0 / Math.Pow(10, (far + quiet) * 0.05f));
        int volume = (int)Math.Clamp(Math.Round((double)under), 0, 127);
        if (_faceZ * s->Z + _faceY * s->Y + _faceX * s->X < _faceZ * _listenerZ + _faceY * _listenerY + _faceX * _listenerX) volume = volume * 71 / 100;
        int pan = 64;
        if (distance > 1e-4f)
        {
            float side = _rightX * (x / distance) + _rightY * (y / distance) + _rightZ * (z / distance);
            pan = s_pans[Math.Clamp((int)Math.Round((double)((side + 1f) * 1024f)), 0, 2048)];
        }
        s->Base.Volume = volume;
        s->Base.Pan = pan;
        EnbMilesMixer.SetGains(&s->Base);
    }

    private void PlaceAll()
    {
        for (EnbMilesSample* s = _samples; s != null; s = s->Next)
            if (s->Is3D != 0) Place((EnbMiles3DSample*)s);
    }

    /// <summary>The next buffer of each 3D sample that plays and has room for one. Miles does this 30 times a second, here it is done with each
    /// piece of the mix. After five buffers without a frame of the sound the sample is done.</summary>
    private void Feed3DSamples()
    {
        for (EnbMilesSample* b = _samples; b != null; b = b->Next)
        {
            if (b->Is3D == 0) continue;
            var s = (EnbMiles3DSample*)b;
            if (s->State != EnbMiles3DSample.Playing || b->Frames != 0 && b->BehindFrames != 0) continue;
            bool first = b->Frames == 0;
            byte* buffers = (byte*)b->Decoded, to = first ? buffers : b->Data == buffers ? buffers + BufferBytes : buffers;
            uint room = BufferBytes, left = room;   // 8192 frames of 16 bits, 16384 of 8
            byte* at = to;
            while (left > 0)
            {
                uint n = s->Offset < s->Length ? Math.Min(s->Length - s->Offset, left) : 0;
                if (n == 0)
                {
                    if (s->Loops == 1 || s->Length == 0)
                    {
                        if (s->EmptyBuffers++ > 4) s->State = EnbMiles3DSample.Done;
                        new Span<byte>(at, (int)left).Fill(s->FrameBytes == 2 ? (byte)0 : (byte)128);
                        break;
                    }
                    s->Offset = 0;
                    if (s->Loops != 0) s->Loops--;
                    continue;
                }
                Buffer.MemoryCopy(s->Sound + s->Offset, at, left, n);
                at += n;
                left -= n;
                s->Offset += n;
            }
            if (first)
            {
                b->Data = to;
                b->Frames = room / (uint)s->FrameBytes;
                b->Frame = 0;
                b->Status = EnbMilesSample.Playing;
            }
            else
            {
                b->Behind = to;
                b->BehindFrames = room / (uint)s->FrameBytes;
            }
        }
    }

    /// <summary>The driver's sample as new, with the format and rate of the sound and nothing in its buffers.</summary>
    private static void Restart(EnbMiles3DSample* s)
    {
        s->EmptyBuffers = 0;
        s->State = EnbMiles3DSample.Done;
        Reset(&s->Base);
        s->Base.Format = EnbMilesMixer.Pcm;
        s->Base.Channels = 1;
        s->Base.Bits = s->FrameBytes == 2 ? 16 : 8;
        s->Base.Rate = s->Rate;
    }

    public void AIL_release_3D_sample_handle(nint sample) { lock (_lock) if (Find3D(sample) != null) AIL_release_sample_handle(sample); }

    /// <summary>A whole WAVE file whose size only its head tells: PCM of one channel, or 0. Its distances are 200 and 1 then, its volume
    /// 127, one pass; the place stays.</summary>
    public int AIL_set_3D_sample_file(nint sample, void* file)
    {
        lock (_lock)
        {
            EnbMiles3DSample* s = Find3D(sample);
            if (s == null) return 0;
            EnbMilesSoundInfo info;
            if (EnbMilesMixer.WavInfo((byte*)file, &info, long.MaxValue) == 0) { SetError("Not a valid .WAV file"); return 0; }
            if (info.Format != EnbMilesMixer.Pcm) { SetError("Not linear PCM data"); return 0; }
            if (info.Channels != 1) { SetError("Not monaural data"); return 0; }
            s->Sound = (byte*)info.DataPointer;
            s->Length = info.DataLength;
            s->Offset = 0;
            s->Loops = 1;
            s->Volume = 127;
            s->Rate = (int)info.Rate;
            s->FrameBytes = info.Bits == 16 ? 2 : 1;
            s->Maximum = 200;
            s->Minimum = 1;
            Restart(s);
            s->HasSound = 1;
            Place(s);
            return 1;
        }
    }

    /// <summary>From the beginning, with the passes that are left.</summary>
    public void AIL_start_3D_sample(nint sample)
    {
        lock (_lock)
        {
            EnbMiles3DSample* s = Find3D(sample);
            if (s == null || s->Length == 0 || s->Sound == null) return;
            Restart(s);
            s->Offset = 0;
            Place(s);
            s->State = EnbMiles3DSample.Playing;
        }
    }

    public void AIL_stop_3D_sample(nint sample)
    {
        lock (_lock)
        {
            EnbMiles3DSample* s = Find3D(sample);
            if (s == null || s->State != EnbMiles3DSample.Playing) return;
            s->State = EnbMiles3DSample.Stopped;
            AIL_stop_sample(sample);
        }
    }

    public void AIL_resume_3D_sample(nint sample)
    {
        lock (_lock)
        {
            EnbMiles3DSample* s = Find3D(sample);
            if (s == null || s->State == EnbMiles3DSample.Playing || s->Length == 0 || s->Sound == null) return;
            s->State = EnbMiles3DSample.Playing;
            AIL_resume_sample(sample);
        }
    }

    public void AIL_end_3D_sample(nint sample) { lock (_lock) { EnbMiles3DSample* s = Find3D(sample); if (s != null) Restart(s); } }

    public void AIL_set_3D_sample_volume(nint sample, int volume)
    {
        lock (_lock) { EnbMiles3DSample* s = Find3D(sample); if (s != null) { s->Volume = volume; Place(s); } }
    }

    public int AIL_3D_sample_volume(nint sample) { lock (_lock) { EnbMiles3DSample* s = Find3D(sample); return s != null ? s->Volume : 0; } }
    public void AIL_set_3D_sample_loop_count(nint sample, uint count) { lock (_lock) { EnbMiles3DSample* s = Find3D(sample); if (s != null) s->Loops = (int)count; } }
    /// <summary>The passes that are not in a buffer yet; 0 for ever.</summary>
    public uint AIL_3D_sample_loop_count(nint sample) { lock (_lock) { EnbMiles3DSample* s = Find3D(sample); return s != null ? (uint)s->Loops : 0; } }

    /// <summary>Taken as it is, and heard after what the buffers hold.</summary>
    public void AIL_set_3D_sample_offset(nint sample, uint offset) { lock (_lock) { EnbMiles3DSample* s = Find3D(sample); if (s != null) s->Offset = offset; } }
    /// <summary>What was put into the buffers: up to 0x8000 bytes of 16-bit sound ahead of the mix.</summary>
    public uint AIL_3D_sample_offset(nint sample) { lock (_lock) { EnbMiles3DSample* s = Find3D(sample); return s != null ? s->Offset : 0; } }
    public uint AIL_3D_sample_length(nint sample) { lock (_lock) { EnbMiles3DSample* s = Find3D(sample); return s != null ? s->Length : 0; } }

    public void AIL_set_3D_sample_playback_rate(nint sample, int rate)
    {
        lock (_lock)
        {
            EnbMiles3DSample* s = Find3D(sample);
            if (s == null) return;
            s->Rate = s->Base.Rate = rate;
            Place(s);
        }
    }

    public int AIL_3D_sample_playback_rate(nint sample) { lock (_lock) { EnbMiles3DSample* s = Find3D(sample); return s != null ? s->Rate : 0; } }

    public void AIL_set_3D_user_data(nint positionObject, uint index, nint value)
    {
        if (index >= 8) return;
        if (positionObject != 0 && positionObject == (nint)_listener) _listenerData[index] = value;
        else AIL_set_sample_user_data(positionObject, index, value);
    }

    public nint AIL_3D_user_data(nint positionObject, uint index) =>
        index >= 8 ? 0 : positionObject != 0 && positionObject == (nint)_listener ? _listenerData[index] : AIL_sample_user_data(positionObject, index);

    /// <summary>The larger of the two is the maximum, whichever way round they come.</summary>
    public void AIL_set_3D_sample_distances(nint sample, float maximum, float minimum)
    {
        lock (_lock)
        {
            EnbMiles3DSample* s = Find3D(sample);
            if (s == null) return;
            (s->Maximum, s->Minimum) = maximum < minimum ? (minimum, maximum) : (maximum, minimum);
            Place(s);
        }
    }

    /// <summary>The mix of the reverb filter, and there is none.</summary>
    public void AIL_set_3D_sample_effects_level(nint sample, float level) { }

    public void AIL_set_3D_position(nint positionObject, float x, float y, float z)
    {
        lock (_lock)
        {
            EnbMiles3DSample* s = Find3D(positionObject);
            if (s != null) { (s->X, s->Y, s->Z) = (x, y, z); Place(s); }
            else if (positionObject != 0 && positionObject == (nint)_listener) { (_listenerX, _listenerY, _listenerZ) = (x, y, z); PlaceAll(); }
        }
    }

    /// <summary>Both directions are made as long as 1, unless they are nearly nothing; right is up x face, and is taken as it comes when the two
    /// are not square. Only the listener's counts.</summary>
    public void AIL_set_3D_orientation(nint positionObject, float faceX, float faceY, float faceZ, float upX, float upY, float upZ)
    {
        lock (_lock)
        {
            if (positionObject == 0 || positionObject != (nint)_listener) return;
            float length = MathF.Sqrt(faceZ * faceZ + faceY * faceY + faceX * faceX);
            if (length > 1e-5f) { faceX /= length; faceY /= length; faceZ /= length; }
            length = MathF.Sqrt(upZ * upZ + upY * upY + upX * upX);
            if (length > 1e-5f) { upX /= length; upY /= length; upZ /= length; }
            (_faceX, _faceY, _faceZ) = (faceX, faceY, faceZ);
            _rightX = faceZ * upY - faceY * upZ;
            _rightY = faceX * upZ - faceZ * upX;
            _rightZ = faceY * upX - faceX * upY;
            PlaceAll();
        }
    }
}
