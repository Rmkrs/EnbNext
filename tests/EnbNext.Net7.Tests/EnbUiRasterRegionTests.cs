using EnbNext.Assets;
using EnbNext.Presentation;

namespace EnbNext.Net7.Tests;

public sealed class EnbUiRasterRegionTests
{
    [Fact]
    public void RegionEqualsTheRasterOfTheCroppedPixels()
    {
        const int width = 7, height = 5;
        var source = new EnbColor32[width * height];
        for (int i = 0; i < source.Length; i++) source[i] = new((byte)i, (byte)(i * 3), (byte)(i * 7), (byte)(255 - i));
        var crop = new EnbColor32[3 * 2];
        for (int y = 0; y < 2; y++) for (int x = 0; x < 3; x++) crop[y * 3 + x] = source[(y + 2) * width + x + 4];
        var region = EnbTextureImage.CreateRuntimeArgb8(source, width, 4, 2, 7, 4);
        Assert.Equal(EnbTextureImage.CreateRuntimeArgb8(3, 2, crop).Pixels.ToArray(), region.Pixels.ToArray());
        Assert.Equal((3, 2), (region.Width, region.Height));
        Assert.Throws<ArgumentException>(() => EnbTextureImage.CreateRuntimeArgb8(source, width, 5, 0, 8, 1));
    }
}
