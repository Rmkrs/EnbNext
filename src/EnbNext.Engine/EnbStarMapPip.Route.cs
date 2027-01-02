using System.Numerics;

namespace EnbNext.Engine;

// Not in the original client: the way of the warp that the player puts together (EnbNextWarpRoute), on both maps of the sector.
public sealed unsafe partial class EnbStarMapPip
{
    /// <summary>Its line and its numbers; the client's own ways are green and red.</summary>
    internal static readonly Vector3 RouteColour = new(.8f, .5f, 1f);

    private EnbStarMapRouteLine? _warpRoute;
    private int _routeShown = -1;

    /// <summary>For the tests: its line; none before there was one.</summary>
    internal EnbStarMapRouteLine? OwnRouteLine => _warpRoute;

    // With Ctrl: a point more or the last one less. Without it the way ends, and the click is the map's. A marker under the mouse is before both, for the mouse is then on no thing of the map.
    private bool TakesRouteClick()
    {
        if (_client34.OwnWarpRoute is not { } way || _client34.OwnMarks?.IsAdding == true || (_client34.MainView1354?.Radar80 as EnbRadarSystem)?.FindOnMap() is not { } thing) return false;
        if (EnbInputHandlers.KeyboardQuery(0x11, 0))
        {
            way.Click(thing);
            return true;
        }

        if (thing.ObjectId != _client34.PlayerObjectId) way.Clear();
        return false;
    }

    // With Ctrl and the right button: a nav or a marker to avoid, or not any more. Without Ctrl the click is the map's, which has its middle there then.
    private bool TakesAvoidClick()
        => _client34.OwnWarpPlan is { } plan && _client34.OwnMarks?.IsAdding != true && EnbInputHandlers.KeyboardQuery(0x11, 0)
            && (_client34.OwnMarks?.ToggleAvoided() == true || (_client34.MainView1354?.Radar80 as EnbRadarSystem)?.FindOnMap() is { } thing && plan.Toggle(thing));

    /// <summary>Not in the original client: the wheel with Ctrl over something avoided gives it another size. False: the wheel is the map's.</summary>
    internal bool TakesSize(int by)
        => HasBounds50 && EnbInputHandlers.KeyboardQuery(0x11, 0)
            && (_client34.OwnMarks?.Resize(by * EnbWarpPlanner.Step) == true || (_client34.MainView1354?.Radar80 as EnbRadarSystem)?.FindOnMap() is { } thing && _client34.OwnWarpPlan?.Resize(thing, by * EnbWarpPlanner.Step) == true);

    // In End, when the icons have their places.
    private void DrawRoute()
    {
        var way = _client34.OwnWarpRoute?.Way;
        bool there = way is not null && way.List.Ids.Count > 0;
        if (there)
            foreach (uint id in way!.List.Ids.Entries)
                there &= _client34.FindClientObjectByObjectId(id) is { } obj && EnbStarMapObjectPresentation.FindOrCreate(obj, false) is not null;
        if (!there)
        {
            if (_routeShown >= 0) _warpRoute!.Clear();
            _routeShown = -1;
            return;
        }

        _warpRoute ??= new EnbStarMapRouteLine(_client34, 0.75f, 1, RouteColour, 0.8f);
        if (_routeShown != way!.Version1C)
        {
            _routeShown = way.Version1C;
            _warpRoute.Set(_client34.GetPlayerObject(), ref way.List, Scene08!, true);
        }

        _warpRoute.Update(0);
    }

    private void DropRoute()
    {
        _warpRoute?.Destroy();
        _warpRoute = null;
        _routeShown = -1;
    }
}
