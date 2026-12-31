using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>009BEB20 part 3: the intersection merge (+0x40 bit 0) on hand-built records and frames.</summary>
public sealed class EnbSegLineMergeTests
{
    private const int N = EnbSegLineRendererClass.MaxStripPoints;

    private sealed class Setup
    {
        public readonly EnbSegLineRecord[] A = new EnbSegLineRecord[N];
        public readonly EnbSegLineRecord[] B = new EnbSegLineRecord[N];
        public readonly Vector3[] Dir = new Vector3[N];
        public readonly Vector3[] SideA = new Vector3[N];
        public readonly Vector3[] SideB = new Vector3[N];
        public readonly int[] Counts = { 3, 1 };
        public Vector3 Last;
    }

    // Side A: record 1 (0,0,4) and record 2 (2,0,4) merge through frame 2 (direction (0,0,1), side (0,0.6,0.8));
    // record 3 is an end (+0x34 = 1) whose normal (0,0,-1) faces away from frame 0's side, so it stays.
    private static Setup Make(int curLive = 1)
    {
        var s = new Setup();
        s.A[0] = new EnbSegLineRecord { Normal = new Vector3(1f, 0f, 0f), Flag34 = 1 };
        s.A[1] = new EnbSegLineRecord
        {
            Live = curLive, Index = 1, Normal = new Vector3(0f, 0f, 1f), Point = new Vector3(0f, 0f, 4f), U = 0f,
            Colour = new Vector4(1f, 0f, 0f, 1f),
        };
        s.A[2] = new EnbSegLineRecord
        {
            Live = 1, Index = 2, Normal = new Vector3(0f, 0f, 1f), Point = new Vector3(2f, 0f, 4f), U = 1f,
            Colour = new Vector4(0f, 1f, 0f, 1f), Flag35 = 1,
        };
        s.A[3] = new EnbSegLineRecord
        {
            Live = 1, Index = 3, Normal = new Vector3(0f, 0f, -1f), Point = new Vector3(4f, 0f, 4f), U = 2f,
            Colour = new Vector4(0f, 0f, 1f, 1f), Flag34 = 1,
        };
        s.B[1] = new EnbSegLineRecord { Live = 1, Index = 1, Point = new Vector3(9f, 9f, 9f), Flag34 = 1 };
        s.Dir[2] = new Vector3(0f, 0f, 1f);
        s.SideA[0] = new Vector3(0f, -0.6f, 0.8f);
        s.SideA[1] = new Vector3(1f, 0f, 0f);
        s.SideA[2] = new Vector3(0f, 0.6f, 0.8f);
        return s;
    }

    private static void Merge(EnbSegLineRendererClass r, Setup s) =>
        r.MergeRecords(s.A, s.B, s.Counts, s.Dir, s.SideA, s.SideB, ref s.Last);

    private static Vector3 Norm(float x, float y, float z)
    {
        float len = ((y * y) + (z * z)) + (x * x);
        float k = EnbCollisionMath.InvSqrt(len);
        return new Vector3(x * k, y * k, z * k);
    }

    private static Vector3 CrossN()
    {
        Vector3 s0 = new(0f, -0.6f, 0.8f), s1 = new(0f, 0.6f, 0.8f);
        return Norm((s1.Z * s0.Y) - (s0.Z * s1.Y), (s1.X * s0.Z) - (s0.X * s1.Z), (s0.X * s1.Y) - (s1.X * s0.Y));
    }

    [Fact]
    public void BitZeroClearLeavesTheRecords()
    {
        var s = Make();
        var r = new EnbSegLineRendererClass { Width = 2f, MergeAbortFactor = 0f, Bits = 0 };
        var before = (EnbSegLineRecord[])s.A.Clone();
        Merge(r, s);
        Assert.Equal(before, s.A);
        Assert.Equal(new[] { 3, 1 }, s.Counts);
    }

    [Fact]
    public void CrossMergeAveragesAndCompacts()
    {
        var s = Make();
        var r = new EnbSegLineRendererClass { Width = 2f, MergeAbortFactor = 0f, Bits = 1 };
        Merge(r, s);
        // s0 = frame 0's side, s1 = frame 2's side: dot 0.28 -> the cross (-0.96, 0, 0), normalised, faces the merged
        // point (1, 0, 4) negatively and is negated.
        Vector3 n = -CrossN();
        Assert.Equal(new[] { 2, 1 }, s.Counts);
        var m = s.A[1];
        Assert.Equal((2, 2), (m.Live, m.Index));
        Assert.Equal(n, m.Normal);
        Assert.Equal(n, s.Last);
        Assert.Equal(new Vector3(1f, 0f, 4f), m.Point);
        Assert.Equal(0.5f, m.U);
        Assert.Equal(new Vector4(0.5f, 0.5f, 0f, 1f), m.Colour);
        Assert.Equal((0, 0), (m.Flag34, m.Flag35));
        // Record 3 moved to slot 2, keeping slot 2's +0x35.
        var e = s.A[2];
        Assert.Equal((1, 3, 1), (e.Live, e.Index, e.Flag34));
        Assert.Equal(new Vector3(4f, 0f, 4f), e.Point);
        Assert.Equal(new Vector3(0f, 0f, -1f), e.Normal);
        Assert.Equal(1, e.Flag35);
        Assert.Equal(new Vector3(9f, 9f, 9f), s.B[1].Point);
    }

    [Fact]
    public void TheWeightIsSharedAsRetail()
    {
        var s = Make(curLive: 2);
        var r = new EnbSegLineRendererClass { Width = 2f, MergeAbortFactor = 0f, Bits = 1 };
        Merge(r, s);
        float w = (1f / 3f) * 2f;
        Assert.Equal(3, s.A[1].Live);
        Assert.Equal(new Vector3((w * 0f) + (w * 2f), 0f, (w * 4f) + (w * 4f)), s.A[1].Point);
        Assert.Equal((w * 1f) + (w * 0f), s.A[1].U);
    }

    [Fact]
    public void FarPointsAbortTheMerge()
    {
        var s = Make();
        var r = new EnbSegLineRendererClass { Width = 2f, MergeAbortFactor = 1.5f, Bits = 1 };
        Merge(r, s);
        // h * 1.5 = 1.5, so 2.25 against (0,0,4)'s 16 off the plane x = 0: no merge, but the slot keeps the normal.
        Assert.Equal(new[] { 3, 1 }, s.Counts);
        Assert.Equal(new Vector3(0f, 0f, 4f), s.A[1].Point);
        Assert.Equal((1, 1), (s.A[1].Live, s.A[1].Index));
        Assert.Equal(-CrossN(), s.Last);
    }

    [Fact]
    public void ParallelSidesUseTheCurrentFrame()
    {
        var s = Make();
        s.SideA[0] = new Vector3(0f, 0.6f, 0.8f);
        var r = new EnbSegLineRendererClass { Width = 2f, MergeAbortFactor = 0f, Bits = 1 };
        Merge(r, s);
        Vector3 v = Norm(0f + 0f, 0.6f + 0.6f, 0.8f + 0.8f);
        Vector3 sc = s.SideA[1];
        Vector3 n = Norm((v.Z * sc.Y) - (v.Y * sc.Z), (v.X * sc.Z) - (v.Z * sc.X), (v.Y * sc.X) - (v.X * sc.Y));
        Assert.Equal(n, s.A[1].Normal);
        Assert.Equal(1, s.A[1].Flag35);
        Assert.InRange(n.Y, -0.81f, -0.79f);
    }

    [Fact]
    public void ParallelSidesAfterAParallelJoinUseTheSlot()
    {
        var s = Make();
        s.SideA[0] = new Vector3(0f, 0.6f, 0.8f);
        s.A[1].Flag35 = 1;
        s.Last = new Vector3(1f, 0f, 1f);
        var r = new EnbSegLineRendererClass { Width = 2f, MergeAbortFactor = 0f, Bits = 1 };
        Merge(r, s);
        Vector3 v = Norm(0f, 1.2f, 1.6f);
        Vector3 o = new(1f, 0f, 1f);
        float t = ((v.Z * o.Z) + (v.X * o.X)) + (v.Y * o.Y);
        float x = o.X - (t * v.X), y = o.Y - (t * v.Y), z = o.Z - (v.Z * t);
        float k = EnbCollisionMath.InvSqrt(((x * x) + (z * z)) + (y * y));
        Assert.Equal(new Vector3(x * k, y * k, z * k), s.A[1].Normal);
        Assert.Equal(1, s.A[1].Flag35);
    }

    [Fact]
    public void ParallelSidesReadTheUnwrittenSlotAsZero()
    {
        var s = Make();
        s.SideA[0] = new Vector3(0f, 0.6f, 0.8f);
        s.A[1].Flag35 = 1;
        var r = new EnbSegLineRendererClass { Width = 2f, MergeAbortFactor = 0f, Bits = 1 };
        Merge(r, s); // EBP-0x18 never written in this Render: (0, 0, 0)
        Assert.Equal(Vector3.Zero, s.Last);
    }
}
