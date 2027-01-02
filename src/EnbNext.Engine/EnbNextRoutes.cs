using EnbNext.Net7.Retail;

namespace EnbNext.Engine;

/// <summary>The route the player planned to a sector (Next's own): the way over the gates, the next sector, and which gate of this sector leads there. Worked out only from what the game tells: the galaxy the server sent, the objects of the
/// sector and the player's own data. <see cref="Step"/> once a frame, on the client's thread; while nothing changes it makes nothing.</summary>
public sealed unsafe class EnbNextRoutes(EnbSClient client)
{
    private EnbNextGalaxy? _galaxy;
    private nint _map;
    private (int Place, int Version) _read;
    // Of the three sectors that nobody knows, those he has met; the sector and the galaxy that were looked at for a way to one, and its gates; the station whose name was looked for.
    private int _met;
    private (uint Sector, int Version) _looked;
    private bool _borders;
    private ulong _bordersOf;
    private string _station = "";
    private long _avatar;
    private uint _from;
    private (int Race, int Profession) _pilot;
    private EnbRouteTravel _travel = EnbRouteTravel.None;
    private bool _isNew;
    private Dictionary<uint, EnbRouteWormhole> _byWormhole = [];
    private EnbNextGate[] _gates = [];
    private (uint From, uint Next, ulong Signature)? _seen;

    /// <summary>What the player can use besides plain gates (<see cref="EnbNextRouteTravel"/>).</summary>
    public EnbRouteTravel Travel { get; set; } = EnbRouteTravel.None;

    /// <summary>The sector the player chose; null: no route.</summary>
    public uint? Destination { get; private set; }

    /// <summary>The sectors of the way with both ends; empty: none, or not known yet.</summary>
    public IReadOnlyList<uint> Route { get; private set; } = [];

    /// <summary>The object of the gate that leads on, while it is in the sector and known for certain.</summary>
    public uint? Gate { get; private set; }

    public uint? NextSector => Route.Count > 1 ? Route[1] : null;

    /// <summary>"Earth > Mars > Venus", with what bars it.</summary>
    public string RouteText { get; private set; } = "";

    /// <summary>One line for the player: where to now, "Arrived: ..." or "No route to ...".</summary>
    public string Status { get; private set; } = "";

    /// <summary>Why the player cannot get into the destination, though the way is shown; empty: he can.</summary>
    public string Restriction { get; private set; } = "";

    /// <summary>The wormhole that leads into that sector of the route; null for a gate.</summary>
    public EnbRouteWormhole? WormholeInto(uint sector) => _byWormhole.GetValueOrDefault(sector);

    /// <summary>The wormhole of the next step.</summary>
    public EnbRouteWormhole? NextWormhole => NextSector is { } next ? WormholeInto(next) : null;

    /// <summary>The galaxy as it was read last, for who shows it; null before the server has sent one.</summary>
    public EnbNextGalaxy? Galaxy => ReadGalaxy();

    /// <summary>One of the three that nobody knows, and he has not met it.</summary>
    internal bool LeavesOut(uint sector) => EnbNextGalaxy.BitOf(sector) is not 0 and var bit && (_met & bit) == 0;

    /// <summary>Another destination, or none. One that is left out is none: a click on it on retail's map does nothing.</summary>
    public void Choose(uint? destination)
    {
        if (destination is { } to && ReadGalaxy() is not null && LeavesOut(to)) return;
        Destination = destination;
        Empty();
        _isNew = true;
    }

    // The destination stays: the client is between two sectors, or does not know yet where it is.
    private void Empty()
    {
        Route = [];
        Gate = null;
        RouteText = Status = Restriction = "";
        _byWormhole = [];
        _seen = null;
    }

    private EnbNextGalaxy? ReadGalaxy()
    {
        var map = client.Galaxy12A0;
        if (map == null || map->Version78 == 0) return null;
        var now = (map->Place7C, map->Version78);
        if (_met != EnbNextGalaxy.All) Meet(map);
        if (_galaxy != null && _map == (nint)map && _read == now && _galaxy.Met == _met) return _galaxy;
        (_map, _read) = ((nint)map, now);
        return _galaxy = EnbNextGalaxy.Read(&map->Data, _met);
    }

    // He is in one of the three, or a gate to one stands in his sector: then it is a sector as every other, for as long as he plays.
    private void Meet(EnbGalaxyMapClient* map)
    {
        if (client.IsLoading || client.IsInAvatarPresentation || client.MainView1354 is not { OrbitalSector: not 0 } view) return;
        uint here = (uint)view.OrbitalSector;
        _met |= EnbNextGalaxy.BitOf(here);
        if (_looked != (here, map->Version78))
        {
            (_looked, _borders, _bordersOf) = ((here, map->Version78), false, 0);
            foreach (nint slot in map->Data.AllData04.Entries)
                if (slot != 0 && ((EnbGalaxyMapEntry*)slot)->Vt->Kind == EnbGalaxyMapKind.Gate && ((EnbGalaxyMapGate*)slot)->SectorHashId0C == here) _borders |= EnbNextGalaxy.BitOf(((EnbGalaxyMapGate*)slot)->SectorHashId10) != 0;
        }
        if (!_borders) return;
        ulong gates = LookAtGates(out int count);
        if (gates == _bordersOf) return;
        _bordersOf = gates;
        if (count == 0) return;
        var whole = EnbNextGalaxy.Read(&map->Data, EnbNextGalaxy.All);
        for (var node = client.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
            if (node.NodeObject is { } gate && gate.IsStargate() && whole.LeadsTo(here, EnbNextGalaxy.TextOf(NameOf(gate))) is { } to) _met |= EnbNextGalaxy.BitOf(to);
    }

    // The same for a station: the server tells its sector by the name alone.
    private uint? MeetInStation(string system, string sector)
    {
        if (_met == EnbNextGalaxy.All || _station == sector) return null;
        _station = sector;
        if (EnbNextGalaxy.Read(&client.Galaxy12A0->Data, EnbNextGalaxy.All).FindByName(system, sector) is not { } found || EnbNextGalaxy.BitOf(found) == 0) return null;
        _met |= EnbNextGalaxy.BitOf(found);
        return found;
    }

    /// <summary>The sector the player is in: in space the server's number of it (0x42), in a station the one sector of the name the server gave (0x97). Null: not known.</summary>
    public uint? CurrentSector()
    {
        if (client.IsLoading) return null;
        if (!client.IsInAvatarPresentation) return client.MainView1354 is { OrbitalSector: not 0 } view ? (uint)view.OrbitalSector : null;
        if (ReadGalaxy() is not { } galaxy) return null;
        string sector = EnbNextGalaxy.TextOf(client.Galaxy12A0->SectorAC.CStr());
        if (sector.Length == 0) return null;
        string system = EnbNextGalaxy.TextOf(client.Galaxy12A0->System9C.CStr());
        return galaxy.FindByName(system, sector) ?? MeetInStation(system, sector);
    }

    public void Step()
    {
        if (_avatar != client.AvatarId)
        {
            bool another = _avatar != 0;
            _avatar = client.AvatarId;
            if (another) Choose(null);
        }
        if (Destination is not { } to) return;
        bool hadGate = Gate.HasValue;
        Gate = null;
        var before = _galaxy;
        if (client.IsLoading || ReadGalaxy() is not { } galaxy || FindPilot() is not { } pilot) { Lose(); return; }
        // In a station the name is looked up only when something is new: it makes texts.
        bool sameGalaxy = ReferenceEquals(before, galaxy), docked = client.IsInAvatarPresentation;
        if (!(docked && sameGalaxy && _docked && _from != 0))
        {
            if (CurrentSector() is not { } here) { Lose(); return; }
            _isNew |= here != _from || !sameGalaxy;
            _from = here;
        }
        _docked = docked;
        if (_isNew || pilot != _pilot || !Travel.Equals(_travel))
        {
            (_pilot, _travel, _isNew) = (pilot, Travel, false);
            Plan(galaxy, to);
            hadGate = false;
        }
        if (Route.Count <= 1 || NextWormhole != null || docked) return;
        // A planet has a gate back into space ("Sector Accelerator to Zweihander"); down to a planet the player lands, without one.
        if (galaxy.Find(_from) is null || galaxy.Find(Route[1]) is not { Type: EnbNextGalaxy.InSpace } next) return;
        Gate = FindGate(galaxy, Route[1]);
        if (hadGate != Gate.HasValue || Status.Length == 0) Status = "Next sector: " + next.Name + (Gate.HasValue ? "" : ", gate not recognised");
    }

    private bool _docked;

    private void Lose()
    {
        Empty();
        (_from, _docked, _isNew) = (0, false, true);
    }

    private void Plan(EnbNextGalaxy galaxy, uint to)
    {
        Empty();
        Route = galaxy.FindWay(_from, to, _pilot, _travel, _byWormhole);
        var rule = galaxy.ClassOf(to);
        if (rule is { } of && (of.Race, of.Profession) != _pilot) Restriction = "Destination is profession-restricted: requires " + of.Name + ".";
        else if (galaxy.InSmugglersRun(to) && !galaxy.InSmugglersRun(_from) && !_travel.SmugglersRun)
            Restriction = "Smuggler's Run needs a standing of " + EnbNextRouteTravel.Standing + " with The Red Dragon.";
        string text = "";
        foreach (uint id in Route) text += (text.Length > 0 ? " > " : "") + galaxy.Find(id)!.Value.Name + (_byWormhole.ContainsKey(id) ? " (wormhole)" : "");
        if (Restriction.Length > 0 && text.Length > 0) text += rule != null ? " [profession-restricted]" : " [Red Dragon standing]";
        RouteText = text;
        if (Route.Count <= 1)
        {
            Status = (Route.Count == 0 ? "No route to " : "Arrived: ") + (galaxy.Find(to)?.Name ?? "Unavailable destination");
            return;
        }
        string next = galaxy.Find(Route[1])!.Value.Name;
        if (NextWormhole is { } hole) Status = "Next sector: " + next + " by wormhole" + (hole.Caster.Length > 0 ? " (" + hole.Caster + ")" : "");
        else if (client.IsInAvatarPresentation) Status = "Next sector: " + next;
        else if (galaxy.Find(Route[1]) is { Type: EnbNextGalaxy.OnPlanet or EnbNextGalaxy.InGasGiant }) Status = "Next sector: " + next; // the player lands: there is no gate
        else Status = "Next sector: " + next + ", gate not recognised"; // until the gates are looked at, in this same step
    }

    // The player's race and profession, once the server has told them.
    /// <summary>How many sectors on the way to there is, by the way the player would be shown; null: there is none, or it is not known where he is.</summary>
    public int? JumpsTo(uint to)
        => ReadGalaxy() is { } galaxy && CurrentSector() is { } here && galaxy.FindWay(here, to, FindPilot() ?? (-1, -1), Travel, []) is { Length: > 0 } way ? way.Length - 1 : null;

    private (int, int)? FindPilot()
    {
        var tree = (EnbLocalPlayerAuxData*)client.LocalPlayer.Player;
        if (tree == null) return null;
        var rpg = &tree->RPGInfo;
        if (rpg->Object.Property.State == 0 || rpg->Race.Property.State == 0 || rpg->Profession.Property.State == 0) return null;
        var (race, profession) = ((int)rpg->Race.Value, (int)rpg->Profession.Value);
        return (uint)race > 2 || (uint)profession > 2 ? null : (race, profession);
    }

    /// <summary>The sector that gate leads to, by its name; null: that cannot be told.</summary>
    public uint? GateLeadsTo(uint gate)
        => ReadGalaxy() is { } galaxy && CurrentSector() is { } here && client.FindClientObjectByObjectId(gate) is { } obj && obj.IsStargate() ? galaxy.LeadsTo(here, EnbNextGalaxy.TextOf(NameOf(obj))) : null;

    // The gates of the sector; asked again only when one of them came, went, or has another name or place.
    private uint? FindGate(EnbNextGalaxy galaxy, uint next)
    {
        ulong signature = LookAtGates(out int count);
        var now = (_from, next, signature);
        if (_seen == now) return _found;
        if (_gates.Length != count) _gates = new EnbNextGate[count];
        int i = 0;
        for (var node = client.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
            if (node.NodeObject is { } gate && gate.IsStargate()) _gates[i++] = new(gate.ObjectId, EnbNextGalaxy.TextOf(NameOf(gate)), IsReady(gate));
        _seen = now;
        return _found = galaxy.FindGate(_from, next, _gates);
    }

    // Another number when one of the gates came, went, or has another name or place.
    private ulong LookAtGates(out int count)
    {
        ulong signature = 0xCBF29CE484222325;
        count = 0;
        for (var node = client.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
        {
            if (node.NodeObject is not { } gate || !gate.IsStargate()) continue;
            count++;
            Mix(ref signature, gate.ObjectId);
            Mix(ref signature, IsReady(gate) ? 1u : 2u);
            for (byte* at = NameOf(gate); at != null && *at != 0; at++) Mix(ref signature, *at);
        }

        return signature;
    }

    private uint? _found;

    private static void Mix(ref ulong signature, uint value) => signature = (signature ^ value) * 0x100000001B3;

    private static bool IsReady(EnbClientGameObject gate) => gate.PositionState != null && gate.PositionState->Vt->Kind(gate.PositionState) != 0 && EnbNavigationData.FindOrCreate(gate.Address, false) != null;

    private static byte* NameOf(EnbClientGameObject gate)
    {
        if (gate.AuxDataTree == null) return null;
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.Name);
        var text = EnbAuxDataTrees.FindString(gate.AuxDataTree, &name);
        return text == null || text->Property.State == 0 ? null : text->Value;
    }
}
