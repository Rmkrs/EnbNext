using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>How far two game objects are from each other (distance_calc_client.cpp over 00831E90 of the shared code).</summary>
public static class EnbClientDistance
{
    private const uint NoA = 0x00BA1374, NoB = 0x00BA136C, File = 0x00BA137C;

    /// <summary>ComputeSurfaceDistanceBetweenClientObjects 007E6060: from surface to surface, 0 when they touch, overlap or their places are no numbers. The
    /// second object is asked for its radius and place first. A missing one is reported (lines 9 and 10), with 0.</summary>
    public static float BetweenSurfaces(EnbClientGameObject? a, EnbClientGameObject? b) => Compute(a, b, 9);

    /// <summary>007E6130: the square of it (lines 0x14 and 0x15).</summary>
    public static float BetweenSurfacesSquared(EnbClientGameObject? a, EnbClientGameObject? b)
    {
        float distance = Compute(a, b, 0x14);
        return distance * distance;
    }

    private static float Compute(EnbClientGameObject? a, EnbClientGameObject? b, int line)
    {
        if (a == null || b == null)
        {
            EnbRetailReport.ReportFailIfTriggered(a == null ? NoA : NoB, File, a == null ? line : line + 1);
            return 0f;
        }
        float radiusB = b.GetDistanceRadius();
        var placeB = b.GetPosition();
        float radiusA = a.GetDistanceRadius();
        return BetweenSurfaces(a.GetPosition(), radiusA, placeB, radiusB);
    }

    /// <summary>TestObjectWithinTargetableRange 00831F90 (raw): the two are nearer than both radii and the range together. By the squares, so a sum below 0 counts as one above; equally far, and a
    /// place that is no number, are not within.</summary>
    public static bool IsWithin(Vector3 placeA, float radiusA, Vector3 placeB, float radiusB, float range)
    {
        float x = placeA.X - placeB.X, y = placeA.Y - placeB.Y, z = placeA.Z - placeB.Z;
        float far = radiusA + radiusB + range;
        return far * far > x * x + z * z + y * y;
    }

    /// <summary>ComputeSurfaceDistanceBetweenBounds 00831E90 (00831F10 gives its square): the way between the two places less both radii, not below 0.</summary>
    public static float BetweenSurfaces(Vector3 placeA, float radiusA, Vector3 placeB, float radiusB)
    {
        float x = placeB.X - placeA.X, y = placeB.Y - placeA.Y, z = placeB.Z - placeA.Z;
        float distance = MathF.Sqrt(z * z + x * x + y * y) - (radiusA + radiusB);
        return distance > 0f ? distance : 0f;
    }
}
