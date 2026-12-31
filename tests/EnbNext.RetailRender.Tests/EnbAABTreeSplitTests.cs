using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbAABTreeSplitTests
{
    private static EnbAABTreeBuilder Builder(Vector3[] vertices, ushort[] polygons) => new()
    {
        Vertices = vertices, VertexCount = vertices.Length, Polygons = polygons, PolygonCount = polygons.Length / 3,
    };

    // One triangle a unit apart along x: triangle i spans x in [i, i + 0.5].
    private static EnbAABTreeBuilder Row(int n)
    {
        var vertices = new List<Vector3>();
        var polygons = new List<ushort>();
        for (int i = 0; i < n; i++)
        {
            vertices.AddRange([new(i, 0, 0), new(i + 0.5f, 0, (i % 3) * 0.25f), new(i, 1 + (i % 2), 0.5f)]);
            polygons.AddRange([(ushort)(i * 3), (ushort)(i * 3 + 1), (ushort)(i * 3 + 2)]);
        }
        return Builder([.. vertices], [.. polygons]);
    }

    [Fact]
    public void ClassifyAboveBelowAcrossAndOn()
    {
        var b = Builder([new(0, 0, 0), new(1, 0, 0), new(0, 1, 0)], [0, 1, 2]);
        Assert.Equal(2, b.ClassifyPolygon(0, 0, 2f));
        Assert.Equal(1, b.ClassifyPolygon(0, 0, -1f));
        Assert.Equal(8, b.ClassifyPolygon(0, 0, 0.5f));
        Assert.Equal(4, b.ClassifyPolygon(0, 2, 0.0005f));
        // a vertex within 0.001 of the plane sets no bit: only the far one counts
        Assert.Equal(1, b.ClassifyPolygon(0, 1, 0.0005f));
    }

    [Fact]
    public void PolygonBoundsFoldTheThreeVertices()
    {
        var b = Builder([new(0, 2, -1), new(3, 0, 0), new(1, 1, 5)], [0, 1, 2]);
        Vector3 min = new(10), max = new(-10);
        b.GetPolygonBounds(0, ref min, ref max);
        Assert.Equal(new Vector3(0, 0, -1), min);
        Assert.Equal(new Vector3(3, 2, 5), max);
    }

    [Fact]
    public void CostOfAHandMadeSplit()
    {
        var b = Builder(
            [new(0, 0, 0), new(1, 0, 0), new(0, 1, 1), new(5, 0, 0), new(6, 0, 0), new(5, 2, 1)],
            [0, 1, 2, 3, 4, 5]);
        var split = b.ComputeSplitCost(2, [0, 1], 0, 3f);
        Assert.Equal((1, 1), (split.FrontCount, split.BackCount));
        Assert.Equal(new Vector3(5, 0, 0), split.FrontMin);
        Assert.Equal(new Vector3(6, 2, 1), split.FrontMax);
        Assert.Equal(new Vector3(-1e-4f), split.BackMin);
        Assert.Equal(new Vector3(1 + 1e-4f, 1 + 1e-4f, 1 + 1e-4f), split.BackMax);
        var back = split.BackMax - split.BackMin;
        float backCost = back.X * back.Y * back.Z * 1;
        Assert.Equal(backCost + 1f * 2f * 1f * 1f, split.Cost);
        Assert.Equal((0, 3f), (split.Axis, split.Value));

        var oneSided = b.ComputeSplitCost(2, [0, 1], 0, -10f);
        Assert.Equal(float.MaxValue, oneSided.Cost);
        Assert.Equal((2, 0), (oneSided.FrontCount, oneSided.BackCount));
    }

    [Theory]
    [InlineData(7)]
    [InlineData(60)]
    public void ChooseSplitDrawsThreeNumbersATryAndKeepsTheFirstCheapest(int n)
    {
        var saved = EnbCrtRand.Shared;
        try
        {
            var b = Row(n);
            int[] polygons = Enumerable.Range(0, n).ToArray();
            int tries = Math.Min(n, 50);

            var replay = new EnbCrtRand();
            EnbAABTreeSplit? expected = null;
            for (int t = 0; t < tries; t++)
            {
                int polygon = polygons[replay.Next() % n];
                int vertex = b.Polygons[polygon * 3 + replay.Next() % 3];
                int axis = replay.Next() % 3;
                float value = axis == 0 ? b.Vertices[vertex].X : axis == 1 ? b.Vertices[vertex].Y : b.Vertices[vertex].Z;
                var record = b.ComputeSplitCost(n, polygons, axis, value);
                if (record.Cost < (expected?.Cost ?? float.MaxValue)) expected = record;
            }

            EnbCrtRand.Shared = new EnbCrtRand { State = 1 };
            var best = b.ChooseSplit(n, polygons);
            Assert.Equal(replay.State, EnbCrtRand.Shared.State);
            Assert.True(best.FrontCount + best.BackCount == n || (best.FrontCount == 0 && best.BackCount == 0));
            Assert.NotNull(expected);
            Assert.Equal(expected!.Value.Axis, best.Axis);
            Assert.Equal(expected.Value.Value, best.Value);
            Assert.Equal(expected.Value.Cost, best.Cost);
        }
        finally
        {
            EnbCrtRand.Shared = saved;
        }
    }

    [Fact]
    public void EqualCostsKeepTheEarlierTry()
    {
        var saved = EnbCrtRand.Shared;
        try
        {
            // Two triangles in a column along y, both flat in z: any plane gives the same two-sided cost or FLT_MAX.
            var b = Builder([new(0, 0, 0), new(1, 0, 0), new(0, 1, 0), new(0, 5, 0), new(1, 5, 0), new(0, 6, 0)],
                [0, 1, 2, 3, 4, 5]);
            EnbCrtRand.Shared = new EnbCrtRand();
            var best = b.ChooseSplit(2, [0, 1]);
            // replay: the first try that is not FLT_MAX wins, later equal ones do not replace it
            var replay = new EnbCrtRand();
            EnbAABTreeSplit? first = null;
            for (int t = 0; t < 2; t++)
            {
                int polygon = replay.Next() % 2;
                int vertex = b.Polygons[polygon * 3 + replay.Next() % 3];
                int axis = replay.Next() % 3;
                float value = axis == 0 ? b.Vertices[vertex].X : axis == 1 ? b.Vertices[vertex].Y : b.Vertices[vertex].Z;
                var record = b.ComputeSplitCost(2, [0, 1], axis, value);
                if (first is null && record.Cost < float.MaxValue) first = record;
            }
            if (first is { } f) Assert.Equal((f.Axis, f.Value), (best.Axis, best.Value));
            else Assert.Equal((0, 0, float.MaxValue), (best.FrontCount, best.BackCount, best.Cost));
        }
        finally
        {
            EnbCrtRand.Shared = saved;
        }
    }
}
