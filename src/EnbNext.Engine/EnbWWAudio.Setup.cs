using System.Runtime.InteropServices;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// The engine object, second part: how it is made, set up and ended, the volumes, the background.
public unsafe partial struct EnbWWAudioClass
{
    private static bool s_checkDisabled = true;   // 00BCB378
    private static bool s_isDisabled;             // 00C404E8

    /// <summary>009EE9B0(disabled): the fields, Miles started, the scene. The caller gives 0 (0043E8D0).
    /// <para>Left out: the event 00C404DC and the critical section 00C40518. The first is waited for by 009F2940 behind the timer +0x38, which nothing makes;
    /// the second is only made and deleted.</para></summary>
    public static EnbWWAudioClass* Construct(EnbWWAudioClass* self, bool disabled)
    {
        ConstructFields(self);
        self->IsDisabled = disabled;
        if (!disabled) EnbMiles.Device.AIL_startup();
        if (!disabled) self->Scene = EnbSoundSceneClass.Construct(EnbRetailHeap.AllocateMemory<EnbSoundSceneClass>());
        self->StreamFrom3D *= 2;   // FILD, FADD ST0, chop
        return self;
    }

    /// <summary>009EEE40, vt+0. The delayed release is ended first and waited for, at most 20 s: from then on every release is done at once, the ones of the
    /// shut-down too. When the wait runs out nothing else changes, here or in retail: its thread then goes on by itself.</summary>
    public static void Destruct(EnbWWAudioClass* self)
    {
        EnbSoundDelayedRelease.Stop(20000);
        Shutdown(self);
        self->DefaultVolumes.Dispose();
        self->DefaultVolumes = default;
        DestructFields(self);
    }

    /// <summary>009F26A0, and inline in 009F2740, 009EFEC0 and 009F0350: no sound at all, by the constructor, the option -NOAUDIO of the command line or the
    /// registry (Disabled in SOFTWARE\Westwood\WWAudio). The two are looked at once.</summary>
    public static bool IsDisabledNow(EnbWWAudioClass* self)
    {
        if (s_checkDisabled)
        {
            s_checkDisabled = false;
            var arguments = new EnbCommandLineIterator();
            arguments.Reset(0, 0);
            if (arguments.NextArgMatch("-NOAUDIO"u8.ToArray()) != null) s_isDisabled = true;
            var key = new EnbRegistryClass(@"SOFTWARE\Westwood\WWAudio", true);
            if (key.IsValid && key.GetInt("Disabled", 0) == 1) s_isDisabled = true;
            key.Close();
        }
        return self->IsDisabled || s_isDisabled;
    }

    /// <summary>Tests only: as before the first question of the process, or answered.</summary>
    internal static void SetDisabled(bool? disabled)
    {
        s_checkDisabled = disabled == null;
        s_isDisabled = disabled == true;
    }

    /// <summary>009F2740(registry key).</summary>
    public static void Initialize(EnbWWAudioClass* self, string registryPath)
    {
        if (!IsDisabledNow(self))
        {
            ReadSettings(self, registryPath);
            nint next = 0;
            byte* name = null;
            nint filter;
            // No filter is used: the class that would, FilteredSoundClass, is not reached.
            if (EnbMiles.Device.AIL_enumerate_filters(&next, &filter, &name) == 0) filter = -1;
            self->Filter = filter;
            self->WantedMusicVolume = self->MusicVolume;
            self->WantedEffectVolume = self->EffectVolume;
        }
        EnbMiles.Device.AIL_set_file_callbacks(&OpenFile, &CloseFile, &SeekFile, &ReadFile);
    }

    /// <summary>009F3940(registry key) with 009F3AD0 inline: the settings, then the devices closed and opened with them.
    /// <para>In retail nothing is opened when the key can neither be opened nor made. That does not happen to client.exe: Windows gives a program of its kind
    /// a key of its own there when it may not write the real one. This program gets a refusal instead, so here the values that cannot be read are the defaults and the
    /// devices are opened all the same. The value "device name" is not read: there is one 3D provider, which is taken whatever it says.</para>
    /// <para>Nor are "music enabled", "sound enabled" and "dialog enabled", which only E&amp;BConfig can change: a player who switched one off there would have no way back in the game. The volumes of the options do that.</para></summary>
    private static void ReadSettings(EnbWWAudioClass* self, string registryPath)
    {
        var key = new EnbRegistryClass(registryPath, true);
        if (!key.IsValid) key = new EnbRegistryClass(registryPath, false);
        bool stereo = key.GetInt("stereo", 1) == 1;
        int bits = key.GetInt("bits", 16), rate = key.GetInt("hertz", 44100);
        self->IsMusicOn = self->AreEffectsOn = self->IsDialogOn = true;
        self->IsCinematicOn = key.GetInt("cinematic enabled", 1) == 1;
        ReadDefaultVolumes(self, out int music, out int effects, out int dialog, out int cinematic);
        self->MusicVolume = Held(key.GetInt("music volume", music) * 0.01f);
        self->EffectVolume = Held(key.GetInt("sound volume", effects) * 0.01f);
        self->DialogVolume = Held(key.GetInt("dialog volume", dialog) * 0.01f);
        self->CinematicVolume = Held(key.GetInt("cinematic volume", cinematic) * 0.01f);
        self->SpeakerType = key.GetInt("speaker type", 0);
        key.Close();

        ReleaseProviders(self);
        CloseDevices(self);
        OpenDriver(self, stereo, bits, rate);
        FindProviders(self);
        // 009F3A51 .. 009F3A93 looks for the provider with the device's name in the registry and takes it: see above.
        if (self->Provider != 0) EnbMiles.Device.AIL_set_3D_speaker_type(self->Provider, self->SpeakerType);
        self->WantedMusicVolume = self->MusicVolume;
        self->WantedEffectVolume = self->EffectVolume;
    }

    /// <summary>009F4DA0: WWAudio.ini, or Data\WWAudio.ini, read once; hundredths.</summary>
    private static void ReadDefaultVolumes(EnbWWAudioClass* self, out int music, out int effects, out int dialog, out int cinematic)
    {
        if (self->DefaultVolumes.IsNull)
        {
            var made = new EnbIniClass();
            self->DefaultVolumes = made;
            if (!made.LoadFile(Files, "WWAudio.ini")) made.LoadFile(Files, @"Data\WWAudio.ini");
        }
        var ini = self->DefaultVolumes;
        music = Math.Clamp(ini.GetInt("Default Volume"u8, "MUSIC_VOLUME"u8, 31), 0, 100);
        effects = Math.Clamp(ini.GetInt("Default Volume"u8, "SOUND_VOLUME"u8, 43), 0, 100);
        dialog = Math.Clamp(ini.GetInt("Default Volume"u8, "DIALOG_VOLUME"u8, 50), 0, 100);
        cinematic = Math.Clamp(ini.GetInt("Default Volume"u8, "CINEMATIC_VOLUME"u8, 100), 0, 100);
    }

    /// <summary>009F2940. Everything stops, then what Miles gave goes back. Left out: the timer +0x38, which nothing makes, and the background music +0x48,
    /// which only 009F4420 with a name would make, and both its callers give none.</summary>
    private static void Shutdown(EnbWWAudioClass* self)
    {
        FlushPlaylist(self, 0);
        FlushPlaylist(self, 1);
        if (self->Scene != null) self->Scene->Vt->Flush(self->Scene);
        EnbSoundSceneObj.ReleaseObjects();
        FlushBuffers(self);
        FreeHandlesOfSounds(self, false);
        FreeHandlesOfSounds(self, true);
        ReleaseSampleHandles(self);
        Release3DSampleHandles(self);
        ReleaseProviders(self);
        if (self->Scene != null)
        {
            self->Scene->Vt->ScalarDeletingDestructor(self->Scene, 1);
            self->Scene = null;
        }
        CloseDevices(self);
        EnbMiles.Device.AIL_shutdown();
    }

    // ---- The volumes: each new one is heard at once by the sounds of its type. ----

    // FLD 1, FCOMP: above 1, or no number, is 1; below 0 is 0.
    private static float Held(float value)
    {
        if (!(value <= 1f)) value = 1f;
        return value < 0f ? 0f : value;
    }

    private static void UpdateVolumes(EnbWWAudioClass* self, int type)
    {
        for (int i = 0; i < self->Playlists[self->CurrentPlaylist].ActiveCount; i++)
        {
            var sound = (EnbAudibleSound*)self->Playlists[self->CurrentPlaylist].Vector[i];
            if (sound->Vt->GetSoundType(sound) == type) sound->Vt->UpdateVolume(sound);
        }
    }

    /// <summary>009F2480. In the background it is not taken.</summary>
    public static void SetMusicVolume(EnbWWAudioClass* self, float volume)
    {
        if (self->IsInBackground) return;
        self->WantedMusicVolume = self->MusicVolume = Held(volume);
        UpdateVolumes(self, 0);
    }

    /// <summary>009F23A0.</summary>
    public static void SetEffectVolume(EnbWWAudioClass* self, float volume)
    {
        if (self->IsInBackground) return;
        self->WantedEffectVolume = self->EffectVolume = Held(volume);
        UpdateVolumes(self, 1);
    }

    /// <summary>009F2240.</summary>
    public static void SetDialogVolume(EnbWWAudioClass* self, float volume)
    {
        if (self->IsInBackground) return;
        self->DialogVolume = Held(volume);
        UpdateVolumes(self, 2);
    }

    /// <summary>009F4C50(the game lost the focus): silence but for the cinematics. Back in the foreground the volumes come up again by the steps of the game's options
    /// (0043FAA0).</summary>
    public static void SetInBackground(EnbWWAudioClass* self, bool background)
    {
        if (background && !self->IsInBackground)
        {
            self->WantedEffectVolume = self->EffectVolume = 0f;
            UpdateVolumes(self, 1);
            self->WantedMusicVolume = self->MusicVolume = 0f;
            UpdateVolumes(self, 0);
            self->DialogVolume = 0f;
            UpdateVolumes(self, 2);
        }
        self->IsInBackground = background;
    }

    // ---- The files. ----

    /// <summary>+0x44: the engine's own file factory. Retail always has null there (0043E8D0).</summary>
    public static IEnbFileFactory? OwnFiles;

    // 009F3670 and 009F3690. Any thread of the sound may ask, whether a graphics host is there or not.
    internal static IEnbFileFactory Files => OwnFiles ?? EnbGameFiles.Factory;

    /// <summary>009F3670(name).</summary>
    private static IEnbFileClass? GetFile(byte* name) =>
        Files.GetFile(System.Text.Encoding.Latin1.GetString(MemoryMarshal.CreateReadOnlySpanFromNullTerminated(name)));

    /// <summary>009F3690(file): retail deletes it, which closes it.</summary>
    private static void ReturnFile(IEnbFileClass? file)
    {
        if (file == null) return;
        try { file.Close(); }
        finally { Files.ReturnFile(file); }
    }

    private static IEnbFileClass FileOf(nint handle) => (IEnbFileClass)GCHandle.FromIntPtr(handle).Target!;

    // The four Miles calls: 009F40B0, 009F4100, 009F4130, 009F4190. The handle is the file object. The caller of the first is the game's thread, of the others
    // whoever has the stream just then: the mixing thread too.
    private static uint OpenFile(byte* name, nint* handle)
    {
        try
        {
            if (EnbWWAudio.Engine == null || GetFile(name) is not { } file) return 0;
            if (file.Open(1) == 0) return 0;
            *handle = GCHandle.ToIntPtr(GCHandle.Alloc(file));
            return 1;
        }
        catch (Exception e)
        {
            EnbProblemReports.Report("Sound file", e.ToString());
            return 0;
        }
    }

    // Retail asks for the engine first and leaves the file open without one; Miles closes its streams before that (009F2940). Nothing is thrown: the one who closes
    // may be the mixing thread or that of the delayed release.
    private static void CloseFile(nint handle)
    {
        if (handle == 0) return;
        try { ReturnFile(FileOf(handle)); }
        catch (Exception e) { EnbProblemReports.Report("Sound file", e.ToString()); }
        finally { GCHandle.FromIntPtr(handle).Free(); }
    }

    private static int SeekFile(nint handle, int offset, uint origin) => handle == 0 ? 0 : FileOf(handle).Seek(offset, origin is 0 or 2 ? (int)origin : 1);

    private static uint ReadFile(nint handle, void* to, uint bytes) => handle == 0 ? 0 : (uint)FileOf(handle).Read(new Span<byte>(to, (int)bytes));
}
