using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

public unsafe partial class EnbSClient
{
    /// <summary>Not in the original client: the missions the player follows; the client's window of the missions has a button for it then.</summary>
    internal EnbNextMissions? OwnMissions { get; set; }
}

/// <summary>Not in the original client: the missions the player follows, for each of his characters by its number, in the order he began to follow them.</summary>
public sealed class EnbTrackedBook
{
    public Dictionary<uint, List<int>> Characters { get; private set; } = [];

    /// <summary>Something of it is another: it is to be kept.</summary>
    public Action? Changed { get; set; }

    public void Load(Dictionary<uint, List<int>> characters) => Characters = characters;

    public List<int>? Of(uint character, bool create = false)
    {
        if (!Characters.TryGetValue(character, out var list) && create) Characters.Add(character, list = []);
        return list;
    }
}

/// <summary>Not in the original client: the tracker of missions on the ported client: which the player follows, what of them is to be done now and how long there is for it. Which stay in the list is a rule (<see cref="EnbTrackedMissions"/>); the words and
/// the times are those of the client's own window of the missions.</summary>
public sealed unsafe class EnbNextMissions(EnbSClient client, EnbNextWaypoints waypoints, EnbTrackedBook book) : IEnbOwnTrackedMissions
{
    private const int Notice = 0x13;

    private readonly List<EnbMissionTrackerEntry> _shown = [], _scratch = [];
    private readonly List<nint> _listed = [];
    private readonly List<(int Id, bool CanClear)> _status = [], _given = [];
    private readonly List<int> _before = [], _told = [];
    private readonly Dictionary<int, Said> _said = [];
    private EnbOwnMissionTracker? _window;
    private uint _character;
    private bool _knows;

    // The texts of a mission, made again only when it changes.
    private sealed class Said
    {
        public string Name = "", Step = "", Timer = "";
        public int Left = int.MinValue;
        public ulong Letters;
    }

    public EnbTrackedBook Book { get; } = book;

    /// <summary>The player's options; off at first.</summary>
    public bool Shows { get; private set; }
    public bool InStations { get; private set; }
    public bool HasBackground { get; private set; } = true;
    public bool FollowsNew { get; private set; }
    public bool IsModern { get; private set; }

    /// <summary>In the Modern UI a click shows the mission in the window of the missions; that window hears of it here.</summary>
    public Action<int>? Opened { get; set; }

    /// <summary>What the tracker shows; it moves its number when that is another.</summary>
    internal IReadOnlyList<EnbMissionTrackerEntry> Entries => _shown;
    internal int Version { get; private set; }

    internal bool PointsArrow => waypoints.ShowsArrow && !IsModern;

    /// <summary>The client tells the player of a new mission: it is new also when he had one with this number before, which the list alone does not show.</summary>
    internal void HearNew(int id) => _told.Add(id);

    // As the server means the number, and so in the file: retail's client keeps its bytes turned (0086EDB0).
    private uint Character => System.Buffers.Binary.BinaryPrimitives.ReverseEndianness((uint)client.AvatarId);

    public void Take(EnbQualityOfLifeOptions options) =>
        (Shows, InStations, HasBackground, FollowsNew, IsModern) = (options.MissionTracker, options.MissionTrackerStations, options.MissionTrackerBackground, options.MissionTrackerAutoTrack, options.ModernUi);

    internal EnbOwnMissionTracker Show(EnbOwnDesk desk) => _window ??= new(desk, this);

    public bool IsTracked(int id) => Book.Of(Character)?.Contains(id) == true;

    public void Toggle(int id)
    {
        var list = Book.Of(Character, true)!;
        if (!list.Remove(id)) list.Add(id);
        Book.Changed?.Invoke();
    }

    // Those with a name, the one that began last first. False: the client has none yet.
    private bool List()
    {
        _listed.Clear();
        if (((IEnbInterfaceClient)client).PlayerTree12C0 is var player && player == null) return false;
        var missions = &((EnbLocalPlayerAuxData*)player)->Missions;
        if (missions->Property.State == 0) return false;
        for (var at = missions->Begin; at < missions->End; at++)
        {
            var mission = (EnbMissionAuxData*)*at;
            if (mission->Name.Value == null || *mission->Name.Value == 0) continue;
            int place = _listed.Count;
            while (place > 0 && ((EnbMissionAuxData*)_listed[place - 1])->StartTime.Value < mission->StartTime.Value) place--;
            _listed.Insert(place, (nint)mission);
        }

        return true;
    }

    /// <summary>Once a frame.</summary>
    internal void Step()
    {
        if (!client.IsLoading) Follow();
        bool shown = _shown.Count > 0 && !client.IsLoading;
        if (_window is not { } window || window.IsOpen == shown) return;
        if (shown) window.Open();
        else window.Close();
    }

    private void Follow()
    {
        if (Character != _character)
        {
            (_character, _knows) = (Character, false);
            _before.Clear();
            _told.Clear();
            _said.Clear();
        }

        bool there = List();
        if (there) Keep();
        _scratch.Clear();
        if (there && Shows && (InStations || !client.IsInAvatarPresentation) && Book.Of(_character) is { } tracked)
            foreach (int id in tracked)
                if (Find(id) is var mission && mission != null) _scratch.Add(Say(id, mission));
        bool same = _scratch.Count == _shown.Count;
        for (int i = 0; same && i < _scratch.Count; i++) same = _scratch[i] == _shown[i];
        if (same) return;
        _shown.Clear();
        _shown.AddRange(_scratch);
        Version++;
    }

    private EnbMissionAuxData* Find(int id)
    {
        foreach (nint mission in _listed) if (((EnbMissionAuxData*)mission)->ID.Value == id) return (EnbMissionAuxData*)mission;
        return null;
    }

    // Those that are over or were given up go; one the player just got comes, when he wants it so. What he has when he comes is not new.
    private void Keep()
    {
        _status.Clear();
        _given.Clear();
        foreach (nint at in _listed)
        {
            var mission = (EnbMissionAuxData*)at;
            var status = (mission->ID.Value, EnbMissionWindow.IsOver(mission));
            _status.Add(status);
            if (_knows && mission->Stage.Value < 2 && !_before.Contains(status.Value) || _told.Contains(status.Value)) _given.Add(status);
        }

        _told.Clear();

        _knows = true;
        bool follows = Shows && FollowsNew;
        if (Book.Of(_character, follows && _given.Count > 0) is { } tracked && EnbTrackedMissions.Update(tracked, _status, _before, _given, follows)) Book.Changed?.Invoke();
        if (_status.Count == 0) return;
        _before.Clear();
        foreach (var (id, _) in _status) _before.Add(id);
    }

    private static EnbMissionStageAuxData* StageOf(EnbMissionAuxData* mission)
    {
        int stage = mission->Stage.Value - 1;
        return stage >= 0 && stage < mission->Stages.End - mission->Stages.Begin ? (EnbMissionStageAuxData*)mission->Stages.Begin[stage] : null;
    }

    private EnbMissionTrackerEntry Say(int id, EnbMissionAuxData* mission)
    {
        if (!_said.TryGetValue(id, out var said)) _said.Add(id, said = new());
        var stage = StageOf(mission);
        int end = mission->IsComplete.Value != 0 ? 1 : mission->IsFailed.Value != 0 ? 2 : mission->IsExpired.Value != 0 ? 3 : 0;
        ulong letters = Letters(Letters((ulong)(uint)mission->Stage.Value << 32 | (uint)mission->StageCount.Value * 4 + (uint)end, mission->Name.Value), stage == null ? null : stage->Text.Value);
        if (letters != said.Letters)
        {
            said.Letters = letters;
            said.Name = TextOf(mission->Name.Value);
            EnbHeapString step = default;
            step.Construct();
            EnbMissionWindow.SayStep(mission, ref step);
            said.Step = TextOf(step.CStr());
            step.Destruct();
        }

        int left = EnbMissionWindow.TimeLeft(mission, client.FrameTime), shows = left < 1 ? -1 : EnbNext.Presentation.EnbPlayerMissions.TimerDisplay(left, 0);
        if (shows != said.Left) (said.Left, said.Timer) = (shows, EnbNext.Presentation.EnbPlayerMissions.TimerText(shows));

        return new(id, said.Name, said.Step, said.Timer);
    }

    // FNV: whether a text is another one is asked in each frame.
    private static ulong Letters(ulong from, byte* text)
    {
        from = (from ^ 0xCBF29CE484222325) * 0x100000001B3;
        if (text == null) return from;
        for (; *text != 0; text++) from = (from ^ *text) * 0x100000001B3;
        return from;
    }

    private static string TextOf(byte* text) => text == null ? "" : Encoding.Latin1.GetString(EnbGadget.TextOf(text));

    // ---- what the tracker is clicked for

    internal void Click(int id)
    {
        if (IsModern) Opened?.Invoke(id);
        else PointAt(id);
    }

    /// <summary>A mission has no place: the arrow points to what of this sector its step names, the longest such name; else it is said that there is none.</summary>
    public void PointAt(int id)
    {
        if (!waypoints.ShowsArrow || waypoints.Routes.CurrentSector() is not { } sector || !List() || Find(id) is var mission && mission == null) return;
        string step = Say(id, mission).Step, best = "";
        EnbClientGameObject? found = null;
        EnbHeapString name = default;
        for (var node = client.GameObjects.First; node is not null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
        {
            var obj = node.NodeObject!;
            if (obj.ObjectType == 1) continue;
            obj.GetDisplayName(ref name);
            string text = Encoding.Latin1.GetString(name.Span);
            if (text.Length < 3 || text.Length <= best.Length || !step.Contains(text, StringComparison.OrdinalIgnoreCase)) continue;
            (found, best) = (obj, text);
        }

        name.Destruct();
        if (found is not null)
        {
            waypoints.Book.SetActive(new(sector, waypoints.Routes.Galaxy?.Find(sector)?.Name ?? "", found.GetPosition(), best));
            return;
        }

        byte[] said = Encoding.Latin1.GetBytes($"No target for \"{TextOf(mission->Name.Value)}\" found in this sector.\0");
        fixed (byte* p = said) client.AddChatMessage(Notice, p, false);
    }

    internal void Leave()
    {
        _window?.Close();
        _window?.Dispose();
        _window = null;
        _shown.Clear();
    }
}
