using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>The 26 slots of the handle classes' vtables 00B1686C, 00B1634C, 00B165B8 and 00B16620, in retail's order.</summary>
public unsafe struct EnbSoundHandleClassVt
{
    /// <summary>vt+0.</summary>
    public delegate*<EnbSoundHandleClass*, byte, void*> ScalarDeletingDestructor;
    /// <summary>vt+4: this object when it is the 3D one, else null.</summary>
    public delegate*<EnbSoundHandleClass*, EnbSound3DHandleClass*> As3DHandle;
    /// <summary>vt+8.</summary>
    public delegate*<EnbSoundHandleClass*, EnbSound2DHandleClass*> As2DHandle;
    /// <summary>vt+0xC.</summary>
    public delegate*<EnbSoundHandleClass*, EnbSoundStreamHandleClass*> AsStreamHandle;
    /// <summary>vt+0x10: null in every class.</summary>
    public delegate*<EnbSoundHandleClass*, void*> Slot10;
    /// <summary>vt+0x14: the H3DSAMPLE, or 0.</summary>
    public delegate*<EnbSoundHandleClass*, nint> Get3DSample;
    /// <summary>vt+0x18: the HSAMPLE, or 0.</summary>
    public delegate*<EnbSoundHandleClass*, nint> GetSample;
    /// <summary>vt+0x1C: the HSTREAM, or 0.</summary>
    public delegate*<EnbSoundHandleClass*, nint> GetStream;
    /// <summary>vt+0x20.</summary>
    public delegate*<EnbSoundHandleClass*, nint, void> SetMilesHandle;
    /// <summary>vt+0x24.</summary>
    public delegate*<EnbSoundHandleClass*, EnbSoundBufferClass*, void> Initialize;
    /// <summary>vt+0x28.</summary>
    public delegate*<EnbSoundHandleClass*, void> StartSample;
    /// <summary>vt+0x2C.</summary>
    public delegate*<EnbSoundHandleClass*, void> StopSample;
    /// <summary>vt+0x30.</summary>
    public delegate*<EnbSoundHandleClass*, void> ResumeSample;
    /// <summary>vt+0x34.</summary>
    public delegate*<EnbSoundHandleClass*, void> EndSample;
    /// <summary>vt+0x38.</summary>
    public delegate*<EnbSoundHandleClass*, int, void> SetSamplePan;
    /// <summary>vt+0x3C.</summary>
    public delegate*<EnbSoundHandleClass*, int> GetSamplePan;
    /// <summary>vt+0x40.</summary>
    public delegate*<EnbSoundHandleClass*, int, void> SetSampleVolume;
    /// <summary>vt+0x44.</summary>
    public delegate*<EnbSoundHandleClass*, int> GetSampleVolume;
    /// <summary>vt+0x48.</summary>
    public delegate*<EnbSoundHandleClass*, int, void> SetSampleLoopCount;
    /// <summary>vt+0x4C.</summary>
    public delegate*<EnbSoundHandleClass*, int> GetSampleLoopCount;
    /// <summary>vt+0x50.</summary>
    public delegate*<EnbSoundHandleClass*, uint, void> SetSampleMsPosition;
    /// <summary>vt+0x54(total, current).</summary>
    public delegate*<EnbSoundHandleClass*, int*, int*, void> GetSampleMsPosition;
    /// <summary>vt+0x58.</summary>
    public delegate*<EnbSoundHandleClass*, uint, nint, void> SetSampleUserData;
    /// <summary>vt+0x5C.</summary>
    public delegate*<EnbSoundHandleClass*, uint, nint> GetSampleUserData;
    /// <summary>vt+0x60.</summary>
    public delegate*<EnbSoundHandleClass*, int> GetSamplePlaybackRate;
    /// <summary>vt+0x64.</summary>
    public delegate*<EnbSoundHandleClass*, int, void> SetSamplePlaybackRate;
}

/// <summary>SoundHandleClass 00A03960 (vtable 00B1686C, on the retail heap): what a sound plays through. It keeps the
/// buffer; the derived ones keep the Miles handle, -1 while they have none.</summary>
public unsafe struct EnbSoundHandleClass
{
    /// <summary>+0x00.</summary>
    public EnbSoundHandleClassVt* Vt;
    /// <summary>+0x04: counted.</summary>
    public EnbSoundBufferClass* Buffer;

    private static readonly EnbSoundHandleClassVt* s_table = MakeTable();

    private static EnbSoundHandleClassVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbSoundHandleClassVt>(typeof(EnbSoundHandleClass));
        FillBase(t);
        return t;
    }

    /// <summary>The slots as 00B1686C has them; a derived table starts from it. 009CCD10 (XOR EAX, EAX; RET) stands in every
    /// slot the base leaves to its derived classes.</summary>
    internal static void FillBase(EnbSoundHandleClassVt* t)
    {
        t->ScalarDeletingDestructor = &Delete;
        t->As3DHandle = &No3D;
        t->As2DHandle = &No2D;
        t->AsStreamHandle = &NoStream;
        t->Slot10 = &NoSlot10;
        t->Get3DSample = &NoHandle;
        t->GetSample = &NoHandle;
        t->GetStream = &NoHandle;
        t->SetMilesHandle = &Zero;
        t->Initialize = &SetBuffer;
        t->StartSample = &Zero;
        t->StopSample = &Zero;
        t->ResumeSample = &Zero;
        t->EndSample = &Zero;
        t->SetSamplePan = &Zero;
        t->GetSamplePan = &ZeroAnswer;
        t->SetSampleVolume = &Zero;
        t->GetSampleVolume = &ZeroAnswer;
        t->SetSampleLoopCount = &Zero;
        t->GetSampleLoopCount = &ZeroAnswer;
        t->SetSampleMsPosition = &Zero;
        t->GetSampleMsPosition = &Zero;
        t->SetSampleUserData = &Zero;
        t->GetSampleUserData = &ZeroUserData;
        t->GetSamplePlaybackRate = &ZeroAnswer;
        t->SetSamplePlaybackRate = &Zero;
    }

    /// <summary>00A03960.</summary>
    public static EnbSoundHandleClass* Construct(EnbSoundHandleClass* self)
    {
        self->Buffer = null;
        self->Vt = s_table;
        return self;
    }

    /// <summary>00A039B0, the destructor: the buffer's reference goes 2000 ms later (009FB8D0), as Miles may still mix
    /// it.</summary>
    public static void Destruct(EnbSoundHandleClass* self)
    {
        self->Vt = s_table;
        if (self->Buffer != null)
        {
            EnbSoundDelayedRelease.Release(&self->Buffer->Counted, 2000);
            self->Buffer = null;
        }
    }

    /// <summary>00A03970; 00A028F0, 00A02F70 and 00A03250 differ in the table they write first, which the base then
    /// replaces.</summary>
    internal static void* Delete(EnbSoundHandleClass* self, byte flags)
    {
        Destruct(self);
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    /// <summary>00A039E0 (the base's vt+0x24): the new buffer counted first, then the old one released.</summary>
    internal static void SetBuffer(EnbSoundHandleClass* self, EnbSoundBufferClass* buffer)
    {
        if (buffer != null) EnbHeapRefCountClass.AddRef(&buffer->Counted);
        EnbSoundBufferClass* old = self->Buffer;
        if (old != null) EnbHeapRefCountClass.ReleaseRef(&old->Counted);
        self->Buffer = buffer;
    }

    private static EnbSound3DHandleClass* No3D(EnbSoundHandleClass* self) => null;           // 00A02F30
    private static EnbSound2DHandleClass* No2D(EnbSoundHandleClass* self) => null;           // 00A02880
    private static EnbSoundStreamHandleClass* NoStream(EnbSoundHandleClass* self) => null;   // 00A02890
    private static void* NoSlot10(EnbSoundHandleClass* self) => null;                        // 00A028A0
    private static nint NoHandle(EnbSoundHandleClass* self) => 0;                            // 00A02F40, 00A028B0, 00A028C0
    private static void Zero(EnbSoundHandleClass* self) { }
    private static void Zero(EnbSoundHandleClass* self, nint a) { }
    private static void Zero(EnbSoundHandleClass* self, int a) { }
    private static void Zero(EnbSoundHandleClass* self, uint a) { }
    private static void Zero(EnbSoundHandleClass* self, uint a, nint b) { }
    private static void Zero(EnbSoundHandleClass* self, int* a, int* b) { }
    private static int ZeroAnswer(EnbSoundHandleClass* self) => 0;
    private static nint ZeroUserData(EnbSoundHandleClass* self, uint a) => 0;
}

/// <summary>Sound3DHandleClass 00A02860 (vtable 00B1634C): an H3DSAMPLE. Miles gives a 3D sample's place in bytes; this
/// class turns it into milliseconds with the buffer's bits and rate (one channel).</summary>
public unsafe struct EnbSound3DHandleClass
{
    public EnbSoundHandleClass Base;
    /// <summary>+0x08.</summary>
    public nint Sample;

    private static readonly EnbSoundHandleClassVt* s_table = MakeTable();

    private static EnbSoundHandleClassVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbSoundHandleClassVt>(typeof(EnbSound3DHandleClass));
        EnbSoundHandleClass.FillBase(t);
        t->As3DHandle = &This;
        t->Get3DSample = &GetHandle;
        t->SetMilesHandle = &SetHandle;
        t->Initialize = &Initialize;
        t->StartSample = &Start;
        t->StopSample = &Stop;
        t->ResumeSample = &Resume;
        t->EndSample = &End;
        t->SetSamplePan = &SetPan;
        t->GetSamplePan = &GetPan;
        t->SetSampleVolume = &SetVolume;
        t->GetSampleVolume = &GetVolume;
        t->SetSampleLoopCount = &SetLoopCount;
        t->GetSampleLoopCount = &GetLoopCount;
        t->SetSampleMsPosition = &SetMsPosition;
        t->GetSampleMsPosition = &GetMsPosition;
        t->SetSampleUserData = &SetUserData;
        t->GetSampleUserData = &GetUserData;
        t->GetSamplePlaybackRate = &GetPlaybackRate;
        t->SetSamplePlaybackRate = &SetPlaybackRate;
        return t;
    }

    /// <summary>00A02860.</summary>
    public static EnbSound3DHandleClass* Construct(EnbSound3DHandleClass* self)
    {
        EnbSoundHandleClass.Construct(&self->Base);
        self->Sample = -1;
        self->Base.Vt = s_table;
        return self;
    }

    private static nint Of(EnbSoundHandleClass* self) => ((EnbSound3DHandleClass*)self)->Sample;

    /// <summary>00A028D0.</summary>
    private static EnbSound3DHandleClass* This(EnbSoundHandleClass* self) => (EnbSound3DHandleClass*)self;
    /// <summary>00A028E0.</summary>
    private static nint GetHandle(EnbSoundHandleClass* self) => Of(self);
    /// <summary>00A02C20.</summary>
    private static void SetHandle(EnbSoundHandleClass* self, nint handle) => ((EnbSound3DHandleClass*)self)->Sample = handle;

    /// <summary>00A02930 "Sound3DHandleClass::Initialize": the buffer kept; with a handle and a buffer its bytes given to
    /// Miles, then vt+0x54 asked into two locals nothing reads.</summary>
    private static void Initialize(EnbSoundHandleClass* self, EnbSoundBufferClass* buffer)
    {
        EnbSoundHandleClass.SetBuffer(self, buffer);
        if (Of(self) == -1) return;
        EnbSoundBufferClass* kept = self->Buffer;
        if (kept == null) return;
        EnbMiles.Device.AIL_set_3D_sample_file(Of(self), kept->Vt->GetRawBuffer(kept));
        int total = 0, current = 0;
        self->Vt->GetSampleMsPosition(self, &total, &current);
    }

    /// <summary>00A029B0.</summary>
    private static void Start(EnbSoundHandleClass* self) { if (Of(self) != -1) EnbMiles.Device.AIL_start_3D_sample(Of(self)); }
    /// <summary>00A029C0.</summary>
    private static void Stop(EnbSoundHandleClass* self) { if (Of(self) != -1) EnbMiles.Device.AIL_stop_3D_sample(Of(self)); }
    /// <summary>00A029D0.</summary>
    private static void Resume(EnbSoundHandleClass* self) { if (Of(self) != -1) EnbMiles.Device.AIL_resume_3D_sample(Of(self)); }
    /// <summary>00A029E0.</summary>
    private static void End(EnbSoundHandleClass* self) { if (Of(self) != -1) EnbMiles.Device.AIL_end_3D_sample(Of(self)); }
    /// <summary>00A029F0: a 3D sample has no pan.</summary>
    private static void SetPan(EnbSoundHandleClass* self, int pan) { }
    /// <summary>00A02A00: 0x40, the middle.</summary>
    private static int GetPan(EnbSoundHandleClass* self) => 0x40;
    /// <summary>00A02A10.</summary>
    private static void SetVolume(EnbSoundHandleClass* self, int volume) { if (Of(self) != -1) EnbMiles.Device.AIL_set_3D_sample_volume(Of(self), volume); }
    /// <summary>00A02A30.</summary>
    private static int GetVolume(EnbSoundHandleClass* self) => Of(self) != -1 ? EnbMiles.Device.AIL_3D_sample_volume(Of(self)) : 0;
    /// <summary>00A02A50.</summary>
    private static void SetLoopCount(EnbSoundHandleClass* self, int count) { if (Of(self) != -1) EnbMiles.Device.AIL_set_3D_sample_loop_count(Of(self), (uint)count); }
    /// <summary>00A02A70.</summary>
    private static int GetLoopCount(EnbSoundHandleClass* self) => Of(self) != -1 ? (int)EnbMiles.Device.AIL_3D_sample_loop_count(Of(self)) : 0;

    /// <summary>00A02A90: bytes = (bits * rate >> 3) * milliseconds / 1000, one more when odd.</summary>
    private static void SetMsPosition(EnbSoundHandleClass* self, uint milliseconds)
    {
        if (Of(self) == -1) return;
        EnbSoundBufferClass* buffer = self->Buffer;
        uint bits = buffer->Vt->GetBits(buffer);
        uint bytes = (bits * buffer->Vt->GetRate(buffer) >> 3) * milliseconds / 1000;
        EnbMiles.Device.AIL_set_3D_sample_offset(Of(self), bytes + (bytes & 1));
    }

    /// <summary>00A02AF0(total, current): the current one first; bytes * 1000 wraps at 32 bits as in retail.</summary>
    private static void GetMsPosition(EnbSoundHandleClass* self, int* total, int* current)
    {
        if (Of(self) == -1) return;
        if (current != null)
        {
            uint offset = EnbMiles.Device.AIL_3D_sample_offset(Of(self));
            *current = ToMilliseconds(self->Buffer, offset);
        }
        if (total != null)
        {
            uint length = EnbMiles.Device.AIL_3D_sample_length(Of(self));
            *total = ToMilliseconds(self->Buffer, length);
        }
    }

    private static int ToMilliseconds(EnbSoundBufferClass* buffer, uint bytes)
    {
        uint bits = buffer->Vt->GetBits(buffer);
        uint second = bits * buffer->Vt->GetRate(buffer) >> 3;
        return (int)(bytes * 1000 / second);
    }

    /// <summary>00A02BA0.</summary>
    private static void SetUserData(EnbSoundHandleClass* self, uint index, nint value) { if (Of(self) != -1) EnbMiles.Device.AIL_set_3D_user_data(Of(self), index, value); }
    /// <summary>00A02BC0.</summary>
    private static nint GetUserData(EnbSoundHandleClass* self, uint index) => Of(self) != -1 ? EnbMiles.Device.AIL_3D_user_data(Of(self), index) : 0;
    /// <summary>00A02BE0.</summary>
    private static int GetPlaybackRate(EnbSoundHandleClass* self) => Of(self) != -1 ? EnbMiles.Device.AIL_3D_sample_playback_rate(Of(self)) : 0;
    /// <summary>00A02C00.</summary>
    private static void SetPlaybackRate(EnbSoundHandleClass* self, int rate) { if (Of(self) != -1) EnbMiles.Device.AIL_set_3D_sample_playback_rate(Of(self), rate); }
}

/// <summary>Sound2DHandleClass 00A02F10 (vtable 00B165B8): an HSAMPLE.</summary>
public unsafe struct EnbSound2DHandleClass
{
    public EnbSoundHandleClass Base;
    /// <summary>+0x08.</summary>
    public nint Sample;

    private static readonly EnbSoundHandleClassVt* s_table = MakeTable();

    private static EnbSoundHandleClassVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbSoundHandleClassVt>(typeof(EnbSound2DHandleClass));
        EnbSoundHandleClass.FillBase(t);
        t->As2DHandle = &This;
        t->GetSample = &GetHandle;
        t->SetMilesHandle = &SetHandle;
        t->Initialize = &Initialize;
        t->StartSample = &Start;
        t->StopSample = &Stop;
        t->ResumeSample = &Resume;
        t->EndSample = &End;
        t->SetSamplePan = &SetPan;
        t->GetSamplePan = &GetPan;
        t->SetSampleVolume = &SetVolume;
        t->GetSampleVolume = &GetVolume;
        t->SetSampleLoopCount = &SetLoopCount;
        t->GetSampleLoopCount = &GetLoopCount;
        t->SetSampleMsPosition = &SetMsPosition;
        t->GetSampleMsPosition = &GetMsPosition;
        t->SetSampleUserData = &SetUserData;
        t->GetSampleUserData = &GetUserData;
        t->GetSamplePlaybackRate = &GetPlaybackRate;
        t->SetSamplePlaybackRate = &SetPlaybackRate;
        return t;
    }

    /// <summary>00A02F10.</summary>
    public static EnbSound2DHandleClass* Construct(EnbSound2DHandleClass* self)
    {
        EnbSoundHandleClass.Construct(&self->Base);
        self->Sample = -1;
        self->Base.Vt = s_table;
        return self;
    }

    private static nint Of(EnbSoundHandleClass* self) => ((EnbSound2DHandleClass*)self)->Sample;

    /// <summary>00A02F50.</summary>
    private static EnbSound2DHandleClass* This(EnbSoundHandleClass* self) => (EnbSound2DHandleClass*)self;
    /// <summary>00A02F60.</summary>
    private static nint GetHandle(EnbSoundHandleClass* self) => Of(self);
    /// <summary>00A031F0.</summary>
    private static void SetHandle(EnbSoundHandleClass* self, nint handle) => ((EnbSound2DHandleClass*)self)->Sample = handle;

    /// <summary>00A02FB0 "Sound2DHandleClass::Initialize": the buffer kept; with a handle the sample set back to Miles'
    /// defaults, and with a buffer its file given by name, bytes and size.</summary>
    private static void Initialize(EnbSoundHandleClass* self, EnbSoundBufferClass* buffer)
    {
        EnbSoundHandleClass.SetBuffer(self, buffer);
        if (Of(self) == -1) return;
        EnbMiles.Device.AIL_init_sample(Of(self));
        EnbSoundBufferClass* kept = self->Buffer;
        if (kept == null) return;
        uint length = kept->Vt->GetRawLength(kept);
        void* bytes = kept->Vt->GetRawBuffer(kept);
        byte* name = kept->Vt->GetFileName(kept);
        EnbMiles.Device.AIL_set_named_sample_file(Of(self), name, bytes, (int)length, 0);
    }

    /// <summary>00A03030.</summary>
    private static void Start(EnbSoundHandleClass* self) { if (Of(self) != -1) EnbMiles.Device.AIL_start_sample(Of(self)); }
    /// <summary>00A03040.</summary>
    private static void Stop(EnbSoundHandleClass* self) { if (Of(self) != -1) EnbMiles.Device.AIL_stop_sample(Of(self)); }
    /// <summary>00A03050.</summary>
    private static void Resume(EnbSoundHandleClass* self) { if (Of(self) != -1) EnbMiles.Device.AIL_resume_sample(Of(self)); }
    /// <summary>00A03060.</summary>
    private static void End(EnbSoundHandleClass* self) { if (Of(self) != -1) EnbMiles.Device.AIL_end_sample(Of(self)); }
    /// <summary>00A03070.</summary>
    private static void SetPan(EnbSoundHandleClass* self, int pan) { if (Of(self) != -1) EnbMiles.Device.AIL_set_sample_pan(Of(self), pan); }
    /// <summary>00A03090.</summary>
    private static int GetPan(EnbSoundHandleClass* self) => Of(self) != -1 ? EnbMiles.Device.AIL_sample_pan(Of(self)) : 0;
    /// <summary>00A030B0.</summary>
    private static void SetVolume(EnbSoundHandleClass* self, int volume) { if (Of(self) != -1) EnbMiles.Device.AIL_set_sample_volume(Of(self), volume); }
    /// <summary>00A030D0.</summary>
    private static int GetVolume(EnbSoundHandleClass* self) => Of(self) != -1 ? EnbMiles.Device.AIL_sample_volume(Of(self)) : 0;
    /// <summary>00A030F0.</summary>
    private static void SetLoopCount(EnbSoundHandleClass* self, int count) { if (Of(self) != -1) EnbMiles.Device.AIL_set_sample_loop_count(Of(self), count); }
    /// <summary>00A03110.</summary>
    private static int GetLoopCount(EnbSoundHandleClass* self) => Of(self) != -1 ? EnbMiles.Device.AIL_sample_loop_count(Of(self)) : 0;
    /// <summary>00A03130.</summary>
    private static void SetMsPosition(EnbSoundHandleClass* self, uint milliseconds) { if (Of(self) != -1) EnbMiles.Device.AIL_set_sample_ms_position(Of(self), (int)milliseconds); }
    /// <summary>00A03150.</summary>
    private static void GetMsPosition(EnbSoundHandleClass* self, int* total, int* current) { if (Of(self) != -1) EnbMiles.Device.AIL_sample_ms_position(Of(self), total, current); }
    /// <summary>00A03170.</summary>
    private static void SetUserData(EnbSoundHandleClass* self, uint index, nint value) { if (Of(self) != -1) EnbMiles.Device.AIL_set_sample_user_data(Of(self), index, value); }
    /// <summary>00A03190.</summary>
    private static nint GetUserData(EnbSoundHandleClass* self, uint index) => Of(self) != -1 ? EnbMiles.Device.AIL_sample_user_data(Of(self), index) : 0;
    /// <summary>00A031B0.</summary>
    private static int GetPlaybackRate(EnbSoundHandleClass* self) => Of(self) != -1 ? EnbMiles.Device.AIL_sample_playback_rate(Of(self)) : 0;
    /// <summary>00A031D0.</summary>
    private static void SetPlaybackRate(EnbSoundHandleClass* self, int rate) { if (Of(self) != -1) EnbMiles.Device.AIL_set_sample_playback_rate(Of(self), rate); }
}

/// <summary>SoundStreamHandleClass 00A03200 (vtable 00B16620): the HSAMPLE the engine handed out and the HSTREAM Miles opened
/// on it. The user data stay the sample's.</summary>
public unsafe struct EnbSoundStreamHandleClass
{
    public EnbSoundHandleClass Base;
    /// <summary>+0x08.</summary>
    public nint Sample;
    /// <summary>+0x0C: -1 before a stream is opened and after vt+0x34; 0 when Miles could not open the file.</summary>
    public nint Stream;

    private static readonly EnbSoundHandleClassVt* s_table = MakeTable();

    private static EnbSoundHandleClassVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbSoundHandleClassVt>(typeof(EnbSoundStreamHandleClass));
        EnbSoundHandleClass.FillBase(t);
        t->AsStreamHandle = &This;
        t->GetSample = &GetHandle;
        t->GetStream = &GetStreamHandle;
        t->SetMilesHandle = &SetHandle;
        t->Initialize = &Initialize;
        t->StartSample = &Start;
        t->StopSample = &Stop;
        t->ResumeSample = &Resume;
        t->EndSample = &End;
        t->SetSamplePan = &SetPan;
        t->GetSamplePan = &GetPan;
        t->SetSampleVolume = &SetVolume;
        t->GetSampleVolume = &GetVolume;
        t->SetSampleLoopCount = &SetLoopCount;
        t->GetSampleLoopCount = &GetLoopCount;
        t->SetSampleMsPosition = &SetMsPosition;
        t->GetSampleMsPosition = &GetMsPosition;
        t->SetSampleUserData = &SetUserData;
        t->GetSampleUserData = &GetUserData;
        t->GetSamplePlaybackRate = &GetPlaybackRate;
        t->SetSamplePlaybackRate = &SetPlaybackRate;
        return t;
    }

    /// <summary>00A03200.</summary>
    public static EnbSoundStreamHandleClass* Construct(EnbSoundStreamHandleClass* self)
    {
        EnbSoundHandleClass.Construct(&self->Base);
        self->Base.Vt = s_table;
        self->Sample = -1;
        self->Stream = -1;
        return self;
    }

    private static nint Of(EnbSoundHandleClass* self) => ((EnbSoundStreamHandleClass*)self)->Stream;
    private static nint SampleOf(EnbSoundHandleClass* self) => ((EnbSoundStreamHandleClass*)self)->Sample;

    /// <summary>00A03220.</summary>
    private static EnbSoundStreamHandleClass* This(EnbSoundHandleClass* self) => (EnbSoundStreamHandleClass*)self;
    /// <summary>00A03230.</summary>
    private static nint GetHandle(EnbSoundHandleClass* self) => SampleOf(self);
    /// <summary>00A03240.</summary>
    private static nint GetStreamHandle(EnbSoundHandleClass* self) => Of(self);
    /// <summary>00A034D0: the sample, not the stream.</summary>
    private static void SetHandle(EnbSoundHandleClass* self, nint handle) => ((EnbSoundStreamHandleClass*)self)->Sample = handle;

    /// <summary>00A03290: the buffer kept, and with one a stream opened by its file name on the engine's driver and this
    /// sample, whatever the sample is.</summary>
    private static void Initialize(EnbSoundHandleClass* self, EnbSoundBufferClass* buffer)
    {
        EnbSoundHandleClass.SetBuffer(self, buffer);
        if (self->Buffer == null) return;
        nint driver = EnbWWAudio.Engine->Driver;
        ((EnbSoundStreamHandleClass*)self)->Stream =
            EnbMiles.Device.AIL_open_stream_by_sample(driver, SampleOf(self), buffer->Vt->GetFileName(buffer), 0);
    }

    /// <summary>00A032D0.</summary>
    private static void Start(EnbSoundHandleClass* self) { if (Of(self) != -1) EnbMiles.Device.AIL_start_stream(Of(self)); }
    /// <summary>00A032E0.</summary>
    private static void Stop(EnbSoundHandleClass* self) { if (Of(self) != -1) EnbMiles.Device.AIL_pause_stream(Of(self), 1); }
    /// <summary>00A03300.</summary>
    private static void Resume(EnbSoundHandleClass* self) { if (Of(self) != -1) EnbMiles.Device.AIL_pause_stream(Of(self), 0); }

    /// <summary>00A03320: vt+0x2C, then the stream closed.</summary>
    private static void End(EnbSoundHandleClass* self)
    {
        self->Vt->StopSample(self);
        if (Of(self) == -1) return;
        EnbMiles.Device.AIL_close_stream(Of(self));
        ((EnbSoundStreamHandleClass*)self)->Stream = -1;
    }

    /// <summary>00A03340.</summary>
    private static void SetPan(EnbSoundHandleClass* self, int pan) { if (Of(self) != -1) EnbMiles.Device.AIL_set_stream_pan(Of(self), pan); }
    /// <summary>00A03360.</summary>
    private static int GetPan(EnbSoundHandleClass* self) => Of(self) != -1 ? EnbMiles.Device.AIL_stream_pan(Of(self)) : 0;
    /// <summary>00A03380.</summary>
    private static void SetVolume(EnbSoundHandleClass* self, int volume) { if (Of(self) != -1) EnbMiles.Device.AIL_set_stream_volume(Of(self), volume); }
    /// <summary>00A033A0.</summary>
    private static int GetVolume(EnbSoundHandleClass* self) => Of(self) != -1 ? EnbMiles.Device.AIL_stream_volume(Of(self)) : 0;

    /// <summary>00A033C0: the whole file as the loop, then the count.</summary>
    private static void SetLoopCount(EnbSoundHandleClass* self, int count)
    {
        if (Of(self) == -1) return;
        EnbMiles.Device.AIL_set_stream_loop_block(Of(self), 0, -1);
        EnbMiles.Device.AIL_set_stream_loop_count(Of(self), count);
    }

    /// <summary>00A033F0: retail asks Miles and then answers 0 all the same (XOR EAX, EAX after the call).</summary>
    private static int GetLoopCount(EnbSoundHandleClass* self)
    {
        if (Of(self) != -1) EnbMiles.Device.AIL_stream_loop_count(Of(self));
        return 0;
    }

    /// <summary>00A03410.</summary>
    private static void SetMsPosition(EnbSoundHandleClass* self, uint milliseconds) { if (Of(self) != -1) EnbMiles.Device.AIL_set_stream_ms_position(Of(self), (int)milliseconds); }
    /// <summary>00A03430.</summary>
    private static void GetMsPosition(EnbSoundHandleClass* self, int* total, int* current) { if (Of(self) != -1) EnbMiles.Device.AIL_stream_ms_position(Of(self), total, current); }
    /// <summary>00A03450.</summary>
    private static void SetUserData(EnbSoundHandleClass* self, uint index, nint value) { if (SampleOf(self) != -1) EnbMiles.Device.AIL_set_sample_user_data(SampleOf(self), index, value); }
    /// <summary>00A03470.</summary>
    private static nint GetUserData(EnbSoundHandleClass* self, uint index) => SampleOf(self) != -1 ? EnbMiles.Device.AIL_sample_user_data(SampleOf(self), index) : 0;
    /// <summary>00A03490.</summary>
    private static int GetPlaybackRate(EnbSoundHandleClass* self) => Of(self) != -1 ? EnbMiles.Device.AIL_stream_playback_rate(Of(self)) : 0;
    /// <summary>00A034B0.</summary>
    private static void SetPlaybackRate(EnbSoundHandleClass* self, int rate) { if (Of(self) != -1) EnbMiles.Device.AIL_set_stream_playback_rate(Of(self), rate); }
}
