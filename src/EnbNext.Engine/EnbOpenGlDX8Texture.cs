using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.Rendering.OpenGL;

namespace EnbNext.Engine;

/// <summary>IDirect3DTexture8 semantics over one GL texture: each level keeps the bytes LockRect hands out in D3D's own
/// layout and pitch (DXT levels as 4x4 blocks), and UnlockRect uploads that level from those bytes (UploadLevel). No cache of its own: the wrapper and TextureClass keep what retail keeps.
/// The bytes of all levels are one native block, as they are Direct3D's own memory in retail: made with the texture, freed by its last Release. Every call comes from the device's thread, but for
/// the loader's copy into levels that are locked, whose task holds a reference; GL has read the bytes when an upload returns.</summary>
public sealed unsafe class EnbOpenGlDX8Texture : IEnbDX8Texture, IEnbOpenGlObject
{
    /// <summary>D3DFORMAT values the adapter lays out (D3DFMT_*, and the DXT FOURCCs).</summary>
    public const uint R8G8B8 = 20, A8R8G8B8 = 21, X8R8G8B8 = 22, R5G6B5 = 23, X1R5G5B5 = 24, A1R5G5B5 = 25, A4R4G4B4 = 26, A8 = 28, L8 = 50, A8L8 = 51, V8U8 = 60;
    public const uint Dxt1 = 0x31545844, Dxt2 = 0x32545844, Dxt3 = 0x33545844, Dxt4 = 0x34545844, Dxt5 = 0x35545844;
    private const int GlTexture2D = 0x0DE1, GlRgba = 0x1908, GlUnsignedByte = 0x1401;
    private const int GlCompressedDxt1 = 0x83F1, GlCompressedDxt3 = 0x83F2, GlCompressedDxt5 = 0x83F3;

    private readonly EnbOpenGlObjects _on;
    private EnbGlApi _gl => _on.Gl;
    // The levels that GL was given, a bit each.
    private uint _given;
    int IEnbOpenGlObject.Place { get; set; }
    private readonly EnbNativeBlock? _bytes;
    private readonly LevelSurface[] _surfaces;

    /// <summary>D3DUSAGE_RENDERTARGET.</summary>
    public const uint UsageRenderTarget = 1;
    /// <summary>D3DUSAGE_DEPTHSTENCIL.</summary>
    public const uint UsageDepthStencil = 2;
    private const int GlFramebuffer = 0x8D40, GlColorAttachment0 = 0x8CE0;

    /// <summary>A texture, or none when there is no memory for its levels.</summary>
    internal static EnbOpenGlDX8Texture? TryMake(EnbOpenGlObjects on, int width, int height, int levels, uint format, int pool = 1, uint usage = 0)
    {
        if (levels == 0) levels = 1 + (int)Math.Log2(Math.Max(width, height));
        // A depth level or a render target has no bytes to lock: only GL writes it.
        if (IsDepth(format) || (usage & UsageRenderTarget) != 0) return new EnbOpenGlDX8Texture(on, width, height, levels, format, pool, usage, null);
        long size = 0;
        for (int level = 0; level < levels; level++) size += LevelBytes(format, width, height, level);
        return EnbNativeBlock.TryMake(size) is { } bytes ? new EnbOpenGlDX8Texture(on, width, height, levels, format, pool, usage, bytes) : null;
    }

    private static long LevelBytes(uint format, int width, int height, int level)
        => (long)Pitch(format, Math.Max(1, width >> level)) * Rows(format, Math.Max(1, height >> level));

    // The level's bytes in the block, which has the levels one behind the other.
    private Memory<byte> Level(int level)
    {
        if (_bytes is null || _bytes.Length == 0) return default;
        long at = 0;
        for (int i = 0; i < level; i++) at += LevelBytes(Format, Width, Height, i);
        return _bytes.Memory.Slice((int)at, (int)LevelBytes(Format, Width, Height, level));
    }

    private EnbOpenGlDX8Texture(EnbOpenGlObjects on, int width, int height, int levels, uint format, int pool, uint usage, EnbNativeBlock? bytes)
    {
        _on = on;
        _bytes = bytes;
        Pool = pool;
        Width = width; Height = height; Format = format;
        LevelCount = levels;
        _surfaces = new LevelSurface[LevelCount];
        for (int level = 0; level < LevelCount; level++) _surfaces[level] = new LevelSurface(this, level);
        Usage = usage;
        on.Add(this);
    }

    // On another context also the levels that GL had been given; what GL itself drew, into a target or a depth texture, is gone, as in D3D8's default pool.
    void IEnbOpenGlObject.MakeGl(EnbGlApi gl)
    {
        Name = gl.GenTexture();
        _on.Sent.ForgetTextures();
        Sampled = 0;
        _depth = null;
        // A render target's texels are written by GL itself, as R, G, B, A.
        if (IsDepth(Format)) MakeDepthStorage();
        else if ((Usage & UsageRenderTarget) != 0) MakeFramebuffer();
        else SetChannelOrder(gl, GlTexture2D, Name, Format);
        for (int level = 0; level < LevelCount; level++)
            if ((_given >> level & 1) != 0) GiveLevel(level);
    }

    // Only for a texture nobody released (a device dropped with everything on it, as at the end of the client); the ordinary way is the last Release.
    ~EnbOpenGlDX8Texture() => _bytes?.Free();

    /// <summary>The D3DUSAGE CreateTexture was given.</summary>
    public uint Usage { get; }
    /// <summary>The framebuffer object of a render-target texture (D3DUSAGE_RENDERTARGET), made with the texture: level 0
    /// as its colour attachment; 0 for any other texture.</summary>
    public int Framebuffer { get; private set; }

    /// <summary>The render-target formats, whose storage GLES 3.0 has and can draw into: the channels and their bits are D3D8's, and
    /// what has no alpha reads 1, for a sampler as for a blend. R3G3B2 has no storage in GL, and X1R5G5B5 only one with an alpha
    /// that a draw writes; neither is offered.</summary>
    public static bool IsTarget(uint format) => format is A8R8G8B8 or X8R8G8B8 or R5G6B5 or A1R5G5B5 or A4R4G4B4;

    // A render target's level 0 gets the storage of its format (no pixels) and one framebuffer object with it as the colour
    // attachment; the draw framebuffer bound before is bound again.
    private void MakeFramebuffer()
    {
        var (inner, outer, type) = Format switch
        {
            X8R8G8B8 => (0x8051, GlRgb, GlUnsignedByte),
            R5G6B5 => (0x8D62, GlRgb, GlShort565),
            A1R5G5B5 => (0x8057, GlRgba, GlShort5551),
            A4R4G4B4 => (0x8056, GlRgba, GlShort4444),
            _ => (0x8058, GlRgba, GlUnsignedByte),
        };
        _gl.BindTexture(GlTexture2D, Name);
        _gl.TexImage2D(GlTexture2D, 0, inner, Width, Height, 0, outer, type, null);
        int previous = _gl.DrawFramebuffer;
        Framebuffer = _gl.GenFramebuffer();
        _gl.BindFramebuffer(GlFramebuffer, Framebuffer);
        _gl.FramebufferTexture2D(GlFramebuffer, GlColorAttachment0, GlTexture2D, Name, 0);
        _gl.BindFramebuffer(GlFramebuffer, previous);
    }

    /// <summary>The depth formats of 009959E0 that GL has as a texture: D16 and D16_LOCKABLE, D32 (as a 32-bit float), D24S8 and
    /// D24X8. D15S1 and D24X4S4 have no GL counterpart, as most D3D8 hardware had none for them.</summary>
    public static bool IsDepth(uint format) => format is 0x46 or 0x47 or 0x4B or 0x4D or 0x50;

    private void MakeDepthStorage()
    {
        var (inner, outer, type) = Format switch
        {
            0x47 => (0x8CAC, 0x1902, 0x1406),
            0x4B => (0x88F0, 0x84F9, 0x84FA),
            0x4D => (0x81A6, 0x1902, 0x1405),
            _ => (0x81A5, 0x1902, 0x1403),
        };
        _gl.BindTexture(GlTexture2D, Name);
        for (int level = 0; level < LevelCount; level++)
            _gl.TexImage2D(GlTexture2D, level, inner, LevelWidth(level), LevelHeight(level), 0, outer, type, null);
    }

    // The depth texture on this render target's framebuffer (the bound one), or none; a D24S8 one also as its stencil.
    private EnbOpenGlDX8Texture? _depth;
    internal void AttachDepth(EnbOpenGlDX8Texture? depth)
    {
        if (ReferenceEquals(depth, _depth)) return;
        _depth = depth;
        _gl.FramebufferTexture2D(GlFramebuffer, 0x8D00, GlTexture2D, depth?.Name ?? 0, 0);
        _gl.FramebufferTexture2D(GlFramebuffer, 0x8D20, GlTexture2D, depth?.Format == 0x4B ? depth.Name : 0, 0);
    }

    private int _references = 1;

    /// <summary>+0x04 AddRef.</summary>
    public uint AddRef() => (uint)++_references;

    /// <summary>+0x08 Release: the last reference deletes the GL texture (and a render target's framebuffer object) and frees the levels.</summary>
    public uint Release()
    {
        if (--_references == 0)
        {
            if (!_on.Gone)
            {
                if (Framebuffer != 0) _gl.DeleteFramebuffer(Framebuffer);
                _gl.DeleteTexture(Name);
                _on.Sent.ForgetTextures();
            }
            Framebuffer = 0;
            _on.Remove(this);
            _bytes?.Free();
            GC.SuppressFinalize(this);
        }
        return (uint)_references;
    }

    /// <summary>The sampler states that GL keeps in the texture, as the adapter gave them last (0: none yet).</summary>
    internal ulong Sampled { get; set; }

    /// <summary>The GL texture.</summary>
    public int Name { get; private set; }
    public int Width { get; }
    public int Height { get; }
    public uint Format { get; }
    /// <summary>The D3DPOOL CreateTexture was given (UpdateTexture checks it).</summary>
    public int Pool { get; }
    /// <summary>+0x34 GetLevelCount.</summary>
    public int LevelCount { get; }
    /// <summary>+0x34 GetLevelCount.</summary>
    public int GetLevelCount() => LevelCount;
    public int LevelWidth(int level) => Math.Max(1, Width >> level);
    public int LevelHeight(int level) => Math.Max(1, Height >> level);

    /// <summary>+0x3C GetSurfaceLevel(level) and the surface's +0x20 GetDesc: the texture's D3DFORMAT, Type 1
    /// (D3DRTYPE_SURFACE), Usage 0, Pool 1 (MANAGED), the level's size, and Size as D3D8 gives it (the bytes of the level:
    /// its pitch times its rows, 4x4 block rows for DXT).</summary>
    public EnbDX8SurfaceDesc GetLevelDesc(int level) => new()
    {
        Format = Format,
        Type = 1,
        Usage = Usage,
        Placement = (uint)Pool,
        Size = (uint)(Pitch(Format, LevelWidth(level)) * Rows(Format, LevelHeight(level))),
        Width = LevelWidth(level),
        Height = LevelHeight(level),
    };

    /// <summary>+0x40 LockRect(level): the level's bytes in D3D layout.</summary>
    public Span<byte> LockRect(int level) => Level(level).Span;

    /// <summary>+0x40 LockRect(level) with the D3DLOCKED_RECT pitch: bytes per row (per row of 4x4 blocks for DXT). D3D8 refuses
    /// to lock a render target: no bits.</summary>
    public Memory<byte> LockRect(int level, out int pitch)
    {
        pitch = Framebuffer != 0 ? 0 : Pitch(Format, LevelWidth(level));
        return Level(level);
    }

    /// <summary>+0x44 UnlockRect(level): the level goes to GL. After the last release there is neither: told, and nothing is done.</summary>
    public void UnlockRect(int level)
    {
        if (_references <= 0)
        {
            ReportReleased();
            return;
        }
        if (IsDepth(Format) || Framebuffer != 0) return;
        _given |= 1u << level;
        if (!_on.Gone) GiveLevel(level);
        GC.KeepAlive(this);
    }

    /// <summary>Only a part of it goes to GL, when GL has the level already; else all of it. For four bytes a texel.</summary>
    public void UnlockRect(int level, int x, int y, int width, int height)
    {
        if (_references <= 0 || _on.Gone || (_given >> level & 1) == 0 || Format is not (A8R8G8B8 or X8R8G8B8) || Framebuffer != 0)
        {
            UnlockRect(level);
            return;
        }

        _on.Sent.ForgetTextures();
        _gl.BindTexture(GlTexture2D, Name);
        _gl.PixelStorei(GlUnpackRowLength, LevelWidth(level));
        fixed (byte* p = Level(level).Span[(y * Pitch(Format, LevelWidth(level)) + x * 4)..]) _gl.TexSubImage2D(GlTexture2D, level, x, y, width, height, GlRgba, GlUnsignedByte, p);
        _gl.PixelStorei(GlUnpackRowLength, 0);
        GC.KeepAlive(this);
    }

    private void GiveLevel(int level)
    {
        _on.Sent.ForgetTextures();
        _gl.BindTexture(GlTexture2D, Name);
        UploadLevel(_gl, GlTexture2D, level, Format, Level(level).Span, LevelWidth(level), LevelHeight(level));
    }

    // With ReportFailIfTriggered's message ("ERROR: %s").
    internal static void ReportReleased() => EnbRetailReport.LogErrorMessage(0x00BDA908, 0x00B750D4, 0x00BDA908, 0, 0x00B750E0, "a level of a released texture is unlocked"u8.ToArray());

    private const int GlRed = 0x1903, GlGreen = 0x1904, GlBlue = 0x1905, GlAlpha = 0x1906, GlRgb = 0x1907, GlR8 = 0x8229,
        GlShort565 = 0x8363, GlShort4444 = 0x8033, GlShort5551 = 0x8034, GlSwizzleR = 0x8E42, GlUnpackAlignment = 0x0CF5, GlUnpackRowLength = 0x0CF2;

    /// <summary>D3D keeps a pixel's blue in the lowest byte or bits where GL has red (or alpha) there, so the levels are given to
    /// GL as they are and the texture's swizzle (GL 3.3, GLES 3.0) names the channel each colour is in: 8888 has
    /// blue in GL's red, 4444 has A, R, G, B in GL's R, G, B, A, A8 is GL's red, L8 is GL's red for all three and A8L8 has its alpha in the green, V8U8 is signed, U in GL's red and V in its green; a format without alpha reads 1. 565 is GL's
    /// own order and 1555 is uploaded as 5551, both with GL's defaults for what they hold.</summary>
    internal static void SetChannelOrder(EnbGlApi gl, int target, int name, uint format)
    {
        var (r, g, b, a) = format switch
        {
            A8R8G8B8 => (GlBlue, GlGreen, GlRed, GlAlpha),
            X8R8G8B8 => (GlBlue, GlGreen, GlRed, 1),
            A4R4G4B4 => (GlGreen, GlBlue, GlAlpha, GlRed),
            X1R5G5B5 => (GlRed, GlGreen, GlBlue, 1),
            A8 => (0, 0, 0, GlRed),
            L8 => (GlRed, GlRed, GlRed, 1),
            A8L8 => (GlRed, GlRed, GlRed, GlGreen),
            V8U8 => (GlRed, GlGreen, 1, 1), // u, v, as D3D8 shows them
            _ => (GlRed, GlGreen, GlBlue, GlAlpha),
        };
        if ((r, g, b, a) == (GlRed, GlGreen, GlBlue, GlAlpha)) return;
        gl.BindTexture(target, name);
        gl.TexParameteri(target, GlSwizzleR, r);
        gl.TexParameteri(target, GlSwizzleR + 1, g);
        gl.TexParameteri(target, GlSwizzleR + 2, b);
        gl.TexParameteri(target, GlSwizzleR + 3, a);
    }

    /// <summary>A D3D-layout level to the bound texture's image: DXT blocks, 8888, 565, 4444, A8, L8 and A8L8 from the bytes as they
    /// are; 1555 has its alpha bit on the other side of GL's 5551, so each row's words are turned by one bit on the
    /// stack.</summary>
    internal static void UploadLevel(EnbGlApi gl, int target, int level, uint format, ReadOnlySpan<byte> bytes, int width, int height)
    {
        fixed (byte* p = bytes)
        {
            if (IsCompressed(format))
            {
                int glFormat = format == Dxt1 ? GlCompressedDxt1 : format is Dxt2 or Dxt3 ? GlCompressedDxt3 : GlCompressedDxt5;
                gl.CompressedTexImage2D(target, level, glFormat, width, height, 0, bytes.Length, p);
                return;
            }
            if (format is X1R5G5B5 or A1R5G5B5)
            {
                gl.TexImage2D(target, level, GlRgba, width, height, 0, GlRgba, GlShort5551, null);
                ushort* row = stackalloc ushort[width];
                for (int y = 0; y < height; y++)
                {
                    var from = (ushort*)p + y * width;
                    for (int x = 0; x < width; x++) row[x] = (ushort)(from[x] << 1 | from[x] >> 15);
                    gl.TexSubImage2D(target, level, 0, y, width, 1, GlRgba, GlShort5551, row);
                }
                return;
            }
            var (inner, outer, type) = format switch
            {
                R5G6B5 => (GlRgb, GlRgb, GlShort565),
                A4R4G4B4 => (GlRgba, GlRgba, GlShort4444),
                A8 or L8 => (GlR8, GlRed, GlUnsignedByte),
                A8L8 => (0x822B, 0x8227, GlUnsignedByte), // GL_RG8, GL_RG
                V8U8 => (0x8F95, 0x8227, 0x1400), // GL_RG8_SNORM, GL_RG, GL_BYTE
                _ => (GlRgba, GlRgba, GlUnsignedByte),
            };
            // The rows follow each other without the padding to 4 bytes GL expects by default.
            bool tight = (Pitch(format, width) & 3) != 0;
            if (tight) gl.PixelStorei(GlUnpackAlignment, 1);
            gl.TexImage2D(target, level, inner, width, height, 0, outer, type, p);
            if (tight) gl.PixelStorei(GlUnpackAlignment, 4);
        }
    }

    /// <summary>A format whose channels SetChannelOrder puts in place.</summary>
    internal static bool HasChannelOrder(uint format) => format is A8R8G8B8 or X8R8G8B8 or A4R4G4B4 or X1R5G5B5 or A8 or L8 or A8L8;

    /// <summary>A level of a cube face, whose texels are R, G, B, A: converted row by row on the stack.</summary>
    internal static void UploadRgba8(EnbGlApi gl, int target, int level, uint format, ReadOnlySpan<byte> bytes, int width, int height)
    {
        gl.TexImage2D(target, level, GlRgba, width, height, 0, GlRgba, GlUnsignedByte, null);
        int pitch = Pitch(format, width);
        byte* row = stackalloc byte[width * 4];
        for (int y = 0; y < height; y++)
        {
            RowToRgba8(format, bytes.Slice(y * pitch, pitch), new Span<byte>(row, width * 4));
            gl.TexSubImage2D(target, level, 0, y, width, 1, GlRgba, GlUnsignedByte, row);
        }
    }

    /// <summary>+0x3C GetSurfaceLevel(level): the level's surface with a reference for the caller, the same object each time
    /// (GetDesc as GetLevelDesc; LockRect from the rect's first pixel with the level pitch; UnlockRect uploads the level as
    /// the texture's UnlockRect does).</summary>
    public IEnbDX8Surface GetSurfaceLevel(int level)
    {
        var surface = _surfaces[level];
        surface.AddRef();
        return surface;
    }

    // One surface per level, made with the texture as D3D8 makes them; its references are the texture's, so a held level
    // keeps the texture.
    internal sealed class LevelSurface(EnbOpenGlDX8Texture owner, int level) : IEnbDX8Surface
    {
        /// <summary>The texture the surface is a level of.</summary>
        public EnbOpenGlDX8Texture Owner => owner;
        /// <summary>The level.</summary>
        public int Level => level;
        public EnbDX8SurfaceDesc GetDesc() => owner.GetLevelDesc(level);
        public void AddRef() => owner.AddRef();
        public void Release() => owner.Release();
        public Memory<byte> LockRect(EnbD3DXRect? rect, uint flags, out int pitch)
        {
            if (owner.Framebuffer != 0) { pitch = 0; return default; }
            pitch = Pitch(owner.Format, owner.LevelWidth(level));
            var bytes = owner.Level(level);
            if (rect is not { } r || bytes.IsEmpty) return bytes;
            // A DXT rect lies on 4 x 4 blocks: its first block's row and column.
            return IsCompressed(owner.Format)
                ? bytes[(r.Top / 4 * pitch + r.Left / 4 * Pitch(owner.Format, 4))..]
                : bytes[(r.Top * pitch + r.Left * Pitch(owner.Format, 1))..];
        }
        public void UnlockRect() => owner.UnlockRect(level);
    }

    /// <summary>The formats a texture can have: those the card offers retail (measured with Windows' own d3d8.dll), but for X8L8V8U8, which retail takes only where there is no V8U8. No card has R8G8B8 as a texture; retail then takes X8R8G8B8
    /// (009689A0).</summary>
    public static bool IsSupported(uint format)
        => format is A8R8G8B8 or X8R8G8B8 or R5G6B5 or X1R5G5B5 or A1R5G5B5 or A4R4G4B4 or A8 or L8 or A8L8 or V8U8 || IsCompressed(format);

    public static bool IsCompressed(uint format) => format is Dxt1 or Dxt2 or Dxt3 or Dxt4 or Dxt5;

    /// <summary>D3D's pitch: width * bytes per pixel, or for DXT the 4x4 block columns times 8 (DXT1) or 16 bytes.</summary>
    public static int Pitch(uint format, int width) => format switch
    {
        Dxt1 => Math.Max(1, (width + 3) / 4) * 8,
        Dxt2 or Dxt3 or Dxt4 or Dxt5 => Math.Max(1, (width + 3) / 4) * 16,
        A8R8G8B8 or X8R8G8B8 or 0x47 or 0x4B or 0x4D => width * 4,
        A8 or L8 => width,
        _ => width * 2,
    };

    /// <summary>The level's rows: its height, or its 4x4 block rows for DXT.</summary>
    public static int Rows(uint format, int height) => IsCompressed(format) ? Math.Max(1, (height + 3) / 4) : height;

    /// <summary>A D3D-layout row (little-endian words, B first for the 8-bit formats) as RGBA8.</summary>
    public static void RowToRgba8(uint format, ReadOnlySpan<byte> row, Span<byte> rgba)
    {
        for (int x = 0; x < rgba.Length / 4; x++)
        {
            int o = x * 4;
            byte r, g, b, a;
            switch (format)
            {
                case A8R8G8B8: b = row[x * 4]; g = row[x * 4 + 1]; r = row[x * 4 + 2]; a = row[x * 4 + 3]; break;
                case X8R8G8B8: b = row[x * 4]; g = row[x * 4 + 1]; r = row[x * 4 + 2]; a = 255; break;
                case L8: r = g = b = row[x]; a = 255; break;
                case A8L8: r = g = b = row[x * 2]; a = row[x * 2 + 1]; break;
                case A8: r = g = b = 0; a = row[x]; break;
                default:
                {
                    int v = row[x * 2] | row[x * 2 + 1] << 8;
                    switch (format)
                    {
                        case R5G6B5:
                            r = Expand5(v >> 11); g = (byte)((v >> 5 & 63) << 2 | (v >> 5 & 63) >> 4); b = Expand5(v); a = 255; break;
                        case A4R4G4B4:
                            a = (byte)((v >> 12 & 15) * 17); r = (byte)((v >> 8 & 15) * 17); g = (byte)((v >> 4 & 15) * 17); b = (byte)((v & 15) * 17); break;
                        default:
                            r = Expand5(v >> 10); g = Expand5(v >> 5); b = Expand5(v);
                            a = format == A1R5G5B5 ? (byte)((v & 0x8000) != 0 ? 255 : 0) : (byte)255;
                            break;
                    }
                    break;
                }
            }
            rgba[o] = r; rgba[o + 1] = g; rgba[o + 2] = b; rgba[o + 3] = a;
        }
    }

    private static byte Expand5(int v) { v &= 31; return (byte)(v << 3 | v >> 2); }
}
