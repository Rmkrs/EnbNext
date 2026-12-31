namespace EnbNext.RetailRender.Tests;

// 0099C510's HSV shift is a stack float[3] (a span), not a per-call array.
public sealed class EnbRetailFaithfulThumbnailHsvTests
{
    private static byte[] Source() => [0x20, 0x40, 0x80, 0xFF, 0x10, 0x90, 0x30, 0xFF];

    [Fact]
    public void AStackShiftConvertsAsTheSameValuesInAnArray()
    {
        var fromArray = new byte[8];
        float[] array = [30f, 0.25f, 0.125f];
        EnbTextureLoadTask.ConvertSurfacePixels(fromArray, 2, 1, 8, 2, Source(), 2, 1, 8, 2, null, 0, false, array);
        var fromStack = new byte[8];
        Span<float> stack = stackalloc float[3];
        stack[0] = 30f; stack[1] = 0.25f; stack[2] = 0.125f;
        EnbTextureLoadTask.ConvertSurfacePixels(fromStack, 2, 1, 8, 2, Source(), 2, 1, 8, 2, null, 0, false, stack);
        Assert.Equal(fromArray, fromStack);
        Assert.NotEqual(Source(), fromStack);
    }

    [Fact]
    public void AZeroStackShiftCopiesUnchanged()
    {
        var dst = new byte[8];
        EnbTextureLoadTask.ConvertSurfacePixels(dst, 2, 1, 8, 2, Source(), 2, 1, 8, 2, null, 0, false, stackalloc float[3]);
        Assert.Equal(Source(), dst);
    }
}
