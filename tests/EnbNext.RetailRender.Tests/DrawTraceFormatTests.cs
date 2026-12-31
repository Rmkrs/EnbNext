using EnbNext.DrawTrace;

namespace EnbNext.RetailRender.Tests;

public sealed class DrawTraceFormatTests
{
    private static DrawTraceRecord Draw(int ordinal, string? mesh, float shift = 0)
    {
        var world = new float[16];
        for (int i = 0; i < 16; i++) world[i] = i * 0.1f + shift;
        world[15] = 1f / 3f;
        return new DrawTraceRecord(ordinal, 1, "OrdinaryWorld", "Opaque", "Normal", 7, 0xABCDEF0123UL, mesh, "SHIP\tA",
            null, 3, "root/a\\b\nc", 2, 5, 1, true, world);
    }

    private static DrawTraceFile Sample(float shift = 0)
        => new("static-meshes", [
            new DrawTraceFrame(0, [new DrawTraceObject(0xABCDEF0123UL, "hlod", false, 2), new DrawTraceObject(1, "-", true, null)],
                [Draw(0, "BODY", shift), Draw(1, null, shift) with { Lod = null, Hidden = false, Pass = "-" }]),
            new DrawTraceFrame(1, [], []),
        ]);

    [Fact]
    public void RoundTripsEveryField()
    {
        var original = Sample();
        string text = original.Write();
        Assert.StartsWith("enbnext-draw-trace 1\nscene static-meshes\nframe 0\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", text, StringComparison.Ordinal);
        var parsed = DrawTraceFile.Parse(text);
        Assert.Equal(original.Scene, parsed.Scene);
        Assert.Equal(original.Frames.Count, parsed.Frames.Count);
        for (int f = 0; f < original.Frames.Count; f++)
        {
            Assert.Equal(original.Frames[f].Number, parsed.Frames[f].Number);
            Assert.Equal(original.Frames[f].Objects, parsed.Frames[f].Objects);
            Assert.Equal(original.Frames[f].Draws.Count, parsed.Frames[f].Draws.Count);
            for (int d = 0; d < original.Frames[f].Draws.Count; d++)
            {
                var e = original.Frames[f].Draws[d]; var a = parsed.Frames[f].Draws[d];
                Assert.Equal(e with { World = [] }, a with { World = [] });
                Assert.Equal(e.World, a.World);
            }
        }
        Assert.Null(DrawTraceComparer.FirstDifference(original, parsed, 0f));
        Assert.Equal(text, parsed.Write());
    }

    [Fact]
    public void RejectsUnknownVersion()
    {
        string text = Sample().Write().Replace("enbnext-draw-trace 1", "enbnext-draw-trace 2", StringComparison.Ordinal);
        var error = Assert.Throws<InvalidDataException>(() => DrawTraceFile.Parse(text));
        Assert.Contains("line 1", error.Message, StringComparison.Ordinal);
        string shortDraw = Sample().Write().Replace("\tBODY\t", "\t", StringComparison.Ordinal);
        Assert.Contains("line 6", Assert.Throws<InvalidDataException>(() => DrawTraceFile.Parse(shortDraw)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ComparerReportsFirstDifference()
    {
        var expected = Sample();
        Assert.Null(DrawTraceComparer.FirstDifference(expected, Sample(5e-5f)));
        string? difference = DrawTraceComparer.FirstDifference(expected, Sample(1e-2f));
        Assert.Equal("frame 0 draw 0 World[0]: expected '0', actual '0.01'", difference);
        var renamed = expected with { Frames = [expected.Frames[0] with { Draws = [expected.Frames[0].Draws[0], expected.Frames[0].Draws[1] with { MeshName = "WING" }] }, expected.Frames[1]] };
        Assert.Equal("frame 0 draw 1 MeshName: expected '-', actual 'WING'", DrawTraceComparer.FirstDifference(expected, renamed));
    }

    [Fact]
    public void KeepsReasonLines()
    {
        string plain = Sample().Write();
        var lines = plain.Split('\n').ToList();
        lines.Insert(1, "# reason: retail 0050E330 draws the body first (review trace x)");
        lines.Insert(6, "# reason: second line, between records");
        string text = string.Join('\n', lines);
        var parsed = DrawTraceFile.Parse(text);
        Assert.Equal([new DrawTraceReason(1, "# reason: retail 0050E330 draws the body first (review trace x)"),
            new DrawTraceReason(6, "# reason: second line, between records")], parsed.Reasons);
        Assert.Equal(text, parsed.Write());
        Assert.Null(DrawTraceComparer.FirstDifference(Sample(), parsed, 0f));
        Assert.Empty(DrawTraceFile.Parse(plain).Reasons);
        // No other comment form.
        lines[1] = "# note: not a reason";
        Assert.Contains("line 2", Assert.Throws<InvalidDataException>(() => DrawTraceFile.Parse(string.Join('\n', lines))).Message, StringComparison.Ordinal);
    }
}
