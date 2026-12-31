using System.Buffers.Binary;
using System.Text;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbTargaImageTests
{
    private static byte[] Tga(byte imageType, short w, short h, byte bpp, byte descriptor = 0, byte idLength = 0,
        byte colorMapType = 0, short cmStart = 0, short cmLength = 0, byte cmBits = 0, byte[]? body = null)
    {
        var header = new byte[0x12];
        header[0] = idLength; header[1] = colorMapType; header[2] = imageType;
        BinaryPrimitives.WriteInt16LittleEndian(header.AsSpan(3), cmStart);
        BinaryPrimitives.WriteInt16LittleEndian(header.AsSpan(5), cmLength);
        header[7] = cmBits;
        BinaryPrimitives.WriteInt16LittleEndian(header.AsSpan(12), w);
        BinaryPrimitives.WriteInt16LittleEndian(header.AsSpan(14), h);
        header[16] = bpp; header[17] = descriptor;
        // Padded to the 0x1A-byte footer 009D2980 reads from the end.
        byte[] file = [.. header, .. body ?? []];
        return file.Length >= 0x1A ? file : [.. file, .. new byte[0x1A - file.Length]];
    }

    private static (EnbTargaImage Image, TestFileFactory Factory) Reader(byte[] file)
    {
        var factory = new TestFileFactory();
        factory.Files["a.tga"] = new ByteFile(file);
        return (new EnbTargaImage(factory), factory);
    }

    private static readonly byte[] TwoByTwo = [.. Enumerable.Range(1, 16).Select(i => (byte)i)];

    [Fact]
    public void AFlippedTrueColourImage()
    {
        var (image, factory) = Reader(Tga(2, 2, 2, 32, 0x20, body: TwoByTwo));
        Assert.Equal(0, image.Load("a.tga", 1, false));
        Assert.Equal((2, (short)2, (short)2, (byte)32), (image.ImageType, image.Width, image.Height, image.BitsPerPixel));
        Assert.Equal([9, 10, 11, 12, 13, 14, 15, 16, 1, 2, 3, 4, 5, 6, 7, 8], image.Pixels.ToArray());
        Assert.Equal(0, image.Descriptor & 0x20);
        Assert.Null(image.File);
        Assert.True(factory.Returned > 0);
        var (swapped, _) = Reader(Tga(2, 2, 2, 32, 0x20, body: TwoByTwo));
        Assert.Equal(0, swapped.Load("a.tga", 1, true));
        Assert.Equal([12, 11, 10, 9, 16, 15, 14, 13, 4, 3, 2, 1, 8, 7, 6, 5], swapped.Pixels.ToArray());
    }

    [Fact]
    public void SeekFailureStillReadsTheHeader()
    {
        var factory = new TestFileFactory();
        // 0x1A bytes: the footer seek lands on 0, so the header read after the failed footer read gets the real header.
        // The first read (the footer) comes back empty.
        factory.Files["a.tga"] = new ByteFile(Tga(2, 7, 5, 24, 0x20)) { ShortReads = 1 };
        var image = new EnbTargaImage(factory) { Width = 99 };
        Assert.Equal(-2, image.Open("a.tga", 0));
        Assert.Equal((2, (short)7, (short)5, (byte)24, (byte)0x20),
            (image.ImageType, image.Width, image.Height, image.BitsPerPixel, image.Descriptor));
        Assert.Null(image.File);
    }

    [Fact]
    public void FileFormats()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make(), BitDepth = 32 };
        dx8.Caps!.TextureFormats[3] = true;
        var (rgb, _) = Reader(Tga(2, 1, 1, 24, body: [1, 2, 3]));
        Assert.Equal(0, rgb.Open("a.tga", 0));
        EnbTargaImage.GetTextureFormat(dx8, rgb, out int chosen, out int file, out int bytes);
        Assert.Equal((3, 1, 3), (chosen, file, bytes));
        var (grey, _) = Reader(Tga(3, 1, 1, 8, body: [1]));
        Assert.Equal(0, grey.Open("a.tga", 0));
        EnbTargaImage.GetTextureFormat(dx8, grey, out _, out file, out bytes);
        Assert.Equal((0xE, 1), (file, bytes));
    }

    [Fact]
    public void APaletteGoesToItsStart()
    {
        var (image, _) = Reader(Tga(1, 1, 1, 8, colorMapType: 1, cmStart: 2, cmLength: 2, cmBits: 24, body: [1, 2, 3, 4, 5, 6, 0]));
        var palette = new byte[12];
        Assert.Equal(0, image.ReadPixels("a.tga", palette, null, false));
        Assert.Equal([0, 0, 0, 0, 0, 0, 1, 2, 3, 4, 5, 6], palette);
    }

    [Fact]
    public void RleAndMissingFiles()
    {
        var (rle, _) = Reader(Tga(9, 1, 1, 32, body: [0x80, 1, 2, 3, 4]));
        Assert.Equal(0, rle.Load("a.tga", 1, false));
        Assert.Equal([1, 2, 3, 4], rle.Pixels.ToArray());
        Assert.Equal(-1, new EnbTargaImage(new TestFileFactory()).Load("b.tga", 1, false));
    }

    [Fact]
    public void TheExtensionFooterAndTheIdSkip()
    {
        byte[] image = Tga(2, 1, 1, 32, idLength: 3, body: [7, 7, 7, 1, 2, 3, 4]);
        var extension = Enumerable.Range(0, 0x1EF).Select(i => (byte)(i * 3)).ToArray();
        var footer = new byte[0x1A];
        BinaryPrimitives.WriteUInt32LittleEndian(footer, (uint)image.Length);
        Encoding.ASCII.GetBytes("TRUEVISION-XFILE.").CopyTo(footer, 8);
        var (reader, _) = Reader([.. image, .. extension, .. footer]);
        Assert.Equal(0, reader.Load("a.tga", 1, false));
        Assert.Equal(8u, reader.Flags & 8);
        Assert.Equal(extension, reader.Extension);
        Assert.Equal([1, 2, 3, 4], reader.Pixels.ToArray());
    }
}
