namespace EnbNext.Engine;

/// <summary>Hears what the player does himself with his ship (<see cref="EnbSClient.OwnDeeds"/>), for his other clients that follow. What Next does for him, the autopilot or a leader's client, is none of his deeds.</summary>
public interface IEnbOwnDeeds
{
    /// <summary>He asked for another target; 0: for none.</summary>
    void Targeted(uint target);
    /// <summary>He fired all weapons.</summary>
    void FiredAll();
    /// <summary>He pressed that button of the scanner for this target, and nothing went out yet. True: it is held back, and pressed again later (<see cref="EnbSClient.UseVerbQuietly"/>).</summary>
    bool Holds(uint target, uint verb);
    /// <summary>He steers the ship, or sets its speed.</summary>
    void Steered() { }
    /// <summary>He goes to his ship and leaves the station.</summary>
    void Launched();
}

public unsafe partial class EnbSClient
{
    internal const int FireAllAction = 9;

    /// <summary>Null: nobody follows.</summary>
    public IEnbOwnDeeds? OwnDeeds { get; set; }

    private bool _quiet;
    internal IEnbOwnDeeds? PlayersDeeds => _quiet ? null : OwnDeeds;

    /// <summary>That object as the target, null for none, and nobody hears of it.</summary>
    public void SelectQuietly(EnbClientGameObject? obj)
    {
        if (Targeting12A4 is not { } targeting) return;
        _quiet = true;
        try { targeting.Select(obj); }
        finally { _quiet = false; }
    }

    /// <summary><see cref="UseVerb"/>, and nobody hears of it.</summary>
    public bool UseVerbQuietly(uint verb)
    {
        _quiet = true;
        try { return UseVerb(verb); }
        finally { _quiet = false; }
    }

    /// <summary>To the ship, as a click on it, and nobody hears of it. False: he is not in the hangar, or something else has him.</summary>
    public bool LaunchQuietly()
    {
        if (CockpitView135C is not EnbStationView { Shown60: EnbStationRoom { RoomAC: 0 } room }) return false;
        _quiet = true;
        try { return room.OnAction(EnbStationRoom.ActionShip); }
        finally { _quiet = false; }
    }

    /// <summary>All weapons, as the key does it (0059DB10), and nobody hears of it.</summary>
    public void FireAllQuietly()
    {
        _quiet = true;
        try { ((IEnbInterfaceClient)this).SendPlayerAction(FireAllAction, PlayerObjectId, 0); }
        finally { _quiet = false; }
    }
}
