using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>An entry of the table of buffers.</summary>
public unsafe struct EnbCachedSoundBuffer
{
    /// <summary>+0: a copy of the name it was asked for by.</summary>
    public byte* Name;
    /// <summary>+4: counted.</summary>
    public EnbSoundBufferClass* Buffer;
}

/// <summary>+0x16C: the table of buffers, by the low 8 bits of the name's CRC.</summary>
[InlineArray(256)]
public struct EnbCachedSoundBuffers
{
    private EnbHeapDynamicVector<EnbCachedSoundBuffer> _first;
}

// The engine object, fourth part: the frame, the playlists, the buffers, and the sounds it makes.
public unsafe partial struct EnbWWAudioClass
{
    /// <summary>009F1150(milliseconds, 0 for what the frame took): once a frame, on the game's thread. The sounds that ended leave the playlists, the scene looks
    /// what is in reach, each sound that plays goes on, and the objects that sounds held are released.
    /// <para>Its callers besides 0043FAA0: 00679ABB and 007ECFF4. vt+8 of the scene is left out, it only collects logical sounds.</para></summary>
    public static void OnFrameUpdate(EnbWWAudioClass* self, uint milliseconds)
    {
        ReleaseCompletedSounds(self);
        uint elapsed = milliseconds;
        if (elapsed == 0) elapsed = (uint)FrameTime();
        if (self->CurrentPlaylist == 0 && self->Scene != null) self->Scene->Vt->OnFrameUpdate(self->Scene, milliseconds);
        for (int i = 0; i < self->Playlists[self->CurrentPlaylist].ActiveCount; i++)
        {
            var sound = (EnbSoundSceneObj*)self->Playlists[self->CurrentPlaylist].Vector[i];
            sound->Vt->OnFrameUpdate(sound, elapsed);
        }
        EnbSoundSceneObj.ReleaseObjects();
    }

    /// <summary>00BFAE3C - 00BFAE40, what the frame took. The two are kept with the graphics host; while there is none no time goes by, and a fade waits.</summary>
    internal static int FrameTime() => EnbW3DAssetManager.Instance?.Dx8 is { } dx8 ? (int)(dx8.TextureClock - dx8.PreviousTextureClock) : 0;

    /// <summary>009F0C50: the sounds that stopped since the last time, and were not started again, leave their playlist, which releases them. Then one that has no voice
    /// may get one.</summary>
    private static void ReleaseCompletedSounds(EnbWWAudioClass* self)
    {
        if (self->CompletedSounds.ActiveCount <= 0) return;
        for (int i = 0; i < self->CompletedSounds.ActiveCount; i++)
        {
            var sound = (EnbAudibleSound*)self->CompletedSounds.Vector[i];
            if (sound->Vt->GetState(sound) != 0) continue;
            bool found = false;
            for (int p = 0; p < 3 && !found; p++)
            {
                ref EnbHeapDynamicVector<nint> list = ref self->Playlists[p];
                for (int k = 0; k < list.ActiveCount && !found; k++)
                {
                    if (list.Vector[k] != (nint)sound) continue;
                    list.Delete(k);
                    EnbSoundSceneObj.ReleaseRef(&sound->Base);
                    found = true;
                }
            }
        }
        EmptyKeepingRoom(&self->CompletedSounds);
        ReadmitSound(self);
    }

    /// <summary>009F0FE0: of the sounds that play without a voice and are not culled the one with the highest priority, when its group has room.</summary>
    private static void ReadmitSound(EnbWWAudioClass* self)
    {
        EnbAudibleSound* best = null;
        float highest = 0f;
        for (int i = 0; i < self->Playlists[self->CurrentPlaylist].ActiveCount; i++)
        {
            var sound = (EnbAudibleSound*)self->Playlists[self->CurrentPlaylist].Vector[i];
            if (sound->Vt->GetHandle(sound) != null || sound->Base.Vt->IsSoundCulled(&sound->Base)) continue;
            if (!(sound->Vt->GetPriority(sound) > highest)) continue;
            int limit = sound->GroupLimit;
            if (CountOfGroup(self, sound) >= limit) continue;
            best = sound;
            highest = sound->Vt->GetPriority(sound);
        }
        if (best != null) best->Vt->AllocateMilesHandle(best);
    }

    /// <summary>009F1090: how many voices of its kind (2D for class 1, else 3D) sounds of its group have.</summary>
    private static int CountOfGroup(EnbWWAudioClass* self, EnbAudibleSound* sound)
    {
        if (sound == null) return 0;
        int count = 0;
        bool is3D = sound->Vt->GetClassNumber(sound) != 1;
        EnbHeapDynamicVector<nint>* handles = is3D ? &self->SampleHandles3D : &self->SampleHandles;
        for (int i = 0; i < handles->ActiveCount; i++)
        {
            nint handle = handles->Vector[i];
            if (handle == 0) continue;
            var other = (EnbAudibleSound*)(is3D ? EnbMiles.Device.AIL_3D_user_data(handle, 0) : EnbMiles.Device.AIL_sample_user_data(handle, 0));
            if (other != null && sound->Group != -1 && sound->Group == other->Group) count++;
        }
        return count;
    }

    /// <summary>009F0B00(playlist), and inline: each of its sounds stops and leaves the scene.</summary>
    private static void FlushPlaylist(EnbWWAudioClass* self, int playlist)
    {
        for (int i = 0; i < self->Playlists[playlist].ActiveCount; i++)
        {
            var sound = (EnbAudibleSound*)self->Playlists[playlist].Vector[i];
            if (sound == null) continue;
            sound->Vt->Stop(sound, true);
            sound->Base.Vt->RemoveFromScene(&sound->Base);
        }
        ReleaseCompletedSounds(self);
        EmptyKeepingRoom((EnbHeapDynamicVector<nint>*)&self->Playlists + playlist);
    }

    /// <summary>009F0B80, from 0043FA80.</summary>
    public static void FlushPlaylists(EnbWWAudioClass* self)
    {
        FlushPlaylist(self, 0);
        FlushPlaylist(self, 1);
    }

    /// <summary>009F4720: the sounds that waited while the world was drawn for the first time play.</summary>
    public static void LeaveRenderGate(EnbWWAudioClass* self)
    {
        self->IsRenderGateSet = false;
        for (int i = 0; i < self->Playlists[self->CurrentPlaylist].ActiveCount; i++)
        {
            var sound = (EnbAudibleSound*)self->Playlists[self->CurrentPlaylist].Vector[i];
            sound->Vt->Resume(sound);
        }
    }

    // ---- The buffers. ----

    // 009E53A0(name, 0) & 0xFF.
    private static int BucketOf(byte* name)
    {
        ReadOnlySpan<byte> text = MemoryMarshal.CreateReadOnlySpanFromNullTerminated(name);
        Span<char> wide = text.Length <= 512 ? stackalloc char[text.Length] : new char[text.Length];
        System.Text.Encoding.Latin1.GetChars(text, wide);
        return (int)(EnbW3DAssetManager.HashName(wide) & 0xFF);
    }

    // lstrcmpiA, for the letters file names have.
    private static bool SameName(byte* a, byte* b)
    {
        for (; ; a++, b++)
        {
            int x = *a, y = *b;
            if (x is >= 'A' and <= 'Z') x += 32;
            if (y is >= 'A' and <= 'Z') y += 32;
            if (x != y) return false;
            if (x == 0) return true;
        }
    }

    /// <summary>009EF7A0(name): counted for the caller, or null.</summary>
    private static EnbSoundBufferClass* FindBuffer(EnbWWAudioClass* self, byte* name)
    {
        if (name == null) return null;
        ref EnbHeapDynamicVector<EnbCachedSoundBuffer> bucket = ref self->Buffers[BucketOf(name)];
        for (int i = 0; i < bucket.ActiveCount; i++)
        {
            if (!SameName(bucket.Vector[i].Name, name)) continue;
            EnbSoundBufferClass* buffer = bucket.Vector[i].Buffer;
            EnbHeapRefCountClass.AddRef(&buffer->Counted);
            return buffer;
        }
        return null;
    }

    /// <summary>009EFA80(file, name, for a 3D sound): a file of more than 20000 bytes, for a 3D sound 200000, is a stream. What loads goes into the table,
    /// where it stays until all are flushed. Counted for the caller.</summary>
    private static EnbSoundBufferClass* CreateBuffer(EnbWWAudioClass* self, IEnbFileClass file, byte* name, bool is3D)
    {
        int most = is3D ? self->StreamFrom3D : self->StreamFrom;
        bool streams = file.Size() > most;
        var memory = EnbRetailHeap.AllocateMemory<EnbSoundBufferClass>();
        EnbSoundBufferClass* buffer = streams ? EnbStreamSoundBufferClass.Construct(memory) : EnbSoundBufferClass.Construct(memory);
        bool loaded = buffer->Vt->LoadFromFileObject(buffer, file);
        buffer->Vt->SetFileName(buffer, name);   // a stream is opened by it, and Miles knows an MP3 by it
        if (!loaded)
        {
            EnbHeapRefCountClass.ReleaseRef(&buffer->Counted);
            return null;
        }
        if (name == null) return buffer;
        ref EnbHeapDynamicVector<EnbCachedSoundBuffer> bucket = ref self->Buffers[BucketOf(name)];
        EnbHeapRefCountClass.AddRef(&buffer->Counted);   // 009EFC00
        bucket.Add(new EnbCachedSoundBuffer { Name = EnbRuntimeHeap.StrDup(name), Buffer = buffer });
        self->BufferBytes += buffer->Vt->GetRawLength(buffer);
        return buffer;
    }

    /// <summary>009EF0B0: the table lets its buffers go; a sound that has one keeps it. 0075138E does it when a sector is left.</summary>
    public static void FlushBuffers(EnbWWAudioClass* self)
    {
        for (int b = 0; b < 256; b++)
        {
            ref EnbHeapDynamicVector<EnbCachedSoundBuffer> bucket = ref self->Buffers[b];
            for (int i = 0; i < bucket.ActiveCount; i++)
            {
                EnbCachedSoundBuffer* entry = bucket.Vector + i;
                EnbRuntimeHeap.Free(entry->Name);
                entry->Name = null;
                if (entry->Buffer != null) EnbHeapRefCountClass.ReleaseRef(&entry->Buffer->Counted);
                entry->Buffer = null;
            }
            int room = bucket.VectorMax;
            bucket.Clear();
            bucket.Resize(room);
        }
        self->BufferBytes = 0;
    }

    // ---- The sounds. ----

    /// <summary>009EFEC0(file name): a 2D sound, counted for the caller; null without sound, without a name or when there is no such file. One whose file does not load
    /// is made all the same and stays silent.
    /// <para>Retail makes a file object each time, also for a buffer it has; so does this (recorded in managed-exceptions.md).</para></summary>
    public static EnbAudibleSound* CreateSoundEffect(EnbWWAudioClass* self, byte* name)
    {
        if (IsDisabledNow(self) || name == null) return null;
        EnbAudibleSound* sound = null;
        IEnbFileClass? file = GetFile(name);
        if (file != null && file.IsAvailable(0))
        {
            sound = EnbAudibleSound.Construct(EnbRetailHeap.AllocateMemory<EnbAudibleSound>());
            if (!IsDisabledNow(self))
            {
                EnbSoundBufferClass* buffer = FindBuffer(self, name);
                if (buffer == null) buffer = CreateBuffer(self, file, name, false);
                sound->Vt->SetBuffer(sound, buffer);
                if (buffer != null) EnbHeapRefCountClass.ReleaseRef(&buffer->Counted);
            }
        }
        ReturnFile(file);
        return sound;
    }

    /// <summary>009F0350(file name, kind): a sound with a place, counted for the caller. One that Miles can place itself (not a stream, one channel, PCM) goes on a 3D
    /// sample, unless the kind is 4; any other, and one without a file, on a 2D sample whose volume and side the client works out.</summary>
    public static EnbSound3D* Create3DSound(EnbWWAudioClass* self, byte* name, int kind)
    {
        if (IsDisabledNow(self) || name == null) return null;
        EnbSoundBufferClass* buffer = FindBuffer(self, name);
        if (buffer == null)
        {
            IEnbFileClass? file = GetFile(name);
            if (file != null && file.IsAvailable(0)) buffer = CreateBuffer(self, file, name, true);
            ReturnFile(file);
        }
        EnbSound3D* sound;
        if (kind != 4 && buffer != null && buffer->Vt->GetFormat(buffer) == 1 && buffer->Vt->GetChannels(buffer) == 1 && !buffer->Vt->IsStreaming(buffer))
            sound = EnbSound3D.Construct(EnbRetailHeap.AllocateMemory<EnbSound3D>());
        else sound = (EnbSound3D*)EnbSoundPseudo3D.Construct(EnbRetailHeap.AllocateMemory<EnbSoundPseudo3D>());
        sound->Base.Vt->SetBuffer(&sound->Base, buffer);
        if (buffer != null) EnbHeapRefCountClass.ReleaseRef(&buffer->Counted);
        return sound;
    }
}
