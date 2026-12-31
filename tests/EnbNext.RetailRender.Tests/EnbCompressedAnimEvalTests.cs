using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed unsafe class EnbCompressedAnimEvalTests
{
    private static uint F(float value) => BitConverter.SingleToUInt32Bits(value);

    private static EnbTimeCodedMotionChannelClass TimeCoded(int length, params ReadOnlySpan<uint> data) => EnbTestChannels.TimeCoded(length, data)->TimeCoded;

    [Fact]
    public void ATimeCodedVectorBlendsStepsAndHoldsTheLast()
    {
        var channel = TimeCoded(1, 0, F(1f), 10, F(3f), 20 | 0x80000000u, F(5f));
        Span<float> v = [0f];
        channel.EvaluateVector(5f, v);
        Assert.Equal(2f, v[0]);
        Assert.Equal(0, channel.Field18);
        // The next packet's code has the top bit: no blend.
        channel.EvaluateVector(15f, v);
        Assert.Equal(3f, v[0]);
        Assert.Equal(2, channel.Field18);
        channel.EvaluateVector(25f, v);
        Assert.Equal(5f, v[0]);
        Assert.Equal(4, channel.Field18);
        // Going back searches.
        channel.EvaluateVector(2.5f, v);
        Assert.Equal((3f - 1f) * 0.25f + 1f, v[0]);
        Assert.Equal(0, channel.Field18);
    }

    [Fact]
    public void TheSearchFindsThePacketHoldingTheFrame()
    {
        var data = new List<uint>();
        for (uint i = 0; i < 9; i++) { data.Add(i * 7); data.Add(F(i)); }
        var channel = TimeCoded(1, [.. data]);
        for (uint frame = 0; frame < 70; frame++)
            Assert.Equal((int)Math.Min(frame / 7, 8) * 2, channel.Search(frame));
    }

    [Fact]
    public void ATimeCodedQuaternionSlerpsBetweenKeys()
    {
        float h = MathF.Sqrt(0.5f);
        var channel = TimeCoded(4, 0, 0, 0, 0, F(1f), 8, 0, 0, F(h), F(h));
        var q = channel.EvaluateQuaternion(4f);
        Assert.Equal(EnbQuaternionSlerp.Slerp(Quaternion.Identity, new Quaternion(0, 0, h, h), 0.5f), q);
        Assert.Equal(new Quaternion(0, 0, h, h), channel.EvaluateQuaternion(9f));
    }

    // One component, 20 frames: initial 1.0, transition k adds +1, -1, +2 by k % 3, all with scale index 8 (1.0f).
    private static int Delta(int k) => (k % 3) switch { 0 => 1, 1 => -1, _ => 2 };
    private static float Value(int n) { float v = 1f; for (int k = 0; k < n; k++) v += Delta(k); return v; }

    private static EnbAdaptiveDeltaMotionChannelClass Adaptive()
    {
        var bytes = new byte[4 + 18 + 2];
        BitConverter.GetBytes(1f).CopyTo(bytes, 0);
        for (int block = 0; block < 2; block++)
        {
            int at = 4 + block * 9;
            bytes[at] = 8;
            for (int nibble = 0; nibble < 16; nibble++)
            {
                int k = block * 16 + nibble;
                int value = Delta(k) & 0xF;
                bytes[at + 1 + (nibble >> 1)] |= (byte)((nibble & 1) == 0 ? value : value << 4);
            }
        }
        var words = new uint[bytes.Length / 4];
        Buffer.BlockCopy(bytes, 0, words, 0, bytes.Length);
        return EnbTestChannels.Adaptive(20, words)->Adaptive;
    }

    [Fact]
    public void TheAdaptiveDecodeWalksItsCacheAsRetailDoes()
    {
        var channel = Adaptive();
        Assert.Equal(Value(5), channel.Decode(5, 0));
        Assert.Equal(5, channel.LastFrame);
        Assert.Equal(Value(6), channel.Decode(6, 0));
        Assert.Equal(Value(7), channel.Decode(7, 0));
        Assert.Equal(6, channel.LastFrame);
        Assert.Equal(Value(3), channel.Decode(3, 0));
        Assert.Equal(3, channel.LastFrame);
        // Further on, the cache's second frame (4) is stepped from the cached frame (3): one delta too many.
        Assert.Equal(Value(12) + Delta(3), channel.Decode(12, 0));
        // Past the frame count the last frame.
        var fresh = Adaptive();
        Assert.Equal(Value(19), fresh.Decode(40, 0));
        Assert.Equal(19, fresh.LastFrame);
    }

    [Fact]
    public void TheAdaptiveVectorBlendsTwoDecodedFrames()
    {
        var channel = Adaptive();
        Span<float> v = [0f];
        channel.EvaluateVector(2.25f, v);
        Assert.Equal(0.25f * (Value(3) - Value(2)) + Value(2), v[0]);
    }

    [Fact]
    public void TheFixedScalesComeBeforeTheFilterTable()
    {
        Assert.Equal(16, EnbAdaptiveDeltaMotionChannelClass.FixedScales.Length);
        Assert.Equal(1f, EnbAdaptiveDeltaMotionChannelClass.FixedScales[8]);
        Assert.Equal(0.1f, EnbAdaptiveDeltaMotionChannelClass.FixedScales[7]);
    }

    [Fact]
    public void TheBitChannelFindsTheLastCodeAtOrBeforeTheFrame()
    {
        var bits = *EnbTestChannels.Codes(0x80000000u, 5, 9 | 0x80000000u);
        Assert.True(bits.IsSet(0));
        Assert.True(bits.IsSet(4));
        Assert.False(bits.IsSet(5));
        Assert.Equal(1, bits.Field10);
        Assert.True(bits.IsSet(12));
        Assert.True(bits.IsSet(2));
    }

    [Fact]
    public void TheAnimationDispatchesByItsFlavor()
    {
        var set = new EnbCompressedNodeMotionStruct
        {
            X = EnbTestChannels.TimeCoded(1, 0, F(1f), 10, F(3f)), Y = EnbTestChannels.TimeCoded(1, 0, F(4f)),
            Visibility = EnbTestChannels.Codes(0x80000000u, 3),
        };
        var anim = new EnbHCompressedAnimClass { NumFrames = 11, NumPivots = 1, FrameRate = 15f, Flavor = 0 }.With(set);
        Assert.Equal((11, 15f, 1), (anim.GetNumFrames(), anim.GetFrameRate(), anim.GetNumPivots()));
        Assert.Equal(new Vector3(2f, 4f, 0f), anim.GetTranslation(0, 5f));
        Assert.Equal(Quaternion.Identity, anim.GetOrientation(0, 5f));
        var m = anim.GetTransform(0, 5f);
        Assert.Equal((1f, 2f, 4f, 0f), (m.M11, m.M14, m.M24, m.M34));
        Assert.True(anim.GetVisibility(0, 2.9f));
        Assert.False(anim.GetVisibility(0, 3.5f));
        anim.Flavor = 2;
        Assert.Equal(Vector3.Zero, anim.GetTranslation(0, 5f));
        anim.PivotChannels[0].Q = EnbTestChannels.TimeCoded(4, 0, F(0f), F(0f), F(1f), F(0f));
        Assert.Equal(Quaternion.Identity, anim.GetOrientation(0, 5f));
        Assert.Equal(EnbMatrix3D.Identity, anim.GetTransform(0, 5f));
        anim.Flavor = 0;
        Assert.Equal(new Quaternion(0f, 0f, 1f, 0f), anim.GetOrientation(0, 5f));
    }
}
