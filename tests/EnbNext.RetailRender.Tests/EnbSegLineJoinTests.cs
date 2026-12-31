using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>009BEB20 part 2: the end records and the per-point join records.</summary>
public sealed class EnbSegLineJoinTests
{
    private sealed class Run
    {
        public readonly Vector3[] D = new Vector3[EnbSegLineRendererClass.MaxStripPoints];
        public readonly Vector3[] A = new Vector3[EnbSegLineRendererClass.MaxStripPoints];
        public readonly Vector3[] B = new Vector3[EnbSegLineRendererClass.MaxStripPoints];
        public readonly bool[] M = new bool[EnbSegLineRendererClass.MaxStripPoints];
        public Vector3[] D0 = Array.Empty<Vector3>();
        public Vector3[] A0 = Array.Empty<Vector3>();
        public Vector3[] B0 = Array.Empty<Vector3>();
        public readonly EnbSegLineRecord[] RA = new EnbSegLineRecord[EnbSegLineRendererClass.MaxStripPoints];
        public readonly EnbSegLineRecord[] RB = new EnbSegLineRecord[EnbSegLineRendererClass.MaxStripPoints];
        public float[] U = Array.Empty<float>();
        public Vector4[] C = Array.Empty<Vector4>();
    }

    private static Run Build(Vector3[] pts, float width, Action<bool[]>? marks = null)
    {
        var r = new EnbSegLineRendererClass { Width = width };
        var run = new Run();
        var p = new Vector3[EnbSegLineRendererClass.MaxStripPoints];
        pts.CopyTo(p, 0);
        int n = pts.Length;
        r.BuildSegmentFrames(p, n, run.D, run.A, run.B, run.M);
        marks?.Invoke(run.M);
        run.D0 = (Vector3[])run.D.Clone();
        run.A0 = (Vector3[])run.A.Clone();
        run.B0 = (Vector3[])run.B.Clone();
        run.U = new float[EnbSegLineRendererClass.MaxStripPoints];
        run.C = new Vector4[EnbSegLineRendererClass.MaxStripPoints];
        for (int i = 0; i < n; i++)
        {
            run.U[i] = 0.25f * i;
            run.C[i] = new Vector4(0.1f * i, 0.2f, 0.3f, 1f - (0.1f * i));
        }
        r.BuildRecords(p, run.U, run.C, n, run.D, run.A, run.B, run.M, run.RA, run.RB);
        return run;
    }

    private static Vector3 NormXyz(float x, float y, float z)
    {
        float len = ((x * x) + (y * y)) + (z * z);
        float k = EnbCollisionMath.InvSqrt(len);
        return new Vector3(x * k, y * k, z * k);
    }

    private static Vector3 Norm(float x, float y, float z)
    {
        float len = ((y * y) + (z * z)) + (x * x);
        float k = EnbCollisionMath.InvSqrt(len);
        return new Vector3(x * k, y * k, z * k);
    }

    private static Vector3 CapC(Vector3 a, Vector3 b, Vector3 to, Vector3 from)
    {
        Vector3 d = NormXyz(to.X - from.X, to.Y - from.Y, to.Z - from.Z);
        Vector3 c = Norm((b.Z * a.Y) - (b.Y * a.Z), (b.X * a.Z) - (b.Z * a.X), (b.Y * a.X) - (b.X * a.Y));
        return ((c.Z * d.Z) + (c.Y * d.Y)) + (c.X * d.X) > 0f ? c : -c;
    }

    [Fact]
    public void PairZeroAndTheBookkeeping()
    {
        var pts = new[] { new Vector3(0f, 0f, 5f), new Vector3(2f, 0f, 5f), new Vector3(2f, 2f, 5f), new Vector3(4f, 2f, 6f) };
        var run = Build(pts, 2f, m => { m[2] = true; m[3] = false; });
        foreach (var rec in new[] { run.RA[0], run.RB[0] })
        {
            Assert.Equal((0, 0), (rec.Live, rec.Index));
            Assert.Equal(new Vector3(1f, 0f, 0f), rec.Normal);
            Assert.Equal(Vector3.Zero, rec.Point);
            Assert.Equal((0f, Vector4.Zero), (rec.U, rec.Colour));
            Assert.Equal((1, 0), (rec.Flag34, rec.Flag35));
        }
        for (int k = 1; k <= 4; k++)
        {
            foreach (var rec in new[] { run.RA[k], run.RB[k] })
            {
                Assert.Equal((1, k), (rec.Live, rec.Index));
                Assert.Equal(pts[k - 1], rec.Point);
                Assert.Equal(run.U[k - 1], rec.U);
                Assert.Equal(run.C[k - 1], rec.Colour);
            }
        }
        Assert.Equal((1, 1), (run.RA[1].Flag34, run.RB[1].Flag34));
        Assert.Equal((1, 1), (run.RA[4].Flag34, run.RB[4].Flag34));
        Assert.Equal((1, 1), (run.RA[2].Flag34, run.RB[2].Flag34));
        Assert.Equal((0, 0), (run.RA[3].Flag34, run.RB[3].Flag34));
        Assert.Equal(0, run.RA[5].Live);
    }

    [Fact]
    public void StraightLineEndsAndFrames()
    {
        // Side A of a straight line along x at z = 5 is about (0, 0.98, 0.196): the start normal is the point minus its
        // projection on it, about (0, -0.196, 0.981); B mirrors it; c = B x A is along -x, flipped to +x (the direction).
        var pts = new[] { new Vector3(0f, 0f, 5f), new Vector3(2f, 0f, 5f), new Vector3(4f, 0f, 5f) };
        var run = Build(pts, 2f);
        Vector3 p0 = pts[0], s = run.A0[1];
        float t = ((s.Z * p0.Z) + (s.Y * p0.Y)) + (s.X * p0.X);
        Vector3 na = NormXyz(p0.X - (t * s.X), p0.Y - (s.Y * t), p0.Z - (s.Z * t));
        s = run.B0[1];
        t = ((s.Z * p0.Z) + (s.Y * p0.Y)) + (s.X * p0.X);
        Vector3 nb = NormXyz(p0.X - (t * s.X), p0.Y - (s.Y * t), p0.Z - (s.Z * t));
        Assert.Equal(na, run.RA[1].Normal);
        Assert.Equal(nb, run.RB[1].Normal);
        Assert.InRange(na.Y, -0.2f, -0.19f);
        Assert.InRange(na.Z, 0.98f, 0.99f);
        Assert.InRange(nb.Y, 0.19f, 0.2f);
        Vector3 c = CapC(na, nb, pts[1], p0);
        Assert.InRange(c.X, 0.999f, 1.001f);
        Assert.Equal((c, c, c, c), (run.D[0], run.A[0], run.B[0], run.D[1]));

        Vector3 pe = pts[2];
        s = run.A0[2];
        t = ((s.X * pe.X) + (pe.Y * s.Y)) + (pe.Z * s.Z);
        na = NormXyz(pe.X - (t * s.X), pe.Y - (t * s.Y), pe.Z - (t * s.Z));
        s = run.B0[2];
        t = ((s.Z * pe.Z) + (s.Y * pe.Y)) + (pe.X * s.X);
        nb = NormXyz(pe.X - (t * s.X), pe.Y - (t * s.Y), pe.Z - (t * s.Z));
        Assert.Equal(na, run.RA[3].Normal);
        Assert.Equal(nb, run.RB[3].Normal);
        c = CapC(na, nb, pe, pts[1]);
        Assert.True(c.X > 0f);
        Assert.Equal((c, c, c), (run.D[3], run.A[3], run.B[3]));
        Assert.Equal((run.A0[2], run.B0[2]), (run.A[2], run.B[2]));
    }

    private static (Vector3 n, byte par) JoinA(Vector3 a0, Vector3 a1, Vector3 pt)
    {
        float dot = ((a1.X * a0.X) + (a0.Z * a1.Z)) + (a0.Y * a1.Y);
        if (MathF.Abs(dot) < 0.9f)
        {
            Vector3 n = Norm((a0.Y * a1.Z) - (a0.Z * a1.Y), (a0.Z * a1.X) - (a1.Z * a0.X), (a1.Y * a0.X) - (a0.Y * a1.X));
            return (((pt.Y * n.Y) + (pt.X * n.X)) + (pt.Z * n.Z) < 0f ? -n : n, 0);
        }
        Vector3 v = dot > 0f ? Norm(a0.X + a1.X, a0.Y + a1.Y, a0.Z + a1.Z) : Norm(a0.X - a1.X, a0.Y - a1.Y, a0.Z - a1.Z);
        float t = ((v.Z * pt.Z) + (v.Y * pt.Y)) + (v.X * pt.X);
        return (Norm(pt.X - (t * v.X), pt.Y - (v.Y * t), pt.Z - (v.Z * t)), 1);
    }

    private static (Vector3 n, byte par) JoinB(Vector3 b0, Vector3 b1, Vector3 pt)
    {
        float dot = ((b0.X * b1.X) + (b0.Y * b1.Y)) + (b0.Z * b1.Z);
        if (MathF.Abs(dot) < 0.9f)
        {
            Vector3 n = Norm((b0.Y * b1.Z) - (b0.Z * b1.Y), (b0.Z * b1.X) - (b1.Z * b0.X), (b1.Y * b0.X) - (b0.Y * b1.X));
            return (((n.Y * pt.Y) + (n.X * pt.X)) + (n.Z * pt.Z) < 0f ? -n : n, 0);
        }
        Vector3 v = dot > 0f ? Norm(b1.X + b0.X, b0.Y + b1.Y, b0.Z + b1.Z) : Norm(b0.X - b1.X, b0.Y - b1.Y, b0.Z - b1.Z);
        float t = ((v.X * pt.X) + (v.Z * pt.Z)) + (v.Y * pt.Y);
        return (Norm(pt.X - (t * v.X), pt.Y - (t * v.Y), pt.Z - (v.Z * t)), 1);
    }

    private static void CheckJoin(Run run, Vector3 pt, int k, byte? expectPar)
    {
        var (na, pa) = JoinA(run.A0[k - 1], run.A0[k], pt);
        var (nb, pb) = JoinB(run.B0[k - 1], run.B0[k], pt);
        if (expectPar is byte e) Assert.Equal((e, e), (pa, pb));
        Assert.Equal(na, run.RA[k].Normal);
        Assert.Equal(nb, run.RB[k].Normal);
        Assert.Equal((pa, pb), (run.RA[k].Flag35, run.RB[k].Flag35));
        Vector3 d = run.D0[k];
        Vector3 c = Norm((nb.Z * na.Y) - (nb.Y * na.Z), (nb.X * na.Z) - (nb.Z * na.X), (nb.Y * na.X) - (nb.X * na.Y));
        Assert.Equal(((c.Z * d.Z) + (c.Y * d.Y)) + (c.X * d.X) > 0f ? c : -c, run.D[k]);
    }

    [Fact]
    public void StraightJoinTakesTheParallelSum()
    {
        var pts = new[] { new Vector3(0f, 0f, 5f), new Vector3(2f, 0f, 5f), new Vector3(4f, 0f, 5f) };
        var run = Build(pts, 2f);
        CheckJoin(run, pts[1], 2, 1);
        // About (2, -0.96, 4.81) normalised.
        Assert.InRange(run.RA[2].Normal.X, 0.37f, 0.38f);
        Assert.InRange(run.RA[2].Normal.Z, 0.90f, 0.91f);
    }

    [Fact]
    public void ReversalJoinTakesTheParallelDifference()
    {
        // The line folds back on itself: the frame loop flips side A of frame 2 to -c3, so a0 . a1 is about -1.
        var pts = new[] { new Vector3(0f, 0f, 5f), new Vector3(2f, 0f, 5f), new Vector3(0f, 0f, 5f) };
        var run = Build(pts, 2f);
        Assert.True(run.M[2]);
        Assert.True(Vector3.Dot(run.A0[1], run.A0[2]) < -0.9f);
        CheckJoin(run, pts[1], 2, 1);
    }

    [Fact]
    public void CornerJoinTakesTheCross()
    {
        var pts = new[] { new Vector3(0f, 0f, 5f), new Vector3(2f, 0f, 5f), new Vector3(2f, 2f, 5f), new Vector3(2f, 4f, 7f) };
        var run = Build(pts, 2f);
        CheckJoin(run, pts[1], 2, 0);
        CheckJoin(run, pts[2], 3, null);
        Vector3 n = run.RA[2].Normal;
        Assert.InRange(n.Length(), 0.999f, 1.001f);
        Assert.InRange(MathF.Abs(Vector3.Dot(n, run.A0[1])), 0f, 1e-5f);
        Assert.InRange(MathF.Abs(Vector3.Dot(n, run.A0[2])), 0f, 1e-5f);
        Assert.True(Vector3.Dot(n, pts[1]) >= 0f);
    }
}
