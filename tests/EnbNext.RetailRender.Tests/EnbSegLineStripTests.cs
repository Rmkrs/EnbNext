using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>009BEB20 part 4: the strip vertices and the triangle list from the (merged) records.</summary>
public sealed class EnbSegLineStripTests
{
    private const int N = EnbSegLineRendererClass.MaxStripPoints;

    private static readonly Vector3[] Points =
    {
        new(0f, 0f, 4f), new(1f, 0f, 5f), new(2f, 0f, 6f),
    };

    private static EnbSegLineRecord Rec(int live, float u, Vector3 normal) => new()
    {
        Live = live, Index = 1, Normal = normal, U = u, Colour = new Vector4(1f, 0.5f, 0.25f, 1f), Flag34 = 1,
    };

    private static (EnbSegLineVertex[] v, ushort[] idx, int vc, int tc) Run(EnbSegLineRecord[] a, EnbSegLineRecord[] b, int[] counts)
    {
        var p = new Vector3[N];
        Points.CopyTo(p, 0);
        var idx = new ushort[768];
        var r = new EnbSegLineRendererClass();
        var v = new EnbSegLineVertex[counts[0] + counts[1]];
        r.BuildStrip(p, a, b, counts, 0f, 1f, new Vector2(0.25f, 0.5f), v, idx, out int vc, out int tc);
        return (v, idx, vc, tc);
    }

    [Fact]
    public void UnmergedRecordsZipIntoAStrip()
    {
        var a = new EnbSegLineRecord[N];
        var b = new EnbSegLineRecord[N];
        var na = new Vector3(0f, 0f, 1f);
        var nb = new Vector3(0f, 0.6f, 0.8f);
        for (int k = 1; k <= 3; k++)
        {
            a[k] = Rec(1, k, na);
            b[k] = Rec(1, 10 + k, nb);
        }
        var (v, idx, vc, tc) = Run(a, b, new[] { 3, 3 });
        Assert.Equal((6, 4), (vc, tc));
        Assert.Equal(6, v.Length);
        Assert.Equal(new ushort[] { 0, 1, 2, 1, 3, 2, 2, 3, 4, 3, 5, 4 }, idx[..12]);
        // A at p[0], p[1], p[2]: t = n . p = z.
        Assert.Equal(new Vector3(0f, 0f, 4f), v[0].Position);
        Assert.Equal(new Vector3(0f, 0f, 5f), v[2].Position);
        Assert.Equal(new Vector3(0f, 0f, 6f), v[4].Position);
        // B: vertex 1 t = ((0.8*4) + 0*0) + 0.6*0; vertex 3 t = ((0*0.6) + 5*0.8) + 0*1.
        float t1 = ((0.8f * 4f) + (0f * 0f)) + (0.6f * 0f);
        Assert.Equal(new Vector3(t1 * 0f, t1 * 0.6f, t1 * 0.8f), v[1].Position);
        float t3 = ((0f * 0.6f) + (5f * 0.8f)) + (0f * 1f);
        Assert.Equal(new Vector3(t3 * 0f, t3 * 0.6f, t3 * 0.8f), v[3].Position);
        Assert.Equal(0xFFFF7F3Fu, v[0].Colour);
        Assert.Equal((0.25f, 0.5f + 1f), (v[0].U, v[0].V));
        Assert.Equal((1.25f, 0.5f + 11f), (v[1].U, v[1].V));
        Assert.Equal((0.25f, 0.5f + 3f), (v[4].U, v[4].V));
        Assert.Equal((1.25f, 0.5f + 13f), (v[5].U, v[5].V));
    }

    [Fact]
    public void AMergedRecordSpansTwoPoints()
    {
        // A2 covers points 1 and 2 (+0 = 2): after the first pair step B moves on alone, giving a fan of three.
        var a = new EnbSegLineRecord[N];
        var b = new EnbSegLineRecord[N];
        var n = new Vector3(0f, 0f, 1f);
        a[1] = Rec(1, 1f, n);
        a[2] = Rec(2, 2f, n);
        for (int k = 1; k <= 3; k++) b[k] = Rec(1, 10 + k, n);
        var (v, idx, vc, tc) = Run(a, b, new[] { 2, 3 });
        Assert.Equal((5, 3), (vc, tc));
        Assert.Equal(new ushort[] { 0, 1, 2, 1, 3, 2, 2, 3, 4 }, idx[..9]);
        Assert.Equal(new Vector3(0f, 0f, 5f), v[2].Position);
        Assert.Equal(new Vector3(0f, 0f, 5f), v[3].Position);
        Assert.Equal(new Vector3(0f, 0f, 6f), v[4].Position);
        Assert.Equal((1.25f, 0.5f + 13f), (v[4].U, v[4].V));
    }

    [Fact]
    public void BMergedFirstRecordStartsLater()
    {
        // B1 covers points 0 and 1: m = min(1, 2) - 1 = 0, remB = 2, so A moves on first.
        var a = new EnbSegLineRecord[N];
        var b = new EnbSegLineRecord[N];
        var n = new Vector3(0f, 0f, 1f);
        for (int k = 1; k <= 3; k++) a[k] = Rec(1, k, n);
        b[1] = Rec(2, 11f, n);
        b[2] = Rec(1, 12f, n);
        var (v, idx, vc, tc) = Run(a, b, new[] { 3, 2 });
        // Step 1: remA 1, remB 2 -> A moves on: (0, 1, 2), A2 at p[1]; k = 0.
        // Step 2: remA 1, remB 1 -> (2, 1, 3), (1, 4, 3), A3 / B2 at p[2]; then A is at its count with remA 1.
        Assert.Equal((5, 3), (vc, tc));
        Assert.Equal(new ushort[] { 0, 1, 2, 2, 1, 3, 1, 4, 3 }, idx[..9]);
        Assert.Equal(new Vector3(0f, 0f, 5f), v[2].Position);
        Assert.Equal(new Vector3(0f, 0f, 6f), v[3].Position);
        Assert.Equal(new Vector3(0f, 0f, 6f), v[4].Position);
        Assert.Equal(0.5f + 12f, v[4].V);
    }
}
