using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>The wrapper's surfaces made from a file.</summary>
public sealed partial class EnbDX8Wrapper
{
    /// <summary>00925F80(name) (cdecl): the file resolved through the factory (PTR_00BC77DC); not available (vt+0x14(0))
    /// -&gt; the name copied (strncpy 200), its extension the first "." (strstr 00A26870 with 00B6E6D8); an extension of
    /// four characters that is ".tga" without case becomes ".dds" (bytes 1..3 = 'd', 'd', 's'); that name resolved; not
    /// available -&gt; the missing surface (009AF110), both files released (the second first) and it returned. Else the
    /// files released and the surface 00948F70(a StringClass of the given name, format 0, compression allowed). The factory
    /// seam gives no file for a name it does not hold: that counts as not available.</summary>
    public IEnbDX8Surface? CreateSurfaceFromFile(IEnbFileFactory files, string name)
    {
        var file = files.GetFile(name);
        if (!(file is not null && file.IsAvailable(0)))
        {
            string copy = name.Length > 200 ? name[..200] : name;
            int dot = copy.IndexOf('.');
            string extension = copy[dot..];
            if (extension.Length == 4 && extension[1] is 't' or 'T' && extension[2] is 'g' or 'G' && extension[3] is 'a' or 'A')
                copy = copy[..dot] + ".dds";
            var second = files.GetFile(copy);
            if (!(second is not null && second.IsAvailable(0)))
            {
                var missing = CreateMissingSurface();
                if (second is not null) files.ReturnFile(second);
                if (file is not null) files.ReturnFile(file);
                return missing;
            }
            files.ReturnFile(second);
        }
        if (file is not null) files.ReturnFile(file);
        return LoadSurfaceImmediate(files, name, 0, true);
    }

    /// <summary>00948F70(name, format, allowCompression) (cdecl): compressed when the format is 0 with the caps' DXT
    /// (+0xDD) and compression allowed, or the format is 0x14..0x18. Compressed: the DDS texture 00948B20(name, reduction
    /// 0, 1, format 0); one made -&gt; its level 0 surface (vt+0x3C), the texture released (vt+8) and the surface returned.
    /// Otherwise the TGA (009D28E0) opened (009D2980(name, 0)); its descriptor's 0x20 toggled; 009687F0 (the chosen format,
    /// the file format, the bytes a pixel); a format given replaces the chosen one; the 1024-byte palette (009D34B0); the
    /// pixels loaded (009D2EA0(name, 1, 0)). Either failing: the missing surface (009AF110), the TGA closed (009D2920). A
    /// file format 6, 4, 7, 0xD or 0xE (the size test after it compares each size with itself) is first converted
    /// (0099C510, no mip flag, a zero HSV) into an AllocateMemory(H * W * 4) A8R8G8B8 buffer, the chosen format becoming
    /// 009689A0(2, 0) and the bytes a pixel 00968AC0(2) = 4. Then the image surface 00925F30(W, H, chosen), locked whole
    /// (flags 0), 0099C510(bits, W, H, pitch, chosen, the pixels, W, H, W * bytes, the file format, the TGA's palette, its
    /// entry bits &gt;&gt; 3 (signed), no mip flag, a zero HSV), unlocked; the buffer freed; the TGA closed; the surface
    /// returned.</summary>
    public unsafe IEnbDX8Surface? LoadSurfaceImmediate(IEnbFileFactory files, string name, int format, bool allowCompression)
    {
        bool compressed = format == 0 ? Caps!.Dxt && allowCompression : format is 0x14 or 0x15 or 0x16 or 0x17 or 0x18;
        if (compressed)
        {
            var texture = LoadDdsTexture(files, name, 0, 0);
            if (texture is not null)
            {
                // The level keeps its texture alive after the release.
                var level = texture.GetSurfaceLevel(0);
                texture.Release();
                return level;
            }
        }
        var image = new EnbTargaImage(files);
        var palette = EnbNativeBlock.TryMake(1024); // on retail's stack
        if (palette is null) return null;
        byte* buffer = null;
        try { return LoadTargaSurface(image, palette, ref buffer, name, format); }
        finally
        {
            // Also when a damaged picture ends the reading.
            EnbRetailHeap.FreeMemory(buffer);
            image.Close();
            palette.Free();
        }
    }

    private unsafe IEnbDX8Surface? LoadTargaSurface(EnbTargaImage image, EnbNativeBlock palette, ref byte* buffer, string name, int format)
    {
        if (image.Open(name, 0) != 0)
        {
            var missing = CreateMissingSurface();
            image.Close();
            return missing;
        }
        image.Descriptor ^= 0x20;
        EnbTargaImage.GetTextureFormat(this, image, out int chosen, out int fileFormat, out int bytes);
        if (format != 0) chosen = format;
        int width = image.Width;
        int height = image.Height;
        image.SetPalette(palette.Memory);
        if (image.Load(name, 1, false) != 0)
        {
            var missing = CreateMissingSurface();
            image.Close();
            return missing;
        }
        Span<float> hsv = stackalloc float[3];
        Span<byte> pixels = image.Pixels.Span;
        if (fileFormat is 6 or 4 or 7 or 0xD or 0xE)
        {
            int size = height * width * 4;
            buffer = (byte*)EnbRetailHeap.AllocateMemory((uint)size);
            var converted = new Span<byte>(buffer, size);
            chosen = ChooseTextureFormat(2, false);
            EnbTextureLoadTask.ConvertSurfacePixels(converted, width, height, width * 4, 2, pixels, width, height, width * bytes,
                fileFormat, image.Palette.Span, (sbyte)image.ColorMapEntryBits >> 3, false, hsv);
            pixels = converted;
            fileFormat = 2;
            bytes = 4; // GetTexturePixelFormatBytesPerPixel 00968AC0(2)
        }
        int sourcePitch = width * bytes;
        var surface = CreateImageSurface(width, height, chosen);
        var bits = surface!.LockRect(null, 0, out int pitch).Span;
        EnbTextureLoadTask.ConvertSurfacePixels(bits, width, height, pitch, chosen, pixels, width, height, sourcePitch,
            fileFormat, image.Palette.Span, (sbyte)image.ColorMapEntryBits >> 3, false, hsv);
        surface.UnlockRect();
        return surface;
    }

    /// <summary>00948B20(name, reduction, unused, format) (cdecl): the DDS reader 009A0870(name, reduction); no level
    /// sizes (+0x24) or no data (009A0B80) -&gt; the reader dropped (009A0AB0) and null. Else a format of 0 becomes
    /// 009689A0(the reader's format, 1); the texture 00925980(level 0's width (009A0AE0) and height (009A0B00), the
    /// format, the reader's level count, pool 1); each level (unsigned count) gets its surface (vt+0x3C), 009A0CA0(level,
    /// the surface, a zero HSV) and the surface released (vt+8); the reader dropped; the texture returned.</summary>
    public IEnbDX8Texture? LoadDdsTexture(IEnbFileFactory files, string name, int reduction, int format)
    {
        var dds = new EnbDdsImage(files, name, reduction);
        if (dds.LevelSizes is null) return null;
        try { return dds.LoadData() ? MakeDdsTexture(dds, format) : null; }
        finally { dds.Free(); }
    }

    private IEnbDX8Texture? MakeDdsTexture(EnbDdsImage dds, int format)
    {
        int width = dds.LevelWidth(0);
        int height = dds.LevelHeight(0);
        int levels = dds.Levels;
        if (format == 0) format = ChooseTextureFormat(dds.Format, true);
        var texture = CreateTexture(width, height, format, levels, 1);
        for (uint level = 0; level < (uint)levels; level++)
        {
            var surface = texture!.GetSurfaceLevel((int)level);
            dds.CopyLevelToSurface((int)level, surface, Vector3.Zero);
            surface.Release();
        }
        return texture;
    }

    /// <summary>009AF110: the missing texture's (DAT_00C0CB7C) level 0 surface (vt+0x3C); its description (vt+0x20,
    /// zeroed first); the device's (C00660) CreateImageSurface (vt+0x6C) of its Width, Height and D3D format,
    /// EnbDX8CallCount + 1; CopyRects (vt+0x70) of the whole level (no rects, no points) into it, EnbDX8CallCount + 1;
    /// the level released (vt+8); the new surface returned. The device seam takes one rect and its point: the whole level
    /// at (0, 0), which is what the null rects copy.</summary>
    public IEnbDX8Surface? CreateMissingSurface()
    {
        var level = MissingTexture!.GetSurfaceLevel(0);
        var desc = level.GetDesc();
        var surface = Device.CreateImageSurface(desc.Width, desc.Height, desc.Format);
        CountDeviceCall();
        Device.CopyRects(level, new EnbD3DXRect(0, 0, desc.Width, desc.Height), surface!, 0, 0);
        CountDeviceCall();
        level.Release();
        return surface;
    }
}
