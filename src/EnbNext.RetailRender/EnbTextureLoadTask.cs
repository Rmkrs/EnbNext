using System.Buffers.Binary;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>The texture load task (0xA0, ctor 0094A080): +0x0C texture, +0x10 the D3D texture being filled, +0x14 format,
/// +0x18 / +0x1C size, +0x20 levels, +0x24 reduction, +0x28..+0x30 the colour (chunk 20), +0x34[12] the locked bits,
/// +0x64[12] the pitches, +0x94 kind, +0x98 foreground, +0x9C state; +0 / +4 its list links, +8 the list it is on.
/// Files come from the factory at PTR_00BC77DC (EnbGameFiles).</summary>
public sealed class EnbTextureLoadTask : EnbTextureTaskLink
{
    /// <summary>+8: the list the task is on (C01208, C01218 or C01280), or none.</summary>
    public EnbTextureTaskList? List;
    /// <summary>+0x0C</summary>
    public EnbTextureClass? Texture;
    /// <summary>+0x10</summary>
    public IEnbDX8Texture? D3DTexture;
    /// <summary>+0x14</summary>
    public int Format;
    /// <summary>+0x18</summary>
    public int Width;
    /// <summary>+0x1C</summary>
    public int Height;
    /// <summary>+0x20</summary>
    public int Levels;
    /// <summary>+0x24</summary>
    public int Reduction;
    /// <summary>+0x28..+0x30: the HSV shift, from the texture's +0x20.</summary>
    public float[] Hsv = new float[3];
    /// <summary>+0x34[12]: the locked bits of each level, held from the lock in 0094A3F0 to the unlock in 0094A4B0.</summary>
    public Memory<byte>[] LockedBits = new Memory<byte>[12];
    /// <summary>+0x64[12]: the pitch of each locked level.</summary>
    public int[] Pitches = new int[12];
    /// <summary>+0x94: 1 the locked-surface task of 00949260 (texture +0x50), 2 a load (00949550 / 009493F0, texture
    /// +0x4C).</summary>
    public int Kind;
    /// <summary>+0x98</summary>
    public bool Foreground;
    /// <summary>+0x9C: 0 new, 1 created, 2 copied, 3 finished.</summary>
    public int State;

    private EnbDX8Wrapper Dx8 => Texture!.Dx8;

    /// <summary>What went wrong on the loader's thread; the device thread then gives the missing texture. Retail has no such thing: a
    /// file it cannot read leaves the levels as they are.</summary>
    public Exception? Failure;

    // The loader's thread reads on while the asset manager goes (RunClient deletes it first).
    private static IEnbFileFactory Files => EnbGameFiles.Factory;

    /// <summary>0094A2D0: the texture referenced (+4 + 1), the old one released, then stored; kind and foreground; state 0; no D3D
    /// texture; the format of the texture (+0x54; vt+0x14 0094B350 is the texture itself), with a surface or without: 0 for most, one of 0x11..0x13 for a bump texture; size 0; levels the
    /// texture's mip count; the reduction 0094BC20; bits and pitches cleared; then the texture's task slot for the kind
    /// is this task (kind 1 +0x50, kind 2 +0x4C).</summary>
    public void Setup(EnbTextureClass texture, int kind, bool foreground)
    {
        texture.AddRef();
        Texture?.ReleaseRef();
        Texture = texture;
        Kind = kind;
        Foreground = foreground;
        State = 0;
        Failure = null;
        D3DTexture = null;
        Format = texture.Format;
        Width = Height = 0;
        Levels = texture.MipLevels;
        Reduction = texture.GetReduction();
        texture.HsvShift.CopyTo(Hsv, 0);
        Array.Clear(LockedBits);
        Array.Clear(Pitches);
        if (kind == 1) texture.LockedSurfaceTask = this;
        else if (kind == 2) texture.BackgroundTask = this;
    }

    /// <summary>0094AB50: +0x20 = the D3D texture's level count (vt+0x34); each level locked (vt+0x40), its bits to
    /// +0x34[i] and pitch to +0x64[i].</summary>
    public void LockLevels()
    {
        var texture = D3DTexture!;
        Levels = texture.GetLevelCount();
        for (int level = 0; level < Levels; level++)
            LockedBits[level] = texture.LockRect(level, out Pitches[level]);
    }

    /// <summary>0094ABB0: each level below +0x20 with bits is unlocked (vt+0x44); every bits slot cleared.</summary>
    public void UnlockLevels()
    {
        for (int level = 0; level < Levels; level++)
        {
            if (!LockedBits[level].IsEmpty) D3DTexture!.UnlockRect(level);
            LockedBits[level] = default;
        }
    }

    /// <summary>0094A6C0(task, loaded): the texture's vt+0xC(+0x10, loaded, 0) (SetD3DTexture, which takes its own
    /// reference); the D3D texture released (vt+8) and +0x10 cleared.</summary>
    public void GiveTexture(bool loaded)
    {
        ReplaceFailed();
        Texture!.SetD3DTexture(D3DTexture!, loaded, false);
        D3DTexture!.Release();
        D3DTexture = null;
    }

    /// <summary>0094A3A0: with a texture, its task slot cleared (kind 1 +0x50, kind 2 +0x4C), the texture released and
    /// +0x0C cleared. The texture destructor's 0094A0D0 is the same body.</summary>
    public void Release()
    {
        if (Texture is not { } texture) return;
        if (Kind == 1) texture.LockedSurfaceTask = null;
        else if (Kind == 2) texture.BackgroundTask = null;
        texture.ReleaseRef();
        Texture = null;
    }

    /// <summary>0094A890: the thumbnail peek 0091AD40 first; with a thumbnail: for a DDS whose thumbnail format (+0x1C) is
    /// not 0x14..0x18, false; else the texture size (+0x10 / +0x14) shifted down by the reduction, the mips (+0x18) and
    /// the format (+0x1C), true. Without one, for a DDS: the reader 009A0870 at the reduction; no level
    /// sizes -> false; else level 0's width and height (009A0AE0 / 009A0B00), its format (+0x20) and level count (+0x10).
    /// For an image: the TGA header (009D2980) gives the file format (009687F0) and the size shifted down by the reduction,
    /// no mips, and 009D2920 on both exits.</summary>
    public static bool ReadImageInfo(EnbDX8Wrapper dx8, IEnbFileFactory files, string path, int reduction, bool dds,
        out int width, out int height, out int fileFormat, out int mipCount)
    {
        width = height = fileFormat = mipCount = 0;
        if (EnbThumbnailManager.Lookup(path) is { } thumbnail)
        {
            if (dds && thumbnail.Format is not (0x14 or 0x15 or 0x16 or 0x17 or 0x18)) return false;
            width = (int)((uint)thumbnail.SourceWidth >> (reduction & 0x1F));
            height = (int)((uint)thumbnail.SourceHeight >> (reduction & 0x1F));
            mipCount = thumbnail.MipCount;
            fileFormat = thumbnail.Format;
            return true;
        }
        if (dds)
        {
            var reader = new EnbDdsImage(files, path, reduction);
            if (reader.LevelSizes is null) return false;
            width = reader.LevelWidth(0);
            height = reader.LevelHeight(0);
            fileFormat = reader.Format;
            mipCount = reader.Levels;
            return true;
        }
        var image = new EnbTargaImage(files);
        if (image.Open(path, 0) != 0)
        {
            image.Close();
            return false;
        }
        EnbTargaImage.GetTextureFormat(dx8, image, out _, out fileFormat, out _);
        width = image.Width >> reduction;
        height = image.Height >> reduction;
        image.Close();
        return true;
    }

    /// <summary>0094AA80: the path is the texture's PathName (+0x3C, or +0x38 when +0x3C is empty); the image info; the
    /// chosen format (009689A0) and clamped size (00948D30); a task format of 0 takes the chosen one, else its own choice;
    /// the D3D texture made (00925980, the texture's mip count, pool 1 managed).</summary>
    public bool CreateFromImage()
    {
        var dx8 = Dx8;
        if (!ReadImageInfo(dx8, Files, Texture!.PathName, Reduction, false, out int w, out int h, out int fileFormat, out _)) return false;
        int chosen = dx8.ChooseTextureFormat(fileFormat, false);
        dx8.ClampTextureSize(ref w, ref h);
        Width = w;
        Height = h;
        Format = Format == 0 ? chosen : dx8.ChooseTextureFormat(Format, false);
        D3DTexture = dx8.CreateTexture(Width, Height, Format, Texture.MipLevels, 1);
        return D3DTexture is not null; // not as in retail, which goes on through the null: no memory for it gives the missing texture
    }

    /// <summary>0094A6F0: the DDS info (0094A890 with dds, at the task's reduction); the size clamped (00948D30); when the
    /// clamp changed it and there are mips, the first smaller level (each side at least 4) the clamp leaves alone is taken
    /// and its index added to the reduction; the format chosen with the texture's compression flag (009689A0); the levels
    /// the texture asks (+0x08) when non-zero and not above the file's, else the file's, capped by the chain down to 4x4;
    /// the D3D texture made (00925980, pool 1); Levels set.</summary>
    public bool CreateFromDds()
    {
        var dx8 = Dx8;
        if (!ReadImageInfo(dx8, Files, Texture!.PathName, Reduction, true, out int w, out int h, out int fileFormat,
            out int mipCount)) return false;
        int cw = w, ch = h;
        dx8.ClampTextureSize(ref cw, ref ch);
        if ((cw != w || ch != h) && (uint)mipCount > 1)
        {
            for (int u = 1; (uint)u < (uint)mipCount; u++)
            {
                int lw = Math.Max(4, (int)((uint)w >> u));
                int lh = Math.Max(4, (int)((uint)h >> u));
                int kw = lw, kh = lh;
                dx8.ClampTextureSize(ref kw, ref kh);
                if (kw == lw && kh == lh)
                {
                    cw = kw;
                    ch = kh;
                    Reduction += u;
                    break;
                }
            }
        }
        Width = cw;
        Height = ch;
        Format = dx8.ChooseTextureFormat(fileFormat, Texture.AllowCompression);
        uint levels = (uint)mipCount;
        if (Levels != 0 && (uint)Levels <= (uint)mipCount) levels = (uint)Levels;
        uint side = 4, other = 4, chain = 1;
        if ((uint)Width > 4)
        {
            do
            {
                if ((uint)Height <= other) break;
                side *= 2;
                other *= 2;
                chain++;
            } while (side < (uint)Width);
        }
        if (chain < levels) levels = chain;
        D3DTexture = dx8.CreateTexture(Width, Height, Format, (int)levels, 1);
        Levels = (int)levels;
        return D3DTexture is not null; // as in CreateFromImage
    }

    /// <summary>0094A3F0: a compressible texture (+0x0E) tries the DDS create 0094A6F0 first and falls to the image create
    /// 0094AA80 only when that fails. Then the level count (vt+0x34) and every level locked once (vt+0x40, flags 0), its
    /// bits and pitch kept; state 1.</summary>
    public bool OpenAndCreate()
    {
        if (!(Texture!.AllowCompression && CreateFromDds()) && !CreateFromImage()) return false;
        LockLevels();
        State = 1;
        return true;
    }

    /// <summary>0094A480: a compressible texture (+0x0E) tries the DDS copy 0094AC00 first and, when that fails, the image
    /// copy 0094ACC0; state 2.</summary>
    public void Copy()
    {
        if (!(Texture!.AllowCompression && CopyFromDds())) CopyFromImage();
        State = 2;
    }

    /// <summary>0094AC00: the DDS reader 009A0870 at the task's reduction; no level sizes, or no data (009A0B80) -> false;
    /// else each level i &lt; Levels through 009A0D30(i, Format, w, h, bits, pitch, the task's HSV) with the task's size
    /// halved per level; true. For a full mip chain the reader's count (009A0870) equals the created count (0094A6F0)
    /// whatever the reduction; only a short chain under a raised reduction leaves created levels past the reader's
    /// arrays, which retail reads anyway (009A0D30 indexes +0x28[i] unchecked); the port stops at the reader's count and
    /// those levels keep what CreateTexture gave them.</summary>
    public bool CopyFromDds()
    {
        var reader = new EnbDdsImage(Files, Texture!.PathName, Reduction);
        if (reader.LevelSizes is null) return false;
        try
        {
            if (!reader.LoadData()) return false;
            uint w = (uint)Width, h = (uint)Height;
            var hsv = new System.Numerics.Vector3(Hsv[0], Hsv[1], Hsv[2]);
            for (int level = 0; level < Levels; level++)
            {
                // Past the reader's arrays retail reads undefined heap memory; the port does not read there.
                if (level >= reader.Levels) break;
                reader.CopyLevel(level, Format, (int)w, (int)h, LockedBits[level].Span, Pitches[level], hsv);
                h >>= 1;
                w >>= 1;
            }
            return true;
        }
        finally { reader.Free(); }
    }

    /// <summary>0094ACC0: no levels -> false. The TGA opened (009D2980), its descriptor's 0x20 toggled (so the read flips a
    /// bottom-up file and leaves a top-down one), the file format (009687F0; 0 -> false), a 1024-byte palette (009D34B0),
    /// the pixels loaded (009D2EA0(path, 1, 0), which keeps the open file and the toggled descriptor). A paletted, 16-bit
    /// or luminance file, or one whose size is not the task's, is first converted (0099C510, no mip flag) into an
    /// A8R8G8B8 buffer of the task's size, the HSV applied there and then zeroed. Each level then gets 0099C510 from the
    /// source at its full pitch with the mip flag; all four sizes halve after each level, stopping when one is 0.</summary>
    public bool CopyFromImage()
    {
        if (Levels == 0) return false;
        var image = new EnbTargaImage(Files);
        var palette = EnbNativeBlock.TryMake(1024); // on retail's stack
        if (palette is null) return false;
        EnbNativeBlock? converted = null;
        try { return CopyFromImage(image, palette, ref converted); }
        finally
        {
            image.Close();
            palette.Free();
            converted?.Free();
        }
    }

    private bool CopyFromImage(EnbTargaImage image, EnbNativeBlock palette, ref EnbNativeBlock? converted)
    {
        var dx8 = Dx8;
        string path = Texture!.PathName;
        if (image.Open(path, 0) != 0)
        {
            image.Close();
            return false;
        }
        image.Descriptor ^= 0x20;
        EnbTargaImage.GetTextureFormat(dx8, image, out _, out int srcFormat, out int srcBytes);
        if (srcFormat == 0)
        {
            image.Close();
            return false;
        }
        image.SetPalette(palette.Memory);
        int sw = image.Width;
        int sh = image.Height;
        int w = Width;
        int h = Height;
        if (image.Load(path, 1, false) != 0)
        {
            image.Close();
            return false;
        }
        Span<float> hsv = stackalloc float[3];
        Hsv.AsSpan(0, 3).CopyTo(hsv);
        var src = image.Pixels.Span;
        if (srcFormat is 6 or 4 or 7 or 0xD or 0xE || sw != w || sh != h)
        {
            converted = EnbNativeBlock.TryMake((long)h * w * 4);
            if (converted is null) return false;
            var buffer = converted.GetSpan();
            // Retail asks 009689A0(2, 0) here and does not use the answer.
            dx8.ChooseTextureFormat(2, false);
            ConvertSurfacePixels(buffer, w, h, w * 4, 2, src, sw, sh, sw * srcBytes, srcFormat, image.Palette.Span,
                (sbyte)image.ColorMapEntryBits >> 3, false, hsv);
            hsv.Clear();
            srcFormat = 2;
            src = buffer;
            srcBytes = 4; // GetTexturePixelFormatBytesPerPixel(2)
            sw = w;
            sh = h;
        }
        int srcPitch = sw * srcBytes;
        for (int level = 0; level < Levels; level++)
        {
            ConvertSurfacePixels(LockedBits[level].Span, w, h, Pitches[level], Format, src, sw, sh, srcPitch, srcFormat, null, 0,
                true, hsv);
            w >>= 1;
            h >>= 1;
            sw >>= 1;
            sh >>= 1;
            hsv.Clear();
            if (w == 0 || h == 0 || sw == 0 || sh == 0) break;
        }
        image.Close();
        return true;
    }

    /// <summary>ConvertTextureSurfacePixels 0099C510 for a source and destination of the same format 2 or 3. The HSV shift
    /// is on when any of hsv[0..2] differs from 0.0 (DAT_00AE7244); then every pixel a path reads goes through
    /// EnbHslAdjust.AdjustArgb (004904B0 with the 1/255 unpack and the chop repack) before it is written. Sizes that differ: point sampling, row y of the destination from source row y * sh / h and
    /// column x from x * sw / w. Equal sizes without the mip flag: rows copied. Equal sizes with it and a width other than
    /// 1: each 2x2 block copied and the block's average ((p >> 2) &amp; 0x3F3F3F3F, summed) written back over the source's
    /// top-left at the source pitch, so the next level reads the halved image there; height / 2 block rows, width / 2
    /// blocks. Width 1 with the flag: the first pixel only. Other format pairs of equal size with the mip flag
    /// (0099D5F3..0099E931): OtherFormatMip. Other pairs whose sizes differ (0099F217..0099FB95): PointSampled. Other
    /// pairs of equal size without the mip flag (0099E94C..0099F216): Plain. The targets 0x11..0x13 (tested first, before
    /// the HSV flag): BumpPack.</summary>
    public static void ConvertSurfacePixels(Span<byte> dst, int w, int h, int dstPitch, int dstFormat, Span<byte> src, int sw,
        int sh, int srcPitch, int srcFormat, ReadOnlySpan<byte> palette, int paletteEntryBytes, bool mip, ReadOnlySpan<float> hsv)
    {
        if (dstFormat is 0x11 or 0x12 or 0x13)
        {
            BumpPack(dst, w, h, dstPitch, dstFormat, src, sh, srcPitch, srcFormat);
            return;
        }
        bool shifted = hsv[0] != 0f || hsv[1] != 0f || hsv[2] != 0f;
        if (srcFormat == dstFormat && srcFormat is 2 or 3)
        {
            SameFormat(dst, w, h, dstPitch >> 2, src, sw, sh, srcPitch >> 2, mip, shifted ? hsv : default);
            return;
        }
        if (w != sw || h != sh)
        {
            PointSampled(dst, w, h, dstPitch, dstFormat, src, sw, sh, srcPitch, srcFormat, palette, paletteEntryBytes, mip,
                shifted ? hsv : default);
            return;
        }
        if (!mip)
        {
            Plain(dst, w, h, dstPitch, dstFormat, src, srcPitch, srcFormat, palette, paletteEntryBytes, shifted ? hsv : default);
            return;
        }
        OtherFormatMip(dst, w, h, dstPitch, dstFormat, src, srcPitch, srcFormat, palette, paletteEntryBytes, shifted ? hsv : default);
    }

    /// <summary>0099C510's branch for a pair other than equal formats 2 / 3 whose sizes differ (0099F217..0099FB95): h rows, w pixels
    /// each (none when h is 0; a row of none when w is 0). Row y reads the source row (y * sh) / h, the numerator advancing by sh per
    /// row; pixel x the source column (x * sw) / w, the numerator advancing by sw per pixel, both unsigned 32-bit DIVs; the column times
    /// the source bytes per pixel (00968AC0) plus the row times srcPitch. The destination advances by its bytes per pixel and by dstPitch
    /// per row. Without the HSV shift and with equal formats (tables 9A06CC / 9A06B0) the pixel is copied raw: format 1 three bytes, 2 /
    /// 3 the dword, 8 / 9 / 0xE the byte, format 4 with red and blue swapped ((v &amp; 0x7E0) | v &gt;&gt; 11 | v &lt;&lt; 11), format 6
    /// as ((v &amp; 0x3E0) | v &lt;&lt; 10) &lt;&lt; 1 | ((v &gt;&gt; 6) | (v &amp; 0x7C00)) &gt;&gt; 9 and format 7 as ((v &gt;&gt; 8) |
    /// (v &amp; 0xF00)) &gt;&gt; 4 | ((v &amp; 0xF0) | (v &amp; 0xFF) &lt;&lt; 8) &lt;&lt; 4 (16-bit words), the others (5, 0xA..0xD)
    /// nothing. Otherwise the pixel is unpacked by the source format (tables 9A06DC / 9A0640) into a slot, shifted when the HSV shift is
    /// on (EnbHslAdjust.AdjustArgb: the 1/255 unpack, 0x0040D4B3 / 0x00406721, the chop repack; asm from 0099F3DF) and packed by the
    /// destination format (tables 9A0714 / the HSV branch's). The slot lives across the whole call: a source format without an unpack (5,
    /// 0xA..0xC, a palette whose entries are not 3 or 4 bytes) packs what the previous pixel left there. Without the shift the slot is
    /// the stack local at EBP-8, which nothing in the call wrote before: 0. With the shift the slot is the mip-flag argument itself
    /// (EBP+0x38, which the branch reuses), so before the first pixel it holds that flag as pushed (0094ACC0 pushes 0x0): 1 with the mip
    /// flag, else 0.</summary>
    private static void PointSampled(Span<byte> dst, int w, int h, int dstPitch, int dstFormat, Span<byte> src, int sw,
        int sh, int srcPitch, int srcFormat, ReadOnlySpan<byte> palette, int paletteEntryBytes, bool mip, ReadOnlySpan<float> hsv)
    {
        if (h == 0) return;
        int db = BytesPerPixel(dstFormat), sb = BytesPerPixel(srcFormat);
        Span<byte> slot = stackalloc byte[4];
        slot.Clear();
        if (!hsv.IsEmpty && mip) slot[0] = 1;
        uint rowNumerator = 0;
        int dstRow = 0;
        for (uint y = 0; y < (uint)h; y++)
        {
            int srcRow = unchecked((int)(rowNumerator / (uint)h * (uint)srcPitch));
            int d = dstRow;
            uint columnNumerator = 0;
            for (uint x = 0; x < (uint)w; x++)
            {
                int s = unchecked(srcRow + (int)(columnNumerator / (uint)w * (uint)sb));
                if (hsv.IsEmpty && srcFormat == dstFormat)
                    CopyEqualFormat(dst, d, src, s, dstFormat);
                else
                {
                    Unpack(src, s, srcFormat, palette, paletteEntryBytes, slot);
                    if (!hsv.IsEmpty) Shift(slot, hsv);
                    Pack(dst, d, dstFormat, slot);
                }
                columnNumerator = unchecked(columnNumerator + (uint)sw);
                d += db;
            }
            dstRow += dstPitch;
            rowNumerator = unchecked(rowNumerator + (uint)sh);
        }
    }

    /// <summary>0099C510's branch for a pair other than equal formats 2 / 3 of equal size without the mip flag
    /// (0099E94C..0099F216; lines 910-1243): h rows of w pixels (nothing when h is 0), the source advancing by its bytes per
    /// pixel and srcPitch per row, the destination by its bytes per pixel and dstPitch per row. Each pixel as in PointSampled:
    /// without the HSV shift and with equal formats the raw copy (format 4 red / blue swapped, 6 and 7 reordered, 5 and 0xA..0xD
    /// nothing); otherwise unpacked by the source format into the slot, shifted when the shift is on (here with the clamps
    /// through 0048F3A0 (thunk 0040F7A4), the same for the finite values a byte and the shift give) and packed by the
    /// destination format. The slot lives across the call and starts at 0 either way: without the shift the stack local at EBP-8
    /// (never written in the call), with it the mip-flag argument at EBP+0x38, which is 0 on this branch. The palette index of
    /// format 0xD is kept in the free argument slot sh (EBP+0x24) without the shift and h (EBP+0x10) with it; the row count is a
    /// copy, so neither changes the loop.</summary>
    private static void Plain(Span<byte> dst, int w, int h, int dstPitch, int dstFormat, Span<byte> src, int srcPitch,
        int srcFormat, ReadOnlySpan<byte> palette, int paletteEntryBytes, ReadOnlySpan<float> hsv)
    {
        if (h == 0) return;
        int db = BytesPerPixel(dstFormat), sb = BytesPerPixel(srcFormat);
        Span<byte> slot = stackalloc byte[4];
        slot.Clear();
        int dstRow = 0, srcRow = 0;
        for (uint y = 0; y < (uint)h; y++)
        {
            int d = dstRow, s = srcRow;
            for (uint x = 0; x < (uint)w; x++)
            {
                if (hsv.IsEmpty && srcFormat == dstFormat)
                    CopyEqualFormat(dst, d, src, s, dstFormat);
                else
                {
                    Unpack(src, s, srcFormat, palette, paletteEntryBytes, slot);
                    if (!hsv.IsEmpty) Shift(slot, hsv);
                    Pack(dst, d, dstFormat, slot);
                }
                d += db;
                s += sb;
            }
            dstRow += dstPitch;
            srcRow += srcPitch;
        }
    }

    /// <summary>0099C510's branch for the targets 0x11..0x13 (0099FB96..009A02CB; Ghidra drops its jump tables, so the code at 0099FCFA..0099FFFB
    /// was disassembled apart): a luminance-difference (bump) pack. For each of h rows (unsigned, none when h is 0) the source row is y * srcPitch,
    /// the row above it the same row when y is 0 and the row below it the same row when y is sh - 1 (sh, not h); for each of w pixels five slots
    /// are unpacked by the source format (tables 9A074C, 9A0784, 9A07BC, 9A07F4, 9A082C: 1 b, g, r; 2 / 3 the dword; 4, 6, 7 and 8 b, g, r from the
    /// 16- / 8-bit value without alpha; 9 b = g = r = 0; 0xE the byte three times; 5, 0xA..0xD and any other format nothing): the pixel, the one to
    /// its right (+bpp), the one to its left (-bpp), the one above and the one below. Each slot's luminance (b * 0x1275 + g * 0xB725 + r * 0x3666)
    /// &gt;&gt; 16; du = Y(left) - Y(right), or, when Y(pixel) is below both, the larger of Y(left) - Y(pixel) and Y(pixel) - Y(right) (signed); dv
    /// = Y(below) - Y(above); l = 0x7F when Y(pixel) &lt;= 1, else 0x3F. 0x11 writes the bytes du, dv; 0x12 the word (((dv &gt;&gt; 3 &amp; 0x1F) |
    /// (l &amp; 0xFFFC) &lt;&lt; 3) &lt;&lt; 5) | (du &gt;&gt; 3 &amp; 0x1F) (arithmetic shifts); 0x13 du, dv, l, 0; the destination advances by
    /// what was written. The slots live across the call (0 before the first pixel: nothing in the call wrote them), so a source without an unpack
    /// keeps what the last one left. Left and right are not clamped at the row ends: the first pixel's left neighbour lies before the source and
    /// the last row's last right neighbour after it. Both sources of 0094ACC0 are allocations of their own (the TGA pixels _malloc'd by 009D2EA0 at
    /// exactly bytes x width x height, the conversion block AllocateMemory(w * h * 4)), so those bytes are the heap allocator's header / tail, not
    /// game data: read as 0, as is any byte a slot reads outside the source span.</summary>
    private static void BumpPack(Span<byte> dst, int w, int h, int dstPitch, int dstFormat, ReadOnlySpan<byte> src, int sh,
        int srcPitch, int srcFormat)
    {
        if (h == 0) return;
        int sb = BytesPerPixel(srcFormat);
        Span<byte> cur = stackalloc byte[4], right = stackalloc byte[4], left = stackalloc byte[4],
            above = stackalloc byte[4], below = stackalloc byte[4];
        cur.Clear(); right.Clear(); left.Clear(); above.Clear(); below.Clear();
        bool unpacks = srcFormat is >= 1 and <= 0xE;
        for (uint y = 0; y < (uint)h; y++)
        {
            int d = unchecked((int)(y * (uint)dstPitch));
            int c = unchecked((int)(y * (uint)srcPitch));
            int a = y == 0 ? c : c - srcPitch;
            int b = y == (uint)(sh - 1) ? c : c + srcPitch;
            int r = c + sb;
            for (uint x = 0; x < (uint)w; x++)
            {
                if (unpacks)
                {
                    BumpUnpack(src, c, srcFormat, cur);
                    BumpUnpack(src, r, srcFormat, right);
                    BumpUnpack(src, c - sb, srcFormat, left);
                    BumpUnpack(src, a, srcFormat, above);
                    BumpUnpack(src, b, srcFormat, below);
                }
                int yc = Luminance(cur), yr = Luminance(right), yl = Luminance(left);
                int ya = Luminance(above), yb = Luminance(below);
                int du = yl - yr;
                int dv = yb - ya;
                if (yc < yl && yc < yr)
                {
                    du = yl - yc;
                    if (du < yc - yr) du = yc - yr;
                }
                int l = yc <= 1 ? 0x7F : 0x3F;
                switch (dstFormat)
                {
                    case 0x11:
                        dst[d] = (byte)du; dst[d + 1] = (byte)dv;
                        d += 2;
                        break;
                    case 0x12:
                    {
                        int v = ((dv >> 3 & 0x1F) | (l & 0xFFFC) << 3) << 5 | (du >> 3 & 0x1F);
                        dst[d] = (byte)v; dst[d + 1] = (byte)(v >> 8);
                        d += 2;
                        break;
                    }
                    case 0x13:
                        dst[d] = (byte)du; dst[d + 1] = (byte)dv; dst[d + 2] = (byte)l; dst[d + 3] = 0;
                        d += 4;
                        break;
                }
                c += sb; r += sb; a += sb; b += sb;
            }
        }

        static int Luminance(ReadOnlySpan<byte> p) => (p[0] * 0x1275 + p[1] * 0xB725 + p[2] * 0x3666) >> 16 & 0xFF;
    }

    // The bump branch's unpack of one slot (tables 9A074C..9A082C): b, g, r only (the dword formats copy all four bytes);
    // a byte outside the source reads 0 (allocator header / tail, see BumpPack).
    private static void BumpUnpack(ReadOnlySpan<byte> src, int at, int format, Span<byte> slot)
    {
        switch (format)
        {
            case 1:
                slot[0] = At(src, at); slot[1] = At(src, at + 1); slot[2] = At(src, at + 2);
                break;
            case 2 or 3:
                slot[0] = At(src, at); slot[1] = At(src, at + 1); slot[2] = At(src, at + 2); slot[3] = At(src, at + 3);
                break;
            case 4:
            {
                int v = At(src, at) | At(src, at + 1) << 8;
                slot[2] = (byte)(v >> 8 & 0xF8); slot[1] = (byte)(v >> 3 & 0xFC); slot[0] = (byte)(v << 3);
                break;
            }
            case 6:
            {
                int v = At(src, at) | At(src, at + 1) << 8;
                slot[2] = (byte)(v >> 7 & 0xF8); slot[1] = (byte)(v >> 2 & 0xF8); slot[0] = (byte)(v << 3);
                break;
            }
            case 7:
            {
                int v = At(src, at) | At(src, at + 1) << 8;
                slot[0] = (byte)(v << 4); slot[1] = (byte)(v & 0xF0); slot[2] = (byte)(v >> 4 & 0xF0);
                break;
            }
            case 8:
            {
                int v = At(src, at);
                slot[2] = (byte)(v & 0xE0); slot[1] = (byte)((v & 0xFC) << 3); slot[0] = (byte)(v << 6);
                break;
            }
            case 9:
                slot[0] = 0; slot[1] = 0; slot[2] = 0;
                break;
            case 0xE:
            {
                byte v = At(src, at);
                slot[0] = v; slot[1] = v; slot[2] = v;
                break;
            }
        }

        static byte At(ReadOnlySpan<byte> s, int i) => (uint)i < (uint)s.Length ? s[i] : (byte)0;
    }

    // 0099C510's raw copy for equal formats without the HSV shift (tables 9A06CC / 9A06B0, asm 0099F7DB..0099F899).
    private static void CopyEqualFormat(Span<byte> dst, int d, ReadOnlySpan<byte> src, int s, int format)
    {
        switch (format)
        {
            case 1:
                dst[d] = src[s]; dst[d + 1] = src[s + 1]; dst[d + 2] = src[s + 2];
                break;
            case 2 or 3:
                src.Slice(s, 4).CopyTo(dst[d..]);
                break;
            case 4:
            {
                int v = src[s] | src[s + 1] << 8;
                Word(dst, d, (v & 0x7E0) | v >> 11 | v << 11);
                break;
            }
            case 6:
            {
                int v = src[s] | src[s + 1] << 8;
                Word(dst, d, ((v & 0x3E0) | v << 10) << 1 | (((v >> 6) | (v & 0x7C00)) & 0xFFFF) >> 9);
                break;
            }
            case 7:
            {
                int v = src[s] | src[s + 1] << 8;
                Word(dst, d, (((v >> 8) | (v & 0xF00)) & 0xFFFF) >> 4 | ((v & 0xF0) | (v & 0xFF) << 8) << 4);
                break;
            }
            case 8 or 9 or 0xE:
                dst[d] = src[s];
                break;
        }

        static void Word(Span<byte> b, int i, int v) { b[i] = (byte)v; b[i + 1] = (byte)(v >> 8); }
    }

    /// <summary>GetTexturePixelFormatBytesPerPixel 00968AC0: 1 -> 3; 2, 3, 0x13 -> 4; 4, 6, 7, 0x11, 0x12 -> 2; 8, 9, 0xD,
    /// 0xE -> 1; any other -> 0.</summary>
    public static int BytesPerPixel(int format) => format switch
    {
        1 => 3,
        2 or 3 or 0x13 => 4,
        4 or 6 or 7 or 0x11 or 0x12 => 2,
        8 or 9 or 0xD or 0xE => 1,
        _ => 0,
    };

    /// <summary>0099C510's other-pair branch for equal sizes with the mip flag (0099D5F3..0099E931). Width 1: the first source pixel unpacked and packed into the
    /// destination's first pixel. Otherwise for y &lt; h / 2 and x &lt; w / 2 (an odd last row / column is dropped): the source block (2x, 2y) unpacked by the source
    /// format (jump tables 9A033C / 9A0374 / 9A03AC / 9A03E4: p0 top-left, p1 right, p2 below, p3 below-right), packed by the destination format (tables 9A041C /
    /// 9A0454 / 9A048C / 9A04C4) at destination row 2y, column 2x (+0, +bpp, +pitch, +pitch+bpp), then p0 packed by the source format (table 9A04FC) into the source
    /// at row y, column x at the source pitch, so the next level reads that point-sampled half. With the HSV shift each unpacked slot goes through
    /// EnbHslAdjust.AdjustArgb (00402707, chop repack) back into the slot before it is packed. Source formats without an unpack (5, 0xA..0xC, a palette whose entries
    /// are not 3 or 4 bytes) leave the slot holding the previous pixel, 0 on the first block (nothing in the call wrote it).</summary>
    private static void OtherFormatMip(Span<byte> dst, int w, int h, int dstPitch, int dstFormat, Span<byte> src, int srcPitch,
        int srcFormat, ReadOnlySpan<byte> palette, int paletteEntryBytes, ReadOnlySpan<float> hsv)
    {
        int db = BytesPerPixel(dstFormat), sb = BytesPerPixel(srcFormat);
        Span<byte> p0 = stackalloc byte[4], p1 = stackalloc byte[4], p2 = stackalloc byte[4], p3 = stackalloc byte[4];
        if (w == 1)
        {
            Unpack(src, 0, srcFormat, palette, paletteEntryBytes, p0);
            if (!hsv.IsEmpty) Shift(p0, hsv);
            Pack(dst, 0, dstFormat, p0);
            return;
        }
        for (int y = 0; y < h >> 1; y++)
        {
            for (int x = 0; x < w >> 1; x++)
            {
                int s = 2 * y * srcPitch + 2 * x * sb;
                Unpack(src, s, srcFormat, palette, paletteEntryBytes, p0);
                Unpack(src, s + sb, srcFormat, palette, paletteEntryBytes, p1);
                Unpack(src, s + srcPitch, srcFormat, palette, paletteEntryBytes, p2);
                Unpack(src, s + srcPitch + sb, srcFormat, palette, paletteEntryBytes, p3);
                if (!hsv.IsEmpty)
                {
                    Shift(p0, hsv);
                    Shift(p1, hsv);
                    Shift(p2, hsv);
                    Shift(p3, hsv);
                }
                int d = 2 * y * dstPitch + 2 * x * db;
                Pack(dst, d, dstFormat, p0);
                Pack(dst, d + db, dstFormat, p1);
                Pack(dst, d + dstPitch, dstFormat, p2);
                Pack(dst, d + dstPitch + db, dstFormat, p3);
                Pack(src, y * srcPitch + x * sb, srcFormat, p0);
            }
        }
    }

    /// <summary>0099B250(w, h, dst, dstPitch, dstFormat, src, srcPitch, srcFormat, next, nextPitch, hsv): for each 2x2
    /// block of the w x h source (h / 2 rows, w / 2 blocks; unsigned halves) the four pixels written to the destination at
    /// the same places in its format, and their average ((p &gt;&gt; 2) &amp; 0x3F3F3F3F, summed) written to next at
    /// (x / 2, y / 2) in the destination format. Both formats 2: dwords copied; the rows advance by the pitches &gt;&gt; 2
    /// dwords twice (destination, source) and next's by its pitch &amp; ~3. Otherwise the pixels go through 0099C510's
    /// unpack and pack (the same per-format code; the luminance format 0xE as there), destination row 2y at dstPitch * 2y,
    /// next's row at nextPitch * y. The hsv shift is on when any of hsv[0..2] differs from 0.0 (00AE7244); it changes
    /// only the averages, through EnbHslAdjust.AdjustArgb: the format-2 path calls 0048FFB0 (the 1/255 unpack, thunk
    /// 0041076C) and ApplyHslColorAdjustment 004904B0 (thunk 00402707); the other path unpacks the same way inline,
    /// then ConvertRgbToHsl 00490150, h += hsv[0] and s += hsv[1] only for h &gt;= 0, v += hsv[2], h wrapped by 360
    /// once each way, s and v clamped to [0, 1], ConvertHslToRgb 004902D0 - for the finite channels a byte gives, the
    /// same arithmetic as 004904B0. Both repack x 255 at chop (FLDCW 0xC00) as b | a &lt;&lt; 24 | r &lt;&lt; 16 | g
    /// &lt;&lt; 8, alpha included. A source format without an unpack (0, 5, 0xA..0xD, above 0xE) falls through
    /// its jump table: each pixel slot keeps the previous block's bytes (0 before the first).</summary>
    public static void CopyAndHalve(int w, int h, Span<byte> dst, int dstPitch, int dstFormat, ReadOnlySpan<byte> src, int srcPitch,
        int srcFormat, Span<byte> next, int nextPitch, ReadOnlySpan<float> hsv)
    {
        bool shifted = hsv[0] != 0f || hsv[1] != 0f || hsv[2] != 0f;
        uint rows = (uint)h >> 1, cols = (uint)w >> 1;
        const uint Mask = 0x3F3F3F3F;
        if (srcFormat == dstFormat && srcFormat == 2)
        {
            int dp = (int)((uint)dstPitch >> 2), sp = (int)((uint)srcPitch >> 2);
            int dRow = 0, sRow = 0, nRow = 0;
            for (uint y = 0; y < rows; y++)
            {
                int d = dRow, s = sRow, n = nRow;
                for (uint x = 0; x < cols; x++)
                {
                    uint p2 = Dword(src, s + sp); SetDword(dst, d + dp, p2);
                    uint p0 = Dword(src, s); SetDword(dst, d, p0);
                    uint p3 = Dword(src, s + sp + 1); SetDword(dst, d + 1 + dp, p3);
                    uint p1 = Dword(src, s + 1); SetDword(dst, d + 1, p1);
                    d += 2;
                    s += 2;
                    uint average = (p1 >> 2 & Mask) + (p3 >> 2 & Mask) + (p0 >> 2 & Mask) + (p2 >> 2 & Mask);
                    if (shifted) average = EnbHslAdjust.AdjustArgb(average, hsv);
                    BinaryPrimitives.WriteUInt32LittleEndian(next[n..], average);
                    n += 4;
                }
                dRow += dp * 2;
                sRow += sp * 2;
                nRow += nextPitch & ~3;
            }
            return;
        }
        if (rows == 0 || cols == 0) return;
        // A source format without an unpack (0, 5, 0xA..0xD, above 0xE): the bounds-checked jump table falls through and
        // each pixel slot keeps the bytes the previous block left in it (0 before the first, as nothing in the call
        // wrote it).
        bool unpacks = srcFormat is not (< 1 or 5 or (>= 0xA and <= 0xD) or > 0xE);
        int sb = BytesPerPixel(srcFormat), db = BytesPerPixel(dstFormat);
        Span<byte> p = stackalloc byte[16];
        p.Clear();
        Span<byte> slot = stackalloc byte[4];
        for (uint y = 0; y < rows; y++)
        {
            int d = (int)y * dstPitch * 2, s = (int)y * srcPitch * 2, n = (int)y * nextPitch;
            for (uint x = 0; x < cols; x++)
            {
                if (unpacks) Unpack(src, s, srcFormat, null, 0, p[..4]);
                Pack(dst, d, dstFormat, p[..4]);
                if (unpacks) Unpack(src, s + sb, srcFormat, null, 0, p[4..8]);
                Pack(dst, d + db, dstFormat, p[4..8]);
                if (unpacks) Unpack(src, s + srcPitch, srcFormat, null, 0, p[8..12]);
                Pack(dst, d + dstPitch, dstFormat, p[8..12]);
                if (unpacks) Unpack(src, s + srcPitch + sb, srcFormat, null, 0, p[12..]);
                Pack(dst, d + dstPitch + db, dstFormat, p[12..]);
                uint average = (BinaryPrimitives.ReadUInt32LittleEndian(p[12..]) >> 2 & Mask)
                    + (BinaryPrimitives.ReadUInt32LittleEndian(p[8..]) >> 2 & Mask)
                    + (BinaryPrimitives.ReadUInt32LittleEndian(p[4..]) >> 2 & Mask)
                    + (BinaryPrimitives.ReadUInt32LittleEndian(p) >> 2 & Mask);
                if (shifted) average = EnbHslAdjust.AdjustArgb(average, hsv);
                BinaryPrimitives.WriteUInt32LittleEndian(slot, average);
                Pack(next, n, dstFormat, slot);
                d += db * 2;
                s += sb * 2;
                n += db;
            }
        }

        static uint Dword(ReadOnlySpan<byte> bytes, int index) => BinaryPrimitives.ReadUInt32LittleEndian(bytes[(index * 4)..]);
        static void SetDword(Span<byte> bytes, int index, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(bytes[(index * 4)..], value);
    }

    // 0099C510's hsv step on an unpacked slot: the slot read as an A8R8G8B8 dword, adjusted and stored back.
    private static void Shift(Span<byte> bgra, ReadOnlySpan<float> hsv)
        => BinaryPrimitives.WriteUInt32LittleEndian(bgra, EnbHslAdjust.AdjustArgb(BinaryPrimitives.ReadUInt32LittleEndian(bgra), hsv));

    // 0099C510's unpack (tables 9A033C..9A03E4) into the slot bytes B, G, R, A.
    private static void Unpack(ReadOnlySpan<byte> src, int at, int format, ReadOnlySpan<byte> palette, int paletteEntryBytes, Span<byte> bgra)
    {
        switch (format)
        {
            case 1:
                bgra[0] = src[at]; bgra[1] = src[at + 1]; bgra[2] = src[at + 2]; bgra[3] = 0xFF;
                break;
            case 2 or 3:
                src.Slice(at, 4).CopyTo(bgra);
                break;
            case 4:
            {
                int v = src[at] | src[at + 1] << 8;
                bgra[0] = (byte)(v << 3); bgra[1] = (byte)(v >> 3 & 0xFC); bgra[2] = (byte)(v >> 8 & 0xF8); bgra[3] = 0xFF;
                break;
            }
            case 6:
            {
                int v = src[at] | src[at + 1] << 8;
                bgra[0] = (byte)(v << 3); bgra[1] = (byte)(v >> 2 & 0xF8); bgra[2] = (byte)(v >> 7 & 0xF8);
                bgra[3] = (v & 0x8000) != 0 ? (byte)0xFF : (byte)0;
                break;
            }
            case 7:
            {
                int v = src[at] | src[at + 1] << 8;
                bgra[0] = (byte)(v << 4); bgra[1] = (byte)(v & 0xF0); bgra[2] = (byte)(v >> 4 & 0xF0); bgra[3] = (byte)(v >> 8 & 0xF0);
                break;
            }
            case 8:
            {
                int v = src[at];
                bgra[0] = (byte)(v << 6); bgra[1] = (byte)((v & 0xFC) << 3); bgra[2] = (byte)(v & 0xE0); bgra[3] = 0xFF;
                break;
            }
            case 9:
                bgra[0] = 0; bgra[1] = 0; bgra[2] = 0; bgra[3] = src[at];
                break;
            case 0xD:
            {
                int i = src[at];
                if (paletteEntryBytes == 3)
                {
                    bgra[0] = palette[i * 3 + 2]; bgra[1] = palette[i * 3 + 1]; bgra[2] = palette[i * 3]; bgra[3] = 0xFF;
                }
                else if (paletteEntryBytes == 4)
                {
                    bgra[0] = palette[i * 4 + 3]; bgra[1] = palette[i * 4 + 2]; bgra[2] = palette[i * 4 + 1]; bgra[3] = palette[i * 4];
                }
                break;
            }
            case 0xE:
                bgra[0] = src[at]; bgra[1] = src[at]; bgra[2] = src[at]; bgra[3] = 0xFF;
                break;
        }
    }

    // 0099C510's pack (tables 9A041C..9A04FC, the same code for every slot): nothing for formats 5 and 0xA..0xC; R3G3B2 (8)
    // is stored as a word, so its second byte (0) lands on the next byte when that is inside the buffer.
    private static void Pack(Span<byte> dst, int at, int format, ReadOnlySpan<byte> bgra)
    {
        byte b = bgra[0], g = bgra[1], r = bgra[2], a = bgra[3];
        switch (format)
        {
            case 1:
                dst[at] = b; dst[at + 1] = g; dst[at + 2] = r;
                break;
            case 2 or 3:
                bgra.CopyTo(dst[at..]);
                break;
            case 4:
                Word(dst, at, (r & 0xF8) << 8 | (g & 0xFC) << 3 | b >> 3);
                break;
            case 6:
                Word(dst, at, (a != 0 ? 0x8000 : 0) | (r & 0xF8) << 7 | (g & 0xF8) << 2 | b >> 3);
                break;
            case 7:
                Word(dst, at, (a & 0xF0) << 8 | (r & 0xF0) << 4 | g & 0xF0 | b >> 4);
                break;
            case 8:
                dst[at] = (byte)(r & 0xE0 | g >> 3 & 0x1C | b >> 6);
                if (at + 1 < dst.Length) dst[at + 1] = 0;
                break;
            case 9:
                dst[at] = b;
                break;
            case 0xE:
                dst[at] = (byte)((b * 0x1275 + g * 0xB725 + r * 0x3666) >> 16);
                break;
        }

        static void Word(Span<byte> d, int i, int v) { d[i] = (byte)v; d[i + 1] = (byte)(v >> 8); }
    }

    private static void SameFormat(Span<byte> dstBytes, int w, int h, int dp, Span<byte> srcBytes, int sw, int sh, int sp,
        bool mip, ReadOnlySpan<float> hsv)
    {
        static uint Px(uint v, ReadOnlySpan<float> hsv) => hsv.IsEmpty ? v : EnbHslAdjust.AdjustArgb(v, hsv);
        var dst = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(dstBytes);
        var src = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(srcBytes);
        if (w != sw || h != sh)
        {
            for (uint y = 0; y < (uint)h; y++)
                for (uint x = 0; x < (uint)w; x++)
                    dst[(int)(y * (uint)dp + x)] = Px(src[(int)(y * (uint)sh / (uint)h * (uint)sp + x * (uint)sw / (uint)w)], hsv);
            return;
        }
        if (!mip)
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    dst[y * dp + x] = Px(src[y * sp + x], hsv);
            return;
        }
        if (w == 1)
        {
            dst[0] = Px(src[0], hsv);
            return;
        }
        for (int by = 0; by < h >> 1; by++)
        {
            for (int bx = 0; bx < w >> 1; bx++)
            {
                int s = 2 * by * sp + 2 * bx;
                uint a = Px(src[s], hsv), b = Px(src[s + 1], hsv), c = Px(src[s + sp], hsv), d = Px(src[s + sp + 1], hsv);
                int o = 2 * by * dp + 2 * bx;
                dst[o + dp] = c;
                dst[o] = a;
                dst[o + dp + 1] = d;
                dst[o + 1] = b;
                src[by * sp + bx] = (b >> 2 & 0x3F3F3F3F) + (d >> 2 & 0x3F3F3F3F) + (a >> 2 & 0x3F3F3F3F) + (c >> 2 & 0x3F3F3F3F);
            }
        }
    }

    /// <summary>0094A4B0: each level with locked bits unlocked (vt+0x44) and its bits slot cleared, the texture given the D3D texture (vt+0xC with
    /// (texture, 1, 0)), the D3D texture released; state 3.</summary>
    public void Finish()
    {
        UnlockLevels();
        GiveTexture(true);
        State = 3;
    }

    // On the device thread: the texture that was to be filled goes, and the missing texture is given in its place.
    private void ReplaceFailed()
    {
        if (Failure is not { } failure) return;
        D3DTexture!.Release();
        D3DTexture = Dx8.GetMissingTexture();
        EnbTextureLoader.LoadFailed?.Invoke(Texture!.PathName, failure);
    }

}
