using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// The one speech that plays, the game's volumes and its sound frame.
public static unsafe partial class EnbSoundLibrary
{
    // 00BDAC6C: the speech that plays, counted; 00BDAC70: the definition of the next; 00BDAC74: its name. With a next one the name is there always, the definition
    // when sounds.ini has it.
    private static EnbAudibleSound* s_dialog;
    private static EnbSoundDefinition* s_nextDefinition;
    private static byte* s_nextName;

    private static void LetDialogGo()
    {
        EnbHeapRefCountClass.ReleaseRef(&s_dialog->Base.Counted);
        s_dialog = null;
    }

    private static void SetNextName(ReadOnlySpan<byte> name)
    {
        if (s_nextName != null) EnbRetailHeap.FreeMemory(s_nextName);
        s_nextName = null;
        if (name.IsEmpty) return;
        s_nextName = (byte*)EnbRetailHeap.AllocateMemory((uint)name.Length + 1);   // DuplicateCString 009D05B0
        name.CopyTo(new Span<byte>(s_nextName, name.Length));
        s_nextName[name.Length] = 0;
    }

    // A speech that sounds.ini does not have: a file with the speech volume.
    private static EnbAudibleSound* PlaySpeechFile(ReadOnlySpan<byte> name)
    {
        EnbSoundDefinition file;
        EnbSoundDefinition.Construct(&file, name);
        file.Volume = EnbSoundDefinition.DefaultDialogVolume;
        file.SoundType = 2;
        EnbAudibleSound* sound = EnbSoundDefinition.Create(&file, 1);
        EnbSoundDefinition.Destruct(&file);
        return sound;
    }

    /// <summary>0043F2D0(definition or null, mode, name): one speech plays at a time. One of a higher priority than that of the speech that plays takes its place; the same
    /// speech again is not played; any other comes next when the one that plays has less than two seconds to go and nothing of its priority or a higher one waits; else it
    /// is dropped.
    /// <para>Mode 2 gives the sound without a count for the caller, any other with one. Null when it does not play at once.</para></summary>
    public static EnbAudibleSound* PlayDialog(EnbSoundDefinition* d, int mode, ReadOnlySpan<byte> name)
    {
        name = name[..EnbRslSoundSystem.Length(name)];
        if (d != null) d->SoundType = 2;
        if (s_dialog != null)
        {
            if (s_dialog->Vt->GetState(s_dialog) == 0) LetDialogGo();
            else
            {
                byte* playing = s_dialog->Vt->GetFileName(s_dialog);
                if (System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(playing).SequenceEqual(name)) return null;
                float priority = d != null ? d->Priority : EnbSoundDefinition.DefaultPriority;
                float next = s_nextDefinition != null ? s_nextDefinition->Priority : EnbSoundDefinition.DefaultPriority;
                if (!(s_dialog->Vt->GetPriority(s_dialog) >= priority))
                {
                    s_dialog->Vt->Stop(s_dialog, true);
                    LetDialogGo();
                }
                else
                {
                    uint place = s_dialog->Vt->GetPlace(s_dialog);
                    if (s_dialog->Vt->GetDuration(s_dialog) - place < 2000 && (s_nextName == null || !(next >= priority)))
                    {
                        s_nextDefinition = d;
                        SetNextName(name);
                    }
                    return null;
                }
            }
        }
        EnbAudibleSound* sound = d != null ? EnbSoundDefinition.Create(d, 1) : PlaySpeechFile(name);
        if (sound == null) return null;
        if (mode != 2) EnbHeapRefCountClass.AddRef(&sound->Base.Counted);
        s_dialog = sound;
        sound->Vt->SetSoundType(sound, 2);
        return sound;
    }

    /// <summary>0043F720, once a frame: a speech that has ended is let go and the next one plays.</summary>
    public static void UpdateDialog()
    {
        if (s_dialog == null)
        {
            if (s_nextDefinition != null || s_nextName != null) EnbRetailReport.ReportAssertionFailure(0x00B6F634, 0x00B6F598, 0x29D);
            return;
        }
        if (s_dialog->Vt->GetState(s_dialog) != 0) return;
        LetDialogGo();
        if (s_nextDefinition != null)
        {
            s_dialog = EnbSoundDefinition.Create(s_nextDefinition, 1);
            if (s_dialog != null) s_dialog->Vt->SetSoundType(s_dialog, 2);
            s_nextDefinition = null;
        }
        else if (s_nextName != null)
            s_dialog = PlaySpeechFile(System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(s_nextName));
        SetNextName(default);
    }

    /// <summary>0043F920: the speech stops, the next one is forgotten. Its definition stays (00BDAC70), so 0043F720 reports it in the next frame, in retail too.</summary>
    public static void StopDialog()
    {
        if (s_dialog != null)
        {
            s_dialog->Vt->Stop(s_dialog, true);
            LetDialogGo();
        }
        SetNextName(default);
    }

    /// <summary>0043F9A0.</summary>
    public static bool IsDialogPlaying => s_dialog != null;

    // 0043EAF5 .. 0043EB40, the end of 0043EA10: without a stop.
    private static void ForgetDialog()
    {
        if (s_dialog != null) LetDialogGo();
        SetNextName(default);
        s_nextDefinition = null;
    }

    /// <summary>0043FA80.</summary>
    public static void StopAll() => EnbWWAudioClass.FlushPlaylists(EnbWWAudio.Engine);

    // ---- The volumes of the options, 0 .. 100. ----

    // 0043FAA0: at most 0.1 (00AE74F8) nearer in a frame. No step for the same volume, nor for one that is no number.
    private static bool Step(float volume, float option, out float next)
    {
        float wanted = option * 0.01f;    // 00AE74FC
        next = wanted;
        if (volume == wanted || float.IsNaN(volume) || float.IsNaN(wanted)) return false;
        float step = wanted > volume ? volume + 0.1f : volume - 0.1f;
        if (wanted > volume ? !(wanted < step) : !(wanted > step)) next = step;
        return true;
    }

    /// <summary>0043FAA0, once a frame: the three volumes follow the options, then the engine's frame and the speech.</summary>
    public static void OnFrameUpdate(IEnbMainViewOptions options)
    {
        EnbWWAudioClass* e = EnbWWAudio.Engine;
        if (Step(e->EffectVolume, options.GetFloat("Sound_SFX"), out float next)) EnbWWAudioClass.SetEffectVolume(e, next);
        if (Step(e->MusicVolume, options.GetFloat("Sound_Music"), out next)) EnbWWAudioClass.SetMusicVolume(e, next);
        if (Step(e->DialogVolume, options.GetFloat("Sound_Dialog"), out next)) EnbWWAudioClass.SetDialogVolume(e, next);
        EnbWWAudioClass.OnFrameUpdate(e, 0);
        UpdateDialog();
    }

    /// <summary>0043FD70: the three at once.</summary>
    public static void SetVolumes(IEnbMainViewOptions options)
    {
        EnbWWAudioClass* e = EnbWWAudio.Engine;
        EnbWWAudioClass.SetEffectVolume(e, options.GetFloat("Sound_SFX") * 0.01f);
        EnbWWAudioClass.SetMusicVolume(e, options.GetFloat("Sound_Music") * 0.01f);
        EnbWWAudioClass.SetDialogVolume(e, options.GetFloat("Sound_Dialog") * 0.01f);
    }

    // ---- The listener, through the scene (+0x74). ----

    private static EnbSoundSceneClass* Scene => EnbWWAudio.Engine->Scene;

    /// <summary>0043F9C0.</summary>
    public static void SetListenerPosition(System.Numerics.Vector3 position) => Scene->Vt->SetListenerPosition(Scene, &position);

    /// <summary>0043F9F0.</summary>
    public static System.Numerics.Vector3 GetListenerPosition()
    {
        System.Numerics.Vector3 position;
        Scene->Vt->GetListenerPosition(Scene, &position);
        return position;
    }

    /// <summary>0043FA20.</summary>
    public static void SetListenerTransform(EnbMatrix3D* transform) => Scene->Vt->SetListenerTransform(Scene, transform);

    /// <summary>0043FA50.</summary>
    public static void GetListenerTransform(EnbMatrix3D* transform) => Scene->Vt->GetListenerTransform(Scene, transform);
}
