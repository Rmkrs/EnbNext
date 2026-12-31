using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>music.ini, the themes that wait of each kind, the change from one kind to another, the silence, one theme alone. Expected values by hand from the client's code. The
/// mixer has no output.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbMusicManagerTests : IDisposable
{
    private const string Ini = """
        [Global]
        CombatFadeIn=.2
        CombatFadeOut=.3
        WanderFadeIn=.4
        WanderFadeOut=.5
        PlanetFadeIn=.6
        PlanetFadeOut=.7
        SilenceMin=2
        SilenceMax=2
        [MusicTheme-000]
        Race=Terran
        Type=Wander
        ComponentCount=1
        Component-00=t0.wav
        FadeIn-00=.1
        FadeOut-00=9
        [MusicTheme-001]
        Race=terran
        ComponentCount=1
        Component-00=t1.wav
        [MusicTheme-002]
        LevelAvailable=5
        ComponentCount=1
        Component-00=t2.wav
        [MusicTheme-003]
        Race=Progen
        ComponentCount=1
        Component-00=p.wav
        [MusicTheme-004]
        Type=combat
        ComponentCount=1
        Component-00=c.wav
        [MusicTheme-005]
        Race=Jenquai
        Type=Starbase
        ComponentCount=1
        Component-00=bj.wav
        [MusicTheme-006]
        Race=Progen
        Type=Starbase
        ComponentCount=1
        Component-00=bp.wav
        [MusicTheme-007]
        Type=Stargate
        ComponentCount=1
        Component-00=g.wav
        [MusicTheme-008]
        Sector=42
        ComponentCount=1
        Component-00=s.wav
        [MusicTheme-009]
        ComponentCount=1
        Component-00=alone.wav
        LoopCount=2
        Sector=7
        [Other-010]
        ComponentCount=1
        Component-00=never.wav
        [MusicTheme-011]
        Type=Planet
        Sector=9
        ComponentCount=3
        Component-00=x0.wav
        """;

    private readonly EnbMilesSoftwareDevice _miles = new();
    private readonly EnbWWAudioRig _rig;
    private readonly EnbWWAudioClass* _e;
    private readonly short[] _mix = new short[44100 * 2];
    private readonly EnbRandomClass _random = EnbGameRandom.Bdbb84;
    private readonly EnbRetailReport.DiagnosticQueue? _reports = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];
    private readonly EnbMusicManager _m;

    public EnbMusicManagerTests()
    {
        _rig = new EnbWWAudioRig(_miles);
        _rig.Registry.Values["music volume"] = _rig.Registry.Values["sound volume"] = _rig.Registry.Values["dialog volume"] = 100;
        foreach (string n in new[] { "t0", "t1", "t2", "p", "c", "bj", "bp", "g", "s", "alone", "x0" }) _rig.Files[n + ".wav"] = EnbWWAudioPlaylistTests.Tone(1, 44100);
        _rig.Files["sounds.ini"] = "[a]\r\nSoundFilename=c.wav\r\n"u8.ToArray();
        _rig.Files["music.ini"] = Encoding.ASCII.GetBytes(Ini.ReplaceLineEndings("\r\n") + "\r\n");
        EnbSoundLibrary.Startup();
        _e = EnbWWAudio.Engine;
        EnbW3DAssetManager.Instance!.Dx8!.PreviousTextureClock = 0;         // the fades go by the time of the picture (00BFAE3C)
        EnbW3DAssetManager.Instance.Dx8.TextureClock = 50;
        EnbTimerOrigin.Reset(() => _rig.Time);
        EnbTimerOrigin.GetMilliseconds();
        EnbGameRandom.Bdbb84 = new(0);
        EnbMusicManager.SetOff(false);
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        _m = new EnbMusicManager();
    }

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _reports;
        _m.Destroy();
        EnbMusicManager.SetOff(null);
        EnbGameRandom.Bdbb84 = _random;
        EnbTimerOrigin.Reset();
        EnbSoundLibrary.Shutdown();
        _rig.Dispose();
    }

    private void Pass(EnbMusicType kind, int milliseconds, int level = 0, int race = 0, int starbase = 8)
    {
        for (; milliseconds > 0; milliseconds -= 50)
        {
            fixed (short* p = _mix) _miles.Mix(p, 2205);
            _rig.Time += 50;
            EnbWWAudioClass.OnFrameUpdate(_e, 50);
            _m.Update(kind, level, race, starbase);
        }
    }

    private EnbAudibleSound* Music(EnbMusicType kind) => _m.Category((int)kind)->Music;

    private static string? Name(EnbAudibleSound* s) => s == null ? null : System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)s->Vt->GetFileName(s));

    private string[] Waiting(EnbMusicType kind)
    {
        // Out and in again: the queue is as it was.
        ref EnbHeapStdDeque<EnbHeapVector<nint>> q = ref _m.Category((int)kind)->Queue;
        var names = new string[q.Count];
        for (int i = 0; i < names.Length; i++)
        {
            EnbHeapVector<nint> v = q.Front;
            Assert.Equal(1, v.Count);
            names[i] = System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)((EnbMusicComponent*)v.First[0])->FileName)!;
            q.PopFront();
            q.PushBack(v);
        }
        return names;
    }

    [Fact]
    public void TheFirstFrameReadsMusicIniForTheRace()
    {
        Assert.Equal((10000, 30000, false, true, -1), (_m.Now.SilenceMin, _m.Now.SilenceMax, _m.Now.IsLoaded, _m.Now.IsOn, _m.Now.SectorTheme));
        Pass(EnbMusicType.Wander, 50);
        Assert.Equal((2000, 2000, true, 5050u), (_m.Now.SilenceMin, _m.Now.SilenceMax, _m.Now.IsLoaded, _m.Now.NextTime));
        for (int i = 0; i < 5; i++) Assert.Equal(((int[])[400, 200, 600, 6000, 6000])[i], _m.Now.FadeIn[i]);
        for (int i = 0; i < 5; i++) Assert.Equal(((int[])[500, 300, 700, 2000, 2000])[i], _m.Now.FadeOut[i]);
        // Not Progen's, not the one of level 5, none of a sector, not the section of another name; the starbases of every race.
        for (int i = 0; i < 5; i++) Assert.Equal(((int[])[5, 1, 1, 2, 1])[i], _m.Now.Themes[i].Count);
        Assert.Equal(["t0.wav", "t1.wav"], Waiting(EnbMusicType.Wander).Order());
        Assert.Equal(["c.wav"], Waiting(EnbMusicType.Combat));
        Assert.Empty(Waiting(EnbMusicType.Planet));
        Assert.Empty(Waiting(EnbMusicType.Starbase));
        Assert.Equal(["g.wav"], Waiting(EnbMusicType.Stargate));
        Assert.True(_m.Category(1)->Loops && !_m.Category(0)->Loops);
        var first = (EnbMusicTheme*)_m.Now.Themes[0].First[0];
        Assert.Equal((-1, 0, 0), (first->Sector, first->LevelAvailable, first->Race));
        Assert.Equal((100f, 100f), (((EnbMusicComponent*)first->Components.First[0])->FadeIn, ((EnbMusicComponent*)first->Components.First[0])->FadeOut));   // both from FadeIn
        Assert.Equal((5, 8), (((EnbMusicTheme*)_m.Now.Themes[0].First[2])->LevelAvailable, ((EnbMusicTheme*)_m.Now.Themes[0].First[2])->Race));
        Assert.Equal(1, ((EnbMusicTheme*)_m.Now.Themes[2].First[0])->Components.Count);       // says three, names one: reported
        Assert.Contains(0xCD, _lines);
    }

    [Fact]
    public void OneThemeAfterTheOtherWithSilenceBetween()
    {
        Pass(EnbMusicType.Wander, 5050);
        Assert.Equal(5050u, _m.Now.NextTime);     // at the time itself it is not over
        Assert.True(Music(0) == null);
        Pass(EnbMusicType.Wander, 50);
        Assert.Equal(0u, _m.Now.NextTime);
        Assert.True(Music(0) == null);            // the frame that ends the silence does no more
        Pass(EnbMusicType.Wander, 50);
        string[] order = Waiting(0);
        Assert.Equal(order[0], Name(Music(0)));
        Assert.Equal((0, 1), (Music(0)->SoundType, Music(0)->State));
        Pass(EnbMusicType.Wander, 500);
        Assert.Equal(1f, Music(0)->Volume);
        Assert.False(_m.Category(0)->IsFadingOut);
        for (int n = 0; Music(0) != null; n++)
        {
            Assert.True(n < 1000);
            Pass(EnbMusicType.Wander, 50);
        }
        uint now = _rig.Time - 5000;
        Assert.InRange(now, 6100u, 6500u);
        Assert.Equal(now + 2000, _m.Now.NextTime);
        Assert.Equal([order[1]], Waiting(0));
        Pass(EnbMusicType.Wander, 2000);
        Assert.True(Music(0) == null);
        Pass(EnbMusicType.Wander, 100);
        Assert.Equal(order[1], Name(Music(0)));
        for (int n = 0; Music(0) != null; n++)
        {
            Assert.True(n < 1000);
            Pass(EnbMusicType.Wander, 50);
        }
        // The last one is over: all are put in again in that frame, but the last one.
        Assert.Equal([order[0]], Waiting(0));
        Assert.Equal(now + 2000 + 2000, _m.Now.NextTime - (_rig.Time - 5000 - now - 2000));
    }

    [Fact]
    public void TheLastPartOfAThemeFadesOut()
    {
        Pass(EnbMusicType.Wander, 5100);
        EnbMusicCategory* c = _m.Category(0);
        EnbMusicCategory.Clear(c);
        EnbMusicTheme* theme = (EnbMusicTheme*)_m.Now.Themes[0].First[0];
        ((EnbMusicComponent*)theme->Components.First[0])->FadeOut = 400f;
        EnbMusicCategory.Add(c, theme);
        Pass(EnbMusicType.Wander, 50);
        Assert.Equal("t0.wav", Name(c->Music));
        for (int n = 0; !c->IsFadingOut; n++)
        {
            Assert.True(n < 1000);
            Pass(EnbMusicType.Wander, 50);
        }
        Assert.InRange(c->Music->Vt->GetPlace(c->Music), 600u, 700u);
        Assert.Equal((2, 400), (c->Music->Fade, c->Music->FadeTime));
        Pass(EnbMusicType.Wander, 200);
        Assert.True(c->Music != null);
        for (int n = 0; c->Music != null; n++)
        {
            Assert.True(n < 1000);
            Pass(EnbMusicType.Wander, 50);
        }
        Assert.False(c->IsFadingOut);
    }

    [Fact]
    public void AnotherKindFadesTheFirstOutAndCombatPlaysForEver()
    {
        Pass(EnbMusicType.Wander, 5150);
        EnbAudibleSound* wander = Music(0);
        EnbHeapRefCountClass.AddRef(&wander->Base.Counted);
        Pass(EnbMusicType.Combat, 50);
        Assert.Equal((1, 0), (_m.Now.CurrentType, _m.Now.PreviousType));
        Assert.True(Music(0) == null);
        Assert.Single(Waiting(0));                // its only part had begun: the theme is gone
        Assert.Equal("c.wav", Name(Music(EnbMusicType.Combat)));
        Pass(EnbMusicType.Combat, 200);
        Assert.Equal((2, 500), (wander->Fade, wander->FadeTime));
        Assert.InRange(wander->FadeLeft, 250, 350);
        Pass(EnbMusicType.Combat, 400);
        Assert.Equal(0, wander->State);           // 500 ms
        EnbSoundSceneObj.ReleaseRef(&wander->Base);
        Pass(EnbMusicType.Combat, 3000);
        Assert.Equal((1, 0), (Music(EnbMusicType.Combat)->State, Music(EnbMusicType.Combat)->LoopCount));
        Pass(EnbMusicType.None, 50);
        Assert.Equal((-1, 1), (_m.Now.CurrentType, _m.Now.PreviousType));
        Assert.True(Music(EnbMusicType.Combat) == null);
        Pass((EnbMusicType)77, 50);
        Assert.Equal((-1, 1), (_m.Now.CurrentType, _m.Now.PreviousType));
    }

    [Fact]
    public void AStarbasePlaysItsRacesAndAStargateOnce()
    {
        Pass(EnbMusicType.Starbase, 5100, starbase: 2);
        Assert.Empty(Waiting(EnbMusicType.Starbase));
        Pass(EnbMusicType.Starbase, 50, starbase: 2);     // nothing there: filled
        Assert.Equal(["bp.wav"], Waiting(EnbMusicType.Starbase));
        Pass(EnbMusicType.Starbase, 50, starbase: 2);
        Assert.Equal("bp.wav", Name(Music(EnbMusicType.Starbase)));

        Pass(EnbMusicType.Stargate, 50);
        Assert.Equal("g.wav", Name(Music(EnbMusicType.Stargate)));
        for (int n = 0; _m.Now.IsOn; n++)
        {
            Assert.True(n < 1000);
            Pass(EnbMusicType.Stargate, 50);
        }
        Assert.Equal(["g.wav"], Waiting(EnbMusicType.Stargate));
        Pass(EnbMusicType.Stargate, 2500);
        Assert.True(Music(EnbMusicType.Stargate) == null);
        Pass(EnbMusicType.Stargate, 1500);
        Assert.True(Music(EnbMusicType.Stargate) == null);
        Pass(EnbMusicType.Wander, 50);
        Assert.True(_m.Now.IsOn);
    }

    [Fact]
    public void ASectorWithAThemeOfItsOwnPlaysThatOne()
    {
        _m.SetSector(42);
        Pass(EnbMusicType.Wander, 50);
        Assert.Equal((42, -1), (_m.Now.SectorTheme, _m.Now.WantedSector));
        Assert.Equal(["s.wav"], Waiting(0));
        Pass(EnbMusicType.Wander, 5100);
        Assert.Equal("s.wav", Name(Music(0)));
        for (int n = 0; Music(0) != null; n++)
        {
            Assert.True(n < 1000);
            Pass(EnbMusicType.Wander, 50);
        }
        Assert.Equal(["s.wav"], Waiting(0));      // again and again
        _m.SetSector(43);
        Pass(EnbMusicType.Wander, 50);
        Assert.Equal(-1, _m.Now.SectorTheme);
        Assert.Equal(["s.wav"], Waiting(0));      // what waits stays
    }

    [Fact]
    public void TheLevelOpensAThemeWhenTheListIsFilledAgain()
    {
        Pass(EnbMusicType.Wander, 5150, level: 5);
        Assert.Equal(2, Waiting(0).Length);       // filled at the start, before the level is known
        EnbMusicCategory.Clear(_m.Category(0));
        _m.Category(0)->LastTheme = null;
        Pass(EnbMusicType.Wander, 50, level: 4);
        Assert.Equal(["t0.wav", "t1.wav"], Waiting(0).Order());
        EnbMusicCategory.Clear(_m.Category(0));
        _m.Category(0)->LastTheme = null;
        Pass(EnbMusicType.Wander, 50, level: 5);   // the level it asks for is enough
        Assert.Equal(["t0.wav", "t1.wav", "t2.wav"], Waiting(0).Order());
    }

    [Fact]
    public void OnePlaysAloneAndTheOthersWait()
    {
        Pass(EnbMusicType.Wander, 5150);
        Assert.True(Music(0) != null);
        _m.PlayAlone(9);
        Assert.Equal(("alone.wav", 2, 0, 1), (Name(_m.Now.Alone), _m.Now.Alone->LoopCount, _m.Now.Alone->SoundType, _m.Now.Alone->State));
        Assert.True(Music(0) == null);
        Assert.Equal(-1, _m.Now.CurrentType);
        Pass(EnbMusicType.Wander, 1500);
        Assert.Equal(-1, _m.Now.CurrentType);
        Assert.True(_m.Now.Alone != null);        // the second time
        Pass(EnbMusicType.Wander, 1000);
        Assert.True(_m.Now.Alone == null);
        Assert.Equal(0, _m.Now.CurrentType);
        _m.PlayAlone(9);
        _m.PlayAlone(500);                        // no such section: it only stops
        Assert.True(_m.Now.Alone == null);
        _m.PlayAlone(9);
        _m.PlayAlone(-1);
        Assert.True(_m.Now.Alone == null);
        _m.PlayAlone(9);
        _m.SetSector(1);
        Assert.True(_m.Now.Alone == null);
        _m.PlayAlone(9);
        _m.Clear();
        Assert.True(_m.Now.Alone == null);
        Assert.Empty(Waiting(0));
    }

    [Fact]
    public void AFileThatIsNotThereIsPassedOver()
    {
        Pass(EnbMusicType.Wander, 5100);
        string[] order = Waiting(0);
        _rig.Files.Remove(order[0]);
        Pass(EnbMusicType.Wander, 50);
        Assert.True(Music(0) == null);
        Assert.Equal([order[1]], Waiting(0));
        Assert.Equal(_rig.Time - 5000 + 2000, _m.Now.NextTime);
    }

    [Fact]
    public void ThePartsOfAThemePlayWithoutAPause()
    {
        // Retail's lists hold themes of one part only; the code plays more.
        Pass(EnbMusicType.Wander, 5100);
        EnbMusicCategory* c = _m.Category(0);
        EnbMusicCategory.Clear(c);
        nint a = ((EnbMusicTheme*)_m.Now.Themes[0].First[0])->Components.First[0], b = ((EnbMusicTheme*)_m.Now.Themes[0].First[1])->Components.First[0];
        EnbHeapVector<nint> both = default;
        both.Append(&a);
        both.Append(&b);
        c->Queue.PushBack(both);
        c->FadesIn = true;
        Pass(EnbMusicType.Wander, 50);
        Assert.Equal((1, "t0.wav"), (c->CurrentComponent, Name(c->Music)));
        for (int n = 0; Name(c->Music) == "t0.wav"; n++)
        {
            Assert.True(n < 1000);
            Pass(EnbMusicType.Wander, 50);
        }
        Assert.Equal((2, "t1.wav", 0u), (c->CurrentComponent, Name(c->Music), _m.Now.NextTime));
        Assert.False(c->FadesIn);                 // 004381E0 of the first part took it back
        _m.FadeOut();
        Assert.True(c->Music == null);
        Assert.Equal(0, c->Queue.Count);
    }

    [Fact]
    public void WithNoMusicOnTheCommandLineNothingPlays()
    {
        EnbMusicManager.SetOff(true);
        Pass(EnbMusicType.Wander, 7000);
        Assert.True(Music(0) == null);
        Assert.Equal((0, 5050u), (_m.Now.CurrentType, _m.Now.NextTime));
    }

    [Fact]
    public void AThemeWithoutPartsIsReported()
    {
        EnbMusicTheme* none = EnbMusicTheme.Construct(EnbRetailHeap.AllocateMemory<EnbMusicTheme>());
        EnbMusicCategory.Add(_m.Category(0), none);
        EnbMusicCategory.Add(_m.Category(0), null);
        Assert.Equal([0x62, 0x61], _lines);
        Assert.Equal(0, _m.Category(0)->Queue.Count);
        EnbMusicTheme.Destruct(none);
        EnbRetailHeap.FreeMemory(none);
    }

    [InstalledRetailTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void TheInstalledMusicIniLoadsForEveryRace(int race)
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        EnbMixResourceCatalog catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        EnbGameFiles.StartOver();
        EnbGameFiles.Start(new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog)));
        var m = new EnbMusicManager();
        m.Update(EnbMusicType.Wander, 50, race, 8);
        Assert.Equal((20000, 60000, 6000, 2000), (m.Now.SilenceMin, m.Now.SilenceMax, m.Now.FadeIn[1], m.Now.FadeOut[1]));
        Assert.True(m.Now.Themes[0].Count >= 5 && m.Now.Themes[1].Count >= 1 && m.Category(0)->Queue.Count > 1);
        for (nint* t = m.Now.Themes[0].First; t != m.Now.Themes[0].Last; t++)
        {
            var theme = (EnbMusicTheme*)*t;
            Assert.True(theme->Components.Count > 0);
            for (int i = 0; i < theme->Components.Count; i++) Assert.True(((EnbMusicComponent*)theme->Components.First[i])->FadeIn is 0f or 10000f);
        }
        m.Destroy();
        Assert.Empty(_lines);
    }

    [Fact]
    public void NothingStaysOnTheHeapAndAFrameAllocatesNothing()
    {
        EnbSoundDelayedRelease.Release(null, 0);
        EnbSoundDelayedRelease.Stop(10000);       // from here on at once
        Life();
        Life();
        EnbMemoryAllocator* heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint blocks = heap->GetUsedBlocks();
        Life();
        Assert.Equal(blocks, heap->GetUsedBlocks());

        Pass(EnbMusicType.Combat, 5400);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 200; i++) _m.Update(EnbMusicType.Combat, 0, 0, 8);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private void Life()
    {
        var m = new EnbMusicManager();
        for (int i = 0; i < 400; i++)
        {
            fixed (short* p = _mix) _miles.Mix(p, 2205);
            _rig.Time += 50;
            EnbWWAudioClass.OnFrameUpdate(_e, 50);
            if (i == 150) m.SetSector(42);
            if (i == 350) m.PlayAlone(9);
            m.Update((EnbMusicType)(i / 130 % 2), 0, 0, 8);
        }
        m.Destroy();
        _rig.Time += 5000;
        for (int i = 0; i < 3; i++) EnbWWAudioClass.OnFrameUpdate(_e, 50);
    }
}
