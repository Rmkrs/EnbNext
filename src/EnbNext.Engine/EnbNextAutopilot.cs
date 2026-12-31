using System.Numerics;
using EnbNext.Net7.Retail;

namespace EnbNext.Engine;

/// <summary>What flies the ship for the player (<see cref="EnbSClient.OwnPilot"/>): it hears when the player takes the ship himself, and what the server says.</summary>
public interface IEnbOwnPilot
{
    /// <summary>The player pressed the button of the warp, or its key. True: it was for the pilot of the group, and this client sends nothing of its own.</summary>
    bool WarpPressed();
    /// <summary>The player pressed the key "Stop". True: it was for the pilot, who ends the warp too.</summary>
    bool StopPressed();
    /// <summary>A line of the server for the chat (0x1D), before the chat has it.</summary>
    void ServerSaid(int kind, ReadOnlySpan<byte> text);
}

/// <summary>A pilot that the player starts and stops with a button.</summary>
public interface IEnbAutopilot : IEnbOwnPilot
{
    /// <summary>The player's option for it.</summary>
    bool IsAllowed { get; }
    bool IsOn { get; }
    bool CanStart { get; }
    bool Start();
    void Stop();
}

// What Next's own pilot does with the ship: each is what the player does with a button of the cockpit or of the scanner.
public unsafe partial class EnbSClient
{
    /// <summary>Null: nobody flies but the player.</summary>
    public IEnbOwnPilot? OwnPilot { get; set; }

    private EnbVerbWindow? VerbsOfTarget => (MainView1354?.Interface1D0 as IEnbSClientCockpit)?.ScannerD4?.Verbs19C;

    /// <summary>The server lets the player do this with that object, which is the target: the scanner has its button, and it is on.</summary>
    public virtual bool CanUseVerb(uint target, uint verb)
    {
        if (VerbsOfTarget is not { } window || window.Target88?.ObjectId != target) return false;
        foreach (var button in window.Buttons)
            if (button.Verb64 == verb) return true;
        return false;
    }

    /// <summary>The button of that kind of verb for that object, while it is the target; in the lower half stands why the server has it off, 0: it is on. Null: there is none.</summary>
    public virtual uint? FindVerb(uint target, uint kind)
    {
        if (VerbsOfTarget is not { } window || window.Target88?.ObjectId != target) return null;
        foreach (var button in window.Buttons)
            if ((button.Verb64 & EnbVerbs.KindMask) == kind) return button.Verb64;
        return null;
    }

    /// <summary>The corpse whose hold is open; 0: none.</summary>
    public virtual uint OpenHulk => (MainView1354?.Interface1D0 as EnbCockpitWindow)?.CurrentHulkF8?.ObjectId ?? 0;

    /// <summary>The press on the button that closes it.</summary>
    public virtual void CloseHulk()
    {
        if (OpenHulk != 0) ((EnbCockpitWindow)MainView1354!.Interface1D0!).LootTarget();
    }

    /// <summary>The press on that button of the scanner.</summary>
    public virtual bool UseVerb(uint verb) => VerbsOfTarget?.OnAction((int)verb) == true;

    /// <summary>The press on the button of the warp, in space: the way to the target is made, and off it goes. Null: the server has not named the target yet; false: there is no way.</summary>
    public virtual bool? StartWarp()
    {
        if (Mode != 0 || MainView1354 is not { Radar80: EnbRadarSystem radar } view) return false;
        if (!radar.PrepareWarp()) return null;
        if (radar.Warp40.List.Ids.Count == 0) return false;
        BeginWarp(view);
        return true;
    }

    /// <summary>The same press while the ship warps: the warp ends.</summary>
    public virtual void StopWarp()
    {
        if (Mode == 0 && MainView1354 is { } view) BeginWarp(view);
    }

    private void BeginWarp(EnbMainView view)
    {
        if (view.Interface1D0 is EnbCockpitWindow cockpit) cockpit.BeginWarp();
        else ((IEnbInterfaceClient)this).SendWarp();
    }
}

/// <summary>The autopilot (Next's own): it flies the player's own ship along the planned route (<see cref="EnbNextRoutes"/>), with what the player would press: the gate as the target, the warp, the gate; or it opens the wormhole of the route. One
/// step a frame, behind that of the routes. The next step waits for what the server says to the one before; it stops by itself when something does not go as it should, and as soon as the player takes the ship.</summary>
public sealed unsafe class EnbNextAutopilot : IEnbAutopilot
{
    private enum Phase { Off, Select, Selected, Warp, Gate, Wormhole }

    /// <summary>A wormhole that is not open after this time (milliseconds) does not come any more.</summary>
    public const uint WormholeTime = 60000;
    /// <summary>So long a new sector may take to show its gates.</summary>
    public const uint GateTime = 10000;
    /// <summary>After this time without a move of the ship the player is told; it waits on, for the server may still answer.</summary>
    public const uint StillTime = 20000;
    private const float Moved = 1f;

    private readonly EnbSClient _client;
    private readonly EnbNextRoutes _routes;

    /// <summary>The route it flies.</summary>
    public EnbNextRoutes Routes => _routes;
    private Phase _phase;
    private uint _destination, _sector, _gate, _since;
    private long _avatar;
    private Vector3 _place;
    private uint _stillSince;
    private bool _hasSaid, _waited;

    public EnbNextAutopilot(EnbSClient client, EnbNextRoutes routes) => (_client, _routes) = (client, routes);

    /// <summary>The player's option for it.</summary>
    public bool IsAllowed { get; set; }
    /// <summary>Opens the wormhole of the route; false: it cannot. Null: there is nobody who does.</summary>
    public Func<EnbRouteWormhole, bool>? OpenWormhole { get; set; }
    /// <summary>True: it waits (for the player's other clients, behind a wormhole).</summary>
    public Func<bool>? Waits { get; set; }

    /// <summary>The player pressed the button of the warp (false) or the key "Stop" (true) while this pilot is off. True: the group flies by the pilot of another client of his, which has been told.</summary>
    public Func<bool, bool>? PressedOnTheWay { get; set; }

    public bool IsOn => _phase != Phase.Off;
    /// <summary>It is about to leave the sector: the gate has the ship, or the wormhole is asked for.</summary>
    public bool IsLeaving => _phase is Phase.Gate or Phase.Wormhole;
    public bool IsInWarp => FindShip() is var ship && ship != null && InWarp(ship);

    /// <summary>Other clients of his fly along: then "Warp" ends the route as long as it is on, and not only during a warp.</summary>
    public Func<bool>? LeadsOthers { get; set; }

    private const string Pressed = "\"Warp\" was pressed.";

    /// <summary>The same press in another client of his that flies along: as if it had been here, the route ends, and the warp when there is one. False: there was nothing to end.</summary>
    public bool PressedByAnother(bool stop)
    {
        if (!IsOn || !stop && HasNoNextStep()) return false;
        Stop(stop ? "Manual engine stop" : "Manual warp stop", stop || IsInWarp ? null : Pressed);
        EndWarp();
        return true;
    }

    /// <summary>Why it stopped, for the player; null while it flies and before it did.</summary>
    public string? StopReason { get; private set; }

    // "PrivateWarpState" 38, "WarpAvailable" 40, "LockSpeed" 23, "MaxSpeed" 20, "IsIncapacitated" 28 of the ship.
    private EnbShipAuxData* FindShip() => _client.GetPlayerObject() is { } ship && ship.IsShip() ? (EnbShipAuxData*)ship.AuxDataTree : null;
    private static int WarpState(EnbShipAuxData* ship) => ship->PrivateWarpState.Property.State == 0 ? -1 : ship->PrivateWarpState.Value;
    private static bool IsOut(EnbShipAuxData* ship) => ship->IsIncapacitated.Property.State != 0 && ship->IsIncapacitated.Value != 0;
    private static bool InWarp(EnbShipAuxData* ship) => WarpState(ship) is 1 or 2;
    private bool CanWarp(EnbShipAuxData* ship)
        => !IsOut(ship) && _client.Mode == 0 && WarpState(ship) == 0 && ship->WarpAvailable is { Property.State: not 0, Value: 2 } && !(ship->LockSpeed.Property.State != 0 && ship->LockSpeed.Value != 0) &&
           ship->MaxSpeed.Property.State != 0 && ship->MaxSpeed.Value > 0f;

    /// <summary>There is a route, its first step is known, and the ship is free to fly it. On a planet and in a gas giant there is no warp to a gate, but a wormhole opens there too.</summary>
    public bool CanStart
        => !IsOn && IsAllowed && _routes.Destination is { } to && (_routes.Gate != null || _routes.NextWormhole != null) && _routes.Restriction.Length == 0 &&
           !_client.IsLoading && !_client.IsInAvatarPresentation && (_client.Mode == 0 || _client.Mode is 1 or 5 && _routes.NextWormhole != null) && _routes.CurrentSector() is { } here && here != to && FindShip() is var ship && ship != null && !InWarp(ship) && !IsOut(ship);

    public bool Start()
    {
        if (!CanStart) return false;
        (_destination, _gate, _sector, _avatar) = (_routes.Destination!.Value, _routes.Gate ?? 0, _routes.CurrentSector()!.Value, _client.AvatarId);
        StopReason = null;
        _waited = false;
        Go(Phase.Select);
        return true;
    }

    /// <summary>The player's button for it: a warp that it began ends too.</summary>
    public void Stop()
    {
        if (!IsOn) return;
        Stop("Autopilot button");
        EndWarp();
    }

    /// <param name="words">What the player is told of it; null: the words of that reason.</param>
    public void Stop(string reason, string? words = null)
    {
        if (!IsOn) return;
        words ??= WordsOf(reason);
        _phase = Phase.Off;
        StopReason = reason;
        if (words.Length > 0) _client.SayPlain(0x13, "Autopilot stopped: " + words);
    }

    // It never stops without a word, except when the player pressed its own button, when it has arrived, and when the session is over.
    private string WordsOf(string reason) => reason switch
    {
        "Autopilot button" or "Destination reached" or "Session ended" => "",
        "Manual warp stop" => "the warp was stopped.",
        "Manual engine stop" => "the ship was stopped.",
        "Route or character changed" => !IsAllowed ? "it is switched off in the options." : _routes.Restriction.Length > 0 ? _routes.Restriction : "the route was changed.",
        "Flight unavailable" => _client.IsInAvatarPresentation ? "you are in a station." : "your ship is disabled.",
        "Ship unavailable" => "your ship is not there.",
        "The wormhole did not open" => "the wormhole did not open.",
        "Wormhole unavailable" => "nobody here can open the wormhole.",
        "Gate not recognised" => "the gate was not found.",
        "Warp interrupted" => "the warp was interrupted.",
        "Warp route unavailable" => "there is no way to the gate.",
        "Command refused" => _phase == Phase.Wormhole ? "the wormhole cannot be opened now." : "the gate cannot be used now.",
        _ => reason, // what the server said
    };

    private void EndWarp()
    {
        if (!_client.IsLoading && FindShip() is var ship && ship != null && InWarp(ship)) _client.StopWarp();
    }

    // It is on and has nothing to do any more: the press is the player's, and the route ends with it.
    private bool HasNoNextStep()
    {
        if (IsInWarp || _routes.NextSector != null && _routes.CurrentSector() != _destination) return false;
        Stop("Destination reached");
        return true;
    }

    bool IEnbOwnPilot.WarpPressed()
    {
        if (!IsOn) return PressedOnTheWay?.Invoke(false) == true;
        if (IsInWarp)
        {
            Stop("Manual warp stop");
            return false; // the button ends the warp
        }
        if (LeadsOthers?.Invoke() != true || HasNoNextStep()) return false;
        Stop("Manual warp stop", Pressed);
        return true;
    }

    bool IEnbOwnPilot.StopPressed()
    {
        if (!IsOn) return PressedOnTheWay?.Invoke(true) == true;
        bool warps = IsInWarp;
        Stop("Manual engine stop");
        EndWarp();
        return warps;
    }

    // 17 and 19 are errors of the game and of the system, 18 and 21 what an older server said and a warning. During the warp the server warns of much that does not concern it.
    void IEnbOwnPilot.ServerSaid(int kind, ReadOnlySpan<byte> text)
    {
        if (_waited) return; // behind a jump, for the others: none of it is about a step of this pilot
        if (kind is 17 or 18 or 19 or 21 && _phase is Phase.Select or Phase.Selected or Phase.Gate or Phase.Wormhole) Stop(System.Text.Encoding.Latin1.GetString(text));
    }

    private void Go(Phase phase)
    {
        (_phase, _since) = (phase, _client.FrameTime);
        (_stillSince, _hasSaid) = (_since, false);
    }

    // The server neither moves the ship nor says why not (a gate that does nothing, a target that it never names). The earlier client's autopilot waits without a word.
    private void LookAtTheShip()
    {
        uint now = _client.FrameTime;
        Vector3 place = _place;
        if (_client.GetShipObject() is { } ship && ship.PositionState != null) ship.PositionState->Vt->GetPosition(ship.PositionState, &place, now);
        if (Vector3.DistanceSquared(place, _place) >= Moved * Moved)
        {
            (_place, _stillSince, _hasSaid) = (place, now, false);
            return;
        }
        if (_hasSaid || now - _stillSince < StillTime) return;
        _hasSaid = true;
        fixed (byte* text = "Autopilot: the ship has not moved for 20 seconds. The autopilot is still on and waits for the server.\0"u8) _client.AddChatMessage(0x13, text, false);
    }

    /// <summary>Once a frame, behind <see cref="EnbNextRoutes.Step"/>.</summary>
    public void Step()
    {
        if (!IsOn) return;
        if (_client.IsConnectionLost) { Stop("Session ended"); return; }
        if (!IsAllowed || _routes.Destination != _destination || _avatar != _client.AvatarId || _routes.Restriction.Length > 0) { Stop("Route or character changed"); return; }
        var ship = FindShip();
        if (_client.IsInAvatarPresentation || ship != null && IsOut(ship)) { Stop("Flight unavailable"); return; }
        // There the route is over, before anybody is waited for: from now on each press is the player's.
        if (!_client.IsLoading && _routes.CurrentSector() == _destination) { Stop("Destination reached"); return; }
        _waited = !_client.IsLoading && Waits?.Invoke() == true;
        if (_client.IsLoading || _waited)
        {
            _since = _phase == Phase.Select ? _client.FrameTime : _since;
            _stillSince = _client.FrameTime;
            return;
        }
        if (_routes.CurrentSector() is not { } here) return;
        if (here != _sector)
        {
            (_sector, _gate) = (here, 0);
            Go(Phase.Select);
        }
        if (_phase != Phase.Wormhole) LookAtTheShip(); // a wormhole has a time of its own
        if (_phase == Phase.Gate) return; // the server and the camera have the ship
        if (_phase == Phase.Wormhole)
        {
            if (_client.FrameTime - _since > WormholeTime) Stop("The wormhole did not open");
            return;
        }
        if (_routes.NextWormhole is { } hole)
        {
            Go(Phase.Wormhole);
            if (OpenWormhole is not { } open) Stop("Wormhole unavailable");
            else if (!open(hole)) Stop("Command refused");
            return;
        }
        if (_routes.Gate is not { } gate || _phase != Phase.Select && gate != _gate)
        {
            // The objects of a new sector come one by one.
            if (_phase != Phase.Select || _client.FrameTime - _since > GateTime) Stop("Gate not recognised");
            return;
        }
        _gate = gate;
        if (ship == null) { Stop("Ship unavailable"); return; }
        if (_phase == Phase.Select)
        {
            Go(Phase.Selected);
            Target();
            return;
        }
        if (_phase == Phase.Warp && WarpState(ship) is 4 or 5 or 6 or 7 or 9 or 10 or 11) { Stop("Warp interrupted"); return; }
        // During the warp the server takes the points of the way as targets; the gate again behind it.
        if (InWarp(ship)) return;
        if (_client.GetMainViewTarget()?.ObjectId != gate)
        {
            if (_phase == Phase.Warp && _client.Targeting12A4?.IsPending10 != true) Target(); // once, until the server has answered
            return;
        }
        if (_client.CanUseVerb(gate, EnbVerbs.Gate))
        {
            Go(Phase.Gate);
            if (!_client.UseVerb(EnbVerbs.Gate)) Stop("Command refused");
            return;
        }
        if (_phase != Phase.Selected || !CanWarp(ship)) return;
        switch (_client.StartWarp())
        {
            case true: Go(Phase.Warp); break;
            case false: Stop("Warp route unavailable"); break;
        }
    }

    private void Target()
    {
        if (_client.Targeting12A4 is null || _client.FindClientObjectByObjectId(_gate) is not { } gate) Stop("Command refused");
        else _client.SelectQuietly(gate);
    }
}
