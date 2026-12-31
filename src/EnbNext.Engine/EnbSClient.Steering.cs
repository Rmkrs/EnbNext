using EnbNext.Net7.Retail;

namespace EnbNext.Engine;

// How the player steers the ship: each does something only while the ship has the state of a ship that the player flies (kind 4).
public unsafe partial class EnbSClient
{
    // 00AE7850, a double
    private const double NoSteering = 9.999999747378752E-5;

    private EnbClientGameObject? FindSteered()
        => GetPlayerObject() is { } ship && ship.PositionState != null && ship.PositionState->Vt->Kind(ship.PositionState) == 4 ? ship : null;

    private void Steer(float* yaw, float* pitch, int* direction, bool fast)
    {
        if (FindSteered() is { } ship) EnbLocalPlayerPositionState.Steer(ship.PositionState, this, ship.AuxDataTree, FrameTime, yaw, pitch, direction, fast);
    }

    private void LetGo(bool stopTurn, bool levelOut)
    {
        if (FindSteered() is { } ship) EnbLocalPlayerPositionState.LetGo(ship.PositionState, this, ship.AuxDataTree, FrameTime, stopTurn, levelOut);
    }

    /// <summary>SetHorizontalSteeringInput 00745B90: to the side, -1 to 1; next to nothing, or no number, ends the turn.</summary>
    public void SteerSideways(float part)
    {
        if (Math.Abs(part) >= NoSteering) Steer(&part, null, null, false);
        else LetGo(true, false);
    }

    /// <summary>SetVerticalSteeringInput 00745C70: up and down; next to nothing levels the ship.</summary>
    public void SteerUpwards(float part)
    {
        if (Math.Abs(part) >= NoSteering) Steer(null, &part, null, false);
        else LetGo(false, true);
    }

    /// <summary>00745D50: both at once, whatever they are.</summary>
    public void Steer(float sideways, float upwards) => Steer(&sideways, &upwards, null, false);

    /// <summary>00745DD0: the ship ends its turn and levels.</summary>
    public void StopSteering() => LetGo(true, true);

    /// <summary>SetAvatarThrustDirection 00745E40: 1 forwards, -1 backwards, 0 stops; <paramref name="fast"/> takes a speed no ship has.</summary>
    public void SetThrust(int direction, bool fast) => Steer(null, null, &direction, fast);
}
