using EnbNext.Presentation;

namespace EnbNext.App;

/// <summary>The player's own clients in a station, each part an option that is off at first: they launch with the leader, walk behind him, and stand where he does when they arrive.</summary>
internal sealed partial class NextMultibox
{
    /// <summary>So long after he has docked the place he led to or was led to counts (milliseconds).</summary>
    public const uint DrawHolds = 120_000;

    private (double Draw, uint At)? _draw;
    private MultiboxStationPose? _pose;
    private MultiboxStationSpawn? _spawn;

    void IEnbOwnDeeds.Launched()
    {
        if (Bus is not { } bus || !Options.Enabled || StationContext is not { } station) return;
        EnbMultiboxInput? input = null;
        foreach (var peer in bus.Peers)
        {
            if (!peer.Follows("launch") || peer.Server != Pilot.Server || peer.ContextFor("launch")?.Sector != station.Sector || !peer.GroupMembers.Contains(station.Avatar) || !CanLead(station, peer.Avatar)) continue;
            if (_telling.Count >= MostWaiting) return;
            _telling.Enqueue((input ??= new(Guid.NewGuid(), "launch", station.Sector, station), peer));
        }
    }

    // Where he stands and which place he got, as last told while nothing of it is another.
    private void LookAtStation()
    {
        var walk = _play?.Walk;
        if (walk?.Place is not { } p) _pose = null;
        else if (_pose is not { } was || (was.Starbase, was.Room, was.X, was.Y, was.Z, was.Run) != (p.Station, (uint)p.Room, p.Place.X, p.Place.Y, p.Place.Z, p.Runs)) _pose = new(p.Station, (uint)p.Room, p.Place.X, p.Place.Y, p.Place.Z, p.Runs);
        if (walk?.Spawn is not { } s) _spawn = null;
        else if (_spawn is not { } had || (had.Starbase, had.Index, had.Max) != (s.Station, s.Index, s.Last)) _spawn = new(s.Station, s.Index, s.Last);
        if (walk is null) return;
        walk.FollowDistance = Options.StationFollowDistance;
        walk.Leader = Options.FollowLeaderStation && StationContext is { } station && FindLeader()?.StationPose is { } pose && pose.Starbase == station.Sector ? (pose.Starbase, (int)pose.Room, new(pose.X, pose.Y, pose.Z), pose.Run) : null;
    }

    private MultiboxState? FindLeader()
    {
        if (!client.IsGroupLeader())
            foreach (var peer in _own) if (peer.Leader) return peer;
        return null;
    }

    private EnbMultiboxInput WithDraw(EnbMultiboxInput dock)
    {
        dock = dock with { SpawnDraw = Math.Max(double.Epsilon, Random.Shared.NextDouble()) };
        _draw = (dock.SpawnDraw, client.FrameTime);
        return dock;
    }

    private void TakeDraw(EnbMultiboxInput dock)
    {
        if (Options.SharedStationSpawn && dock.SpawnDraw is > 0 and < 1) _draw = (dock.SpawnDraw, client.FrameTime);
    }

    // The dock that he led or followed says which; else the leader's place, when he is there already.
    private int? FindSharedSpawn(uint station, int last)
    {
        var draw = _draw;
        _draw = null;
        if (draw is { } it && client.FrameTime - it.At < DrawHolds) return Math.Min(last, (int)(it.Draw * (last + 1)));
        return Options.Enabled && Options.SharedStationSpawn && FindLeader()?.StationSpawn is { } his && his.Starbase == station && his.Max == last ? his.Index : null;
    }

    private void StopStation()
    {
        if (_play?.Walk is { } walk) walk.Leader = null;
        (_pose, _spawn, _draw) = (null, null, null);
    }
}
