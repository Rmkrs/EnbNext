namespace EnbNext.Engine;

/// <summary>Another client of the player's own in the group, for a route: whether The Red Dragon lets it into Smuggler's Run, its levels of the two skills, whether it goes through the leader's wormholes, whether it is in this sector or on the way with this one: only then its wormholes are a way from here, and whether it can mine.</summary>
public readonly record struct EnbNextCrewMember(string Name, bool SmugglersRun, int Create, int Extended, bool Follows, bool IsHere = true, bool Mines = false);

/// <summary>The player's own other clients in the group, as the routes and the autopilot see them. Other players in the group are none of them.</summary>
public interface IEnbNextCrew
{
    int Count { get; }
    EnbNextCrewMember this[int place] { get; }
    /// <summary>This client leads the group.</summary>
    bool Leads { get; }
    /// <summary>The autopilot waits here for the others.</summary>
    bool Waits { get; }
    /// <summary>One who flies along in the formation here and says that his ship has less energy than a warp needs; null: none.</summary>
    string? ShortOfEnergy => null;
    /// <summary>Opens the wormhole, here or where the one plays who can, and takes the others along; false: it cannot be.</summary>
    bool Open(EnbRouteWormhole hole, EnbNextWormholes wormholes);
}
