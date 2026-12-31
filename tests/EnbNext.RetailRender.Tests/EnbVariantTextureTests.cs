using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The recoloured texture table: 0048CF90 find, 0048CB40 make, 0094C150, and the CRT "%g" of the key
/// "#%s!H%gS%gV%g" (00B71F54) through _cftog 00A2E729 / $I10_OUTPUT 00A3F4C7.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbVariantTextureTests
{
    private static EnbW3DAssetManager Manager() => new() { Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() } };

    [InstalledRetailTheory]
    [InlineData(0.0, "0")]
    [InlineData(0.5, "0.5")]
    [InlineData(-0.25, "-0.25")]
    [InlineData((double)0.1f, "0.1")]
    [InlineData((double)-0.2f, "-0.2")]
    [InlineData((double)0.333333343f, "0.333333")]
    [InlineData(1.0, "1")]
    [InlineData(360.0, "360")]
    [InlineData(100000.0, "100000")]
    [InlineData(123456.0, "123456")]
    [InlineData(999999.0, "999999")]
    [InlineData(999999.5, "1e+006")]
    [InlineData(1234567.0, "1.23457e+006")]
    [InlineData(0.0001, "0.0001")]
    [InlineData(0.00012345678, "0.000123457")]
    [InlineData(0.00009999995, "0.0001")]
    [InlineData(0.00001, "1e-005")]
    [InlineData(-0.000015, "-1.5e-005")]
    [InlineData(1e100, "1e+100")]
    [InlineData(1e-300, "1e-300")]
    [InlineData(double.Epsilon, "4.94066e-324")]
    [InlineData(double.MaxValue, "1.79769e+308")]
    [InlineData(double.PositiveInfinity, "1.#INF")]
    [InlineData(double.NegativeInfinity, "-1.#INF")]
    [InlineData(0.0009765625, "0.000976563")]
    [InlineData(2.5, "2.5")]
    [InlineData(1.0000005, "1")]
    public void ThePercentGOfTheCrt(double value, string expected) => Assert.Equal(expected, EnbTableTexts.G(value));

    [InstalledRetailFact]
    public void TheNansPrintAsTheCrtNamesThem()
    {
        // __dtold drops the sign of a zero, so -0 prints as 0.
        Assert.Equal("0", EnbTableTexts.G(-0.0));
        // .NET's NaN is the negative quiet NaN 0xFFF8...: the CRT's indefinite.
        Assert.Equal("-1.#IND", EnbTableTexts.G(BitConverter.Int64BitsToDouble(unchecked((long)0xFFF8000000000000))));
        Assert.Equal("1.#QNAN", EnbTableTexts.G(BitConverter.Int64BitsToDouble(0x7FF8000000000000)));
        Assert.Equal("1.#SNAN", EnbTableTexts.G(BitConverter.Int64BitsToDouble(0x7FF0000000000001)));
    }

    // The exact binary value rounded half away from zero at six significant digits (BigInteger arithmetic), printed in
    // the %g forms; the CRT's 17-digit $I10_OUTPUT pass and its second rounding agree with it on every float of the grid.
    private static string Reference(double value)
    {
        if (value == 0) return "0";
        string sign = value < 0 ? "-" : "";
        long bits = BitConverter.DoubleToInt64Bits(Math.Abs(value));
        int be = (int)(bits >> 52);
        long frac = bits & 0xFFFFFFFFFFFFFL;
        BigInteger m = be == 0 ? frac : frac | 1L << 52;
        int e2 = (be == 0 ? 1 : be) - 1075;
        BigInteger num = e2 >= 0 ? m << e2 : m, den = e2 >= 0 ? BigInteger.One : BigInteger.One << -e2;
        bool AtLeast(int k) => k >= 0 ? num >= den * BigInteger.Pow(10, k) : num * BigInteger.Pow(10, -k) >= den;
        int x = (int)Math.Floor(Math.Log10(Math.Abs(value)));
        while (!AtLeast(x)) x--;
        while (AtLeast(x + 1)) x++;
        int scale = 5 - x;
        BigInteger sn = scale >= 0 ? num * BigInteger.Pow(10, scale) : num, sd = scale >= 0 ? den : den * BigInteger.Pow(10, -scale);
        BigInteger q = BigInteger.DivRem(sn, sd, out BigInteger rem);
        if (rem * 2 >= sd) q++;
        if (q == 1000000) { q = 100000; x++; }
        string d = q.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (x < -4 || x >= 6)
            return sign + (d[0] + "." + d[1..]).TrimEnd('0').TrimEnd('.') + "e" + (x < 0 ? "-" : "+") + Math.Abs(x).ToString("000", System.Globalization.CultureInfo.InvariantCulture);
        string f = x >= 0 ? d[..(x + 1)] + "." + d[(x + 1)..] : "0." + new string('0', -x - 1) + d;
        return sign + f.TrimEnd('0').TrimEnd('.');
    }

    [InstalledRetailFact]
    public void AGridOfFloatsAgreesWithTheExactRoundedDecimals()
    {
        var random = new Random(68);
        var bad = new List<string>();
        for (int i = 0; i < 20000; i++)
        {
            float f = i switch
            {
                < 7200 => (i - 3600) * 0.1f,
                < 9200 => (i - 8200) * 0.001f,
                _ => (float)((random.NextDouble() * 2 - 1) * Math.Pow(10, random.Next(-8, 9))),
            };
            string r = Reference(f), g = EnbTableTexts.G(f);
            if (r != g) bad.Add($"{BitConverter.SingleToInt32Bits(f):X8} {f:R} {r} {g}");
        }
        Assert.True(bad.Count == 0, bad.Count + ": " + string.Join("; ", bad.Take(12)));
    }

    [InstalledRetailFact]
    public void TheKeyIsTheLoweredNameAndTheThreeShifts()
        => Assert.Equal("#rock.tga!H30S0.5V-0.25", EnbTableTexts.Recolor("Rock.TGA", [30f, 0.5f, -0.25f]));

    [InstalledRetailFact]
    public void ARecolouredTextureIsMadeFromTheSourceAndFoundByItsKey()
    {
        var manager = Manager();
        var source = manager.GetTexture("Rock.TGA", 3, 2, true)!;
        source.MinFilter = 1; source.MagFilter = 2; source.SetMipFilter(3); source.AddressU = 1; source.AddressV = 0;
        float[] hsv = [30f, 0.5f, -0.25f];
        Assert.Null(manager.FindRecoloredTexture("rock.tga", hsv));
        var made = manager.RecolorTexture(source, hsv)!;
        Assert.NotSame(source, made);
        Assert.Equal(2, made.RefCount); // the constructor's and the table's + 1
        Assert.Equal("rock.tga", made.Name); // 0091DE00 stored the lowered name; 0048CB40 passes +0x38 as it is
        Assert.Equal((3, 2, true), (made.MipLevels, made.Format, made.AllowCompression));
        Assert.Equal((1, 2, 3, 1, 0), (made.MinFilter, made.MagFilter, made.MipFilter, made.AddressU, made.AddressV));
        Assert.Equal(hsv, made.HsvShift);
        Assert.Equal("", made.FullPath);
        var found = manager.FindRecoloredTexture("ROCK.tga", [30f, 0.5f, -0.25f]);
        Assert.Same(made, found);
        Assert.Equal(3, made.RefCount);
        Assert.Contains(made, manager.Textures());
        // The key is the entry's name; the source keeps its own entry.
        Assert.Contains(("#rock.tga!H30S0.5V-0.25", made), manager.NamedTextures());
        Assert.Same(source, manager.GetTexture("rock.tga", 3, 2, true));
    }

    [InstalledRetailFact]
    public void TheMakeDoesNotLookTheKeyUp()
    {
        var manager = Manager();
        var source = manager.GetTexture("a.tga", 0, 0, false)!;
        var first = manager.RecolorTexture(source, [1f, 0f, 0f])!;
        var second = manager.RecolorTexture(source, [1f, 0f, 0f])!;
        Assert.NotSame(first, second);
        // The later entry heads the bucket, so the find answers it.
        Assert.Same(second, manager.FindRecoloredTexture("a.tga", [1f, 0f, 0f]));
        Assert.Equal(3, manager.Textures().Count());
    }

    [Fact]
    public void NoTextureOrABangNameGivesNull()
    {
        var manager = Manager();
        Assert.Null(manager.RecolorTexture(null, [1f, 0f, 0f]));
        var bang = manager.GetTexture("!flat", 0, 0, false)!;
        Assert.Null(manager.RecolorTexture(bang, [1f, 0f, 0f]));
        Assert.Single(manager.Textures());
    }

    [InstalledRetailFact]
    public void ALongNameRunsOnIntoTheKey()
    {
        // 0048CF90's copy of a 0x100-byte name runs on into the key buffer (EnbW3DAssetManager.FrameKey); not found.
        var manager = Manager();
        Assert.Null(manager.FindRecoloredTexture(new string('a', 0x100), [0f, 0f, 0f]));
        Assert.Null(Record.Exception(() => manager.FindRecoloredTexture(new string('a', 0xFF), [0f, 0f, 0f])));
    }

    [InstalledRetailFact]
    public void TheReleaseFindsTheRecolouredKey()
    {
        var manager = Manager();
        var source = manager.GetTexture("c.tga", 0, 0, false)!;
        var made = manager.RecolorTexture(source, [0.5f, -0.25f, 0f])!;
        made.ReleaseRef();
        manager.ReleaseTextures([made]);
        Assert.Equal(0, made.RefCount);
        Assert.Equal([source], manager.Textures());
    }

    [Fact]
    public void TheShiftSetAgesReleasesAndStores()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        var texture = new EnbTextureClass(dx8, "t.tga", 0, 0, false)
        {
            InactivityTime = 100, AgedAt = 50, Loaded = true, Surface = new RecordingDX8Device.Texture(),
        };
        dx8.TextureClock = 120;
        texture.SetHsvShift([1f, 2f, 3f]);
        Assert.Equal((300u, 0u, 120u), (texture.AgeExtension, texture.AgedAt, texture.LastUsed));
        Assert.Null(texture.Surface);
        Assert.False(texture.Loaded);
        Assert.Equal([1f, 2f, 3f], texture.HsvShift);
        // +0x0F set keeps the surface and the time.
        var kept = new EnbTextureClass(dx8, "k.tga", 0, 0, false) { Byte0F = true, Loaded = true, Surface = new RecordingDX8Device.Texture() };
        uint lastUsed = kept.LastUsed;
        dx8.TextureClock = 500;
        kept.SetHsvShift([4f, 5f, 6f]);
        Assert.NotNull(kept.Surface);
        Assert.True(kept.Loaded);
        Assert.Equal(lastUsed, kept.LastUsed);
        Assert.Equal([4f, 5f, 6f], kept.HsvShift);
    }

    [InstalledRetailFact]
    public void ARecolouredTextureDecodesToTheShiftedPixels()
        => EnbTextureLoadTests.WithFiles((dx8, _, factory) =>
        {
            var pixels = new byte[4 * 4 * 4];
            for (int i = 0; i < 16; i++)
                BinaryPrimitives.WriteUInt32LittleEndian(pixels.AsSpan(i * 4), 0xFF000000u | (uint)(0x20 + i * 8) << 16 | (uint)(0x80 - i * 4) << 8 | (uint)(i * 0x0F));
            factory.Files["rock.tga"] = new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32, 0, pixels));
            var manager = EnbW3DAssetManager.Instance!;
            var source = manager.GetTexture("rock.tga", 1, 0, false)!;
            float[] hsv = [90f, 0.25f, 0.125f];
            var made = manager.RecolorTexture(source, hsv)!;
            source.LoadForeground();
            made.LoadForeground();
            var expected = new EnbTextureClass(dx8, "rock.tga", 1, 0, false);
            hsv.CopyTo(expected.HsvShift, 0);
            expected.LoadForeground();
            var plain = Assert.IsType<RecordingDX8Device.Texture>(source.Surface).Levels[0];
            var shifted = Assert.IsType<RecordingDX8Device.Texture>(made.Surface).Levels[0];
            Assert.Equal(Assert.IsType<RecordingDX8Device.Texture>(expected.Surface).Levels[0], shifted);
            Assert.NotEqual(plain, shifted);
            return 0;
        });
}
