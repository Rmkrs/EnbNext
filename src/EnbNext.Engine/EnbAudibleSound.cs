using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The 95 slots of AudibleSoundClass's vtable 00B15C5C, in retail's order; the first 34 are those of its base.</summary>
public unsafe struct EnbAudibleSoundVt
{
    /// <summary>vt+0 .. +0x84.</summary>
    public EnbSoundSceneObjVt Base;
    /// <summary>vt+0x88: the number of the class, 1 here.</summary>
    public delegate*<EnbAudibleSound*, int> GetClassNumber;
    /// <summary>vt+0x8C: 0 music, 1 effect, 2 dialog, 3 cinematic.</summary>
    public delegate*<EnbAudibleSound*, int> GetSoundType;
    /// <summary>vt+0x90.</summary>
    public delegate*<EnbAudibleSound*, int, void> SetSoundType;
    /// <summary>vt+0x94(give it a handle).</summary>
    public delegate*<EnbAudibleSound*, bool, bool> Play;
    /// <summary>vt+0x98.</summary>
    public delegate*<EnbAudibleSound*, bool> Pause;
    /// <summary>vt+0x9C.</summary>
    public delegate*<EnbAudibleSound*, bool> Resume;
    /// <summary>vt+0xA0(out of the playlist).</summary>
    public delegate*<EnbAudibleSound*, bool, bool> Stop;
    /// <summary>vt+0xA4(milliseconds).</summary>
    public delegate*<EnbAudibleSound*, uint, void> Seek;
    /// <summary>vt+0xA8: 0 stopped, 1 playing, 2 paused.</summary>
    public delegate*<EnbAudibleSound*, int> GetState;
    /// <summary>vt+0xAC(milliseconds).</summary>
    public delegate*<EnbAudibleSound*, int, void> FadeOut;
    /// <summary>vt+0xB0(milliseconds).</summary>
    public delegate*<EnbAudibleSound*, int, void> FadeIn;
    /// <summary>vt+0xB4.</summary>
    public delegate*<EnbAudibleSound*, uint> GetStartTime;
    /// <summary>vt+0xB8.</summary>
    public delegate*<EnbAudibleSound*, int> GetChannel;
    /// <summary>vt+0xBC.</summary>
    public delegate*<EnbAudibleSound*, int, void> SetChannel;
    /// <summary>vt+0xC0: the buffer's file name.</summary>
    public delegate*<EnbAudibleSound*, byte*> GetFileName;
    /// <summary>vt+0xC4.</summary>
    public delegate*<EnbAudibleSound*, bool> IsPlaying;
    /// <summary>vt+0xC8.</summary>
    public delegate*<EnbAudibleSound*, float> GetPan;
    /// <summary>vt+0xCC(0 left .. 1 right).</summary>
    public delegate*<EnbAudibleSound*, float, void> SetPan;
    /// <summary>vt+0xD0.</summary>
    public delegate*<EnbAudibleSound*, float> GetVolume;
    /// <summary>vt+0xD4: +0x6C, what the game asks for; a fade works on it.</summary>
    public delegate*<EnbAudibleSound*, float, void> SetVolume;
    /// <summary>vt+0xD8: +0x6C set again, after the engine's volumes changed.</summary>
    public delegate*<EnbAudibleSound*, void> UpdateVolume;
    /// <summary>vt+0xDC: 0 for ever.</summary>
    public delegate*<EnbAudibleSound*, int> GetLoopCount;
    /// <summary>vt+0xE0.</summary>
    public delegate*<EnbAudibleSound*, int> GetLoopsLeft;
    /// <summary>vt+0xE4.</summary>
    public delegate*<EnbAudibleSound*, int, void> SetLoopCount;
    /// <summary>vt+0xE8: what the voices are given by; the derived classes work it out.</summary>
    public delegate*<EnbAudibleSound*, float> GetPriority;
    /// <summary>vt+0xEC: +0x64.</summary>
    public delegate*<EnbAudibleSound*, float> PeekPriority;
    /// <summary>vt+0xF0.</summary>
    public delegate*<EnbAudibleSound*, float, void> SetPriority;
    /// <summary>vt+0xF4: +0x60.</summary>
    public delegate*<EnbAudibleSound*, float> GetRuntimePriority;
    /// <summary>vt+0xF8.</summary>
    public delegate*<EnbAudibleSound*, float, void> SetRuntimePriority;
    /// <summary>vt+0xFC: samples a second, 0 without a handle.</summary>
    public delegate*<EnbAudibleSound*, int> GetPlaybackRate;
    /// <summary>vt+0x100.</summary>
    public delegate*<EnbAudibleSound*, int, void> SetPlaybackRate;
    /// <summary>vt+0x104.</summary>
    public delegate*<EnbAudibleSound*, float> GetPitchFactor;
    /// <summary>vt+0x108.</summary>
    public delegate*<EnbAudibleSound*, float, void> SetPitchFactor;
    /// <summary>vt+0x10C: milliseconds.</summary>
    public delegate*<EnbAudibleSound*, uint> GetDuration;
    /// <summary>vt+0x110: milliseconds.</summary>
    public delegate*<EnbAudibleSound*, uint> GetPlace;
    /// <summary>vt+0x114(milliseconds).</summary>
    public delegate*<EnbAudibleSound*, uint, void> SetPlace;
    /// <summary>vt+0x118(0 .. 1 of its length).</summary>
    public delegate*<EnbAudibleSound*, float, void> SetPlaceFactor;
    /// <summary>vt+0x11C(0 .. 1): where a play starts.</summary>
    public delegate*<EnbAudibleSound*, float, void> SetStartOffset;
    /// <summary>vt+0x120.</summary>
    public delegate*<EnbAudibleSound*, float> GetStartOffset;
    /// <summary>vt+0x124.</summary>
    public delegate*<EnbAudibleSound*, bool, void> SetDirty;
    /// <summary>vt+0x128.</summary>
    public delegate*<EnbAudibleSound*, bool> IsDirty;
    /// <summary>vt+0x12C 009F7A40, vt+0x130 009F7A50: the definition; not ported, null here, as the next four (see <see cref="EnbAudibleSound"/>).</summary>
    public void* SetDefinition, GetDefinition;
    /// <summary>vt+0x134 009FE120, vt+0x138 009FE290, vt+0x13C 009FE2F0, vt+0x140 009FE350: the filtered twin.</summary>
    public void* FollowSound, RemoveFilteredSound, MakeFilteredSound, GetFilteredSound;
    /// <summary>vt+0x144: its volume times the engine's of its type.</summary>
    public delegate*<EnbAudibleSound*, float> GetRealVolume;
    /// <summary>vt+0x148: +0x68, what is heard before the engine's volumes.</summary>
    public delegate*<EnbAudibleSound*, float, void> SetCurrentVolume;
    /// <summary>vt+0x14C.</summary>
    public delegate*<EnbAudibleSound*, void> UpdateFade;
    /// <summary>vt+0x150.</summary>
    public delegate*<EnbAudibleSound*, EnbSoundHandleClass*> GetHandle;
    /// <summary>vt+0x154(a handle of Miles, -1 for none).</summary>
    public delegate*<EnbAudibleSound*, nint, void> SetMilesHandle;
    /// <summary>vt+0x158.</summary>
    public delegate*<EnbAudibleSound*, void> FreeMilesHandle;
    /// <summary>vt+0x15C: the handle gets the buffer and all that is set.</summary>
    public delegate*<EnbAudibleSound*, void> InitializeMilesHandle;
    /// <summary>vt+0x160.</summary>
    public delegate*<EnbAudibleSound*, void> AllocateMilesHandle;
    /// <summary>vt+0x164: counted for the caller.</summary>
    public delegate*<EnbAudibleSound*, EnbSoundBufferClass*> GetBuffer;
    /// <summary>vt+0x168: not counted.</summary>
    public delegate*<EnbAudibleSound*, EnbSoundBufferClass*> PeekBuffer;
    /// <summary>vt+0x16C.</summary>
    public delegate*<EnbAudibleSound*, EnbSoundBufferClass*, void> SetBuffer;
    /// <summary>vt+0x170: a pass is over and another one follows.</summary>
    public delegate*<EnbAudibleSound*, void> OnLoopEnd;
    /// <summary>vt+0x174: the place by the clock.</summary>
    public delegate*<EnbAudibleSound*, void> UpdatePlayPosition;
    /// <summary>vt+0x178: a pass is over.</summary>
    public delegate*<EnbAudibleSound*, void> OnPassEnd;
}

/// <summary>AudibleSoundClass 009FCA50 (0x138 bytes, vtables 00B15C5C, 00B15C48, 00B15C40), a sound that can be heard, on the retail heap.
/// It plays through a handle of Miles while it has one, and goes on by the clock without. This one itself has no place: it is the 2D sound.</summary>
/// <remarks>Three of its pointers are never set in client.exe, so what works on them is not ported. The definition +0x130 comes from vt+0x12C, whose only
/// caller is a definition itself (009FED90), and a definition 009FE380 is only made by its two factories (00C40568, 00C40580): the finders of the first
/// list (00A07AD0, 00A07B00, 00A07B40) and the loader 00A03DD0 that leads to the second have no reference in the file. The logical sound +0x134 is
/// made by the definition. The filtered twin +0x12C is made by vt+0x13C, called from vt+0x140 only, which nothing calls for a sound.
/// With them go the copies 009FCE60 and 009FD090, whose callers have no reference either, and what saves and loads (009FF050, 009FF330).</remarks>
public unsafe struct EnbAudibleSound
{
    /// <summary>+0x00 .. +0x38.</summary>
    public EnbSoundSceneObj Base;
    /// <summary>+0x3C: its own, null while Miles does not play it.</summary>
    public EnbSoundHandleClass* Handle;
    /// <summary>+0x40.</summary>
    public uint StartTime;
    /// <summary>+0x44: 0 stopped, 1 playing, 2 paused.</summary>
    public int State;
    /// <summary>+0x48: 0 music, 1 effect, 2 dialog, 3 cinematic.</summary>
    public int SoundType;
    /// <summary>+0x4C: 0 none, 1 in, 2 out.</summary>
    public int Fade;
    /// <summary>+0x50: milliseconds.</summary>
    public int FadeLeft;
    /// <summary>+0x54: milliseconds.</summary>
    public int FadeTime;
    /// <summary>+0x58: 1 .. 100, 0 for none.</summary>
    public int Channel;
    /// <summary>+0x5C: counted.</summary>
    public EnbSoundBufferClass* Buffer;
    /// <summary>+0x60.</summary>
    public float RuntimePriority;
    /// <summary>+0x64.</summary>
    public float Priority;
    /// <summary>+0x68.</summary>
    public float CurrentVolume;
    /// <summary>+0x6C.</summary>
    public float Volume;
    /// <summary>+0x70.</summary>
    public float Pan;
    /// <summary>+0x74: 0 for ever.</summary>
    public int LoopCount;
    /// <summary>+0x78.</summary>
    public int LoopsLeft;
    /// <summary>+0x7C: so many sounds with the same +0x80 have a voice at most.</summary>
    public int GroupLimit;
    /// <summary>+0x80: -1 for none; the game puts the address of its own definition there (0043E360, 0043E530).</summary>
    public nint Group;
    /// <summary>+0x84: milliseconds.</summary>
    public uint Duration;
    /// <summary>+0x88: milliseconds.</summary>
    public uint Place;
    /// <summary>+0x8C.</summary>
    public float StartOffset;
    /// <summary>+0x90.</summary>
    public float PitchFactor;
    /// <summary>+0x94.</summary>
    public EnbMatrix3D ListenerTransform;
    /// <summary>+0xC4.</summary>
    public EnbMatrix3D Transform;
    /// <summary>+0xF4.</summary>
    public EnbMatrix3D PreviousTransform;
    /// <summary>+0x124.</summary>
    public bool IsCulled;
    /// <summary>+0x125.</summary>
    public bool IsDirty;
    /// <summary>+0x128.</summary>
    public float DropOffRadius;
    // +0x12C the filtered twin, +0x130 the definition, +0x134 the logical sound: null in every sound of the client (see above).

    /// <summary>The vtable with all its slots.</summary>
    public readonly EnbAudibleSoundVt* Vt => (EnbAudibleSoundVt*)Base.Listed.Vt;

    // ---- The table ----

    /// <summary>00B15C5C.</summary>
    public static readonly EnbAudibleSoundVt* Table = MakeTable();

    private static EnbAudibleSoundVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbAudibleSoundVt>(typeof(EnbAudibleSound));
        FillTable(t);
        return t;
    }

    /// <summary>The slots as 00B15C5C has them; the table of a derived class starts from it.</summary>
    internal static void FillTable(EnbAudibleSoundVt* t)
    {
        EnbSoundSceneObj.FillBase(&t->Base);
        t->Base.ScalarDeletingDestructor = &Delete;
        t->Base.AsAudibleSound = &This;
        t->Base.OnFrameUpdate = &OnFrameUpdateBase;
        t->Base.SetPosition = &SetPositionBase;
        t->Base.GetPosition = &PositionOf;
        t->Base.SetListenerTransform = &SetListenerTransformBase;
        t->Base.SetTransform = &SetTransformBase;
        t->Base.GetTransform = &TransformOf;
        t->Base.CullSound = &CullSoundBase;
        t->Base.IsSoundCulled = &IsCulledOf;
        t->Base.AddToScene = &AddToSceneBase;
        t->Base.RemoveFromScene = &RemoveFromSceneBase;
        t->Base.SetDropOffRadius = &SetDropOffRadiusBase;
        t->Base.GetDropOffRadius = &DropOffRadiusOf;
        t->GetClassNumber = &ClassNumber;
        t->GetSoundType = &SoundTypeOf;
        t->SetSoundType = &SetSoundTypeBase;
        t->Play = &PlayBase;
        t->Pause = &PauseBase;
        t->Resume = &ResumeBase;
        t->Stop = &StopBase;
        t->Seek = &SeekBase;
        t->GetState = &StateOf;
        t->FadeOut = &FadeOutBase;
        t->FadeIn = &FadeInBase;
        t->GetStartTime = &StartTimeOf;
        t->GetChannel = &ChannelOf;
        t->SetChannel = &SetChannelBase;
        t->GetFileName = &FileNameOf;
        t->IsPlaying = &IsPlayingBase;
        t->GetPan = &GetPanBase;
        t->SetPan = &SetPanBase;
        t->GetVolume = &GetVolumeBase;
        t->SetVolume = &SetVolumeBase;
        t->UpdateVolume = &UpdateVolumeBase;
        t->GetLoopCount = &LoopCountOf;
        t->GetLoopsLeft = &LoopsLeftOf;
        t->SetLoopCount = &SetLoopCountBase;
        t->GetPriority = &PriorityOf;
        t->PeekPriority = &PriorityOf;
        t->SetPriority = &SetPriorityBase;
        t->GetRuntimePriority = &RuntimePriorityOf;
        t->SetRuntimePriority = &SetRuntimePriorityBase;
        t->GetPlaybackRate = &GetPlaybackRateBase;
        t->SetPlaybackRate = &SetPlaybackRateBase;
        t->GetPitchFactor = &PitchFactorOf;
        t->SetPitchFactor = &SetPitchFactorBase;
        t->GetDuration = &DurationOf;
        t->GetPlace = &PlaceOf;
        t->SetPlace = &SetPlaceBase;
        t->SetPlaceFactor = &SetPlaceFactorBase;
        t->SetStartOffset = &SetStartOffsetBase;
        t->GetStartOffset = &StartOffsetOf;
        t->SetDirty = &SetDirtyBase;
        t->IsDirty = &IsDirtyOf;
        t->GetRealVolume = &GetRealVolumeBase;
        t->SetCurrentVolume = &SetCurrentVolumeBase;
        t->UpdateFade = &UpdateFadeBase;
        t->GetHandle = &HandleOf;
        t->SetMilesHandle = &SetMilesHandleBase;
        t->FreeMilesHandle = &FreeMilesHandleBase;
        t->InitializeMilesHandle = &InitializeMilesHandleBase;
        t->AllocateMilesHandle = &AllocateMilesHandleBase;
        t->GetBuffer = &GetBufferBase;
        t->PeekBuffer = &BufferOf;
        t->SetBuffer = &SetBufferBase;
        t->OnLoopEnd = &OnLoopEndBase;
        t->UpdatePlayPosition = &UpdatePlayPositionBase;
        t->OnPassEnd = &OnPassEndBase;
    }

    // ---- Made and destructed ----

    /// <summary>009FCA50.</summary>
    public static EnbAudibleSound* Construct(EnbAudibleSound* self) => Construct(self, Table);

    /// <summary>009FCA50 with the table of the class that is made.</summary>
    internal static EnbAudibleSound* Construct(EnbAudibleSound* self, EnbAudibleSoundVt* table)
    {
        EnbSoundSceneObj.Construct(&self->Base, &table->Base);
        self->Handle = null;
        self->StartTime = 0;
        self->State = 0;
        self->SoundType = 1;
        self->Fade = 0;
        self->FadeLeft = 0;
        self->FadeTime = 0;
        self->Channel = 0;
        self->Buffer = null;
        self->RuntimePriority = 0f;
        self->Priority = 0.5f;
        self->CurrentVolume = 1f;
        self->Volume = 1f;
        self->Pan = 0.5f;
        self->LoopCount = 1;
        self->LoopsLeft = 0;
        self->GroupLimit = 4;
        self->Group = -1;
        self->Duration = 0;
        self->Place = 0;
        self->StartOffset = 0f;
        self->PitchFactor = 1f;
        self->ListenerTransform = EnbMatrix3D.Identity;
        self->Transform = EnbMatrix3D.Identity;
        self->PreviousTransform = EnbMatrix3D.Identity;
        self->IsCulled = true;
        self->IsDirty = true;
        self->DropOffRadius = 1f;
        return self;
    }

    /// <summary>009FCFB0, the destructor: the buffer's reference goes 2000 ms later, then the handle, then the base.</summary>
    internal static void Destruct(EnbAudibleSound* self)
    {
        self->Base.Listed.Vt = Table;
        self->State = 0;
        LetBufferGo(self);
        // A sound can be destructed on the thread of the delayed release: whatever fails, the rest of it goes, here and in the classes below.
        try { FreeMilesHandleBase(self); }
        finally { EnbSoundSceneObj.Destruct(&self->Base); }
    }

    private static void* Delete(EnbSoundSceneObj* self, byte flags)   // 009FCD60
    {
        try { Destruct((EnbAudibleSound*)self); }
        finally { if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self); }
        return self;
    }

    // Inline in 009FCD60, 009FCFB0 and 009FD220: Miles may still mix it.
    private static void LetBufferGo(EnbAudibleSound* self)
    {
        if (self->Buffer == null) return;
        EnbSoundDelayedRelease.Release(&self->Buffer->Counted, 2000);
        self->Buffer = null;
    }

    // ---- Playing ----

    // 00A264EC: chopped, the low 32 bits.
    internal static int Chop(float value) => (int)(long)value;

    // Inline in 009FDA30, 009FDBB0, 009FDC30 and 009FDCD0. What is no number becomes 0.
    internal static float Clamp(float value)
    {
        if (value >= 1f) value = 1f;
        return value > 0f ? value : 0f;
    }

    /// <summary>009FD3E0(give it a handle): false when its logical channel is not to be had. While the render gate is set only music plays: another
    /// sound waits, paused at its beginning.</summary>
    internal static bool PlayBase(EnbAudibleSound* self, bool withHandle)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            if (self->Channel != 0 && !EnbWWAudioClass.TakeLogicalChannel(EnbWWAudio.Engine, self, self->Channel)) return false;
            if (EnbWWAudio.Engine->IsRenderGateSet && self->SoundType != 0)
            {
                EnbWWAudioClass.AddToPlaylist(EnbWWAudio.Engine, self);
                self->State = 2;
                self->StartTime = EnbSoundClock.Now();
                self->LoopsLeft = self->LoopCount;
                self->Place = 0;
                return true;
            }
            if (withHandle) self->Vt->AllocateMilesHandle(self);
            if (self->State != 1)
            {
                EnbWWAudioClass.AddToPlaylist(EnbWWAudio.Engine, self);
                self->State = 1;
                self->StartTime = EnbSoundClock.Now();
                self->LoopsLeft = self->LoopCount;
                if (self->Handle != null) self->Handle->Vt->StartSample(self->Handle);
                self->Place = (uint)PartOfDuration(self, self->StartOffset);
                if (self->Place != 0) self->Vt->Seek(self, self->Place);
                self->Vt->Base.OnEvent(&self->Base, 1, 0, 0);
            }
            return true;
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    // FILD of 64 bits, times the float.
    private static int PartOfDuration(EnbAudibleSound* self, float part) => Chop((float)((double)self->Duration * part));

    /// <summary>009FD5F0: it gives its handle back.</summary>
    private static bool PauseBase(EnbAudibleSound* self)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            if (self->State != 1) return false;
            self->Place = EnbSoundClock.Now() - self->StartTime;
            self->Vt->FreeMilesHandle(self);
            self->State = 2;
            return true;
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009FD670.</summary>
    private static bool ResumeBase(EnbAudibleSound* self)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            if (self->State != 2) return false;
            self->StartTime = EnbSoundClock.Now() - self->Place;
            self->Vt->AllocateMilesHandle(self);
            if (self->Handle != null) self->Handle->Vt->StartSample(self->Handle);
            if (self->Place != 0) self->Vt->Seek(self, self->Place);
            self->State = 1;
            return true;
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009FD710(out of the playlist).</summary>
    private static bool StopBase(EnbAudibleSound* self, bool remove)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            if (self->State != 2 && self->State != 1) return false;
            if (self->Handle != null) self->Handle->Vt->StopSample(self->Handle);
            self->Vt->FreeMilesHandle(self);
            self->State = 0;
            self->StartTime = 0;
            self->Place = 0;
            if (remove) EnbWWAudioClass.RemoveFromPlaylist(EnbWWAudio.Engine, self);
            if (self->Channel > 0) EnbWWAudioClass.LeaveLogicalChannel(EnbWWAudio.Engine, self, self->Channel);
            return true;
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009FD7B0: a place at or behind the end does nothing.</summary>
    private static void SeekBase(EnbAudibleSound* self, uint milliseconds)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            if (milliseconds >= self->Duration) return;
            self->Place = milliseconds;
            if (self->State == 1) self->StartTime = EnbSoundClock.Now() - self->Place;
            if (self->Handle != null) self->Handle->Vt->SetSampleMsPosition(self->Handle, self->Place);
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009FD370: from now on; the sound stops when it is over.</summary>
    private static void FadeOutBase(EnbAudibleSound* self, int milliseconds)
    {
        self->Fade = 2;
        self->FadeTime = milliseconds;
        self->FadeLeft = milliseconds;
    }

    /// <summary>009FD390: it starts to play, from silence.</summary>
    private static void FadeInBase(EnbAudibleSound* self, int milliseconds)
    {
        self->FadeTime = milliseconds;
        self->FadeLeft = milliseconds;
        self->Fade = 1;
        self->Vt->SetCurrentVolume(self, 0f);
        self->Vt->Play(self, true);
    }

    /// <summary>009FD2D0: a step of the fade, by the time of the frame (00BFAE3C - 00BFAE40).</summary>
    private static void UpdateFadeBase(EnbAudibleSound* self)
    {
        int left = self->FadeLeft - EnbWWAudioClass.FrameTime();
        if (left <= 0) left = 0;
        self->FadeLeft = left;
        float part = (float)((double)left / self->FadeTime);
        if (!(part >= 0f)) part = 0f;
        else if (part > 1f) part = 1f;
        if (self->Fade == 1) part = 1f - part;
        self->Vt->SetCurrentVolume(self, part * self->Volume);
        if (self->FadeLeft != 0) return;
        if (self->Fade == 2) self->Vt->Stop(self, true);
        self->Fade = 0;
    }

    /// <summary>009FDD20. A sound without an end has no place that moves.</summary>
    internal static bool OnFrameUpdateBase(EnbSoundSceneObj* obj, uint milliseconds)
    {
        var self = (EnbAudibleSound*)obj;
        if (self->LoopCount != 0 && self->State == 1 && self->Duration > 0) self->Vt->UpdatePlayPosition(self);
        if (self->Fade != 0) self->Vt->UpdateFade(self);
        return true;
    }

    /// <summary>009FDD90: the place by the client's clock, not by what Miles says. Behind the end the passes that are over are taken off.</summary>
    private static void UpdatePlayPositionBase(EnbAudibleSound* self)
    {
        uint place = EnbSoundClock.Now() - self->StartTime;
        self->Place = place;
        if (place <= self->Duration || self->Duration == 0) return;
        self->Place = place % self->Duration;
        self->StartTime = EnbSoundClock.Now() - self->Place;
        if (self->LoopCount != 0) self->LoopsLeft -= (int)(place / self->Duration);
        self->Vt->OnPassEnd(self);
    }

    /// <summary>009FDE80: after the last pass it stops, leaves the scene and tells its observer.</summary>
    private static void OnPassEndBase(EnbAudibleSound* self)
    {
        if (self->LoopCount != 0 && self->LoopsLeft < 1)
        {
            self->Vt->Stop(self, true);
            if (self->Base.Scene != null) self->Vt->Base.RemoveFromScene(&self->Base);
            self->Vt->Base.OnEvent(&self->Base, 2, 0, 0);
            return;
        }
        self->Vt->OnLoopEnd(self);
    }

    private static void OnLoopEndBase(EnbAudibleSound* self) { }   // 009F7A70

    // ---- The buffer and the handle ----

    /// <summary>009FD220: a sound that plays starts again with the new one.</summary>
    private static void SetBufferBase(EnbAudibleSound* self, EnbSoundBufferClass* buffer)
    {
        LetBufferGo(self);
        if (buffer != null) EnbHeapRefCountClass.AddRef(&buffer->Counted);
        self->Buffer = buffer;
        bool played = self->State == 1 && self->Vt->Stop(self, false);
        if (self->Buffer != null) self->Duration = self->Buffer->Vt->GetDuration(self->Buffer);
        self->Vt->InitializeMilesHandle(self);
        if (played) self->Vt->Play(self, true);
    }

    /// <summary>009FD2B0.</summary>
    private static EnbSoundBufferClass* GetBufferBase(EnbAudibleSound* self)
    {
        if (self->Buffer != null) EnbHeapRefCountClass.AddRef(&self->Buffer->Counted);
        return self->Buffer;
    }

    /// <summary>009FD840: the old handle freed, then one of the stream class for a streaming buffer, else of the 2D class.</summary>
    internal static void SetMilesHandleBase(EnbAudibleSound* self, nint milesHandle)
    {
        self->Vt->FreeMilesHandle(self);
        if (milesHandle == -1 || self->Buffer == null) return;
        EnbSoundHandleClass* handle = self->Buffer->Vt->IsStreaming(self->Buffer)
            ? &EnbSoundStreamHandleClass.Construct(EnbRetailHeap.AllocateMemory<EnbSoundStreamHandleClass>())->Base
            : &EnbSound2DHandleClass.Construct(EnbRetailHeap.AllocateMemory<EnbSound2DHandleClass>())->Base;
        self->Handle = handle;
        handle->Vt->SetMilesHandle(handle, milesHandle);
        self->Vt->InitializeMilesHandle(self);
    }

    /// <summary>009FD8B0: the handle gets the buffer, silence, the pan, the loops, the pitch, the place, and at last the volume and its sound.</summary>
    internal static void InitializeMilesHandleBase(EnbAudibleSound* self)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            if (self->State == 1) self->Vt->UpdatePlayPosition(self);
            if (self->Handle == null) return;
            self->Handle->Vt->Initialize(self->Handle, self->Buffer);
            self->Handle->Vt->GetSampleMsPosition(self->Handle, (int*)&self->Duration, null);
            self->Handle->Vt->SetSampleVolume(self->Handle, 0);
            self->Handle->Vt->SetSamplePan(self->Handle, Chop(self->Pan * 127f));
            self->Handle->Vt->SetSampleLoopCount(self->Handle, self->LoopCount);
            if (self->PitchFactor < 1f || self->PitchFactor > 1f) self->Vt->SetPitchFactor(self, self->PitchFactor);
            if (self->State == 1)
            {
                self->Handle->Vt->StartSample(self->Handle);
                self->Handle->Vt->SetSampleLoopCount(self->Handle, self->LoopsLeft);
            }
            self->Vt->Seek(self, self->Place);
            float volume = self->Vt->GetRealVolume(self);
            self->Handle->Vt->SetSampleVolume(self->Handle, Chop(volume * 127f));
            self->Handle->Vt->SetSampleUserData(self->Handle, 0, (nint)self);
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009FD9B0: the sample is nobody's again, then ended.</summary>
    internal static void FreeMilesHandleBase(EnbAudibleSound* self)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            EnbSoundHandleClass* handle = self->Handle;
            if (handle == null) return;
            try
            {
                handle->Vt->SetSampleUserData(handle, 0, 0);
                handle->Vt->EndSample(handle);
            }
            finally
            {
                self->Handle = null;
                handle->Vt->ScalarDeletingDestructor(handle, 1);
            }
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009FDE50: unless it has one, a 2D sample from the engine.</summary>
    internal static void AllocateMilesHandleBase(EnbAudibleSound* self)
    {
        if (self->Handle != null) return;
        self->Vt->SetMilesHandle(self, EnbWWAudioClass.TakeSampleHandle(EnbWWAudio.Engine, self));
    }

    // ---- What is set and asked ----

    /// <summary>009FD9F0: with a handle what Miles has, 0 .. 127 as 0 .. 1.</summary>
    private static float GetPanBase(EnbAudibleSound* self)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            if (self->Handle != null) self->Pan = (float)((double)self->Handle->Vt->GetSamplePan(self->Handle) * 0.0078740157f);
            return self->Pan;
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009FDA30.</summary>
    private static void SetPanBase(EnbAudibleSound* self, float pan)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            self->Pan = Clamp(pan);
            if (self->Handle != null) self->Handle->Vt->SetSamplePan(self->Handle, Chop(self->Pan * 127f));
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009FDB70: with a handle what Miles has, so with the engine's volume in it, and that is kept.</summary>
    private static float GetVolumeBase(EnbAudibleSound* self)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            if (self->Handle != null) self->CurrentVolume = (float)((double)self->Handle->Vt->GetSampleVolume(self->Handle) * 0.0078740157f);
            return self->CurrentVolume;
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009FDC30.</summary>
    private static void SetVolumeBase(EnbAudibleSound* self, float volume)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            self->Volume = Clamp(volume);
            self->Vt->SetCurrentVolume(self, self->Volume);
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009FDBB0.</summary>
    private static void SetCurrentVolumeBase(EnbAudibleSound* self, float volume)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            self->CurrentVolume = Clamp(volume);
            if (self->Handle == null) return;
            float real = self->Vt->GetRealVolume(self);
            self->Handle->Vt->SetSampleVolume(self->Handle, Chop(real * 127f));
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009FDED0.</summary>
    private static float GetRealVolumeBase(EnbAudibleSound* self) => self->SoundType switch
    {
        0 => self->CurrentVolume * EnbWWAudio.Engine->MusicVolume,
        1 => self->CurrentVolume * EnbWWAudio.Engine->EffectVolume,
        2 => self->CurrentVolume * EnbWWAudio.Engine->DialogVolume,
        3 => self->CurrentVolume * EnbWWAudio.Engine->CinematicVolume,
        _ => self->CurrentVolume,
    };

    /// <summary>009FDCD0.</summary>
    private static void SetPriorityBase(EnbAudibleSound* self, float priority)
    {
        EnbMiles.Device.AIL_lock();
        try { self->Priority = Clamp(priority); }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009FDCA0.</summary>
    private static void SetLoopCountBase(EnbAudibleSound* self, int count)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            self->LoopCount = count;
            if (self->Handle != null) self->Handle->Vt->SetSampleLoopCount(self->Handle, count);
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009FDAB0: times the rate of the buffer.</summary>
    private static void SetPitchFactorBase(EnbAudibleSound* self, float factor)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            self->PitchFactor = factor;
            if (self->Handle == null || self->Buffer == null) return;
            int rate = (int)self->Buffer->Vt->GetRate(self->Buffer);
            self->Handle->Vt->SetSamplePlaybackRate(self->Handle, Chop((float)((double)rate * self->PitchFactor)));
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009FDB10.</summary>
    private static int GetPlaybackRateBase(EnbAudibleSound* self)
    {
        EnbMiles.Device.AIL_lock();
        try { return self->Handle != null ? self->Handle->Vt->GetSamplePlaybackRate(self->Handle) : 0; }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009FDB40.</summary>
    private static void SetPlaybackRateBase(EnbAudibleSound* self, int rate)
    {
        EnbMiles.Device.AIL_lock();
        try { if (self->Handle != null) self->Handle->Vt->SetSamplePlaybackRate(self->Handle, rate); }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009FDF20: a sound that can be heard again asks for a handle, the other one gives it back.</summary>
    private static void CullSoundBase(EnbSoundSceneObj* obj, bool culled)
    {
        var self = (EnbAudibleSound*)obj;
        if (self->IsCulled == culled) return;
        self->IsCulled = culled;
        if (culled) self->Vt->FreeMilesHandle(self);
        else self->Vt->AllocateMilesHandle(self);
    }

    /// <summary>009FDF60.</summary>
    private static void SetTransformBase(EnbSoundSceneObj* obj, EnbMatrix3D* transform)
    {
        var self = (EnbAudibleSound*)obj;
        self->PreviousTransform = self->Transform;
        self->Transform = *transform;
        self->Vt->SetDirty(self, true);
    }

    /// <summary>009FE070.</summary>
    private static void SetPositionBase(EnbSoundSceneObj* obj, System.Numerics.Vector3* position)
    {
        var self = (EnbAudibleSound*)obj;
        self->Transform.M14 = position->X;
        self->Transform.M24 = position->Y;
        self->Transform.M34 = position->Z;
        self->Vt->SetDirty(self, true);
    }

    /// <summary>009FCC30.</summary>
    private static void PositionOf(EnbSoundSceneObj* obj, System.Numerics.Vector3* result)
    {
        ref EnbMatrix3D transform = ref ((EnbAudibleSound*)obj)->Transform;
        *result = new System.Numerics.Vector3(transform.M14, transform.M24, transform.M34);
    }

    /// <summary>009FE0A0(start it): among the static sounds of the engine's scene.</summary>
    private static void AddToSceneBase(EnbSoundSceneObj* self, bool start)
    {
        EnbSoundSceneClass* scene = EnbWWAudio.Engine->Scene;
        if (scene == null || self->Scene != null) return;
        self->Scene = scene;
        scene->Vt->AddStaticSound(scene, (EnbAudibleSound*)self, start);
    }

    /// <summary>009FE0D0.</summary>
    private static void RemoveFromSceneBase(EnbSoundSceneObj* self)
    {
        EnbSoundSceneClass* scene = self->Scene;
        if (scene == null) return;
        scene->Vt->RemoveStaticSound(scene, (EnbAudibleSound*)self, true);
        self->Scene = null;
        self->CullingWrapper.Clear();
    }

    /// <summary>009FE100.</summary>
    private static void SetDropOffRadiusBase(EnbSoundSceneObj* obj, float radius)
    {
        var self = (EnbAudibleSound*)obj;
        self->DropOffRadius = radius;
        self->Vt->SetDirty(self, true);
    }

    private static void* This(EnbSoundSceneObj* self) => self;                                                    // 009F78B0
    private static bool IsCulledOf(EnbSoundSceneObj* self) => ((EnbAudibleSound*)self)->IsCulled;                 // 009F7A00
    private static float DropOffRadiusOf(EnbSoundSceneObj* self) => ((EnbAudibleSound*)self)->DropOffRadius;      // 009F7A10
    private static void TransformOf(EnbSoundSceneObj* self, EnbMatrix3D* result) => *result = ((EnbAudibleSound*)self)->Transform;   // 009FCCE0
    private static void SetListenerTransformBase(EnbSoundSceneObj* self, EnbMatrix3D* transform) => ((EnbAudibleSound*)self)->ListenerTransform = *transform;   // 009FCC60
    private static int ClassNumber(EnbAudibleSound* self) => 1;                                                   // 009FCC10
    private static int SoundTypeOf(EnbAudibleSound* self) => self->SoundType;                                     // 009F7890
    private static void SetSoundTypeBase(EnbAudibleSound* self, int type) => self->SoundType = type;              // 009F78A0
    private static int StateOf(EnbAudibleSound* self) => self->State;                                             // 009F78C0
    private static uint StartTimeOf(EnbAudibleSound* self) => self->StartTime;                                    // 009F78D0
    private static int ChannelOf(EnbAudibleSound* self) => self->Channel;                                         // 009F78E0
    private static void SetChannelBase(EnbAudibleSound* self, int channel) => self->Channel = channel;            // 009F78F0
    private static byte* FileNameOf(EnbAudibleSound* self) => self->Buffer != null ? self->Buffer->Vt->GetFileName(self->Buffer) : null;   // 009FDF10
    private static bool IsPlayingBase(EnbAudibleSound* self) => self->Vt->GetState(self) == 1;                    // 009F7900
    private static void UpdateVolumeBase(EnbAudibleSound* self) => self->Vt->SetVolume(self, self->Volume);       // 009F7910
    private static int LoopCountOf(EnbAudibleSound* self) => self->LoopCount;                                     // 009F7920
    private static int LoopsLeftOf(EnbAudibleSound* self) => self->LoopsLeft;                                     // 009FDC90
    private static float PriorityOf(EnbAudibleSound* self) => self->Priority;                                     // 009FCC20, 009F7930
    private static float RuntimePriorityOf(EnbAudibleSound* self) => self->RuntimePriority;                       // 009F7940
    private static void SetRuntimePriorityBase(EnbAudibleSound* self, float priority) => self->RuntimePriority = priority;   // 009F7950
    private static float PitchFactorOf(EnbAudibleSound* self) => self->PitchFactor;                               // 009F7960
    private static uint DurationOf(EnbAudibleSound* self) => self->Duration;                                      // 009F7970
    private static uint PlaceOf(EnbAudibleSound* self) => self->Place;                                            // 009F7980
    private static void SetPlaceBase(EnbAudibleSound* self, uint milliseconds) => self->Vt->Seek(self, milliseconds);   // 009F79D0
    private static void SetPlaceFactorBase(EnbAudibleSound* self, float part) => self->Vt->Seek(self, (uint)PartOfDuration(self, part));   // 009F7990
    private static void SetStartOffsetBase(EnbAudibleSound* self, float part) => self->StartOffset = part;        // 009F79E0
    private static float StartOffsetOf(EnbAudibleSound* self) => self->StartOffset;                               // 009F79F0
    private static void SetDirtyBase(EnbAudibleSound* self, bool dirty) => self->IsDirty = dirty;                 // 009F7A20
    private static bool IsDirtyOf(EnbAudibleSound* self) => self->IsDirty;                                        // 009F7A30
    private static EnbSoundHandleClass* HandleOf(EnbAudibleSound* self) => self->Handle;                          // 009F7A60
    private static EnbSoundBufferClass* BufferOf(EnbAudibleSound* self) => self->Buffer;                          // 009FD2C0
}
