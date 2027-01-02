using System.Collections.Immutable;
using System.Numerics;
using System.Runtime.InteropServices;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

public unsafe partial class EnbSClient
{
    /// <summary>Not in the original client: the kind of way the client picks to the target; none: always its own.</summary>
    internal EnbNextWarpPlan? OwnWarpPlan { get; set; }
}

/// <summary>Not in the original client: a nav that the player avoids.</summary>
public sealed record EnbAvoidedNav(Guid Id, uint Sector, EnbRoutePoint Nav, float Size = EnbWarpPlanner.Berth);

/// <summary>Not in the original client: the navs the player avoids, in all sectors, for all his characters. Only he marks one. Who keeps them in a file hears of each change.</summary>
public sealed class EnbAvoidedBook
{
    public ImmutableList<EnbAvoidedNav> Navs { get; private set; } = [];

    /// <summary>One more with each change, also when another client's were read.</summary>
    public int Version { get; private set; }

    public Action? Changed { get; set; }

    /// <summary>Reads what another client of the player's has marked since.</summary>
    public Action? Look { get; set; }

    /// <summary>What stands in the file. One that says nothing is left out.</summary>
    public void Load(IEnumerable<EnbAvoidedNav?>? navs)
    {
        Navs = (navs ?? []).OfType<EnbAvoidedNav>().Where(static n => n.Id != default && n.Sector != 0 && n.Nav is { Position: var p } && float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z)).Select(static n => n with { Nav = n.Nav with { Name = n.Nav.Name ?? "" } }).ToImmutableList();
        Version++;
    }

    private static bool Is(EnbAvoidedNav nav, uint sector, Vector3 place) => nav.Sector == sector && EnbWarpBerth.IsSame(nav.Nav.Position, place);

    public bool Has(uint sector, Vector3 place)
    {
        foreach (var nav in Navs) if (Is(nav, sector, place)) return true;
        return false;
    }

    /// <summary>Marks it, or takes the mark off. True: it is avoided now. What another client has marked since is read first, or it would be lost.</summary>
    public bool Toggle(uint sector, EnbRoutePoint nav)
    {
        Look?.Invoke();
        bool had = Has(sector, nav.Position);
        Navs = had ? Navs.RemoveAll(n => Is(n, sector, nav.Position)) : Navs.Add(new(Guid.NewGuid(), sector, nav));
        Version++;
        Changed?.Invoke();
        return !had;
    }

    /// <summary>Gives it another size. False: it is not avoided.</summary>
    public bool Resize(uint sector, Vector3 place, float by)
    {
        if (!Has(sector, place)) return false;
        Look?.Invoke(); // as for a mark
        int at = Navs.FindIndex(n => Is(n, sector, place));
        if (at < 0) return false;
        float size = EnbWarpPlanner.SizeOf(EnbWarpPlanner.SizeOf(Navs[at].Size) + by);
        if (size == Navs[at].Size) return true;
        Navs = Navs.SetItem(at, Navs[at] with { Size = size });
        Version++;
        Changed?.Invoke();
        return true;
    }
}

/// <summary>Not in the original client: which navs a warp to the player's target goes over, by the kind he has chosen and without those he avoids. The map shows that way, the button of the warp and the autopilot send it. A way he put together himself or has saved goes before it.
/// With <see cref="EnbWarpKind.Default"/> the client makes its own, which only goes round the avoided ones.</summary>
internal sealed unsafe class EnbNextWarpPlan(EnbSClient client, EnbAvoidedBook avoided, Func<uint?> sector)
{
    internal const string ClosePass = "Your warp route passes close to a nav you avoid.", CloseMarker = "Your warp route passes close to a marker you avoid.";

    public EnbAvoidedBook Avoided => avoided;

    public EnbWarpKind Kind
    {
        get;
        set
        {
            if (!Enum.IsDefined(value)) value = EnbWarpKind.Default; // a newer client's
            if (value == field) return;
            field = value;
            Forget();
            ShowAnew();
        }
    }

    /// <summary>Marks that nav as one to avoid, or takes the mark off. False: it is none.</summary>
    public bool Toggle(EnbClientGameObject thing)
    {
        if (thing.ObjectId == client.PlayerObjectId || EnbNavigationData.FindOrCreate(thing.Address, false) == null || !IsPlace(thing.GetPosition()) || sector() is not { } here) return false;
        avoided.Toggle(here, EnbNextSavedRoutes.PointOf(thing));
        EnbRslSoundSystem.LoadAudioResource("TextClick01.wav"u8, 2);
        return true;
    }

    /// <summary>Another size for the avoided nav. False: it is none.</summary>
    internal bool Resize(EnbClientGameObject thing, float by) => sector() is { } here && avoided.Resize(here, thing.GetPosition(), by);

    /// <summary>The avoided navs of this sector that the character knows, with their sizes, for the map; what comes back is another number when they are others.</summary>
    internal int ReadShown(List<(EnbClientGameObject Nav, float Size)> shown)
    {
        shown.Clear();
        int all = 17;
        if (avoided.Navs.Count == 0 || sector() is not { } here) return all;
        foreach (var nav in avoided.Navs)
        {
            if (nav.Sector != here || client.FindClientObjectByObjectId(nav.Nav.Id) is not { } obj || !EnbWarpBerth.IsSame(obj.GetPosition(), nav.Nav.Position)) continue;
            shown.Add((obj, EnbWarpPlanner.SizeOf(nav.Size)));
            all = (all * 31 + (int)obj.ObjectId) * 31 + (int)shown[^1].Size;
        }

        return all;
    }

    /// <summary>The server did not take such a way from the autopilot. While that is on, in this stay in the sector: the client's own way round what is avoided, and when that was not taken either, just the client's own.</summary>
    public bool IsLeft => _left > 0;

    // And before that a tour over the navs alone that the client itself puts on a way: whether the server lets one pass a gate or a station is not known.
    private bool _isBare, _hasMore;

    /// <summary>The warp that was prepared last goes over another way than the client's own.</summary>
    public bool IsSent { get; private set; }

    /// <summary>The way of the last warp was not taken. True: it was one of the player's kind.</summary>
    internal bool Leave()
    {
        if (_left == 0 && _hasMore)
        {
            _isBare = true;
            return false;
        }

        bool isKind = _left == 0 && Kind != EnbWarpKind.Default;
        _left = isKind ? 1 : 2;
        return isKind;
    }

    /// <summary>The autopilot begins: all is tried again, with what is marked now.</summary>
    internal void Begin()
    {
        _left = 0;
        _isBare = _hasSaid = false;
        Look();
    }

    private void Look()
    {
        avoided.Look?.Invoke();
        client.OwnMarks?.Look();
    }

    private int _left;
    private bool _looks = true;
    // The way of the last warp, and the client's own to the same target.
    private readonly List<uint> _last = [], _plain = [];

    // What a tour has flown through on its way to that target: after a stop it is not flown to again.
    private readonly HashSet<uint> _flown = [];
    private readonly List<uint> _sent = [];
    // The avoided navs of this sector, and his markers behind them.
    private readonly List<EnbAvoidedPlace> _bad = [];
    private uint _to;
    private int _shown = avoided.Version, _shownMarkers;
    private string? _close;
    private bool _hasSaid;

    private bool Warps => client.GetShipObject() is { } ship && ship.AuxDataTree != null && ((EnbShipAuxData*)ship.AuxDataTree)->PrivateWarpState is { Property.State: not 0, Value: 1 or 2 };

    /// <summary>Makes the way to that target. False: the client makes its own.</summary>
    /// <param name="isSent">It is the one of the warp, and not only shown.</param>
    public bool Make(EnbNavigationRoute way, float range, EnbClientGameObject? from, EnbClientGameObject? to, bool isSent)
    {
        bool keeps = isSent && !Warps; // in flight the button ends the warp, and the server still says what is passed of the old one
        if (keeps) Drop();
        // To a thing that is no nav the client flies straight by itself.
        if (client.Mode != 0 || from == null || to == null || EnbNavigationData.FindOrCreate(to.Address, false) == null) return false;
        var (start, end) = (from.GetPosition(), to.GetPosition());
        if (!IsPlace(start) || !IsPlace(end)) return false;
        int navs = FindAvoided();
        var bad = CollectionsMarshal.AsSpan(_bad);
        var kind = _left == 0 ? Kind : EnbWarpKind.Default;
        if (kind == EnbWarpKind.Default && _bad.Count == 0) return false;
        if (keeps)
        {
            _plain.Clear();
            if (way.Build(range, from, to)) foreach (uint id in way.List.Ids.Entries) _plain.Add(id);
        }

        if (to.ObjectId != _to)
        {
            _flown.Clear();
            _to = to.ObjectId;
        }

        if (kind == EnbWarpKind.Default)
        {
            bool isPlain = _left > 1;
            if (!isPlain)
            {
                if (!GoRound(way, range, from, to, bad, false)) return false;
                isPlain = _left == 1 && way.List.Ids.Entries.SequenceEqual(CollectionsMarshal.AsSpan(_last)); // that one was not taken
            }

            if (isPlain && !way.Build(range, from, to)) return false;
        }
        else
        {
            if (kind == EnbWarpKind.Direct) GoRound(way, range, from, to, bad, true);
            else
            {
                way.Clear();
                List<uint> ids = [];
                List<Vector3> places = [];
                bool hasMore = FindNavs(ids, places, to, kind == EnbWarpKind.GrandTour && !_isBare);
                if (keeps) _hasMore = hasMore;
                var plan = EnbWarpPlanner.Make(kind == EnbWarpKind.GrandTour, start, end, CollectionsMarshal.AsSpan(places), bad, EnbNextSavedRoutes.Near);
                foreach (int nav in plan.Navs) way.List.Ids.Append(ids[nav]);
                way.List.Ids.Append(to.ObjectId);
            }
        }

        if (!keeps) return true;
        _close = WordsOf(way, start, navs);
        foreach (uint id in way.List.Ids.Entries) _sent.Add(id);
        _last.Clear();
        _last.AddRange(_sent);
        IsSent = !CollectionsMarshal.AsSpan(_sent).SequenceEqual(CollectionsMarshal.AsSpan(_plain));
        return true;
    }

    // The client's own way, or the straight one; where that comes too near to what is avoided, the shortest way round, or the one over the fewest navs, however long. Where there is none it stays, but for a marked nav it goes over. False: there is no way.
    private bool GoRound(EnbNavigationRoute way, float range, EnbClientGameObject from, EnbClientGameObject to, ReadOnlySpan<EnbAvoidedPlace> bad, bool direct)
    {
        void Take(ReadOnlySpan<int> navs, List<uint> ids)
        {
            way.Clear();
            foreach (int nav in navs) way.List.Ids.Append(ids[nav]);
            way.List.Ids.Append(to.ObjectId);
        }

        if (direct) Take([], []);
        else if (!way.Build(range, from, to)) return false;
        var berth = new EnbWarpBerth(bad, 1f);
        var before = from.GetPosition();
        bool isClear = true, hasMarked = false;
        var now = way.List.Ids.Entries;
        for (int i = 0; i < now.Length; i++)
        {
            if (client.FindClientObjectByObjectId(now[i]) is not { } obj) continue;
            var place = obj.GetPosition();
            hasMarked |= i < now.Length - 1 && berth.Has(place);
            isClear &= berth.Lacks(before, place) == 0;
            before = place;
        }

        if (isClear && !hasMarked) return true;
        List<uint> ids = [];
        List<Vector3> places = [];
        FindNavs(ids, places, to, false);
        if (EnbWarpPlanner.Round(direct, from.GetPosition(), to.GetPosition(), CollectionsMarshal.AsSpan(places), bad, EnbNextSavedRoutes.Near) is { } round) Take(round, ids);
        else if (hasMarked) Take([], []);
        return true;
    }

    // The number of the navs among them, which come first.
    private int FindAvoided()
    {
        _bad.Clear();
        if (avoided.Navs.Count > 0 && sector() is { } here) foreach (var nav in avoided.Navs) if (nav.Sector == here) _bad.Add(new(nav.Nav.Position, false, EnbWarpPlanner.SizeOf(nav.Size)));
        int navs = _bad.Count;
        if (client.OwnMarks is { } marks) _bad.AddRange(marks.Avoided);
        return navs;
    }

    private string? WordsOf(EnbNavigationRoute way, Vector3 start, int navs)
    {
        var bad = CollectionsMarshal.AsSpan(_bad);
        return PassesClose(way, start, bad[..navs]) ? ClosePass : PassesClose(way, start, bad[navs..]) ? CloseMarker : null;
    }

    /// <summary>A way the player has made himself is sent in place of this one. It is flown as it is; that it passes close to what he avoids he is told.</summary>
    internal void Drop(EnbNavigationRoute own)
    {
        Drop();
        if (!Warps && client.GetPlayerObject() is { } ship && IsPlace(ship.GetPosition())) _close = WordsOf(own, ship.GetPosition(), FindAvoided());
    }

    private bool PassesClose(EnbNavigationRoute way, Vector3 start, ReadOnlySpan<EnbAvoidedPlace> bad)
    {
        var ids = way.List.Ids.Entries;
        var before = start;
        for (int i = 0; i < ids.Length; i++)
        {
            if (client.FindClientObjectByObjectId(ids[i]) is not { } obj) continue;
            var place = obj.GetPosition();
            if (EnbWarpPlanner.PassesClose(before, place, i == 0, i == ids.Length - 1, bad)) return true;
            before = place;
        }

        return false;
    }

    // Those the client itself puts on a way (EnbNavigationRoute.FindPoints), and with "all" whatever else has a sign of its own on the map: gates, stations and the like. A planet is flown to and not past. True: there are such.
    private bool FindNavs(List<uint> ids, List<Vector3> places, EnbClientGameObject to, bool all)
    {
        bool more = false;
        for (var node = client.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
        {
            if (node.NodeObject is not { } obj || obj == to || _flown.Contains(obj.ObjectId)) continue;
            var data = EnbNavigationData.FindOrCreate(obj.Address, false);
            if (data == null || EnbStarMapObjectPresentation.FindOrCreate(obj, false) == null) continue;
            if (data->Value10 != 1)
            {
                if (!all || obj.ObjectType is 0 or 1 or 3) continue;
                more = true;
            }

            ids.Add(obj.ObjectId);
            places.Add(obj.GetPosition());
        }

        return more;
    }

    private static bool IsPlace(Vector3 place) => float.IsFinite(place.X) && float.IsFinite(place.Y) && float.IsFinite(place.Z);

    /// <summary>Another way is sent in place of this one.</summary>
    internal void Drop()
    {
        _sent.Clear();
        _close = null;
        IsSent = false;
    }

    /// <summary>The server is asked for the warp.</summary>
    internal void Sent()
    {
        if (_close is not { } words || Warps) return;
        _close = null; // once for each warp, and by the autopilot once for each sector
        if (IsFlown && _hasSaid) return;
        _hasSaid = IsFlown;
        client.SayPlain(0x13, words);
    }

    /// <summary>The server says which one of the list the ship heads for now, counted from 0; none: the warp is over.</summary>
    internal void Passed(uint index)
    {
        if (index >= (uint)_sent.Count) Drop();
        else for (int i = 0; i < (int)index; i++) _flown.Add(_sent[i]);
    }

    /// <summary>Once a frame: what was flown counts only for this stay in the sector, and the map shows the way as it is with what is marked now.</summary>
    internal void Step()
    {
        if ((_flown.Count > 0 || IsLeft || _isBare) && (client.Mode != 0 || client.IsLoading || client.IsInAvatarPresentation)) Forget();
        if (client.IsLoading) (_looks, _hasSaid) = (true, false);
        else if (_looks)
        {
            _looks = false;
            Look();
        }

        if ((_left > 0 || _isBare) && !IsFlown)
        {
            (_left, _isBare) = (0, false);
            _shown = -1;
        }

        int markers = client.OwnMarks?.AvoidedVersion ?? 0;
        if (_shown == avoided.Version && _shownMarkers == markers) return;
        (_shown, _shownMarkers) = (avoided.Version, markers);
        ShowAnew();
    }

    // By the autopilot.
    private bool IsFlown => (client.OwnPilot as IEnbAutopilot)?.IsOn == true;

    private void ShowAnew()
    {
        if (!Warps && !IsFlown) (client.MainView1354?.Radar80 as EnbRadarSystem)?.ShowWayAnew();
    }

    private void Forget()
    {
        Drop();
        _flown.Clear();
        (_to, _left, _isBare, _hasMore) = (0, 0, false, false);
    }
}
