using System.Text;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>A text of the client's as a string, made again only when its letters change.</summary>
internal sealed class EnbOwnLetters
{
    private byte[] _letters = [];
    private int _length = -1;

    public string Text { get; private set; } = "";

    public string Take(ReadOnlySpan<byte> letters)
    {
        if (letters.Length == _length && letters.SequenceEqual(_letters.AsSpan(0, _length))) return Text;
        if (_letters.Length < letters.Length) _letters = new byte[Math.Max(32, letters.Length)];
        letters.CopyTo(_letters);
        _length = letters.Length;
        return Text = Encoding.Latin1.GetString(letters);
    }
}

/// <summary>What the list "Local" says of an object in space; kept and written anew.</summary>
internal sealed class EnbOwnContact
{
    public const byte Corpse = 0x19;

    public uint Id;
    public byte Type;
    public string Name => string.IsNullOrWhiteSpace(_name.Text) ? "Unknown" : _name.Text;
    public int? Level;
    public float? Speed;
    public float Distance;
    /// <summary>It is the target; it attacks the player; it has navigation data.</summary>
    public bool Selected, Attacking, Navigation;
    /// <summary>The first of its colours in the radar, as while it does not attack.</summary>
    public EnbRgb Colour;

    private readonly EnbOwnLetters _name = new();

    internal unsafe void Take(EnbClientGameObject obj, ref EnbHeapString text)
    {
        (Id, Type) = (obj.ObjectId, obj.ObjectType);
        obj.GetDisplayName(ref text);
        _name.Take(text.Span);
    }
}

/// <summary>Not in the original client: the objects the radar can have as a target round the ship, as the list "Local" shows them: chosen as the ported radar chooses them (<see cref="EnbRadarSystemDataCache"/>), but with the range of the ship's
/// scanner, which retail's radar asks for by a name that no ship has; the target always. The player's own ship is none of them.</summary>
internal sealed unsafe class EnbOwnContacts(EnbSClient client)
{
    // Those in use first; the others wait for the next object that comes.
    private readonly List<EnbOwnContact> _all = [];

    public int Count { get; private set; }
    public EnbOwnContact this[int index] => _all[index];

    /// <summary>How far the ship's scanner reaches; null while the server has not said it.</summary>
    public int? ScanRange { get; private set; }

    public EnbOwnContact? Find(uint id)
    {
        for (int i = 0; i < Count; i++) if (_all[i].Id == id) return _all[i];
        return null;
    }

    public void Clear() => Count = 0;

    public void Read()
    {
        Count = 0;
        ScanRange = null;
        if (client.GetPlayerObject() is not { } player) return; // a player is always within the sector
        if (player.IsShip() && player.AuxDataTree != null && ((EnbShipAuxData*)player.AuxDataTree)->CurrentStats.ScanRange is { Property.State: not 0 } range) ScanRange = range.Value;
        var cache = new EnbRadarSystemDataCache { Player = player, Place = player.GetPosition(), Radius = player.GetDistanceRadius(), ScannerRange = ScanRange ?? 0 };
        var target = client.GetMainViewTarget();
        _knowsGroup = KnowsGroup;
        EnbHeapString text = default;
        text.Construct();
        try
        {
            for (var node = client.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
            {
                if (node.NodeObject is not { } obj || obj == player || obj.IsLeftOut || !IsPlaced(obj)) continue;
                cache.SetObject(obj);
                if (!cache.CanBeTargeted() || obj != target && (!cache.IsInRange() || client.OwnLabels?.HidesEverywhere(obj) == true)) continue;
                if (Count == _all.Count) _all.Add(new());
                Write(_all[Count++], obj, obj == target, in cache, ref text);
            }
        }
        finally { text.Destruct(); }
    }

    private static bool IsPlaced(EnbClientGameObject obj)
    {
        var place = obj.GetPosition();
        return float.IsFinite(place.X) && float.IsFinite(place.Y) && float.IsFinite(place.Z);
    }

    private void Write(EnbOwnContact to, EnbClientGameObject obj, bool isTarget, in EnbRadarSystemDataCache cache, ref EnbHeapString text)
    {
        to.Take(obj, ref text);
        to.Distance = EnbClientDistance.BetweenSurfaces(cache.Place, cache.Radius, obj.GetPosition(), obj.GetDistanceRadius()); // never below 0
        float speed = obj.GetVelocity().Length() * 1000;
        to.Speed = float.IsFinite(speed) ? speed : null;
        to.Level = LevelOf(obj);
        to.Selected = isTarget;
        to.Attacking = obj.Relationship.IsAttacking != 0;
        to.Navigation = cache.FindNavigationData() != null;
        ref readonly var colours = ref EnbPlayerRelationship.GetPeacefulColours(client, obj, _knowsGroup);
        var colour = obj.IsShip() && obj.IsRescueBeaconActive() ? colours.JumpStart.First : colours.NotTarget.First;
        to.Colour = new(colour.X, colour.Y, colour.Z);
    }

    private bool _knowsGroup;

    private bool KnowsGroup
    {
        get
        {
            var tree = client.LocalPlayer.Player;
            if (tree == null) return false;
            EnbAuxDataName name = default;
            name.Construct(EnbAuxDataNames.GroupInfo);
            var group = (EnbGroupInfoAuxData*)EnbAuxDataTrees.FindObject(tree, &name);
            return group != null && group->Object.Property.State != 0;
        }
    }

    /// <summary>Of a ship, or of what can be mined.</summary>
    internal static int? LevelOf(EnbClientGameObject obj) => Number(obj, EnbAuxDataNames.CombatLevel) ?? Number(obj, EnbAuxDataNames.TechLevel);

    // Above 0, or there is none.
    private static int? Number(EnbClientGameObject obj, byte* name)
    {
        if (obj.AuxDataTree == null) return null;
        EnbAuxDataName key = default;
        key.Construct(name);
        var value = EnbAuxDataTrees.FindValidValue<int>(obj.AuxDataTree, &key);
        return value != null && value->Value > 0 ? value->Value : null;
    }
}

/// <summary>Somebody or something in a station, for the list "Local".</summary>
internal sealed class EnbOwnStationThing
{
    public EnbStationRosterKind Kind;
    /// <summary>The player's id, or the place in the room.</summary>
    public uint Id;
    /// <summary>The room it is in, as <see cref="EnbStationView.Shown50"/> counts them, and whether the player is there too.</summary>
    public int Room;
    public bool InRoom;
    public string Name = "";
}

/// <summary>Not in the original client: who and what is in the station: the players in the room of the player, and the people and terminals of all rooms, as the server has told them (0x52).</summary>
internal sealed unsafe class EnbOwnStationThings(EnbSClient client)
{
    private readonly List<EnbOwnStationThing> _all = [];
    // As many as there are places and people; one of another station gets its own letters.
    private readonly Dictionary<(EnbStationRosterKind, int, uint), EnbOwnLetters> _names = [];
    // The names of the persons of those who have none of their own, for this station as it was told last.
    private readonly Dictionary<(int, uint), string> _unnamed = [];
    private EnbStationView? _in;
    private int _told;
    private int _room = -1, _before;
    private bool _changed;

    public int Count { get; private set; }
    public EnbOwnStationThing this[int index] => _all[index];

    /// <summary>The player is in a station.</summary>
    public bool IsThere => client.IsInAvatarPresentation;

    /// <summary>Reads them again; true: they are not what they were.</summary>
    public bool Read()
    {
        _before = Count;
        _changed = false;
        Count = 0;
        var station = client.CockpitView135C as EnbStationView;
        var info = station == null ? null : station.Info1B4;
        if (_names.Count >= 512) _names.Clear();
        if (_in != station || station is not null && _told != station.Told)
        {
            _unnamed.Clear();
            (_in, _told) = (station, station?.Told ?? 0);
        }
        int room = station?.Shown50 ?? -1;
        if (_room != room) (_room, _changed) = (room, true);
        if (station?.Shown60 is EnbStationRoom shown)
            foreach (var (id, other) in shown.OthersD4)
                if (other.Person04?.AvatarData is { } looks) Put(EnbStationRosterKind.Player, id, room, FirstName(id, looks));
        if (info == null) return _changed || Count != _before;
        for (var node = info->Rooms00.First(); node != null; node = info->Rooms00.Next(node))
        {
            var one = (EnbStationRoomInfo*)node->Value;
            if (one == null) continue;
            // 2 and 3 stand the other way round there.
            int number = one->Kind00 switch { 2 => 3, 3 => 2, _ => (int)one->Kind00 };
            for (var each = one->People3C.First(); each != null; each = one->People3C.Next(each))
            {
                var person = (EnbStationPerson*)each->Value;
                if (person == null) continue;
                var kind = person->Booth >= 0 && person->Field1C == 0 ? EnbStationRosterKind.Vendor : EnbStationRosterKind.Character;
                string name = NameOf(kind, number, person->Slot00, person->Name08.Span);
                // Some have none of their own: then it is that of the person, as on the station map.
                if (string.IsNullOrWhiteSpace(name) && !_unnamed.TryGetValue((number, person->Slot00), out name!)) _unnamed[(number, person->Slot00)] = name = EnbStationRoom.NameOf(person);
                Put(kind, person->Slot00, number, name);
            }
            for (var each = one->Places24.First(); each != null; each = one->Places24.Next(each))
            {
                var place = (EnbStationPlace*)each->Value;
                if (place != null && EnbStationNames.Terminal((uint)place->Kind04) is { } name) Put(EnbStationRosterKind.Terminal, place->Slot00, number, name);
            }
        }
        return _changed || Count != _before;
    }

    private string NameOf(EnbStationRosterKind kind, int room, uint id, ReadOnlySpan<byte> letters)
    {
        if (!_names.TryGetValue((kind, room, id), out var name)) _names[(kind, room, id)] = name = new();
        return name.Take(letters);
    }

    private string FirstName(uint id, EnbClientAvatarData looks)
    {
        byte* text = stackalloc byte[EnbClientAvatarData.NameSize + 1];
        return NameOf(EnbStationRosterKind.Player, 0, id, new(text, EnbClientAvatarData.FirstName(looks, text)));
    }

    private void Put(EnbStationRosterKind kind, uint id, int room, string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        if (Count == _all.Count) _all.Add(new());
        var to = _all[Count++];
        if (Count > _before || to.Kind != kind || to.Id != id || to.Room != room || to.Name != name)
        {
            _changed = true;
            _all[Count - 1] = to = new(); // who holds the one before sees that this is another
        }
        (to.Kind, to.Id, to.Room, to.InRoom, to.Name) = (kind, id, room, room == _room, name);
    }
}

/// <summary>Not in the original client: what a click in the list "Local" begins and the server lets end later: the loot of a corpse, the way to an object. The object is made the target, and the button of the scanner ("Loot", "Follow") is pressed once, when
/// it is there and on, as the player would; one that is too far to follow is warped to first, with the button of the warp.</summary>
internal sealed unsafe class EnbOwnErrand(EnbSClient client)
{
    private const int Opened = 64;
    private const uint LongLoot = 20000, LongWay = 90000, Settles = 3000, WarpBegins = 10000;

    private uint _id, _since;
    private bool _loots, _follows, _lootSent, _followSent, _warpSent, _warpSeen;

    // The last corpses that were opened; a corpse that has gone is taken out, so that a later object with its id is new.
    private readonly uint[] _opened = new uint[Opened];
    private int _nextOpened;
    private uint _looked;

    /// <summary>The object it is about; 0: there is none.</summary>
    public uint Id => _id;

    public bool WasOpened(uint id) => id != 0 && Array.IndexOf(_opened, id) >= 0;

    public void Target(uint id)
    {
        _id = 0;
        if (client.FindClientObjectByObjectId(id) is { } obj) client.Targeting12A4?.Select(obj);
    }

    /// <summary>The loot of a corpse; with <paramref name="approach"/> the way there first, and to anything else only that.</summary>
    public void Begin(uint id, bool approach)
    {
        bool isCorpse = client.FindClientObjectByObjectId(id) is { ObjectType: EnbOwnContact.Corpse };
        Target(id);
        if (!isCorpse && !approach) return;
        (_id, _loots, _follows, _since) = (id, isCorpse, approach, Now);
        _lootSent = _followSent = _warpSent = _warpSeen = false;
    }

    public void Forget() => _id = 0;

    /// <summary>The milliseconds of the client.</summary>
    public Func<uint> Clock = EnbTimerOrigin.GetMilliseconds;
    private uint Now => Clock();

    private uint? VerbOf(uint kind) => client.FindVerb(_id, kind);

    private EnbShipAuxData* Ship => client.GetPlayerObject() is { } ship && ship.AuxDataTree != null && ship.IsShip() ? (EnbShipAuxData*)ship.AuxDataTree : null;

    private bool Warps => Ship is var ship && ship != null && ship->PrivateWarpState is { Property.State: not 0, Value: 1 or 2 };

    private bool CanWarp => Ship is var ship && ship != null && !(ship->PrivateWarpState is { Property.State: not 0, Value: not 0 }) && ship->WarpAvailable is { Property.State: not 0, Value: 2 };

    /// <summary>Once a frame.</summary>
    public void Step()
    {
        uint now = Now, hulk = client.OpenHulk;
        if (hulk != 0 && !WasOpened(hulk))
        {
            _opened[_nextOpened] = hulk;
            _nextOpened = (_nextOpened + 1) % Opened;
        }
        if (now - _looked >= 2000)
        {
            _looked = now;
            for (int i = 0; i < Opened; i++)
                if (_opened[i] != 0 && client.FindClientObjectByObjectId(_opened[i]) is not { ObjectType: EnbOwnContact.Corpse }) _opened[i] = 0;
        }
        if (_id == 0) return;
        uint age = now - _since;
        bool warps = Warps;
        var target = client.GetMainViewTarget();
        if (_loots && hulk == _id || age > (_follows ? LongWay : LongLoot) || age > Settles && !warps && target is not null && target.ObjectId != _id)
        {
            _id = 0;
            return;
        }
        if (warps && _warpSent) _warpSeen = true;
        if (_follows && !_followSent && !Approach(now, age, warps, target)) return;
        if (_loots && VerbOf(EnbVerbs.Loot) is { } loot)
        {
            // The server puts the button on when the ship is near enough: then it is pressed, once for each time.
            if ((loot & 0xFFFF) != 0) _lootSent = false;
            else if (!_lootSent)
            {
                _lootSent = true;
                client.UseVerb(loot);
            }
        }
        if (!_loots && _followSent) _id = 0;
    }

    // False: it is over.
    private bool Approach(uint now, uint age, bool warps, EnbClientGameObject? target)
    {
        if (VerbOf(EnbVerbs.Follow) is { } follow && (follow & 0xFFFF) == 0)
        {
            _followSent = true;
            client.UseVerb(follow);
        }
        // Follow is there for few objects and only near them; to the others the ship warps, once.
        else if (!_warpSent && !warps && target?.ObjectId == _id && CanWarp)
        {
            if (client.StartWarp() is null) return true; // the server has not named the target yet
            (_warpSent, _since) = (true, now);
        }
        // The server did not begin the warp, and says why in the chat; or it is over, and there is nothing to follow.
        else if (_warpSent && !_warpSeen && age > WarpBegins || _warpSeen && !warps && !_loots)
        {
            _id = 0;
            return false;
        }
        return true;
    }

    /// <summary>What the row of the object says in the place of its distance.</summary>
    public string? StatusOf(uint id)
    {
        if (_id == 0 || _id != id) return null;
        if (!_loots)
        {
            if (VerbOf(EnbVerbs.Follow) is not { } follow) return _warpSent ? "Warping" : CanWarp || client.GetMainViewTarget()?.ObjectId != id ? "Approaching" : "Cannot warp yet";
            return (follow & 0xFFFF) switch
            {
                0 => "Approaching",
                2 => _warpSent ? "Warping" : CanWarp ? "Too far" : "Cannot warp yet",
                _ => _warpSent ? "Warping" : "Cannot follow",
            };
        }
        if (VerbOf(EnbVerbs.Loot) is not { } loot) return _follows ? "Approaching" : "Opening";
        return (loot & 0xFFFF) switch { 0 => "Opening", 1 => "In a group", 2 => _follows && _followSent ? "Approaching" : "Too far", _ => "Unavailable" };
    }
}
