using System.Numerics;
using System.Runtime.InteropServices;
using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>Not in the original client: how the client picks the navs of a warp to the player's target.</summary>
public enum EnbWarpKind
{
    /// <summary>As the original client does.</summary>
    Default,
    /// <summary>The target alone.</summary>
    Direct,
    /// <summary>As many navs as lie along the way.</summary>
    Scenic,
    /// <summary>All navs of the sector that are known.</summary>
    GrandTour,
}

/// <summary>Not in the original client: a place the player avoids. <paramref name="IsFlat"/>: it was set on the map, which has no height, so how far something is from it is as seen from above. <paramref name="Size"/>: how far a leg stays from it where it can.</summary>
internal readonly record struct EnbAvoidedPlace(Vector3 At, bool IsFlat = false, float Size = EnbWarpPlanner.Berth)
{
    public static implicit operator EnbAvoidedPlace(Vector3 at) => new(at);

    public float DistanceTo(Vector3 place) => Vector3.Distance(At, IsFlat ? place with { Z = At.Z } : place);
}

/// <summary>Not in the original client: the navs the player avoids, and how far from them the legs of a warp stay: that part of the size of each, and where a leg begins or ends nearer to one than that, no nearer than there.</summary>
internal readonly ref struct EnbWarpBerth(ReadOnlySpan<EnbAvoidedPlace> avoided, float part)
{
    // A nav stands still; so far apart two places are the same one.
    private const float SamePlace = 100f;
    // A leg that only just leaves the nearer of its ends comes a little closer.
    private const float OfTheEnd = .9f;

    public readonly ReadOnlySpan<EnbAvoidedPlace> Avoided = avoided;
    private readonly float _part = part;

    public static bool IsSame(Vector3 a, Vector3 b) => Vector3.DistanceSquared(a, b) <= SamePlace * SamePlace;

    public bool Has(Vector3 place)
    {
        foreach (var bad in Avoided) if (bad.DistanceTo(place) <= (bad.IsFlat ? bad.Size : SamePlace)) return true; // a marker stands for all that lies round it
        return false;
    }

    /// <summary>0: that leg stays far enough from all of them; else for each one it does not, 1 to 2, the more the closer.</summary>
    public double Lacks(Vector3 a, Vector3 b)
    {
        double sum = 0;
        foreach (var bad in Avoided)
        {
            float asked = Math.Min(bad.Size * _part, OfTheEnd * Math.Min(bad.DistanceTo(a), bad.DistanceTo(b))), far = DistanceTo(a, b, bad);
            if (far < asked) sum += 2 - far / asked;
        }

        return sum;
    }

    /// <summary>From a leg to a place.</summary>
    public static float DistanceTo(Vector3 a, Vector3 b, EnbAvoidedPlace avoided)
    {
        var place = avoided.At;
        if (avoided.IsFlat) a.Z = b.Z = place.Z;
        var leg = b - a;
        float square = leg.LengthSquared();
        return Vector3.Distance(a + leg * (square > 0f ? Math.Clamp(Vector3.Dot(place - a, leg) / square, 0f, 1f) : 0f), place);
    }
}

/// <summary>Not in the original client: the way of a warp over the navs of a sector, by their places alone. The same places give the same way, so what the map shows is what is flown.
/// <para>A leg that passes close to a nav the player avoids costs more than any way round it. So such a leg comes in only where there is no other way.</para></summary>
internal static class EnbWarpPlanner
{
    /// <summary>What the player reads of the kinds.</summary>
    public static readonly string[] Names = ["Default", "Direct", "Scenic", "Grand tour"];

    /// <summary>What he is told of them.</summary>
    public static readonly string[] Abouts =
    [
        "The way the game picks.", "Straight to the destination.", "Passes as many navs as it can without going far out of the way.",
        "Every nav of this sector that this character knows, each once, and the destination last. Good for taking new characters along.",
    ];

    /// <summary>A scenic way is at most so much longer than the straight one, unless the way round what is avoided is longer already.</summary>
    public const float Detour = .5f;
    /// <summary>So far from an avoided nav or marker a leg stays where it can (<see cref="EnbWarpBerth"/>). The map has it as a circle, and the player is told of a way that cuts it. How large a gravity well is the server does not say.</summary>
    public const float Berth = EnbMapNote.UsualSize;
    /// <summary>The sizes the player can give it, and a step of the wheel.</summary>
    public const float Smallest = 2000f, Largest = 50000f, Step = 1000f;

    public static float SizeOf(float size) => float.IsFinite(size) ? Math.Clamp(size, Smallest, Largest) : Berth;

    /// <summary>A way round is not looked for farther than so many times the straight one.</summary>
    private const double Farthest = 4;
    // So much counts each nav when the fewest are wanted: more than any way, and less than a leg that is too close.
    private const double Hop = 1e7;
    /// <summary>At a nav that is no farther than this the ship stands.</summary>
    public const float AtHand = 5000f;
    /// <summary>Where the navs leave no room for all of it, less is tried.</summary>
    internal static ReadOnlySpan<float> Parts => [1f, .75f, .5f, .25f];
    /// <summary>The most points of a way, the target with them.</summary>
    public const int Most = 60;

    // More than any way through a sector.
    private const double Close = 1e9;
    // What is gained by less than this is none: rounding would go round and round.
    private const double Least = 1;
    private const int Tries = 60, MostMoved = 8;

    /// <summary>The navs to fly through, by their places in the list that was given, without the target behind them.</summary>
    /// <param name="PassesClose">A leg passes close to an avoided nav.</param>
    public readonly record struct Plan(int[] Navs, bool PassesClose);

    /// <summary>The shortest way that stays away from all he avoids, or the one over the fewest navs; null: there is none.</summary>
    public static int[]? Round(bool fewest, Vector3 from, Vector3 to, ReadOnlySpan<Vector3> navs, ReadOnlySpan<EnbAvoidedPlace> avoided, float near)
    {
        foreach (float part in Parts)
        {
            var legs = new Legs(from, to, navs, new(avoided, part), near, false);
            var way = legs.FindBase(fewest ? Hop : 0);
            if (legs.Cost(way) < Close && legs.Length(way) <= Vector3.Distance(from, to) * Farthest) return NavsOf(way);
        }

        return null;
    }

    private static int[] NavsOf(List<int> way)
    {
        int[] navs = new int[way.Count - 2];
        for (int i = 0; i < navs.Length; i++) navs[i] = way[i + 1] - 2;
        return navs;
    }

    /// <param name="all">All navs; else those along the way.</param>
    /// <param name="near">What lies so close to the ship does not begin the way; a way over all navs comes to it later. Where the ship is at one (<see cref="AtHand"/>), the player has been there.</param>
    public static Plan Make(bool all, Vector3 from, Vector3 to, ReadOnlySpan<Vector3> navs, ReadOnlySpan<EnbAvoidedPlace> avoided, float near)
    {
        double straight = Vector3.Distance(from, to);
        for (int part = 0; ; part++)
        {
            var legs = new Legs(from, to, navs, new(avoided, Parts[part]), near, all);
            var way = legs.FindBase();
            double length = legs.Length(way);
            bool isGood = legs.Cost(way) < Close && length <= straight * Farthest, isLast = avoided.Length == 0 || part == Parts.Length - 1;
            if (!isGood && !isLast) continue;
            if (!all && !isGood) way = [0, 1]; // there is no way round
            double most = all ? double.PositiveInfinity : Math.Max(isGood ? length : 0, straight * (1 + Detour));
            Fill(way, legs, most, false);
            if (all)
            {
                // Of two beginnings the one that comes out shorter.
                var other = legs.FindBase();
                Fill(other, legs, most, true);
                if (other.Count > way.Count || other.Count == way.Count && legs.Cost(other) < legs.Cost(way) - Least) way = other;
                way = Improve(way, legs);
                if (way.Count < Math.Min(legs.Usable, Most - 1) + 2 && !isLast) continue; // one is left out that could be reached a little closer by
            }

            bool close = false;
            for (int i = 1; i < way.Count; i++) close |= legs.PassesClose(way[i - 1], way[i]);
            return new(NavsOf(way), close);
        }
    }

    /// <summary>A leg comes too close to an avoided nav. Where the ship is and where the player wants to go is his own choice: that it is close there is not said.</summary>
    internal static bool PassesClose(Vector3 a, Vector3 b, bool isFirst, bool isLast, ReadOnlySpan<EnbAvoidedPlace> avoided)
    {
        foreach (var bad in avoided)
            if (EnbWarpBerth.DistanceTo(a, b, bad) < bad.Size && !(isFirst && bad.DistanceTo(a) < bad.Size) && !(isLast && bad.DistanceTo(b) < bad.Size)) return true;
        return false;
    }

    // The place of the ship is 0, the target 1, the navs follow.
    private sealed class Legs
    {
        private readonly int _count;
        private readonly double[] _length, _cost;
        private readonly bool[] _usable;
        private readonly Vector3[] _places;
        private readonly EnbAvoidedPlace[] _avoided;

        public Legs(Vector3 from, Vector3 to, ReadOnlySpan<Vector3> navs, EnbWarpBerth berth, float near, bool all)
        {
            _count = navs.Length + 2;
            _avoided = berth.Avoided.ToArray();
            var places = _places = new Vector3[_count];
            (places[0], places[1]) = (from, to);
            navs.CopyTo(places.AsSpan(2));
            _usable = new bool[_count];
            int here = 0;
            float least = all ? AtHand : 0f;
            for (int i = 2; i < _count; i++) if (Vector3.Distance(places[i], from) is var far && far < least) (here, least) = (i, far);
            for (int i = 2; i < _count; i++)
            {
                bool usable = float.IsFinite(places[i].X) && float.IsFinite(places[i].Y) && float.IsFinite(places[i].Z) && (all ? i != here : Vector3.Distance(places[i], from) > near) && !berth.Has(places[i]);
                // Two at one place are one.
                for (int j = 1; usable && j < i; j++) usable = j > 1 && !_usable[j] || Vector3.Distance(places[i], places[j]) > 100f;
                _usable[i] = usable;
                if (usable) Usable++;
            }

            _length = new double[_count * _count];
            _cost = new double[_count * _count];
            for (int i = 0; i < _count; i++)
                for (int j = i + 1; j < _count; j++)
                {
                    if (i > 1 && !_usable[i] || j > 1 && !_usable[j]) continue;
                    double length = Vector3.Distance(places[i], places[j]);
                    _length[i * _count + j] = _length[j * _count + i] = length;
                    bool isTooNear = i == 0 && j > 1 && length <= near;
                    _cost[i * _count + j] = _cost[j * _count + i] = length + Close * (berth.Lacks(places[i], places[j]) + (isTooNear ? 1 : 0));
                }
        }

        public bool PassesClose(int a, int b) => EnbWarpPlanner.PassesClose(_places[a], _places[b], a == 0, b == 1, _avoided);

        public int Count => _count;
        /// <summary>How many navs there are to fly through.</summary>
        public int Usable { get; }
        public bool IsUsable(int nav) => _usable[nav];
        public double At(int a, int b) => _cost[a * _count + b];
        public double LengthAt(int a, int b) => _length[a * _count + b];

        public double Length(List<int> way)
        {
            double sum = 0;
            for (int i = 1; i < way.Count; i++) sum += LengthAt(way[i - 1], way[i]);
            return sum;
        }

        public double Cost(List<int> way)
        {
            double sum = 0;
            for (int i = 1; i < way.Count; i++) sum += At(way[i - 1], way[i]);
            return sum;
        }

        /// <summary>Straight, or the shortest way round what is avoided, with so much more for each leg.</summary>
        public List<int> FindBase(double hop = 0)
        {
            if (At(0, 1) < Close) return [0, 1];
            var cost = new double[_count];
            var before = new int[_count];
            var done = new bool[_count];
            Array.Fill(cost, double.PositiveInfinity);
            cost[0] = 0;
            while (true)
            {
                int next = -1;
                for (int i = 0; i < _count; i++) if (!done[i] && double.IsFinite(cost[i]) && (next < 0 || cost[i] < cost[next])) next = i;
                if (next == 1) break;
                done[next] = true;
                for (int i = 1; i < _count; i++)
                    if (!done[i] && (i == 1 || _usable[i]) && cost[next] + At(next, i) + hop < cost[i]) (cost[i], before[i]) = (cost[next] + At(next, i) + hop, next);
            }

            List<int> way = [1];
            while (way[^1] != 0) way.Add(before[way[^1]]);
            way.Reverse();
            return way;
        }
    }

    // More navs, each where it makes the way the least longer, as long as it stays within its length; first the nearest to the way or first the farthest from it. None that could only be reached close by an avoided one.
    private static void Fill(List<int> way, Legs legs, double most, bool farthestFirst)
    {
        var used = new bool[legs.Count];
        foreach (int point in way) used[point] = true;
        while (true)
        {
            double length = legs.Length(way);
            bool added = false;
            while (way.Count <= Most)
            {
                int nav = -1, place = 0;
                double best = 0;
                for (int i = 2; i < legs.Count; i++)
                {
                    if (used[i] || !legs.IsUsable(i)) continue;
                    double least = double.PositiveInfinity;
                    int at = 0;
                    for (int k = 1; k < way.Count; k++)
                    {
                        double more = legs.At(way[k - 1], i) + legs.At(i, way[k]) - legs.At(way[k - 1], way[k]);
                        if (more < least) (least, at) = (more, k);
                    }

                    if (least >= Close / 2 || length + legs.LengthAt(way[at - 1], i) + legs.LengthAt(i, way[at]) - legs.LengthAt(way[at - 1], way[at]) > most || nav >= 0 && (farthestFirst ? least <= best : least >= best)) continue;
                    (nav, place, best) = (i, at, least);
                }

                if (nav < 0) break;
                double longer = length + legs.LengthAt(way[place - 1], nav) + legs.LengthAt(nav, way[place]) - legs.LengthAt(way[place - 1], way[place]);
                way.Insert(place, nav);
                (used[nav], length, added) = (true, longer, true);
            }

            // A shorter way has room for more.
            if (!Shorten(way, legs) && !added || double.IsInfinity(most) && way.Count > Most || !added) return;
        }
    }

    // A way that no small change makes shorter can still be far from the shortest: two parts of it change places, and it is made shorter again from there. What comes out better stays. The same numbers each time, so the same way.
    private static List<int> Improve(List<int> way, Legs legs)
    {
        int inner = way.Count - 2;
        if (inner < 4) return way;
        var random = new Random(way.Count);
        double best = legs.Cost(way);
        List<int> tried = [];
        for (int i = 0; i < Tries; i++)
        {
            int a = 1 + random.Next(inner - 1), b = a + 1 + random.Next(Math.Min(MostMoved, inner - a)), c = b + 1 + random.Next(Math.Min(MostMoved, inner + 1 - b));
            var all = CollectionsMarshal.AsSpan(way);
            tried.Clear();
            tried.AddRange(all[..a]);
            tried.AddRange(all[b..c]);
            tried.AddRange(all[a..b]);
            tried.AddRange(all[c..]);
            Shorten(tried, legs);
            if (legs.Cost(tried) is var cost && cost >= best - Least) continue;
            best = cost;
            (way, tried) = (tried, way);
        }

        return way;
    }

    // Turns a part of the way round, or moves one to three navs to another place in it, as long as that makes it shorter. The ends stay.
    private static bool Shorten(List<int> way, Legs legs)
    {
        bool shorter = false;
        for (bool again = true; again;)
        {
            again = false;
            for (int i = 1; i < way.Count - 2; i++)
                for (int j = i + 1; j < way.Count - 1; j++)
                    if (legs.At(way[i - 1], way[j]) + legs.At(way[i], way[j + 1]) < legs.At(way[i - 1], way[i]) + legs.At(way[j], way[j + 1]) - Least)
                    {
                        way.Reverse(i, j - i + 1);
                        again = true;
                    }

            for (int many = 1; many <= 3; many++)
                for (int i = 1; i + many < way.Count; i++)
                {
                    int first = way[i], last = way[i + many - 1];
                    double gone = legs.At(way[i - 1], first) + legs.At(last, way[i + many]) - legs.At(way[i - 1], way[i + many]);
                    for (int k = 1; k < way.Count; k++)
                    {
                        if (k >= i && k <= i + many) continue;
                        int a = way[k - 1], b = way[k];
                        double on = legs.At(a, first) + legs.At(last, b) - legs.At(a, b), back = legs.At(a, last) + legs.At(first, b) - legs.At(a, b);
                        if (Math.Min(on, back) >= gone - Least) continue;
                        var moved = way.GetRange(i, many);
                        if (back < on) moved.Reverse();
                        way.RemoveRange(i, many);
                        way.InsertRange(k > i ? k - many : k, moved);
                        again = true;
                        break;
                    }
                }

            shorter |= again;
        }

        return shorter;
    }
}
