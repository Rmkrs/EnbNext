using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed unsafe class EnbRawAnimEvalTests
{
    private static EnbMotionChannelClass* Channel(int type, int length, int first, params ReadOnlySpan<float> data) => EnbTestChannels.Motion(type, length, first, data);

    private static EnbHRawAnimClass Anim(int frames, EnbNodeMotionStruct set) => new EnbHRawAnimClass { NumFrames = frames, NumPivots = 1, FrameRate = 30f }.With(set);

    [Fact]
    public void TheCountsAreTheFields()
    {
        var anim = Anim(10, new EnbNodeMotionStruct());
        Assert.Equal((10, 30f, 1), (anim.GetNumFrames(), anim.GetFrameRate(), anim.GetNumPivots()));
    }

    [Fact]
    public void TranslationRoundsTheFrameAndBlendsToTheNext()
    {
        var anim = Anim(4, new EnbNodeMotionStruct { X = Channel(0, 1, 0, 0f, 10f, 20f, 30f), Z = Channel(2, 1, 1, 5f, 7f) });
        // 1.5 - 0.49999... rounds to 1; fraction 0.5.
        Assert.Equal(new Vector3(15f, 0f, 6f), anim.GetTranslation(0, 1.5f));
        // A whole frame takes that frame alone.
        Assert.Equal(new Vector3(20f, 0f, 7f), anim.GetTranslation(0, 2f));
        // Past the last frame the next frame wraps to 0; Z is outside its range there and gives 0.
        Assert.Equal(new Vector3((0f - 30f) * 0.25f + 30f, 0f, 0f), anim.GetTranslation(0, 3.25f));
        // Just under the half: 1.4999999 - 0.49999... is just under 1 and rounds to 1 (fraction just under 0.5).
        float f = 1.4999999f - 1f;
        Assert.Equal((10f - 0f) * 0f + (20f - 10f) * f + 10f, anim.GetTranslation(0, 1.4999999f).X);
    }

    [Fact]
    public void NoTranslationChannelsGiveZero()
        => Assert.Equal(Vector3.Zero, Anim(4, new EnbNodeMotionStruct()).GetTranslation(0, 1.3f));

    [Fact]
    public void AMissingOrientationIsIdentityAndAWholeFrameIsTheKey()
    {
        Assert.Equal(Quaternion.Identity, Anim(2, new EnbNodeMotionStruct()).GetOrientation(0, 0.7f));
        var anim = Anim(2, new EnbNodeMotionStruct { Q = Channel(6, 4, 0, 0f, 0f, 0f, 1f, 0f, 0f, 0.6f, 0.8f) });
        Assert.Equal(new Quaternion(0f, 0f, 0.6f, 0.8f), anim.GetOrientation(0, 1f));
        // Outside its range a type-6 channel gives (0, 0, 0, 1).
        var late = Anim(5, new EnbNodeMotionStruct { Q = Channel(6, 4, 3, 0f, 0f, 1f, 0f) });
        Assert.Equal(Quaternion.Identity, late.GetOrientation(0, 1f));
    }

    [Fact]
    public void TheSlerpFollowsTheTablePathAndTheLinearOne()
    {
        float h = MathF.Sqrt(0.5f);
        var a = Quaternion.Identity;
        var b = new Quaternion(0f, 0f, h, h);
        var mid = EnbQuaternionSlerp.Slerp(a, b, 0.5f);
        // About 22.5 degrees about z (table angle, table sines).
        Assert.Equal(MathF.Sin(MathF.PI / 8), mid.Z, 3);
        Assert.Equal(MathF.Cos(MathF.PI / 8), mid.W, 3);
        Assert.Equal((0f, 0f), (mid.X, mid.Y));
        // Equal keys blend linearly: (1 - t) a + t a.
        Assert.Equal(a, EnbQuaternionSlerp.Slerp(a, a, 0.3f));
        // A negative dot flips the second key.
        var flipped = EnbQuaternionSlerp.Slerp(a, Quaternion.Negate(b), 0.5f);
        Assert.Equal(mid, flipped);
        // The orientation of a fractional frame is the slerp of its two keys.
        var anim = Anim(2, new EnbNodeMotionStruct { Q = Channel(6, 4, 0, 0f, 0f, 0f, 1f, 0f, 0f, h, h) });
        Assert.Equal(mid, anim.GetOrientation(0, 0.5f));
    }

    [Fact]
    public void TheAcosTableIsBuiltFromTheFloatSteps()
    {
        Assert.Equal((float)Math.Acos(-1.0), EnbQuaternionSlerp.Acos[0]);
        Assert.Equal((float)Math.Acos(0.0), EnbQuaternionSlerp.Acos[512]);
        Assert.Equal((float)Math.Acos(511 / 512.0), EnbQuaternionSlerp.Acos[1023]);
    }

    [Fact]
    public void TheTransformPutsTheTranslationBesideTheRotation()
    {
        float h = MathF.Sqrt(0.5f);
        var set = new EnbNodeMotionStruct
        {
            X = Channel(0, 1, 0, 1f, 3f), Y = Channel(1, 1, 0, 2f, 2f),
            Q = Channel(6, 4, 0, 0f, 0f, 0f, 1f, 0f, 0f, h, h),
        };
        var anim = Anim(2, set);
        var whole = anim.GetTransform(0, 1f);
        Assert.Equal(EnbMatrix3D.FromQuaternion(new Quaternion(0f, 0f, h, h)).M11, whole.M11);
        Assert.Equal((3f, 2f, 0f), (whole.M14, whole.M24, whole.M34));
        var half = anim.GetTransform(0, 0.5f);
        var rotation = EnbMatrix3D.FromQuaternion(EnbQuaternionSlerp.Slerp(Quaternion.Identity, new Quaternion(0f, 0f, h, h), 0.5f));
        Assert.Equal((rotation.M11, rotation.M12, rotation.M21), (half.M11, half.M12, half.M21));
        Assert.Equal((2f, 2f, 0f), (half.M14, half.M24, half.M34));
    }

    [Fact]
    public void VisibilityReadsTheBitsAndTheDefault()
    {
        var set = new EnbNodeMotionStruct { Visibility = EnbTestChannels.Visible(2, 10, 0b0000_0101, 0b0000_0001) };
        var anim = Anim(20, set);
        Assert.True(anim.GetVisibility(0, 2.9f));
        Assert.False(anim.GetVisibility(0, 3f));
        Assert.True(anim.GetVisibility(0, 4f));
        Assert.True(anim.GetVisibility(0, 10f));
        Assert.False(anim.GetVisibility(0, 11f));
        Assert.True(Anim(2, new EnbNodeMotionStruct()).GetVisibility(0, 1f));
    }
}
