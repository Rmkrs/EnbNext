using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.Rendering.OpenGL;

namespace EnbNext.Engine;

/// <summary>IDirect3DCubeTexture8 semantics over one GL cube map: every face level keeps the bytes LockRect hands out in
/// D3D's own layout and pitch (as EnbOpenGlDX8Texture does), and UnlockRect uploads that face level. The D3DCUBEMAP_FACES
/// order (+X, -X, +Y, -Y, +Z, -Z) and each face's row order are GL's own. A D3DPOOL_SYSTEMMEM (2) texture has no GL
/// object: D3D never samples one, it only feeds UpdateTexture. The bytes of all faces are one native block, face after face,
/// freed by the last Release (as EnbOpenGlDX8Texture has them).</summary>
public sealed unsafe class EnbOpenGlDX8CubeTexture : IEnbDX8CubeTexture, IEnbOpenGlObject
{
    /// <summary>GL_TEXTURE_CUBE_MAP and GL_TEXTURE_CUBE_MAP_POSITIVE_X (the other faces follow it).</summary>
    public const int GlTextureCubeMap = 0x8513, GlPositiveX = 0x8515;

    private readonly EnbOpenGlObjects _on;
    private EnbGlApi _gl => _on.Gl;
    // The face levels that GL was given, a bit each: at most six faces of 21 levels.
    private UInt128 _given;
    int IEnbOpenGlObject.Place { get; set; }
    private readonly FaceSurface[] _surfaces;
    private readonly EnbNativeBlock _bytes;
    private int _references = 1;

    /// <summary>A cube texture, or none when there is no memory for its faces.</summary>
    internal static EnbOpenGlDX8CubeTexture? TryMake(EnbOpenGlObjects on, int edge, int levels, uint format, int pool, uint usage)
        => EnbNativeBlock.TryMake(6 * FaceBytes(format, edge, levels)) is { } bytes ? new EnbOpenGlDX8CubeTexture(on, edge, levels, format, pool, usage, bytes) : null;

    // The bytes of a face's first levels.
    private static long FaceBytes(uint format, int edge, int levels)
    {
        long size = 0;
        for (int level = 0; level < levels; level++)
            size += (long)EnbOpenGlDX8Texture.Pitch(format, Math.Max(1, edge >> level)) * EnbOpenGlDX8Texture.Rows(format, Math.Max(1, edge >> level));
        return size;
    }

    private EnbOpenGlDX8CubeTexture(EnbOpenGlObjects on, int edge, int levels, uint format, int pool, uint usage, EnbNativeBlock bytes)
    {
        _on = on;
        _bytes = bytes;
        Edge = edge;
        LevelCount = levels;
        Format = format;
        Pool = pool;
        Usage = usage;
        _surfaces = new FaceSurface[6 * levels];
        for (int face = 0; face < 6; face++)
            for (int level = 0; level < levels; level++)
                _surfaces[face * levels + level] = new FaceSurface(this, face, level);
        on.Add(this);
    }

    void IEnbOpenGlObject.MakeGl(EnbGlApi gl)
    {
        if (Pool == 2) return;
        Name = gl.GenTexture();
        _on.Sent.ForgetTextures();
        Sampled = 0;
        for (int i = 0; i < 6 * LevelCount; i++)
            if ((_given >> i & 1) != 0) Give(i / LevelCount, i % LevelCount);
    }

    // Only for one nobody released, as EnbOpenGlDX8Texture's.
    ~EnbOpenGlDX8CubeTexture() => _bytes.Free();

    /// <summary>As EnbOpenGlDX8Texture's.</summary>
    internal ulong Sampled { get; set; }

    /// <summary>The GL cube map (0 for D3DPOOL_SYSTEMMEM, and after the last Release).</summary>
    public int Name { get; private set; }
    public int Edge { get; }
    public int LevelCount { get; }
    public uint Format { get; }
    public int Pool { get; }
    public uint Usage { get; }

    /// <summary>The full chain of an edge: down to 1 x 1.</summary>
    public static int FullLevels(int edge) => 1 + (int)Math.Log2(edge);

    public int LevelEdge(int level) => Math.Max(1, Edge >> level);

    /// <summary>+4.</summary>
    public uint AddRef() => (uint)++_references;

    /// <summary>+8: the last reference deletes the GL cube map and frees the faces.</summary>
    public uint Release()
    {
        if (--_references == 0)
        {
            if (Name != 0 && !_on.Gone) _gl.DeleteTexture(Name);
            _on.Sent.ForgetTextures();
            Name = 0;
            _on.Remove(this);
            _bytes.Free();
            GC.SuppressFinalize(this);
        }
        return (uint)_references;
    }

    /// <summary>+0x34.</summary>
    public int GetLevelCount() => LevelCount;

    /// <summary>+0x38: the level's D3DSURFACE_DESC.</summary>
    public EnbDX8SurfaceDesc GetLevelDesc(int level) => new()
    {
        Format = Format,
        Type = 1,
        Usage = Usage,
        Placement = (uint)Pool,
        Size = (uint)(EnbOpenGlDX8Texture.Pitch(Format, LevelEdge(level)) * EnbOpenGlDX8Texture.Rows(Format, LevelEdge(level))),
        Width = LevelEdge(level),
        Height = LevelEdge(level),
    };

    /// <summary>+0x3C: the face level's surface with a reference for the caller; D3DERR_INVALIDCALL and none for a face or
    /// level the texture lacks.</summary>
    public int GetCubeMapSurface(uint face, uint level, out IEnbDX8Surface? surface)
    {
        if (face > 5 || level >= (uint)LevelCount)
        {
            surface = null;
            return EnbD3DX.InvalidCall;
        }
        var s = _surfaces[face * LevelCount + level];
        s.AddRef();
        surface = s;
        return 0;
    }

    /// <summary>The bytes of a face level (UpdateTexture copies them).</summary>
    internal Memory<byte> Bytes(int face, int level)
    {
        if (_bytes.Length == 0) return default;
        long at = face * FaceBytes(Format, Edge, LevelCount) + FaceBytes(Format, Edge, level);
        return _bytes.Memory.Slice((int)at, (int)(FaceBytes(Format, Edge, level + 1) - FaceBytes(Format, Edge, level)));
    }

    /// <summary>The face level goes to GL (nothing for D3DPOOL_SYSTEMMEM).</summary>
    internal void Upload(int face, int level)
    {
        if (_references <= 0)
        {
            EnbOpenGlDX8Texture.ReportReleased();
            return;
        }
        if (Pool == 2) return;
        _given |= UInt128.One << face * LevelCount + level;
        if (!_on.Gone) Give(face, level);
        GC.KeepAlive(this);
    }

    private void Give(int face, int level)
    {
        int edge = LevelEdge(level);
        _on.Sent.ForgetTextures();
        _gl.BindTexture(GlTextureCubeMap, Name);
        // No texture swizzle here: with one, ANGLE samples a cube map as 0. The texels are put in order instead.
        if (EnbOpenGlDX8Texture.HasChannelOrder(Format)) EnbOpenGlDX8Texture.UploadRgba8(_gl, GlPositiveX + face, level, Format, Bytes(face, level).Span, edge, edge);
        else EnbOpenGlDX8Texture.UploadLevel(_gl, GlPositiveX + face, level, Format, Bytes(face, level).Span, edge, edge);
    }

    // One surface per face level, made with the texture as D3D8 makes them; its references are the texture's.
    private sealed class FaceSurface(EnbOpenGlDX8CubeTexture owner, int face, int level) : IEnbDX8Surface
    {
        public EnbDX8SurfaceDesc GetDesc() => owner.GetLevelDesc(level);
        public void AddRef() => owner.AddRef();
        public void Release() => owner.Release();
        public Memory<byte> LockRect(EnbD3DXRect? rect, uint flags, out int pitch)
        {
            pitch = EnbOpenGlDX8Texture.Pitch(owner.Format, owner.LevelEdge(level));
            var bytes = owner.Bytes(face, level);
            if (rect is not { } r || bytes.IsEmpty) return bytes;
            // A DXT rect lies on 4 x 4 blocks: its first block's row and column.
            return EnbOpenGlDX8Texture.IsCompressed(owner.Format)
                ? bytes[(r.Top / 4 * pitch + r.Left / 4 * EnbOpenGlDX8Texture.Pitch(owner.Format, 4))..]
                : bytes[(r.Top * pitch + r.Left * EnbOpenGlDX8Texture.Pitch(owner.Format, 1))..];
        }
        public void UnlockRect() => owner.Upload(face, level);
    }
}
