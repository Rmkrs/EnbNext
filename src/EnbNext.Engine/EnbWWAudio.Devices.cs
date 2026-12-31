using System.Runtime.InteropServices;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>A 3D provider that can be opened (8 bytes of AllocateMemory, 009F1850).</summary>
public unsafe struct EnbSoundProvider
{
    /// <summary>+0.</summary>
    public nint Id;
    /// <summary>+4: a copy.</summary>
    public byte* Name;
}

// The engine object, third part: the 2D driver and the 3D provider with their voices. Every AIL_lock of retail is given back in a finally.
public unsafe partial struct EnbWWAudioClass
{
    // Clear and Resize to the room it had (vt+0xC, vt+8): 009F5F00, 009F61D0, 009F6450 and inline.
    private static void EmptyKeepingRoom(EnbHeapDynamicVector<nint>* list)
    {
        int room = list->VectorMax;
        list->Clear();
        list->Resize(room);
    }

    /// <summary>009F21A0, 009F21F0 and inline: the sounds that have a voice of Miles let it go.</summary>
    private static void FreeHandlesOfSounds(EnbWWAudioClass* self, bool is3D)
    {
        EnbHeapDynamicVector<nint>* handles = is3D ? &self->SampleHandles3D : &self->SampleHandles;
        for (int i = 0; i < handles->ActiveCount; i++)
        {
            nint handle = handles->Vector[i];
            if (handle == 0) continue;
            var sound = (EnbAudibleSound*)(is3D ? EnbMiles.Device.AIL_3D_user_data(handle, 0) : EnbMiles.Device.AIL_sample_user_data(handle, 0));
            if (sound != null) sound->Vt->FreeMilesHandle(sound);
        }
    }

    /// <summary>009F11E0.</summary>
    private static void ReleaseSampleHandles(EnbWWAudioClass* self)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            for (int i = 0; i < self->SampleHandles.ActiveCount; i++)
                if (self->SampleHandles.Vector[i] != 0) EnbMiles.Device.AIL_release_sample_handle(self->SampleHandles.Vector[i]);
            EmptyKeepingRoom(&self->SampleHandles);
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009F2010.</summary>
    private static void Release3DSampleHandles(EnbWWAudioClass* self)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            for (int i = 0; i < self->SampleHandles3D.ActiveCount; i++)
                if (self->SampleHandles3D.Vector[i] != 0) EnbMiles.Device.AIL_release_3D_sample_handle(self->SampleHandles3D.Vector[i]);
            EmptyKeepingRoom(&self->SampleHandles3D);
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    private static void CloseProvider(EnbWWAudioClass* self)
    {
        if (self->Provider == 0) return;
        EnbMiles.Device.AIL_close_3D_provider(self->Provider);
        self->Provider = 0;
    }

    /// <summary>Inline in 009EF140 (twice), 009F2940 and 009F3940: the voices, the provider and the driver go.</summary>
    private static void CloseDevices(EnbWWAudioClass* self)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            EnbMiles.Device.AIL_lock();
            try
            {
                FreeHandlesOfSounds(self, true);
                Release3DSampleHandles(self);
                CloseProvider(self);
            }
            finally { EnbMiles.Device.AIL_unlock(); }
            FreeHandlesOfSounds(self, false);
            ReleaseSampleHandles(self);
            if (self->Driver != 0)
            {
                EnbMiles.Device.AIL_waveOutClose(self->Driver);
                self->Driver = 0;
            }
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009EF3E0(stereo, bits, rate): half the rate, and again, while the driver does not open, down to 11025 or less.</summary>
    private static void OpenDriver(EnbWWAudioClass* self, bool stereo, int bits, int rate)
    {
        ushort channels = (ushort)(stereo ? 2 : 1);
        var format = new EnbMilesWaveFormat
        {
            FormatTag = 1,
            Channels = channels,
            SamplesPerSecond = (uint)rate,
            AverageBytesPerSecond = (uint)(channels * bits) * (uint)rate >> 3,
            BlockAlign = (ushort)(channels * bits >> 3),
            BitsPerSample = (ushort)bits,
        };
        int opened = OpenDriver(self, &format);
        while (opened == 0 && format.SamplesPerSecond >= 11025)
        {
            format.SamplesPerSecond >>= 1;
            format.AverageBytesPerSecond = (uint)channels * format.SamplesPerSecond * (uint)bits >> 3;
            opened = OpenDriver(self, &format);
        }
    }

    /// <summary>009EF140(format): 1 opened, 2 opened in the second way (preference 15), 0 not at all. Then the voices, and the sounds that play in two
    /// dimensions get one again.</summary>
    private static int OpenDriver(EnbWWAudioClass* self, EnbMilesWaveFormat* format)
    {
        IEnbMilesDevice miles = EnbMiles.Device;
        miles.AIL_lock();
        try
        {
            self->Rate = (int)format->SamplesPerSecond;
            self->Bits = (int)((format->AverageBytesPerSecond << 3) / (format->Channels * format->SamplesPerSecond));
            self->IsStereo = format->Channels > 1;
            CloseDevices(self);

            int result = 1;
            miles.AIL_set_preference(0x12, 0);
            miles.AIL_set_preference(0xF, 0);
            bool again;
            if (miles.AIL_waveOutOpen(&self->Driver, null, 0, format) != 0) again = true;
            else
            {
                // A field of the driver object: 1 for a DirectSound that is only emulated.
                again = self->Driver != 0 && *(int*)(self->Driver + 0xA8) == 1;
                if (again) miles.AIL_waveOutClose(self->Driver);
            }
            if (again)
            {
                miles.AIL_set_preference(0xF, 1);
                if (miles.AIL_waveOutOpen(&self->Driver, null, 0, format) != 0)
                {
                    CloseDevices(self);
                    return 0;
                }
                result = 2;
            }

            miles.AIL_lock();
            try
            {
                ReleaseSampleHandles(self);
                if (self->Driver != 0)
                {
                    for (int i = 0; i < self->MostSamples; i++)
                    {
                        nint handle = miles.AIL_allocate_sample_handle(self->Driver);
                        if (handle == 0) continue;
                        miles.AIL_set_sample_user_data(handle, 0, 0);
                        self->SampleHandles.Add(handle);
                    }
                    self->MostSamples = self->SampleHandles.ActiveCount;
                }
            }
            finally { miles.AIL_unlock(); }

            for (int i = 0; i < self->Playlists[self->CurrentPlaylist].ActiveCount; i++)
            {
                var sound = (EnbAudibleSound*)self->Playlists[self->CurrentPlaylist].Vector[i];
                if (sound->Vt->GetClassNumber(sound) is not (1 or 4 or 5)) continue;
                sound->Vt->FreeMilesHandle(sound);
                sound->Vt->AllocateMilesHandle(sound);
            }
            return result;
        }
        finally { miles.AIL_unlock(); }
    }

    /// <summary>009F1850: the providers that can be opened, then the first one there is of DirectSound, EAX, Fast, A3D and Dolby, else the first of the list.</summary>
    private static void FindProviders(EnbWWAudioClass* self)
    {
        IEnbMilesDevice miles = EnbMiles.Device;
        miles.AIL_lock();
        try
        {
            nint next = 0, id = 0;
            byte* name = null;
            while (miles.AIL_enumerate_3D_providers(&next, &id, &name) > 0)
            {
                if (miles.AIL_open_3D_provider(id) != 0)
                {
                    miles.AIL_last_error();
                    continue;
                }
                var provider = EnbRetailHeap.AllocateMemory<EnbSoundProvider>();
                provider->Id = id;
                provider->Name = EnbRuntimeHeap.StrDup(name);
                self->Providers.Add((nint)provider);
                miles.AIL_close_3D_provider(id);
            }
            int found = FindProvider(self, "DirectSound"u8);
            if (found < 0) found = FindProvider(self, "EAX"u8);
            if (found < 0) found = FindProvider(self, "Fast"u8);
            if (found < 0) found = FindProvider(self, "A3D"u8);
            if (found < 0) found = FindProvider(self, "Dolby"u8);
            if (found < 0)
            {
                if (self->Providers.ActiveCount <= 0) return;
                found = 0;
            }
            var taken = (EnbSoundProvider*)self->Providers.Vector[found];
            SelectProvider(self, taken->Name, taken->Id);
        }
        finally { miles.AIL_unlock(); }
    }

    /// <summary>009F1E60: the first whose name has the text in it, -1 for none.</summary>
    private static int FindProvider(EnbWWAudioClass* self, ReadOnlySpan<byte> text)
    {
        for (int i = 0; i < self->Providers.ActiveCount; i++)
        {
            var provider = (EnbSoundProvider*)self->Providers.Vector[i];
            if (provider != null && provider->Name != null && MemoryMarshal.CreateReadOnlySpanFromNullTerminated(provider->Name).IndexOf(text) >= 0) return i;
        }
        return -1;
    }

    /// <summary>009F1BA0(name, id): the old provider's voices and itself go, the new one is opened and gives as many as it has, at most 16. The copy of the name,
    /// +0xBC, is left out: nothing that is reached reads it.</summary>
    private static bool SelectProvider(EnbWWAudioClass* self, byte* name, nint id)
    {
        IEnbMilesDevice miles = EnbMiles.Device;
        if (id == 0 || id == self->Provider) return false;
        miles.AIL_lock();
        try
        {
            FreeHandlesOfSounds(self, true);
            Release3DSampleHandles(self);
            CloseProvider(self);
        }
        finally { miles.AIL_unlock(); }
        if (miles.AIL_open_3D_provider(id) != 0) return true;
        self->Provider = id;
        self->Scene->Vt->InitializeListener(self->Scene);
        miles.AIL_lock();
        try
        {
            Release3DSampleHandles(self);
            for (int i = 0; i < self->MostSamples3D; i++)
            {
                nint handle = miles.AIL_allocate_3D_sample_handle(self->Provider);
                if (handle == 0) continue;
                miles.AIL_set_3D_user_data(handle, 0, 0);
                self->SampleHandles3D.Add(handle);
            }
        }
        finally { miles.AIL_unlock(); }
        miles.AIL_set_3D_speaker_type(id, 0);
        // Retail makes a copy of the name in small letters and then looks into the name itself, so "EAX" is not found.
        self->EffectsLevel = name != null && MemoryMarshal.CreateReadOnlySpanFromNullTerminated(name).IndexOf("eax"u8) >= 0 ? 1f : 0f;
        return true;
    }

    /// <summary>009F1A10.</summary>
    private static void ReleaseProviders(EnbWWAudioClass* self)
    {
        EnbMiles.Device.AIL_lock();
        try
        {
            FreeHandlesOfSounds(self, true);
            Release3DSampleHandles(self);
            for (int i = 0; i < self->Providers.ActiveCount; i++)
            {
                var provider = (EnbSoundProvider*)self->Providers.Vector[i];
                if (provider == null) continue;
                EnbRuntimeHeap.Free(provider->Name);
                EnbRetailHeap.FreeMemory(provider);
            }
            CloseProvider(self);
            EmptyKeepingRoom(&self->Providers);
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }

    /// <summary>009F49D0 and 009F4A20: the sound that has a voice, for the list of voices of the debug view (00750260). One behind the last is asked for in
    /// retail too; here that is none.</summary>
    public static EnbAudibleSound* SoundOfVoice(EnbWWAudioClass* self, int index, bool is3D)
    {
        EnbHeapDynamicVector<nint>* handles = is3D ? &self->SampleHandles3D : &self->SampleHandles;
        if (index < 0 || index >= handles->ActiveCount) return null;
        EnbMiles.Device.AIL_lock();
        try
        {
            nint handle = handles->Vector[index];
            if (handle == 0) return null;
            return (EnbAudibleSound*)(is3D ? EnbMiles.Device.AIL_3D_user_data(handle, 0) : EnbMiles.Device.AIL_sample_user_data(handle, 0));
        }
        finally { EnbMiles.Device.AIL_unlock(); }
    }
}
