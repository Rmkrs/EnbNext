using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The one speech that plays and the one that waits, the volumes by the options, the listener. Expected values by hand from the client's code. The mixer has no
/// output.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSoundDialogTests : IDisposable, IEnbMainViewOptions
{
    private readonly EnbMilesSoftwareDevice _miles = new();
    private readonly EnbWWAudioRig _rig;
    private readonly EnbWWAudioClass* _e;
    private readonly short[] _mix = new short[44100 * 2];
    private readonly Dictionary<string, float> _options = new() { ["Sound_SFX"] = 100f, ["Sound_Music"] = 100f, ["Sound_Dialog"] = 100f };
    private readonly (float, float) _defaults = (EnbSoundDefinition.DefaultPriority, EnbSoundDefinition.DefaultDialogVolume);

    public EnbSoundDialogTests()
    {
        _rig = new EnbWWAudioRig(_miles);
        _rig.Registry.Values["music volume"] = _rig.Registry.Values["sound volume"] = _rig.Registry.Values["dialog volume"] = 100;
        foreach (string n in new[] { "a", "b", "c", "d", "e" }) _rig.Files[n + ".wav"] = EnbWWAudioPlaylistTests.Tone(1, 44100 * 3);   // three seconds
        _rig.Files["sounds.ini"] = Encoding.ASCII.GetBytes(string.Concat(new[] { ("a", ".5"), ("b", ".5"), ("c", ".6"), ("d", ".4"), ("e", ".5") }
            .Select(s => $"[{s.Item1}]\r\nSoundFilename={s.Item1}.wav\r\nSoundType=1\r\nSoundPriority={s.Item2}\r\n")));
        EnbSoundLibrary.Startup();
        EnbSoundDefinition.DefaultPriority = 0.5f;
        EnbSoundDefinition.DefaultDialogVolume = 0.25f;
        _e = EnbWWAudio.Engine;
    }

    public void Dispose()
    {
        EnbSoundLibrary.Shutdown();
        (EnbSoundDefinition.DefaultPriority, EnbSoundDefinition.DefaultDialogVolume) = _defaults;
        _rig.Dispose();
    }

    public bool GetBoolean(string name) => false;
    public float GetFloat(string name) => _options[name];

    private void Pass(int milliseconds)
    {
        for (; milliseconds > 0; milliseconds -= 100)
        {
            fixed (short* p = _mix) _miles.Mix(p, 4410);
            _rig.Time += 100;
            EnbWWAudioClass.OnFrameUpdate(_e, 100);
            EnbSoundLibrary.UpdateDialog();
        }
    }

    private static EnbAudibleSound* Play(string name, int mode = 1) =>
        EnbSoundLibrary.PlayDialog(EnbSoundLibrary.Find(Encoding.ASCII.GetBytes(name)), mode, Encoding.ASCII.GetBytes(name + ".wav\0"));

    private string? Playing()
    {
        if (!EnbSoundLibrary.IsDialogPlaying) return null;
        for (int i = 0; i < _e->Playlists[0].ActiveCount; i++)
        {
            var s = (EnbAudibleSound*)_e->Playlists[0].Vector[i];
            if (s->State == 0) continue;
            Assert.Equal(2, s->SoundType);
            return System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)s->Vt->GetFileName(s));
        }
        return "";
    }

    private static void Release(EnbAudibleSound* s) => EnbSoundSceneObj.ReleaseRef(&s->Base);

    [Fact]
    public void OneSpeechPlaysAndOneWaitsForTheLastTwoSeconds()
    {
        EnbAudibleSound* a = Play("a");
        Assert.Equal((3, 2, 0.5f), (a->Base.Counted.RefCount, a->SoundType, a->Priority));   // mine, the library's, the playlist's
        Release(a);
        Assert.True(Play("a") == null && Play("b") == null && Play("d") == null);
        Pass(500);
        Assert.True(Play("b") == null);           // two and a half seconds to go: dropped
        Pass(3000);
        Assert.Null(Playing());

        EnbAudibleSound* held = Play("a", 2);
        Assert.Equal(2, held->Base.Counted.RefCount);
        Pass(1100);
        Assert.True(Play("a") == null);           // the same: not even the next
        Assert.True(Play("d") == null);           // it waits
        Assert.True(Play("d") == null);           // as much priority as what waits: dropped
        Assert.True(Play("b") == null);           // more: it waits instead
        Assert.True(Play("e") == null);           // as much as that one: dropped
        Assert.True(Play("d") == null);
        Assert.Equal("a.wav", Playing());
        Pass(2100);
        Assert.Equal("b.wav", Playing());
        Pass(3200);
        Assert.Null(Playing());
        Assert.False(EnbSoundLibrary.IsDialogPlaying);
    }

    [Fact]
    public void WithExactlyTwoSecondsToGoNothingWaits()
    {
        EnbAudibleSound* a = Play("a");
        Pass(1000);
        Assert.Equal((3000u, 1000u), (a->Vt->GetDuration(a), a->Vt->GetPlace(a)));
        Assert.True(Play("b") == null);
        Pass(2200);
        Assert.Null(Playing());                   // it was dropped

        Release(a);
        a = Play("a");
        Pass(1000);
        fixed (short* p = _mix) _miles.Mix(p, 441);
        _rig.Time += 10;
        EnbWWAudioClass.OnFrameUpdate(_e, 10);
        Assert.True(a->Vt->GetPlace(a) > 1000);
        Assert.True(Play("b") == null);
        Pass(2200);
        Assert.Equal("b.wav", Playing());
        Release(a);
    }

    [Fact]
    public void AfterTheEndNoSpeechWaits()
    {
        Release(Play("a"));
        Pass(1100);
        Assert.True(Play("b") == null);           // it waits, by its definition
        Assert.True(EnbSoundLibrary.IsDialogPlaying);
        EnbSoundLibrary.Shutdown();
        Assert.False(EnbSoundLibrary.IsDialogPlaying);
        EnbSoundLibrary.Startup();

        var lines = new List<int>();
        EnbRetailReport.DiagnosticQueue? before = EnbRetailReport.DiagnosticManager;
        try
        {
            EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => lines.Add(line);
            EnbSoundLibrary.UpdateDialog();       // 0043F720 reports a next one without a speech (0x29D)
        }
        finally { EnbRetailReport.DiagnosticManager = before; }
        Assert.DoesNotContain(0x29D, lines);
        Assert.False(EnbSoundLibrary.IsDialogPlaying);
    }

    [Fact]
    public void AHigherPriorityTakesThePlace()
    {
        EnbAudibleSound* a = Play("a");
        Pass(200);
        EnbAudibleSound* c = Play("c", 2);
        Assert.Equal((0, "c.wav"), (a->State, Playing()));
        Assert.Equal(0.6f, c->Priority);
        Assert.Equal(2, EnbSoundLibrary.Find("c"u8)->SoundType);   // the definition is speech from now on
        Release(a);
        EnbSoundLibrary.StopDialog();
        Assert.False(EnbSoundLibrary.IsDialogPlaying);
        Pass(100);
        Assert.Equal(0, _e->Playlists[0].ActiveCount);
    }

    [Fact]
    public void ASpeechWithoutADefinitionIsAFile()
    {
        EnbAudibleSound* s = EnbSoundLibrary.PlayDialog(null, 1, "a.wav\0b"u8);
        Assert.Equal((0.25f, 2, 0.5f, 1), (s->Volume, s->SoundType, s->Priority, s->State));
        Release(s);
        Pass(1500);
        Assert.True(EnbSoundLibrary.PlayDialog(null, 1, "b.wav"u8) == null);
        Assert.True(Play("d") == null);
        Pass(1700);
        Assert.Equal("b.wav", Playing());
        Assert.Equal(0.25f, ((EnbAudibleSound*)_e->Playlists[0].Vector[0])->Volume);
        Assert.True(EnbSoundLibrary.PlayDialog(null, 1, "missing.wav"u8) == null);
        EnbSoundLibrary.StopDialog();
        Assert.True(EnbSoundLibrary.PlayDialog(null, 1, "missing.wav"u8) == null);
        Assert.False(EnbSoundLibrary.IsDialogPlaying);
    }

    [Fact]
    public void TheVolumesFollowTheOptionsByATenthAFrame()
    {
        _options["Sound_SFX"] = 75f;
        _options["Sound_Music"] = 0f;
        _options["Sound_Dialog"] = 100f;
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        (dx8.PreviousTextureClock, dx8.TextureClock) = (0, 16);
        EnbSoundLibrary.OnFrameUpdate(this);
        Assert.Equal((0.9f, 0.9f, 1f), (_e->EffectVolume, _e->MusicVolume, _e->DialogVolume));
        EnbSoundLibrary.OnFrameUpdate(this);
        Assert.Equal(0.8f, _e->EffectVolume, 6);
        EnbSoundLibrary.OnFrameUpdate(this);
        Assert.Equal((0.75f, 0.7f), (_e->EffectVolume, MathF.Round(_e->MusicVolume, 5)));
        for (int i = 0; i < 9; i++) EnbSoundLibrary.OnFrameUpdate(this);
        Assert.Equal((0.75f, 0f), (_e->EffectVolume, _e->MusicVolume));
        _options["Sound_Music"] = 15f;
        EnbSoundLibrary.OnFrameUpdate(this);
        Assert.Equal(0.1f, _e->MusicVolume);
        EnbSoundLibrary.OnFrameUpdate(this);
        Assert.Equal(15f * 0.01f, _e->MusicVolume);
        EnbWWAudioClass.SetInBackground(_e, true);
        EnbSoundLibrary.OnFrameUpdate(this);
        Assert.Equal(0f, _e->EffectVolume);
        EnbWWAudioClass.SetInBackground(_e, false);
        EnbSoundLibrary.OnFrameUpdate(this);
        Assert.Equal(0.1f, _e->EffectVolume);      // back by steps
        _options["Sound_Dialog"] = 40f;
        EnbSoundLibrary.SetVolumes(this);
        Assert.Equal((0.75f, 15f * 0.01f, 40f * 0.01f), (_e->EffectVolume, _e->MusicVolume, _e->DialogVolume));
        EnbNext.RetailRender.Tests.EnbAllocations.None(200, () => { _options["Sound_SFX"] = 101f - _options["Sound_SFX"]; EnbSoundLibrary.OnFrameUpdate(this); });
    }

    [Fact]
    public void TheListenerIsTheScenes()
    {
        EnbSoundLibrary.SetListenerPosition(new Vector3(1, 2, 3));
        Assert.Equal(new Vector3(1, 2, 3), EnbSoundLibrary.GetListenerPosition());
        var m = EnbMatrix3D.Identity;
        (m.M14, m.M24, m.M34) = (4f, 5f, 6f);
        EnbSoundLibrary.SetListenerTransform(&m);
        EnbMatrix3D back;
        EnbSoundLibrary.GetListenerTransform(&back);
        Assert.Equal((4f, 5f, 6f, 1f), (back.M14, back.M24, back.M34, back.M11));
        Assert.Equal(new Vector3(4, 5, 6), EnbSoundLibrary.GetListenerPosition());
    }

    [Fact]
    public void AllStopsAtOnce()
    {
        Release(Play("a"));
        EnbSoundLibrary.StopAll();
        Assert.Equal(0, _e->Playlists[0].ActiveCount);
        EnbSoundLibrary.OnFrameUpdate(this);     // the frame lets the speech go
        Assert.False(EnbSoundLibrary.IsDialogPlaying);
    }
}
