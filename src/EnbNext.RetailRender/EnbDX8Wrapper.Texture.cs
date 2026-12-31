namespace EnbNext.RetailRender;

/// <summary>The texture state retail keeps in globals (device caps DAT_00C006A0, the filter tables C01298 / C01318 /
/// C01398): fields of the wrapper, as its other device globals are.</summary>
public sealed partial class EnbDX8Wrapper
{
    /// <summary>BB9660: textures on, initially 1; its only writer 00918D70 is the scene render 00965460's wireframe
    /// overlay (EnbSimpleSceneClass.Render).</summary>
    public bool TexturesEnabled = true;
    /// <summary>BB9654: background loading / aging allowed, initially 1 ("in world it is 1"); the login and movie writers
    /// set 0, which the owner mirrors. With it set, Apply defers every unloaded mip texture after the second foreground
    /// load to the background path, which is not ported: a host that needs more sets it false or resets
    /// ForegroundInitCount.</summary>
    public bool InGame = true;
    /// <summary>C0141C: the next texture serial.</summary>
    public int TextureSerial;
    /// <summary>C01418: foreground loads this frame, 0; reset by the age-out 0094B770 (EnbTextureLoader.AgeOut).</summary>
    public int ForegroundInitCount;
    /// <summary>C0069C: the device thread's id, set where the wrapper is made (009211C0 stores GetCurrentThreadId() of the
    /// thread that creates the D3D8 object).</summary>
    public int DeviceThreadId = Environment.CurrentManagedThreadId;

    /// <summary>00948D10: the calling thread is the device thread (C0069C).</summary>
    public bool IsDeviceThread() => Environment.CurrentManagedThreadId == DeviceThreadId;

    /// <summary>BFAE3C: the WW3D sync time in ms, the "now" the texture code stamps (00918200).</summary>
    public uint TextureClock;
    /// <summary>BFAE40: the previous sync time (00918200).</summary>
    public uint PreviousTextureClock;
    /// <summary>C00674: set to 1 by the render-target set 00926A20 (read by the dazzle Render 0096BFC0, which renders
    /// nothing while it is set).</summary>
    public bool RenderTargetSet;
    /// <summary>C0063C: the D3D8 object exists, 1 after the DX8 init 009211C0 (the wrapper exists only over a device).</summary>
    public bool DeviceCreated = true;
    /// <summary>BFAE80 (read by 00918D90): the texture reduction level, 0; the graphics options apply 005146D0 sets it to
    /// options +0x7C clamped 0..3 through 00918CB0 (SetTextureReduction).</summary>
    public int TextureReduction;
    /// <summary>BFAE84 (read by 00918E60): one more reduction for large textures, false; set by RunClient through 00918DA0.</summary>
    public bool LargeTextureReduction;

    /// <summary>00918200: the previous sync time = the current one, the current = time (the owner calls it per frame, as
    /// SClientRunFrame 00742B60 does with GetMillisecondsSinceTimerOrigin()).</summary>
    public void SetSyncTime(uint time)
    {
        PreviousTextureClock = TextureClock;
        TextureClock = time;
    }

    /// <summary>RunClient's 00918DA0(caps exists ? caps +0xDD == 0 : 1): large textures get one more reduction without DXT.</summary>
    public void InitLargeTextureReduction() => LargeTextureReduction = Caps is null || !Caps.Dxt;
    /// <summary>C01318: the MIN filter of stage s, column c at [s*4 + c].</summary>
    public uint[] MinFilterTable = new uint[32];
    /// <summary>C01398: the MAG filter table, same layout.</summary>
    public uint[] MagFilterTable = new uint[32];
    /// <summary>C01298: the MIP filter table, same layout.</summary>
    public uint[] MipFilterTable = new uint[32];

    /// <summary>ApplyTextureFilterModeToD3DDevice 0094CA30: stage 0 gets MIN {1, 2, 1}, MAG {1, 2, 1}, MIP {0, 1, 1}, column 2
    /// raised by the caps (MAG 2 with 0x2000000, MIN 2 with 0x200; mode 2: MAG 3 with 0x4000000, MIN 3 with 0x400, MIP 2
    /// with 0x20000; mode 1: MIP 2 with 0x20000); each later stage copies the one before with MIN / MAG column 2 at 2
    /// where it was 3; then every stage's column 3 = column 2 and TSS 0x15 MAXANISOTROPY = 2 through the stage cache.</summary>
    public void ApplyTextureFilterMode(int mode)
    {
        uint caps = Caps!.DeviceCaps.TextureFilterCaps; // caps +0x48
        uint[] min = MinFilterTable, mag = MagFilterTable, mip = MipFilterTable;
        min[0] = 1; min[1] = 2; min[2] = 1;
        mag[0] = 1; mag[1] = 2; mag[2] = 1;
        mip[0] = 0; mip[1] = 1; mip[2] = 1;
        if ((caps & 0x2000000) != 0) mag[2] = 2;
        if ((caps & 0x200) != 0) min[2] = 2;
        if (mode == 2)
        {
            if ((caps & 0x4000000) != 0) mag[2] = 3;
            if ((caps & 0x400) != 0) min[2] = 3;
            if ((caps & 0x20000) != 0) mip[2] = 2;
        }
        else if (mode == 1)
        {
            if ((caps & 0x20000) != 0) mip[2] = 2;
        }
        for (int stage = 1; stage < 8; stage++)
        {
            int to = stage * 4, from = to - 4;
            for (int c = 0; c < 3; c++)
            {
                min[to + c] = min[from + c];
                mag[to + c] = mag[from + c];
                mip[to + c] = mip[from + c];
            }
            if (min[to + 2] == 3) min[to + 2] = 2;
            if (mag[to + 2] == 3) mag[to + 2] = 2;
        }
        for (int stage = 0; stage < 8; stage++)
        {
            int at = stage * 4;
            min[at + 3] = min[at + 2];
            mag[at + 3] = mag[at + 2];
            mip[at + 3] = mip[at + 2];
            SetStageStateCached(stage, 0x15, 2);
        }
    }

    /// <summary>EnbTextureRecoveryRegistry, the list 00995C00 links pool-0 textures' recovery entries into (009D1040, at the
    /// head); the device-reset walk over it is not ported.</summary>
    public readonly EnbMultiListClass<EnbTextureRecoveryEntry> TextureRecovery = new();

    /// <summary>The texture-depth setting 00918FF0 returns is 16.</summary>
    public bool SixteenBitTextures;
    /// <summary>The depth GetDisplayModeInfo 009178F0 gives 009689A0: 00923B50 reads 00BB9C50.</summary>
    public int DisplayBitDepth => BitDepth;
    /// <summary>The width GetDisplayModeInfo 009178F0 gives: 00923B50 reads 00BB9C48, whatever target is bound.</summary>
    public int DisplayWidth => ResolutionWidth;
    /// <summary>The height, 00BB9C4C.</summary>
    public int DisplayHeight => ResolutionHeight;

    private static uint FourCC(char last) => (uint)'D' | (uint)'X' << 8 | (uint)'T' << 16 | (uint)last << 24;

    /// <summary>Table 00BBB8E8 that 00995960 reads: WW3D format -> D3DFORMAT.</summary>
    private static readonly uint[] D3DFormats =
        [0, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 40, 41, 50, 51, 52, 60, 61, 62, FourCC('1'), FourCC('2'), FourCC('3'), FourCC('4'), FourCC('5')];

    /// <summary>00995960: the D3DFORMAT of a WW3D format (0..24, table 00BBB8E8).</summary>
    // No check, as 00995960: past 24 retail would read the bytes after the table; no caller passes such an index.
    public static uint ToD3DFormat(int ww3dFormat) => D3DFormats[ww3dFormat];

    /// <summary>00948D30: each side up to a power of two, capped at caps +0x60 / +0x64, then the shorter side doubled
    /// while the longer divided by it (unsigned integer division) is above 8.</summary>
    public void ClampTextureSize(ref int width, ref int height)
    {
        uint w = 1, h = 1;
        while (w < (uint)width) w <<= 1;
        while (h < (uint)height) h <<= 1;
        uint maxWidth = Caps!.DeviceCaps.MaxTextureWidth, maxHeight = Caps.DeviceCaps.MaxTextureHeight; // caps +0x60 / +0x64
        if (maxWidth < w) w = maxWidth;
        if (maxHeight < h) h = maxHeight;
        if (h < w) { while (w / h > 8) h *= 2; }
        else { while (h / w > 8) w *= 2; }
        width = (int)w;
        height = (int)h;
    }

    /// <summary>009689A0 (ld130): without DXT caps (+0xDD) or compress, DXT1 -> 3, DXT2..5 -> 2, 1 -> 3. With both, DXT1 ->
    /// DXT2 when DXT1 (+0xF6) is unsupported and DXT2 (+0xF7) supported; an unsupported DXT2..5 -> 2; another format 1
    /// -> 3. Then at 16 bit (texture depth 16, or the display not above 16) 1 and 3 -> 4, 2 -> 7; any other format, and
    /// every format above 16 bit, unsupported falls back to 2, 7, 3 (the first supported, +0xE4 / +0xE9 / +0xE5), else 4.</summary>
    public int ChooseTextureFormat(int format, bool compress)
    {
        int f = format;
        var caps = Caps!;
        bool Supported(int x) => caps.TextureFormats[x]; // caps +0xE2 + x
        if (!caps.Dxt || !compress)
        {
            if (format == 20) f = 3;
            else if (format is >= 21 and <= 24) f = 2;
            else if (format == 1) f = 3;
        }
        else if (format == 20)
        {
            if (!Supported(20) && Supported(21)) f = 21;
        }
        else if (format is >= 21 and <= 24 && !Supported(format))
        {
            f = 2;
        }
        else if (format == 1)
        {
            f = 3;
        }
        if (SixteenBitTextures || DisplayBitDepth <= 16)
        {
            if (f is 1 or 3) return 4;
            if (f == 2) return 7;
        }
        if (Supported(f)) return f;
        if (Supported(2)) return 2;
        if (Supported(7)) return 7;
        if (Supported(3)) return 3;
        return 4;
    }

    /// <summary>00925F30(width, height, format) (cdecl): the device (C00660) vt+0x6C CreateImageSurface(width, height,
    /// 00995960(format), out surface) into a zeroed local, EnbDX8CallCount + 1, and the local returned (null when the
    /// device gave none).</summary>
    public IEnbDX8Surface? CreateImageSurface(int width, int height, int format)
    {
        var surface = Device.CreateImageSurface(width, height, ToD3DFormat(format));
        CountDeviceCall();
        return surface;
    }

    /// <summary>00BB9C48 / 00BB9C4C: the resolution the wrapper keeps (its initialisation writes 800 x 600, 00921239;
    /// the mode set 009230A6 / 009230B4 writes the chosen one); 00923B80 gives it when no render target is set and
    /// 00918260 clamps to it.</summary>
    public int ResolutionWidth = 800;
    /// <summary>00BB9C4C (see <see cref="ResolutionWidth"/>).</summary>
    public int ResolutionHeight = 600;
    /// <summary>009211C0 at 00921265, after the 800 x 600 writes: Set_Screen_Resolution 0096FB20(0, 0, 800.0, 600.0)
    /// (the Render2DClass screen rectangle 00C07550).</summary>
    private readonly bool _screenResolutionSet = SetInitialScreenResolution();

    private static bool SetInitialScreenResolution()
    {
        EnbRender2DRenderer.SetScreenResolution(new EnbRectClass(0f, 0f, 800f, 600f));
        return true;
    }

    /// <summary>00926720(index) (cdecl): the device (00C00660) vt+0x40 GetBackBuffer(index, 0 MONO, out) into the
    /// argument's own slot, EnbDX8CallCount + 1; a surface: a new 0x10-byte SurfaceClass over it (0094D680, which takes
    /// its own reference), the surface released (vt+8), the SurfaceClass returned; none: null.</summary>
    public EnbSurfaceClass GetBackBuffer(int index)
    {
        var surface = Device.GetBackBuffer(index, 0);
        CallCount++;
        if (surface is null) return default;
        var result = new EnbSurfaceClass(surface);
        surface.Release();
        return result;
    }

    /// <summary>0094DD30's device step: the device (C00660) vt+0x70 CopyRects(source, the rect, 1, destination,
    /// the point), EnbDX8CallCount + 1.</summary>
    public void CopyRects(IEnbDX8Surface source, EnbD3DXRect rect, IEnbDX8Surface destination, int x, int y)
    {
        Device.CopyRects(source, rect, destination, x, y);
        CountDeviceCall();
    }

    /// <summary>00925CC0(surface, levels) (cdecl): GetDesc (vt+0x20) of the surface into a zeroed description (its result
    /// not tested); 00925980(Width, Height, 00995980(Format), levels, pool 1); GetSurfaceLevel (vt+0x3C) 0 into a zeroed
    /// local; D3DXLoadSurfaceFromSurface 008E41E3(level 0, null, null, surface, null, null, BOX 5, 0) (a failure only
    /// formats its text through 008E8AE7); level 0 released (vt+8); levels not 1 -&gt; D3DXFilterTexture
    /// 008E4435(texture, null, 0, 5) (the same); the texture returned.</summary>
    public IEnbDX8Texture CreateTextureFromSurface(IEnbDX8Surface surface, int levels)
    {
        var desc = surface.GetDesc();
        var texture = CreateTexture(desc.Width, desc.Height, FromD3DFormat(desc.Format), levels, 1);
        var level0 = texture!.GetSurfaceLevel(0);
        EnbD3DXSurface.LoadSurfaceFromSurface(level0, null, null, surface, null, null, 5, 0);
        level0.Release();
        if (levels != 1) EnbD3DXSurface.FilterTexture(texture, null, 0, 5);
        return texture;
    }

    /// <summary>00925980 CreateTexture(w, h, fmt, levels, pool) with rt clear: the out (local_108) zeroed; a square
    /// texture through D3DXCreateTexture 008E3FAA (EnbD3DX.CreateTexture, usage 0, the D3DFORMAT of fmt), a non-square
    /// one straight from the device (vt+0x50, usage 0). D3DERR_OUTOFVIDEOMEMORY (0x8876017C): the age-out
    /// 0094B770(5000), 009179E0, then D3DXCreateTexture again whatever the shape; a failure again builds the format's
    /// name (00967BD0 into a string, freed at once: nothing else reads it, so the port does not build it). Any failure
    /// code: the error text (008E8AE7 into a zeroed 0x100 buffer, nothing else). The out is returned (null when the
    /// failed call wrote none). The rt branch is <see cref="CreateRenderTargetTexture"/>.</summary>
    public IEnbDX8Texture? CreateTexture(int width, int height, int format, int levels, int pool)
    {
        IEnbDX8Texture? texture = null;
        int hr;
        if (width == height) hr = EnbD3DX.CreateTexture(Device, (uint)width, (uint)height, (uint)levels, 0, ToD3DFormat(format), (uint)pool, out texture);
        else hr = Device.CreateTexture(width, height, levels, 0, ToD3DFormat(format), pool, out texture);
        if (hr == unchecked((int)0x8876017C))
        {
            EnbTextureLoader.AgeOut(5000);
            EnbWW3D.MeshRenderer!.Invalidate();
            hr = EnbD3DX.CreateTexture(Device, (uint)width, (uint)height, (uint)levels, 0, ToD3DFormat(format), (uint)pool, out texture);
        }
        return texture;
    }

    /// <summary>00925980's render-target branch (rt set; 009259A1..00925AF7): D3DXCreateTexture 008E3FAA(device, w, h,
    /// levels, usage 1 (D3DUSAGE_RENDERTARGET), the D3DFORMAT of fmt (00995960), pool, out) whatever the shape.
    /// D3DERR_NOTAVAILABLE (0x8876086A): the error text (008E8AE7 into a zeroed 0x100 buffer, nothing else) and null.
    /// D3DERR_OUTOFVIDEOMEMORY (0x8876017C): the age-out 0094B770(5000), 009179E0 (EnbMeshRendererInvalidate on the mesh
    /// renderer 00C07630), the call again; out of video memory again: the text and null. Any other failure: the text, then
    /// the out (null: the failed call wrote none). Success: the texture.</summary>
    public IEnbDX8Texture? CreateRenderTargetTexture(int width, int height, int format, int levels, int pool)
    {
        int hr = EnbD3DX.CreateTexture(Device, (uint)width, (uint)height, (uint)levels, 1, ToD3DFormat(format), (uint)pool, out var texture);
        if (hr == unchecked((int)0x8876086A)) return null;
        if (hr == unchecked((int)0x8876017C))
        {
            EnbTextureLoader.AgeOut(5000);
            EnbWW3D.MeshRenderer!.Invalidate();
            hr = EnbD3DX.CreateTexture(Device, (uint)width, (uint)height, (uint)levels, 1, ToD3DFormat(format), (uint)pool, out texture);
            if (hr == unchecked((int)0x8876017C)) return null;
        }
        return texture;
    }

    /// <summary>00925DD0(w, h, depth format, levels, pool) (cdecl): the device's CreateTexture (vt+0x50) with usage 2
    /// (D3DUSAGE_DEPTHSTENCIL) and the D3DFORMAT of the depth format (009959E0). D3DERR_NOTAVAILABLE (0x8876086A): the error
    /// text (008E8AE7 into a zeroed 0x100 buffer, nothing else) and null. D3DERR_OUTOFVIDEOMEMORY (0x8876017C): the age-out
    /// 0094B770(5000), 009179E0, the call again; out of video memory again: the text and null. Any other failure: the text only.
    /// Then the texture is referenced (vt+4) once more, through null after such a failure, and returned.</summary>
    public IEnbDX8Texture? CreateDepthTexture(int width, int height, int depthFormat, int levels, int pool)
    {
        uint format = EnbDX8Caps.DepthD3DFormat(depthFormat);
        int hr = Device.CreateTexture(width, height, levels, 2, format, pool, out var texture);
        if (hr == EnbD3DX.NotAvailable) return null;
        if (hr == unchecked((int)0x8876017C))
        {
            EnbTextureLoader.AgeOut(5000);
            EnbWW3D.MeshRenderer!.Invalidate();
            hr = Device.CreateTexture(width, height, levels, 2, format, pool, out texture);
            if (hr == unchecked((int)0x8876017C)) return null;
        }
        texture!.AddRef();
        return texture;
    }

    /// <summary>009268C0(w, h, format, depth format, target out, depth out) (cdecl): EnbDX8CallCount + 1; format 0: both outs
    /// null. A format the caps do not offer as a render target (+0xFB) or a depth format they do not offer (+0x114): nothing, the
    /// outs as they were. Else a blank render target (0094B240: the side of <see cref="RenderTargetSide"/>, 1 level, pool 0;
    /// released and null without a texture) and a ZTextureClass of the same size (0094D050: 1 level, pool 0). No caller is
    /// located in client.exe.</summary>
    public void CreateRenderTargetWithDepth(int width, int height, int format, int depthFormat, ref EnbTextureClass? target,
        ref EnbZTextureClass? depth)
    {
        CallCount++;
        if (format == 0)
        {
            target = null;
            depth = null;
            return;
        }
        if (!Caps!.RenderTargetFormats[format] || !Caps.DepthFormats[depthFormat]) return;
        int side = RenderTargetSide(width, height);
        var texture = EnbTextureClass.CreateBlank(this, side, side, format, 1, 0, true);
        if (texture.Surface is null)
        {
            texture.ReleaseRef();
            texture = null;
        }
        target = texture;
        depth = new EnbZTextureClass(this, side, side, depthFormat, 1, 0);
    }

    /// <summary>The square side 00926790 and 009268C0 make of a size (the same instructions): FILD w, replaced by FILD h when 0
    /// &lt; h &lt; w; __ftol; 008C8F30 (the power of two at or above it); FILD of that; the caps' MaxTextureWidth (+0x60, FILD
    /// qword of the zero-extended dword) stored as a float, and the size replaced by it when the size is above it (FCOM /
    /// TEST AH,0x41: kept when below, equal or unordered); the same with MaxTextureHeight (+0x64); __ftol.</summary>
    public int RenderTargetSide(int width, int height)
    {
        int side = height > 0 && height < width ? height : width; // FILD of an int and __ftol: the int itself
        float size = EnbParticleBufferClass.NextPowerOfTwo((uint)side); // a power of two: exact as a float
        float maxWidth = Caps!.DeviceCaps.MaxTextureWidth;
        if (size > maxWidth) size = maxWidth;
        float maxHeight = Caps.DeviceCaps.MaxTextureHeight;
        if (size > maxHeight) size = maxHeight;
        return (int)size;
    }

    /// <summary>00995A00: the depth format of a D3DFORMAT: above 0x4F 0 (so D16, 0x50, gives 0), else the table 00C0B808 that
    /// 00995A20 fills: 0x46 1, 0x47 2, 0x49 3, 0x4B 4, 0x4D 6, 0x4F 7, others 0. Its entry for D16 lies past the test and is
    /// the first dword of the next table.</summary>
    public static int FromD3DDepthFormat(uint format) => format switch
    {
        0x46 => 1,
        0x47 => 2,
        0x49 => 3,
        0x4B => 4,
        0x4D => 6,
        0x4F => 7,
        _ => 0,
    };

    /// <summary>Table 00C0B948 that 00995A20 fills: the inverse of 00BBB8E8 for WW3D 1..19, everything else 0, except
    /// D3DFMT 0 -> 5 (an overlapping store of the second table 00C0B920 at 00995B22).</summary>
    // Built on first use: D3DFormats is declared in another part of this class, whose static initialisers may run later.
    private static int[]? _ww3dFormats;
    private static int[] WW3DFormats => LazyInitializer.EnsureInitialized(ref _ww3dFormats, static () => BuildWW3DFormats());

    private static int[] BuildWW3DFormats()
    {
        var table = new int[0x3F];
        for (int f = 1; f <= 19; f++) table[D3DFormats[f]] = f;
        table[0] = 5;
        return table;
    }

    /// <summary>00995980: the FourCCs DXT1..DXT5 -> 0x14..0x18; above 0x3E -> 0; otherwise table 00C0B948.</summary>
    public static int FromD3DFormat(uint d3dFormat)
    {
        for (int f = 20; f <= 24; f++) if (D3DFormats[f] == d3dFormat) return f;
        return d3dFormat > 0x3E ? 0 : WW3DFormats[d3dFormat];
    }

    /// <summary>DAT_00C0CB7C: the missing texture (built by 009AF1E0, BuildMissingTexture).</summary>
    public IEnbDX8Texture? MissingTexture;

    /// <summary>009AF0F0: the missing texture, referenced (vt+4 through [DAT_00C0CB7C], so an unbuilt one faults there).</summary>
    public IEnbDX8Texture GetMissingTexture()
    {
        var texture = MissingTexture!;
        texture.AddRef();
        return texture;
    }

    /// <summary>009AF1E0: t = 00925980(128, 128, format 2, levels 0, pool 1); level 0 locked whole; for each of the 7331
    /// runs its colour (00BBD7A0) written run length (00BBBAFC) + 1 times, the write going to the next row after every 128
    /// pixels from the bottom up (row 0 first, then rows 127, 126, ... 1: pBits + pitch * --row); unlocked; then each
    /// level i from 1 below the level count (vt+0x34): the surfaces of level i - 1 and level i (vt+0x3C, in that order),
    /// D3DXLoadSurfaceFromSurface 008E41E3(level i, null, null, level i - 1, null, null, BOX 5, 0) (for these A8R8G8B8
    /// squares the 2:1 fast path 008E9D25), both released (vt+8, the source first: the raw 009AF348 releases [ESP+0x14],
    /// the level i - 1 surface 009AF2FC got, then 009AF352 [ESP+0x10], level i's); DAT_00C0CB7C = t. Its caller is not traced: the owner calls it once the wrapper exists.</summary>
    public void BuildMissingTexture(EnbMissingTexture tables)
    {
        var texture = CreateTexture(EnbMissingTexture.Width, EnbMissingTexture.Height, 2, 0, 1);
        var bits = texture!.LockRect(0, out int pitch).Span;
        int x = 0, row = EnbMissingTexture.Height, at = 0;
        for (int k = 0; k < EnbMissingTexture.RunCount; k++)
        {
            uint colour = tables.Colours[k];
            for (int n = tables.RunLengths[k] + 1; n != 0; n--)
            {
                System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bits[at..], colour);
                at += 4;
                if (++x >= EnbMissingTexture.Width)
                {
                    row--;
                    x = 0;
                    at = pitch * row;
                }
            }
        }
        texture.UnlockRect(0);
        for (int level = 1; level < texture.GetLevelCount(); level++)
        {
            var src = texture.GetSurfaceLevel(level - 1);
            var dst = texture.GetSurfaceLevel(level);
            EnbD3DXSurface.LoadSurfaceFromSurface(dst, null, null, src, null, null, 5, 0);
            src.Release();
            dst.Release();
        }
        MissingTexture = texture;
    }
}
