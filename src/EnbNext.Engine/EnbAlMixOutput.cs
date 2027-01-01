using System.Runtime.InteropServices;
using Silk.NET.OpenAL;

namespace EnbNext.Engine;

/// <summary>The mix through one OpenAL source with a few queued buffers. The context is current on the mixing thread only
/// (alcSetThreadContext), so another user of OpenAL in the process keeps its own. The two channels go to the front speakers as they
/// are: no virtual speakers, no limiter. OpenAL Soft 1.23.1 tells of a lost device (ALC_CONNECTED) and can move an open device
/// to another output (alcReopenDeviceSOFT), but does not tell of a new default device, which came with 1.24: Windows is asked.</summary>
internal sealed unsafe class EnbAlMixOutput(float gain, bool loopback = false) : IEnbMixOutput
{
    private const int Connected = 0x313, FormatChannels = 0x1990, FormatType = 0x1991, Hrtf = 0x1992, Limiter = 0x199A, Frequency = 0x1007;
    private const int DirectChannels = 0x1033, StereoSoft = 0x1501, ShortSoft = 0x1402;

    private ALContext? _alc;
    private AL? _al;
    private bool _noLibrary;
    private Device* _device;
    private Context* _context;
    private delegate* unmanaged[Cdecl]<Context*, byte> _setThreadContext;
    private delegate* unmanaged[Cdecl]<Device*, byte*, int*, byte> _reopen;
    private delegate* unmanaged[Cdecl]<Device*, void*, int, void> _render;
    private uint _source;
    private readonly uint* _buffers = (uint*)NativeMemory.AllocZeroed(16, sizeof(uint));   // the first _free are not queued
    private int _pieces, _free, _pieceBytes, _rate;
    private ulong _default;

    ~EnbAlMixOutput() => NativeMemory.Free(_buffers);

    public bool Open(int rate, int pieces, int pieceFrames)
    {
        if (_noLibrary) return false;
        if (_alc is null && EnbOpenAlLibrary.Load() is { } why) return NoLibrary(why);
        try
        {
            _alc ??= ALContext.GetApi(soft: true);
            _al ??= AL.GetApi(soft: true);
        }
        catch (Exception e) when (e is DllNotFoundException or FileNotFoundException or EntryPointNotFoundException) { return NoLibrary(e.Message); }
        _rate = rate;
        _pieces = _free = pieces;
        _pieceBytes = pieceFrames * 2 * sizeof(short);
        _default = EnbDefaultSoundDevice.Current();
        if (loopback)
        {
            var open = (delegate* unmanaged[Cdecl]<byte*, Device*>)_alc.GetProcAddress(null, "alcLoopbackOpenDeviceSOFT");
            _render = (delegate* unmanaged[Cdecl]<Device*, void*, int, void>)_alc.GetProcAddress(null, "alcRenderSamplesSOFT");
            if (open != null && _render != null) _device = open(null);
        }
        else _device = _alc.OpenDevice("");
        if (_device == null) return NotOpen("no output of the PC could be opened");
        int* attributes = stackalloc int[12];
        Attributes(attributes);
        _context = _alc.CreateContext(_device, attributes);
        _setThreadContext = (delegate* unmanaged[Cdecl]<Context*, byte>)_alc.GetProcAddress(_device, "alcSetThreadContext");
        _reopen = (delegate* unmanaged[Cdecl]<Device*, byte*, int*, byte>)_alc.GetProcAddress(_device, "alcReopenDeviceSOFT");
        if (_context == null || _setThreadContext == null || _setThreadContext(_context) == 0) { Close(); return NotOpen("the output gives no context"); }
        uint source;
        _al.GenSources(1, &source);
        _source = source;
        _al.GenBuffers(pieces, _buffers);
        _al.SetSourceProperty(source, SourceFloat.Gain, gain);
        _al.SetSourceProperty(source, SourceBoolean.SourceRelative, true);
        if (_al.GetError() != AudioError.NoError) { Close(); return NotOpen("the output takes no sound"); }
        _al.SetSourceProperty(source, (SourceInteger)DirectChannels, 1);
        _al.GetError();   // without the extension the channels are placed, which is no failure
        return true;
    }

    private bool NoLibrary(string why)
    {
        _noLibrary = true;
        EnbProblemReports.Report("Sound output", "There is no sound: " + why);
        return false;
    }

    // It is asked for once a second; the same is said once.
    private static bool NotOpen(string why)
    {
        EnbProblemReports.Report("Sound output", "There is no sound: " + why + ". It is looked for again.");
        return false;
    }

    private void Attributes(int* a)
    {
        a[0] = Frequency; a[1] = _rate;
        a[2] = Hrtf; a[3] = 0;
        a[4] = Limiter; a[5] = 0;
        a[6] = loopback ? FormatChannels : 0; a[7] = StereoSoft;
        a[8] = FormatType; a[9] = ShortSoft;
        a[10] = 0;
    }

    public int Free()
    {
        int connected = 1;
        _alc!.GetContextProperty(_device, (GetContextInteger)Connected, 1, &connected);
        if (connected == 0) return -1;
        _al!.GetSourceProperty(_source, GetSourceInteger.BuffersProcessed, out int done);
        for (; done > 0 && _free < _pieces; done--)
        {
            uint buffer;
            _al.SourceUnqueueBuffers(_source, 1, &buffer);
            _buffers[_free++] = buffer;
        }
        return _al.GetError() == AudioError.NoError ? _free : -1;
    }

    public void Queue(short* piece)
    {
        uint buffer = _buffers[--_free];
        _al!.BufferData(buffer, BufferFormat.Stereo16, piece, _pieceBytes, _rate);
        _al.SourceQueueBuffers(_source, 1, &buffer);
    }

    public void Play()
    {
        _al!.GetSourceProperty(_source, GetSourceInteger.SourceState, out int state);
        if (state != (int)SourceState.Playing) _al.SourcePlay(_source);
    }

    public bool FollowDefault()
    {
        ulong now = EnbDefaultSoundDevice.Current();
        if (now == 0 || now == _default) return true;
        _default = now;
        if (_reopen == null) return false;
        int* attributes = stackalloc int[12];
        Attributes(attributes);
        return _reopen(_device, null, attributes) != 0;   // the source and what is queued stay
    }

    /// <summary>The loopback device only: what the output would play next.</summary>
    internal void Render(short* to, int frames) => _render(_device, to, frames);

    public void Close()
    {
        if (_source != 0)
        {
            uint source = _source;
            _al!.SourceStop(source);
            _al.SetSourceProperty(source, SourceInteger.Buffer, 0);
            _al.DeleteSources(1, &source);
            _source = 0;
            // Those still queued a moment ago are not in the list any more: the context takes them with it.
            if (_free > 0) _al.DeleteBuffers(_free, _buffers);
            new Span<uint>(_buffers, _pieces).Clear();
        }
        if (_setThreadContext != null) _setThreadContext(null);
        if (_context != null) _alc!.DestroyContext(_context);
        if (_device != null) _alc!.CloseDevice(_device);
        _context = null;
        _device = null;
    }
}

/// <summary>Which output Windows plays to by default, as OpenAL Soft asks it (IMMDeviceEnumerator, render, multimedia): a number made of
/// the endpoint's id, 0 when there is none or it is not Windows. Allocates nothing on the GC heap.</summary>
internal static unsafe class EnbDefaultSoundDevice
{
    public static ulong Current()
    {
        if (!OperatingSystem.IsWindows()) return 0;
        bool counted = CoInitializeEx(null, 0) >= 0;   // a thread that has another kind of it keeps that
        Guid type = new(0xBCDE0395, 0xE52F, 0x467C, 0x8E, 0x3D, 0xC4, 0x57, 0x92, 0x91, 0x69, 0x2E);
        Guid face = new(0xA95664D2, 0x9614, 0x4F35, 0xA7, 0x46, 0xDE, 0x8D, 0xB6, 0x36, 0x17, 0xE6);
        void*** devices = null, device = null;
        char* id = null;
        ulong answer = 0;
        if (CoCreateInstance(&type, null, 23, &face, &devices) >= 0 && devices != null)
        {
            if (((delegate* unmanaged<void*, int, int, void*, int>)(*devices)[4])(devices, 0, 1, &device) >= 0 && device != null)
            {
                if (((delegate* unmanaged<void*, void*, int>)(*device)[5])(device, &id) >= 0 && id != null)
                {
                    answer = 14695981039346656037;
                    for (char* c = id; *c != 0; c++) answer = (answer ^ *c) * 1099511628211;
                    CoTaskMemFree(id);
                }
                ((delegate* unmanaged<void*, uint>)(*device)[2])(device);
            }
            ((delegate* unmanaged<void*, uint>)(*devices)[2])(devices);
        }
        if (counted) CoUninitialize();
        return answer;
    }

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern int CoInitializeEx(void* reserved, uint how);
    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern void CoUninitialize();
    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern int CoCreateInstance(Guid* type, void* outer, uint context, Guid* face, void* made);
    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern void CoTaskMemFree(void* memory);
}
