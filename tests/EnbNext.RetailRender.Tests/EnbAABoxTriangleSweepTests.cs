using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The axis-aligned box swept against a triangle, 008C9BD0.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbAABoxTriangleSweepTests
{
    private static readonly Vector3 V0 = new(-10, -10, 0), V1 = new(10, -10, 0), V2 = new(0, 10, 0);

    // The unit z of a normal of length 400: 00447C40 is an approximation, one bit above 1 here.
    private static readonly Vector3 Up = new(0, 0, 1.0000001f);

    private static EnbCastResultStruct New() => new() { Fraction = 1f };

    private static bool Cast(Vector3 centre, Vector3 extent, Vector3 move, ref EnbCastResultStruct result, Vector3? v0 = null, Vector3? v1 = null, Vector3? v2 = null)
        => EnbCollisionMath.CastAABoxTriangle(new EnbAABoxClass { Center = centre, Extent = extent }, move, Vector3.UnitZ, v0 ?? V0, v1 ?? V1, v2 ?? V2, ref result);

    [Fact]
    public void A_face_hit_gives_the_side_the_box_came_from()
    {
        var result = New();
        Assert.True(Cast(new(0, 0, 5), Vector3.One, new(0, 0, -8), ref result));
        // Axes 1 and 4 give the same fraction; the first one is kept.
        Assert.Equal((0.5f, false), (result.Fraction, result.StartBad));
        Assert.Equal(Up, result.Normal);
        result = New();
        Assert.True(Cast(new(0, 0, -5), Vector3.One, new(0, 0, 8), ref result));
        Assert.Equal((0.5f, -Up), (result.Fraction, result.Normal));
    }

    [Fact]
    public void Misses()
    {
        var result = New();
        Assert.False(Cast(new(0, 0, 5), Vector3.One, new(0, 0, -3), ref result)); // Too short.
        Assert.False(Cast(new(0, 0, 5), Vector3.One, new(0, 0, 8), ref result)); // Away.
        Assert.False(Cast(new(30, 0, 5), Vector3.One, new(0, 0, -8), ref result)); // Beside.
        Assert.False(Cast(new(9, 9, 5), Vector3.One, new(0, 0, -8), ref result)); // Beside the slanted edge only.
        Assert.Equal((1f, Vector3.Zero, false), (result.Fraction, result.Normal, result.StartBad));
        // A nearer hit found before stands.
        result.Fraction = 0.25f;
        Assert.False(Cast(new(0, 0, 5), Vector3.One, new(0, 0, -8), ref result));
        Assert.Equal(0.25f, result.Fraction);
    }

    [Fact]
    public void A_box_already_on_the_triangle_starts_bad()
    {
        var result = New();
        Assert.True(Cast(new(0, 0, 0.5f), Vector3.One, new(0, 0, -8), ref result));
        Assert.Equal((0f, true, Vector3.UnitZ), (result.Fraction, result.StartBad, result.Normal));
    }

    [Fact]
    public void Vertex_and_edge_hits()
    {
        // The x axis: the box comes along +x onto the vertex V0's side of a triangle that stands across it.
        var result = New();
        Assert.True(Cast(new(-5, 0, 0), Vector3.One, new(8, 0, 0), ref result, new(0, 0, 0), new(3, 4, 0), new(3, -4, 1)));
        Assert.Equal((0.5f, -Vector3.UnitX), (result.Fraction, result.Normal));

        // Edge against edge: the box falls onto an edge along (1, 1, 0) that no face axis meets first.
        result = New();
        Assert.True(Cast(new(0, 5, 0), Vector3.One, new(0, -8, 0), ref result, new(-4, 0, -4), new(4, 0, 4), new(0, -9, 0)));
        Assert.Equal((0.5f, Vector3.UnitY), (result.Fraction, result.Normal));
    }

    [Fact]
    public void An_equal_fraction_takes_the_normal_that_opposes_the_move_more()
    {
        var result = New();
        result.Fraction = 0.5f;
        result.Normal = Vector3.UnitX;
        Assert.True(Cast(new(0, 0, 5), Vector3.One, new(0, 0, -8), ref result));
        Assert.Equal(Up, result.Normal);
        result.Normal = 2f * Vector3.UnitZ;
        Assert.True(Cast(new(0, 0, 5), Vector3.One, new(0, 0, -8), ref result));
        Assert.Equal(2f * Vector3.UnitZ, result.Normal);
    }

    /// <summary>With the identity basis the oriented sweep 008CCBE0 is the same test by other sums: hits, start and
    /// fraction agree.</summary>
    [Fact]
    public void The_oriented_sweep_agrees()
    {
        var random = new Random(209);
        Vector3 Next(float r) => new((random.NextSingle() - 0.5f) * r, (random.NextSingle() - 0.5f) * r, (random.NextSingle() - 0.5f) * r);
        int hits = 0, starts = 0;
        for (int i = 0; i < 4000; i++)
        {
            Vector3 c = Next(12), e = Vector3.Abs(Next(4)) + new Vector3(0.1f), m = Next(24), a = Next(8), b = Next(8), d = Next(8);
            var normal = Vector3.Normalize(Vector3.Cross(b - a, d - a));
            var (one, two) = (New(), New());
            var obb = new EnbOBBoxClass { Center = c, Extent = e, M11 = 1, M22 = 1, M33 = 1 };
            bool first = EnbCollisionMath.CastAABoxTriangle(new EnbAABoxClass { Center = c, Extent = e }, m, normal, a, b, d, ref one);
            bool second = EnbCollisionMath.CastOBBoxTriangle(obb, m, normal, a, b, d, Vector3.Zero, ref two);
            Assert.Equal((second, two.StartBad), (first, one.StartBad));
            Assert.Equal(two.Fraction, one.Fraction, 1e-4f);
            if (!first) continue;
            hits++;
            if (one.StartBad) starts++;
            else Assert.InRange(one.Normal.Length(), 0.999f, 1.001f);
        }
        Assert.InRange(hits, 500, 3500);
        Assert.InRange(starts, 50, 2000);
    }
}
