namespace EnbNext.RetailRender.Tests;

public sealed class EnbMapperPrecisionTests
{
    private static EnbDX8Wrapper Dx8(uint now)
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        dx8.SetSyncTime(now);
        return dx8;
    }

    [Fact]
    public void AddToFloatRoundsTheExactSumOnce()
    {
        // 1 + 2^-24 + 2^-60: a double sum lands on the float midpoint and rounds to even (1); the exact sum is above it.
        double b = Math.ScaleB(1.0, -24) + Math.ScaleB(1.0, -60);
        Assert.Equal(1f, (float)(1.0 + b));
        Assert.Equal(MathF.BitIncrement(1f), EnbX87.AddToFloat(1.0, b));
        Assert.Equal(1f, EnbX87.AddToFloat(1.0, Math.ScaleB(1.0, -24) - Math.ScaleB(1.0, -60)));
        Assert.Equal(3f, EnbX87.MulToFloat(1.5, 2f));
    }

    [Fact]
    public void TheSineTableRoundsItsArgumentToFloatBeforeTheSine()
    {
        float step = BitConverter.UInt32BitsToSingle(0x3BC90FDBu);
        for (int i = 0; i < 1024; i += 37)
        {
            float argument = i * step;
            Assert.Equal((float)Math.Sin(argument), EnbFastSineTable.Sines[i]);
        }
    }

    [Fact]
    public void RotateWrapsANegativeAngleWithOneRounding()
    {
        var m = new EnbRotateMapperClass(EnbMapperArgs.FromText("Speed=-1"), 0, 0);
        m.ComputeTextureMatrix(Dx8(100));
        float x = EnbX87.MulU32(100, m.Speed) + 0f;
        double r = (double)x % 6.2831854820251465;
        Assert.True(r < 0);
        Assert.Equal(EnbX87.AddToFloat(r, 6.2831855f), m.Angle);
    }

    [Fact]
    public void SineAndRandomRoundEachProductOfTheExtendedTranscendental()
    {
        var sine = new EnbSineMapperClass(EnbMapperArgs.FromText("UAmp=3\nUFreq=1\nVAmp=0.7"), 0, 0);
        var matrix = sine.ComputeTextureMatrix(Dx8(123));
        float acc = sine.Accumulated;
        Assert.Equal(EnbX87.MulToFloat(Math.Sin(acc * 1f + 0f * 3.1415927f), 3f), matrix.M13);
        Assert.Equal(EnbX87.MulToFloat(Math.Sin(acc * 1f + 0f * 3.1415927f), 0.7f), matrix.M23);

        var random = new EnbRandomMapperClass(EnbMapperArgs.FromText("UScale=1.3\nVScale=0.3"), 0, 0);
        var rm = random.ComputeTextureMatrix(Dx8(0));
        Assert.Equal(EnbX87.MulToFloat(Math.Cos(random.Angle), 1.3f), rm.M11);
        Assert.Equal(-EnbX87.MulToFloat(Math.Sin(random.Angle), 0.3f), rm.M12);
        Assert.Equal(EnbX87.MulToFloat(Math.Sin(random.Angle), 1.3f), rm.M21);
        Assert.Equal(EnbX87.MulToFloat(Math.Cos(random.Angle), 0.3f), rm.M22);
    }

    [Fact]
    public void TheStageCacheCountsEachDeviceCallItSends()
    {
        var dx8 = Dx8(0);
        var mapper = new EnbScaleTextureMapperClass(EnbMapperArgs.Empty, 0);
        int calls = dx8.CallCount, stageCalls = dx8.C00694;
        mapper.Apply(dx8, 1);
        // The texture transform (state 0x10) and the two stage states.
        Assert.Equal((3, 2), (dx8.CallCount - calls, dx8.C00694 - stageCalls));
        mapper.Apply(dx8, 1);
        // Unchanged stage states send nothing; the transform is sent again.
        Assert.Equal((4, 2), (dx8.CallCount - calls, dx8.C00694 - stageCalls));
    }
}
