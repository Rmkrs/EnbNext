using System.Globalization;
using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the frame of the player or of his target in the Modern UI on the ported client: his face or the object itself, level and name, hull, shield and energy. What it shows is what the client's own cockpit and scanner go by, which stay as
/// they are behind it.</summary>
internal abstract unsafe class EnbOwnUnit(EnbOwnDesk desk, Func<IEnbInterfaceClient?> client) : EnbOwnHud(desk)
{
    /// <summary>The places on it.</summary>
    internal const int Whole = 1, Portrait = 2, Hull = 3, Shield = 4, Energy = 5, Verb = 6, Skill = 7, Interrupt = 8, Buff = 9;

    protected const double Width = 260, Plate = 18, Face = 56, Pad = 6, Thick = 13, Height = Plate + Face + 4, VerbSize = 24, VerbGap = 3, Row = 12;
    private const double BuffIcon = 18, BuffGap = 3, BuffLabel = 10;
    private const int BuffsInRow = 8;
    protected const double BuffArea = 2 + 2 * (BuffIcon + BuffLabel);
    protected const double Size = 12, Large = 13.5;

    /// <summary>The option of the target's buttons, with 125 to 200 per cent behind it.</summary>
    private static readonly string[] s_verbSizes = ["TargetFrame/Verbs=125", "TargetFrame/Verbs=150", "TargetFrame/Verbs=175", "TargetFrame/Verbs=200"];

    protected static readonly EnbRgb Number = new(1, .93f, .55f);

    /// <summary>Next's option: how full the bars are stands on them.</summary>
    public bool ShowsPercent
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            Dirty();
        }
    }

    protected IEnbInterfaceClient? Client => client();

    // Of the one that is shown.
    protected string Called = "", Rank = "";
    protected int Level;
    protected float HullNow, HullMost, ShieldPart, ShieldMost, EnergyPart, EnergyMost;

    /// <summary>What a bar has lost runs behind it.</summary>
    protected readonly EnbRetailGaugeTrail HullTrail = new(), ShieldTrail = new(), EnergyTrail = new();
    private uint _time;
    private uint _shownId;
    private readonly EnbOwnFace _face = new();

    protected static float Full(float now, float most) => most >= 1 ? Math.Clamp(now / most, 0, 1) : 0;

    /// <summary>The buttons of the target are larger by so much; both frames stand higher then.</summary>
    protected double VerbScale
    {
        get
        {
            double scale = 1;
            for (int i = 0; i < s_verbSizes.Length; i++) if (IsChosen(s_verbSizes[i])) scale = 1.25 + i * .25;
            return scale;
        }
    }

    protected override int Arrangement => BarArrangement | (int)Math.Round(VerbScale * 100) << 4;

    /// <summary>At the side of the middle, a little above the action bar.</summary>
    protected EnbUiRect Place(bool right)
    {
        return new(right ? Room.Width / 2 + 130 : Room.Width / 2 - Width - 130, SlotAt(0).Y - 4 - BuffArea - Height - Lift, Width, Height);
    }

    protected abstract bool IsRight { get; }

    /// <summary>What it takes of the screen with its buffs, wherever the player has moved it, also while nobody is shown.</summary>
    internal EnbUiRect Kept
    {
        get
        {
            Measure();
            return Up(Place(IsRight) with { Height = Height + BuffArea + Lift });
        }
    }

    protected override EnbUiRect WholeOf(EnbUiGroup part) => Kept;

    protected double Lift => Math.Max(0, 2 * (VerbSize * VerbScale + VerbGap) - BuffArea);

    protected static EnbUiRect FaceOf(EnbUiRect r) => new(r.X + 6, r.Y + Plate + 2, Face, Face);

    // ---- what the client has

    protected static string TextOf(ReadOnlySpan<byte> text) => Encoding.Latin1.GetString(text);

    protected static EnbAuxDataValue<int>* FindNumber(EnbAuxDataObject* tree, byte* name)
    {
        if (tree == null) return null;
        EnbAuxDataName key = default;
        key.Construct(name);
        return EnbAuxDataTrees.FindValidValue<int>(tree, &key);
    }

    protected static ReadOnlySpan<byte> FindText(EnbAuxDataObject* tree, byte* name)
    {
        if (tree == null) return default;
        EnbAuxDataName key = default;
        key.Construct(name);
        var text = EnbAuxDataTrees.FindString(tree, &key);
        return text == null || text->Property.State == 0 || text->Value == null ? default : EnbGadget.TextOf(text->Value);
    }

    /// <summary>Hull, shield and energy of an object; the bars of another one begin where they are.</summary>
    protected bool ReadBars(EnbClientGameObject unit, long now)
    {
        var tree = unit.AuxDataTree;
        bool changed = Keep(ref HullNow, tree == null ? 0 : EnbShipHealthGauges.GetNumber(tree, EnbAuxDataNames.HullPoints));
        changed |= Keep(ref HullMost, tree == null ? 0 : EnbShipHealthGauges.GetNumber(tree, EnbAuxDataNames.MaxHullPoints));
        changed |= Keep(ref ShieldPart, tree == null ? 0 : EnbShipHealthGauges.GetFraction(tree, EnbAuxDataNames.ShieldPercent, now));
        changed |= Keep(ref ShieldMost, tree == null ? 0 : EnbShipHealthGauges.GetNumber(tree, EnbAuxDataNames.MaxShieldPower));
        changed |= Keep(ref EnergyPart, tree == null ? 0 : EnbShipHealthGauges.GetFraction(tree, EnbAuxDataNames.EnergyPercent, now));
        changed |= Keep(ref EnergyMost, tree == null ? 0 : EnbShipHealthGauges.GetNumber(tree, EnbAuxDataNames.MaxEnergyPower));
        uint time = Desk.Clock(), passed = Math.Min(1000, unchecked(time - _time));
        _time = time;
        float hull = Full(HullNow, HullMost), shield = Math.Clamp(ShieldPart, 0, 1);
        if (Keep(ref _shownId, unit.ObjectId))
        {
            HullTrail.Reset(hull);
            ShieldTrail.Reset(shield);
            EnergyTrail.Reset(EnergyPart);
            return true;
        }
        changed |= HullTrail.Active | ShieldTrail.Active | EnergyTrail.Active;
        HullTrail.Update(hull, passed);
        ShieldTrail.Update(shield, passed);
        EnergyTrail.Update(EnergyPart, passed);
        return changed;
    }

    /// <summary>Nobody is shown: the next one is another one.</summary>
    protected bool ShowNobody()
    {
        _shownId = 0;
        _face.Leave();
        return Keep(ref _isThere, false);
    }

    protected bool ShowSomebody() => Keep(ref _isThere, true);

    private bool _isThere;
    protected bool IsThere => _isThere;

    // ---- the face

    /// <summary>The person of that id, who breathes and looks round; false when the client has none.</summary>
    protected bool ReadFace(uint id) => _face.Read(Client, id);
    protected void LeaveFace() => _face.Leave();
    protected void PutFace(EnbUiRect r) => _face.Put(this, Up(r));

    protected override void Closed()
    {
        _face.Release();
        _shownId = 0;
        _isThere = false;
    }

    // ---- the bars

    /// <summary>Hull and shield side by side, each between its stops.</summary>
    protected void HullAndShield(EnbUiRect r)
    {
        double inner = r.Width - 4 * Stop;
        var hull = new EnbUiRect(r.X + Stop, r.Y, inner * HullShare, r.Height);
        var shield = new EnbUiRect(hull.Right + 2 * Stop, r.Y, inner - hull.Width, r.Height);
        float hullNow = Full(HullNow, HullMost), shieldNow = Math.Clamp(ShieldPart, 0, 1);
        Gauge("tsi08a", "HULL_BAR1", hull, HullTrail.Trail);
        Gauge("tsi01a", "HULL_BAR0", hull, hullNow);
        Gauge("tsi01a", "SHIELD_BAR1", shield, ShieldTrail.Trail);
        Gauge("tsi01a", "SHIELD_BAR0", shield, shieldNow);
        Stops(hull);
        Stops(shield);
        if (ShowsPercent)
        {
            Percent(hullNow, hull, 10);
            Percent(shieldNow, shield, 10);
        }
        double middle = hull.Right + Stop;
        Spot(Hull, 0, new(r.X, r.Y, middle - r.X, r.Height));
        Spot(Shield, 0, new(middle, r.Y, r.Right - middle, r.Height));
    }

    private char[] _line = new char[96];
    private readonly char[] _number = new char[12];

    /// <summary>The level, then the rank and the name, with dots when they do not fit.</summary>
    protected void NameLine(EnbUiRect line, EnbRgb colour)
    {
        double before = 0;
        ReadOnlySpan<char> level = default;
        if (Level > 0)
        {
            Level.TryFormat(_number, out int length, default, CultureInfo.InvariantCulture);
            level = _number.AsSpan(0, length);
            before = Wide(level, Large) + 7;
        }
        var room = line with { X = line.X + before, Width = line.Width - before };
        ReadOnlySpan<char> name = Called;
        var rank = Rank.AsSpan().Trim();
        if (rank.Length > 0)
        {
            int whole = rank.Length + 1 + name.Length;
            if (_line.Length < whole) _line = new char[whole];
            rank.CopyTo(_line);
            _line[rank.Length] = ' ';
            name.CopyTo(_line.AsSpan(rank.Length + 1));
            name = _line.AsSpan(0, whole);
        }
        Say(Fit(name, room.Width, Large), room, colour, Large);
        if (before > 0) Say(level, line with { Width = before - 7 }, Number, Large);
    }

    // ---- the buffs

    internal readonly EnbOwnBuffs Buffs = new();
    private readonly char[] _left = new char[12];

    /// <summary>Two rows of them, each with the time it has left under it and the number of what gives it.</summary>
    protected void PutBuffs(double x, double y, double right)
    {
        int n = 0, inRow = Math.Clamp((int)((right + 2 + BuffGap - x) / (BuffIcon + BuffGap)), 1, BuffsInRow);
        foreach (var buff in Buffs.All)
        {
            if (n >= 2 * inRow || !buff.IsSeen || Desk.Models[buff.File] is not { } art) continue;
            var r = new EnbUiRect(x + n % inRow * (BuffIcon + BuffGap), y + n / inRow * (BuffIcon + BuffLabel), BuffIcon, BuffIcon);
            n++;
            Model(art, Up(r)).Lit = Hover == (Buff, buff.Slot);
            Spot(Buff, buff.Slot, r);
            if (!buff.IsPermanent)
            {
                buff.Left.TryFormat(_left, out int length, default, CultureInfo.InvariantCulture);
                _left[length++] = buff.LeftUnit;
                Say(_left.AsSpan(0, length), new(r.X - BuffGap, r.Bottom, r.Width + 2 * BuffGap, BuffLabel), new(.9f, .92f, .95f), 9.5, 1);
            }
            if (buff.Parts.Count > 1)
            {
                buff.Parts.Count.TryFormat(_left, out int length, default, CultureInfo.InvariantCulture);
                Say(_left.AsSpan(0, length), new(r.Right - 9, r.Bottom - 9, 10, 9), Number, 8.5, 2);
            }
        }
    }

    /// <summary>Of the player's own: what he did for them.</summary>
    protected virtual EnbOwnBuffGivers? Givers => null;

    protected override EnbTooltipCard? CardOf(int part, int index) => part == Buff ? Buffs.Card(index, Givers) : null;

    // ---- what is said about the bars

    protected static string Words(ReadOnlySpan<byte> section, ReadOnlySpan<byte> key, params ReadOnlySpan<EnbTooltipArgument> arguments) => EnbGadget.LocalizedText(section, key, arguments).Replace("\\n", "\n");

    private string? _said;
    private (int Part, int Now, int Most) _saidOf;

    protected override string? Says(int part, int index)
    {
        if (part is not (Hull or Shield or Energy)) return null;
        float most = part == Hull ? HullMost : part == Shield ? ShieldMost : EnergyMost, now = part == Hull ? HullNow : part == Shield ? ShieldPart * most : EnergyPart * most;
        if (part == Hull && !(most >= 1)) (now, most) = (0, 0);
        now = !(now >= 0) ? 0 : now > most ? most : now;
        var of = (part, (int)now, (int)most);
        if (_said is not null && _saidOf == of) return _said;
        _saidOf = of;
        return _said = part == Shield && !(most > 0) ? Words("UI_POWER\0"u8, "NO_SHIELDS\0"u8)
            : Words("UI_POWER\0"u8, part == Hull ? "HULL\0"u8 : part == Shield ? "SHIELDS\0"u8 : "ENERGY\0"u8, of.Item2, of.Item3);
    }
}

/// <summary>The frame of the player. A click on it makes him his own target.</summary>
internal sealed unsafe class EnbOwnPlayer(EnbOwnDesk desk, Func<IEnbInterfaceClient?> client) : EnbOwnUnit(desk, client)
{
    private const double High = 48;
    private static readonly EnbRgb s_name = new(1, .82f, .35f);
    private static readonly byte* s_combat = EnbInternedText.Intern("RPGInfo.CombatLevel"u8), s_explore = EnbInternedText.Intern("RPGInfo.ExploreLevel"u8), s_trade = EnbInternedText.Intern("RPGInfo.TradeLevel"u8);

    public override string Name => "Player";

    /// <summary>Next's option: his face stands beside the bars. Without it the frame ends at the left where the bars begin, which stay where they are.</summary>
    public bool ShowsPortrait
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            Dirty();
        }
    } = true;

    protected override EnbUiGroup Part => EnbUiGroup.PlayerFrame;

    protected override bool IsRight => false;

    // The row of the buffs in space; that of a station is not seen either (EnbOwnScreen.HideBuffs).
    public override bool Replaces(nuint window) => IsThere && (Client as EnbSClient)?.MainView1354?.Interface1D4 is EnbInterfaceWindow buffs && buffs.Key == window;

    protected override bool Read()
    {
        // In a station there is no ship of his.
        if (Client is not { } theirs || theirs.View1350 is EnbStationView || theirs.GetPlayerObject() is not { } player || player.AuxDataTree == null) return ShowNobody();
        bool changed = ShowSomebody() | ReadBars(player, theirs.FrameTime10BC);
        var tree = theirs.GetSClient() is { } sclient ? sclient.PlayerTree12C0 : null;
        int level = 0;
        foreach (nint name in (ReadOnlySpan<nint>)[(nint)s_combat, (nint)s_explore, (nint)s_trade]) if (FindNumber(tree, (byte*)name) is var number && number != null) level += number->Value;
        changed |= Keep(ref Level, level);
        changed |= Keep(ref Called, FindText(player.AuxDataTree, EnbAuxDataNames.Owner));
        changed |= Keep(ref Rank, FindText(player.AuxDataTree, EnbAuxDataNames.Rank));
        if (!ShowsPortrait) LeaveFace();
        changed |= Keep(ref _hasFace, ShowsPortrait && ReadFace(player.ObjectId));
        if (Desk.Samples(Part)) return changed | Buffs.ReadSamples(theirs.FrameTime10BC);
        changed |= Buffs.Read(player.AuxDataTree, theirs.FrameTime10BC);
        Gave.Look(Buffs);
        return changed;
    }

    /// <summary>What he did that may have given him a buff; the action bar tells it.</summary>
    public readonly EnbOwnBuffGivers Gave = new(skill => LevelOf(client(), skill));
    protected override EnbOwnBuffGivers? Givers => Gave;

    private static readonly byte* s_skills = EnbInternedText.Intern("RPGInfo.Skills"u8);

    private static int LevelOf(IEnbInterfaceClient? client, int skill)
    {
        var tree = client?.GetSClient() is { } sclient ? sclient.PlayerTree12C0 : null;
        if (tree == null) return 0;
        EnbAuxDataName key = default;
        key.Construct(s_skills);
        var skills = EnbAuxDataTrees.FindArray<EnbSkillAuxData>(tree, &key);
        return skills == null || (uint)skill >= (uint)skills->Count ? 0 : ((EnbSkillAuxData*)skills->Begin[skill])->Level.Value;
    }

    private bool _hasFace;

    protected override void Put()
    {
        if (!IsThere) return;
        var r = Place(false);
        var face = FaceOf(r);
        double left = face.Right + Pad, right = r.Right - Pad - 2;
        if (!ShowsPortrait)
        {
            // The bars stand as far from its left edge as from its right one.
            double edge = r.Right - right;
            r = r with { X = left - edge, Width = r.Right - left + edge };
        }

        Bounds = Up(r);
        var box = new EnbUiRect(r.X, face.Center.Y - High / 2, r.Width, High);
        var lining = new EnbUiRect(face.X - 2, face.Y - 2, face.Width + 4, face.Height + 4);
        var whole = ShowsPortrait ? box.Union(lining) : box;
        double name = ShowsPortrait ? face.X : left;
        Box(EnbOwnFrameKind.Window, box);
        Spot(Whole, 0, whole);
        NameLine(new(name, r.Y, right - name, Plate), s_name);
        var bars = new EnbUiRect(left, box.Y + (High - 2 * Thick - 4) / 2, right - left, Thick);
        HullAndShield(bars);
        var energy = new EnbUiRect(left, bars.Bottom + 4, right - left, Thick);
        var fill = new EnbUiRect(energy.X + Stop, energy.Y, energy.Width - 2 * Stop, energy.Height);
        float now = Math.Clamp(EnergyPart, 0, 1);
        Gauge("tsi01a", "REACTOR_BAR1", fill, EnergyTrail.Trail);
        Gauge("tsi01a", "REACTOR_BAR0", fill, now);
        Stops(fill);
        if (ShowsPercent) Percent(now, fill, 10);
        Spot(Energy, 0, energy);
        PutBuffs(left, whole.Bottom, right);
        if (!ShowsPortrait) return;
        Box(EnbOwnFrameKind.Info, lining);
        if (_hasFace) PutFace(face);
    }

    // With the press.
    protected override void Down(int part, int index, bool right)
    {
        if (!right && (part is Whole or Hull or Shield or Energy)) Client?.GetSClient()?.Targeting12A4?.SelectSelf();
    }
}

/// <summary>The frame of the player's target: over the client's scanner, whose picture, verbs, skill and contents it shows.</summary>
internal sealed unsafe class EnbOwnTarget(EnbOwnDesk desk, Func<IEnbInterfaceClient?> client, Func<EnbScannerWindow?> scanner) : EnbOwnUnit(desk, client)
{
    private const double High = 24;
    private static readonly EnbRgb s_readout = new(.8f, .85f, .9f);

    public override string Name => "Target";
    protected override EnbUiGroup Part => EnbUiGroup.TargetFrame;
    protected override bool IsRight => true;

    /// <summary>Next's option: the right button lets go of the target instead of opening the menu.</summary>
    public bool RightLetsGo;

    /// <summary>For the menu, when there is such a page: the faction in the window of the factions (its name in the player's list, or none), the page of a thing in the wiki.</summary>
    public Func<string, string?>? FactionName;
    public Action<string>? ShowFaction, Wiki;

    /// <summary>The player's other clients: of an asteroid they lend the leader its level, what is in it, and each his own button "Prospect"; null: none.</summary>
    public IEnbOwnFarHarvests? Others { get; set; }
    private EnbOwnFarPilot[] _others = [];

    // The player's own hold takes nothing of this asteroid: the others lend their buttons though he has one. Looked at four times in a second.
    private readonly EnbNextHoldRoom _hold = new();
    private bool _isFull;
    private uint _lookedAt;

    private bool IsFull(IEnbInterfaceClient theirs, EnbClientGameObject target, bool isNew)
    {
        uint now = theirs.FrameTime10BC;
        if (!isNew && now - _lookedAt < 250) return _isFull;
        _lookedAt = now;
        if (theirs.GetSClient() is not EnbSClient client) return false;
        _hold.Look(client);
        return _hold.HasRoomFor(client, target) == false;
    }

    private EnbClientGameObject? _target;
    private EnbRgb _colour;
    private string _danger = "";
    private readonly char[] _distance = new char[48], _arrival = new char[48];
    private int _distanceLength, _arrivalLength;
    private readonly List<uint> _verbs = [];
    private readonly List<string> _contents = [];
    private object? _contentsOf;
    private bool _hasFace, _casts;
    private string _skill = "";
    private float _skillPart, _interruptPart;

    protected override object? About => _target;

    private EnbScannerWindow? Scanner => scanner();

    protected override bool Read()
    {
        if (Client is not { } theirs || theirs.View1350 is EnbStationView || Scanner is not { Target88: { } target } shown)
        {
            (_target, _others) = (null, []);
            if (Desk.Samples(Part) && Client is { View1350: not EnbStationView }) return ReadSample();
            _isSample = false;
            return ShowNobody();
        }
        bool isNew = _target != target, changed = ShowSomebody() | isNew | Keep(ref _isSample, false);
        _target = target;
        changed |= ReadBars(target, theirs.FrameTime10BC);
        EnbHeapString name = default;
        name.Construct();
        target.GetDisplayName(ref name);
        changed |= Keep(ref Called, name.Span);
        name.Destruct();
        var tree = target.AuxDataTree;
        int level = NumberOf(tree, EnbAuxDataNames.CombatLevel);
        if (level <= 0) level = NumberOf(tree, EnbAuxDataNames.TechLevel);
        var others = target.ObjectType == 0x26 && Others is { } far ? far.At(target.ObjectId) : [];
        if (!ReferenceEquals(others, _others))
        {
            isNew |= _others.Length == 0;
            (_others, _allContents) = (others, null);
            changed = true;
        }

        changed |= Keep(ref _isFull, others.Length > 0 && IsFull(theirs, target, isNew));

        for (int i = 0; level <= 0 && i < others.Length; i++) level = others[i].Level;
        changed |= Keep(ref Level, level);
        if (theirs.GetSClient() is EnbClientBase sclient)
        {
            var colour = EnbPlayerRelationship.GetGutterColours(sclient, target).NotTarget.First;
            changed |= Keep(ref _colour, new EnbRgb(colour.X, colour.Y, colour.Z));
        }
        changed |= Keep(ref _danger, shown.Danger1A8 is { } danger && !danger.IsHidden() ? danger.Text.Text : default);
        changed |= Written(shown, EnbTargetReadout.Distance, _distance, ref _distanceLength) | Written(shown, EnbTargetReadout.ArrivalTime, _arrival, ref _arrivalLength);
        changed |= ReadVerbs(shown) | ReadContents(shown) | Buffs.Read(tree, theirs.FrameTime10BC);
        bool sample = shown.Gauges2C is null && Desk.Samples(Part), casts = shown.Gauges2C is not null || sample;
        changed |= Keep(ref _casts, casts);
        if (shown.Gauges2C is { } gauges)
        {
            changed |= Keep(ref _skill, shown.SkillText14 is { } text ? text.Text.Text : default);
            changed |= Keep(ref _skillPart, gauges.Part3C) | Keep(ref _interruptPart, gauges.Progress40);
        }
        else if (sample) changed |= Keep(ref _skill, SampleSkill) | Keep(ref _skillPart, .35f) | Keep(ref _interruptPart, .65f);
        // Another player has a face; everything else is seen as the scanner sees it.
        bool person = target.ObjectType == 1;
        if (!person) LeaveFace();
        changed |= Keep(ref _hasFace, person && ReadFace(target.ObjectId));
        return changed;
    }

    private bool _isSample;
    private const string SampleSkill = "Hacking";

    // Edit mode, while he has no target: one with everything that can stand there.
    private bool ReadSample()
    {
        if (_isSample) return false;
        ShowNobody();
        ShowSomebody();
        LeaveFace();
        (_isSample, _hasFace, Called, Rank, Level, HullNow, HullMost, ShieldPart, ShieldMost) = (true, false, "Target", "", 34, 100, 100, 1, 100);
        HullTrail.Reset(1);
        ShieldTrail.Reset(1);
        (_colour, _danger, _distanceLength, _arrivalLength) = (new(1, .3f, .3f), "Even", 0, 0);
        _verbs.Clear();
        _contents.Clear();
        (_contentsOf, _allContents) = (null, null);
        (_casts, _skill, _skillPart, _interruptPart) = (true, SampleSkill, .35f, .65f);
        Buffs.Read(null, 0);
        return true;
    }

    private static int NumberOf(EnbAuxDataObject* tree, byte* name) => FindNumber(tree, name) is var number && number != null ? number->Value : 0;

    private static bool Written(EnbScannerWindow shown, EnbTargetReadout field, char[] into, ref int length)
    {
        Span<byte> room = stackalloc byte[0x30];
        var text = shown.Write(field, room);
        bool changed = Keep(ref length, text.Length);
        for (int i = 0; i < text.Length; i++) changed |= Keep(ref into[i], (char)text[i]);
        return changed;
    }

    private bool ReadVerbs(EnbScannerWindow shown)
    {
        var buttons = shown.Verbs19C is { } verbs ? verbs.Buttons : default;
        bool same = buttons.Length == _verbs.Count;
        for (int i = 0; same && i < buttons.Length; i++) same = _verbs[i] == buttons[i].Verb64;
        if (same) return false;
        _verbs.Clear();
        foreach (var button in buttons) _verbs.Add(button.Verb64);
        return true;
    }

    // What can be mined, for a player who has learned to look.
    private bool ReadContents(EnbScannerWindow shown)
    {
        EnbTargetContext? context = null;
        foreach (var monitor in shown.Monitors) if (monitor is EnbTargetContextMonitor { Context08: { } there }) context = there;
        // The scanner asks only while its own picture of the contents is the one that is shown.
        if (context is EnbWaitingContext waiting)
        {
            waiting.Look();
            if (waiting.Context18 is { } come) context = come;
        }
        if (context == _contentsOf && (context is not EnbHarvestContext harvest || !harvest.IsNew)) return false;
        _contentsOf = context;
        _contents.Clear();
        if (context is EnbWaitingContext) _contents.Add("Contents not yet scanned.");
        else if (context is EnbHarvestContext has)
        {
            has.List(_contents);
            if (_contents.Count == 0) _contents.Add("Empty");
        }
        _allContents = null;
        return true;
    }

    // What the player's own scanner has not, one of the others may know.
    private IReadOnlyList<string> ContentsNow
    {
        get
        {
            if (_contents.Count == 0) foreach (var other in _others) if (other.Contents.Length > 0) return other.Contents;
            return _contents;
        }
    }

    // The buttons: his own, and behind them those of the others while he has none of that kind, or no room. 0: that one lends none.
    private int ButtonCount => _verbs.Count + _others.Length;
    private EnbOwnFarPilot? LenderOf(int index) => index >= _verbs.Count && index < ButtonCount ? _others[index - _verbs.Count] : null;

    private uint ButtonAt(int index)
    {
        if (LenderOf(index) is not { } other) return _verbs[index];
        if (!_isFull) foreach (uint verb in _verbs) if ((verb & EnbVerbs.KindMask) == EnbVerbs.Prospect) return 0;
        return other.Verb;
    }

    private bool HasBars => HullMost >= 1 || ShieldMost > 0 || ShieldPart > 0 || HullNow > 0;

    protected override void Put()
    {
        if (!IsThere || _target is null && !_isSample) return;
        var r = Place(true);
        Bounds = Up(r);
        var face = FaceOf(r);
        bool bars = HasBars;
        var box = new EnbUiRect(r.X, face.Center.Y - High / 2, r.Width, High);
        double left = face.Right + Pad, right = box.Right - Pad - 2, wide = right - left;
        var lining = new EnbUiRect(face.X - 2, face.Y - 2, face.Width + 4, face.Height + 4);
        if (bars) Box(EnbOwnFrameKind.Window, box);
        Spot(Whole, 0, (bars ? box : new EnbUiRect(left, face.Y, wide, face.Height)).Union(lining));
        if (bars)
        {
            NameLine(new(face.X, r.Y, right - face.X, Plate), _colour);
            Readout(new(left, r.Y + Plate, wide, box.Y - r.Y - Plate));
            var both = new EnbUiRect(left, box.Y + (High - Thick) / 2, wide, Thick);
            if (HullMost >= 1) HullAndShield(both);
            else
            {
                // What has no hull has one bar.
                var fill = new EnbUiRect(both.X + Stop, both.Y, both.Width - 2 * Stop, both.Height);
                float shield = Math.Clamp(ShieldPart, 0, 1);
                Gauge("tsi01a", "SHIELD_BAR1", fill, ShieldTrail.Trail);
                Gauge("tsi01a", "SHIELD_BAR0", fill, shield);
                Stops(fill);
                if (ShowsPercent) Percent(shield, fill, 10);
                Spot(Shield, 0, both);
            }
            // The server's word for how strong it is, where no level tells it.
            if (Level <= 0 && _danger.Length > 0) Say(_danger, new(left + 2, box.Bottom + 2, wide - 2, Row), _colour, 11);
        }
        else
        {
            NameLine(new(left, face.Center.Y - Plate - 1, wide, Plate), _colour);
            Readout(new(left, face.Center.Y + 1, wide, Plate));
        }
        double under = Math.Max(left, Verbs(lining) + Pad), below = Math.Max(bars ? box.Bottom : 0, lining.Bottom);
        if (_casts) below = Cast(new(under, below + 1, right - under, 11)) + 2;
        PutBuffs(under, below, right);
        if (ContentsNow.Count > 0) Contents(under, below, right - under, r.Bottom + BuffArea);
        Box(EnbOwnFrameKind.Info, lining);
        Spot(Portrait, 0, face);
        if (_hasFace) PutFace(face);
        else if (_target is not null) foreach (var monitor in Scanner!.Monitors) if (monitor is EnbTargetSceneMonitor { IsAvailable: true } scene) SceneView(scene.Scene0C, scene.Camera08, Up(face), scene.Polygons);
    }

    // The distance, then the time until he is there, at a place that does not move with the digits.
    private void Readout(EnbUiRect line)
    {
        var distance = _distance.AsSpan(0, _distanceLength);
        if (_distanceLength == 0) return;
        Say(distance, line, s_readout, Large);
        var arrival = _arrival.AsSpan(0, _arrivalLength);
        if (_arrivalLength == 0 || arrival.EndsWith("???", StringComparison.Ordinal)) return;
        double at = Math.Max(Wide("Dist: 000.00k", Large), Wide(distance, Large)) + 8;
        Say(arrival, line with { X = line.X + at, Width = Math.Max(0, line.Width - at) }, s_readout, Large);
    }

    // Two in a row under the picture, and more of them when they would need a third row, which would lie over the slots of the bar; Follow stands beside the action bar. Its right edge.
    private double Verbs(EnbUiRect lining)
    {
        int count = 0, n = 0;
        for (int i = 0; i < ButtonCount; i++) if (ButtonAt(i) is var verb && verb != 0 && (verb & EnbVerbs.KindMask) != EnbVerbs.Follow) count++;
        int across = Math.Max(2, (count + 1) / 2);
        double size = VerbSize * VerbScale, edge = lining.X;
        bool isWide = across > 2 && across * size + (across - 1) * VerbGap > lining.Width;
        for (int i = 0; i < ButtonCount; i++)
        {
            uint verb = ButtonAt(i);
            if (verb == 0 || (verb & EnbVerbs.KindMask) == EnbVerbs.Follow) continue;
            int inRow = Math.Min(across, count - n / across * across);
            double row = inRow * size + (inRow - 1) * VerbGap, x = isWide || row > lining.Width ? lining.X : lining.Center.X - row / 2;
            var place = new EnbUiRect(x + n % across * (size + VerbGap), lining.Bottom + 3 + n / across * (size + VerbGap), size, size);
            n++;
            edge = Math.Max(edge, place.Right);
            PutVerb(verb, i, place);
        }
        return edge;
    }

    private void PutVerb(uint verb, int index, EnbUiRect r)
    {
        if ((Desk.Models[FileOf(verb)] ?? Desk.Models["vb_def"]) is { } art)
        {
            var model = Model(art, Up(r));
            bool held = Held == (Verb, index) && PressedButton == 1 && _overHeld;
            // One whose hold is full is dark as well; a press on it still goes there, and the server says why not.
            bool can = (verb & ~EnbVerbs.KindMask) == 0 && !(LenderOf(index) is { } lender ? lender.HasRoom == false : _isFull && (verb & EnbVerbs.KindMask) == EnbVerbs.Prospect);
            if (!can || held) model.Colour = EnbOwnModel.Dim;
            // What cannot be done now stays dark under the mouse.
            model.Lit = can && (Hover == (Verb, index) || held);
        }
        Spot(Verb, index, r);
    }

    private readonly Dictionary<uint, string> _files = [];

    private string FileOf(uint verb)
    {
        uint kind = verb & EnbVerbs.KindMask;
        if (_files.TryGetValue(kind, out string? file)) return file;
        Span<byte> room = stackalloc byte[EnbVerbs.TextSize];
        return _files[kind] = "vb_" + Encoding.Latin1.GetString(EnbVerbs.Format(room, kind)[..^1]);
    }

    // How far the skill is that the target prepares, with its name, and how far the player has come to stop it. Its lower edge.
    private double Cast(EnbUiRect r)
    {
        var skill = new EnbUiRect(r.X + Stop, r.Y, r.Width - 2 * Stop, r.Height);
        Gauge("tsi01a", "REACTOR_BAR0", skill, Math.Clamp(_skillPart, 0, 1));
        Stops(skill);
        // Cut as if it were as large as the other words.
        Say(Fit(_skill, skill.Width - 4, Size), skill, new(1, .95f, .75f), 10, 1);
        Spot(Skill, 0, r);
        var lower = new EnbUiRect(r.X, r.Bottom + 2, r.Width, 5);
        var interrupt = new EnbUiRect(lower.X + Stop, lower.Y, lower.Width - 2 * Stop, lower.Height);
        Gauge("tsi01a", "HULL_BAR0", interrupt, Math.Clamp(_interruptPart, 0, 1));
        Stops(interrupt);
        Spot(Interrupt, 0, lower);
        return lower.Bottom;
    }

    // One column, two when they do not fit; the last line tells how many more there are.
    private void Contents(double x, double y, double width, double bottom)
    {
        const double line = 13;
        var contents = ContentsNow;
        int count = contents.Count, inColumn = Math.Max(1, (int)((bottom - y) / line)), columns = count > inColumn ? 2 : 1, room = inColumn * columns;
        double column = width / columns;
        for (int i = 0; i < Math.Min(count, room); i++)
        {
            string text = i == room - 1 && count > room ? "and " + (count - room + 1).ToString(CultureInfo.InvariantCulture) + " more" : contents[i];
            Say(text, new(x + i / inColumn * column, y + 1 + i % inColumn * line, column - 4, line), new(.85f, .9f, 1), 11.5);
        }
    }

    // ---- what is said about it

    private string? _allContents, _verbTip, _castTip;
    private (int Part, int Percent) _castTipOf;
    private (EnbOwnFarPilot? Of, string Tip) _lent;

    protected override string? Says(int part, int index)
    {
        switch (part)
        {
            case Portrait: return ContentsNow.Count == 0 ? null : _allContents ??= string.Join("\n", ContentsNow);
            case Verb when LenderOf(index) is { } other:
                if (_lent.Of != other) _lent = (other, "Harvest (" + other.Name + ")" + ((other.Verb & ~EnbVerbs.KindMask) == 0 ? "" : "\nOut of range"));
                return _lent.Tip;
            case Verb:
                if (Scanner?.Verbs19C is not { } verbs || (uint)index >= (uint)verbs.Buttons.Length || verbs.Buttons[index].Tooltip14 == null) return null;
                _verbTip ??= "";
                Keep(ref _verbTip, EnbGadget.TextOf(verbs.Buttons[index].Tooltip14));
                return _verbTip;
            case Skill or Interrupt:
                var of = (part, (int)((part == Skill ? _skillPart : _interruptPart) * 100));
                if (_castTip is not null && _castTipOf == of) return _castTip;
                _castTipOf = of;
                return _castTip = part == Skill ? Words("UI_INTERRUPT\0"u8, "SKILL_PROGRESS\0"u8, of.Item2) : Words("UI_INTERRUPT\0"u8, "INT_PROGRESS\0"u8, of.Item2);
            default: return base.Says(part, index);
        }
    }

    // ---- what is done with it

    private uint _pressed;
    private Guid? _lender;
    private bool _overHeld;

    protected override void Down(int part, int index, bool right)
    {
        _overHeld = false;
        if (right)
        {
            if (part is not (Whole or Portrait or Hull or Shield)) return;
            if (RightLetsGo) LetGoOfTarget();
            else OpenMenu();
            return;
        }
        if (part != Verb || (uint)index >= (uint)ButtonCount) return;
        (_pressed, _lender) = (ButtonAt(index), LenderOf(index)?.Client);
        _overHeld = true;
    }

    protected override void Dragged(int part, int index, EnbUiPoint from, EnbUiPoint to)
    {
        if (part != Verb) return;
        bool over = IsOver(part, index, to);
        if (over == _overHeld) return;
        _overHeld = over;
        Dirty();
    }

    protected override void Click(int part, int index, bool right)
    {
        if (right || part != Verb || (uint)index >= (uint)ButtonCount || ButtonAt(index) != _pressed || LenderOf(index)?.Client != _lender || (_pressed & ~EnbVerbs.KindMask) != 0) return;
        if (LenderOf(index) is { } other)
        {
            if (_target is { } target) Others?.Prospect(other, target.ObjectId);
            return;
        }

        Scanner?.Verbs19C?.OnAction((int)_pressed);
    }

    /// <summary>The player lets go of his target: by the menu of the frame, or with Escape. The server is asked, and the frame stays until it has answered.</summary>
    internal void LetGoOfTarget()
    {
        Desk.Sound?.Invoke("TextClick01.wav");
        Client?.GetSClient()?.ClearTarget12A4();
    }

    private void OpenMenu()
    {
        if (_target is not { } target) return;
        var entries = new List<EnbModernMenuItem>();
        string faction = TextOf(FindText(target.AuxDataTree, EnbAuxDataNames.FactionIdentifier)), name = Called;
        if (faction.Length > 0 && ShowFaction is { } show && FactionName?.Invoke(faction) is { } called) entries.Add(new("Show faction: " + called, () => show(faction)));
        // Players and what is left of a ship have no page.
        if (target.ObjectType is not (1 or 0x19) && Wiki is { } wiki && name.Trim().Length > 0) entries.Add(new("Look up on wiki", () => wiki(name)));
        entries.Add(new("Clear target", LetGoOfTarget));
        Desk.Menu.Show("target", name, entries, PressPoint);
    }
}
