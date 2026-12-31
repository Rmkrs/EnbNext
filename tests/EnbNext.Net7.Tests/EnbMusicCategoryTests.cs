using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The themes of music.ini and the list of one kind of music (004370C0 .. 0043C100). Expected values by hand from the client's code. The mixer has no
/// output.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbMusicCategoryTests : IDisposable
{
    private readonly EnbMilesSoftwareDevice _miles = new();
    private readonly EnbWWAudioRig _rig;
    private readonly EnbWWAudioClass* _e;
    private readonly short[] _mix = new short[8820];
    private readonly EnbRandomClass _random = EnbGameRandom.Bdbb84;
    private readonly EnbMusicCategory* _c;

    public EnbMusicCategoryTests()
    {
        _rig = new EnbWWAudioRig(_miles);
        _rig.Registry.Values["music volume"] = _rig.Registry.Values["sound volume"] = 100;
        foreach (string n in new[] { "a", "b", "c" }) _rig.Files[n + ".wav"] = EnbWWAudioPlaylistTests.Tone(1, 44100);
        _e = _rig.Start();
        EnbW3DAssetManager.Instance!.Dx8!.PreviousTextureClock = 0;         // the fades go by the time of the picture (00BFAE3C)
        EnbW3DAssetManager.Instance.Dx8.TextureClock = 50;
        EnbGameRandom.Bdbb84 = new(0);
        _c = EnbRetailHeap.AllocateMemory<EnbMusicCategory>();
        EnbMusicCategory.Construct(_c);
    }

    public void Dispose()
    {
        EnbMusicCategory.Destruct(_c);
        EnbRetailHeap.FreeMemory(_c);
        EnbGameRandom.Bdbb84 = _random;
        _rig.End();
        _rig.Dispose();
    }

    private static EnbMusicTheme* Theme(float fadeIn, float fadeOut, params string[] names)
    {
        EnbMusicTheme* theme = EnbMusicTheme.Construct(EnbRetailHeap.AllocateMemory<EnbMusicTheme>());
        foreach (string n in names) EnbMusicTheme.AddComponent(theme, System.Text.Encoding.ASCII.GetBytes(n + ".wav\0rest"), fadeIn, fadeOut);
        return theme;
    }

    private static void Free(EnbMusicTheme* theme)
    {
        EnbMusicTheme.Destruct(theme);
        EnbRetailHeap.FreeMemory(theme);
    }

    private int Frame()
    {
        fixed (short* p = _mix) _miles.Mix(p, 2205);
        _rig.Time += 50;
        EnbWWAudioClass.OnFrameUpdate(_e, 50);
        return EnbMusicCategory.Update(_c, 400);
    }

    private string? Name() => _c->Music == null ? null : System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)_c->Music->Vt->GetFileName(_c->Music));

    [Fact]
    public void AThemeKeepsItsFilesWithTheirTimesInMilliseconds()
    {
        EnbMemoryAllocator* heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint blocks = heap->GetUsedBlocks();
        EnbMusicTheme* theme = Theme(1.5f, 2f, "a", "b");
        Assert.Equal((-1, 0, 8, 2), (theme->Sector, theme->LevelAvailable, theme->Race, theme->Components.Count));
        var b = (EnbMusicComponent*)theme->Components.First[1];
        Assert.Equal((1500f, 2000f, "b.wav"), (b->FadeIn, b->FadeOut, System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)b->FileName)));
        Free(theme);
        Assert.Equal(blocks, heap->GetUsedBlocks());
    }

    [Fact]
    public void OnePartOfAThemeIsTakenByChance()
    {
        EnbMusicTheme* theme = Theme(0f, 0f, "a", "b", "c");
        var seen = new HashSet<nint>();
        for (int i = 0; i < 40; i++) EnbMusicCategory.Add(_c, theme);
        Assert.Equal(40, _c->Queue.Count);
        while (_c->Queue.Count != 0)
        {
            Assert.Equal(1, _c->Queue.Front.Count);
            seen.Add(_c->Queue.Front.First[0]);
            _c->Queue.Front.Destruct();
            _c->Queue.PopFront();
        }
        Assert.Equal(3, seen.Count);
        Free(theme);
    }

    [Fact]
    public void AKindThatComesBackFadesItsNextPartIn()
    {
        EnbMusicTheme* theme = Theme(0f, 0f, "a", "b");
        EnbHeapVector<nint> all = default;
        for (int i = 0; i < 2; i++) all.Append(&theme->Components.First[i]);
        _c->Queue.PushBack(all);
        Frame();
        EnbMusicCategory.FadeIn(_c, 100);
        EnbMusicCategory.FadeOut(_c, 100);                        // 00438230 leaves FadesIn, and the theme that has a part left
        Assert.True(_c->Music == null && _c->FadesIn);
        Frame();
        Assert.Equal(("b.wav", 1, 400), (Name(), _c->Music->Fade, _c->Music->FadeTime));
        Free(theme);
    }

    [Fact]
    public void TheEndFadesFromThePlaceWhereItsTimeIsLeft()
    {
        EnbMusicTheme* theme = Theme(0f, .4f, "a");
        EnbMusicCategory.Add(_c, theme);
        Frame();
        uint last = 0;
        for (int n = 0; !_c->IsFadingOut; n++)
        {
            Assert.True(n < 100);
            last = _c->Music->Vt->GetPlace(_c->Music);
            Frame();
        }
        Assert.Equal((1000u, 550u, 600u), (_c->Music->Vt->GetDuration(_c->Music), last, _c->Music->Vt->GetPlace(_c->Music)));      // with 400 of 1000 ms left, not one frame later
        Free(theme);
    }

    [Fact]
    public void APartIsAsLoudAsTheMusicIsSet()
    {
        EnbWWAudioClass.SetMusicVolume(_e, 0.5f);
        EnbWWAudioClass.SetEffectVolume(_e, 1f);
        EnbMusicTheme* theme = Theme(0f, 0f, "a");
        EnbMusicCategory.Add(_c, theme);
        for (int i = 0; i < 3; i++) Frame();                      // a fade of 0 ms is silent until the next frame
        Assert.Equal(1f, _c->Music->Volume);
        int most = 0;
        for (int i = 0; i < 4410; i++) most = Math.Max(most, Math.Abs((int)_mix[i]));
        EnbWWAudioClass.SetMusicVolume(_e, 1f);
        Frame();
        int full = 0;
        for (int i = 0; i < 4410; i++) full = Math.Max(full, Math.Abs((int)_mix[i]));
        Assert.InRange(most, 1, full * 3 / 4);
        Free(theme);
    }

    [Fact]
    public void TheAnswersOfAFrame()
    {
        Assert.Equal(EnbMusicCategory.Nothing, Frame());
        EnbMusicTheme* a = Theme(0f, 0f, "a"), gone = Theme(0f, 0f, "gone"), b = Theme(0f, 0f, "b");
        EnbMusicCategory.Add(_c, a);
        EnbMusicCategory.Add(_c, gone);
        EnbMusicCategory.Add(_c, b);
        Assert.Equal(EnbMusicCategory.Playing, Frame());
        Assert.Equal((0, 1, 1), (_c->Music->SoundType, _c->Music->State, _c->Music->LoopCount));
        int answer;
        for (int n = 0; (answer = Frame()) == EnbMusicCategory.Playing; n++) Assert.True(n < 1000);
        Assert.Equal((EnbMusicCategory.ThemeOver, 2, 0), (answer, _c->Queue.Count, _c->CurrentComponent));
        Assert.Equal(EnbMusicCategory.ThemeOver, Frame());       // the file that is not there
        for (int n = 0; (answer = Frame()) == EnbMusicCategory.Playing; n++) Assert.True(n < 1000);
        Assert.Equal((EnbMusicCategory.AllOver, 0), (answer, _c->Queue.Count));
        Free(a);
        Free(gone);
        Free(b);
    }

    [Fact]
    public void TheFirstPartHasItsOwnFadeAndTheNextTheKindsWhenItWasFadedIn()
    {
        EnbMusicTheme* theme = Theme(.2f, 0f, "a", "b");
        EnbHeapVector<nint> all = default;
        for (int i = 0; i < 2; i++) all.Append(&theme->Components.First[i]);
        _c->Queue.PushBack(all);
        Frame();
        Assert.Equal("a.wav", Name());
        Frame();
        Assert.Equal((1, 200, 150), (_c->Music->Fade, _c->Music->FadeTime, _c->Music->FadeLeft));
        for (int n = 0; _c->Music->Fade != 0; n++)
        {
            Assert.True(n < 1000);
            Frame();
        }
        EnbMusicCategory.FadeIn(_c, 100);                         // the kind comes on
        Assert.True(_c->FadesIn);
        Assert.Equal((1, 100), (_c->Music->Fade, _c->Music->FadeTime));
        for (int n = 0; Name() == "a.wav"; n++)
        {
            Assert.True(n < 1000);
            Frame();
        }
        Assert.Equal(("b.wav", 2), (Name(), _c->CurrentComponent));
        Assert.Equal((0, 1f), (_c->Music->Fade, _c->Music->Volume));   // 004381E0 of the first took FadesIn back
        EnbMusicCategory.FadeOut(_c, 100);
        Assert.True(_c->Music == null && _c->Queue.Count == 0);
        EnbMusicCategory.FadeOut(_c, 100);
        EnbMusicCategory.FadeIn(_c, 100);                         // nothing plays: nothing changes
        Assert.False(_c->FadesIn);
        Free(theme);
    }
}
