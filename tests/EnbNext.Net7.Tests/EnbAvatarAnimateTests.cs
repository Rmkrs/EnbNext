using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The avatar frame update vt+0x1C4 00783B50 with 008190D0 / 00819280 / 008191E0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAvatarAnimateTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbAvatarAnimateTests() => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private static EnbClientAvatarObject Make()
    {
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        return new EnbClientAvatarObject(data, 0, 1, null);
    }

    [Fact]
    public void AnInactiveOrAlreadyStampedAvatarDoesNothing()
    {
        var obj = Make();
        obj.F204 = 0;
        obj.FE4 = EnbWW3D.FrameCount + 1;
        obj.AnimateFrame();
        Assert.Equal(EnbWW3D.FrameCount + 1, obj.FE4);
        obj.F204 = 1;
        obj.FE4 = EnbWW3D.FrameCount;
        obj.AnimateFrame();
        Assert.Empty(_lines);
    }

    [Fact]
    public void MissingObjectsStampTheFrameAndLogLine0x957()
    {
        var obj = Make();
        obj.F204 = 1;
        obj.FE4 = EnbWW3D.FrameCount + 1;
        obj.AnimateFrame();
        Assert.Equal(EnbWW3D.FrameCount, obj.FE4);
        Assert.Equal([0x957], _lines);
    }

    [Fact]
    public void TheFrameStepIsMillisecondsTimesAThousandthCappedAtAQuarter()
    {
        Assert.Equal((float)(100.0 * 0.001f), EnbClientAvatarObject.FrameStep(100, out bool c1));
        Assert.False(c1);
        Assert.Equal(0.25f, EnbClientAvatarObject.FrameStep(250, out bool c2));
        Assert.False(c2);
        Assert.Equal(0.25f, EnbClientAvatarObject.FrameStep(300, out bool c3));
        Assert.True(c3);
    }

    [Fact]
    public void Bit4TurnsTheMatrixAboutZAndHandsItToVt50()
    {
        var obj = Make();
        obj.F2BC = new EnbSegmentedLineClass(); // vt+0x50 0077D1E0 does nothing without a body
        obj.F2F8 = 4;
        obj.F2FC = 1f;
        obj.F330[3] = 7f;
        obj.StepMotion(0.1f, false);
        float t = 2f * 0.1f;
        float c = (float)Math.Cos(t);
        double s = Math.Sin(t);
        Assert.Equal((float)(0f * s) + 1f * c, obj.F330[0]);
        Assert.Equal(0f * c - (float)(1f * s), obj.F330[1]);
        Assert.Equal((float)(1f * s) + 0f * c, obj.F330[4]);
        Assert.Equal(1f * c - (float)(0f * s), obj.F330[5]);
        Assert.Equal(1f, obj.F330[10]);
        Assert.Equal(obj.F330[0], obj.Transform.M11);
        Assert.Equal(obj.F330[1], obj.Transform.M12);
        Assert.Equal(7f, obj.Transform.M14);
    }

    [Fact]
    public void Bit8TurnsTheOtherWayAndASlowWalkSlowsTheTurn()
    {
        var obj = Make();
        obj.F2F8 = 8;
        obj.F2FC = 0.125f;
        obj.StepMotion(0.1f, false);
        float t = 2f * 0.1f * (0.125f * 4f);
        Assert.Equal(0f * (float)Math.Cos(-t) - (float)(1f * Math.Sin(-t)), obj.F330[1]);
    }

    [Fact]
    public void AClampedFrameDoesNotTurn()
    {
        var obj = Make();
        obj.F2F8 = 4;
        obj.StepMotion(0.25f, true);
        Assert.Equal(new[] { 1f, 0, 0, 0, 0, 1f, 0, 0, 0, 0, 1f, 0 }, obj.F330);
    }

    [Fact]
    public void ForwardAcceleratesUpToTheWalkCapAndMovesAlongTheFirstColumn()
    {
        var obj = Make();
        obj.F2F8 = 1;
        obj.F20C = 1;
        obj.F2F4 = 0;
        obj.F308 = 0f;
        obj.F330[3] = 5f;
        obj.StepMotion(0.1f, false);
        float v = 30f * 0.1f + 0f;
        Assert.Equal(v, obj.F308);
        Assert.Equal(1f * v * 0.1f, obj.F360);
        Assert.Equal(0f, obj.F364);
        Assert.Equal(1f * v * 0.1f + 5f, obj.F330[3]);
        obj.F308 = 9f;
        obj.StepMotion(0.1f, false);
        Assert.Equal(10f, obj.F308);
        obj.F2F4 = 1;
        obj.F308 = 24f;
        obj.StepMotion(0.1f, false);
        Assert.Equal(25f, obj.F308);
    }

    [Fact]
    public void BackwardFloorsAtMinusTen()
    {
        var obj = Make();
        obj.F2F8 = 2;
        obj.F20C = 1;
        obj.F308 = -9f;
        obj.StepMotion(0.1f, false);
        Assert.Equal(-10f, obj.F308);
        Assert.Equal(1f * -10f * 0.1f, obj.F360);
    }

    [Fact]
    public void MovingOutOfTheStandStateRequestsState2()
    {
        var obj = Make();
        obj.F2F8 = 1;
        obj.F20C = 2;
        obj.F210 = 0;
        obj.F308 = 1f;
        obj.StepMotion(0.1f, false);
        Assert.Equal(0, obj.F20C);
        Assert.Equal(1, obj.F214);
        Assert.Equal(2, obj.F208);
        Assert.Equal(1f, obj.F308);
    }

    [Fact]
    public void WithoutInputTheSpeedDecaysToZero()
    {
        var obj = Make();
        obj.F2F8 = 0;
        obj.F308 = 2f;
        obj.StepMotion(0.1f, false);
        Assert.Equal(0f, obj.F308);
        obj.F308 = -1f;
        obj.StepMotion(0.01f, false);
        Assert.Equal(30f * 0.01f + -1f, obj.F308);
    }

    [Fact]
    public void TheSideSpeedAndTurnRateClamp()
    {
        var obj = Make();
        obj.F2F8 = 0x10 | 0x40;
        obj.F30C = -0.75f;
        obj.F300 = 1f;
        obj.F304 = 1f;
        obj.F310 = 0f;
        obj.StepMotion(0.1f, false);
        Assert.Equal(-0.8f, obj.F30C);
        Assert.Equal(0f - 2f * 1f * 0.1f, obj.F310);
        obj.F2F8 = 0x20 | 0x80;
        obj.F30C = 0.35f;
        obj.StepMotion(0.1f, false);
        Assert.Equal(0.4f, obj.F30C);
        Assert.Equal(2f * 1f * 0.1f + (0f - 2f * 1f * 0.1f), obj.F310);
    }

    [Fact]
    public void TheIdleClockAndTheBlendClockStep()
    {
        var obj = Make();
        obj.F231 = 1;
        obj.F22C = 3f;
        obj.F233 = 0;
        obj.StepTimers(0.02f);
        Assert.Equal(0f, obj.F22C);
        obj.F231 = 0; obj.F232 = 0; obj.F208 = 0; obj.F210 = 0; obj.F230 = 1;
        obj.F233 = 1; obj.F29C = 0; obj.F29D = 0;
        obj.F228 = 0.04f;
        obj.StepTimers(0.02f);
        Assert.Equal(0.02f, obj.F22C);
        float t = 0.02f + 0.04f;
        Assert.Equal(t - 1f * 0.05f, obj.F228);
        obj.F228 = 0f;
        obj.StepTimers(0.02f);
        Assert.Equal(0.02f, obj.F228);
    }

    [Fact]
    public void TheNameCountdownRunsDownAndCallsThePlayerAtZero()
    {
        var obj = Make();
        obj.F2EC = null;
        obj.F2F0 = 1f;
        obj.StepNameCountdown(0.1f);
        Assert.Equal(1f, obj.F2F0);
        obj.F2EC = "x";
        obj.StepNameCountdown(0.1f);
        Assert.Equal(1f - 0.1f, obj.F2F0);
        obj.F2F0 = 0.05f;
        // At zero: 006ACF50(DAT_00BE66C8, +0x2EC): the unknown step is reported (0xBE); +0x2F0 = 60.
        var savedTutorial = EnbTutorialManager.Current;
        try
        {
            EnbTutorialManager.SetCurrent(new EnbTutorialManager(new EnbIniTestDocs.TextFiles("")));
            _lines.Clear();
            obj.StepNameCountdown(0.1f);
            Assert.Equal(60f, obj.F2F0);
            Assert.Equal([0xBE], _lines);
        }
        finally
        {
            EnbTutorialManager.Current = savedTutorial;
        }
    }

    [Fact]
    public void TheStateStepRunsByTheStateNumber()
    {
        var obj = Make();
        obj.F214 = 1;
        obj.F248 = 9;
        obj.F208 = 0;
        obj.F204 = 2;
        obj.StepState();
        Assert.Equal(0, obj.F214);
        Assert.Equal(0, obj.F248);
        Assert.Equal(0, obj.F204);
        obj.F208 = 5;
        obj.StepState();
        // 1 / 2 / 3 run 00782200 / 007826A0 / 00782850 (EnbAvatarStateStepTests); without a personality the
        // NLP lookups fault as in retail.
        obj.F208 = 1;
        obj.StepState();
        Assert.Equal(0, obj.F208);
        obj.F208 = 3;
        Assert.Throws<NullReferenceException>(obj.StepState);
    }

    [Fact]
    public void TheHeadPickShowsTheBaseHeadOutsideTheWindow()
    {
        var obj = Make();
        obj.PickHead();
        var special = new EnbNullRenderObjClass("S");
        var head = new EnbNullRenderObjClass("H");
        obj.F2E4 = special;
        obj.F2B8 = head;
        Assert.False(EnbClientDateWindow.Instance().Decide());
        obj.PickHead();
        Assert.True(special.IsHidden());
        Assert.False(head.IsHidden());
    }

    private static int At(int y, int m, int d, int h) => (int)new DateTimeOffset(y, m, d, h, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();

    [Fact]
    public void TheDateWindowRunsFromOctober30At17ToNovember3At17InUtc()
    {
        var w = new EnbClientDateWindow();
        Assert.Equal(1, w.Undecided);
        w.Time = At(1999, 10, 31, 12);
        Assert.True(w.Within(10, 30, 17, 11, 3, 17));
        w.Time = At(1999, 10, 30, 16);
        Assert.False(w.Within(10, 30, 17, 11, 3, 17));
        w.Time = At(1999, 10, 30, 17);
        Assert.True(w.Within(10, 30, 17, 11, 3, 17));
        w.Time = At(1999, 11, 3, 17);
        Assert.True(w.Within(10, 30, 17, 11, 3, 17));
        w.Time = At(1999, 11, 3, 18);
        Assert.False(w.Within(10, 30, 17, 11, 3, 17));
        w.Time = At(1999, 12, 1, 0);
        Assert.False(w.Within(10, 30, 17, 11, 3, 17));
    }

    [Fact]
    public void TheDecisionIsTakenOnceAndANegativeTimeReportsLine0x21()
    {
        var w = new EnbClientDateWindow { Time = At(2001, 11, 1, 0) };
        Assert.True(w.Decide());
        Assert.Equal(0, w.Undecided);
        w.Time = At(2001, 1, 1, 0);
        Assert.True(w.Decide());
        var n = new EnbClientDateWindow { Time = -1 };
        Assert.False(n.Decide());
        Assert.Equal([0x21], _lines);
    }
}
