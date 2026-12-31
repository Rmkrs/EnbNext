using System.Buffers.Binary;

namespace EnbNext.RetailRender.Tests;

/// <summary>009D3520 (the RLE decode), 009D3320 (the mirror) and 009D2980's modes 1 / 2 (the writing factory
/// PTR_00BC77E4).</summary>
public sealed class EnbTargaRleMirrorTests
{
    private static byte[] Tga(byte imageType, short w, short h, byte bpp, byte descriptor, byte[] body)
    {
        var header = new byte[0x12];
        header[2] = imageType;
        BinaryPrimitives.WriteInt16LittleEndian(header.AsSpan(12), w);
        BinaryPrimitives.WriteInt16LittleEndian(header.AsSpan(14), h);
        header[16] = bpp;
        header[17] = descriptor;
        byte[] file = [.. header, .. body];
        return file.Length >= 0x1A ? file : [.. file, .. new byte[0x1A - file.Length]];
    }

    private static EnbTargaImage Reader(byte[] file, out TestFileFactory factory)
    {
        factory = new TestFileFactory();
        factory.Files["a.tga"] = new ByteFile(file);
        return new EnbTargaImage(factory);
    }

    [Fact]
    public void RunAndRawPacketsDecode()
    {
        var image = Reader(Tga(9, 3, 1, 32, 0, [0x81, 1, 2, 3, 4, 0x00, 5, 6, 7, 8]), out _);
        Assert.Equal(0, image.Load("a.tga", 1, false));
        Assert.Equal([1, 2, 3, 4, 1, 2, 3, 4, 5, 6, 7, 8], image.Pixels.ToArray());
    }

    [Fact]
    public void TypeTenSwapsAfterTheDecode()
    {
        var image = Reader(Tga(10, 2, 1, 24, 0, [0x81, 1, 2, 3]), out _);
        Assert.Equal(0, image.Load("a.tga", 1, true));
        Assert.Equal([3, 2, 1, 3, 2, 1], image.Pixels.ToArray());
        var plain = Reader(Tga(10, 2, 1, 24, 0, [0x81, 1, 2, 3]), out _);
        Assert.Equal(0, plain.Load("a.tga", 1, false));
        Assert.Equal([1, 2, 3, 1, 2, 3], plain.Pixels.ToArray());
    }

    [Fact]
    public void AShortPacketIsMinusTwo()
    {
        // A raw packet of 40 pixels with only 7 bytes left in the file.
        var image = Reader(Tga(9, 40, 1, 8, 0, [0x27, 9, 9, 9, 9, 9]), out var factory);
        Assert.Equal(-2, image.Load("a.tga", 1, false));
        Assert.Null(image.File);
        Assert.True(factory.Returned > 0);
    }

    [Fact]
    public void TheMirrorDescriptorBit()
    {
        var image = Reader(Tga(2, 3, 2, 8, 0x10, [1, 2, 3, 4, 5, 6]), out _);
        Assert.Equal(0, image.Load("a.tga", 1, false));
        Assert.Equal([3, 2, 1, 6, 5, 4], image.Pixels.ToArray());
        Assert.Equal(0, image.Descriptor & 0x10);
        var wide = new EnbTargaImage(new TestFileFactory())
        {
            Width = 2, Height = 1, BitsPerPixel = 16, Pixels = new byte[] { 1, 2, 3, 4 },
        };
        wide.Mirror();
        Assert.Equal([3, 4, 1, 2], wide.Pixels.ToArray());
    }

    [Fact]
    public void ModesOneAndTwoUseTheWritingFactory()
    {
        var reading = new TestFileFactory();
        var writing = new TestFileFactory();
        var file = new ByteFile(Tga(2, 5, 3, 32, 0, []));
        writing.Files["w.tga"] = file;
        var image = new EnbTargaImage(reading, writing);
        Assert.Equal(0, image.Open("w.tga", 1));
        Assert.Same(file, image.File);
        Assert.Equal([2], file.OpenModes);
        Assert.Equal(0, file.Position);
        Assert.Equal(0, image.Open("w.tga", 1));
        Assert.Equal(0, image.Open("w.tga", 2));
        Assert.Equal([2, 3], file.OpenModes);
        Assert.Equal(((short)5, (short)3), (image.Width, image.Height));
        Assert.Empty(reading.Asked);
        // Switching to mode 2 closed the mode 1 file and gave it to the reading factory (Returned 1).
        Assert.Equal(1, reading.Returned);
        // A failed Open(2): -1, the file closed and given back to the reading factory, as retail's exit does.
        file.OpenResult = 0;
        var failing = new EnbTargaImage(reading, writing);
        Assert.Equal(-1, failing.Open("w.tga", 1));
        Assert.Null(failing.File);
        Assert.Equal((2, 0), (reading.Returned, writing.Returned));
        Assert.Equal(-1, failing.Open("missing.tga", 2));
        Assert.Equal(0, failing.Open("w.tga", 5));
    }
}
