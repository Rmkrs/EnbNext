using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>The variants' HSV helpers: the unpack 0048FFB0 and the two shift-step forms of 0048D850 / 0048DD00 /
/// 0048E0F0, next to ConvertRgbToHsl 00490150 / ConvertHslToRgb 004902D0 / 0048F3A0.</summary>
public sealed class EnbHsvConvertTests
{
    private const float K = EnbHslAdjust.ByteScale;

    [Fact]
    public void UnpackGivesRgbaFromBytesTwoOneZeroThree()
    {
        Span<float> c = stackalloc float[4];
        EnbHslAdjust.Unpack(c, 0x80FF4001);
        Assert.Equal(new[] { 0xFF * K, 0x40 * K, 1 * K, 0x80 * K }, c.ToArray());
        Assert.Equal(1f, 0xFF * K);
    }

    [Fact]
    public void TheShiftAddsWrapsAndClamps()
    {
        float[] hsv = [350f, 0.5f, 0.5f];
        EnbHslAdjust.ShiftHsv(hsv, [20f, 0.7f, 0.7f]);
        Assert.Equal(new[] { 350f + 20f - 360f, 1f, 1f }, hsv);
        hsv = [10f, 0.5f, 0.5f];
        EnbHslAdjust.ShiftHsv(hsv, [-20f, -0.7f, -0.7f]);
        Assert.Equal(new[] { 10f - 20f + 360f, 0f, 0f }, hsv);
        // A grey (h -1): only v moves, then h -1 + 360.
        hsv = [-1f, 0f, 0.25f];
        EnbHslAdjust.ShiftHsvInline(hsv, [90f, 0.5f, 0.25f]);
        Assert.Equal(new[] { 359f, 0f, 0.5f }, hsv);
        // Unordered s / v go to 0 in both forms; a NaN h is not shifted and stays NaN.
        hsv = [float.NaN, float.NaN, float.NaN];
        EnbHslAdjust.ShiftHsv(hsv, [1f, 1f, 1f]);
        Assert.True(float.IsNaN(hsv[0]));
        Assert.Equal((0f, 0f), (hsv[1], hsv[2]));
        hsv = [5f, 0.5f, float.NaN];
        EnbHslAdjust.ShiftHsvInline(hsv, [1f, 0f, 0f]);
        Assert.Equal(new[] { 6f, 0.5f, 0f }, hsv);
    }

    [Fact]
    public void TheTwoFormsAgreeAndMatch004904B0OnAGrid()
    {
        float[][] shifts = [[0f, 0f, 0f], [30f, 0.25f, -0.125f], [-200f, -0.5f, 0.5f], [400f, 2f, -2f]];
        int checkedCount = 0;
        for (int r = 0; r <= 255; r += 17)
            for (int g = 0; g <= 255; g += 17)
                for (int b = 0; b <= 255; b += 51)
                    foreach (var shift in shifts)
                    {
                        float[] rgb = [r * K, g * K, b * K];
                        float[] hsv = new float[3];
                        EnbHslAdjust.ConvertRgbToHsl(hsv, rgb);
                        float[] inline = (float[])hsv.Clone();
                        EnbHslAdjust.ShiftHsv(hsv, shift);
                        EnbHslAdjust.ShiftHsvInline(inline, shift);
                        Assert.Equal(hsv, inline);
                        float[] viaSteps = (float[])rgb.Clone();
                        EnbHslAdjust.ConvertHslToRgb(viaSteps, hsv);
                        float[] viaApply = (float[])rgb.Clone();
                        EnbHslAdjust.ApplyHslColorAdjustment(viaApply, shift);
                        Assert.True(viaSteps.SequenceEqual(viaApply),
                            $"({r}, {g}, {b}) by ({shift[0]}, {shift[1]}, {shift[2]}): {string.Join(", ", viaSteps)} vs {string.Join(", ", viaApply)}");
                        checkedCount++;
                    }
        Assert.True(checkedCount > 1000);
    }
}
