using System.Runtime.CompilerServices;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The kinds of music, as the frame asks for them.</summary>
public enum EnbMusicType { None = -1, Wander = 0, Combat = 1, Planet = 2, Starbase = 3, Stargate = 4 }

/// <summary>One of each kind of music.</summary>
[InlineArray(EnbMusicManager.Types)]
internal struct EnbByMusicType<T> { private T _element; }

/// <summary>The music of the client (sclient +0x132C, 0x1FC bytes; musicmanager.cpp): the themes of music.ini by kind, and what plays of each. One, made with the client.
/// Its state is a block on the retail heap; music.ini (+0x1F4) is a managed object, as WWAudio.ini is.
/// <para>Not ported, for nothing that is reached calls it: 0043B190 and 00438800 (the name of the file that plays), 0043ACE0, 0043B7D0 and 0043BBA0, whose code stands
/// inline in the frame.</para></summary>
public sealed unsafe partial class EnbMusicManager
{
    /// <summary>How many kinds there are.</summary>
    public const int Types = 5;

    /// <summary>The state.</summary>
    public struct State
    {
        // +0x00: pointers to the themes of each kind, which it owns.
        internal EnbByMusicType<EnbHeapVector<nint>> Themes;
        // +0x50.
        internal EnbByMusicType<EnbMusicCategory> Categories;
        /// <summary>+0x1A4, +0x1A8.</summary>
        public int CurrentType, PreviousType;
        /// <summary>+0x1AC: the player's level.</summary>
        public int Level;
        /// <summary>+0x1B0: the sector whose own theme plays, -1 for none.</summary>
        public int SectorTheme;
        // +0x1B4, +0x1C8: milliseconds, by kind.
        internal EnbByMusicType<int> FadeIn, FadeOut;
        /// <summary>+0x1DC, +0x1E0: milliseconds between two themes.</summary>
        public int SilenceMin, SilenceMax;
        /// <summary>+0x1E4: nothing begins before this time; 0 for none.</summary>
        public uint NextTime;
        /// <summary>+0x1E8.</summary>
        public bool IsLoaded;
        /// <summary>+0x1EC: a sector that was entered, for the next frame.</summary>
        public int WantedSector;
        /// <summary>+0x1F0: one theme that plays alone, counted.</summary>
        public EnbAudibleSound* Alone;
        /// <summary>+0x1F8: off when the theme of a stargate is over, until another kind comes on.</summary>
        public bool IsOn;
    }

    private readonly State* _s = EnbRetailHeap.AllocateMemory<State>();
    private EnbIniClass _ini = new();      // +0x1F4

    /// <summary>For tests and the debug view.</summary>
    public ref readonly State Now => ref *_s;

    internal EnbMusicCategory* Category(int type) => (EnbMusicCategory*)Unsafe.AsPointer(ref _s->Categories[type]);      // the block does not move

    /// <summary>00439E40.</summary>
    public EnbMusicManager()
    {
        *_s = default;
        for (int i = 0; i < Types; i++) EnbMusicCategory.Construct(Category(i));
        _s->PreviousType = _s->SectorTheme = _s->WantedSector = -1;
        _s->SilenceMin = 10000;
        _s->SilenceMax = 30000;
        _s->IsOn = true;
        IEnbFileFactory files = EnbGameFiles.Factory;
        IEnbFileClass? file = files.GetFile("music.ini");
        _ini.LoadFromFile(file);
        if (file != null) files.ReturnFile(file);
    }

    /// <summary>0043A040.</summary>
    public void Destroy()
    {
        for (int i = 0; i < Types; i++)
        {
            ref EnbHeapVector<nint> themes = ref _s->Themes[i];
            for (nint* p = themes.First; p != themes.Last; p++)
            {
                EnbMusicTheme.Destruct((EnbMusicTheme*)*p);
                EnbRetailHeap.FreeMemory((void*)*p);
            }
            themes.Clear();
            EnbMusicCategory.Clear(Category(i));
        }
        StopAlone();
        StopStation();
        _ini.Dispose();
        _ini = default;
        for (int i = 0; i < Types; i++)
        {
            EnbMusicCategory.Destruct(Category(i));
            _s->Themes[i].Destruct();
        }
        EnbRetailHeap.FreeMemory(_s);
    }

    // Inline in five functions, and 0043BBA0.
    private void StopAlone()
    {
        if (_s->Alone == null) return;
        _s->Alone->Vt->Stop(_s->Alone, true);
        EnbHeapRefCountClass.ReleaseRef(&_s->Alone->Base.Counted);
        _s->Alone = null;
    }

    // ---- music.ini. ----

    // 0043B430, 0043B5A0, inline in 0043A1F0. The names are put in capitals first (00A41C70).
    private static int RaceOf(ReadOnlySpan<byte> name) => name.SequenceEqual("TERRAN"u8) ? 0 : name.SequenceEqual("JENQUAI"u8) ? 1 : name.SequenceEqual("PROGEN"u8) ? 2 : 8;

    private static int TypeOf(ReadOnlySpan<byte> name) =>
        name.SequenceEqual("COMBAT"u8) ? 1 : name.SequenceEqual("PLANET"u8) ? 2 : name.SequenceEqual("STARGATE"u8) ? 4 : name.SequenceEqual("STARBASE"u8) ? 3 : 0;

    private ReadOnlySpan<byte> Capitals(ReadOnlySpan<byte> section, ReadOnlySpan<byte> key, ReadOnlySpan<byte> otherwise, Span<byte> buffer)
    {
        _ini.GetString(section, key, otherwise, buffer);
        Span<byte> text = buffer[..EnbIniClass.StrLen(buffer)];
        foreach (ref byte c in text) if (c is >= (byte)'a' and <= (byte)'z') c -= 0x20;
        return text;
    }

    private int Milliseconds(ReadOnlySpan<byte> key, float otherwise) => (int)EnbX87.Ftol(_ini.GetFloat("Global"u8, key, otherwise) * 1000f);

    // "FadeIn-%02d" and the like.
    private static ReadOnlySpan<byte> Numbered(ReadOnlySpan<byte> name, int number, Span<byte> buffer)
    {
        name.CopyTo(buffer);
        System.Buffers.Text.Utf8Formatter.TryFormat(number, buffer[name.Length..], out int digits, new System.Buffers.StandardFormat('D', 2));
        return buffer[..(name.Length + digits)];
    }

    /// <summary>0043A1F0(race): the themes of that race, those of any race and those of all starbases, in the order of the file. Then each kind gets its themes in an order by
    /// chance, and nothing plays for five seconds.
    /// <para>As in retail the time a component fades out is read from its FadeIn as well; in music.ini the two are the same everywhere.</para></summary>
    private void Load(int race)
    {
        for (int i = 0; i < Types; i++)
        {
            _s->FadeIn[i] = 6000;
            _s->FadeOut[i] = 2000;
        }
        if (_ini.FindSection("Global"u8) != null)
        {
            _s->FadeIn[1] = Milliseconds("CombatFadeIn"u8, 6f);
            _s->FadeOut[1] = Milliseconds("CombatFadeOut"u8, 2f);
            _s->FadeIn[0] = Milliseconds("WanderFadeIn"u8, 6f);
            _s->FadeOut[0] = Milliseconds("WanderFadeOut"u8, 2f);
            _s->FadeIn[2] = Milliseconds("PlanetFadeIn"u8, 6f);
            _s->FadeOut[2] = Milliseconds("PlanetFadeOut"u8, 2f);
            _s->SilenceMin = Milliseconds("SilenceMin"u8, 0f);
            _s->SilenceMax = Milliseconds("SilenceMax"u8, 0f);
        }
        Span<byte> text = stackalloc byte[0x20], key = stackalloc byte[0x20];
        for (var node = _ini.FirstSection; node is { } at; node = at.Next)
        {
            var section = at.Name;
            if (!section.StartsWith("MusicTheme"u8)) continue;
            int of = RaceOf(Capitals(section, "Race"u8, "Other"u8, text)), type = TypeOf(Capitals(section, "Type"u8, "Wander"u8, text));
            if (of != race && of != 8 && type != (int)EnbMusicType.Starbase) continue;
            EnbMusicTheme* theme = EnbMusicTheme.Construct(EnbRetailHeap.AllocateMemory<EnbMusicTheme>());
            theme->Race = of;
            theme->Sector = _ini.GetInt(section, "Sector"u8, -1);
            theme->LevelAvailable = _ini.GetInt(section, "LevelAvailable"u8, 0);
            int count = _ini.GetInt(section, "ComponentCount"u8, 0);
            for (int i = 0; i < count; i++)
            {
                ReadOnlySpan<byte> name = Numbered("Component-"u8, i, key);
                bool isThere = _ini.FindEntry(section, name) != null;
                _ini.GetString(section, name, "None"u8, text);
                if (text[..EnbIniClass.StrLen(text)].SequenceEqual("None"u8)) EnbRetailReport.ReportAssertionFailure(0x00B6F0F0, 0x00B6F0AC, 0xCD);
                if (!isThere) break;                     // a count above what the section names: retail goes on with "None"
                float fade = _ini.GetFloat(section, Numbered("FadeIn-"u8, i, key), 0f);
                EnbMusicTheme.AddComponent(theme, text, fade, fade);
            }
            nint pointer = (nint)theme;
            _s->Themes[type].Append(&pointer);
        }
        _s->IsLoaded = true;
        for (int i = 0; i < Types; i++) Fill(i, 8);
        _s->NextTime = EnbTimerOrigin.GetMilliseconds() + 5000;
    }

    /// <summary>0043B1C0(kind, race of the starbase): the themes of the kind that the level and, on a starbase, its race allow and that belong to no sector, in an order by chance;
    /// the one that was the last before is left out when there are others. Combat plays for ever.</summary>
    private void Fill(int type, int starbaseRace)
    {
        EnbHeapVector<nint> all = _s->Themes[type];
        EnbMusicCategory* category = Category(type);
        if (_own is { } own && own.Fill(type, category, _s->Level))
        {
            if (type == (int)EnbMusicType.Combat) category->Loops = true;
            return;
        }

        if (all.Count == 0) return;
        EnbHeapVector<nint> fit = default;
        nint last = 0;                                   // also one that does not fit, when none does
        for (nint* p = all.First; p != all.Last; p++)
        {
            last = *p;
            var theme = (EnbMusicTheme*)last;
            if (theme->LevelAvailable <= _s->Level && theme->Sector == -1 && (type != (int)EnbMusicType.Starbase || theme->Race == starbaseRace)) fit.Append(p);
        }
        if (fit.Count > 1)
        {
            for (int i = 0; i < fit.Count; i++)
            {
                if (fit.First[i] != (nint)category->LastTheme) continue;
                Erase(ref fit, i);
                break;
            }
        }
        while (fit.Count != 0)
        {
            int i = EnbGameRandom.Bdbb84.Pick(0, fit.Count - 1);
            last = fit.First[i];
            EnbMusicCategory.Add(category, (EnbMusicTheme*)last);
            Erase(ref fit, i);
        }
        category->LastTheme = (EnbMusicTheme*)last;
        if (type == (int)EnbMusicType.Combat) category->Loops = true;
        fit.Destruct();
    }

    private static void Erase(ref EnbHeapVector<nint> from, int index)
    {
        for (nint* p = from.First + index + 1; p != from.Last; p++) p[-1] = *p;
        from.Last--;
    }

    // ---- The frame. ----

    // Inline in 0043AE30 and 0043B970, and 0043ACE0.
    private void Change(int type)
    {
        int before = _s->CurrentType;
        if (type == before) return;
        _s->IsOn = true;
        _s->PreviousType = before;
        _s->CurrentType = type;
        if (before != -1) EnbMusicCategory.FadeOut(Category(before), _s->FadeOut[before]);
        if (type != -1) EnbMusicCategory.FadeIn(Category(type), _s->FadeIn[type]);
    }

    private static bool? s_isOff;

    // -NOMUSIC. Retail looks at the command line in every frame.
    private static bool IsOff()
    {
        if (s_isOff is { } known) return known;
        var arguments = new EnbCommandLineIterator();
        arguments.Reset(0, 0);
        s_isOff = arguments.NextArgMatch("-NOMUSIC"u8.ToArray()) != null;
        return s_isOff.Value;
    }

    /// <summary>Tests only: the answer, or null to look again.</summary>
    internal static void SetOff(bool? off) => s_isOff = off;

    /// <summary>0043B0B2. EnbNext's own: the silence between two themes lasts as long as music.ini says. In retail it is over in the next frame on a PC that was on for a minute before the
    /// client started: 0043B04E counts its end from the client's first question for the time (004A3B40), and this compares it with timeGetTime, the time since Windows started. For
    /// retail's music without a pause ask EnbSystemTimer.TimeGetTime here.</summary>
    private bool IsSilenceOver() => EnbTimerOrigin.GetMilliseconds() > _s->NextTime;

    /// <summary>0043AE30(kind, level, race, race of the starbase), once a frame.</summary>
    public void Update(EnbMusicType kind, int level, int race, int starbaseRace)
    {
        int type = (int)kind is >= 0 and < Types ? (int)kind : -1;
        if (_own is { } own && (PlaysStation(own) || HoldsAlone(own))) return;
        if (_s->Alone != null)
        {
            if (_s->Alone->Vt->IsPlaying(_s->Alone)) return;
            StopAlone();
        }
        if (!_s->IsLoaded) Load(race);
        _s->Level = level;
        Change(type);
        if (IsOff() || type == -1 || _own is not null && Obey(_own, type, starbaseRace) || !_s->IsOn) return;
        if (_s->WantedSector != -1) EnterSector();
        if (_s->NextTime != 0)
        {
            if (IsSilenceOver()) _s->NextTime = 0;
            return;
        }
        bool silent = Category(type)->Music == null;
        int answer = EnbMusicCategory.Update(Category(type), _s->FadeIn[type]);
        if (_own is not null && silent && Category(type)->Music != null) Began(Category(type));
        if (answer is EnbMusicCategory.Nothing or EnbMusicCategory.AllOver && (_s->SectorTheme == -1 || !TakeSectorTheme(type, _s->SectorTheme))) Fill(type, starbaseRace);
        if (answer is not (EnbMusicCategory.ThemeOver or EnbMusicCategory.AllOver)) return;
        _s->NextTime = EnbTimerOrigin.GetMilliseconds() + (uint)EnbGameRandom.Bdbb84.Pick(_s->SilenceMin, _s->SilenceMax);
        if (type == (int)EnbMusicType.Stargate) _s->IsOn = false;
    }

    // 0043AF50 .. 0043AFB1: the sector's own themes, in every kind that has one.
    private void EnterSector()
    {
        int sector = _s->WantedSector;
        _s->WantedSector = -1;
        bool any = false;
        for (int i = 0; i < Types; i++) any |= TakeSectorTheme(i, sector);
        _s->SectorTheme = any ? sector : -1;
    }

    /// <summary>0043B860(sector), for one kind: its theme of the sector is the only one that waits. False without one.</summary>
    private bool TakeSectorTheme(int type, int sector)
    {
        EnbHeapVector<nint> all = _s->Themes[type];
        for (nint* p = all.First; p != all.Last; p++)
        {
            var theme = (EnbMusicTheme*)*p;
            if (theme->Sector != sector) continue;
            EnbMusicCategory.Clear(Category(type));
            EnbMusicCategory.Add(Category(type), theme);
            return true;
        }
        return false;
    }

    // ---- From the packets and the views. ----

    /// <summary>0043B760(sector): the client is in another sector.</summary>
    public void SetSector(int sector)
    {
        _s->WantedSector = sector;
        StopAlone();
    }

    /// <summary>0043ADF0: what plays fades out in two seconds.</summary>
    public void FadeOut()
    {
        if (_s->CurrentType != -1) EnbMusicCategory.FadeOut(Category(_s->CurrentType), 2000);
    }

    /// <summary>0043AD70: silence, and nothing waits.</summary>
    public void Clear()
    {
        for (int i = 0; i < Types; i++) EnbMusicCategory.Clear(Category(i));
        StopAlone();
    }

    /// <summary>0043B970(number): the first component of the section "MusicTheme-%03d" plays alone, LoopCount times, until it ends or another comes; below 0 it only stops.</summary>
    public void PlayAlone(int number)
    {
        StopAlone();
        if (number < 0 || _ini.IsNull || _own?.Station is not null) return;
        byte[] section = System.Text.Encoding.ASCII.GetBytes($"MusicTheme-{number:000}");
        if (_ini.FindSection(section) == null) return;
        Span<byte> name = stackalloc byte[0x20];
        _ini.GetString(section, "Component-00"u8, "None"u8, name);
        if (name[..EnbIniClass.StrLen(name)].SequenceEqual("None"u8)) return;
        int loops = _ini.GetInt(section, "LoopCount"u8, 0);
        fixed (byte* text = name) _s->Alone = EnbWWAudioClass.CreateSoundEffect(EnbWWAudio.Engine, text);
        if (_s->Alone == null) return;
        _s->Alone->Vt->SetSoundType(_s->Alone, 0);
        _s->Alone->Vt->SetLoopCount(_s->Alone, loops);
        _s->Alone->Vt->Play(_s->Alone, true);
        Change(-1);
        fixed (byte* text = name) _own?.Began(text);
    }
}
