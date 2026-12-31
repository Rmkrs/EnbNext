using System.Globalization;
using System.Numerics;
using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>The local ship as one rendered frame presents it.</summary>
public readonly record struct EnbPresentedShip(uint Sector, Vector3 Position, Vector3 Forward);

/// <summary>Where the waypoint lies for the ship, in the steps the arrow shows: one picture for each two degrees of <see cref="Yaw"/> (counterclockwise; null: it is in another sector) and three of <see cref="Pitch"/> (against the ship's own tilt), the distance in tens and
/// the height in hundreds. Both clients' arrows have it (<see cref="EnbWaypointArrow"/>, <see cref="EnbOwnArrow"/>).</summary>
public readonly record struct EnbWaypointBearing(float? Yaw, float Pitch, double Distance, double Height)
{
    private const float YawStep = MathF.PI / 90, PitchStep = MathF.PI / 60;

    /// <summary>Nearer than this he has arrived.</summary>
    public const double Near = 1000;

    public static EnbWaypointBearing Of(EnbWaypoint waypoint, EnbPresentedShip ship)
    {
        if (ship.Sector != waypoint.Sector) return default;
        var delta = waypoint.Position - ship.Position;
        double distance = delta.Length(), height = delta.Z;
        var forward = ship.Forward.LengthSquared() > 1e-8f ? Vector3.Normalize(ship.Forward) : Vector3.UnitX;
        var flatForward = new Vector2(forward.X, forward.Y);
        var flatToward = new Vector2(delta.X, delta.Y);
        // Ships turn about the sector's Z axis and tilt within limits: bearing in the XY plane,
        // elevation relative to the ship's current tilt.
        float yaw = flatForward.LengthSquared() > 1e-8f && flatToward.LengthSquared() > 1e-8f
            ? MathF.Atan2(flatForward.X * flatToward.Y - flatForward.Y * flatToward.X, Vector2.Dot(flatForward, flatToward)) : 0;
        float pitch = Math.Clamp(MathF.Atan2(delta.Z, flatToward.Length()) - MathF.Asin(Math.Clamp(forward.Z, -1, 1)), -MathF.PI / 2, MathF.PI / 2);
        return new(MathF.Round(yaw / YawStep) * YawStep, MathF.Round(pitch / PitchStep) * PitchStep, Math.Round(distance / 10) * 10, Math.Round(height / 100) * 100);
    }

    public bool Arrived => Yaw is not null && Distance < Near;

    /// <summary>+1 target above (climb), -1 below (descend), 0 within a few degrees or 500 units of level.</summary>
    public static int Level(double dz, double distance)
    {
        double horizontal = Math.Sqrt(Math.Max(0, distance * distance - dz * dz));
        if (Math.Abs(dz) < 500 || Math.Atan2(Math.Abs(dz), horizontal) < 3 * Math.PI / 180) return 0;
        return dz > 0 ? 1 : -1;
    }

    public static string Far(double world) => world < 1000
        ? ((int)Math.Round(world)).ToString(CultureInfo.InvariantCulture)
        : (world / 1000).ToString(world < 100000 ? "0.0" : "0", CultureInfo.InvariantCulture) + "k";
}
