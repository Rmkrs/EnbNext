using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

public unsafe partial class EnbSClient
{
    /// <summary>Not in the original client: the way of the warp as the player puts it together himself; none: the client makes each.</summary>
    internal EnbNextWarpRoute? OwnWarpRoute { get; set; }
}

/// <summary>Not in the original client: navigation points that the player clicks on the map of the sector with Ctrl held, one after the other. The button of the warp sends them in this order, straight from one to the next; the client's own way is not made then.
/// <para>What was flown is gone from it, so after a stop on the way the next press sends the rest. A thing of the map that is clicked without Ctrl ends it, and so do another sector, a station and the autopilot.</para></summary>
internal sealed unsafe class EnbNextWarpRoute(EnbSClient client)
{
    /// <summary>No limit is known, neither of the client nor of the server; no way needs as many.</summary>
    internal const int Most = 30;
    /// <summary>A warp that does not begin in this time (milliseconds) does not come.</summary>
    internal const uint StartTime = 10000;
    /// <summary>So long after the ship has left the warp the server may still say where it was.</summary>
    internal const uint EndTime = 2000;

    /// <summary>The points that are still to fly, as the map draws them. It has another version with each change.</summary>
    public readonly EnbNavigationRoute Way = new(client);

    /// <summary>Hears how many points were sent, and each place in the list that the server says.</summary>
    public Action<string>? Log { get; set; }

    private readonly List<uint> _points = [], _flown = [];
    // What flies: so many were sent, and the one the ship heads for.
    private int _sent, _at;
    private bool _given, _flew, _stopped, _isOver;

    /// <summary>It is one of the saved routes, as it stands.</summary>
    internal bool IsKept => _kept != null;
    private Guid? _kept;

    /// <summary>A saved route can take its place now.</summary>
    internal bool CanPut => MayPlan && !IsFlying;
    private uint _sentAt, _overAt;

    public int Count => _points.Count;

    /// <summary>With what was flown of it already, also behind its end: until the player begins another one or leaves the sector. What is saved is this.</summary>
    internal IReadOnlyList<uint> Whole => _flown.Count == 0 ? _points : [.. _flown, .. _points];
    internal int WholeCount => _flown.Count + _points.Count;

    /// <summary>The gate, station or planet where the ship was when the first point was chosen, or when it set off; null: it was out in the sector.</summary>
    internal EnbRoutePoint? Start { get; private set; }
    internal IReadOnlyList<uint> Points => _points;
    public bool Has(uint id) => _points.Contains(id);

    /// <summary>It was sent, and the warp is not over.</summary>
    public bool IsFlying => _sent > 0;

    private bool Warps => client.GetShipObject() is { } ship && ship.AuxDataTree != null && ((EnbShipAuxData*)ship.AuxDataTree)->PrivateWarpState is { Property.State: not 0, Value: 1 or 2 };
    private bool MayPlan => client.Mode == 0 && !client.IsLoading && !client.IsInAvatarPresentation && (client.OwnPilot as IEnbAutopilot)?.IsOn != true;

    // A point that the client itself puts on a way (007B8210).
    private static bool IsPoint(EnbClientGameObject obj) => EnbNavigationData.FindOrCreate(obj.Address, false) is var data && data != null && data->Value10 == 1;

    /// <summary>A click with Ctrl on that thing of the map: it is the next one, or the last one goes again. What is no point for a way can only be the end of it. Nothing while it is flown: what the server has does not change.</summary>
    public void Click(EnbClientGameObject thing)
    {
        uint id = thing.ObjectId;
        if (!MayPlan || IsFlying || id == client.PlayerObjectId) return;
        if (_points.Count == 0 && (_isOver || _flown.Count == 0)) Begin();
        if (_points.Count > 0 && _points[^1] == id) _points.RemoveAt(_points.Count - 1);
        else if (_points.Count < Most && (_points.Count == 0 || client.FindClientObjectByObjectId(_points[^1]) is { } last && IsPoint(last))) _points.Add(id);
        else return;
        _kept = null;
        Changed();
        EnbRslSoundSystem.LoadAudioResource("TextClick01.wav"u8, 2);
        // How far it is and how long it takes is said of the end.
        if (_points.Count > 0 && client.FindClientObjectByObjectId(_points[^1]) is { } end) client.Targeting12A4?.Select(end);
    }

    private void Begin()
    {
        _isOver = false;
        _flown.Clear();
        Start = FindHere();
    }

    private EnbRoutePoint? FindHere() => new EnbNextSavedRoutes(client, new()).PointOfHere();

    /// <summary>A saved route takes the place of the one that is planned. False: nothing can be planned now.</summary>
    public bool Put(IReadOnlyList<uint> ids, Guid route)
    {
        if (!CanPut || ids.Count == 0) return false;
        ForgetFlown();
        (_kept, _isOver) = (route, false);
        _points.Clear();
        for (int i = 0; i < ids.Count && i < Most; i++) _points.Add(ids[i]);
        Changed();
        if (client.FindClientObjectByObjectId(_points[^1]) is { } end) client.Targeting12A4?.Select(end);
        return true;
    }

    /// <summary>What is still to fly goes. What was flown can still be saved.</summary>
    public void Clear()
    {
        _sent = 0;
        _isOver = true;
        if (IsKept) ForgetFlown();
        if (_points.Count == 0) return;
        _points.Clear();
        Changed();
    }

    private void Forget()
    {
        Clear();
        ForgetFlown();
    }

    private void ForgetFlown()
    {
        _flown.Clear();
        Start = null;
    }

    /// <summary>That saved route is gone.</summary>
    internal void Lose(Guid route)
    {
        if (_kept == route) _kept = null;
    }

    /// <summary>It has been saved: it is not offered for that again when it has been flown.</summary>
    internal void Keep(Guid route)
    {
        _kept = route;
        if (_points.Count == 0) ForgetFlown();
    }

    private void Changed()
    {
        Way.Clear();
        foreach (uint id in _points) Way.List.Ids.Append(id);
        if (_points.Count == 0 && MayPlan) (client.MainView1354?.Radar80 as EnbRadarSystem)?.ShowWayToTarget();
    }

    /// <summary>The button of the warp was pressed: the way is this one. False: there is none, or the player has another point as his target since, which ends it. An enemy as the target does not: after a fight it goes on.</summary>
    public bool GiveTo(EnbNavigationRoute warp, EnbClientGameObject? target, bool byButton)
    {
        _given = false;
        if (!byButton || _points.Count == 0 || !MayPlan) return false;
        if (!IsFlying && target != null && !Has(target.ObjectId) && EnbNavigationData.FindOrCreate(target.Address, false) != null)
        {
            Clear();
            return false;
        }

        if (!IsFlying) Tidy();
        if (_points.Count == 0) return false;
        warp.Clear();
        foreach (uint id in _points) warp.List.Ids.Append(id);
        return _given = true;
    }

    // What is not there any more goes, and of two that then stand side by side one.
    private void Tidy()
    {
        int before = _points.Count;
        for (int i = _points.Count - 1; i >= 0; i--)
            if (client.FindClientObjectByObjectId(_points[i]) is null || i + 1 < _points.Count && _points[i] == _points[i + 1]) _points.RemoveAt(i);
        if (_points.Count != before) Changed();
    }

    /// <summary>The server is asked for a warp. In flight that ends it, whatever the list says.</summary>
    internal void Sent()
    {
        if (IsFlying && _flew)
        {
            _stopped = true;
            return;
        }

        if (!_given) return;
        _given = false;
        (_sent, _at, _flew, _stopped, _sentAt, _overAt) = (_points.Count, 0, false, false, client.FrameTime, 0);
        if (_flown.Count == 0) Start ??= FindHere();
        Log?.Invoke($"Warp route: {_sent} points sent");
    }

    /// <summary>The server says which one of the list the ship heads for now, counted from 0; none: the warp is over, at its end or before.</summary>
    internal void Passed(uint index)
    {
        if (!IsFlying) return;
        Log?.Invoke($"Warp route: place {(int)index} of {_sent}");
        if (index >= (uint)_sent) End(!_stopped && _at == _sent - 1);
        else if ((int)index > _at)
        {
            int flown = Math.Min((int)index - _at, _points.Count);
            _flown.AddRange(_points[..flown]);
            _points.RemoveRange(0, flown);
            _at = (int)index;
            Changed();
        }
    }

    private void End(bool arrived)
    {
        _sent = 0;
        if (!arrived) return;
        _isOver = true;
        _flown.AddRange(_points);
        if (IsKept) ForgetFlown();
        _points.Clear();
        Changed();
    }

    /// <summary>Once a frame.</summary>
    internal void Step()
    {
        if (_points.Count == 0 && _flown.Count == 0) return;
        if (!MayPlan)
        {
            if (client.Mode != 0 || client.IsLoading || client.IsInAvatarPresentation) Forget();
            else Clear();
            return;
        }

        if (!IsFlying) return;
        if (Warps) (_flew, _overAt) = (true, 0);
        else if (!_flew)
        {
            if (client.FrameTime - _sentAt > StartTime) End(false);
        }
        else if (_overAt == 0) _overAt = Math.Max(1, client.FrameTime);
        else if (client.FrameTime - _overAt > EndTime) End(false); // it fell out of it, and nobody said so
    }

    internal void Leave()
    {
        Forget();
        Way.Destroy();
    }
}
