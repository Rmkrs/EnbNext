namespace EnbNext.Engine;

/// <summary>AILSOUNDINFO, what AIL_WAV_info fills in: 9 fields, in this order (SoundBufferClass 009FBE00 reads the first, the
/// fourth, the fifth and the sixth).</summary>
public unsafe struct EnbMilesSoundInfo
{
    /// <summary>The WAVE format tag: 1 PCM, 0x11 IMA ADPCM, 0x55 MP3.</summary>
    public int Format;
    public void* DataPointer;
    public uint DataLength;
    public uint Rate;
    public int Bits;
    public int Channels;
    public uint Samples;
    public uint BlockSize;
    public void* InitialPointer;
}

/// <summary>The PCM format AIL_waveOutOpen gets (WAVEFORMATEX's first fields; 009EF140 fills it).</summary>
public struct EnbMilesWaveFormat
{
    public ushort FormatTag, Channels;
    public uint SamplesPerSecond, AverageBytesPerSecond;
    public ushort BlockAlign, BitsPerSample;
}

/// <summary>The boundary to the Miles Sound System: the 81 AIL_* functions client.exe imports from mss32.dll (import table
/// 00C444AC .. 00C445EC), one member each, with retail's arguments in retail's order. Everything above it is retail's own
/// code; what is behind it is the host's. A handle or a user value that is a pointer in retail is pointer-sized here.
/// Miles answers 0 for "no handle"; the handle classes keep -1 until they have one.</summary>
public unsafe interface IEnbMilesDevice
{
    // The library.
    int AIL_startup();
    void AIL_shutdown();
    int AIL_set_preference(uint number, int value);
    /// <summary>A 0-terminated text the library keeps.</summary>
    byte* AIL_last_error();
    void AIL_lock();
    void AIL_unlock();
    void AIL_lock_mutex();
    void AIL_unlock_mutex();
    /// <summary>1 while the calling thread runs inside Miles' own timer.</summary>
    int AIL_background();
    void AIL_serve();
    void AIL_stop_timer(nint timer);
    void AIL_release_timer_handle(nint timer);
    /// <summary>open(name, handle) 009F40B0 answers 0 when there is no such file, close(handle) 009F4100, seek(handle, offset, origin),
    /// read(handle, buffer, bytes).</summary>
    void AIL_set_file_callbacks(delegate*<byte*, nint*, uint> open, delegate*<nint, void> close,
        delegate*<nint, int, uint, int> seek, delegate*<nint, void*, uint, uint> read);
    int AIL_WAV_info(void* data, EnbMilesSoundInfo* info);

    // The 2D driver and its samples.
    int AIL_waveOutOpen(nint* driver, nint* waveOut, int deviceId, EnbMilesWaveFormat* format);
    void AIL_waveOutClose(nint driver);
    nint AIL_allocate_sample_handle(nint driver);
    void AIL_release_sample_handle(nint sample);
    void AIL_init_sample(nint sample);
    int AIL_set_named_sample_file(nint sample, byte* fileType, void* file, int fileSize, int block);
    void AIL_start_sample(nint sample);
    void AIL_stop_sample(nint sample);
    void AIL_resume_sample(nint sample);
    void AIL_end_sample(nint sample);
    void AIL_set_sample_pan(nint sample, int pan);
    int AIL_sample_pan(nint sample);
    void AIL_set_sample_volume(nint sample, int volume);
    int AIL_sample_volume(nint sample);
    void AIL_set_sample_loop_count(nint sample, int count);
    int AIL_sample_loop_count(nint sample);
    void AIL_set_sample_ms_position(nint sample, int milliseconds);
    void AIL_sample_ms_position(nint sample, int* total, int* current);
    void AIL_set_sample_user_data(nint sample, uint index, nint value);
    nint AIL_sample_user_data(nint sample, uint index);
    void AIL_set_sample_playback_rate(nint sample, int rate);
    int AIL_sample_playback_rate(nint sample);

    // Filters.
    int AIL_enumerate_filters(nint* next, nint* provider, byte** name);
    nint AIL_set_sample_processor(nint sample, int stage, nint provider);
    void AIL_set_filter_sample_preference(nint sample, byte* name, void* value);

    // Streams.
    nint AIL_open_stream_by_sample(nint driver, nint sample, byte* fileName, int streamMemory);
    void AIL_close_stream(nint stream);
    void AIL_start_stream(nint stream);
    void AIL_pause_stream(nint stream, int onOff);
    void AIL_set_stream_pan(nint stream, int pan);
    int AIL_stream_pan(nint stream);
    void AIL_set_stream_volume(nint stream, int volume);
    int AIL_stream_volume(nint stream);
    void AIL_set_stream_loop_block(nint stream, int start, int end);
    void AIL_set_stream_loop_count(nint stream, int count);
    int AIL_stream_loop_count(nint stream);
    void AIL_set_stream_ms_position(nint stream, int milliseconds);
    void AIL_stream_ms_position(nint stream, int* total, int* current);
    void AIL_set_stream_playback_rate(nint stream, int rate);
    int AIL_stream_playback_rate(nint stream);

    // The 3D providers, the listener and the 3D samples.
    int AIL_enumerate_3D_providers(nint* next, nint* provider, byte** name);
    int AIL_open_3D_provider(nint provider);
    void AIL_close_3D_provider(nint provider);
    void AIL_set_3D_speaker_type(nint provider, int type);
    nint AIL_open_3D_listener(nint provider);
    nint AIL_allocate_3D_sample_handle(nint provider);
    void AIL_release_3D_sample_handle(nint sample);
    int AIL_set_3D_sample_file(nint sample, void* file);
    void AIL_start_3D_sample(nint sample);
    void AIL_stop_3D_sample(nint sample);
    void AIL_resume_3D_sample(nint sample);
    void AIL_end_3D_sample(nint sample);
    void AIL_set_3D_sample_volume(nint sample, int volume);
    int AIL_3D_sample_volume(nint sample);
    void AIL_set_3D_sample_loop_count(nint sample, uint count);
    uint AIL_3D_sample_loop_count(nint sample);
    void AIL_set_3D_sample_offset(nint sample, uint offset);
    uint AIL_3D_sample_offset(nint sample);
    uint AIL_3D_sample_length(nint sample);
    void AIL_set_3D_sample_playback_rate(nint sample, int rate);
    int AIL_3D_sample_playback_rate(nint sample);
    void AIL_set_3D_user_data(nint positionObject, uint index, nint value);
    nint AIL_3D_user_data(nint positionObject, uint index);
    void AIL_set_3D_sample_distances(nint sample, float maximum, float minimum);
    void AIL_set_3D_sample_effects_level(nint sample, float level);
    void AIL_set_3D_position(nint positionObject, float x, float y, float z);
    void AIL_set_3D_orientation(nint positionObject, float faceX, float faceY, float faceZ, float upX, float upY, float upZ);
}

/// <summary>The Miles library of the process, as mss32.dll is in retail: the host sets it before 009EE9B0 calls
/// AIL_startup.</summary>
public static class EnbMiles
{
    public static IEnbMilesDevice Device = null!;
}
