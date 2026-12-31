using System.Numerics;
using EnbNext.Rendering;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>One way of the camera (camctrl_*; base vtable 00B04B40, seven slots). The manager has one of each kind from the start on.</summary>
public abstract unsafe class EnbCameraController(EnbCameraManager manager)
{
    /// <summary>0079B6B0 (00B053D0): every ship is that large for the cameras.</summary>
    protected const float ShipRadius = 75f;

    private uint _flags;                // +8: what it was told, a bit for each.

    /// <summary>+4</summary>
    protected readonly EnbSClient Client = manager.Client;

    /// <summary>The sclient's +0x12A8, where retail asks for it.</summary>
    protected readonly EnbCameraManager Manager = manager;

    /// <summary>vt+4: it is on from now.</summary>
    public virtual void Start() { }

    /// <summary>vt+8: the place and the turn, how the manager takes them (0 not at all, 1 after them, 2 at once), and the object from which nothing may hide the camera.</summary>
    public abstract void Update(ref Vector3 place, ref Quaternion turn, ref int mode, ref uint seen);

    /// <summary>vt+0xC</summary>
    public virtual void Stop() { }

    /// <summary>vt+0x10 007923E0</summary>
    public void Tell(int flag) => _flags |= 1u << flag;

    /// <summary>vt+0x14: the engine of the player's ship runs for it.</summary>
    public virtual bool RunsEngine => false;

    /// <summary>vt+0x18 00792430</summary>
    protected void Forget(int flag) => _flags &= ~(1u << flag);

    protected bool IsTold(int flag) => (_flags >> flag & 1) != 0;

    /// <summary>+0x10BC less a time: how long ago, without a sign.</summary>
    protected uint Since(uint time) => unchecked(Client.FrameTime - time);

    /// <summary>00793A9D and the like: the effect of a landing on the player's ship, with an id of the client's own.</summary>
    protected uint StartEffect(int definition, uint duration, uint file, int noEffectLine, int noSourceLine)
    {
        uint id = Client.TakeOwnEffectId();
        ReadOnlySpan<float> offset = stackalloc float[3];
        var effect = EnbEffectFactory.CreateEffectFromDefinition(definition, id, duration, Client.FrameTime, Client, 1f, offset, 1f, -1, false);
        if (effect is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8B748, file, noEffectLine);
            return id;
        }

        if (effect.Slot10() is { } onSource) onSource.SetSourceObjectId(Client.PlayerObjectId);
        else EnbRetailReport.ReportAssertionFailure(0x00B6E944, file, noSourceLine);
        Client.AddEffect(effect);
        return id;
    }

    /// <summary>007926E1 and the like: a ship that a camera has flown goes on as before.</summary>
    protected static void TakeBackState(EnbClientGameObject ship)
    {
        var state = ship.PositionState;
        if (state == null || !state->Vt->KeepsPrevious(state)) return;
        ship.PositionState = state->Vt->GetPrevious(state);
        EnbPositionState.Delete(state);
    }
}

/// <summary>State 0: it waits where it is, for the ship or for the rest of a change of sector (0x14 bytes, vtable 00B05318, 00798AE0). Behind 15 seconds with a ship it goes on by itself.</summary>
public sealed class EnbCameraWait(EnbCameraManager manager) : EnbCameraController(manager)
{
    private const uint Longest = 15000;

    private uint _start;                // +0xC
    private bool _hasShip, _atOnce;     // +0x10, +0x11

    /// <summary>vt+4 00798B60</summary>
    public override void Start()
    {
        _start = Client.FrameTime;
        (_hasShip, _atOnce) = (Client.GetPlayerObject() is not null, IsTold(0));
        Forget(0);
    }

    /// <summary>vt+8 00798BA0</summary>
    public override void Update(ref Vector3 place, ref Quaternion turn, ref int mode, ref uint seen)
    {
        if (!_atOnce && IsTold(0)) Start();
        mode = 0;
        bool ship = Client.GetPlayerObject() is not null;
        if (_hasShip)
        {
            if (!ship) _hasShip = false;
            else if (Since(_start) > Longest || _atOnce) Manager.QueueEvent(22);
        }
        else if (ship)
        {
            if (_atOnce) Manager.QueueEvent(22);
            else (_hasShip, _start) = (true, Client.FrameTime);
        }
    }
}

/// <summary>State 1: behind the ship (0x10 bytes, vtable 00B04DF8, 00794510). The camera is the manager's <see cref="EnbCameraManager.Chase"/>.</summary>
public sealed class EnbCameraFollow(EnbCameraManager manager) : EnbCameraController(manager)
{
    private bool _isFresh = true;       // +0xC

    /// <summary>vt+4 00794590</summary>
    public override void Start()
    {
        var chase = Manager.Chase;
        chase.SetObject(Client.PlayerObjectId);
        chase.Start();
        _isFresh = true;
    }

    /// <summary>vt+8 007945E0: the first time, and from the bridge always, it is there at once.</summary>
    public override void Update(ref Vector3 place, ref Quaternion turn, ref int mode, ref uint seen)
    {
        Manager.Chase.Compute(ref place, ref turn);
        if (!_isFresh && Client.ViewMode117C != 0) mode = 1;
        else (mode, _isFresh) = (2, false);
        seen = Client.PlayerObjectId;
    }

    /// <summary>vt+0xC 00794670</summary>
    public override void Stop() => Manager.Chase.Stop();
}

/// <summary>The manager of the cameras (camera_manager.cpp, sclient +0x12A8, 0x4C bytes, constructor 00798D20, destructor 00799220): once a frame it takes one event, changes its state by it, asks the
/// controller of the state for a place, comes after it, and puts the camera of the main view there. Made once with the client, so a managed object.</summary>
public sealed class EnbCameraManager : IEnbSClientCamera
{
    /// <summary>The states: the number of the controller in +0x10.</summary>
    public enum State
    {
        Wait, Follow, Warp, Gate, EnterSector, Land, Dock, PlanetLand, Tractor, TakeOff, Emote, Rescue
    }

    private const uint File = 0x00B9E5C0, NoIdText = 0x00B9E5F8, NoMainViewText = 0x00B9E60C, NoCameraText = 0x00B9E604, SameStateText = 0x00B9E634;
    private const int Count = 12;
    private const float SeenBehind = 5625f, NearRoutePoint = 15000f;     // 00B053C8, 00B053CC

    // In the order of 00799E40.
    private static ReadOnlySpan<byte> Order => [0, 1, 2, 3, 4, 5, 6, 24, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 22, 20, 21, 23, 25];

    private readonly EnbCameraController?[] _controllers = new EnbCameraController?[Count];      // +0xC
    private uint _events;               // +8
    private Vector3 _place;             // +0x2C
    private Quaternion _turn = Quaternion.Identity;     // +0x38

    /// <summary>00798D20. It waits, and goes to the ship as soon as there is one.</summary>
    public EnbCameraManager(EnbSClient client)
    {
        Client = client;
        Chase = new EnbCameraChase(client);
        _controllers[(int)State.Wait] = new EnbCameraWait(this);
        _controllers[(int)State.Follow] = new EnbCameraFollow(this);
        _controllers[(int)State.Warp] = new EnbCameraWarp(this);
        _controllers[(int)State.Gate] = new EnbCameraGate(this);
        _controllers[(int)State.Land] = new EnbCameraLand(this);
        _controllers[(int)State.Dock] = new EnbCameraDock(this);
        _controllers[(int)State.PlanetLand] = new EnbCameraPlanetLand(this);
        _controllers[(int)State.Tractor] = new EnbCameraTractor(this);
        _controllers[(int)State.TakeOff] = new EnbCameraTakeOff(this);
        _controllers[(int)State.Emote] = new EnbCameraEmote(this);
        _controllers[(int)State.Rescue] = new EnbCameraRescue(this);
        _controllers[0]!.Tell(0);
        _controllers[0]!.Start();
    }

    /// <summary>+0: the sclient.</summary>
    public readonly EnbSClient Client;

    /// <summary>+4: the camera behind the ship. The player turns it.</summary>
    public readonly EnbCameraChase Chase;

    /// <summary>+0x1C</summary>
    public State Current { get; private set; }

    /// <summary>+0x2C: where the camera is.</summary>
    public Vector3 Place => _place;

    /// <summary>+0x38: how it is turned.</summary>
    public Quaternion Turn => _turn;

    /// <summary>+0x48, in radians.</summary>
    public float FieldOfView = MathF.PI / 2;

    /// <summary>+0x28: the player moves the camera, and it comes after him faster.</summary>
    public bool Moved28 { get; set; }

    /// <summary>0079B370, 0079B390</summary>
    public float Heading08 { get => Chase.Heading; set => Chase.Heading = value; }
    /// <summary>0079B3B0, 0079B3D0</summary>
    public float Distance0C { get => Chase.Distance; set => Chase.Distance = value; }
    /// <summary>0079B3F0, 0079B410</summary>
    public float Tilt10 { get => Chase.Tilt; set => Chase.Tilt = value; }

    /// <summary>00BDB1C0: the chance of the cameras.</summary>
    public EnbRetailCameraRandomSource Random { get; init; } = EnbRetailCameraRandomSource.Process;

    /// <summary>0079B670</summary>
    public bool Follows => Current == State.Follow;

    /// <summary>0079B690</summary>
    public bool RunsEngine => _controllers[(int)Current]!.RunsEngine;

    /// <summary>CameraControllerQueueEvent 0079B2B0: of 0, 1, 12 and 13 only the last one stays, and of 2, 3, 4 and 5 (the last not when it comes itself). The order in which they came is lost.</summary>
    public void QueueEvent(int cameraEvent)
    {
        if (cameraEvent is 0 or 1 or 12 or 13) _events &= ~0x3003u;
        else if (cameraEvent is 2 or 3 or 4) _events &= ~0x3Cu;
        _events |= 1u << cameraEvent;
    }

    // 0079B330: the event waits; it does no more.
    private int TakeEvent()
    {
        foreach (byte e in Order)
        {
            uint bit = 1u << e;
            if ((_events & bit) == 0) continue;
            _events &= ~bit;
            return e;
        }

        return -1;
    }

    /// <summary>CameraStateIsEnabledByOptions 0079B4F0: the player's options. The way into a sector (4) is never taken. A state that is not one: reported, and yes.</summary>
    public bool IsEnabled(int state)
    {
        switch (state)
        {
            case 0 or 1 or 10 or 11: return true;
            case 2: return Option("Camera_Warp"u8);
            case 3: return Option("Camera_Gate"u8);
            case 4: return false;
            case 5 or 7 or 9: return Option("Camera_Land"u8);
            case 6: return Option("Camera_Dock"u8);
            case 8: return Option("Camera_Loot"u8);
            default:
                EnbRetailReport.ReportAssertionFailure(0x00B6E944, File, 0x2A5);
                return true;
        }
    }

    private bool Option(ReadOnlySpan<byte> name) => Client.Options?.GetBoolean(name) ?? false;

    // 00799DA0(next, state): the state comes. The camera of the entry into a sector (camctrl_entersector.cpp, 00793520) is not there: its state is never
    // enabled. When any state comes after the one of the emote, the emote of the ship ends (0079DC90, 007E7700).
    private unsafe bool Try(ref int next, State state)
    {
        bool comes = Current != state && IsEnabled((int)state) && _controllers[(int)state] is not null;
        if (comes) next = (int)state;
        if (Current == State.Emote && next != -1 && Client.GetPlayerObject() is { } ship)
        {
            var emotes = EnbEmoteData.FindOrCreate(ship, false);
            if (emotes != null) emotes->Stop(ship);
        }

        return comes;
    }

    // Events 6, 8 and 10: the ship flies in before the client asks the server; while something attacks it, or when the option is off, it asks at once.
    private bool FliesIn(ref int next, State state)
    {
        if (Client.IsPlayerAttacked() || Current == state) return false;
        return Current == State.Wait || Try(ref next, state);
    }

    /// <summary>CameraSettingsControllerProcessAI 00799E40, once a frame.</summary>
    public void Process()
    {
        int next = -1;
        bool after = false;
        switch (TakeEvent())
        {
            case 0:
                if (!Try(ref next, State.EnterSector)) WaitAtOnce(ref next);
                break;
            case 1:
                Try(ref next, State.Wait);
                break;
            case 2:
                if (!IsRouteShort()) Try(ref next, State.Warp);
                break;
            case 3:
                if (Current == State.Warp) _controllers[(int)State.Warp]!.Tell(0);
                break;
            case 4:
                if (Current == State.Warp) _controllers[(int)State.Warp]!.Tell(1);
                break;
            case 5:
                if (Current == State.Warp) after = Follow(ref next);
                break;
            case 6:
                if (!FliesIn(ref next, State.Gate)) goto case 24;
                break;
            case 24:
                Try(ref next, State.Wait);
                AskForGate();
                break;
            case 7 or 14 or 19 or 22 or 25:
                Try(ref next, State.Follow);
                break;
            case 8:
                if (!FliesIn(ref next, State.Land)) goto case 9;
                break;
            case 9:
                Try(ref next, State.Wait);
                AskForLanding();
                break;
            case 10:
                if (!FliesIn(ref next, State.Dock)) goto case 11;
                if (next == (int)State.Dock) _controllers[next]!.Tell(0);
                break;
            case 11:
                Try(ref next, State.Wait);
                AskForDock();
                break;
            case 12:
                if (Try(ref next, State.Dock)) _controllers[next]!.Tell(1);
                else WaitAtOnce(ref next);
                break;
            case 13:
                if (!Try(ref next, State.PlanetLand)) WaitAtOnce(ref next);
                break;
            case 15:
                if (IsTractorSeen()) Try(ref next, State.Tractor);
                break;
            case 16:
                after = Follow(ref next);
                break;
            case 17:
                if (Current != State.Wait && !Try(ref next, State.TakeOff)) goto case 18;
                break;
            case 18:
                Try(ref next, State.Wait);
                AskForTakeOff();
                break;
            case 20:
                if (Current == State.Follow) Try(ref next, State.Emote);
                break;
            case 21:
                if (Current == State.Emote) after = Follow(ref next);
                break;
            case 23:
                Try(ref next, State.Rescue);
                break;
        }

        if (next != -1)
        {
            if (next == (int)Current)
            {
                EnbRetailReport.ReportFailIfTriggered(SameStateText, File, 0x1E9);
                return;
            }

            _controllers[(int)Current]!.Stop();
            Current = (State)next;
            _controllers[next]!.Start();
        }

        var place = _place;
        var turn = _turn;
        int mode = 2;
        uint seen = uint.MaxValue;
        _controllers[(int)Current]!.Update(ref place, ref turn, ref mode, ref seen);
        if (after) mode = 1;
        if (EnbRetailCameraSmoothing.IsDiscontinuity(_place, place)) mode = 2;
        if (!IsEnabled((int)State.Warp) && Client.GetPlayerObject() is { } ship && ship.IsInWarp()) mode = 2;
        if (mode == 1) (_place, _turn) = EnbRetailCameraSmoothing.Update(_place, _turn, place, turn, EnbCameraModule.Elapsed, Moved28);       // 00799610
        else if (mode == 2) (_place, _turn) = (place, turn);
        if (seen != uint.MaxValue) KeepSeen(seen);

        if (Client.MainView1354?.GetCamera() is not { } camera)
        {
            EnbRetailReport.ReportFailIfTriggered(NoCameraText, File, 0x217);
            return;
        }

        camera.SetTransform(Transform());
        camera.SetFieldOfView(FieldOfView, -1f);
    }

    // 008C2550(turn, place)
    private EnbMatrix3D Transform()
    {
        var m = EnbMatrix3D.FromQuaternion(_turn);
        (m.M14, m.M24, m.M34) = (_place.X, _place.Y, _place.Z);
        return m;
    }

    private void WaitAtOnce(ref int next)
    {
        Try(ref next, State.Wait);
        _controllers[0]!.Tell(0);
    }

    private bool Follow(ref int next)
    {
        Try(ref next, State.Follow);
        return true;
    }

    // 0079A00E: the last point of the warp is less than 15000 before the ship: no camera for so short a way.
    private bool IsRouteShort()
    {
        if (!Client.IsWarpAtLastPoint() || Client.GetWarpPoint() is not { } point || Client.GetPlayerObject() is not { } ship) return false;
        var d = Vector3.Subtract(point.GetPosition(), ship.GetPosition());
        float distance = MathF.Sqrt((d.Z * d.Z + d.Y * d.Y) + d.X * d.X);
        return distance - (point.Radius + 75f) < NearRoutePoint;
    }

    // 0079AADB: what the beam pulls is not so near that both are in the picture anyway.
    private bool IsTractorSeen()
    {
        if (Client.IsPlayerAttacked()) return false;
        if (Client.FindClientObjectByObjectId(Client.TractorTargetId13B4) is not { } target || Client.GetPlayerObject() is not { } ship) return false;
        var d = Vector3.Subtract(target.GetPosition(), ship.GetPosition());
        float near = target.Radius * target.Radius + SeenBehind;
        return near + near < (d.Z * d.Z + d.X * d.X) + d.Y * d.Y;
    }

    // 007992F0
    private void AskForDock()
    {
        if (Client.IsPlayerIncapacitated()) return;
        Client.LoadingView?.BeginWithoutNames();
        Ask(ref Client.DockTargetId13AC, 7, 0x6B);
    }

    // 007993E0
    private void AskForGate()
    {
        if (Client.IsPlayerIncapacitated()) return;
        Client.LoadingView?.BeginWithoutNames();
        Ask(ref Client.GateTargetId13BC, 0x13, 0x7B);
    }

    // 007994D0
    private void AskForLanding() => Ask(ref Client.LandingTargetId13B8, 8, 0x83);

    // 00799590
    private void AskForTakeOff() => ((IEnbInterfaceClient)Client).SendPlayerAction(0x1B, Client.PlayerObjectId, 0);

    private void Ask(ref uint id, int action, int line)
    {
        if (id == uint.MaxValue)
        {
            EnbRetailReport.ReportFailIfTriggered(NoIdText, File, line);
            return;
        }

        ((IEnbInterfaceClient)Client).SendPlayerAction(action, id, 0);
        id = uint.MaxValue;
    }

    /// <summary>007998B0: a box as large as the picture goes from the object to the camera; where it meets something the camera stays, but not nearer than the size of the object. With "Camera_Ship" every
    /// part of the scene counts.</summary>
    private void KeepSeen(uint id)
    {
        if (Client.FindClientObjectByObjectId(id) is not { } target) return;
        if (Client.MainView1354 is not { } view)
        {
            EnbRetailReport.ReportFailIfTriggered(NoMainViewText, File, 0xBC);
            return;
        }

        if (view.GetCamera() is not { } camera)
        {
            EnbRetailReport.ReportFailIfTriggered(NoCameraText, File, 0xBE);
            return;
        }

        camera.SetTransform(Transform());
        if (view.GetWorldScene() is not { } scene) return;
        camera.UpdateProjection();      // 00944E70
        var r = camera.Rotation;
        var end = new EnbOBBoxClass
        {
            M11 = r[0], M12 = r[1], M13 = r[2], M21 = r[3], M22 = r[4], M23 = r[5], M31 = r[6], M32 = r[7], M33 = r[8],
            Center = camera.NearCenter, Extent = new Vector3(camera.NearHalfWidth, camera.NearHalfHeight, camera.Near310),
        };
        var from = target.GetPosition();
        var way = Vector3.Subtract(_place, from);
        var start = end;
        start.Center = Vector3.Subtract(end.Center, way);
        var result = new EnbCastResultStruct { Fraction = 1f };
        scene.CollideSweptOBBox(in start, in end, way, ref result, target.RenderObject, Option("Camera_Ship"u8));
        if (!(result.Fraction < 1f)) return;

        camera.GetClipPlanes(out float near, out _);
        float distance = MathF.Sqrt((way.Z * way.Z + way.Y * way.Y) + way.X * way.X);
        float least = (target.Radius + near) / distance;
        if (least > 1f) least = 1f;
        float part = result.Fraction;
        if (part < least) part = least;
        from = target.GetPosition();
        _place = new Vector3(way.X * part + from.X, way.Y * part + from.Y, way.Z * part + from.Z);
    }

    /// <summary>007416FA: another listens to the camera behind the ship.</summary>
    public void Connect(object target, EnbSignalHandler<EnbCameraModuleEvent> handler) => EnbCameraModule.Signals.Connect(Chase.Key, target, handler);

    /// <summary>The end of that.</summary>
    public void Disconnect(object target, EnbSignalHandler<EnbCameraModuleEvent> handler) => EnbCameraModule.Signals.Disconnect(Chase.Key, target, handler);

    /// <summary>0074177D..007417DF: the camera is as the mode says; in mode 0, from the ship, its object is not seen.</summary>
    public void Take(in EnbCameraMode mode, bool fromShip)
    {
        (Chase.Heading, Chase.Distance, Chase.Tilt, Chase.ElevationOffset) = (mode.Heading, mode.Distance, mode.Tilt, mode.ElevationOffset);
        Chase.SetHides(fromShip);
        FieldOfView = mode.FieldOfView;
    }

    /// <summary>00743CD6..00743D0C: the other way: the camera as it is now becomes the mode.</summary>
    public void Give(ref EnbCameraMode mode) => (mode.Heading, mode.Distance, mode.Tilt, mode.ElevationOffset, mode.FieldOfView) = (Chase.Heading, Chase.Distance, Chase.Tilt, Chase.ElevationOffset, FieldOfView);

    /// <summary>0079B600: it is with a landing, a dock or a take off, and the player has no hand on the ship.</summary>
    public bool IsAway => Current is State.Land or State.Dock or State.PlanetLand or State.TakeOff;

    /// <summary>00799220</summary>
    public void Destroy() => Chase.Destroy();
}
