using System.Buffers.Binary;
using System.Text;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>The TGA reader 009D28E0 (all fields 0 after it): the 0x12-byte header as read at +0x00..+0x11, +0x14 the open
/// file, +0x18 its mode, +0x1C flags (1 pixels owned, 2 palette owned, 8 extension present), +0x20 pixels, +0x24 palette,
/// +0x28 the 0x1EF-byte extension area. Files are read through the factory at PTR_00BC77DC; modes 1 / 2 of Open take
/// theirs from the writing factory at PTR_00BC77E4.</summary>
public sealed class EnbTargaImage(IEnbFileFactory files, IEnbFileFactory? writingFiles = null)
{
    /// <summary>The writing file factory at PTR_00BC77E4: the static SimpleFileFactory at 00C1E1A0 (vtable 00B10A78:
    /// vt+4 Get_File 009D0C60, vt+8 Return_File 009D0EC0), whose search path RunClient sets to "..\data\client\output\;"
    /// (00B70200, 009D0890 at 00526F82). Its owner supplies it, as a raw file factory over that directory
    /// (EnbRawFileFactory).</summary>
    public IEnbFileFactory? WritingFiles = writingFiles;

    /// <summary>+0x00</summary>
    public byte IdLength;
    /// <summary>+0x01</summary>
    public byte ColorMapType;
    /// <summary>+0x02</summary>
    public byte ImageType;
    /// <summary>+0x03</summary>
    public short ColorMapStart;
    /// <summary>+0x05</summary>
    public short ColorMapLength;
    /// <summary>+0x07</summary>
    public byte ColorMapEntryBits;
    /// <summary>+0x08 (kept as read).</summary>
    public short XOrigin;
    /// <summary>+0x0A (kept as read).</summary>
    public short YOrigin;
    /// <summary>+0x0C</summary>
    public short Width;
    /// <summary>+0x0E</summary>
    public short Height;
    /// <summary>+0x10</summary>
    public byte BitsPerPixel;
    /// <summary>+0x11</summary>
    public byte Descriptor;
    /// <summary>+0x14: the open file.</summary>
    public IEnbFileClass? File;
    /// <summary>+0x18: the mode the file was opened with.</summary>
    public int Mode;
    /// <summary>+0x1C: 1 pixels owned, 2 palette owned, 8 extension present.</summary>
    public uint Flags;
    /// <summary>+0x20: the caller's, or its own (flag 1), a native block until Close.</summary>
    public Memory<byte> Pixels;
    /// <summary>+0x24: the caller's, or its own (flag 2), as the pixels.</summary>
    public Memory<byte> Palette;
    private EnbNativeBlock? _pixels, _palette;
    /// <summary>+0x28: the extension area.</summary>
    public byte[] Extension = new byte[0x1EF];

    private static readonly byte[] Signature = Encoding.ASCII.GetBytes("TRUEVISION-XFILE");

    private int BytesPerPixel => (sbyte)BitsPerPixel + 7 >> 3;

    /// <summary>009D2980: a file already open with the same mode -> 0; an open one is closed and returned first; +0x18 =
    /// mode, flag 8 cleared. Mode 0: the reading factory's (PTR_00BC77DC) file, available and Open(1), else -1; the
    /// 0x1A-byte footer from the end (a "TRUEVISION-XFILE" signature with an extension offset sets flag 8 and reads the
    /// 0x1EF-byte extension); a failed seek (-1) or short read there is -2 but still reads the 0x12-byte header at the
    /// current position (retail's LAB_009d2b80 falls through to the header read); else a failed seek to 0 is -2 at once;
    /// the header (short -> -2), then the id skipped (a failed seek -> -2). Mode 1: the writing factory's
    /// (PTR_00BC77E4) file and Open(2) -> 0, no header read; else -1. Mode 2: the writing factory's file, available and
    /// Open(3), the header and the id skip as in mode 0, else -1. Other modes return 0. Every failure closes the file
    /// and returns it to the reading factory (PTR_00BC77DC vt+8), whichever factory made it, as retail does.</summary>
    public int Open(string name, int mode)
    {
        if (File is not null && Mode == mode) return 0;
        CloseFile();
        Mode = mode;
        Flags &= ~8u;
        if (mode == 0)
        {
            File = files.GetFile(name);
            if (File is not null && File.IsAvailable(0) && File.Open(1) != 0)
            {
                int result = 0;
                Span<byte> footer = stackalloc byte[0x1A];
                if (File.Seek(-0x1A, 2) == -1 || File.Read(footer) != 0x1A) result = -2;
                else
                {
                    uint extensionOffset = BinaryPrimitives.ReadUInt32LittleEndian(footer);
                    if (footer.Slice(8, 16).SequenceEqual(Signature) && extensionOffset != 0) Flags |= 8;
                    if ((Flags & 8) != 0 && (File.Seek((int)extensionOffset, 0) == -1 || File.Read(Extension) != 0x1EF))
                        result = -2;
                    else if (File.Seek(0, 0) == -1) return Finish(-2);
                }
                if (ReadHeader() != 0x12) return Finish(-2);
                if (result != 0) return Finish(result);
                if (!IsSound()) return Finish(-2);
                return SkipId();
            }
        }
        else if (mode == 1)
        {
            File = WritingFiles!.GetFile(name);
            if (File is not null && File.Open(2) != 0) return 0;
        }
        else
        {
            if (mode != 2) return 0;
            File = WritingFiles!.GetFile(name);
            if (File is not null && File.IsAvailable(0) && File.Open(3) != 0)
            {
                if (ReadHeader() != 0x12) return Finish(-2);
                return SkipId();
            }
        }
        return Finish(-1);
    }

    /// <summary>The id skip of 009D2980: no id -> 0; vt+0x28((char)id, 1) not -1 -> 0; else -2 with the file closed.</summary>
    // Not retail's: a header whose picture cannot be in the file, or that the callers have no room for (a colour table of 0x400 bytes), is a bad file.
    private bool IsSound()
    {
        int bytes = BytesPerPixel;
        if (Width > 0 && Height > 0 && bytes is >= 1 and <= 4)
        {
            int entry = (sbyte)ColorMapEntryBits >> 3;
            long have = File!.Size();
            if ((ColorMapType != 1 || (ColorMapStart >= 0 && ColorMapLength >= 0 && entry is >= 0 and <= 4 && (ColorMapStart + ColorMapLength) * entry <= 0x400))
                && (long)Width * Height * bytes <= (ImageType is 1 or 2 or 3 ? have : have * 128)) return true;
        }
        EnbRetailReport.LogErrorMessage(0x00BDA908, 0x00B750D4, 0x00BDA908, 0, 0x00B750E0, "a tga file whose header is no picture's"u8.ToArray());
        return false;
    }

    private int SkipId()
    {
        if (IdLength == 0) return 0;
        if (File!.Seek((sbyte)IdLength, 1) != -1) return 0;
        return Finish(-2);
    }

    /// <summary>vt+0x24(this, 0x12): the header read straight over +0x00..+0x11, so a short read changes only the bytes
    /// it got.</summary>
    private int ReadHeader()
    {
        Span<byte> header = stackalloc byte[0x12];
        header[0] = IdLength;
        header[1] = ColorMapType;
        header[2] = ImageType;
        BinaryPrimitives.WriteInt16LittleEndian(header[3..], ColorMapStart);
        BinaryPrimitives.WriteInt16LittleEndian(header[5..], ColorMapLength);
        header[7] = ColorMapEntryBits;
        BinaryPrimitives.WriteInt16LittleEndian(header[8..], XOrigin);
        BinaryPrimitives.WriteInt16LittleEndian(header[10..], YOrigin);
        BinaryPrimitives.WriteInt16LittleEndian(header[12..], Width);
        BinaryPrimitives.WriteInt16LittleEndian(header[14..], Height);
        header[16] = BitsPerPixel;
        header[17] = Descriptor;
        int read = File!.Read(header);
        IdLength = header[0];
        ColorMapType = header[1];
        ImageType = header[2];
        ColorMapStart = BinaryPrimitives.ReadInt16LittleEndian(header[3..]);
        ColorMapLength = BinaryPrimitives.ReadInt16LittleEndian(header[5..]);
        ColorMapEntryBits = header[7];
        XOrigin = BinaryPrimitives.ReadInt16LittleEndian(header[8..]);
        YOrigin = BinaryPrimitives.ReadInt16LittleEndian(header[10..]);
        Width = BinaryPrimitives.ReadInt16LittleEndian(header[12..]);
        Height = BinaryPrimitives.ReadInt16LittleEndian(header[14..]);
        BitsPerPixel = header[16];
        Descriptor = header[17];
        return read;
    }

    /// <summary>The close-and-return exit LAB_009d2a83 of 009D2980.</summary>
    private int Finish(int result)
    {
        CloseFile();
        return result;
    }

    /// <summary>009D2C10: Open(name, 0) != 0 -> -1. A colour map (type 1): ColorMapLength * entry bytes into the palette at
    /// ColorMapStart * entry (or skipped without a palette, a failed seek -> -2); without pixels that is all. Types 1 and 3
    /// read the pixels; type 2 too, and with swap each pixel of more than 2 bytes in Pixels (+0x20) is reversed; type 9
    /// decodes the RLE stream into Pixels (009D3520), type 10 too and then swaps as type 2; others -6. Then descriptor
    /// 0x10 (Mirror 009D3320, bit cleared) and 0x20 (FlipRows, bit cleared). The file is closed and returned at the
    /// end.</summary>
    public int ReadPixels(string name, Memory<byte> palette, Memory<byte> pixels, bool swap)
    {
        if (Open(name, 0) != 0) return -1;
        int result = Body(palette.Span, pixels.Span, swap);
        CloseFile();
        return result;
    }

    private int Body(Span<byte> palette, Span<byte> pixels, bool swap)
    {
        var file = File!;
        if (ColorMapType == 1)
        {
            int entry = (sbyte)ColorMapEntryBits >> 3;
            int n = ColorMapLength * entry;
            if (palette.IsEmpty || ColorMapLength < 1) { if (file.Seek(n, 1) == -1) return -2; }
            else if (ColorMapStart * entry + n > palette.Length || file.Read(palette.Slice(ColorMapStart * entry, n)) != n) return -2;
        }
        if (pixels.IsEmpty) return 0;
        int size = BytesPerPixel * Width * Height;
        switch (ImageType)
        {
            case 1:
            case 3:
                if (file.Read(pixels[..size]) != size) return -2;
                break;
            case 2:
                if (file.Read(pixels[..size]) != size) return -2;
                if (swap) SwapPixels();
                break;
            case 9:
            {
                int result = DecodeRle();
                if (result != 0) return result;
                break;
            }
            case 10:
            {
                int result = DecodeRle();
                if (result != 0) return result;
                if (swap) SwapPixels();
                break;
            }
            default:
                return -6;
        }
        if ((Descriptor & 0x10) != 0)
        {
            Mirror();
            Descriptor &= 0xEF;
        }
        if ((Descriptor & 0x20) != 0)
        {
            FlipRows();
            Descriptor &= 0xDF;
        }
        return 0;
    }

    private void SwapPixels()
    {
        int bpp = BytesPerPixel;
        int count = Width * Height;
        if (bpp <= 2 || count <= 0) return;
        var pixels = Pixels.Span;
        for (int p = 0; p < count; p++) pixels.Slice(p * bpp, bpp).Reverse();
    }

    /// <summary>009D3520 (fastcall): Height * Width pixels decoded into Pixels (+0x20), one packet at a time while pixels
    /// remain (unsigned count != 0) and no error: the 1-byte packet header (a short read -> -2); bit 0x80: a run of
    /// (header &amp; 0x7F) + 1 pixels, one pixel read (a short read -> -2, the count still taken down) and copied after
    /// itself; else (header + 1) raw pixels read in one go (a short read -> -2, the count taken down, the output not
    /// advanced). The bytes per pixel are (BitsPerPixel + 7) &gt;&gt; 3 as a byte. Returns the error (0 or -2).</summary>
    private int DecodeRle()
    {
        uint count = (uint)(Height * Width);
        int result = 0;
        uint bpp = (byte)(((sbyte)BitsPerPixel + 7) >> 3);
        var pixels = Pixels.Span;
        int output = 0;
        Span<byte> packet = stackalloc byte[1];
        while (count != 0 && result == 0)
        {
            if (File!.Read(packet) != 1)
            {
                result = -2;
                continue;
            }
            if ((packet[0] & 0x80) != 0)
            {
                packet[0] = (byte)Math.Min((packet[0] & 0x7Fu) + 1, count); // retail writes a run that is too long behind the picture
                if (File.Read(pixels.Slice(output, (int)bpp)) == bpp)
                {
                    int source = output;
                    int next = output + (int)bpp;
                    for (uint k = 1; k < packet[0]; k++)
                        for (uint b = 0; b < bpp; b++) pixels[next++] = pixels[source + (int)b];
                    count -= packet[0];
                    output = next;
                }
                else
                {
                    result = -2;
                    count -= packet[0];
                }
            }
            else
            {
                packet[0] = (byte)Math.Min(packet[0] + 1u, count);
                int size = (int)(packet[0] * bpp);
                if (File.Read(pixels.Slice(output, size)) != size)
                {
                    result = -2;
                    count -= packet[0];
                }
                else
                {
                    output += size;
                    count -= packet[0];
                }
            }
        }
        return result;
    }

    /// <summary>009D3320 (fastcall): every row of Pixels mirrored left to right: for c &lt; Width / 2 the pixel c and the
    /// pixel Width - 1 - c swapped byte by byte; the bytes per pixel are (char)((BitsPerPixel + 7) &gt;&gt; 3).</summary>
    public void Mirror()
    {
        if (Height <= 0) return;
        int bpp = (sbyte)(byte)(((sbyte)BitsPerPixel + 7) >> 3);
        var pixels = Pixels.Span;
        for (int r = 0; r < Height; r++)
        {
            int left = bpp * Width * r;
            int right = (Width - 1) * bpp + left;
            for (int c = 0; c < Width / 2; c++)
            {
                for (int b = 0; b < bpp; b++) (pixels[left + b], pixels[right + b]) = (pixels[right + b], pixels[left + b]);
                left += bpp;
                right -= bpp;
            }
        }
    }

    /// <summary>009D33D0: rows i and Height - 1 - i of Pixels swapped for i &lt; Height / 2.</summary>
    public void FlipRows()
    {
        int row = Width * BytesPerPixel;
        var pixels = Pixels.Span;
        for (int i = 0; i < Height / 2; i++)
        {
            var a = pixels.Slice(i * row, row);
            var b = pixels.Slice((Height - 1 - i) * row, row);
            for (int k = 0; k < row; k++) (a[k], b[k]) = (b[k], a[k]);
        }
    }

    /// <summary>009D2EA0: Open(name, 0) != 0 -> -1; flags 2 with a colour map: an owned palette dropped and, when none, one
    /// of entry * ColorMapLength bytes made (owned); flags 1: an owned pixel buffer dropped and, when none, one of the image
    /// size made (owned); then ReadPixels into them; the file closed and returned if still open. Not as in retail: no memory for
    /// one of them is -2, as a file that is too short, where retail reads the picture into the null.</summary>
    public int Load(string name, int flags, bool swap)
    {
        if (Open(name, 0) != 0) return -1;
        bool memory = true;
        if ((flags & 2) != 0 && ColorMapType == 1)
        {
            DropPalette();
            int size = ((sbyte)ColorMapEntryBits >> 3) * ColorMapLength;
            if (Palette.IsEmpty && size != 0)
            {
                _palette = EnbNativeBlock.TryMake(size);
                if (_palette is null) memory = false;
                else (Palette, Flags) = (_palette.Memory, Flags | 2);
            }
        }
        if ((flags & 1) != 0)
        {
            DropPixels();
            int size = BytesPerPixel * Height * Width;
            if (Pixels.IsEmpty && size != 0)
            {
                _pixels = EnbNativeBlock.TryMake(size);
                if (_pixels is null) memory = false;
                else (Pixels, Flags) = (_pixels.Memory, Flags | 1);
            }
        }
        int result = memory ? ReadPixels(name, Palette, Pixels, swap) : -2;
        CloseFile();
        return result;
    }

    /// <summary>009D34B0: an owned palette is dropped; the buffer becomes the palette; the previous non-owned one returned.</summary>
    public Memory<byte> SetPalette(Memory<byte> buffer)
    {
        DropPalette();
        var previous = Palette;
        Palette = buffer;
        return previous;
    }

    /// <summary>009D2920: the file closed and returned (CloseFile), then an owned palette (+0x24, flag 2) and owned
    /// pixels (+0x20, flag 1) freed. Every exit of the texture image reads calls it.</summary>
    public void Close()
    {
        CloseFile();
        DropPalette();
        DropPixels();
    }

    // Its own ones only.
    private void DropPalette()
    {
        if ((Flags & 2) == 0) return;
        _palette!.Free();
        (_palette, Palette, Flags) = (null, default, Flags & ~2u);
    }

    private void DropPixels()
    {
        if ((Flags & 1) == 0) return;
        _pixels!.Free();
        (_pixels, Pixels, Flags) = (null, default, Flags & ~1u);
    }

    /// <summary>The file close inlined in 009D2980, 009D2C10 and 009D2EA0: vt+0x38, returned to the factory (vt+8),
    /// +0x14 cleared.</summary>
    private void CloseFile()
    {
        if (File is null) return;
        File.Close();
        files.ReturnFile(File);
        File = null;
    }

    /// <summary>009688E0 (the thumbnail's mapper, 00919300): format and bytes per pixel 0, then by bits per pixel (+0x10)
    /// 8: 1 byte, P8 0xD with a colour map (+1 == 1), else L8 0xE for type 3 (+2), else A8 9; 16: 6 / 2; 24: 1 / 3; 32:
    /// 2 / 4; any other leaves both 0.</summary>
    public static void GetThumbnailFormat(EnbTargaImage image, out int format, out int bytesPerPixel)
    {
        format = 0;
        bytesPerPixel = 0;
        switch (image.BitsPerPixel)
        {
            case 8:
                bytesPerPixel = 1;
                format = image.ColorMapType == 1 ? 0xD : image.ImageType == 3 ? 0xE : 9;
                break;
            case 0x10: format = 6; bytesPerPixel = 2; break;
            case 0x18: format = 1; bytesPerPixel = 3; break;
            case 0x20: format = 2; bytesPerPixel = 4; break;
        }
    }

    /// <summary>009687F0: by bits per pixel the file format and bytes per pixel (8: P8 0xD with a colour map, else L8 0xE for
    /// type 3, else A8 9, 1 byte; 16: 6 / 2; 24: 1 / 3; 32: 2 / 4; other 0 / 0); the chosen format is the file format (P8
    /// and L8 -> 3) through 009689A0 without compression.</summary>
    public static void GetTextureFormat(EnbDX8Wrapper dx8, EnbTargaImage image, out int chosen, out int fileFormat, out int bytesPerPixel)
    {
        (fileFormat, bytesPerPixel) = image.BitsPerPixel switch
        {
            8 => (image.ColorMapType == 1 ? 0xD : image.ImageType == 3 ? 0xE : 9, 1),
            0x10 => (6, 2),
            0x18 => (1, 3),
            0x20 => (2, 4),
            _ => (0, 0),
        };
        chosen = fileFormat is 0xD or 0xE ? 3 : fileFormat;
        chosen = dx8.ChooseTextureFormat(chosen, false);
    }
}
