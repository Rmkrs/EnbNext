namespace EnbNext.RetailRender;

/// <summary>ZTextureClass (0x58 bytes, vtable 00B11A10 over the texture base 0094B020), the depth texture: vt+4 0094D170 is
/// the base's destructor 0094B1C0, vt+0x14 the base's 0094B190.</summary>
public sealed class EnbZTextureClass : EnbTextureBaseClass
{
    /// <summary>+0x54: the depth format (1..7).</summary>
    public int Format;

    /// <summary>0094D050(width, height, format, levels, pool) (thiscall, RET 0x14): the base; +0x54 = format; the texture +0x34 =
    /// 00925DD0(width, height, format, levels, D3D pool 0 / 1 / 2 for pool 0 / 1 / 2, else 0); pool 0: +0x48 = 1 and
    /// a 0x1C-byte recovery entry given to 00995C00 (the head of the registry); +0x0C = 1, +0x0F = 1, +0x1C =
    /// BFAE3C.</summary>
    public EnbZTextureClass(EnbDX8Wrapper dx8, int width, int height, int format, int mipLevels, int pool)
        : base(dx8, width, height, mipLevels, pool)
    {
        Format = format;
        Surface = dx8.CreateDepthTexture(width, height, format, mipLevels, pool switch { 1 => 1, 2 => 2, _ => 0 });
        if (pool == 0)
        {
            RecoveryRegistered = true;
            dx8.TextureRecovery.AddHead(new EnbZTextureRecoveryEntry(this, width, height, mipLevels, format));
        }
        Loaded = true;
        Byte0F = true;
        LastUsed = dx8.TextureClock;
    }

    /// <summary>vt+8 0094D110: nothing.</summary>
    public override void Init() { }

    /// <summary>vt+0xC 0094D1F0(texture, loaded, keepTime) (RET 0xC): the old texture (+0x34) released; the new one stored and
    /// referenced; loaded marks +0x0C; keepTime sets +0x10 to 0; level 0's surface (vt+0x3C) and its description (vt+0x20
    /// into a zeroed one; a failure of either goes to 00921140, which only formats the text) give, when loaded, the format
    /// (00995A00) and the size; the surface released.</summary>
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
            Format = EnbDX8Wrapper.FromD3DDepthFormat(desc.Format);
            Width = desc.Width;
            Height = desc.Height;
        }
        surface.Release();
    }

    /// <summary>vt+0x10 0094D190(stage) (RET 4): when the stage's applied texture 00BFAEFC[stage] is not +0x34: that one released,
    /// +0x34 stored there and referenced, given to the device (vt+0xF4), EnbDX8CallCount + 1 and C0068C + 1. No stage
    /// state and no test of the texture switch BB9660, unlike 0094BC80.</summary>
    public override void Apply(int stage)
    {
        if (ReferenceEquals(Dx8.AppliedTextures[stage], Surface)) return;
        Dx8.AppliedTextures[stage]?.Release();
        Dx8.AppliedTextures[stage] = Surface;
        Surface?.AddRef();
        Dx8.Device.SetTexture(stage, Surface);
        Dx8.CountSetTexture();
    }
}

/// <summary>The 0x1C-byte recovery entry 0094D050 makes for a pool-0 depth texture (vtable 00B11A08: 0094D150, 0094D120): +4 = 0,
/// +8 width, +0xC height, +0x10 levels, +0x14 the texture, +0x18 format.</summary>
public sealed class EnbZTextureRecoveryEntry(EnbZTextureClass texture, int width, int height, int mipLevels, int format)
    : EnbTextureRecoveryEntry(texture, width, height, mipLevels, format)
{
    /// <summary>vt+4 0094D120: the texture's +0x34 = 00925DD0(+8, +0xC, +0x18, +0x10, pool 0).</summary>
    public override void Recreate() => Texture.Surface = Texture.Dx8.CreateDepthTexture(Width, Height, Format, MipLevels, 0);
}
