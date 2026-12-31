using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The distance of two game objects, 007E6060, 007E6130 and 00831E90.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbClientDistanceTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<(uint Text, uint File, int Line)> _reports = [];

    public EnbClientDistanceTests() => EnbRetailReport.DiagnosticManager = (_, _, file, line, _, text) => _reports.Add((text.Address, file, line));

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private sealed class Placed(string name, float radius, Vector3 place, List<string>? asked = null) : EnbClientGameObject
    {
        public override float GetDistanceRadius()
        {
            asked?.Add(name + " radius");
            return radius;
        }

        public override Vector3 GetPosition()
        {
            asked?.Add(name + " place");
            return place;
        }
    }

    [Fact]
    public void ItIsTheWayBetweenTheSurfaces()
    {
        List<string> asked = [];
        var a = new Placed("a", 10f, new(100, 200, 300), asked);
        var b = new Placed("b", 5f, new(120, 230, 360), asked);
        Assert.Equal((55f, 3025f), (EnbClientDistance.BetweenSurfaces(a, b), EnbClientDistance.BetweenSurfacesSquared(a, b)));
        Assert.Equal(["b radius", "b place", "a radius", "a place"], asked.Take(4));
        Assert.Equal(55f, EnbClientDistance.BetweenSurfaces(b, a));
        // To the bit: z and x first, then y; and the radii are added before they are taken off.
        var at = new Vector3(12345.678f, 0.123f, -7.7f);
        float expected = MathF.Sqrt(at.Z * at.Z + at.X * at.X + at.Y * at.Y) - (0.1f + 0.7f);
        Assert.Equal(expected, EnbClientDistance.BetweenSurfaces(default, 0.1f, at, 0.7f));
        Assert.Equal(16777216f, EnbClientDistance.BetweenSurfaces(default, 1f, new(16777218f, 0, 0), 1f));
        Assert.Empty(_reports);
    }

    [Fact]
    public void TheSumIsTakenInRetailsOrder()
    {
        // Places where the two other orders give another float.
        var random = new Random(5);
        int otherA = 0, otherB = 0;
        for (int i = 0; i < 2000; i++)
        {
            float x = random.NextSingle() * 1000, y = random.NextSingle() * 1000, z = random.NextSingle() * 1000;
            float expected = MathF.Sqrt(z * z + x * x + y * y);
            Assert.Equal(expected, EnbClientDistance.BetweenSurfaces(default, 0, new(x, y, z), 0));
            if (MathF.Sqrt(x * x + y * y + z * z) != expected) otherA++;
            if (MathF.Sqrt(y * y + z * z + x * x) != expected) otherB++;
        }
        Assert.True(otherA > 0 && otherB > 0);
    }

    [Fact]
    public void ItIsNeverBelowZero()
    {
        var a = new Placed("a", 10f, default);
        foreach (var b in new[] { new Placed("in", 5f, new(3, 0, 0)), new Placed("at", 5f, new(0, 15, 0)), new Placed("nowhere", 5f, new(float.NaN, 0, 0)) })
            Assert.Equal((0f, 0f), (EnbClientDistance.BetweenSurfaces(a, b), EnbClientDistance.BetweenSurfacesSquared(a, b)));
        Assert.Empty(_reports);
    }

    [Fact]
    public void AMissingObjectIsReported()
    {
        var a = new Placed("a", 10f, default);
        Assert.Equal((0f, 0f, 0f, 0f), (EnbClientDistance.BetweenSurfaces(null, null), EnbClientDistance.BetweenSurfaces(a, null),
            EnbClientDistance.BetweenSurfacesSquared(null, a), EnbClientDistance.BetweenSurfacesSquared(a, null)));
        Assert.Equal([(0x00BA1374u, 0x00BA137Cu, 9), (0x00BA136Cu, 0x00BA137Cu, 10), (0x00BA1374u, 0x00BA137Cu, 0x14), (0x00BA136Cu, 0x00BA137Cu, 0x15)], _reports);
    }

    [Fact]
    public void ItTakesNothingFromTheHeap()
    {
        var a = new Placed("a", 10f, default);
        var b = new Placed("b", 5f, new(100, 0, 0));
        float sum = 0;
        for (int round = 0; round < 2; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) sum += EnbClientDistance.BetweenSurfaces(a, b) + EnbClientDistance.BetweenSurfacesSquared(a, b);
            if (round == 1) Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        Assert.True(sum > 0);
    }
}
