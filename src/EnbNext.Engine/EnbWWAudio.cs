using System.Runtime.CompilerServices;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>WWAudio's globals.</summary>
public static unsafe class EnbWWAudio
{
    /// <summary>00C404D8: the one engine object. Who uses a sound without one stops there, as in retail.</summary>
    public static EnbWWAudioClass* Engine;
}

/// <summary>An entry of the list +0x54: told of a sound that stops.</summary>
public unsafe struct EnbSoundStopCallback
{
    /// <summary>+0.</summary>
    public delegate*<EnbAudibleSound*, nint, void> Function;
    /// <summary>+4: given back to it.</summary>
    public nint User;
}

/// <summary>The three playlists of the engine.</summary>
[InlineArray(3)]
public struct EnbSoundPlaylists
{
    private EnbHeapDynamicVector<nint> _first;
}

/// <summary>WWAudioClass, the engine object (0x19A8 bytes, vtable 00B156C4, constructor 009EE9B0) on the retail heap. First part: the lists of
/// sounds, the logical channels, the callbacks and who gets a voice; the rest is in the files beside this one. <para>Its fields +0x48 and +0x4C
/// (background music), +0x38 (a timer) and +0x1974 .. +0x199C (3D effects by regions) are left out: nothing that is reached sets them.</para>
/// <para>Not ported: 009F2D70, which tells the list +0x64 of the text of a sound's definition. No sound ever has a definition (see <see
/// cref="EnbAudibleSound"/>).</para></summary>
public unsafe partial struct EnbWWAudioClass
{
    /// <summary>The number of logical channels.</summary>
    public const int ChannelCount = 100;

    /// <summary>+0x04: samples a second of the driver.</summary>
    public int Rate;
    /// <summary>+0x08.</summary>
    public int Bits;
    /// <summary>+0x0C.</summary>
    public bool IsStereo;
    /// <summary>+0x10: the music's volume.</summary>
    public float MusicVolume;
    /// <summary>+0x14: the effects'.</summary>
    public float EffectVolume;
    /// <summary>+0x18, +0x1C: written with the two above, but by the cinematics' own steps.</summary>
    public float WantedMusicVolume, WantedEffectVolume;
    /// <summary>+0x20: the dialog's. The constructor leaves it as it is.</summary>
    public float DialogVolume;
    /// <summary>+0x24: the cinematics'. The constructor leaves it as it is.</summary>
    public float CinematicVolume;
    /// <summary>+0x28: the 2D voices asked for, then those there are.</summary>
    public int MostSamples;
    /// <summary>+0x2C: the 3D voices asked for.</summary>
    public int MostSamples3D;
    /// <summary>+0x30: a file of a 2D sound with more bytes is read while it plays.</summary>
    public int StreamFrom;
    /// <summary>+0x34: the same for a sound with a place.</summary>
    public int StreamFrom3D;
    /// <summary>+0x3C.</summary>
    public bool IsMusicOn;
    /// <summary>+0x3D.</summary>
    public bool IsDialogOn;
    /// <summary>+0x3E.</summary>
    public bool IsCinematicOn;
    /// <summary>+0x3F.</summary>
    public bool AreEffectsOn;
    /// <summary>+0x40: any sound at all.</summary>
    public bool IsSoundOn;
    /// <summary>+0x54.</summary>
    public EnbHeapSimpleDynVec<EnbSoundStopCallback> StopCallbacks;
    /// <summary>+0x74.</summary>
    public EnbSoundSceneClass* Scene;
    /// <summary>+0x78: which playlist is heard.</summary>
    public int CurrentPlaylist;
    /// <summary>+0x94: the 2D driver AIL_waveOutOpen gave (HDIGDRIVER), 0 without one.</summary>
    public nint Driver;
    /// <summary>+0x98: the 3D provider that is open, 0 without one.</summary>
    public nint Provider;
    /// <summary>+0xA0: the first filter Miles has, -1 without one.</summary>
    public nint Filter;
    /// <summary>+0xA4: the <see cref="EnbSoundProvider"/>s that can be opened.</summary>
    public EnbHeapDynamicVector<nint> Providers;
    /// <summary>+0xC0.</summary>
    public int SpeakerType;
    /// <summary>+0xC4: the 2D sample handles. The user value 0 of each is the sound that has it.</summary>
    public EnbHeapDynamicVector<nint> SampleHandles;
    /// <summary>+0xDC: the 3D sample handles, with the same user value.</summary>
    public EnbHeapDynamicVector<nint> SampleHandles3D;
    /// <summary>+0xF4: the sounds that play, each counted.</summary>
    public EnbSoundPlaylists Playlists;
    /// <summary>+0x13C: those that stopped since the last frame, not counted.</summary>
    public EnbHeapDynamicVector<nint> CompletedSounds;
    /// <summary>+0x154: the sound of each logical channel, counted.</summary>
    public EnbHeapDynamicVector<nint> LogicalChannels;
    /// <summary>+0x16C.</summary>
    public EnbCachedSoundBuffers Buffers;
    /// <summary>+0x1970: the bytes of the files in the table; nothing that is reached asks for them.</summary>
    public uint BufferBytes;
    /// <summary>+0x198C: how much of a 3D sound goes to the room effect.</summary>
    public float EffectsLevel;
    /// <summary>+0x19A5: while it is set, only music plays.</summary>
    public bool IsRenderGateSet;
    /// <summary>+0x19A0: WWAudio.ini, read once.</summary>
    public EnbIniClass DefaultVolumes;
    /// <summary>+0x19A4: given to the constructor.</summary>
    public bool IsDisabled;
    /// <summary>+0x19A6: the game is not in front; the volumes are 0.</summary>
    public bool IsInBackground;

    // 009EE9B0, its fields and lists.
    internal static EnbWWAudioClass* ConstructFields(EnbWWAudioClass* self)
    {
        self->Rate = 44100;
        self->Bits = 16;
        self->IsStereo = true;
        self->WantedMusicVolume = 1f;
        self->WantedEffectVolume = 1f;
        self->MostSamples = 16;
        self->MostSamples3D = 16;
        self->StreamFrom = 20000;
        self->StreamFrom3D = 100000;
        self->Provider = 0;
        self->Filter = -1;
        self->Providers.Construct();
        self->SpeakerType = 0;
        for (int i = 0; i < 256; i++) self->Buffers[i].Construct();
        self->BufferBytes = 0;
        self->DefaultVolumes = default;
        self->IsDisabled = false;
        self->IsInBackground = false;
        self->MusicVolume = 1f;     // 00B156B8
        self->EffectVolume = 1f;    // 00B156BC
        self->IsMusicOn = true;
        self->IsDialogOn = true;
        self->IsCinematicOn = true;
        self->AreEffectsOn = true;
        self->IsSoundOn = true;
        self->StopCallbacks = default;
        self->Scene = null;
        self->CurrentPlaylist = 0;
        self->Driver = 0;
        self->SampleHandles.Construct();
        self->SampleHandles3D.Construct();
        for (int i = 0; i < 3; i++) self->Playlists[i].Construct();
        self->CompletedSounds.Construct();
        self->LogicalChannels.Construct();
        self->EffectsLevel = 0f;
        self->IsRenderGateSet = false;
        EnbWWAudio.Engine = self;
        for (int i = 0; i < ChannelCount; i++) self->LogicalChannels.Add(0);
        return self;
    }

    // 009EEE68 .. 009EF0AA, the lists. It releases no sound: 009F2940 has emptied the playlists.
    internal static void DestructFields(EnbWWAudioClass* self)
    {
        EnbWWAudio.Engine = null;
        for (int i = 255; i >= 0; i--) self->Buffers[i].Destruct();
        self->Providers.Destruct();
        self->LogicalChannels.Destruct();
        self->CompletedSounds.Destruct();
        for (int i = 2; i >= 0; i--) self->Playlists[i].Destruct();
        self->SampleHandles3D.Destruct();
        self->SampleHandles.Destruct();
        self->StopCallbacks.Free();
    }

    /// <summary>009F4A70(sound, channel 1 .. 100): the channel is the sound's now, and the one that had it stops, unless that one has the higher
    /// priority: then false.</summary>
    public static bool TakeLogicalChannel(EnbWWAudioClass* self, EnbAudibleSound* sound, int channel)
    {
        int index = channel - 1;
        if (sound == null || index < 0 || index >= ChannelCount) return false;
        var other = (EnbAudibleSound*)self->LogicalChannels.Vector[index];
        if (other != null)
        {
            float priority = sound->Vt->GetPriority(sound);
            if (other->Vt->GetPriority(other) > priority) return false;
            self->LogicalChannels.Vector[index] = 0;
            other->Vt->Stop(other, true);
            EnbSoundSceneObj.ReleaseRef(&other->Base);
        }
        self->LogicalChannels.Vector[index] = (nint)sound;
        EnbSoundSceneObj.AddRef(&sound->Base);
        return true;
    }

    /// <summary>009F4B30(sound, channel): the channel is free again, when the sound has it.</summary>
    public static void LeaveLogicalChannel(EnbWWAudioClass* self, EnbAudibleSound* sound, int channel)
    {
        int index = channel - 1;
        if (sound == null || index < 0 || index >= ChannelCount || self->LogicalChannels.Vector[index] != (nint)sound) return;
        self->LogicalChannels.Vector[index] = 0;
        EnbSoundSceneObj.ReleaseRef(&sound->Base);
    }

    /// <summary>009F0D90: into the current playlist, counted. One that is there already is no longer among the stopped ones.</summary>
    public static void AddToPlaylist(EnbWWAudioClass* self, EnbAudibleSound* sound)
    {
        if (sound == null) return;
        ref EnbHeapDynamicVector<nint> list = ref self->Playlists[self->CurrentPlaylist];
        bool found = false;
        for (int i = 0; i < list.ActiveCount && !found; i++) found = list.Vector[i] == (nint)sound;
        if (!found)
        {
            EnbSoundSceneObj.AddRef(&sound->Base);
            list.Add((nint)sound);
            return;
        }
        for (int i = 0; i < self->CompletedSounds.ActiveCount; i++)
        {
            if (self->CompletedSounds.Vector[i] != (nint)sound) continue;
            self->CompletedSounds.Delete(i);
            return;
        }
    }

    /// <summary>009F0E90: a sound that stops goes among the stopped ones, which leave the playlists in the frame update (009F0C50); one that does not
    /// play for ever is told to the callbacks. True when a playlist had it.</summary>
    public static bool RemoveFromPlaylist(EnbWWAudioClass* self, EnbAudibleSound* sound)
    {
        bool found = false;
        if (sound == null) return false;
        for (int p = 0; p < 3 && !found; p++)
        {
            ref EnbHeapDynamicVector<nint> list = ref self->Playlists[p];
            for (int i = 0; i < list.ActiveCount && !found; i++)
            {
                if (list.Vector[i] != (nint)sound) continue;
                self->CompletedSounds.Add((nint)sound);
                found = true;
            }
        }
        if (sound->Vt->GetLoopCount(sound) != 0)
            for (int i = 0; i < self->StopCallbacks.Count; i++)
            {
                EnbSoundStopCallback callback = self->StopCallbacks.Data[i];
                if (callback.Function != null) callback.Function(sound, callback.User);
            }
        return found;
    }

    /// <summary>009F1360: a 2D sample handle for the sound, or -1. When its group has as many voices as it may have, the voice of the one with the lowest
    /// runtime priority there; else a free one; else that of the effect with the lowest priority not above the sound's own. Music, dialog and
    /// cinematics take any effect's.</summary>
    public static nint TakeSampleHandle(EnbWWAudioClass* self, EnbAudibleSound* sound) => TakeVoice(self, sound, false);

    /// <summary>009F15E0: the same for a 3D sample handle, but that the type makes no difference: any sound that has one can lose it.</summary>
    public static nint Take3DSampleHandle(EnbWWAudioClass* self, EnbAudibleSound* sound) => TakeVoice(self, sound, true);

    private static nint TakeVoice(EnbWWAudioClass* self, EnbAudibleSound* sound, bool is3D)
    {
        int type = sound->Vt->GetSoundType(sound);
        if (!self->IsSoundOn) return -1;
        bool on = type switch
        {
            1 => self->AreEffectsOn,
            0 => self->IsMusicOn,
            2 => self->IsDialogOn,
            3 => self->IsCinematicOn,
            _ => false,
        };
        if (!on) return -1;

        EnbMiles.Device.AIL_lock();
        try
        {
            float priority = sound->Vt->GetPriority(sound);
            float runtime = sound->Vt->GetRuntimePriority(sound);
            float groupRuntime = sound->Vt->GetRuntimePriority(sound);
            nint free = -1, lowestHandle = 0, groupHandle = 0;
            EnbAudibleSound* lowest = null, groupLowest = null;
            int groupCount = 0;
            bool hasFree = false;
            if (!is3D && sound->Vt->GetSoundType(sound) != 1) priority = runtime = 99999.9f;

            EnbHeapDynamicVector<nint>* handles = is3D ? &self->SampleHandles3D : &self->SampleHandles;
            for (int i = 0; i < handles->ActiveCount; i++)
            {
                nint handle = handles->Vector[i];
                if (handle == 0) continue;
                var other = (EnbAudibleSound*)(is3D ? EnbMiles.Device.AIL_3D_user_data(handle, 0) : EnbMiles.Device.AIL_sample_user_data(handle, 0));
                if (other == null)
                {
                    if (hasFree) continue;
                    free = handle;
                    hasFree = true;
                    continue;
                }
                if (!is3D && other->Vt->GetSoundType(other) != 1) continue;
                float otherRuntime = other->Vt->GetRuntimePriority(other);
                if (sound->Group != -1 && sound->Group == other->Group)
                {
                    groupCount++;
                    if (!(otherRuntime >= groupRuntime))
                    {
                        groupHandle = handle;
                        groupLowest = other;
                        groupRuntime = otherRuntime;
                    }
                }
                float otherPriority = other->Vt->GetPriority(other);
                if (!(otherPriority >= priority) || (otherPriority == priority && !(otherRuntime > runtime)))
                {
                    lowest = other;
                    priority = otherPriority;
                    lowestHandle = handle;
                    runtime = otherRuntime;
                }
            }

            if (groupCount >= sound->GroupLimit)
            {
                if (groupLowest == null) return -1;
                groupLowest->Vt->FreeMilesHandle(groupLowest);
                return groupHandle;
            }
            if (!hasFree && lowest != null)
            {
                lowest->Vt->FreeMilesHandle(lowest);
                free = lowestHandle;
            }
            return free;
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }
}
