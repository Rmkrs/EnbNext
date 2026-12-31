using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>One file of a theme (0xC bytes on the retail heap; musiccomponent.cpp).</summary>
public unsafe struct EnbMusicComponent
{
    /// <summary>+0x00: a copy of the name, its own block.</summary>
    public byte* FileName;
    /// <summary>+0x04, +0x08: milliseconds.</summary>
    public float FadeIn, FadeOut;

    /// <summary>004370C0(name, seconds, seconds).</summary>
    public static EnbMusicComponent* Construct(EnbMusicComponent* self, ReadOnlySpan<byte> name, float fadeIn, float fadeOut)
    {
        self->FadeIn = fadeIn * 1000f;
        self->FadeOut = fadeOut * 1000f;
        name = name[..EnbRslSoundSystem.Length(name)];
        self->FileName = (byte*)EnbRetailHeap.AllocateMemory((uint)name.Length + 1);     // DuplicateCString 009D05B0
        name.CopyTo(new Span<byte>(self->FileName, name.Length));
        self->FileName[name.Length] = 0;
        return self;
    }

    /// <summary>00437140.</summary>
    public static void Destruct(EnbMusicComponent* self)
    {
        EnbRetailHeap.FreeMemory(self->FileName);
        self->FileName = null;
    }
}

/// <summary>A theme of music.ini (0x1C bytes on the retail heap; musictheme.cpp).</summary>
public unsafe struct EnbMusicTheme
{
    /// <summary>+0x00: pointers to its components, which it owns.</summary>
    public EnbHeapVector<nint> Components;
    /// <summary>+0x10: -1 for any sector.</summary>
    public int Sector;
    /// <summary>+0x14.</summary>
    public int LevelAvailable;
    /// <summary>+0x18: 0 Terran, 1 Jenquai, 2 Progen, 8 any other.</summary>
    public int Race;

    /// <summary>0043BFD0.</summary>
    public static EnbMusicTheme* Construct(EnbMusicTheme* self)
    {
        self->Components.Construct();
        self->Sector = -1;
        self->LevelAvailable = 0;
        self->Race = 8;
        return self;
    }

    /// <summary>0043C100.</summary>
    public static void AddComponent(EnbMusicTheme* self, ReadOnlySpan<byte> name, float fadeIn, float fadeOut)
    {
        var component = (nint)EnbMusicComponent.Construct(EnbRetailHeap.AllocateMemory<EnbMusicComponent>(), name, fadeIn, fadeOut);
        self->Components.Append(&component);
    }

    /// <summary>0043C010.</summary>
    public static void Destruct(EnbMusicTheme* self)
    {
        for (nint* p = self->Components.First; p != self->Components.Last; p++)
        {
            var component = (EnbMusicComponent*)*p;
            EnbMusicComponent.Destruct(component);
            EnbRetailHeap.FreeMemory(component);
        }
        self->Components.Destruct();
    }
}

/// <summary>What plays of one kind of music (0x44 bytes, five of them in the music manager; musiclist.cpp): the themes that wait, the first of which plays, one component
/// after the other.</summary>
public unsafe struct EnbMusicCategory
{
    /// <summary>The answers of <see cref="Update"/>: 0 it plays or waits, 1 there is nothing, 2 a theme is over and another waits, 3 the last one is over.</summary>
    public const int Playing = 0, Nothing = 1, ThemeOver = 2, AllOver = 3;

    /// <summary>+0x00: the allocator of the deque, which has no fields.</summary>
    public byte Allocator;
    /// <summary>+0x04 .. +0x2F: the themes that wait, each a vector of pointers to components, which it does not own.</summary>
    public EnbHeapStdDeque<EnbHeapVector<nint>> Queue;
    /// <summary>+0x30: the component of the first theme that comes next.</summary>
    public int CurrentComponent;
    /// <summary>+0x34: counted.</summary>
    public EnbAudibleSound* Music;
    /// <summary>+0x38: the last component of a theme fades out.</summary>
    public bool IsFadingOut;
    /// <summary>+0x39: the kind was faded in: a component behind the first fades in too.</summary>
    public bool FadesIn;
    /// <summary>+0x3C: the theme that was put in last, for the manager.</summary>
    public EnbMusicTheme* LastTheme;
    /// <summary>+0x40: a component plays for ever (combat).</summary>
    public bool Loops;

    /// <summary>00437180.</summary>
    public static void Construct(EnbMusicCategory* self) => *self = default;

    /// <summary>00437540.</summary>
    public static void Destruct(EnbMusicCategory* self) => Clear(self);

    // 00439B70 or 00438B60 of the first theme, then pop_front.
    internal static void DropFirst(EnbMusicCategory* self)
    {
        self->CurrentComponent = 0;
        self->Queue.Front.Destruct();
        self->Queue.PopFront();
    }

    /// <summary>Not in the original client: a theme of one component that waits before all others.</summary>
    internal static void AddFirst(EnbMusicCategory* self, EnbMusicTheme* theme)
    {
        int before = self->Queue.Count;
        Add(self, theme);
        if (self->Queue.Count == before) return;
        for (int i = 0; i < before; i++)
        {
            var next = self->Queue.Front;
            self->Queue.PopFront();
            self->Queue.PushBack(next);
        }
    }

    /// <summary>Not in the original client: only the theme that plays is left.</summary>
    internal static void DropAllButFirst(EnbMusicCategory* self)
    {
        if (self->Queue.Count < 2) return;
        var first = self->Queue.Front;
        self->Queue.PopFront();
        while (self->Queue.Count != 0)
        {
            self->Queue.Front.Destruct();
            self->Queue.PopFront();
        }

        self->Queue.PushBack(first);
    }

    private static void LetMusicGo(EnbMusicCategory* self)
    {
        EnbHeapRefCountClass.ReleaseRef(&self->Music->Base.Counted);
        self->Music = null;
    }

    /// <summary>004381E0.</summary>
    public static void Stop(EnbMusicCategory* self)
    {
        if (self->Music == null) return;
        self->Music->Vt->Stop(self->Music, true);
        LetMusicGo(self);
        self->IsFadingOut = self->FadesIn = false;
    }

    /// <summary>00438460: it stops, and nothing waits any more.</summary>
    public static void Clear(EnbMusicCategory* self)
    {
        Stop(self);
        while (self->Queue.Count != 0) DropFirst(self);
        self->CurrentComponent = 0;
    }

    /// <summary>00437920: one component of the theme, by chance, waits as a theme of its own. One without components is reported; retail reads behind its list then.</summary>
    public static void Add(EnbMusicCategory* self, EnbMusicTheme* theme)
    {
        if (theme == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B6EFE0, 0x00B6EFF8, 0x61);
            return;
        }
        int count = theme->Components.Count;
        if (count == 0)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B6EFB8, 0x00B6EFF8, 0x62);
            return;
        }
        nint component = theme->Components.First[EnbGameRandom.Bdbb84.Pick(0, count - 1)];
        EnbHeapVector<nint> one = default;
        one.Append(&component);
        self->Queue.PushBack(one);            // retail puts a copy in and frees its own
    }

    /// <summary>00437C30(milliseconds), once a frame for the kind that is on: a component that has ended is let go, the next one of the theme begins; behind the last one
    /// the theme leaves the queue. A file that is not there is passed over, one a frame.
    /// <para>Retail works on a copy of the theme, made and freed in each call.</para></summary>
    public static int Update(EnbMusicCategory* self, int fadeIn)
    {
        if (self->Music != null && self->Music->Vt->IsPlaying(self->Music))
        {
            UpdateFadeOut(self);
            return Playing;
        }
        if (self->Queue.Count == 0)
        {
            Stop(self);                       // no music without its theme: 004381E0 and 00438230 let both go
            return Nothing;
        }
        nint* theme = self->Queue.Front.First;
        int count = self->Queue.Front.Count;
        if (self->Music != null)
        {
            Stop(self);
            if (count <= self->CurrentComponent) return EndTheme(self);
        }
        var component = (EnbMusicComponent*)theme[self->CurrentComponent];
        self->Music = EnbWWAudioClass.CreateSoundEffect(EnbWWAudio.Engine, component->FileName);
        if (self->Music == null)
        {
            self->CurrentComponent++;
            return count <= self->CurrentComponent ? EndTheme(self) : Playing;
        }
        EnbAudibleSound* music = self->Music;
        music->Vt->SetSoundType(music, 0);
        music->Vt->Play(music, true);
        if (self->Loops) music->Vt->SetLoopCount(music, 0);
        music->Vt->SetVolume(music, 1f);
        if (self->CurrentComponent == 0) music->Vt->FadeIn(music, (int)EnbX87.Ftol(component->FadeIn));
        else if (self->FadesIn) music->Vt->FadeIn(music, fadeIn);
        self->CurrentComponent++;
        return Playing;
    }

    private static int EndTheme(EnbMusicCategory* self)
    {
        DropFirst(self);
        return self->Queue.Count != 0 ? ThemeOver : AllOver;
    }

    /// <summary>00438070: the last component of a theme fades out by its own time before its end.</summary>
    private static void UpdateFadeOut(EnbMusicCategory* self)
    {
        if (self->IsFadingOut || self->Queue.Count == 0 || self->CurrentComponent != self->Queue.Front.Count || self->CurrentComponent == 0) return;
        int time = (int)EnbX87.Ftol(((EnbMusicComponent*)self->Queue.Front.First[self->CurrentComponent - 1])->FadeOut);
        EnbAudibleSound* music = self->Music;
        if ((int)music->Vt->GetPlace(music) < (int)music->Vt->GetDuration(music) - time) return;
        self->IsFadingOut = true;
        music->Vt->FadeOut(music, time);
    }

    /// <summary>00438230: another kind of music comes on: this one fades out by itself and is let go; a theme whose last component it was leaves the queue. As in retail
    /// IsFadingOut stays as it is.</summary>
    public static void FadeOut(EnbMusicCategory* self, int milliseconds)
    {
        if (self->Music == null) return;
        self->Music->Vt->FadeOut(self->Music, milliseconds);
        LetMusicGo(self);
        if (self->Queue.Count != 0 && self->Queue.Front.Count <= self->CurrentComponent) DropFirst(self);
    }

    /// <summary>00438430.</summary>
    public static void FadeIn(EnbMusicCategory* self, int milliseconds)
    {
        if (self->Music == null) return;
        self->Music->Vt->FadeIn(self->Music, milliseconds);
        self->FadesIn = true;
    }
}
