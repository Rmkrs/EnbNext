using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The avatar update's head-noise step 007854B0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAvatarHeadNoiseTests
{
    private const double Degree = 0.017453293005625408;

    private sealed class Body : EnbRenderObjClass
    {
        public readonly List<string> Calls = [];
        public EnbMatrix3D Last;
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Body();
        public override int GetBoneIndex(ReadOnlySpan<char> name) { Calls.Add("bone " + name.ToString()); return 7; }
        public override void CaptureBone(int index) => Calls.Add("capture " + index);
        public override void ControlBone(int index, in EnbMatrix3D transform, bool worldTranslation)
        {
            Calls.Add("control " + index + " " + worldTranslation);
            Last = transform;
        }
    }

    private static (EnbClientAvatarObject, Body) Make()
    {
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        var obj = new EnbClientAvatarObject(data, 0, 1, null);
        var body = new Body();
        obj.F2BC = body;
        obj.F230 = 1;
        return (obj, body);
    }

    [Fact]
    public void WithoutTheFlagNothingRuns()
    {
        var (obj, body) = Make();
        obj.F230 = 0;
        obj.StepHead(0.5f);
        Assert.Equal(0f, obj.F260);
        Assert.Empty(body.Calls);
    }

    [Fact]
    public void LessThanATwentiethOnlyCarriesTheTime()
    {
        var (obj, body) = Make();
        obj.StepHead(0.01f);
        Assert.Equal(0.01f + 0f, obj.F260);
        Assert.Equal(0, obj.F26C);
        Assert.Empty(body.Calls);
    }

    [Fact]
    public void ADueTickDrawsTheRandomPullAndControlsTheHeadBone()
    {
        var (obj, body) = Make();
        uint state = EnbGameRandom.Bdbb84.Seed;
        obj.StepHead(0.06f);
        int next = EnbTestRandom.Next(ref state, 5, 30);
        int pullPitch = EnbTestRandom.Next(ref state, -10, 10);
        int pullYaw = EnbTestRandom.Next(ref state, -5, 5);
        Assert.Equal(state, EnbGameRandom.Bdbb84.Seed);
        Assert.Equal((next, 1), (obj.F270, obj.F26C));
        Assert.Equal(((float)pullPitch, (float)pullYaw), (obj.F264, obj.F268));
        Assert.Equal(0.06f - 0.05f, obj.F260);
        float pitch = 0f * 0.95f + (pullPitch + 0f) * 0.05f;
        float yaw = 0f * 0.95f + (pullYaw + 0f) * 0.05f;
        Assert.Equal((pitch, yaw), (obj.F254, obj.F25C));
        Assert.Equal(["bone K_Head", "capture 7", "control 7 False"], body.Calls);
        float p = (float)(pitch * Degree), y = (float)(yaw * Degree);
        float c1 = (float)Math.Cos(p), s1 = (float)Math.Sin(p), c2 = (float)Math.Cos(y), s2 = (float)Math.Sin(y);
        var m = body.Last;
        Assert.Equal((c2 * c1, -s1, c1 * s2, 0f), (m.M11, m.M12, m.M13, m.M14));
        Assert.Equal((s1 * c2, c1, s1 * s2, 0f), (m.M21, m.M22, m.M23, m.M24));
        Assert.Equal((0f * c2 - s2, 0f, 0f * s2 + c2, 0f), (m.M31, m.M32, m.M33, m.M34));
    }

    [Fact]
    public void ANotYetDueTickKeepsThePullAndStepsOncePerTwentieth()
    {
        var (obj, _) = Make();
        obj.F26C = 1; obj.F270 = 5;
        obj.F264 = 2f; obj.F268 = -1f; obj.F250 = 1f; obj.F258 = 0.5f;
        obj.F254 = 10f; obj.F25C = -4f;
        uint state = EnbGameRandom.Bdbb84.Seed;
        obj.StepHead(0.1f);
        Assert.Equal(state, EnbGameRandom.Bdbb84.Seed);
        Assert.Equal((2, 5), (obj.F26C, obj.F270));
        float a = (2f + 1f) * 0.05f, b = (-1f + 0.5f) * 0.05f;
        float pitch = 10f, yaw = -4f;
        for (int i = 0; i < (int)(0.1f * 20f); i++)
        {
            pitch = pitch * 0.95f + a;
            yaw = yaw * 0.95f + b;
        }
        Assert.Equal((pitch, yaw), (obj.F254, obj.F25C));
    }
}
