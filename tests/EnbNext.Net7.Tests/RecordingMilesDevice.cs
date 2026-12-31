using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>A Miles library that writes down each call (name and arguments, 0-terminated texts as text) and answers what the test
/// put in <see cref="Answers"/>: under the function's name, and under "name.argument" for a value it fills in.</summary>
internal sealed unsafe class RecordingMilesDevice : IEnbMilesDevice
{
    public readonly List<string> Calls = [];
    public readonly Dictionary<string, nint> Answers = [];
    /// <summary>The user values of the samples of both kinds, as the calls set them; an answer the test put in comes first.</summary>
    public readonly Dictionary<(nint, uint), nint> UserData = [];
    /// <summary>Off for the allocation tests: then a call only answers.</summary>
    public bool Recording = true;
    /// <summary>How often AIL_background was asked, and what a test does there (on the asking thread).</summary>
    public int BackgroundCalls;
    public Action? OnBackground;

    /// <summary>What AIL_WAV_info fills in.</summary>
    public EnbMilesSoundInfo? Info { get; set; }

    public string[] Take()
    {
        string[] calls = [.. Calls];
        Calls.Clear();
        return calls;
    }

    private nint Answer(string name) => Answers.TryGetValue(name, out nint value) ? value : 0;
    private static string Text(byte* text) => text == null ? "null" : System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)text)!;

    public int AIL_startup()
    {
        if (Recording) Calls.Add("AIL_startup()");
        return (int)Answer("AIL_startup");
    }
    public void AIL_shutdown()
    {
        if (Recording) Calls.Add("AIL_shutdown()");
    }
    public int AIL_set_preference(uint number, int value)
    {
        if (Recording) Calls.Add($"AIL_set_preference({number}, {value})");
        return (int)Answer("AIL_set_preference");
    }
    public byte* AIL_last_error()
    {
        if (Recording) Calls.Add("AIL_last_error()");
        return (byte*)Answer("AIL_last_error");
    }
    public void AIL_lock()
    {
        if (Recording) Calls.Add("AIL_lock()");
    }
    public void AIL_unlock()
    {
        if (Recording) Calls.Add("AIL_unlock()");
    }
    public void AIL_lock_mutex()
    {
        if (Recording) Calls.Add("AIL_lock_mutex()");
    }
    public void AIL_unlock_mutex()
    {
        if (Recording) Calls.Add("AIL_unlock_mutex()");
    }
    public int AIL_background()
    {
        if (Recording) Calls.Add("AIL_background()");
        Interlocked.Increment(ref BackgroundCalls);
        OnBackground?.Invoke();
        return (int)Answer("AIL_background");
    }
    public void AIL_serve()
    {
        if (Recording) Calls.Add("AIL_serve()");
    }
    public void AIL_stop_timer(nint timer)
    {
        if (Recording) Calls.Add($"AIL_stop_timer({timer})");
    }
    public void AIL_release_timer_handle(nint timer)
    {
        if (Recording) Calls.Add($"AIL_release_timer_handle({timer})");
    }
    public void AIL_set_file_callbacks(delegate*<byte*, nint*, uint> open, delegate*<nint, void> close, delegate*<nint, int, uint, int> seek, delegate*<nint, void*, uint, uint> read)
    {
        if (Recording) Calls.Add($"AIL_set_file_callbacks({(nint)open}, {(nint)close}, {(nint)seek}, {(nint)read})");
    }
    public int AIL_WAV_info(void* data, EnbMilesSoundInfo* info)
    {
        if (Recording) Calls.Add($"AIL_WAV_info({(nint)data})");
        if (Info is { } known) *info = known;
        return (int)Answer("AIL_WAV_info");
    }
    public int AIL_waveOutOpen(nint* driver, nint* waveOut, int deviceId, EnbMilesWaveFormat* format)
    {
        if (Recording) Calls.Add($"AIL_waveOutOpen({deviceId})");
        if (driver != null) *driver = (nint)Answer("AIL_waveOutOpen.driver");
        if (waveOut != null) *waveOut = (nint)Answer("AIL_waveOutOpen.waveOut");
        if (format != null) Rates.Add(format->SamplesPerSecond);
        if (DriverOpens.TryDequeue(out int opened)) return opened;
        return (int)Answer("AIL_waveOutOpen");
    }
    public void AIL_waveOutClose(nint driver)
    {
        if (Recording) Calls.Add($"AIL_waveOutClose({driver})");
    }
    public nint AIL_allocate_sample_handle(nint driver)
    {
        if (Recording) Calls.Add($"AIL_allocate_sample_handle({driver})");
        if (Samples > 0) return _samplesGiven < Samples ? 101 + _samplesGiven++ : 0;
        return Answer("AIL_allocate_sample_handle");
    }
    public void AIL_release_sample_handle(nint sample)
    {
        if (Recording) Calls.Add($"AIL_release_sample_handle({sample})");
        if (_samplesGiven > 0) _samplesGiven--;
    }
    public void AIL_init_sample(nint sample)
    {
        if (Recording) Calls.Add($"AIL_init_sample({sample})");
    }
    public int AIL_set_named_sample_file(nint sample, byte* fileType, void* file, int fileSize, int block)
    {
        if (Recording) Calls.Add($"AIL_set_named_sample_file({sample}, {Text(fileType)}, {(nint)file}, {fileSize}, {block})");
        return (int)Answer("AIL_set_named_sample_file");
    }
    public void AIL_start_sample(nint sample)
    {
        if (Recording) Calls.Add($"AIL_start_sample({sample})");
    }
    public void AIL_stop_sample(nint sample)
    {
        if (Recording) Calls.Add($"AIL_stop_sample({sample})");
    }
    public void AIL_resume_sample(nint sample)
    {
        if (Recording) Calls.Add($"AIL_resume_sample({sample})");
    }
    public void AIL_end_sample(nint sample)
    {
        if (Recording) Calls.Add($"AIL_end_sample({sample})");
        if (sample != 0 && sample == EndThrows) throw new IOException("The sample does not end.");
    }
    public void AIL_set_sample_pan(nint sample, int pan)
    {
        if (Recording) Calls.Add($"AIL_set_sample_pan({sample}, {pan})");
    }
    public int AIL_sample_pan(nint sample)
    {
        if (Recording) Calls.Add($"AIL_sample_pan({sample})");
        return (int)Answer("AIL_sample_pan");
    }
    public void AIL_set_sample_volume(nint sample, int volume)
    {
        if (Recording) Calls.Add($"AIL_set_sample_volume({sample}, {volume})");
    }
    public int AIL_sample_volume(nint sample)
    {
        if (Recording) Calls.Add($"AIL_sample_volume({sample})");
        return (int)Answer("AIL_sample_volume");
    }
    public void AIL_set_sample_loop_count(nint sample, int count)
    {
        if (Recording) Calls.Add($"AIL_set_sample_loop_count({sample}, {count})");
    }
    public int AIL_sample_loop_count(nint sample)
    {
        if (Recording) Calls.Add($"AIL_sample_loop_count({sample})");
        return (int)Answer("AIL_sample_loop_count");
    }
    public void AIL_set_sample_ms_position(nint sample, int milliseconds)
    {
        if (Recording) Calls.Add($"AIL_set_sample_ms_position({sample}, {milliseconds})");
    }
    public void AIL_sample_ms_position(nint sample, int* total, int* current)
    {
        if (Recording) Calls.Add($"AIL_sample_ms_position({sample})");
        if (total != null) *total = (int)Answer("AIL_sample_ms_position.total");
        if (current != null) *current = (int)Answer("AIL_sample_ms_position.current");
    }
    public void AIL_set_sample_user_data(nint sample, uint index, nint value)
    {
        if (Recording) Calls.Add($"AIL_set_sample_user_data({sample}, {index}, {value})");
        UserData[(sample, index)] = value;
    }
    /// <summary>The 3D providers it lists: id, name (kept by the test), what the opening answers.</summary>
    public readonly List<(nint Id, nint Name, int Open)> Providers = [];
    /// <summary>What the next openings of the driver answer (then Answers again), and the rates asked for.</summary>
    public readonly Queue<int> DriverOpens = [];
    public readonly List<uint> Rates = [];
    /// <summary>Ending this sample throws.</summary>
    public nint EndThrows;
    /// <summary>So many 2D samples, 101 and on; each 3D provider has 3, 201 and on.</summary>
    public int Samples;
    private int _samplesGiven, _samples3DGiven;

    public nint AIL_sample_user_data(nint sample, uint index)
    {
        if (Recording) Calls.Add($"AIL_sample_user_data({sample}, {index})");
        return (Answers.TryGetValue("AIL_sample_user_data", out nint value) ? value : UserData.GetValueOrDefault((sample, index)));
    }
    public void AIL_set_sample_playback_rate(nint sample, int rate)
    {
        if (Recording) Calls.Add($"AIL_set_sample_playback_rate({sample}, {rate})");
    }
    public int AIL_sample_playback_rate(nint sample)
    {
        if (Recording) Calls.Add($"AIL_sample_playback_rate({sample})");
        return (int)Answer("AIL_sample_playback_rate");
    }
    public int AIL_enumerate_filters(nint* next, nint* provider, byte** name)
    {
        if (Recording) Calls.Add("AIL_enumerate_filters()");
        if (next != null) *next = (nint)Answer("AIL_enumerate_filters.next");
        if (provider != null) *provider = (nint)Answer("AIL_enumerate_filters.provider");
        if (name != null) *name = (byte*)Answer("AIL_enumerate_filters.name");
        return (int)Answer("AIL_enumerate_filters");
    }
    public nint AIL_set_sample_processor(nint sample, int stage, nint provider)
    {
        if (Recording) Calls.Add($"AIL_set_sample_processor({sample}, {stage}, {provider})");
        return Answer("AIL_set_sample_processor");
    }
    public void AIL_set_filter_sample_preference(nint sample, byte* name, void* value)
    {
        if (Recording) Calls.Add($"AIL_set_filter_sample_preference({sample}, {Text(name)}, {(nint)value})");
    }
    public nint AIL_open_stream_by_sample(nint driver, nint sample, byte* fileName, int streamMemory)
    {
        if (Recording) Calls.Add($"AIL_open_stream_by_sample({driver}, {sample}, {Text(fileName)}, {streamMemory})");
        return Answer("AIL_open_stream_by_sample");
    }
    public void AIL_close_stream(nint stream)
    {
        if (Recording) Calls.Add($"AIL_close_stream({stream})");
    }
    public void AIL_start_stream(nint stream)
    {
        if (Recording) Calls.Add($"AIL_start_stream({stream})");
    }
    public void AIL_pause_stream(nint stream, int onOff)
    {
        if (Recording) Calls.Add($"AIL_pause_stream({stream}, {onOff})");
    }
    public void AIL_set_stream_pan(nint stream, int pan)
    {
        if (Recording) Calls.Add($"AIL_set_stream_pan({stream}, {pan})");
    }
    public int AIL_stream_pan(nint stream)
    {
        if (Recording) Calls.Add($"AIL_stream_pan({stream})");
        return (int)Answer("AIL_stream_pan");
    }
    public void AIL_set_stream_volume(nint stream, int volume)
    {
        if (Recording) Calls.Add($"AIL_set_stream_volume({stream}, {volume})");
    }
    public int AIL_stream_volume(nint stream)
    {
        if (Recording) Calls.Add($"AIL_stream_volume({stream})");
        return (int)Answer("AIL_stream_volume");
    }
    public void AIL_set_stream_loop_block(nint stream, int start, int end)
    {
        if (Recording) Calls.Add($"AIL_set_stream_loop_block({stream}, {start}, {end})");
    }
    public void AIL_set_stream_loop_count(nint stream, int count)
    {
        if (Recording) Calls.Add($"AIL_set_stream_loop_count({stream}, {count})");
    }
    public int AIL_stream_loop_count(nint stream)
    {
        if (Recording) Calls.Add($"AIL_stream_loop_count({stream})");
        return (int)Answer("AIL_stream_loop_count");
    }
    public void AIL_set_stream_ms_position(nint stream, int milliseconds)
    {
        if (Recording) Calls.Add($"AIL_set_stream_ms_position({stream}, {milliseconds})");
    }
    public void AIL_stream_ms_position(nint stream, int* total, int* current)
    {
        if (Recording) Calls.Add($"AIL_stream_ms_position({stream})");
        if (total != null) *total = (int)Answer("AIL_stream_ms_position.total");
        if (current != null) *current = (int)Answer("AIL_stream_ms_position.current");
    }
    public void AIL_set_stream_playback_rate(nint stream, int rate)
    {
        if (Recording) Calls.Add($"AIL_set_stream_playback_rate({stream}, {rate})");
    }
    public int AIL_stream_playback_rate(nint stream)
    {
        if (Recording) Calls.Add($"AIL_stream_playback_rate({stream})");
        return (int)Answer("AIL_stream_playback_rate");
    }
    public int AIL_enumerate_3D_providers(nint* next, nint* provider, byte** name)
    {
        if (Recording) Calls.Add("AIL_enumerate_3D_providers()");
        if (Providers.Count > 0)
        {
            if (*next >= Providers.Count) return 0;
            *provider = Providers[(int)*next].Id;
            *name = (byte*)Providers[(int)*next].Name;
            ++*next;
            return 1;
        }
        if (next != null) *next = (nint)Answer("AIL_enumerate_3D_providers.next");
        if (provider != null) *provider = (nint)Answer("AIL_enumerate_3D_providers.provider");
        if (name != null) *name = (byte*)Answer("AIL_enumerate_3D_providers.name");
        return (int)Answer("AIL_enumerate_3D_providers");
    }
    public int AIL_open_3D_provider(nint provider)
    {
        if (Recording) Calls.Add($"AIL_open_3D_provider({provider})");
        foreach (var known in Providers) if (known.Id == provider) return known.Open;
        return (int)Answer("AIL_open_3D_provider");
    }
    public void AIL_close_3D_provider(nint provider)
    {
        if (Recording) Calls.Add($"AIL_close_3D_provider({provider})");
    }
    public void AIL_set_3D_speaker_type(nint provider, int type)
    {
        if (Recording) Calls.Add($"AIL_set_3D_speaker_type({provider}, {type})");
    }
    public nint AIL_open_3D_listener(nint provider)
    {
        if (Recording) Calls.Add($"AIL_open_3D_listener({provider})");
        return Answer("AIL_open_3D_listener");
    }
    public nint AIL_allocate_3D_sample_handle(nint provider)
    {
        if (Recording) Calls.Add($"AIL_allocate_3D_sample_handle({provider})");
        if (Providers.Count > 0) return _samples3DGiven < 3 ? 201 + _samples3DGiven++ : 0;
        return Answer("AIL_allocate_3D_sample_handle");
    }
    public void AIL_release_3D_sample_handle(nint sample)
    {
        if (Recording) Calls.Add($"AIL_release_3D_sample_handle({sample})");
        if (_samples3DGiven > 0) _samples3DGiven--;
    }
    public int AIL_set_3D_sample_file(nint sample, void* file)
    {
        if (Recording) Calls.Add($"AIL_set_3D_sample_file({sample}, {(nint)file})");
        return (int)Answer("AIL_set_3D_sample_file");
    }
    public void AIL_start_3D_sample(nint sample)
    {
        if (Recording) Calls.Add($"AIL_start_3D_sample({sample})");
    }
    public void AIL_stop_3D_sample(nint sample)
    {
        if (Recording) Calls.Add($"AIL_stop_3D_sample({sample})");
    }
    public void AIL_resume_3D_sample(nint sample)
    {
        if (Recording) Calls.Add($"AIL_resume_3D_sample({sample})");
    }
    public void AIL_end_3D_sample(nint sample)
    {
        if (Recording) Calls.Add($"AIL_end_3D_sample({sample})");
    }
    public void AIL_set_3D_sample_volume(nint sample, int volume)
    {
        if (Recording) Calls.Add($"AIL_set_3D_sample_volume({sample}, {volume})");
    }
    public int AIL_3D_sample_volume(nint sample)
    {
        if (Recording) Calls.Add($"AIL_3D_sample_volume({sample})");
        return (int)Answer("AIL_3D_sample_volume");
    }
    public void AIL_set_3D_sample_loop_count(nint sample, uint count)
    {
        if (Recording) Calls.Add($"AIL_set_3D_sample_loop_count({sample}, {count})");
    }
    public uint AIL_3D_sample_loop_count(nint sample)
    {
        if (Recording) Calls.Add($"AIL_3D_sample_loop_count({sample})");
        return (uint)Answer("AIL_3D_sample_loop_count");
    }
    public void AIL_set_3D_sample_offset(nint sample, uint offset)
    {
        if (Recording) Calls.Add($"AIL_set_3D_sample_offset({sample}, {offset})");
    }
    public uint AIL_3D_sample_offset(nint sample)
    {
        if (Recording) Calls.Add($"AIL_3D_sample_offset({sample})");
        return (uint)Answer("AIL_3D_sample_offset");
    }
    public uint AIL_3D_sample_length(nint sample)
    {
        if (Recording) Calls.Add($"AIL_3D_sample_length({sample})");
        return (uint)Answer("AIL_3D_sample_length");
    }
    public void AIL_set_3D_sample_playback_rate(nint sample, int rate)
    {
        if (Recording) Calls.Add($"AIL_set_3D_sample_playback_rate({sample}, {rate})");
    }
    public int AIL_3D_sample_playback_rate(nint sample)
    {
        if (Recording) Calls.Add($"AIL_3D_sample_playback_rate({sample})");
        return (int)Answer("AIL_3D_sample_playback_rate");
    }
    public void AIL_set_3D_user_data(nint positionObject, uint index, nint value)
    {
        if (Recording) Calls.Add($"AIL_set_3D_user_data({positionObject}, {index}, {value})");
        UserData[(positionObject, index)] = value;
    }
    public nint AIL_3D_user_data(nint positionObject, uint index)
    {
        if (Recording) Calls.Add($"AIL_3D_user_data({positionObject}, {index})");
        return (Answers.TryGetValue("AIL_3D_user_data", out nint value) ? value : UserData.GetValueOrDefault((positionObject, index)));
    }
    public void AIL_set_3D_sample_distances(nint sample, float maximum, float minimum)
    {
        if (Recording) Calls.Add($"AIL_set_3D_sample_distances({sample}, {maximum:R}, {minimum:R})");
    }
    public void AIL_set_3D_sample_effects_level(nint sample, float level)
    {
        if (Recording) Calls.Add($"AIL_set_3D_sample_effects_level({sample}, {level:R})");
    }
    public void AIL_set_3D_position(nint positionObject, float x, float y, float z)
    {
        if (Recording) Calls.Add($"AIL_set_3D_position({positionObject}, {x:R}, {y:R}, {z:R})");
    }
    public void AIL_set_3D_orientation(nint positionObject, float faceX, float faceY, float faceZ, float upX, float upY, float upZ)
    {
        if (Recording) Calls.Add($"AIL_set_3D_orientation({positionObject}, {faceX:R}, {faceY:R}, {faceZ:R}, {upX:R}, {upY:R}, {upZ:R})");
    }
}
