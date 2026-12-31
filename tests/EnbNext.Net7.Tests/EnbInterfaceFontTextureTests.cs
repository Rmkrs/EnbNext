using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The font text texture build 006D8DC0 with the shared surface DAT_00BE67C8, its clear 0094D800 and the
/// counters DAT_00BE67D0 / DAT_00BE67D4.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceFontTextureTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbTextStyleLoadFiles _files = new();
    private readonly EnbDX8Wrapper _dx8 = EnbTextStyleLoadFiles.Display(800, 600);

    public EnbInterfaceFontTextureTests()
    {
        var device = (EnbNext.RetailRender.Tests.RecordingDX8Device)_dx8.Device;
        device.DeviceCaps = device.DeviceCaps with { MaxTextureWidth = 256, MaxTextureHeight = 256, TextureCaps = 0x4000 };
        _dx8.Caps!.DeviceCaps = _dx8.Caps.DeviceCaps with { MaxTextureWidth = 256, MaxTextureHeight = 256, TextureCaps = 0x4000 };
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8, FileFactory = _files };
        EnbSharedTextSurface.Drop();
        EnbFontTextTexture.SharedSurfacesRemade = 0;
        EnbFontTextTexture.TexturesRemade = 0;
    }

    public void Dispose()
    {
        EnbSharedTextSurface.Drop();
        EnbW3DAssetManager.Instance = _saved;
    }

    private static byte[] Tga(int width, int height, Func<int, int, bool> opaque)
    {
        var bytes = new byte[18 + width * height * 4];
        bytes[2] = 2;
        bytes[12] = (byte)width;
        bytes[14] = (byte)height;
        bytes[16] = 32;
        bytes[17] = 0x28;
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
            if (opaque(x, y))
                new byte[] { 0xFF, 0xFF, 0xFF, 0xFF }.CopyTo(bytes, 18 + (y * width + x) * 4);
        return bytes;
    }

    private static byte[] Z(string s) => Encoding.ASCII.GetBytes(s + "\0");

    /// <summary>A strip font 4 pixels high: '!' two columns, '"' one, '#' three.</summary>
    private EnbInterfaceFont Strip(int spacing)
    {
        _files.AddBytes("strip.tga", Tga(64, 4, (x, y) => x is 1 or 2 or 5 or 8 or 9 or 10));
        return new EnbInterfaceFont("strip.tga", spacing, 1f);
    }

    private static int Side(EnbFontTextTexture holder) => holder.Texture!.GetSurfaceLevel(0)!.GetDescription().Width;

    [Fact]
    public void AFreeTextTakesTheSquareSideOrTheTexturesOwnWhenItIsWider()
    {
        var font = Strip(2);
        var holder = new EnbFontTextTexture();
        // fw = 4 + 3 + 5 = 12, fh = 4: ceil(sqrt(48)) = 7 -> 8; (8 / 4) * 8 >= 12; the texture's 32 is not below 8.
        Assert.True(holder.Build(font, Z("!\"#"), 0));
        Assert.Equal(32, holder.Size);
        Assert.Equal(0, EnbFontTextTexture.TexturesRemade);
        var (format, w, h) = EnbFontTextTexture.SharedSurface.GetDescription();
        Assert.Equal((7, 12, 4), (format, w, h));
        Assert.Equal("!\"#", Encoding.ASCII.GetString(holder.HeldText[..^1]));
        Assert.Same(font, holder.Font);
        Assert.Equal(2, font.RefCount);
        // The same text, font and no lines: nothing to do.
        Assert.False(holder.Build(font, Z("!\"#"), 0));
    }

    [Fact]
    public unsafe void TheEndOfAHolderLeavesNoPointerToItsText()
    {
        var holder = new EnbFontTextTexture();
        holder.Build(Strip(2), Z("!"), 0);
        Assert.True(holder.Text != null);
        holder.Destroy();
        Assert.True(holder.Text == null);
    }

    [Fact]
    public void GivenLinesTheSideIsThePowerOfTwoOfTheirHeightAndTheTextureIsMadeAgain()
    {
        var font = Strip(2);
        var holder = new EnbFontTextTexture();
        Assert.True(holder.Build(font, Z("!"), 3));
        Assert.Equal(16, holder.Size);
        Assert.Equal(1, EnbFontTextTexture.TexturesRemade);
        Assert.Equal(16, Side(holder));
        // Lines always build again.
        Assert.True(holder.Build(font, Z("!"), 3));
        Assert.Equal(1, EnbFontTextTexture.TexturesRemade);
    }

    [Fact]
    public void AWiderTextMakesTheSharedSurfaceAgain()
    {
        var font = Strip(2);
        var holder = new EnbFontTextTexture();
        holder.Build(font, Z("!"), 0);
        Assert.Equal(0, EnbFontTextTexture.SharedSurfacesRemade);
        holder.Build(font, Z("!!!!"), 0);
        Assert.Equal(1, EnbFontTextTexture.SharedSurfacesRemade);
        Assert.Equal(16, EnbFontTextTexture.SharedSurface.GetDescription().Width);
        // A narrower one keeps it.
        holder.Build(font, Z("!"), 0);
        Assert.Equal(1, EnbFontTextTexture.SharedSurfacesRemade);
    }

    [Fact]
    public void AnEmptyWidthFallsBackToTheSpaceThenToEight()
    {
        var reports = new List<(uint, uint, int)>();
        var saved = EnbRetailReport.DiagnosticManager;
        EnbRetailReport.DiagnosticManager = (channel, tag, file, line, format, text) => reports.Add((text, file, line));
        try
        {
            var spaced = Strip(2);
            var holder = new EnbFontTextTexture();
            holder.Build(spaced, null, 0);
            // The space is 0 + 2 wide.
            Assert.Equal(2, EnbFontTextTexture.SharedSurface.GetDescription().Width);
            EnbSharedTextSurface.Drop();
            var tight = Strip(0);
            holder.Build(tight, Z(""), 0);
            Assert.Equal(8, EnbFontTextTexture.SharedSurface.GetDescription().Width);
            Assert.Equal(1, spaced.RefCount);
            Assert.Equal(2, tight.RefCount);
        }
        finally
        {
            EnbRetailReport.DiagnosticManager = saved;
        }
        Assert.Equal([(0x00B92254u, 0x00B92870u, 0x5C), (0x00B92864u, 0x00B92870u, 0x72)], reports);
    }

    [Fact]
    public void TheClearZeroesEveryRow()
    {
        var surface = EnbSurfaceClass.Create(_dx8, 4, 2, 7);
        surface.WritePixels(Enumerable.Repeat((byte)0xAB, 16).ToArray());
        surface.Clear();
        var pixels = surface.ReadPixels(out _, out _, out _, false)!;
        Assert.Equal(new byte[pixels.Length], pixels.GetSpan().ToArray());
        pixels.Free();
    }

    [Fact]
    public void TheIntegerRootIsRoundedOnceToAFloat()
    {
        Assert.Equal(7f, EnbX87.SqrtI32(49));
        Assert.Equal((float)Math.Sqrt(48), EnbX87.SqrtI32(48));
        Assert.Equal(0f, EnbX87.SqrtI32(0));
        for (int n = 1; n < 5000; n += 7)
        {
            float f = EnbX87.SqrtI32(n);
            double e = Math.Abs((double)f * f - n);
            Assert.True(e <= Math.Abs((double)MathF.BitIncrement(f) * MathF.BitIncrement(f) - n));
            Assert.True(e <= Math.Abs((double)MathF.BitDecrement(f) * MathF.BitDecrement(f) - n));
        }
    }
}
