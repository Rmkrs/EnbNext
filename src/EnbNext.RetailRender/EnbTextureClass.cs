namespace EnbNext.RetailRender;

/// <summary>TextureClass (0x6C, vtable 00B119F0) over the base 0094B020 (<see cref="EnbTextureBaseClass"/>).</summary>
public sealed class EnbTextureClass : EnbTextureBaseClass
{
    /// <summary>+0x54: the WW3D format.</summary>
    public int Format;
    /// <summary>+0x58: filter index.</summary>
    public int MinFilter;
    /// <summary>+0x5C</summary>
    public int MagFilter;
    /// <summary>+0x60</summary>
    public int MipFilter;
    /// <summary>+0x64: 0 wrap, 1 clamp.</summary>
    public int AddressU;
    /// <summary>+0x68</summary>
    public int AddressV;
    /// <summary>0094B3D0(name, fullPath, mip, format, compression) over 0094B020 (fullPath, the second retail argument,
    /// is the last one here; when not null it is copied to +0x3C after the name to +0x38): ref 1, inactivity 20000, now, the next serial,
    /// filters 3 / 3 / (mips ? 3 : 0), wrap. Formats 0x11..0x13 are kept only when supported (caps +0xE2 + f), and then lose
    /// compression and mips; else 0. Formats 0x14..0x18 allow compression. After that a '+' name takes filters 1 / 1 / (mips asked
    /// for ? 1 : what it was). With textures off (BB9660) it is loaded and has no surface. Then the size and the levels of its
    /// thumbnail (<see cref="ReadThumbnail"/>). Out of game (BB9654 clear) it is loaded at once on the device
    /// thread (00948D10, <see cref="Init"/> 0094B920).</summary>
    public EnbTextureClass(EnbDX8Wrapper dx8, string name, int mipLevels, int format, bool allowCompression, string? fullPath = null)
        : base(dx8, 0, 0, mipLevels, 0)
    {
        AllowCompression = allowCompression;
        InactivityTime = 20000;
        LastUsed = dx8.TextureClock;
        Name = name;
        MinFilter = 3;
        MagFilter = 3;
        MipFilter = MipLevels != 1 ? 3 : 0;
        AddressU = AddressV = 0;
        if (format is >= 0x11 and <= 0x13)
        {
            if (dx8.Caps!.TextureFormats[format])
            {
                AllowCompression = false;
                MipLevels = 1;
                MipFilter = 0;
            }
            else
            {
                format = 0;
            }
        }
        else if (format is >= 0x14 and <= 0x18)
        {
            AllowCompression = true;
        }
        Format = format;
        if (name.Contains('+'))
        {
            PlusName = true;
            MinFilter = MagFilter = 1;
            if (mipLevels != 1) MipFilter = 1;
        }
        if (fullPath is not null) FullPath = fullPath;
        if (!dx8.TexturesEnabled) Loaded = true;
        _askedLevels = MipLevels;
        ReadThumbnail();
        if (!dx8.InGame && dx8.IsDeviceThread()) Init();
    }

    // The levels it was made with, 0 for all.
    private readonly int _askedLevels;

    /// <summary>The end of 0094B3D0 (0094B539..0094B56D): the thumbnail (0091AD40) of its path (+0x3C, or +0x38 when that is empty)
    /// gives the size of the texture (+0x2C, +0x30) before it is loaded, which its reduction goes by (0094BC20), and its levels
    /// (+0x08) unless it has one only. None: size 0, so it is never reduced. Next's own: again when the player has chosen another
    /// texture pack (EnbHostTextures.Select).</summary>
    public void ReadThumbnail()
    {
        MipLevels = _askedLevels;
        EnbThumbnailRecord? thumbnail;
        try { thumbnail = EnbThumbnailManager.Lookup(PathName); }
        catch (Exception fault) when (fault is IOException or UnauthorizedAccessException) { return; } // as without one; who loads it hears of the file
        if (thumbnail is null) return;
        Width = thumbnail.SourceWidth;
        Height = thumbnail.SourceHeight;
        if (MipLevels != 1) MipLevels = thumbnail.MipCount;
    }

    private EnbTextureClass(EnbDX8Wrapper dx8, int width, int height, int mipLevels, int pool) : base(dx8, width, height, mipLevels, pool) { }

    /// <summary>0094B240(width, height, format, levels, pool, renderTarget): the base 0094B020; +0x58 = +0x5C = 3, +0x54 =
    /// format, +0x60 = levels != 1 ? 3 : 0, +0x64 = +0x68 = 0, vtable 00B119F0, +0x0C = 1 (loaded), +0x0F = 1; formats
    /// 0x14..0x18 set +0x0E; the surface +0x34 = 00925980(width, height, format, levels, D3D pool 0 / 1 / 2 for pool 0 / 1
    /// / 2, else 0, renderTarget); pool 0: +0x48 = 1 and a 0x20-byte recovery entry (vtable 00B119E8: +4 = 0, +8 width,
    /// +0xC height, +0x10 levels, +0x14 the texture, +0x18 format, +0x1C renderTarget) given to 00995C00, which links it
    /// at the head of the texture recovery registry (009D1040, once); then +0x1C = BFAE3C.</summary>
    public static EnbTextureClass CreateBlank(EnbDX8Wrapper dx8, int width, int height, int format, int mipLevels, int pool, bool renderTarget)
    {
        var texture = new EnbTextureClass(dx8, width, height, mipLevels, pool)
        {
            MinFilter = 3,
            MagFilter = 3,
            Format = format,
        };
        texture.MipFilter = mipLevels != 1 ? 3 : 0;
        texture.AddressU = 0;
        texture.AddressV = 0;
        texture.Loaded = true;
        texture.Byte0F = true;
        if (format > 0x13 && format < 0x19) texture.AllowCompression = true;
        int d3dPool = pool switch { 1 => 1, 2 => 2, _ => 0 };
        texture.Surface = renderTarget
            ? dx8.CreateRenderTargetTexture(width, height, format, mipLevels, d3dPool)
            : dx8.CreateTexture(width, height, format, mipLevels, d3dPool);
        if (pool == 0)
        {
            texture.RecoveryRegistered = true;
            dx8.TextureRecovery.AddHead(new EnbBlankTextureRecoveryEntry(texture, width, height, mipLevels, format, renderTarget));
        }
        texture.LastUsed = dx8.TextureClock;
        return texture;
    }

    /// <summary>0094B5B0(surface, levels) (thiscall, RET 8): the base 0094B020(0, 0, levels, pool 1); +0x54 = the
    /// surface's format (+0x0C); +0x58 = +0x5C = 3; +0x60 = levels != 1 ? 3: 0 (NEG / SBB / AND); +0x64 = +0x68 = 0;
    /// vtable 00B119F0; +0x0F = 1; +0x0C = 1 (loaded); the surface's description (0094D720) gives +0x2C / +0x30 (width,
    /// height) and, for a format 0x14..0x18, +0x0E = 1; +0x34 = 00925CC0(the surface's +0x08, levels); +0x1C =
    /// BFAE3C.</summary>
    public static EnbTextureClass CreateFromSurface(EnbDX8Wrapper dx8, EnbSurfaceClass surface, int mipLevels)
    {
        var texture = new EnbTextureClass(dx8, 0, 0, mipLevels, 1)
        {
            Format = surface.Format,
            MinFilter = 3,
            MagFilter = 3,
        };
        texture.MipFilter = mipLevels != 1 ? 3 : 0;
        texture.AddressU = 0;
        texture.AddressV = 0;
        texture.Byte0F = true;
        texture.Loaded = true;
        var description = surface.GetDescription();
        texture.Width = description.Width;
        texture.Height = description.Height;
        if (description.Format >= 0x14 && description.Format <= 0x18) texture.AllowCompression = true;
        texture.Surface = dx8.CreateTextureFromSurface(surface.D3DSurface!, mipLevels);
        texture.LastUsed = dx8.TextureClock;
        return texture;
    }

    /// <summary>0094CA20(filter): +0x60 = filter.</summary>
    public void SetMipFilter(int filter) => MipFilter = filter;

    /// <summary>0094BB50(level) (thiscall; the decompile folds the level into the out pointer): no texture at +0x34 gives
    /// null; else GetSurfaceLevel (vt+0x3C) of the level (a failure goes to 00921140, which only formats the error text),
    /// a 0x10-byte SurfaceClass over it (0094D680, which takes its own reference), then the surface released (vt+8); the
    /// SurfaceClass returned.</summary>
    public EnbSurfaceClass GetSurfaceLevel(int level)
    {
        if (Surface is null) return default;
        var surface = Surface.GetSurfaceLevel(level);
        var result = new EnbSurfaceClass(surface);
        surface.Release();
        return result;
    }

    /// <summary>vt+8 Init 0094B920, only for a texture not loaded (+0x0C): with an inactivity time (+0x10) and an aging
    /// stamp (+0x18), +0x14 = +0x10 * 3 when BFAE3C - +0x18 &lt; +0x10 (unsigned), and +0x18 = 0. With no surface (+0x34):
    /// out of game (BB9654 clear) or a single mip (+0x08) -> the foreground load 00949550; else the locked surface
    /// (LockedPlaceholder). Then, still not loaded, the background request 009493F0. +0x1C = BFAE3C.</summary>
    public override void Init()
    {
        if (Loaded) return;
        if (InactivityTime != 0 && AgedAt != 0)
        {
            if (Dx8.TextureClock - AgedAt < InactivityTime) AgeExtension = InactivityTime * 3;
            AgedAt = 0;
        }
        if (Surface is null)
        {
            if (!Dx8.InGame || MipLevels == 1) LoadForeground();
            else LockedPlaceholder();
        }
        if (!Loaded) EnbTextureLoader.RequestBackground(this);
        LastUsed = Dx8.TextureClock;
    }

    // The step 0094B920 and 0094BC80 share (profiler scope "TextureClass::Load_Locked_Surface"): +0x54 saved, the surface
    // +0x34 released (vt+8) and cleared, Load_Locked_Surface 00949260, +0x0C = 0, +0x54 restored.
    private void LockedPlaceholder()
    {
        int format = Format;
        ReleaseSurface();
        EnbTextureLoader.LoadLockedSurface(this);
        Loaded = false;
        Format = format;
    }

    /// <summary>00949550(this): the foreground load, <see cref="EnbTextureLoader.RequestForeground"/>.</summary>
    public void LoadForeground() => EnbTextureLoader.RequestForeground(this);

    /// <summary>0094BA10 (thiscall), Invalidate, which the texture reduction set 00918CB0 runs on every texture: with an
    /// inactivity time (+0x10) and +0x18 both non-zero, +0x14 = +0x10 * 3 when BFAE3C - +0x18 (unsigned) is below +0x10,
    /// and +0x18 = 0; then with no task in +0x50 / +0x4C and +0x0F clear: the surface +0x34 released (vt+8) and cleared,
    /// +0x0C = 0 and +0x1C = BFAE3C.</summary>
    public void Invalidate()
    {
        uint inactivity = InactivityTime;
        if (inactivity != 0 && AgedAt != 0)
        {
            if (Dx8.TextureClock - AgedAt < inactivity) AgeExtension = inactivity * 3;
            AgedAt = 0;
        }
        if (LockedSurfaceTask is null && BackgroundTask is null && !Byte0F)
        {
            ReleaseSurface();
            Loaded = false;
            LastUsed = Dx8.TextureClock;
        }
    }

    /// <summary>0094C150(hsv) (thiscall): the aging step of Invalidate 0094BA10 (with an inactivity time and +0x18 both
    /// non-zero, +0x14 = +0x10 * 3 when BFAE3C - +0x18 (unsigned) is below +0x10, and +0x18 = 0); with no task in +0x50 /
    /// +0x4C and +0x0F clear, the surface +0x34 released (vt+8) and cleared, +0x0C = 0 and +0x1C = BFAE3C; then
    /// +0x20..+0x28 = the three shifts.</summary>
    public void SetHsvShift(ReadOnlySpan<float> hsv)
    {
        uint inactivity = InactivityTime;
        if (inactivity != 0 && AgedAt != 0)
        {
            if (Dx8.TextureClock - AgedAt < inactivity) AgeExtension = inactivity * 3;
            AgedAt = 0;
        }
        if (LockedSurfaceTask is null && BackgroundTask is null && !Byte0F)
        {
            ReleaseSurface();
            Loaded = false;
            LastUsed = Dx8.TextureClock;
        }
        HsvShift[0] = hsv[0];
        HsvShift[1] = hsv[1];
        HsvShift[2] = hsv[2];
    }

    /// <summary>0094C1D0 (fastcall): the bytes of the surface (+0x34): none -&gt; 0; else the Size (+0x10) of GetLevelDesc
    /// (vt+0x38) of each level below GetLevelCount (vt+0x34, asked again after each level, unsigned compare) summed (a
    /// failed GetLevelDesc goes to 00921140, which only formats the text). Its two branches on +0x0C are the same
    /// code.</summary>
    public int SurfaceMemorySize()
    {
        if (Surface is not { } surface) return 0;
        int total = 0;
        for (uint level = 0; level < (uint)surface.GetLevelCount(); level++)
            total += (int)surface.GetLevelDesc((int)level).Size;
        return total;
    }

    /// <summary>vt+0x10 Apply 0094BC80(stage): a texture not loaded (+0x0C) inits (vt+8) when it has one mip, or with no
    /// device (BB9C40), fewer than two foreground inits (C01418, signed) or out of game (BB9654), counting the init in
    /// C01418; otherwise, with no surface (+0x34), only the locked surface (LockedPlaceholder; the background request
    /// waits for the next frame's Init, after 0094B770 resets C01418). Then +0x1C = BFAE3C and the texture statistics
    /// 00993050(this). With textures off (BB9660) a stage holding a texture
    /// (BFAEFC[stage]) releases it, clears the entry and gets none; else a changed surface (BFAEFC[stage] vs +0x34) goes to
    /// the device; each device SetTexture (vt+0xF4) adds 1 to EnbDX8CallCount and to C0068C.
    /// Then through the stage cache MINFILTER (C01318), MAGFILTER (C01398) and MIPFILTER (C01298) at [stage*4 + index],
    /// and ADDRESSU / ADDRESSV 1 (wrap) or 3 (clamp) from +0x64 / +0x68.</summary>
    public override void Apply(int stage)
    {
        if (!Loaded)
        {
            if (MipLevels == 1)
            {
                Init();
            }
            else if (!Dx8.DevicePresent || Dx8.ForegroundInitCount < 2 || !Dx8.InGame)
            {
                Dx8.ForegroundInitCount++;
                Init();
            }
            else if (Surface is null)
            {
                LockedPlaceholder();
            }
        }
        LastUsed = Dx8.TextureClock;
        Dx8.RecordTextureStatistics(this); // 0094BD39: 00993050(this)
        if (!Dx8.TexturesEnabled)
        {
            if (Dx8.AppliedTextures[stage] is { } applied)
            {
                applied.Release(); // 0094BD9F
                Dx8.AppliedTextures[stage] = null;
                Dx8.Device.SetTexture(stage, null);
                Dx8.CountSetTexture();
            }
        }
        else if (!ReferenceEquals(Dx8.AppliedTextures[stage], Surface))
        {
            Dx8.AppliedTextures[stage]?.Release(); // 0094BD69
            Dx8.AppliedTextures[stage] = Surface;
            Surface?.AddRef(); // 0094BD7A
            Dx8.Device.SetTexture(stage, Surface);
            Dx8.CountSetTexture();
        }
        int row = stage * 4;
        Dx8.SetStageStateCached(stage, 0x11, Dx8.MinFilterTable[row + MinFilter]);
        Dx8.SetStageStateCached(stage, 0x10, Dx8.MagFilterTable[row + MagFilter]);
        Dx8.SetStageStateCached(stage, 0x12, Dx8.MipFilterTable[row + MipFilter]);
        Dx8.SetStageStateCached(stage, 0x0D, AddressU == 0 ? 1u : 3u);
        Dx8.SetStageStateCached(stage, 0x0E, AddressV == 0 ? 1u : 3u);
    }

    /// <summary>0094BC20: with mips (+0x08 != 1) and both sides above 0x20, the reduction level (BFAE80) plus one when
    /// large textures are reduced (BFAE84) and a side is above 0x100, capped at a non-zero mip count; otherwise 0.</summary>
    public int GetReduction()
    {
        if (MipLevels == 1 || Width <= 0x20 || Height <= 0x20) return 0;
        int r = Dx8.TextureReduction;
        if (Dx8.LargeTextureReduction && (Width > 0x100 || Height > 0x100)) r++;
        if (MipLevels != 0 && MipLevels < r) r = MipLevels;
        return r;
    }

    /// <summary>vt+0x14 0094B350: this.</summary>
    public override EnbTextureClass? AsTextureClass() => this;

    /// <summary>vt+0xC 0094C090(texture, loaded, keepTime): the old surface (+0x34) released; the texture stored there and
    /// referenced; loaded marks +0x0C; keepTime sets the inactivity time (+0x10) to 0; level 0's surface (vt+0x3C) and its
    /// description (vt+0x20 into a zeroed one; a failure of either goes to 00921140, which only formats the text) give, when
    /// loaded, the format (00995980, +0x54) and size (+0x2C / +0x30); the surface released.</summary>
    public override void SetD3DTexture(IEnbDX8Texture texture, bool loaded, bool keepTime)
    {
        Surface?.Release();
        Surface = texture;
        texture.AddRef();
        if (loaded) Loaded = true;
        if (keepTime) InactivityTime = 0;
        var surface = texture.GetSurfaceLevel(0);
        var desc = surface.GetDesc();
        if (loaded)
        {
            Format = EnbDX8Wrapper.FromD3DFormat(desc.Format);
            Width = desc.Width;
            Height = desc.Height;
        }
        surface.Release();
    }
}

/// <summary>What the recovery entries of the two texture classes share, as the registry walks 00995C70 / 00995CB0 / 00995C20 read
/// them: the multi-list object, +8 width, +0xC height, +0x10 levels, +0x14 the texture, +0x18 format.</summary>
public abstract class EnbTextureRecoveryEntry(EnbTextureBaseClass texture, int width, int height, int mipLevels, int format) : IEnbMultiListObject
{
    /// <summary>MultiListObjectClass +4: the head of this entry's multi-list node chain.</summary>
    public EnbMultiListNode? MultiListHead { get; set; }
    /// <summary>+0x14</summary>
    public EnbTextureBaseClass Texture { get; } = texture;
    /// <summary>+8</summary>
    public int Width { get; } = width;
    /// <summary>+0xC</summary>
    public int Height { get; } = height;
    /// <summary>+0x10</summary>
    public int MipLevels { get; } = mipLevels;
    /// <summary>+0x18</summary>
    public int Format { get; } = format;

    /// <summary>vt+0 0094B390 / 0094D150(flags) (the same code): 009D0F50 (the entry unlinked from every list it is still on),
    /// freed with bit 0.</summary>
    public void Destroy() => EnbMultiListObject.UnlinkAll(this);

    /// <summary>vt+4: the texture's surface (+0x34) made again.</summary>
    public abstract void Recreate();
}

/// <summary>The 0x20-byte recovery entry 0094B240 makes for a pool-0 texture (vtable 00B119E8, two slots; table): +4 =
/// 0, +0x1C renderTarget. Type: +0x20.</summary>
public sealed class EnbBlankTextureRecoveryEntry(EnbTextureClass texture, int width, int height, int mipLevels, int format, bool renderTarget)
    : EnbTextureRecoveryEntry(texture, width, height, mipLevels, format)
{
    /// <summary>+0x1C</summary>
    public bool RenderTarget { get; } = renderTarget;

    /// <summary>vt+4 0094B360 (fastcall): the texture's surface (+0x34) = 00925980(+8, +0xC, +0x18, +0x10, pool 0, +0x1C),
    /// as 0094B240 first made it.</summary>
    public override void Recreate()
    {
        var dx8 = Texture.Dx8;
        Texture.Surface = RenderTarget
            ? dx8.CreateRenderTargetTexture(Width, Height, Format, MipLevels, 0)
            : dx8.CreateTexture(Width, Height, Format, MipLevels, 0);
    }
}
