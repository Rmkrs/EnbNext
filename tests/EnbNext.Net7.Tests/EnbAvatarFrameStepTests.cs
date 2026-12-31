using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The avatar update's body animation step 00783620.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAvatarFrameStepTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbAvatarFrameStepTests() => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private sealed class Body : EnbRenderObjClass
    {
        public readonly List<string> Calls = [];
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Body();
        public override void SetAnimation(EnbHAnimClass? anim, float frame, int playMode)
            => Calls.Add($"9C {anim?.GetName()} {frame:R} {playMode}");
        public override void SetAnimation(EnbHAnimClass? anim0, float frame0, EnbHAnimClass? anim1, float frame1, float ratio)
            => Calls.Add($"98 {anim0?.GetName()} {frame0:R} {anim1?.GetName()} {frame1:R} {ratio:R}");
    }

    private sealed class Clip(string name, float rate, int frames) : EnbHAnimClass
    {
        public override string GetName() => name;
        public override int Load(EnbChunkLoadClass loader) => 0;
        public override int GetNumFrames() => frames;
        public override float GetFrameRate() => rate;
        public override System.Numerics.Vector3 GetTranslation(int pivot, float frame) => default;
        public override System.Numerics.Quaternion GetOrientation(int pivot, float frame) => default;
        public override EnbMatrix3D GetTransform(int pivot, float frame) => new();
        public override bool GetVisibility(int pivot, float frame) => true;
        public override int GetNumPivots() => 1;
        public override bool IsNodeMotionPresent(int pivot) => false;
    }

    private static (EnbClientAvatarObject, Body) Make(EnbHAnimClass? a0, EnbHAnimClass? a1 = null)
    {
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        var obj = new EnbClientAvatarObject(data, 0, 1, null);
        var body = new Body();
        obj.F2BC = body;
        obj.FC0[0] = a0;
        obj.FC0[1] = a1;
        obj.F238 = 2;
        return (obj, body);
    }

    [Fact]
    public void OneSlotAdvancesByRateTimesDtAndSetsTheBody()
    {
        var a = new Clip("a", 30f, 11);
        var (obj, body) = Make(a);
        obj.StepFrame(0.1f);
        float f = 30f * 0.1f + 0f;
        Assert.Equal(f, obj.FCC[0]);
        Assert.Equal(0, obj.FC8[0]);
        Assert.Equal([$"9C a {f:R} 0"], body.Calls);
    }

    [Fact]
    public void OneSlotSnapsToItsLastFrameAndIsMarkedDone()
    {
        var (obj, _) = Make(new Clip("a", 30f, 11));
        obj.FCC[0] = 9.5f;
        obj.StepFrame(0.1f);
        Assert.Equal((10f, (byte)1), (obj.FCC[0], obj.FC8[0]));
        obj.FCC[0] = 2f;
        obj.StepFrame(0.1f);
        Assert.Equal(2f, obj.FCC[0]);
    }

    [Fact]
    public void AnAbsoluteTargetBelowRunsBackwardAndBit2KeepsItUnmarked()
    {
        var (obj, _) = Make(new Clip("a", 30f, 11));
        obj.FDC[0] = 1 | 2;
        obj.FD4[0] = 4f;
        obj.FCC[0] = 6f;
        obj.StepFrame(0.1f);
        Assert.Equal((4f, (byte)0), (obj.FCC[0], obj.FC8[0]));
        obj.FDC[0] = 1;
        obj.FCC[0] = 8f;
        obj.StepFrame(0.1f);
        Assert.Equal((8f - 30f * 0.1f, (byte)0), (obj.FCC[0], obj.FC8[0]));
        obj.StepFrame(0.1f);
        Assert.Equal((4f, (byte)1), (obj.FCC[0], obj.FC8[0]));
    }

    [Fact]
    public void AFactorTargetIsClampedAndBit4SnapsTheFrame()
    {
        var (obj, _) = Make(new Clip("a", 30f, 11));
        obj.FDC[0] = 4;
        obj.FD4[0] = 0.5f;
        obj.FCC[0] = 1f;
        obj.StepFrame(0.1f);
        Assert.Equal((5f, (byte)1), (obj.FCC[0], obj.FC8[0]));
        obj.FC8[0] = 0;
        obj.FD4[0] = 3f;
        obj.StepFrame(0.1f);
        Assert.Equal(10f, obj.FCC[0]);
        obj.FC8[0] = 0;
        obj.FD4[0] = -2f;
        obj.StepFrame(0.1f);
        Assert.Equal(0f, obj.FCC[0]);
    }

    [Fact]
    public void TheFootstepPlaysAtATenthAndIsSkippedOnStateTwo()
    {
        var (obj, _) = Make(new Clip("a", 30f, 11));
        obj.F238 = 0;
        obj.F20C = 2;
        obj.StepFrame(0.1f);
        Assert.Equal(0, obj.F238);
        obj.F20C = 0;
        obj.FCC[0] = 0f;
        var saved = EnbRslSoundSystem.Create;
        var saved0 = EnbFootstepSounds.Walking[0];
        var played = new List<string?>();
        try
        {
            EnbFootstepSounds.Walking[0] = "step\0"u8.ToArray();
            EnbRslSoundSystem.Create = (name, m, mode, volume) => { played.Add($"{EnbRslSoundSystem.Text(name)} {m.M14} {mode} {volume}"); return null; };
            obj.F23C = 40;
            obj.F2F4 = 0;
            obj.F330[3] = 6f;
            obj.StepFrame(0.1f);
        }
        finally
        {
            EnbRslSoundSystem.Create = saved;
            EnbFootstepSounds.Walking[0] = saved0;
        }
        Assert.Equal(["step 6 2 1"], played);
        Assert.Equal(1, obj.F238);
        obj.FCC[0] = 0f;
        obj.F238 = 1;
        obj.StepFrame(0.1f);
        Assert.Equal(1, obj.F238);
    }

    [Fact]
    public void ASpeechCountBelowTheFrameSetsTheStateFlag()
    {
        var (obj, _) = Make(new Clip("a", 30f, 11));
        obj.F24C = 2;
        obj.StepFrame(0.1f);
        Assert.Equal(0, obj.F214);
        obj.QueueLine(7, "x\0"u8, 0);
        obj.FCC[0] = 0f;
        obj.StepFrame(0.1f);
        Assert.Equal(1, obj.F214);
    }

    [Fact]
    public void TwoSlotsBlendWithTheCosineEase()
    {
        var (obj, body) = Make(new Clip("a", 30f, 11), new Clip("b", 15f, 21));
        obj.F218 = 0.5f;
        obj.F21C = 0.5f;
        obj.StepFrame(0.1f);
        float left = 0.5f - 0.1f;
        float u = 1f - left / 0.5f;
        float w = (float)(1.0 - Math.Cos(u * 3.14159274f)) * 0.5f;
        Assert.Equal(left, obj.F21C);
        Assert.Equal([$"98 a {3f:R} b {1.5f:R} {w:R}"], body.Calls);
    }

    [Fact]
    public void TheBlendEndPromotesSlotOne()
    {
        var a = new Clip("a", 30f, 11);
        var b = new Clip("b", 15f, 21);
        var (obj, body) = Make(a, b);
        obj.F218 = 0.5f;
        obj.F21C = 0.05f;
        obj.FD4[1] = 2f;
        obj.FDC[1] = 1;
        obj.StepFrame(0.1f);
        Assert.Equal([$"98 a {3f:R} b {1.5f:R} {1f:R}"], body.Calls);
        Assert.Same(b, obj.FC0[0]);
        Assert.Null(obj.FC0[1]);
        Assert.Equal((1.5f, 2f, 1, (byte)0), (obj.FCC[0], obj.FD4[0], obj.FDC[0], obj.FC8[0]));
        Assert.Equal((0f, 0f, -1, (byte)0), (obj.FCC[1], obj.FD4[1], obj.FDC[1], obj.FC8[1]));
        Assert.Equal((0f, 0f), (obj.F218, obj.F21C));
    }

    [Fact]
    public void ATinyBlendTimeReportsLine0x91BAndUsesAHalfSecond()
    {
        var (obj, body) = Make(new Clip("a", 30f, 11), new Clip("b", 15f, 21));
        obj.F218 = 0f;
        obj.F21C = 0.3f;
        obj.StepFrame(0.1f);
        Assert.Equal([0x91B], _lines);
        Assert.Equal(0.5f, obj.F218);
        float left = 0.3f - 0.1f;
        float u = 1f - left / 0.5f;
        float w = (float)(Math.Sin((u - 0.5f) * 3.14159274f) + 1.0) * 0.5f;
        Assert.EndsWith($" {w:R}", body.Calls[0]);
    }
}
