using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using EnbNext.Assets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the music player of Next on the ported client; its window and its choices are its own (<see cref="EnbMusicPlayer"/>). Left alone it changes nothing. The pieces the player chooses, those of the races he wants and the
/// files of his own wait and play in the client's own music (<see cref="EnbMusicManager.Own"/>), with its fades, its volume and its silences.</summary>
internal sealed unsafe class EnbNextMusic
{
    /// <summary>"Previous" goes back to the beginning of a piece that has played for longer (milliseconds).</summary>
    internal const uint BackToStart = 4000;

    /// <summary>So many pieces "Previous" can go back.</summary>
    internal const int Remembered = 50;

    private const string OwnName = "enbnext-music-", RadioName = "enbnext-radio-";
    private static readonly string[] s_kinds = ["Wander", "Combat", "Planet", "Starbase", "Stargate"];

    private readonly Func<EnbMusicManager?> _music;
    private readonly Func<int?> _playersRace;
    private readonly Dictionary<EnbRetailMusicTheme, nint> _themes = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<string, EnbMusicTrack> _byName = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<EnbMusicTrack> _played = [];
    private readonly List<EnbRetailMusicTheme> _fit = [];
    private EnbRetailMusicCatalog? _catalog;
    private IReadOnlyList<EnbRetailMusicTheme> _own = [];
    private Task<(IReadOnlyList<EnbRetailMusicTheme> Themes, string? Error)>? _scan;
    private EnbMusicManager? _manager;
    private OwnFiles? _files;
    private int _races, _race = -1;
    private bool _changed;
    private IEnbRadioReceiver? _radio;

    /// <summary>Who receives a radio station: made with the first one the player chooses.</summary>
    internal Func<IEnbRadioReceiver>? MakeRadio;

    /// <summary>The station in place of the music of the game; null: there is none.</summary>
    internal EnbRadioNow? Station => Player.Station is null ? null : Player.Radio;

    /// <summary>What the window shows and asks for.</summary>
    public EnbMusicPlayer Player { get; } = new() { RescanRequested = false };

    public EnbNextMusic(EnbSClient client) : this(() => client.Music132C, () => ((IEnbMusicPlace)client).PlayerRace) { }

    internal EnbNextMusic(Func<EnbMusicManager?> music, Func<int?> race) => (_music, _playersRace) = (music, race);

    /// <summary>Once a frame behind the client's.</summary>
    public void Step()
    {
        var there = _music();
        StepRadio(there is not null);
        if (there is not { } manager)
        {
            _manager = null;
            (Player.Current, Player.Category, Player.Position, Player.Duration) = (null, "", 0, 0);
            return;
        }

        if (_playersRace() is { } race) Player.OwnRace = race;
        if (_catalog is null) ReadCatalog();
        LookForOwn();
        if (Player.Races != _races || Player.OwnRace != _race && Player.Races != 0) _changed = true;
        (_races, _race) = (Player.Races, Player.OwnRace);
        if (_manager != manager) (_manager, manager.Own, _changed) = (manager, this, _changed || ChoosesAny());
        Publish(manager);
    }

    // Whoever makes a pause leaves the station, and comes back to what it sends then.
    private void StepRadio(bool there)
    {
        string? address = there && !Player.Paused ? Player.Station?.Address : null;
        bool again = Player.Again;
        Player.Again = false;
        if (_radio is null)
        {
            if (address is null || MakeRadio is null) return;
            _radio = MakeRadio();
            Files().Radio = _radio.Sound;
        }

        if (again && _radio.Now.State is EnbRadioState.Waiting or EnbRadioState.Refused) _radio.Tune(null);
        _radio.Tune(address);
        Player.Radio = _radio.Now;
    }

    /// <summary>The sound of the station, as the sound engine finds it.</summary>
    internal static string NameOf(EnbRadioNow now) => FormattableString.Invariant($"{RadioName}{now.Generation}-{now.Rate}.wav");

    private bool ChoosesAny()
    {
        for (int i = 0; i < 3; i++) if (Chooses(i)) return true;
        return false;
    }

    private void Publish(EnbMusicManager manager)
    {
        int type = manager.Now.CurrentType;
        Player.Category = manager.Now.IsLoaded && type is >= 0 and < EnbMusicManager.Types ? s_kinds[type] : "";
        EnbAudibleSound* sound = manager.Sound;
        if (sound == null)
        {
            (Player.Current, Player.Position, Player.Duration) = (null, 0, 0);
            return;
        }

        (Player.Position, Player.Duration) = (EnbMusicManager.PlaceOf(sound) / 1000.0, sound->Vt->GetDuration(sound) / 1000.0);
    }

    // ---- What there is. ----

    private void ReadCatalog()
    {
        _catalog = new([], 0, 0);
        try
        {
            if (EnbGameFiles.Factory.GetFile("music.ini") is { } file)
            {
                try
                {
                    if (file.Open(1) == 1)
                    {
                        byte[] bytes = new byte[Math.Max(0, file.Size())];
                        int read = file.Read(bytes);
                        _catalog = EnbRetailMusicCatalog.Parse(EnbRetailIniDocument.Parse(Encoding.Latin1.GetString(bytes, 0, Math.Max(0, read))));
                    }
                }
                finally
                {
                    file.Close();
                    EnbGameFiles.Factory.ReturnFile(file);
                }
            }
        }
        catch (Exception e) when (e is InvalidDataException or IOException or FormatException) { EnbProblemReports.Report("Music", e.ToString()); }
        List();
    }

    private void LookForOwn()
    {
        if (Player.RescanRequested)
        {
            Player.RescanRequested = false;
            string folder = Player.Folder;
            _scan = Task.Run(() => EnbMusicPlayer.LoadFolder(folder));
        }

        if (_scan is not { IsCompleted: true } scan) return;
        _scan = null;
        (var own, Player.FolderError) = scan.GetAwaiter().GetResult();
        Player.OwnCount = own.Count;
        if (own.Count == 0 && _own.Count == 0) return;
        _own = own;
        Files().Take(own);
        _changed = true;
        List();
    }

    private OwnFiles Files()
    {
        if (_files is null) EnbWWAudioClass.OwnFiles = _files = new(EnbWWAudioClass.OwnFiles);
        return _files;
    }

    private void List()
    {
        Player.Library = EnbMusicPlayer.BuildLibrary(_catalog!, _own);
        _byName.Clear();
        foreach (var track in Player.Library) _byName.TryAdd(NameOf(track.Component), track);
    }

    // The sound engine knows a file of the player's by this name: his path may have letters that no name in the game has.
    private string NameOf(EnbRetailMusicComponent component) => _files?.NameOf(component.ResourceName) ?? component.ResourceName;

    // Between the sound engine and the files of the game stand those of the player, and his radio. The mixing thread asks too.
    private sealed class OwnFiles(IEnbFileFactory? others) : IEnbFileFactory
    {
        private readonly Dictionary<string, string> _names = new(StringComparer.Ordinal);
        private volatile string[] _paths = [];
        private volatile EnbRadioRing? _radio;

        public EnbRadioRing? Radio { set => _radio = value; }

        public IEnbFileFactory? Others => others;

        private IEnbFileFactory Next => others ?? EnbGameFiles.Factory;

        // One that was there keeps its number.
        public void Take(IReadOnlyList<EnbRetailMusicTheme> own)
        {
            var paths = new List<string>(_paths);
            foreach (var theme in own)
            {
                string path = theme.Components[0].ResourceName;
                if (!_names.TryAdd(path, OwnName + paths.Count.ToString(CultureInfo.InvariantCulture) + Path.GetExtension(path).ToLowerInvariant())) continue;
                paths.Add(path);
            }

            _paths = [.. paths];
        }

        public string? NameOf(string path) => _names.GetValueOrDefault(path);

        public IEnbFileClass? GetFile(string name)
        {
            int end = name.IndexOf('.');
            if (name.StartsWith(RadioName, StringComparison.Ordinal) && _radio is { } radio && name.IndexOf('-', RadioName.Length) is var line && line > 0 && end > line
                && int.TryParse(name.AsSpan(RadioName.Length, line - RadioName.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int generation)
                && int.TryParse(name.AsSpan(line + 1, end - line - 1), NumberStyles.None, CultureInfo.InvariantCulture, out int rate)) return new EnbRadioFile(radio, generation, rate);
            if (!name.StartsWith(OwnName, StringComparison.Ordinal)) return Next.GetFile(name);
            var paths = _paths;
            return end > 0 && int.TryParse(name.AsSpan(OwnName.Length, end - OwnName.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int i) && i < paths.Length ? new EnbRawFileClass(EnbNext.Installation.EnbPathCase.Resolve(paths[i])) { ReadShare = FileShare.ReadWrite | FileShare.Delete } : null;
        }

        public void ReturnFile(IEnbFileClass file)
        {
            if (file is EnbRawFileClass or EnbRadioFile) file.Close();
            else Next.ReturnFile(file);
        }
    }

    // ---- What the music asks. ----

    /// <summary>It is for the player to say what plays of that kind: he wants the music of other races, or has files of his own for it.</summary>
    private bool Chooses(int type)
    {
        if (type is not ((int)EnbMusicType.Wander or (int)EnbMusicType.Combat or (int)EnbMusicType.Planet)) return false;
        if (Player.Races != 0) return true;
        foreach (var theme in _own) if (theme.Type.Equals(s_kinds[type], StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    /// <summary>What waits is to be chosen anew.</summary>
    internal bool TakeChanged()
    {
        bool changed = _changed;
        _changed = false;
        return changed;
    }

    /// <summary>In place of 0043B1C0, with its rules (EnbRetailMusicCatalog.FillPlaylist): the themes of the races the player wants and his own files, in an order by chance; false: the client's own rule is the one.</summary>
    internal bool Fill(int type, EnbMusicCategory* category, int level)
    {
        if (!Chooses(type)) return false;
        _fit.Clear();
        Add(_catalog!.Themes);
        Add(_own);
        void Add(IReadOnlyList<EnbRetailMusicTheme> themes)
        {
            foreach (var theme in themes)
                if (theme.Sector == -1 && theme.LevelAvailable <= level && theme.Components.Count > 0 && Player.RaceIncluded(theme.Race) && theme.Type.Equals(s_kinds[type], StringComparison.OrdinalIgnoreCase)) _fit.Add(theme);
        }

        if (_fit.Count == 0) return false;
        nint last = (nint)category->LastTheme;
        if (_fit.Count > 1) _fit.RemoveAll(t => _themes.TryGetValue(t, out nint made) && made == last);
        while (_fit.Count != 0)
        {
            int i = EnbGameRandom.Bdbb84.Pick(0, _fit.Count - 1);
            category->LastTheme = ThemeOf(_fit[i]);
            EnbMusicCategory.Add(category, category->LastTheme);
            _fit.RemoveAt(i);
        }

        return true;
    }

    /// <summary>It as the client has its themes; it stays as long as this does, for the client holds it while it waits.</summary>
    internal EnbMusicTheme* ThemeOf(EnbRetailMusicTheme theme)
    {
        if (_themes.TryGetValue(theme, out nint there)) return (EnbMusicTheme*)there;
        EnbMusicTheme* made = EnbMusicTheme.Construct(EnbRetailHeap.AllocateMemory<EnbMusicTheme>());
        (made->Race, made->Sector, made->LevelAvailable) = (theme.Race, theme.Sector, theme.LevelAvailable);
        foreach (var component in theme.Components)
            EnbMusicTheme.AddComponent(made, Encoding.Latin1.GetBytes(NameOf(component) + "\0"), (float)component.FadeInSeconds, (float)component.FadeOutSeconds);
        _themes.Add(theme, (nint)made);
        return made;
    }

    /// <summary>The piece of that file has begun.</summary>
    internal void Began(byte* file)
    {
        string name = Encoding.Latin1.GetString(MemoryMarshal.CreateReadOnlySpanFromNullTerminated(file));
        if (!_byName.TryGetValue(name, out var track)) track = new(new(0, EnbMusicPlayer.OtherRace, "", 0, -1, 0, [new(name, 0, 0)]), EnbMusicPlayer.PieceName(name), "");
        Player.Current = track;
        _played.Add(track);
        if (_played.Count > Remembered) _played.RemoveAt(0);
    }

    internal bool HasPrevious => _played.Count > 1;

    /// <summary>The piece before the one that plays, or the last one when none does.</summary>
    internal EnbMusicTrack? TakePrevious()
    {
        if (Player.Current is not null && _played.Count > 1) _played.RemoveAt(_played.Count - 1);
        if (_played.Count == 0) return null;
        var last = _played[^1];
        _played.RemoveAt(_played.Count - 1);
        return last;
    }

    /// <summary>The client ends, or another one plays.</summary>
    public void Leave()
    {
        if (_music() is { } manager && manager.Own == this) manager.Own = null;
        _manager = null;
        _radio?.Dispose();
        _radio = null;
        if (_files is not null && ReferenceEquals(EnbWWAudioClass.OwnFiles, _files)) EnbWWAudioClass.OwnFiles = _files.Others;
        _files = null;
        foreach (nint theme in _themes.Values)
        {
            EnbMusicTheme.Destruct((EnbMusicTheme*)theme);
            EnbRetailHeap.FreeMemory((void*)theme);
        }

        _themes.Clear();
    }
}
