using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>009BEB20 part 1: the UV offset step, the chunk size, the chunk u and the per-point frames.</summary>
public sealed class EnbSegLineFrameTests
{
    private static Vector3 Norm(float x, float y, float z)
    {
        float len = ((y * y) + (z * z)) + (x * x);
        float k = EnbCollisionMath.InvSqrt(len);
        return new Vector3(x * k, y * k, z * k);
    }

    [Fact]
    public void UVOffsetStepKeepsTheFractionAndTheRawVBits()
    {
        var r = new EnbSegLineRendererClass
        {
            LastUsedSyncTime = 1000, CurrentUVOffset = new Vector2(0.25f, 0.5f), UVOffsetDeltaPerMS = new Vector2(0.001f, -0.002f),
        };
        Vector2 o = r.AdvanceUVOffset(2500, out float c0, out float c1);
        float u = (1500f * 0.001f) + 0.25f;                 // 1.75
        float v = (1500f * -0.002f) + 0.5f;                 // about -2.5
        Assert.Equal(u - MathF.Floor(u), o.X);
        Assert.Equal(v - MathF.Floor(v), o.Y);
        Assert.InRange(o.Y, 0.49f, 0.51f);
        Assert.Equal(2500u, r.LastUsedSyncTime);
        long bits = BitConverter.DoubleToInt64Bits((double)v);
        Assert.Equal((int)bits, BitConverter.SingleToInt32Bits(c0));
        Assert.Equal((int)(bits >> 32), BitConverter.SingleToInt32Bits(c1));
    }

    [Theory]
    [InlineData(0u, 500u, 129u)]
    [InlineData(0u, 50u, 50u)]
    [InlineData(3u, 500u, 17u)]
    [InlineData(7u, 500u, 2u)]
    [InlineData(8u, 500u, 1u)]
    public void ChunkSizeFollowsTheLevel(uint level, uint count, uint expected)
    {
        var r = new EnbSegLineRendererClass { Word1C = level };
        Assert.Equal(expected, r.ChunkPointCount(count));
    }

    [Fact]
    public void ChunkUsByMappingMode()
    {
        var r = new EnbSegLineRendererClass { TextureTileFactor = 0.5f };
        var us = new float[4];
        float c0 = 7f, c1 = 7f;
        r.Bits = 0x1000000;
        r.ChunkUs(10, 3, us, ref c0, ref c1);
        Assert.Equal(new[] { 5f, 5.5f, 6f, 0f }, us);
        Assert.Equal((0f, 0f), (c0, c1));
        r.Bits = 0x2000000;
        r.ChunkUs(0, 2, us, ref c0, ref c1);
        Assert.Equal((0f, 0.5f), (us[0], us[1]));
        Assert.Equal((0f, 1f), (c0, c1));
        r.Bits = 0;
        r.ChunkUs(0, 4, us, ref c0, ref c1);
        Assert.Equal(new float[4], us);
        Assert.Equal((0f, 1f), (c0, c1));
        us[0] = 9f; c0 = 3f; c1 = 4f;
        r.Bits = 0x3000000;
        r.ChunkUs(0, 4, us, ref c0, ref c1);
        Assert.Equal((9f, 3f, 4f), (us[0], c0, c1));
    }

    private static (Vector3[] d, Vector3[] a, Vector3[] b, bool[] m) Frames(Vector3[] p, float width)
    {
        var r = new EnbSegLineRendererClass { Width = width };
        var d = new Vector3[p.Length];
        var a = new Vector3[p.Length];
        var b = new Vector3[p.Length];
        var m = new bool[p.Length];
        r.BuildSegmentFrames(p, p.Length, d, a, b, m);
        return (d, a, b, m);
    }

    [Fact]
    public void StraightLineFrames()
    {
        // p = (0,0,5), (2,0,5), (4,0,5), width 2 (h = 1): d = (1,0,0); q = (0,0,5); c1 = q x d = (0,-5,0) -> (0,-1,0);
        // A = (x,-1,5), B = (x,1,5); c2 = A x d = (0,5,1), c3 = B x d = (0,-5,1), normalised; no mark.
        var p = new[] { new Vector3(0f, 0f, 5f), new Vector3(2f, 0f, 5f), new Vector3(4f, 0f, 5f) };
        var (d, a, b, m) = Frames(p, 2f);
        float k = EnbCollisionMath.InvSqrt(4f);
        float dx = 2f * k;
        float raw = -(5f * dx);
        float c1 = raw * EnbCollisionMath.InvSqrt(raw * raw);
        float ay = c1 * 1f, by = c1 * -1f;
        for (int i = 1; i < 3; i++)
        {
            Assert.Equal(new Vector3(dx, 0f, 0f), d[i]);
            Assert.Equal(Norm(0f, 5f * dx, -(ay * dx)), a[i]);
            Assert.Equal(Norm(0f, -(5f * dx), by * dx), b[i]);
        }
        Assert.False(m[2]);
        Assert.Equal(default, d[0]);
    }

    [Fact]
    public void BendBackMarksThePointAndSwapsTheSides()
    {
        // At i = 2: n1 = p0 x p1 of the first segment = (0,10,0), n2 = (2,0,5) x (4,0,12) = (0,-4,0): the dot is below
        // 0, so the point is marked and side A / B become -c3 / -c2.
        var p = new[] { new Vector3(0f, 0f, 5f), new Vector3(2f, 0f, 5f), new Vector3(4f, 0f, 12f) };
        var (d, a, b, m) = Frames(p, 2f);
        Assert.True(m[2]);
        var plain = Frames(new[] { p[1], p[2] }, 2f);
        Assert.Equal(-plain.b[1], a[2]);
        Assert.Equal(-plain.a[1], b[2]);
        Assert.Equal(plain.d[1], d[2]);
    }

    [Fact]
    public void DegenerateSegmentKeepsTheZeroVectors()
    {
        var p = new[] { new Vector3(1f, 1f, 1f), new Vector3(1f, 1f, 1f) };
        var (d, a, b, _) = Frames(p, 2f);
        Assert.Equal(Vector3.Zero, d[1]);
        Assert.Equal(Vector3.Zero, a[1]);
        Assert.Equal(Vector3.Zero, b[1]);
    }
}
