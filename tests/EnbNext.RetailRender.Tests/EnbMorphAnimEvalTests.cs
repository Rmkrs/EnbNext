using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed unsafe class EnbMorphAnimEvalTests
{
    private static EnbMotionChannelClass* Channel(int type, int length, params ReadOnlySpan<float> data) => EnbTestChannels.Motion(type, length, 0, data);

    // A pose animation over one pivot: frame 0 at x = 0, frame 1 at x = 10, frame 2 at x = 20; orientation identity at
    // 0, 90 degrees about z at 1 and 2.
    private static EnbHRawAnimClass Pose()
    {
        float h = MathF.Sqrt(0.5f);
        return new EnbHRawAnimClass
        {
            NumFrames = 3, NumPivots = 1,
        }.With(new EnbNodeMotionStruct { X = Channel(0, 1, 0f, 10f, 20f), Q = Channel(6, 4, 0, 0, 0, 1, 0, 0, h, h, 0, 0, h, h) });
    }

    private static EnbHMorphAnimClass Morph(EnbHAnimClass pose)
    {
        var keys = new EnbMorphKeyVectorClass();
        keys.Append(0, 0);
        keys.Append(10, 1);
        keys.Append(30, 2);
        var morph = new EnbHMorphAnimClass
        {
            FrameCount = 31, FrameRateBits = BitConverter.SingleToUInt32Bits(30f), ChannelCount = 1, PoseAnims = [pose], Keys = [keys],
        };
        morph.MakePivotChannel(1);
        return morph;
    }

    [Fact]
    public void TheCountsAndVisibility()
    {
        var morph = Morph(Pose());
        Assert.Equal((31, 30f, 1, true), (morph.GetNumFrames(), morph.GetFrameRate(), morph.GetNumPivots(), morph.GetVisibility(0, 5f)));
    }

    [Fact]
    public void TheKeysGiveTwoPoseFramesAndTheBlend()
    {
        var keys = Morph(Pose()).Keys![0];
        keys.Lookup(5f, out uint a, out uint b, out float f);
        Assert.Equal((0u, 1u, 0.5f), (a, b, f));
        keys.Lookup(20f, out a, out b, out f);
        Assert.Equal((1u, 2u, 0.5f), (a, b, f));
        Assert.Equal(1, keys.Field10);
        keys.Lookup(-1f, out a, out b, out f);
        Assert.Equal((0u, 0u, 0f), (a, b, f));
        keys.Lookup(30f, out a, out b, out f);
        Assert.Equal((2u, 2u, 0f), (a, b, f));
        for (int frame = 0; frame < 30; frame++) Assert.Equal(frame < 10 ? 0 : 1, keys.BinarySearch(frame));
    }

    [Fact]
    public void TranslationAndOrientationBlendThePoseFrames()
    {
        var morph = Morph(Pose());
        Assert.Equal(new Vector3(5f, 0f, 0f), morph.GetTranslation(0, 5f));
        Assert.Equal(new Vector3(15f, 0f, 0f), morph.GetTranslation(0, 20f));
        float h = MathF.Sqrt(0.5f);
        var q = morph.GetOrientation(0, 5f);
        Assert.Equal(EnbQuaternionSlerp.Slerp(Quaternion.Identity, new Quaternion(0, 0, h, h), 0.5f), q);
        var m = morph.GetTransform(0, 5f);
        Assert.Equal(EnbMatrix3D.FromQuaternion(q).M11, m.M11);
        Assert.Equal((5f, 0f, 0f), (m.M14, m.M24, m.M34));
    }
}
