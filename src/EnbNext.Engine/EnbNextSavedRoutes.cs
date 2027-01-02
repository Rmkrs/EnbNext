using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>Not in the original client: makes a saved route of navs of this sector, finds the navs of a saved one again, and the one that leads from where the ship has come in to where it has to go.</summary>
public sealed unsafe class EnbNextSavedRoutes(EnbSClient client, EnbRouteBook book)
{
    /// <summary>A ship comes out 2000 to 5000 from its gate or station, and the next such place is farther than that.</summary>
    public const float Near = 10000f;
    // A nav stands still; so far apart two places are the same one.
    private const float SamePlace = 100f;

    public EnbRouteBook Book => book;

    internal static bool IsSame(EnbRoutePoint a, EnbRoutePoint b) => Vector3.DistanceSquared(a.Position, b.Position) <= SamePlace * SamePlace;

    // ---- what is in the sector

    private static bool IsNav(EnbClientGameObject obj) => EnbNavigationData.FindOrCreate(obj.Address, false) != null && IsPlace(obj.GetPosition());

    /// <summary>The model of the place where a ship comes out from another system. It has the type of any nav, and the kind it has in the navigation data many other places have too.</summary>
    internal const int SystemGate = 1946;

    // Gates, stations, planets, and where one comes from another system.
    private static bool IsEnd(EnbClientGameObject obj) => IsNav(obj) && (obj.ObjectType is 0xB or 0xC or 3 || obj.ObjectType == 0x25 && obj.BaseId == SystemGate);

    // A planet is large: to its surface.
    private static float DistanceTo(EnbClientGameObject obj, Vector3 place) => Math.Max(0f, Vector3.Distance(obj.GetPosition(), place) - obj.GetDistanceRadius());

    private static bool IsPlace(Vector3 place) => float.IsFinite(place.X) && float.IsFinite(place.Y) && float.IsFinite(place.Z);

    private EnbClientGameObject? FindEnd(Vector3 place, out float distance)
    {
        EnbClientGameObject? best = null;
        distance = float.MaxValue;
        for (var node = client.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
        {
            if (node.NodeObject is not { } obj || !IsEnd(obj)) continue;
            float far = DistanceTo(obj, place);
            if (far < distance) (best, distance) = (obj, far);
        }

        return best;
    }

    /// <summary>The gate, station or planet where the ship is; null: it is out in the sector.</summary>
    public EnbClientGameObject? FindHere() => client.GetPlayerObject() is { } ship && IsPlace(ship.GetPosition()) && FindEnd(ship.GetPosition(), out float far) is { } end && far <= Near ? end : null;

    /// <summary>The same as a saved route keeps it.</summary>
    public EnbRoutePoint? PointOfHere() => FindHere() is { } here ? PointOf(here) : null;

    /// <summary>The nav as it is here now; null: this character does not know it, for the server does not name it then.</summary>
    public EnbClientGameObject? Find(EnbRoutePoint point)
    {
        bool Is(EnbClientGameObject obj) => IsNav(obj) && Vector3.DistanceSquared(obj.GetPosition(), point.Position) <= SamePlace * SamePlace;
        if (client.FindClientObjectByObjectId(point.Id) is { } same && Is(same)) return same;
        for (var node = client.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
            if (node.NodeObject is { } obj && Is(obj)) return obj;
        return null;
    }

    internal static EnbRoutePoint PointOf(EnbClientGameObject obj) => new(obj.ObjectId, NameOf(obj), obj.GetPosition());

    private static string NameOf(EnbClientGameObject obj)
    {
        EnbHeapString text = default;
        text.Construct();
        try
        {
            obj.GetDisplayName(ref text);
            return System.Text.Encoding.Latin1.GetString(text.Span);
        }
        finally { text.Destruct(); }
    }

    // ---- made

    /// <summary>A route of these navs; null: none of them is there. It is not in the book yet.</summary>
    /// <param name="start">Where the ship was when the player began it; null: that is not known.</param>
    public EnbSavedRoute? Make(uint sector, IReadOnlyList<uint> ids, string? name = null, EnbRoutePoint? start = null)
    {
        List<EnbRoutePoint> points = [];
        foreach (uint id in ids) if (client.FindClientObjectByObjectId(id) is { } obj && IsNav(obj)) points.Add(PointOf(obj));
        if (points.Count == 0) return null;
        var to = FindEnd(points[^1].Position, out _);
        var from = FindEnd(points[0].Position, out _);
        // The first nav can lie nearer to a gate the player did not come from. Where he began is known, or the ship is still there; else it is a guess.
        if (start is null && FindHere() is { } here && here != to) from = here;
        var (first, last) = (start ?? (from is null ? null : PointOf(from)), to is null ? null : PointOf(to));
        return new(Guid.NewGuid(), sector, name ?? NameFor(first ?? points[0], last ?? points[^1]), first, last, points);
    }

    private static string NameFor(EnbRoutePoint from, EnbRoutePoint to)
    {
        string first = Short(from.Name), last = Short(to.Name);
        return first == last || IsSame(from, to) ? "Around " + first : first + " - " + last;
    }

    // "Sector Gate to Glenn" is "Glenn" here.
    private static string Short(string name)
    {
        int at = name.IndexOf(" to ", StringComparison.Ordinal);
        return at > 0 && name[..at].EndsWith("Gate", StringComparison.Ordinal) && at + 4 < name.Length ? name[(at + 4)..] : name;
    }

    // ---- used

    /// <summary>The navs of a saved route as they are here, from the end that is nearer to the ship; backwards with the place where it began behind them. <paramref name="missing"/>: how many this character does not know.</summary>
    public List<uint> Read(EnbSavedRoute route, out int missing)
    {
        List<EnbClientGameObject> there = [];
        missing = 0;
        foreach (var point in route.Points)
            if (Find(point) is { } obj) there.Add(obj);
            else missing++;
        if (there.Count == 0 || client.GetPlayerObject() is not { } ship) return IdsOf(there);
        var (from, to) = route.LeadsSomewhere ? (route.From!.Position, route.To!.Position) : (there[0].GetPosition(), there[^1].GetPosition());
        if (Vector3.DistanceSquared(to, ship.GetPosition()) < Vector3.DistanceSquared(from, ship.GetPosition()))
        {
            there.Reverse();
            if (route.LeadsSomewhere && Find(route.From!) is { } began) there.Add(began);
        }

        if (route.LeadsSomewhere) LeaveOutHere(there, ship);
        return IdsOf(there);
    }

    /// <summary>What was found for a way from where the ship is to that gate: the route and its navs with the gate behind them. A route with a nav that this character does not know has no navs: it is not flown, for without that nav it could lead where the player did not want to go.</summary>
    public readonly record struct Way(EnbSavedRoute Route, IReadOnlyList<uint> Ids)
    {
        public bool IsKnown => Ids.Count > 0;
    }

    /// <summary>The saved route that leads from where the ship has come in to that gate: one that was saved in this direction before one that has to be turned round, of those one whose navs are all known before one that has others, and of those the last one saved. Null: there is none, and the client makes its own way.</summary>
    public Way? FindWay(uint sector, uint exit)
    {
        if (client.GetPlayerObject() is not { } ship || client.FindClientObjectByObjectId(exit) is not { } gate || FindHere() is not { } here || here == gate) return null;
        return FindWay(sector, ship, here, gate, true) ?? FindWay(sector, ship, here, gate, false);
    }

    private Way? FindWay(uint sector, EnbClientGameObject ship, EnbClientGameObject here, EnbClientGameObject gate, bool onward)
    {
        Way? unknown = null;
        for (int i = book.Routes.Count - 1; i >= 0; i--)
        {
            var route = book.Routes[i];
            if (route.Sector != sector || !route.LeadsSomewhere) continue;
            if (Find(onward ? route.From! : route.To!) != here || Find(onward ? route.To! : route.From!) != gate) continue;
            List<EnbClientGameObject> there = [];
            foreach (var point in route.Points) if (Find(point) is { } obj) there.Add(obj);
            if (there.Count < route.Points.Count)
            {
                unknown ??= new(route, []);
                continue;
            }

            if (!onward) there.Reverse();
            there.Add(gate);
            LeaveOutHere(there, ship);
            return new(route, IdsOf(there));
        }

        return unknown;
    }

    // The server flies to nothing that is too close: what lies where the ship is does not begin it. The end stays.
    private static void LeaveOutHere(List<EnbClientGameObject> there, EnbClientGameObject ship)
    {
        int first = 0;
        while (first < there.Count - 1 && DistanceTo(there[first], ship.GetPosition()) <= Near) first++;
        there.RemoveRange(0, first);
    }

    /// <summary>What is left of a way for a ship that has stopped on it: without what lies where it is now. None: one of its navs is not there.</summary>
    internal bool CanGoOn(List<uint> way)
    {
        if (client.GetPlayerObject() is not { } ship) return false;
        foreach (uint id in way) if (client.FindClientObjectByObjectId(id) is null) return false;
        while (way.Count > 1 && DistanceTo(client.FindClientObjectByObjectId(way[0])!, ship.GetPosition()) <= Near) way.RemoveAt(0);
        return way.Count > 1;
    }

    // Never the same twice in a row.
    private static List<uint> IdsOf(List<EnbClientGameObject> there)
    {
        List<uint> ids = [];
        foreach (var obj in there) if (ids.Count == 0 || ids[^1] != obj.ObjectId) ids.Add(obj.ObjectId);
        return ids;
    }
}
