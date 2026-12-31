namespace EnbNext.RetailRender;

/// <summary>The base of the texture classes (0x54 bytes, constructor 0094B020, vtable 00B119D0): TextureClass and ZTextureClass.
/// Its vt+8, vt+0xC and vt+0x10 all hold 009CCD10 (XOR EAX,EAX; RET, which pops no argument): pure virtuals.</summary>
public abstract class EnbTextureBaseClass : EnbRefCountClass
{
    /// <summary>+0x08: 1 = no mips.</summary>
    public int MipLevels;
    /// <summary>+0x0C</summary>
    public bool Loaded;
    /// <summary>+0x0D: the name holds a '+'.</summary>
    public bool PlusName;
    /// <summary>+0x0E</summary>
    public bool AllowCompression;
    /// <summary>+0x0F: when set, the age-out 0094B770 keeps the surface.</summary>
    public bool Byte0F;
    /// <summary>+0x10</summary>
    public uint InactivityTime;
    /// <summary>+0x14: the age the age-out 0094B770 allows beyond +0x10 (3 * +0x10 after a quick reuse).</summary>
    public uint AgeExtension;
    /// <summary>+0x18: when the age-out 0094B770 last aged the texture (0 none).</summary>
    public uint AgedAt;
    /// <summary>+0x1C</summary>
    public uint LastUsed;
    /// <summary>+0x20..+0x28: the HSV shift the load task copies to its +0x28 (zero from the base ctor 0094B020).</summary>
    public float[] HsvShift = new float[3];
    /// <summary>+0x2C</summary>
    public int Width;
    /// <summary>+0x30</summary>
    public int Height;
    /// <summary>+0x34: the IDirect3DTexture8.</summary>
    public IEnbDX8Texture? Surface;
    /// <summary>+0x4C: the load task (kind 2) that holds the texture, or none.</summary>
    public EnbTextureLoadTask? BackgroundTask;
    /// <summary>+0x50: the locked-surface task (kind 1) that holds the texture, or none.</summary>
    public EnbTextureLoadTask? LockedSurfaceTask;
    /// <summary>+0x38</summary>
    public string Name = "";
    /// <summary>+0x3C: the full path, empty (the string at DAT_00C1DD7C) from the base 0094B020. Its only writer is the
    /// constructor 0094B3D0 (its second argument); every retail caller (0091DE00, 0048B7B0, 0048CB40, 00760360) passes
    /// null, so in retail it stays empty.</summary>
    public string FullPath = "";

    /// <summary>The name the texture's readers use (00949260, 00949990 / 009497B0, 0094A6F0, 0094AA80, 0094AC00,
    /// 0094ACC0, 0094B3D0's thumbnail lookup, 00940D60, 0097F4B0): +0x3C, or +0x38 when the first character of +0x3C is
    /// the one of the empty string DAT_00C1DD7C (NUL).</summary>
    public string PathName => FullPath.Length == 0 || FullPath[0] == '\0' ? Name : FullPath;
    /// <summary>+0x40: C0141C at construction.</summary>
    public int Serial;
    /// <summary>+0x44: the pool argument of the base 0094B020 (0 for 0094B3D0's textures).</summary>
    public int Pool;
    /// <summary>+0x48: registered for device-reset recovery (0094B240 with pool 0).</summary>
    public bool RecoveryRegistered;
    /// <summary>The wrapper whose globals (BB9654, the clock, caps) this texture reads; kept by the constructor.</summary>
    public EnbDX8Wrapper Dx8;

    /// <summary>0094B020(width, height, levels, pool): ref 1, +0x08 = levels, +0x0C..+0x0F = 0, +0x10..+0x28 = 0, +0x2C / +0x30 the
    /// size, +0x34 = 0, both names empty, +0x40 = C0141C++, +0x44 = pool, +0x48 = 0, +0x4C / +0x50 = 0.</summary>
    protected EnbTextureBaseClass(EnbDX8Wrapper dx8, int width, int height, int mipLevels, int pool)
    {
        Dx8 = dx8;
        MipLevels = mipLevels;
        Width = width;
        Height = height;
        Serial = dx8.TextureSerial++;
        Pool = pool;
    }

    /// <summary>vt+8.</summary>
    public abstract void Init();

    /// <summary>vt+0xC(texture, loaded, keepTime).</summary>
    public abstract void SetD3DTexture(IEnbDX8Texture texture, bool loaded, bool keepTime);

    /// <summary>vt+0x10(stage).</summary>
    public abstract void Apply(int stage);

    /// <summary>vt+0x14 0094B190: 0.</summary>
    public virtual EnbTextureClass? AsTextureClass() => null;

    /// <summary>vt+4 0094B3B0, 0094D170 and the base's 0094B1A0 over 0094B1C0, in its order: the +0x4C task let go (0094A0D0,
    /// the same steps as 0094A3A0: its slot cleared, the texture released) and freed, +0x4C = 0; the same for +0x50; the
    /// surface +0x34, when set, released (IUnknown +8) and cleared;
    /// 00995C20 drops the texture's entry from the recovery list C0BA54 (RemoveTextureRecovery); the two name strings
    /// +0x3C / +0x38 destroyed.</summary>
    /// <remarks>The surface step is <see cref="ReleaseSurface"/>.</remarks>
    protected override void Destruct()
    {
        var background = BackgroundTask;
        background?.Release();
        BackgroundTask = null;
        var locked = LockedSurfaceTask;
        locked?.Release();
        LockedSurfaceTask = null;
        ReleaseSurface();
        Dx8.RemoveTextureRecovery(this);
    }

    /// <summary>The step 0094B1C0, 0094B920, 0094BA10, 0094C150, 0094B770 and 00995C70 have inline: the surface +0x34, when set,
    /// released (IUnknown +8) and cleared.</summary>
    internal void ReleaseSurface()
    {
        if (Surface is null) return;
        Surface.Release();
        Surface = null;
    }
}
