using System.Buffers.Binary;
using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>The DDS image retail reads textures from (009A0870 and its methods): +0x00 / +0x04 the size after the reduction,
/// +0x08 / +0x0C the full size, +0x10 levels, +0x14 file size, +0x18 reduction, +0x1C data, +0x20 the WW3D format, +0x24 /
/// +0x28 the level sizes and offsets, +0x2C the 0x7C-byte DDSURFACEDESC2, +0xA8 the path. Files come from the factory at
/// PTR_00BC77DC.</summary>
public sealed class EnbDdsImage
{
    private readonly IEnbFileFactory files;

    /// <summary>+0x00</summary>
    public int Width;
    /// <summary>+0x04</summary>
    public int Height;
    /// <summary>+0x08: dwWidth.</summary>
    public int FullWidth;
    /// <summary>+0x0C: dwHeight.</summary>
    public int FullHeight;
    /// <summary>+0x10</summary>
    public int Levels;
    /// <summary>+0x14</summary>
    public int FileSize;
    /// <summary>+0x18</summary>
    public int Reduction;
    /// <summary>+0x1C: the kept levels' bytes (009A0B80), a native block until Free; none before LoadData.</summary>
    public Memory<byte> Data;
    private EnbNativeBlock? _data;
    /// <summary>+0x20: the WW3D format of ddpf.dwFourCC (00995980).</summary>
    public int Format;
    /// <summary>+0x24</summary>
    public int[]? LevelSizes;
    /// <summary>+0x28: offsets into Data.</summary>
    public int[]? LevelOffsets;
    /// <summary>+0x2C: the DDSURFACEDESC2 (dwSize +0, dwHeight +8, dwWidth +0xC, dwMipMapCount +0x18, dwFourCC +0x50).</summary>
    public byte[] Header = new byte[0x7C];
    /// <summary>+0xA8: the path with "dds" over its last three characters.</summary>
    public string Path;

    /// <summary>009A0870: fields 0 and the reduction; the path (strncpy 0x100) with its last three characters made "dds";
    /// the file resolved, available and opened (mode 1); the size; the 4-byte magic (not compared) and the 0x7C header; a
    /// read that is empty or not dwSize long stops there ("File %s loading failed" is a log). Else the format from dwFourCC
    /// (00995980), the levels: dwMipMapCount (0 -> 1), less the reduction when it is smaller, else 1 with the reduction
    /// one less; 1 when under 3, else 2 fewer (the two smallest dropped). The full and reduced sizes; level 0's bytes
    /// (h / 4) * (w / 4) * (8 for DXT1 0x14, 16 for 0x15..0x18), quartered (only while over 16) once per reduced level, then
    /// each kept level's size and running offset with the same quartering; the file closed. The file returns to the
    /// factory on every exit (ReleaseResolvedFile).</summary>
    public EnbDdsImage(IEnbFileFactory files, string path, int reduction)
    {
        this.files = files;
        Reduction = reduction;
        string p = path.Length > 0x100 ? path[..0x100] : path;
        Path = p.Length >= 3 ? p[..^3] + "dds" : p;
        var file = files.GetFile(Path);
        if (file is null) return;
        if (file.IsAvailable(0) && file.Open(1) != 0)
        {
            FileSize = file.Size();
            Span<byte> magic = stackalloc byte[4];
            if (file.Read(magic) != 0)
            {
                int read = file.Read(Header);
                if (read != 0 && read == BinaryPrimitives.ReadInt32LittleEndian(Header)) ReadLevels(file);
            }
        }
        files.ReturnFile(file);
    }

    /// <summary>The destructor 009A0AB0: the bytes are given back. Whoever loaded them calls it.</summary>
    public void Free()
    {
        _data?.Free();
        _data = null;
        Data = default;
    }

    private void ReadLevels(IEnbFileClass file)
    {
        Format = EnbDX8Wrapper.FromD3DFormat(BinaryPrimitives.ReadUInt32LittleEndian(Header.AsSpan(0x50)));
        uint levels = BinaryPrimitives.ReadUInt32LittleEndian(Header.AsSpan(0x18));
        if (levels == 0) levels = 1;
        // Not as in retail, which trusts the header: no more levels than a size of 32 bits has, and see below.
        if (levels > 32)
        {
            Refuse(file);
            return;
        }
        if ((uint)Reduction < levels) levels -= (uint)Reduction;
        else
        {
            levels = 1;
            Reduction--;
        }
        levels = levels < 3 ? 1 : levels - 2;
        Levels = (int)levels;
        uint fullWidth = BinaryPrimitives.ReadUInt32LittleEndian(Header.AsSpan(0xC));
        uint fullHeight = BinaryPrimitives.ReadUInt32LittleEndian(Header.AsSpan(8));
        FullWidth = (int)fullWidth;
        FullHeight = (int)fullHeight;
        Width = (int)(fullWidth >> (Reduction & 0x1F));
        Height = (int)(fullHeight >> (Reduction & 0x1F));
        uint size = LevelZeroSize();
        LevelSizes = new int[Levels];
        LevelOffsets = new int[Levels];
        for (int i = Reduction; i != 0; i--)
            if (size > 0x10) size >>= 2;
        int offset = 0;
        for (int level = 0; level < Levels; level++)
        {
            LevelSizes[level] = (int)size;
            LevelOffsets[level] = offset;
            offset += (int)size;
            if (size > 0x10) size >>= 2;
        }
        if (!HoldsItsPicture())
        {
            Refuse(file);
            return;
        }
        file.Close();
    }

    private void Refuse(IEnbFileClass file)
    {
        EnbRetailReport.LogErrorMessage(0x00BDA908, 0x00B750D4, 0x00BDA908, 0, 0x00B750E0, "a dds file without the levels it says it has"u8.ToArray());
        (LevelSizes, LevelOffsets, Levels) = (null, null, 0);
        file.Close();
    }

    // The whole picture lies in the file. (28 of the installed files have no smaller level for the reduction a thumbnail asks for: they stay as they are, see CopyLevel.)
    private bool HoldsItsPicture()
    {
        if (FullWidth <= 0 || FullHeight <= 0) return false;
        ulong blocks = ((ulong)FullWidth + 3 >> 2) * ((ulong)FullHeight + 3 >> 2);
        return blocks * BlockBytes <= (ulong)Math.Max(0, FileSize - 4 - 0x7C);
    }

    private uint BlockBytes => Format == 0x14 ? 8u : Format is > 0x14 and < 0x19 ? 0x10u : 1u;

    // Not as in retail, which reads on behind the data: all blocks of the level are there.
    private bool HasBlocks(int level)
        => (ulong)LevelOffsets![level] + ((ulong)LevelWidth(level) + 3 >> 2) * ((ulong)LevelHeight(level) + 3 >> 2) * BlockBytes <= (ulong)Data.Length;

    private uint LevelZeroSize()
    {
        uint size = ((uint)FullHeight >> 2) * ((uint)FullWidth >> 2);
        if (Format == 0x14) size *= 8;
        else if (Format is > 0x14 and < 0x19) size *= 0x10;
        return size;
    }

    /// <summary>009A0B80: once (no data yet, both level arrays set): the file resolved and available, opened; the bytes after
    /// the magic and header, less the reduced levels' bytes (same quartering), which are skipped (Seek(4 + dwSize + skipped,
    /// 1)); a non-zero remainder under 0x80000000 is read into Data; the file closed; true. No remainder or no file: false.
    /// Not as in retail: false too when there is no memory for them, where retail reads into the null.</summary>
    public bool LoadData()
    {
        if (!Data.IsEmpty || LevelSizes is null || LevelOffsets is null) return false;
        var file = files.GetFile(Path);
        if (file is null) return false;
        if (!file.IsAvailable(0))
        {
            files.ReturnFile(file);
            return false;
        }
        file.Open(1);
        int headerSize = BinaryPrimitives.ReadInt32LittleEndian(Header);
        uint remaining = (uint)(file.Size() - 4 - headerSize);
        if (remaining == 0)
        {
            files.ReturnFile(file);
            return false;
        }
        uint size = LevelZeroSize();
        uint skipped = 0;
        for (int i = Reduction; i != 0; i--)
        {
            skipped += size;
            remaining -= size;
            if (size > 0x10) size >>= 2;
        }
        file.Seek(headerSize + 4 + (int)skipped, 1);
        bool read = true;
        if (remaining != 0 && remaining < 0x80000000)
        {
            _data = EnbNativeBlock.TryMake(remaining);
            if (_data is null) read = false;
            else
            {
                Data = _data.Memory;
                file.Read(Data.Span);
            }
        }
        file.Close();
        files.ReturnFile(file);
        return read;
    }

    /// <summary>009A0AE0: the level's width, at least 4.</summary>
    public int LevelWidth(int level) => Math.Max(4, (int)((uint)Width >> (level & 0x1F)));

    /// <summary>009A0B00 (0094A890 calls it; 009A0D30 reads +4 the same way): the level's height, at least 4.</summary>
    public int LevelHeight(int level) => Math.Max(4, (int)((uint)Height >> (level & 0x1F)));

    // 009A0D30's shifted endpoint pair: c1 (high half) and c0 each expanded to 8-bit channels, adjusted (004904B0 through
    // EnbHslAdjust.AdjustArgb with alpha 0, which leaves the alpha byte 0) and packed back to 565 from the repacked bytes:
    // ((R1 & 0xF8) << 5 | G1 & 0xFC) << 6 | B1 & 0xF8) << 13 | ((R0 & 0xF8) << 5 | G0 & 0xFC) << 3 | B0 >> 3.
    private static uint AdjustEndpoints(uint colours, ReadOnlySpan<float> adj)
    {
        uint c1 = EnbHslAdjust.AdjustArgb(Expand(colours >> 16), adj);
        uint c0 = EnbHslAdjust.AdjustArgb(Expand(colours & 0xFFFF), adj);
        return Pack565Pair(c1, c0);

        static uint Expand(uint c) => (c & 0xF800) << 8 | (c & 0x7E0) << 5 | (c & 0x1F) << 3;
    }

    // 009A1911..009A1976: the repacked bytes back to a 565 pair, c1 in the high half.
    private static uint Pack565Pair(uint c1, uint c0) =>
        (((c1 >> 16 & 0xF8) << 5 | c1 >> 8 & 0xFC) << 6 | c1 & 0xF8) << 13
        | ((c0 >> 16 & 0xF8) << 5 | c0 >> 8 & 0xFC) << 3 | (c0 & 0xFF) >> 3;

    /// <summary>009A0CA0(level, surface, hsv) (thiscall, RET 0xC): the surface's description (vt+0x20), the whole surface
    /// locked (vt+0x24, flags 0), 009A0D30(level, 00995980(Format), Width, Height, the bits, the pitch, hsv), unlocked
    /// (vt+0x28); failures only format their text (00921140).</summary>
    public void CopyLevelToSurface(int level, IEnbDX8Surface surface, Vector3 hsv)
    {
        var desc = surface.GetDesc();
        var bits = surface.LockRect(null, 0, out int pitch).Span;
        CopyLevel(level, EnbDX8Wrapper.FromD3DFormat(desc.Format), desc.Width, desc.Height, bits, pitch, hsv);
        surface.UnlockRect();
    }

    /// <summary>009A0D30: the level's bytes (Data + LevelOffsets[level]) into dst. The HSV shift counts as set when any
    /// component is not 0.0 (DAT_00AE7244). Same format and the level's size: unshifted, LevelSizes[level] bytes copied as
    /// they are; shifted, DXT1 (0x14) and DXT5 (0x18) adjust each block's two 565 endpoints (the colour dword's high half
    /// first): each channel expanded ((c &amp; 0xF800) &gt;&gt; 8, (c &amp; 0x7E0) &gt;&gt; 3, (c &amp; 0x1F) &lt;&lt; 3) times 1/255
    /// (DXT1 through 0048FFB0, DXT5 inline, alpha 0), ApplyHslColorAdjustment 004904B0, repacked with chop x 255.0 and
    /// packed back to 565 from the bytes of that repack; DXT1 copies the index dword, DXT5 the 8 alpha bytes and the
    /// index dword; other formats write nothing. The level's size in another
    /// format: DXT1 into DXT2 (0x15) makes 16-byte blocks of 0xFFFFFFFF 0xFFFFFFFF and the 8-byte DXT1 block; shifted
    /// (009A1495..009A19B8), each endpoint (c1 first) expanded with alpha 0, times 1/255, ConvertRgbToHsl 00490150 (thunk
    /// 0040D4B3), the shift added as the DXT5 endpoints do, s and l through Clamp 0048F3A0 (thunk 0040F7A4),
    /// ConvertHslToRgb 004902D0 (thunk 00406721) and the chop repack (AdjustDxt5Endpoint), then packed back to 565 and
    /// the index dword copied; any other pair converts per pixel
    /// through 009A2050 block by block (ConvertBlock). A size that is not the level's writes nothing. dstPitch is only 009A2050's.</summary>
    public void CopyLevel(int level, int dstFormat, int w, int h, Span<byte> dst, int dstPitch, Vector3 hsv)
    {
        if (Data.IsEmpty || LevelOffsets![level] > Data.Length) return;
        var src = Data.Span[LevelOffsets![level]..];
        bool shifted = hsv.X != 0f || hsv.Y != 0f || hsv.Z != 0f;
        bool levelSize = w == LevelWidth(level) && h == LevelHeight(level);
        if (dstFormat == Format && levelSize)
        {
            if (!shifted)
            {
                src[..Math.Min(LevelSizes![level], Math.Min(src.Length, dst.Length))].CopyTo(dst);
                return;
            }
            if (Format is not (0x14 or 0x18) || h == 0 || !HasBlocks(level)) return;
            Span<float> adj = [hsv.X, hsv.Y, hsv.Z];
            int s = 0, d = 0;
            for (int row = (h + 3) >> 2; row != 0; row--)
            {
                if (w == 0) continue;
                for (int col = (w + 3) >> 2; col != 0; col--)
                {
                    if (Format == 0x18)
                    {
                        src.Slice(s, 8).CopyTo(dst[d..]);
                        s += 8;
                        d += 8;
                    }
                    uint colours = BinaryPrimitives.ReadUInt32LittleEndian(src[s..]);
                    BinaryPrimitives.WriteUInt32LittleEndian(dst[d..], AdjustEndpoints(colours, adj));
                    src.Slice(s + 4, 4).CopyTo(dst[(d + 4)..]);
                    s += 8;
                    d += 8;
                }
            }
            return;
        }
        if (!levelSize || !HasBlocks(level)) return;
        if (Format == 0x14 && dstFormat == 0x15)
        {
            int s = 0, d = 0;
            if (shifted)
            {
                // 009A1495..009A19B8: per block the two 0xFFFFFFFF dwords, then the colour dword's endpoints c1 (high
                // half) and c0 adjusted through the HSL path, packed back to 565, then the index dword.
                Span<float> rgba = stackalloc float[4], hsl = stackalloc float[3];
                Span<float> adj = [hsv.X, hsv.Y, hsv.Z];
                for (int row = (h + 3) >> 2; row != 0; row--)
                {
                    if (w == 0) continue;
                    for (int col = (w + 3) >> 2; col != 0; col--)
                    {
                        BinaryPrimitives.WriteUInt32LittleEndian(dst[d..], 0xFFFFFFFF);
                        BinaryPrimitives.WriteUInt32LittleEndian(dst[(d + 4)..], 0xFFFFFFFF);
                        uint colours = BinaryPrimitives.ReadUInt32LittleEndian(src[s..]);
                        uint c1 = AdjustDxt5Endpoint(Expand565(colours >> 16), rgba, hsl, adj);
                        uint c0 = AdjustDxt5Endpoint(Expand565(colours & 0xFFFF), rgba, hsl, adj);
                        BinaryPrimitives.WriteUInt32LittleEndian(dst[(d + 8)..], Pack565Pair(c1, c0));
                        src.Slice(s + 4, 4).CopyTo(dst[(d + 12)..]);
                        d += 16;
                        s += 8;
                    }
                }
                return;
            }
            for (int row = (h + 3) >> 2; row != 0; row--)
            {
                if (w == 0) continue;
                for (int col = (w + 3) >> 2; col != 0; col--)
                {
                    BinaryPrimitives.WriteUInt32LittleEndian(dst[d..], 0xFFFFFFFF);
                    BinaryPrimitives.WriteUInt32LittleEndian(dst[(d + 4)..], 0xFFFFFFFF);
                    src.Slice(s, 8).CopyTo(dst[(d + 8)..]);
                    d += 16;
                    s += 8;
                }
            }
            return;
        }
        // 009A1A13: bpp of the destination, then 009A2050 per 4 x 4 block, rows of blocks dstPitch * 4 apart, blocks
        // bpp * 4 apart. 009A0D30 ORs the block results into a local byte (+0x23) that no path returns: every RET of
        // 009A0D30 leaves EAX as its loop left it (this one: the height), so the function is void and so is CopyLevel.
        int bpp = EnbTextureLoadTask.BytesPerPixel(dstFormat);
        Span<float> shift = [hsv.X, hsv.Y, hsv.Z];
        int rowStart = 0;
        for (uint y = 0; y < (uint)h; y += 4)
        {
            int at = rowStart;
            for (uint x = 0; x < (uint)w; x += 4)
            {
                ConvertBlock(dst[at..], dstPitch, dstFormat, level, x, y, shift);
                at += bpp * 4;
            }
            rowStart += dstPitch * 4;
        }
    }

    /// <summary>009A2050(dst, dstPitch, dstFormat, level, x, y, hsv) (from its asm): one 4 x 4 block of the level into dst.
    /// DXT1 (0x14): the block at +0x1C data + +0x28[level] + ((max(4, +0 &gt;&gt; level) &gt;&gt; 2) * (y &gt;&gt; 2) + (x &gt;&gt; 2))
    /// * 8; each 565 endpoint expanded as (((c &amp; 0xF800) &lt;&lt; 3 | c &amp; 0x7E0) &lt;&lt; 2 | c &amp; 0x1F) &lt;&lt; 3; c0 &gt; c1 the
    /// 4-colour mode (009A215B), else the 3-colour mode (009A2637), in either one both endpoints adjusted when a shift
    /// component is not 0.0 (00402707 with the chop repack: EnbHslAdjust.AdjustArgb, alpha 0); per row the index byte
    /// block[4 + row], 2 bits per pixel from the low end, the palette value (| 0xFF000000; the 3-colour index 3 is 0 and
    /// makes the result 1) written by the destination's writer, dst advancing bpp (00968AC0) a pixel and dstPitch a row.
    /// DXT5 (0x18) is ConvertDxt5Block; DXT2..DXT4 and other sources write nothing (009A262C, 0).</summary>
    public bool ConvertBlock(Span<byte> dst, int dstPitch, int dstFormat, int level, uint x, uint y, ReadOnlySpan<float> hsv)
    {
        int bpp = EnbTextureLoadTask.BytesPerPixel(dstFormat);
        // FCOMP against 0.0 (00AE7244), C3: an unordered component counts as 0.
        bool shifted = !(Zero(hsv[0]) && Zero(hsv[1]) && Zero(hsv[2]));
        if (Format == 0x18) return ConvertDxt5Block(dst, dstPitch, dstFormat, level, x, y, hsv, shifted, bpp);
        if (Format != 0x14) return false;
        uint levelWidth = (uint)Width >> (level & 0x1F);
        if (levelWidth < 4) levelWidth = 4;
        int block = LevelOffsets![level] + (int)(((levelWidth >> 2) * (y >> 2) + (x >> 2)) * 8);
        var src = Data.Span[block..];
        uint c0 = Expand565(BinaryPrimitives.ReadUInt16LittleEndian(src));
        uint c1 = Expand565(BinaryPrimitives.ReadUInt16LittleEndian(src[2..]));
        bool fourColour = c0 > c1;
        if (shifted)
        {
            c0 = EnbHslAdjust.AdjustArgb(c0, hsv);
            c1 = EnbHslAdjust.AdjustArgb(c1, hsv);
        }
        bool transparent = false;
        int rowAt = 0;
        uint pixel = 0;
        for (int row = 0; row < 4; row++)
        {
            int at = rowAt;
            rowAt += dstPitch;
            uint indices = src[4 + row];
            for (int col = 4; col != 0; col--)
            {
                uint index = indices & 3;
                if (fourColour)
                {
                    pixel = index switch
                    {
                        0 => c0 | 0xFF000000,
                        1 => c1 | 0xFF000000,
                        2 => Third(c0, c1) | 0xFF000000,
                        _ => Third(c1, c0) | 0xFF000000,
                    };
                }
                else
                {
                    switch (index)
                    {
                        case 0: pixel = c0 | 0xFF000000; break;
                        case 1: pixel = c1 | 0xFF000000; break;
                        case 2: pixel = Half(c0, c1) | 0xFF000000; break;
                        default: pixel = 0; transparent = true; break;
                    }
                }
                indices >>= 2;
                WritePixel(dst, at, dstFormat, pixel);
                at += bpp;
            }
        }
        return !fourColour && transparent;
    }

    /// <summary>009A2050's DXT5 source (009A2AF5..009A3405, from its asm): the 16-byte block at +0x1C data + +0x28[level]
    /// + ((max(4, +0 &gt;&gt; level) &gt;&gt; 2) * (y &gt;&gt; 2) + (x &gt;&gt; 2)) * 16; alpha a0 = byte 0, a1 = byte 1; a0 &gt; a1:
    /// the six (k a0 + (7 - k) a1 + 3) / 7 values (6 a0 + a1 first), else four (k a0 + (5 - k) a1 + 2) / 5 then 0 and
    /// 0xFF; the 3-bit alpha indices of bytes 2..7 (48 bits from the low end); the colour endpoints at +8 / +0xA expanded
    /// as DXT1's, always the 4-colour palette (switch 009A34AC: c0, c1, the thirds 009A31BD / 009A3203) with the alpha
    /// in the top byte; a shift adjusts each endpoint through ConvertRgbToHsl / ConvertHslToRgb (AdjustDxt5Endpoint);
    /// the pixel goes to the writer of 009A34BC (DXT1's writers); the result is the AND of the 16 alphas != 0xFF.</summary>
    private bool ConvertDxt5Block(Span<byte> dst, int dstPitch, int dstFormat, int level, uint x, uint y, ReadOnlySpan<float> hsv, bool shifted, int bpp)
    {
        uint levelWidth = (uint)Width >> (level & 0x1F);
        if (levelWidth < 4) levelWidth = 4;
        int block = LevelOffsets![level] + (int)(((levelWidth >> 2) * (y >> 2) + (x >> 2)) * 16);
        var src = Data.Span[block..];
        Span<uint> alpha = stackalloc uint[8];
        uint a0 = src[0], a1 = src[1];
        alpha[0] = a0;
        alpha[1] = a1;
        if (a0 > a1)
        {
            alpha[2] = (a1 + a0 * 6 + 3) / 7;
            alpha[3] = (a0 * 5 + a1 * 2 + 3) / 7;
            alpha[4] = (a1 * 3 + 3 + a0 * 4) / 7;
            alpha[5] = (a0 * 3 + 3 + a1 * 4) / 7;
            alpha[6] = (a1 * 5 + a0 * 2 + 3) / 7;
            alpha[7] = (a0 + a1 * 6 + 3) / 7;
        }
        else
        {
            alpha[2] = (a1 + a0 * 4 + 2) / 5;
            alpha[6] = 0;
            alpha[7] = 0xFF;
            alpha[3] = (a0 * 3 + a1 * 2 + 2) / 5;
            alpha[4] = (a1 * 3 + a0 * 2 + 2) / 5;
            alpha[5] = (a0 + a1 * 4 + 2) / 5;
        }
        uint c0 = Expand565(BinaryPrimitives.ReadUInt16LittleEndian(src[8..]));
        uint c1 = Expand565(BinaryPrimitives.ReadUInt16LittleEndian(src[10..]));
        if (shifted)
        {
            // The two endpoints share 009A2050's locals: the h left by c0 is the one c1's ConvertRgbToHsl sees.
            Span<float> rgba = stackalloc float[4];
            Span<float> hsl = stackalloc float[3];
            c0 = AdjustDxt5Endpoint(c0, rgba, hsl, hsv);
            c1 = AdjustDxt5Endpoint(c1, rgba, hsl, hsv);
        }
        Span<uint> indices = stackalloc uint[16];
        for (int half = 0; half < 2; half++)
        {
            uint bits = (uint)(src[2 + half * 3] | src[3 + half * 3] << 8 | src[4 + half * 3] << 16);
            for (int k = 0; k < 8; k++) indices[half * 8 + k] = bits >> (3 * k) & 7;
        }
        uint and = 0xFF;
        int rowAt = 0;
        for (int row = 0; row < 4; row++)
        {
            int at = rowAt;
            rowAt += dstPitch;
            uint colours = src[12 + row];
            for (int col = 0; col < 4; col++)
            {
                uint a = alpha[(int)indices[row * 4 + col]];
                and &= a;
                uint top = a << 24;
                uint pixel = (colours & 3) switch
                {
                    0 => top | c0,
                    1 => top | c1,
                    2 => Third(c0, c1) | top,
                    _ => Third(c1, c0) | top,
                };
                colours >>= 2;
                WritePixel(dst, at, dstFormat, pixel);
                at += bpp;
            }
        }
        return and != 0xFF;
    }

    /// <summary>009A2C9E (c0) / 009A2E85 (c1): r, g, b, a of the endpoint times 1/255 (00AE8BB4), ConvertRgbToHsl; h below
    /// 0 (or unordered): l = hsv[2] + l only; else h += hsv[0], s += hsv[1], l += hsv[2]; then h below 0 (or unordered)
    /// + 360.0, above 360.0 - 360.0; s below 0 (or unordered) 0, above 1.0 1.0; l through 0048F3A0(l, 0, 1);
    /// ConvertHslToRgb into the same r, g, b, and the chop repack of 009A2E06 (as 0099C510's: EnbHslAdjust.Chop255,
    /// b | a &lt;&lt; 24 | r &lt;&lt; 16 | g &lt;&lt; 8).</summary>
    private static uint AdjustDxt5Endpoint(uint c, Span<float> rgba, Span<float> hsl, ReadOnlySpan<float> hsv)
    {
        rgba[3] = (c >> 24) * EnbHslAdjust.ByteScale;
        rgba[0] = (c >> 16 & 0xFF) * EnbHslAdjust.ByteScale;
        rgba[1] = (c >> 8 & 0xFF) * EnbHslAdjust.ByteScale;
        rgba[2] = (c & 0xFF) * EnbHslAdjust.ByteScale;
        EnbHslAdjust.ConvertRgbToHsl(hsl, rgba);
        float s;
        if (!(hsl[0] >= 0f))
        {
            s = hsl[1];
            hsl[2] = hsv[2] + hsl[2];
        }
        else
        {
            hsl[0] += hsv[0];
            s = hsl[1] + hsv[1];
            hsl[2] += hsv[2];
        }
        if (!(hsl[0] >= 0f)) hsl[0] += 360f;
        if (hsl[0] > 360f) hsl[0] -= 360f;
        if (!(s >= 0f)) s = 0f;
        else if (s > 1f) s = 1f;
        hsl[1] = s;
        hsl[2] = EnbHslAdjust.Clamp(hsl[2], 0f, 1f);
        EnbHslAdjust.ConvertHslToRgb(rgba, hsl);
        return (uint)(EnbHslAdjust.Chop255(rgba[2]) | EnbHslAdjust.Chop255(rgba[3]) << 24 | EnbHslAdjust.Chop255(rgba[0]) << 16 | EnbHslAdjust.Chop255(rgba[1]) << 8);
    }

    private static bool Zero(float v) => v == 0f || float.IsNaN(v);

    private static uint Expand565(uint c) => (((c & 0xF800) << 3 | c & 0x7E0) << 2 | c & 0x1F) << 3;

    // 009A23FA (and 009A2440 with the endpoints swapped): (2a + b) / 3 per channel by * 85 >> 8, green and the rest
    // multiplied separately and merged by XOR as the asm does.
    private static uint Third(uint a, uint b)
    {
        uint g = ((b & 0xFF00) + (a & 0xFF00) * 2) * 85;
        uint all = ((b & 0xFFFF00FF) + (a & 0xFFFF00FF) * 2) * 85;
        uint t = (g ^ all) & 0xFF0000;
        uint rb = ((b & 0xFF00FF) + (a & 0xFF00FF) * 2) * 85;
        return (t ^ rb) >> 8;
    }

    // 009A28E9: (127 a + 128 b) >> 8 per channel, merged the same way.
    private static uint Half(uint a, uint b)
    {
        uint g = (a & 0xFF00) * 127 + (b & 0xFF00) * 128;
        uint all = (b & 0xFFFF00FF) * 128 + (a & 0xFFFF00FF) * 127;
        uint t = (g ^ all) & 0xFF0000;
        uint rb = (b & 0xFF00FF) * 128 + (a & 0xFF00FF) * 127;
        return (t ^ rb) >> 8;
    }

    /// <summary>009A2050's destination writers (switches 009A342C / 009A3474 on dstFormat - 1): 1 the bytes B, G, R; 2 and
    /// 3 the dword; 4 (R &amp; 0xF8) &lt;&lt; 8 | (G &amp; 0xFC) &lt;&lt; 3 | B &gt;&gt; 3; 6 (R &amp; 0xF8) &lt;&lt; 7 | (G &amp; 0xF8) &lt;&lt; 2 |
    /// B &gt;&gt; 3 | 0x8000 when A is not 0; 7 (A &amp; 0xF0) &lt;&lt; 8 | (R &amp; 0xF0) &lt;&lt; 4 | G &amp; 0xF0 | B &gt;&gt; 4; 8 the
    /// byte ((G &amp; 0xE7 | B &gt;&gt; 3) &gt;&gt; 3) | R &amp; 0xE0 stored as a word (its high byte 0 lands on the next pixel);
    /// 9 the B byte; 0xE (R * 13926 + G * 46885 + B * 4725) &gt;&gt; 16; any other 0099B190 (empty): nothing.</summary>
    private static void WritePixel(Span<byte> dst, int at, int dstFormat, uint p)
    {
        uint b = p & 0xFF, g = p >> 8 & 0xFF, r = p >> 16 & 0xFF, a = p >> 24;
        // A block of four by four at the edge of a level that is no multiple of it: retail writes on behind the surface.
        if (at + EnbTextureLoadTask.BytesPerPixel(dstFormat) > dst.Length) return;
        switch (dstFormat)
        {
            case 1:
                dst[at] = (byte)b; dst[at + 1] = (byte)g; dst[at + 2] = (byte)r;
                break;
            case 2:
            case 3:
                BinaryPrimitives.WriteUInt32LittleEndian(dst[at..], p);
                break;
            case 4:
                BinaryPrimitives.WriteUInt16LittleEndian(dst[at..], (ushort)((r & 0xF8) << 8 | (g & 0xFC) << 3 | b >> 3));
                break;
            case 6:
                BinaryPrimitives.WriteUInt16LittleEndian(dst[at..], (ushort)((r & 0xF8) << 7 | (g & 0xF8) << 2 | (a != 0 ? 0x8000u : 0) | b >> 3));
                break;
            case 7:
                BinaryPrimitives.WriteUInt16LittleEndian(dst[at..], (ushort)((a & 0xF0) << 8 | (r & 0xF0) << 4 | g & 0xF0 | b >> 4));
                break;
            case 8:
                dst[at] = (byte)((g & 0xE7 | b >> 3) >> 3 | r & 0xE0);
                if (at + 1 < dst.Length) dst[at + 1] = 0;
                break;
            case 9:
                dst[at] = (byte)b;
                break;
            case 0xE:
                dst[at] = (byte)((r * 13926 + g * 46885 + b * 4725) >> 16);
                break;
        }
    }
}
