using System.Text;

namespace EnbNext.Engine;

/// <summary>The galaxy as the planner of routes needs it (Next's own): the systems, sectors and gates that the server sent (<see cref="EnbGalaxyMapClient"/>), with their names made comparable. Read anew only when the server's
/// changed; nothing here is known from anywhere else but the fixed rule which class may enter which of the nine sectors of Sol.</summary>
public sealed unsafe class EnbNextGalaxy
{
    /// <summary>A sector. <see cref="Name"/> as the player reads it, <see cref="Plain"/> and <see cref="SystemPlain"/> as gates are compared with it. <see cref="Type"/>: 6 is one in space.</summary>
    public readonly record struct Sector(uint Id, int Type, string Name, string Plain, string System, string SystemPlain, bool HasSystem);

    /// <summary>The type of a sector in space, on a planet, in a gas giant.</summary>
    public const int InSpace = 6, OnPlanet = 7, InGasGiant = 8;

    /// <summary>Spear, Shield and Sword of Beta Hydri: Net-7's file of the galaxy has them, and nobody has ever been there. Next's own things leave them out until one is met (<see cref="EnbNextRoutes"/>); retail's map draws what the server sends.</summary>
    private static ReadOnlySpan<uint> Unmet => [4540, 4545, 4550];

    /// <summary>One bit for each of the three, 0 for every other sector.</summary>
    internal static int BitOf(uint sector) => Unmet.IndexOf(sector) is >= 0 and var at ? 1 << at : 0;

    /// <summary>All three.</summary>
    internal const int All = 7;

    /// <summary>Which of the three are shown.</summary>
    internal int Met { get; }

    internal bool LeavesOut(uint sector) => BitOf(sector) is not 0 and var bit && (Met & bit) == 0;

    private readonly Dictionary<uint, int> _places = [];
    public Sector[] Sectors { get; }
    /// <summary>Each leads one way, in the server's order.</summary>
    public (uint From, uint To)[] Gates { get; }

    private EnbNextGalaxy(Sector[] sectors, (uint From, uint To)[] gates, int met)
    {
        Met = met;
        (Sectors, Gates) = ([.. sectors.Where(s => !LeavesOut(s.Id))], [.. gates.Where(g => !LeavesOut(g.From) && !LeavesOut(g.To))]);
        sectors = Sectors;
        for (int i = 0; i < sectors.Length; i++) _places.TryAdd(sectors[i].Id, i);
    }

    public static EnbNextGalaxy Read(EnbGalaxyMapData* map, int met = 0)
    {
        var systems = new Dictionary<uint, string>();
        var sectors = new List<Sector>();
        var gates = new List<(uint, uint)>();
        foreach (nint slot in map->AllData04.Entries)
            if (slot != 0 && ((EnbGalaxyMapEntry*)slot)->Vt->Kind == EnbGalaxyMapKind.System)
            {
                var system = (EnbGalaxyMapSystem*)slot;
                systems.TryAdd(system->HashId0C, TextOf(system->Name10.CStr()));
            }
        foreach (nint slot in map->AllData04.Entries)
        {
            if (slot == 0) continue;
            switch (((EnbGalaxyMapEntry*)slot)->Vt->Kind)
            {
                case EnbGalaxyMapKind.Sector:
                    var sector = (EnbGalaxyMapSector*)slot;
                    bool known = systems.TryGetValue(sector->SystemHashId10, out string? of);
                    string name = TextOf(sector->Name14.CStr());
                    sectors.Add(new(sector->HashId0C, sector->Type24, name, Plain(name), of ?? "", Plain(of ?? ""), known));
                    break;
                case EnbGalaxyMapKind.Gate:
                    var gate = (EnbGalaxyMapGate*)slot;
                    gates.Add((gate->SectorHashId0C, gate->SectorHashId10));
                    break;
            }
        }
        return new([.. sectors], [.. gates], met);
    }

    /// <summary>A text of the game as the player reads it: some names have the three bytes of a curved apostrophe.</summary>
    internal static string TextOf(byte* text) => text == null ? "" : Clean(Encoding.Latin1.GetString(EnbGadget.TextOf(text)));

    private static string Clean(string name) => name.Replace("\u00e2\u0080\u0099", "'").Replace("\u2019", "'");

    /// <summary>Null: the server has told of no such sector.</summary>
    public Sector? Find(uint id) => _places.TryGetValue(id, out int at) ? Sectors[at] : null;

    /// <summary>The one sector of that name, in that system when one is named; null for none and for two.</summary>
    public uint? FindByName(string system, string sector)
    {
        uint? found = null;
        foreach (var one in Sectors)
        {
            if (!one.Name.Equals(sector, StringComparison.OrdinalIgnoreCase) || system.Length > 0 && one.HasSystem && !one.System.Equals(system, StringComparison.OrdinalIgnoreCase)) continue;
            if (found is { } other && other != one.Id) return null;
            found = one.Id;
        }
        return found;
    }

    /// <summary>A sector of Smuggler's Run, the system of The Red Dragon.</summary>
    public bool InSmugglersRun(uint id) => Find(id) is { SystemPlain: "smugglers run" };

    /// <summary>The nine sectors of Sol that only one class may enter: its race and its profession as the game numbers them, and its name.</summary>
    public (int Race, int Profession, string Name)? ClassOf(uint id) => Find(id) is not { System: "Sol" } sector ? null : sector.Name switch
    {
        "Equatorial Earth" => (0, 2, "Terran Scout"),
        "Europa" => (1, 0, "Jenquai Defender"),
        "Ganymede" => (1, 1, "Jenquai Seeker"),
        "High Earth" => (0, 1, "Terran Trader"),
        "Io" => (1, 2, "Jenquai Explorer"),
        "Luna" => (0, 0, "Terran Enforcer"),
        "Mars Alpha" => (2, 0, "Progen Warrior"),
        "Mars Beta" => (2, 2, "Progen Sentinel"),
        "Mars Gamma" => (2, 1, "Progen Privateer"),
        _ => null,
    };

    /// <summary>The one sector a wormhole opens to, by the name the ability has; null when none or two fit.</summary>
    public uint? WormholeTo(string destination)
    {
        string label = Plain(Clean(destination));
        uint? found = null;
        foreach (var sector in Sectors)
        {
            if (!Same(label, sector.Plain)) continue;
            if (found is { } other && other != sector.Id) return null;
            found = sector.Id;
        }
        return found;
    }

    /// <summary>The way with the fewest steps, both ends in it; empty when there is none. A gate into a sector of a class needs that class and one from outside into Smuggler's Run needs <see cref="EnbRouteTravel.SmugglersRun"/>, but
    /// for the destination itself: the way is shown, and why it is barred. Each wormhole of <paramref name="travel"/> is a step from everywhere; where a gate is as short the gate is taken. <paramref name="byWormhole"/> gets the sectors
    /// that are reached by one.</summary>
    public uint[] FindWay(uint from, uint to, (int Race, int Profession) pilot, EnbRouteTravel travel, Dictionary<uint, EnbRouteWormhole> byWormhole)
    {
        if (!_places.ContainsKey(from) || !_places.ContainsKey(to)) return [];
        var holes = new List<(uint Sector, EnbRouteWormhole Hole)>();
        foreach (var hole in travel.Wormholes)
            if (WormholeTo(hole.Destination) is { } sector && !holes.Exists(h => h.Sector == sector)) holes.Add((sector, hole));
        var before = new Dictionary<uint, uint> { [from] = from };
        var through = new Dictionary<uint, EnbRouteWormhole>();
        var next = new Queue<uint>();
        next.Enqueue(from);
        while (next.TryDequeue(out uint at))
        {
            if (at == to)
            {
                var way = new List<uint> { to };
                while (at != from)
                {
                    if (through.TryGetValue(at, out var used)) byWormhole.Add(at, used);
                    at = before[at];
                    way.Add(at);
                }
                way.Reverse();
                return [.. way];
            }
            bool inside = travel.SmugglersRun || InSmugglersRun(at);
            foreach (var (start, end) in Gates)
            {
                if (start != at || !_places.ContainsKey(end)) continue;
                if (end != to && (ClassOf(end) is { } of && (of.Race, of.Profession) != pilot || !inside && InSmugglersRun(end))) continue;
                if (before.TryAdd(end, at)) next.Enqueue(end);
            }
            foreach (var (sector, hole) in holes)
                if (sector != at && before.TryAdd(sector, at))
                {
                    through[sector] = hole;
                    next.Enqueue(sector);
                }
        }
        return [];
    }

    /// <summary>Where a gate with that name leads from this sector: "Gate to Beta", "System Gate to Elsewhere System". Null when it names no one of the ways out, or more than one.</summary>
    public uint? LeadsTo(uint from, string? name)
    {
        string plain = Plain(Clean(name ?? ""));
        int to = plain.LastIndexOf(" to ", StringComparison.Ordinal);
        if (to < 0) return null;
        string label = plain[(to + 4)..];
        uint? found = null;
        int count = 0;
        foreach (var (start, end) in Gates)
        {
            if (start != from || Find(end) is not { } sector) continue;
            if (!Same(label, sector.Plain) && !(sector.HasSystem && (Same(label, sector.SystemPlain) || label.EndsWith(" system", StringComparison.Ordinal) && Same(label[..^7], sector.SystemPlain)))) continue;
            found = end;
            count++;
        }
        return count == 1 ? found : null;
    }

    /// <summary>Which of the gates of the sector leads to <paramref name="next"/>. By its name; or, when each way out but one has its gate and one gate has a name that says nothing of where it goes ("Ancient Portal"), that one. Null: it can not be
    /// told, and nothing is guessed.</summary>
    public uint? FindGate(uint from, uint next, ReadOnlySpan<EnbNextGate> gates)
    {
        int ways = 0;
        bool all = true, leads = false;
        var ends = new HashSet<uint>();
        foreach (var (start, end) in Gates)
        {
            if (start != from) continue;
            ways++;
            leads |= end == next;
            if (!ends.Add(end) || Find(end) is not { Type: InSpace }) all = false;
        }
        if (ways != gates.Length) all = false;
        var named = new HashSet<uint>();
        uint? direct = null, other = null;
        int directs = 0;
        foreach (var gate in gates)
        {
            if (!gate.IsReady || string.IsNullOrWhiteSpace(gate.Name))
            {
                all = false;
                continue;
            }
            if (LeadsTo(from, gate.Name) is { } end)
            {
                named.Add(end);
                if (end != next) continue;
                direct = gate.Id;
                directs++;
                continue;
            }
            other = gate.Id;
            // It names a place that is no way out from here, or two of them: not the one that is left.
            if (Plain(gate.Name).Contains(" to ", StringComparison.Ordinal)) all = false;
        }
        if (directs != 0) return directs == 1 ? direct : null;
        // As many gates as ways, and all ways but one named: then no second gate is without one.
        return all && named.Count == ways - 1 && leads && !named.Contains(next) ? other : null;
    }

    // Small letters and numbers, one space between the words, no apostrophes.
    internal static string Plain(string name)
    {
        var text = new StringBuilder();
        bool space = false;
        foreach (char c in name)
        {
            if (c == '\'') continue;
            if (!char.IsLetterOrDigit(c))
            {
                space = true;
                continue;
            }
            if (space && text.Length > 0) text.Append(' ');
            text.Append(char.ToLowerInvariant(c));
            space = false;
        }
        return text.ToString();
    }

    // One of the places of a name is one of the other's ("Freya and Odin"), with or without "the".
    private static bool Same(string left, string right)
    {
        foreach (string one in left.Split(" and "))
            foreach (string other in right.Split(" and "))
                if (WithoutArticle(one) is { Length: > 0 } a && a == WithoutArticle(other)) return true;
        return false;
    }

    private static string WithoutArticle(string text) => text.StartsWith("the ", StringComparison.Ordinal) ? text[4..] : text;
}

/// <summary>A gate that is in the sector: its object, its name, and whether it has a place and is known to the map.</summary>
public readonly record struct EnbNextGate(uint Id, string? Name, bool IsReady);
