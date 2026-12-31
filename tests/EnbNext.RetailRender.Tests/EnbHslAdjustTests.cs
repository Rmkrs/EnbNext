namespace EnbNext.RetailRender.Tests;

public sealed class EnbHslAdjustTests
{
    private static float[] Apply(float r, float g, float b, float h, float s, float v)
    {
        float[] rgb = [r, g, b];
        EnbHslAdjust.ApplyHslColorAdjustment(rgb, [h, s, v]);
        return rgb;
    }

    [Fact]
    public void GreyStaysGrey()
    {
        // max == min: s = 0, h = -1, so the hue and saturation shifts are not applied; v = max + adj[2].
        Assert.Equal([0.5f, 0.5f, 0.5f], Apply(0.5f, 0.5f, 0.5f, 30f, 0.4f, 0f));
        Assert.Equal([0.75f, 0.75f, 0.75f], Apply(0.5f, 0.5f, 0.5f, 0f, 0f, 0.25f));
        Assert.Equal([0f, 0f, 0f], Apply(0f, 0f, 0f, 0f, 0.5f, 0f));
    }

    [Fact]
    public void PureRedRoundTrips()
        => Assert.Equal([1f, 0f, 0f], Apply(1f, 0f, 0f, 0f, 0f, 0f));

    [Fact]
    public void TheSectorIsFloored()
    {
        // h = 50 deg: 50 * 0.016666668 = 0.8333, floor 0 (00A26D75 rounds down), f = 0.8333: case 0 (v, t, p).
        var rgb = Apply(1f, 5f / 6f, 0f, 0f, 0f, 0f);
        Assert.Equal(1f, rgb[0]);
        Assert.Equal(0.8333333f, rgb[1], 5);
        Assert.Equal(0f, rgb[2]);
    }

    [Fact]
    public void TheHueWrapsOnceEachWay()
    {
        // 0 + 370 -> 10 deg: i = 0, f = 0.1667: (v, t, p) = (1, f, 0).
        var up = Apply(1f, 0f, 0f, 370f, 0f, 0f);
        Assert.Equal(1f, up[0]);
        Assert.Equal(0.16666667f, up[1], 5);
        Assert.Equal(0f, up[2]);
        // 0 - 30 -> 330 deg: 330 * 0.016666668 = 5.5000005, floor 5 (00A26D75), f = 0.5: case 5 (v, p, q) = (1, 0, 1 - f).
        var down = Apply(1f, 0f, 0f, -30f, 0f, 0f);
        Assert.Equal(1f, down[0]);
        Assert.Equal(0f, down[1]);
        Assert.Equal(0.5f, down[2], 5);
    }

    [Fact]
    public void SaturationAndValueAreClamped()
    {
        // s + 1 clamps to 1, v + 1 clamps to 1; pure green keeps its hue.
        var green = Apply(0f, 0.5f, 0f, 0f, 1f, 1f);
        Assert.Equal((0f, 1f), (green[0], green[1]));
        Assert.Equal(0f, green[2], 5);
        // v below 0 clamps to 0: black.
        Assert.Equal([0f, 0f, 0f], Apply(0f, 0.5f, 0f, 0f, 0f, -1f));
    }

    [Fact]
    public void ThePackedWrapUsesTheByteScaleAndChop()
    {
        // 0xFF808080 grey through the 1/255 unpack and the chop x 255 repack comes back unchanged.
        Assert.Equal(0xFF808080u, EnbHslAdjust.AdjustArgb(0xFF808080u, [10f, 0.2f, 0f]));
        Assert.Equal(254, EnbHslAdjust.Chop255(0.99999994f));
    }
}
