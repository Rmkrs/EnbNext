using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>009C2390: SegLineRendererClass's midpoint subdivision with noise.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbSegLineSubdivideTests
{
    private const float K = 4.656612873077393e-10f; // 00B12064: 2^-31

    private static EnbSegLineRendererClass Renderer(uint level, float noise, bool frozen)
    {
        var r = new EnbSegLineRendererClass { Word1C = level, NoiseAmplitude = noise };
        r.Bits = frozen ? (r.Bits | 2u) : (r.Bits & ~2u);
        return r;
    }

    private static (int n, Vector3[] p, float[] u, Vector4[] c) Run(EnbSegLineRendererClass r, Vector3[] pts, float[] us,
        Vector4[]? colours)
    {
        var p = new Vector3[64];
        var u = new float[64];
        var c = new Vector4[64];
        r.Subdivide(pts.Length, pts, us, out int n, p, u, colours, c);
        return (n, p, u, c);
    }

    [Fact]
    public void NoNoiseGivesThePlainMidpointsInOrder()
    {
        var r = Renderer(2, 0f, frozen: true);
        var pts = new[] { new Vector3(0f, 0f, 0f), new Vector3(4f, 8f, 0f), new Vector3(4f, 8f, 12f) };
        var us = new[] { 0f, 1f, 3f };
        var (n, p, u, _) = Run(r, pts, us, null);
        Assert.Equal(9, n);
        Vector3[] expected =
        {
            new(0f, 0f, 0f), new(1f, 2f, 0f), new(2f, 4f, 0f), new(3f, 6f, 0f),
            new(4f, 8f, 0f), new(4f, 8f, 3f), new(4f, 8f, 6f), new(4f, 8f, 9f), new(4f, 8f, 12f),
        };
        float[] expectedU = { 0f, 0.25f, 0.5f, 0.75f, 1f, 1.5f, 2f, 2.5f, 3f };
        for (int i = 0; i < 9; i++)
        {
            Assert.Equal(expected[i], p[i]);
            Assert.Equal(expectedU[i], u[i]);
        }
    }

    [Fact]
    public void LevelZeroCopiesThePoints()
    {
        var r = Renderer(0, 5f, frozen: false);
        var pts = new[] { new Vector3(1f, 2f, 3f), new Vector3(4f, 5f, 6f) };
        var (n, p, u, _) = Run(r, pts, new[] { 0.25f, 0.75f }, null);
        Assert.Equal(2, n);
        Assert.Equal(pts[0], p[0]);
        Assert.Equal(pts[1], p[1]);
        Assert.Equal(0.25f, u[0]);
        Assert.Equal(0.75f, u[1]);
    }

    [Fact]
    public void LeavesKeepTheSegmentStartColour()
    {
        // The right half keeps its c0 (retail never writes it), so every leaf of a segment carries the first colour.
        var r = Renderer(2, 0f, frozen: true);
        var pts = new[] { Vector3.Zero, new Vector3(4f, 0f, 0f), new Vector3(8f, 0f, 0f) };
        var cols = new[] { new Vector4(1f, 0f, 0f, 1f), new Vector4(0f, 1f, 0f, 0.5f), new Vector4(0f, 0f, 1f, 0f) };
        var (n, _, _, c) = Run(r, pts, new[] { 0f, 0f, 0f }, cols);
        Assert.Equal(9, n);
        for (int i = 0; i < 4; i++) Assert.Equal(cols[0], c[i]);
        for (int i = 4; i < 8; i++) Assert.Equal(cols[1], c[i]);
        Assert.Equal(cols[2], c[8]);
    }

    [Fact]
    public void WithoutColoursTheOwnColourAndOpacityAreUsed()
    {
        var r = Renderer(1, 0f, frozen: true);
        r.Color = new Vector3(0.25f, 0.5f, 0.75f);
        r.Opacity = 0.125f;
        var (n, _, _, c) = Run(r, new[] { Vector3.Zero, Vector3.One }, new[] { 0f, 1f }, null);
        Assert.Equal(3, n);
        for (int i = 0; i < 3; i++) Assert.Equal(new Vector4(0.25f, 0.5f, 0.75f, 0.125f), c[i]);
    }

    [Fact]
    public void FrozenNoiseFollowsAFreshRandom3Sequence()
    {
        var r = Renderer(2, 3f, frozen: true);
        var p0 = new Vector3(0f, 0f, 0f);
        var p1 = new Vector3(8f, 4f, 2f);
        var (n, p, _, _) = Run(r, new[] { p0, p1 }, new[] { 0f, 1f }, null);
        Assert.Equal(5, n);

        var g = new EnbRandom3Class(0, 0);
        // Split 1 (root, amplitude 3): x = second draw, y = first, z = third.
        int a = g.Next(), b = g.Next(), d = g.Next();
        Vector3 m = new(4f + 3f * (b * K), 2f + (a * K) * 3f, 1f + 3f * (d * K));
        // Split 2 (left half p0..m, amplitude 1.5).
        a = g.Next(); b = g.Next(); d = g.Next();
        Vector3 q = new((m.X + p0.X) * 0.5f + 1.5f * (b * K), (m.Y + p0.Y) * 0.5f + (a * K) * 1.5f,
            (m.Z + p0.Z) * 0.5f + 1.5f * (d * K));
        // Split 3 (right half m..p1, amplitude 1.5).
        a = g.Next(); b = g.Next(); d = g.Next();
        Vector3 s = new((p1.X + m.X) * 0.5f + 1.5f * (b * K), (p1.Y + m.Y) * 0.5f + (a * K) * 1.5f,
            (p1.Z + m.Z) * 0.5f + 1.5f * (d * K));
        Assert.Equal(p0, p[0]);
        Assert.Equal(q, p[1]);
        Assert.Equal(m, p[2]);
        Assert.Equal(s, p[3]);
        Assert.Equal(p1, p[4]);

        // Frozen: a second call starts the same fresh generator again.
        var again = Run(r, new[] { p0, p1 }, new[] { 0f, 1f }, null);
        for (int i = 0; i < 5; i++) Assert.Equal(p[i], again.p[i]);
    }

    [Fact]
    public void UnfrozenNoiseDrawsTheGlobalGeneratorThroughTheBox()
    {
        var r = Renderer(1, 2f, frozen: false);
        var p1 = new Vector3(2f, 2f, 2f);
        int index = EnbRandom3Class.Global.Index;
        var (n, p, _, _) = Run(r, new[] { Vector3.Zero, p1 }, new[] { 0f, 1f }, null);
        Assert.Equal(3, n);
        var g = new EnbRandom3Class(EnbRandom3Class.Global.Seed, index);
        float x = g.Next() * K, y = g.Next() * K, z = g.Next() * K;
        Assert.Equal(new Vector3(1f + 2f * x, 1f + y * 2f, 1f + 2f * z), p[1]);
        Assert.Equal(index + 3, EnbRandom3Class.Global.Index);
    }

    [Fact]
    public void CountZeroRunsOffThePointsAndAStackOverrunFaults()
    {
        var r = Renderer(14, 0f, frozen: true);
        // 009C23FE: count - 1 wraps for 0 and the walk reads past the points: the port's index faults there.
        Assert.Throws<IndexOutOfRangeException>(() => Run(r, Array.Empty<Vector3>(), Array.Empty<float>(), null));
        // Past the 14 frames retail writes on into its own stack; the port's frame index faults.
        Assert.Throws<IndexOutOfRangeException>(() => Run(r, new[] { Vector3.Zero, Vector3.One }, new[] { 0f, 1f }, null));
    }
}
