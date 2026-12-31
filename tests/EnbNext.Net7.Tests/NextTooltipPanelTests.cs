using EnbNext.Assets;
using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>The panel of a tooltip is painted row by row where a row has one colour; each pixel is what the whole formula gives for it.</summary>
public sealed class NextTooltipPanelTests
{
    private static EnbColor32 At(int x, int y, int width, int height)
    {
        float radius = Math.Clamp(height * .12f, 3, 7), cx = width / 2f, cy = height / 2f;
        float qx = Math.Abs(x + .5f - cx) - (cx - radius), qy = Math.Abs(y + .5f - cy) - (cy - radius);
        float outside = MathF.Sqrt(Math.Max(qx, 0) * Math.Max(qx, 0) + Math.Max(qy, 0) * Math.Max(qy, 0)) + Math.Min(Math.Max(qx, qy), 0) - radius;
        float coverage = Math.Clamp(.5f - outside, 0, 1);
        if (coverage <= 0) return default;
        float t = Math.Clamp((y + .5f) / Math.Min(height, 48f), 0, 1), edge = Math.Clamp(1.2f + outside, 0, 1), rim = Math.Clamp(2.2f + outside, 0, 1) * (1 - edge);
        byte Of(float top, float bottom, float light, float dark)
        {
            float c = top + (bottom - top) * t;
            c += (light - c) * rim;
            c += (dark - c) * edge;
            return (byte)Math.Clamp(c, 0, 255);
        }

        return new(Of(30, 14, 96, 4), Of(40, 19, 118, 6), Of(78, 42, 186, 12), (byte)(coverage * 240));
    }

    [Theory]
    [InlineData(8, 8)]
    [InlineData(17, 40)]
    [InlineData(20, 90)]
    [InlineData(21, 90)]
    [InlineData(22, 90)]
    [InlineData(23, 31)]
    [InlineData(301, 27)]
    [InlineData(640, 480)]
    [InlineData(1283, 777)]
    public void EachPixelIsThatOfTheFormula(int width, int height)
    {
        // Another size between, so that the picture is a new one.
        EnbModernIcons.TooltipPanel(width + 1, height + 3);
        var made = EnbModernIcons.TooltipPanel(width, height);
        Assert.Equal((width, height), (made.Width, made.Height));
        var pixels = made.Pixels.Span;
        Assert.Equal(width * height, pixels.Length);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                if (pixels[y * width + x] != At(x, y, width, height)) Assert.Fail($"{x}, {y} of {width} x {height}: {pixels[y * width + x]}, not {At(x, y, width, height)}");
    }
}
