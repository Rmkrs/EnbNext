using System.Numerics;
using System.Runtime.InteropServices;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.Rendering.OpenGL;

namespace EnbNext.Engine;

/// <summary>IDirect3DDevice8 semantics over OpenGL for the wall's EnbDX8Wrapper. No pool or registry, and nothing kept but what GL has
/// already (EnbOpenGlSent): each
/// buffer or texture is one GL object plus the CPU bytes its Lock hands out. The device state it keeps (the bound
/// streams, indices, FVF, the three transforms, the render states, the material and the lights) is D3D's own device
/// state; the draw hands the lighting state to the program (EnbOpenGlDX8Lighting). A call
/// D3D8 refuses returns D3DERR_INVALIDCALL, or does nothing where the seam has no result.</summary>
public sealed unsafe class EnbOpenGlDX8Device : IEnbDX8Device
{
    /// <summary>D3DTS_VIEW, D3DTS_PROJECTION, D3DTS_WORLD.</summary>
    public const uint ViewTransform = 2, ProjectionTransform = 3, WorldTransform = 256;
    /// <summary>D3DTS_TEXTURE0.</summary>
    public const uint TextureTransform0 = 0x10;
    /// <summary>The vertex attribute indices the FVF elements are bound to.</summary>
    public const int PositionAttribute = 0, NormalAttribute = 1, DiffuseAttribute = 2, SpecularAttribute = 3, TexCoordAttribute = 4;
    /// <summary>The attributes both kinds of program may use (v0..v15 of a vs.1.1 program; GL has at least 16).</summary>
    private const int VertexAttributes = 16;
    private const int GlTriangleStrip = 0x0005, GlDynamicDraw = 0x88E8, GlStencilBufferBit = 0x00000400;
    private const uint FvfXyz = 0x002, FvfXyzrhw = 0x004, FvfNormal = 0x010, FvfDiffuse = 0x040, FvfSpecular = 0x080, FvfTexCountMask = 0xF00;
    private const uint UsageDynamic = 0x200, ClearTarget = 1, ClearZBuffer = 2, ClearStencil = 4;

    private readonly EnbOpenGlObjects _on;
    private EnbGlApi _gl => _on.Gl;
    private bool _anisotropic;
    private int _worldLocation, _viewLocation, _projectionLocation, _lightingLocation, _lightsLocation, _stagesLocation;
    private int _texTransformLocation, _texGenLocation, _texGenStateLocation, _clipLocation, _pixelLocation;
    /// <summary>The stages the program combines (D3D8 allows 8; the fixed-function program samples 2).</summary>
    public const int ProgramStages = 2;
    private readonly IEnbDX8BaseTexture?[] _textures = new IEnbDX8BaseTexture?[8];
    private readonly EnbDX8Light[] _lights = new EnbDX8Light[8];
    private readonly bool[] _lightEnabled = new bool[8];
    private Matrix4x4 _world = Matrix4x4.Identity, _view = Matrix4x4.Identity, _projection = Matrix4x4.Identity;
    /// <summary>D3DTS_TEXTURE0..7 (0x10..0x17), device state the texture mappers set; the draw hands the program stages'
    /// ones to it with each stage's TEXCOORDINDEX and TEXTURETRANSFORMFLAGS (StageTexCoord).</summary>
    private readonly Matrix4x4[] _textureTransforms = [Matrix4x4.Identity, Matrix4x4.Identity, Matrix4x4.Identity, Matrix4x4.Identity,
        Matrix4x4.Identity, Matrix4x4.Identity, Matrix4x4.Identity, Matrix4x4.Identity];
    private Buffer? _stream0;
    private int _stride0, _baseVertex;
    private Buffer? _indices;
    private uint _fvf;
    private const int GlNever = 0x0200, GlBlend = 0x0BE2, GlCullFace = 0x0B44, GlFront = 0x0404;
    private readonly uint[] _renderStates = new uint[256];
    private readonly uint[] _stageStates = new uint[8 * 32];

    public EnbOpenGlDX8Device(EnbGlApi gl, int worldLocation, int viewLocation, int projectionLocation,
        int lightingLocation = -1, int lightsLocation = -1, int stagesLocation = -1,
        int texTransformLocation = -1, int texGenLocation = -1, int texGenStateLocation = -1, int fixedProgram = 0,
        int clipLocation = -1, int pixelLocation = -1)
    {
        _pixelLocation = pixelLocation;
        _fixedProgram = fixedProgram;
        _clipLocation = clipLocation;
        _stagesLocation = stagesLocation;
        _texTransformLocation = texTransformLocation; _texGenLocation = texGenLocation; _texGenStateLocation = texGenStateLocation;
        // D3D8's stage defaults: stage 0 MODULATE(TEXTURE, CURRENT) / SELECTARG1(TEXTURE), the others DISABLE; each
        // stage's coordinates its own index; WRAP addressing, POINT filters, no mip filter, anisotropy 1.
        for (int s = 0; s < 8; s++)
        {
            _stageStates[s * 32 + 1] = s == 0 ? 4u : 1u;
            _stageStates[s * 32 + 2] = 2; _stageStates[s * 32 + 3] = 1;
            _stageStates[s * 32 + 4] = s == 0 ? 2u : 1u;
            _stageStates[s * 32 + 5] = 2; _stageStates[s * 32 + 6] = 1;
            _stageStates[s * 32 + 11] = (uint)s;
            _stageStates[s * 32 + 13] = 1; _stageStates[s * 32 + 14] = 1;
            _stageStates[s * 32 + 16] = 1; _stageStates[s * 32 + 17] = 1;
            _stageStates[s * 32 + 21] = 1;
        }
        _anisotropic = EnbOpenGlAnisotropy.SupportsAnisotropicFiltering(gl.ContextInfo.Extensions);
        _on = new EnbOpenGlObjects(gl); _worldLocation = worldLocation; _viewLocation = viewLocation; _projectionLocation = projectionLocation;
        _lightingLocation = lightingLocation; _lightsLocation = lightsLocation;
        // D3D8's defaults for the lighting states: LIGHTING, COLORVERTEX and LOCALVIEWER on, diffuse from colour 1,
        // specular from colour 2, ambient and emissive from the material.
        _renderStates[0x89] = 1; _renderStates[0x8D] = 1; _renderStates[0x8E] = 1;
        _renderStates[0x91] = 1; _renderStates[0x92] = 2;
        _renderStates[0x13] = 2; _renderStates[0x14] = 1; // D3D's defaults: SRCBLEND ONE, DESTBLEND ZERO
        _renderStates[0x25] = 0x3F800000; // FOGEND 1.0f
        // ZENABLE, ZWRITEENABLE, ZFUNC LESSEQUAL; the stencil keeps, passes always, all bits; every colour channel written.
        _renderStates[0x7] = 1; _renderStates[0xE] = 1; _renderStates[0x17] = 4;
        _renderStates[0x35] = _renderStates[0x36] = _renderStates[0x37] = 1; _renderStates[0x38] = 8;
        _renderStates[0x3A] = _renderStates[0x3B] = 0xFFFFFFFF; _renderStates[0xA8] = 0xF;
        _renderStates[0x19] = 8; // ALPHAFUNC ALWAYS
        _renderStates[0x3C] = 0xFFFFFFFF; // TEXTUREFACTOR
    }

    /// <summary>One GL buffer (its storage made at creation) and the bytes Lock hands out; Unlock uploads only the
    /// locked range, as the lock's flags say: D3DLOCK_DISCARD (0x2000) gives the buffer new storage first, so the draws that
    /// still read the old one keep it; else the driver orders the write after them. D3DLOCK_NOOVERWRITE (0x1000) is no other way: ANGLE
    /// draws from a dynamic buffer out of its own copy in memory, so nothing waits, and after a map it copies the whole buffer back for the next draw. It counts references as an IUnknown does; the device holds one for the
    /// buffer bound on its stream or as its indices. The range and the flags live with the lock.</summary>
    public sealed class Buffer : IEnbDX8VertexBuffer, IEnbDX8IndexBuffer, IEnbOpenGlObject
    {
        private readonly EnbOpenGlObjects _on;
        private EnbGlApi _gl => _on.Gl;
        int IEnbOpenGlObject.Place { get; set; }
        private readonly int _target;
        private readonly int _usage;
        private int _lockOffset, _lockSize;
        private uint _lockFlags;
        private uint _references = 1;
        private const uint LockDiscard = 0x2000;
        private readonly EnbNativeBlock _bytes;
        /// <summary>A buffer, or none when there is no memory for its contents.</summary>
        internal static Buffer? TryMake(EnbOpenGlObjects on, int target, int length, bool dynamic)
            => EnbNativeBlock.TryMake(length) is { } bytes ? new Buffer(on, target, bytes, dynamic) : null;
        private Buffer(EnbOpenGlObjects on, int target, EnbNativeBlock bytes, bool dynamic)
        {
            _on = on; _target = target; _usage = dynamic ? GlDynamicDraw : EnbGlConstants.GL_STATIC_DRAW;
            _bytes = bytes;
            on.Add(this);
        }
        // On another context with the contents.
        void IEnbOpenGlObject.MakeGl(EnbGlApi gl)
        {
            Name = gl.GenBuffer();
            _on.Sent.ForgetBuffers();
            _on.Sent.BindBuffer(gl, _target, Name);
            if (!_written) gl.BufferData(_target, _bytes.Length, IntPtr.Zero, _usage);
            else fixed (byte* data = Bytes) gl.BufferData(_target, _bytes.Length, (IntPtr)data, _usage);
        }
        private bool _written;
        // Only for a buffer nobody released, as EnbOpenGlDX8Texture's.
        ~Buffer() => _bytes.Free();
        internal void AddRef() => _references++;
        /// <summary>The last reference deletes the GL buffer and frees the contents.</summary>
        public uint Release()
        {
            if (--_references == 0)
            {
                if (!_on.Gone) _gl.DeleteBuffer(Name);
                _on.Sent.ForgetBuffers();
                Name = 0;
                _on.Remove(this);
                _bytes.Free();
                GC.SuppressFinalize(this);
            }
            return _references;
        }
        /// <summary>The GL buffer (0 after the last Release).</summary>
        public int Name { get; private set; }
        /// <summary>The contents: one native block, Direct3D's own memory in retail (none after the last Release).</summary>
        public Span<byte> Bytes => _bytes.GetSpan();
        /// <summary>A size of 0 locks to the end; a range outside the buffer is D3DERR_INVALIDCALL and gives no bits.</summary>
        public int Lock(int offset, int size, out Span<byte> bits, uint flags)
        {
            bits = default;
            if (offset < 0 || size < 0 || (long)offset + size > Bytes.Length) return EnbD3DX.InvalidCall;
            _lockOffset = offset; _lockSize = size == 0 ? Bytes.Length - offset : size; _lockFlags = flags;
            bits = Bytes.Slice(_lockOffset, _lockSize);
            return 0;
        }
        public int Unlock()
        {
            if (_lockSize == 0) return 0;
            _written = true;
            if (_on.Gone) { _lockSize = 0; return 0; } // goes there with the whole contents
            _on.Sent.BindBuffer(_gl, _target, Name);
            if ((_lockFlags & LockDiscard) != 0) _gl.BufferData(_target, Bytes.Length, IntPtr.Zero, _usage);
            fixed (byte* data = Bytes) _gl.BufferSubData(_target, _lockOffset, _lockSize, (IntPtr)(data + _lockOffset));
            _lockSize = 0;
            GC.KeepAlive(this);
            return 0;
        }
    }

    // D3DERR_OUTOFVIDEOMEMORY, for whatever has no memory for its bytes: retail lets old textures go then and asks once more (00925980, 0094F800, 009512C0).
    private const int OutOfVideoMemory = unchecked((int)0x8876017C);

    public int CreateVertexBuffer(int length, uint usage, uint fvf, int pool, out IEnbDX8VertexBuffer? buffer)
    {
        buffer = Buffer.TryMake(_on, EnbGlConstants.GL_ARRAY_BUFFER, length, (usage & UsageDynamic) != 0);
        return buffer is null ? OutOfVideoMemory : 0;
    }

    public int CreateIndexBuffer(int length, uint usage, uint format, int pool, out IEnbDX8IndexBuffer? buffer)
    {
        buffer = Buffer.TryMake(_on, EnbGlConstants.GL_ELEMENT_ARRAY_BUFFER, length, (usage & UsageDynamic) != 0);
        return buffer is null ? OutOfVideoMemory : 0;
    }

    /// <summary>IDirect3DDevice8::CreateTexture: an EnbOpenGlDX8Texture (levels 0 = the full chain) in the formats
    /// 00995960 maps; D3DERR_INVALIDCALL for a side of 0, more levels than the size has, a DXT side that is not in fours, a pool above 2 or a format the adapter has no layout for.
    /// Usage 2 (D3DUSAGE_DEPTHSTENCIL, 00925DD0) takes the depth formats CheckDeviceFormat offers, in the default pool, and no
    /// other usage takes one; usage 1 (D3DUSAGE_RENDERTARGET, 00926AD0's targets) the render-target formats, also there.</summary>
    public int CreateTexture(int width, int height, int levels, uint usage, uint format, int pool, out IEnbDX8Texture? texture)
    {
        texture = null;
        if (width <= 0 || height <= 0 || (uint)pool > 2 || (uint)levels > (uint)EnbOpenGlDX8CubeTexture.FullLevels(Math.Max(width, height))
            || EnbOpenGlDX8Texture.IsCompressed(format) && ((width | height) & 3) != 0) return EnbD3DX.InvalidCall;
        bool depth = (usage & EnbOpenGlDX8Texture.UsageDepthStencil) != 0;
        if (depth ? pool != 0 || usage != EnbOpenGlDX8Texture.UsageDepthStencil || !EnbOpenGlDX8Texture.IsDepth(format)
            : (usage & EnbOpenGlDX8Texture.UsageRenderTarget) != 0 ? pool != 0 || !EnbOpenGlDX8Texture.IsTarget(format)
            : !EnbOpenGlDX8Texture.IsSupported(format)) return EnbD3DX.InvalidCall;
        texture = EnbOpenGlDX8Texture.TryMake(_on, width, height, levels, format, pool, usage);
        return texture is null ? OutOfVideoMemory : 0;
    }

    /// <summary>+0x58 CreateCubeTexture with D3D8 semantics: an EnbOpenGlDX8CubeTexture (levels 0 = the full chain);
    /// D3DERR_INVALIDCALL for an edge of 0 or above GL_MAX_CUBE_MAP_TEXTURE_SIZE, more levels than the chain has, a usage
    /// (CheckDeviceFormat offers none for textures), a pool above 2 or a format the adapter has no layout for.</summary>
    public int CreateCubeTexture(uint edge, uint levels, uint usage, uint format, uint pool, out IEnbDX8CubeTexture? texture)
    {
        texture = null;
        _gl.GetIntegerv(0x851C, out int maxEdge);
        if (edge == 0 || edge > (uint)maxEdge || EnbOpenGlDX8Texture.IsCompressed(format) && (edge & 3) != 0 || usage != 0 || pool > 2 || !EnbOpenGlDX8Texture.IsSupported(format) || format == EnbOpenGlDX8Texture.V8U8) return EnbD3DX.InvalidCall;
        uint full = (uint)EnbOpenGlDX8CubeTexture.FullLevels((int)edge);
        if (levels > full) return EnbD3DX.InvalidCall;
        texture = EnbOpenGlDX8CubeTexture.TryMake(_on, (int)edge, (int)(levels == 0 ? full : levels), format, (int)pool, usage);
        return texture is null ? OutOfVideoMemory : 0;
    }

    /// <summary>The back buffer (the host's draw framebuffer) as GetRenderTarget gives it before any switch.</summary>
    private readonly BackBufferSurface _backBuffer = new();
    private IEnbDX8Surface? _renderTarget;
    private int _backBufferFramebuffer;
    private const int GlFramebuffer = 0x8D40;

    // The swap chain's back buffer; the device holds the first reference, so a Release never frees it.
    internal sealed class BackBufferSurface : IEnbDX8Surface
    {
        internal int References { get; private set; } = 1;
        internal int Width, Height;
        public EnbDX8SurfaceDesc GetDesc() => new() { Format = EnbOpenGlD3D8.DisplayFormat, Type = 1, Usage = EnbOpenGlDX8Texture.UsageRenderTarget, Width = Width, Height = Height };
        public void AddRef() => References++;
        public void Release() => References--;
        /// <summary>D3D8 refuses to lock a back buffer that was not made lockable: no bits.</summary>
        public Memory<byte> LockRect(EnbD3DXRect? rect, uint flags, out int pitch) { pitch = 0; return default; }
        public void UnlockRect() { }
    }

    /// <summary>IDirect3DDevice8 +0x7C SetRenderTarget(target, depth-stencil). Level 0 of a render-target texture binds the
    /// framebuffer object the texture was made with (the host's draw framebuffer is kept for the way back); its depth-stencil is level 0 of a depth texture of at least
    /// its size, attached to that framebuffer, or none. The back buffer binds the kept framebuffer again; its
    /// depth-stencil is the device's own (<see cref="GetDepthStencilSurface"/>) or none. Every switch, also to the target that is
    /// bound already, sets the viewport to the whole of the target with the depth range 0..1, as D3D8 does: retail's callers go on
    /// with a camera apply (00945440) or the viewport of WW3DBeginRender. Any other pair is refused as D3D8
    /// refuses it (D3DERR_INVALIDCALL, which the seam does not carry): nothing changes. The window's own depth with a texture
    /// target is among those: GL cannot attach it.</summary>
    public void SetRenderTarget(IEnbDX8Surface target, IEnbDX8Surface? depthStencil)
    {
        if (target is EnbOpenGlDX8Texture.LevelSurface { Level: 0 } level && level.Owner.Framebuffer != 0)
        {
            var depth = depthStencil as EnbOpenGlDX8Texture.LevelSurface;
            if (depthStencil is not null && (depth is not { Level: 0 } || !EnbOpenGlDX8Texture.IsDepth(depth.Owner.Format)
                || depth.Owner.Width < level.Owner.Width || depth.Owner.Height < level.Owner.Height)) return;
            if (_renderTarget is null or BackBufferSurface) _backBufferFramebuffer = _gl.DrawFramebuffer;
            UnbindTextures();
            _gl.BindFramebuffer(GlFramebuffer, level.Owner.Framebuffer);
            if (!Offscreen) _gl.FrontFace(GlClockwise); // the turned y turns the winding
            level.Owner.AttachDepth(depth?.Owner);
            HoldRenderTarget(target, depthStencil);
            WholeViewport(level.Owner.Width, level.Owner.Height);
            return;
        }
        if (target is not BackBufferSurface || depthStencil is not (null or DepthStencilSurface)) return;
        if (_renderTarget is not (null or BackBufferSurface))
        {
            _gl.BindFramebuffer(GlFramebuffer, _backBufferFramebuffer);
            _gl.FrontFace(GlCounterClockwise);
        }
        HoldRenderTarget(target, depthStencil);
        WholeViewport(_backBuffer.Width, _backBuffer.Height);
    }

    private void WholeViewport(int width, int height)
        => SetViewport(new EnbDX8Viewport { X = 0, Y = 0, Width = (uint)width, Height = (uint)height, MinZ = 0f, MaxZ = 1f });

    // A stage without a texture leaves its unit as the last draw left it, perhaps with the texture that becomes the target now.
    // Direct3D 11 takes such a texture off the unit while it is the target, and ANGLE does not notice: from then on the texture
    // reads 0 on that unit, also when it is no target any more. So the units are empty when a target comes; the next draw binds what
    // its stages have.
    private void UnbindTextures()
    {
        for (int unit = 0; unit < ProgramStages; unit++)
        {
            _on.Sent.BindTexture(_gl, unit, GlTexture2D, 0);
        }
    }

    private const int GlClockwise = 0x0900, GlCounterClockwise = 0x0901;

    // Which way up the bound target is, in one place. D3D8's first row is the top one. A texture target keeps D3D's rows in GL's
    // order (row 0 at GL's y 0, where a sampler's v 0 is), so the programs turn y (ClipVector) and the front face turns with
    // it; everything that reads the texture then needs no turn. The window has GL's rows, bottom first, so a rect's y is
    // counted from the other side (TargetY).
    private bool Offscreen => _renderTarget is not (null or BackBufferSurface);

    // The back buffer's size from the present parameters (CreateDevice, Reset); 0 before any.
    private int _backBufferWidth, _backBufferHeight;
    internal (int Width, int Height) BackBufferSize => (_backBufferWidth, _backBufferHeight);
    internal void SetBackBufferSize(in EnbDX8PresentParameters parameters)
    {
        (_backBufferWidth, _backBufferHeight) = ((int)parameters.BackBufferWidth, (int)parameters.BackBufferHeight);
        _backBuffer.Width = _backBufferWidth;
        _backBuffer.Height = _backBufferHeight;
    }

    // GL's lowest row of the D3D rows top .. top + height - 1 of the window. While no present parameters gave its height, the
    // rows count from the bottom; a rect as high as the window is the same either way.
    private int WindowY(int top, int height) => _backBufferHeight == 0 ? top : _backBufferHeight - top - height;

    // As D3D8 the device holds a reference to the bound target and to its depth-stencil.
    private void HoldRenderTarget(IEnbDX8Surface target, IEnbDX8Surface? depthStencil)
    {
        target.AddRef();
        _renderTarget?.Release();
        _renderTarget = target;
        depthStencil?.AddRef();
        _boundDepthStencil?.Release();
        _boundDepthStencil = depthStencil;
        if (_renderStates[0x2F] != 0) SendZBias(); // its unit is the depth buffer's
    }

    /// <summary>IDirect3DDevice8 +0x80 GetRenderTarget: the bound render-target surface (the back buffer before any
    /// switch), with a reference for the caller.</summary>
    public IEnbDX8Surface GetRenderTarget()
    {
        var target = _renderTarget ?? _backBuffer;
        target.AddRef();
        return target;
    }

    /// <summary>IDirect3DDevice8 +0x40 GetBackBuffer(index, type): the back buffer surface (the adapter has one), with a
    /// reference for the caller. Its pixels are read with CopyRects, as 00926720's caller 00497700 does.</summary>
    public IEnbDX8Surface? GetBackBuffer(int backBuffer, int type)
    {
        _backBuffer.AddRef();
        return _backBuffer;
    }

    public void SetStreamSource(int stream, IEnbDX8VertexBuffer? buffer, int stride)
    {
        // The caps report no stream beyond the first (MaxStreams), and D3D8 refuses one the device lacks.
        if (stream != 0) return;
        // As D3D8 the device holds a reference to the buffer on its stream.
        ((Buffer?)buffer)?.AddRef();
        _stream0?.Release();
        _stream0 = (Buffer?)buffer; _stride0 = stride;
        if (_stream0 is not null) _on.Sent.BindBuffer(_gl, EnbGlConstants.GL_ARRAY_BUFFER, _stream0.Name);
    }

    /// <summary>SetVertexShader (+0x130): an FVF code (bit 0 is D3DFVF_RESERVED0, never set) selects the fixed-function
    /// path (the adapter's own program bound again when a vs.1.1 program was current); a programmable shader's handle (bit
    /// 0 set, from CreateVertexShader) binds its GL program and loads the declaration's D3DVSD_CONSTMEM constants, and the
    /// draws run through it.</summary>
    public void SetVertexShader(uint fvf)
    {
        if ((fvf & 1) == 0)
        {
            if (((_fvf ^ fvf) & (FvfDiffuse | FvfSpecular)) != 0) _on.Sent.Lighting = false;
            _fvf = fvf;
            if (_vertexShader is null) return;
            _vertexShader = null;
            UseProgram(_fixedProgram);
            return;
        }
        int index = (int)(fvf >> 1);
        // A handle no CreateVertexShader gave, or a deleted one: D3DERR_INVALIDCALL, the current shader stays.
        if (index >= _vertexShaderCount || _vertexShaders[index].Shader is not { } shader) return;
        foreach (var (register, value) in shader.DeclaredConstants) VertexShaderConstants[register] = value;
        _vertexShader = shader;
        UseProgram(shader.Program);
    }

    private void UseProgram(int program)
    {
        if (program != 0 && !_on.Gone) _gl.UseProgram(program);
    }

    // The program SetVertexShader(FVF) binds again after a vs.1.1 program (0: none given, the caller binds it).
    private int _fixedProgram;
    // The current vs.1.1 program (null: the fixed-function path).
    private EnbOpenGlVs11Shader? _vertexShader;
    // The programmable vertex shaders CreateVertexShader made: the declaration, function tokens and usage, and the
    // translated GL program, by handle (index * 2 + 1); DeleteVertexShader clears the program.
    private (uint[] Declaration, byte[] Function, uint Usage, EnbOpenGlVs11Shader? Shader)[] _vertexShaders = [];
    private int _vertexShaderCount;
    /// <summary>IDirect3DDevice8::CreateVertexShader (+0x12C): the declaration and tokens translated to a GL program
    /// (EnbOpenGlVs11Shader, linked now as D3D8 validates at create) and kept as a device object, its handle given (odd,
    /// so it never reads as an FVF code) and D3D_OK returned. The shader-type device inits 00A07E00 make them at device create.</summary>
    public int CreateVertexShader(uint[] declaration, byte[] function, out uint handle, uint usage)
    {
        handle = 0;
        EnbOpenGlVs11Shader shader;
        // A declaration or a token vs.1.1 does not have: the runtime refuses the program.
        try { shader = EnbOpenGlVs11Shader.Translate(declaration, function); }
        catch (NotSupportedException) { return EnbD3DX.InvalidCall; }
        if (!_on.Gone) shader.Link(_gl); // else with all others
        if (_vertexShaderCount == _vertexShaders.Length) Array.Resize(ref _vertexShaders, Math.Max(4, _vertexShaderCount * 2));
        _vertexShaders[_vertexShaderCount++] = ((uint[])declaration.Clone(), (byte[])function.Clone(), usage, shader);
        handle = (uint)(_vertexShaderCount - 1) * 2 + 1;
        return 0;
    }
    /// <summary>+0x15C CreatePixelShader: the caps report pixel shader version 0, and a D3D8 device without pixel shaders refuses the
    /// call and gives no handle: 0.</summary>
    public uint CreatePixelShader(byte[] function) => 0;
    /// <summary>+0x168 DeletePixelShader: no handle was ever given, so there is nothing to delete.</summary>
    public void DeletePixelShader(uint handle) { }
    /// <summary>The declaration, tokens and usage of a handle CreateVertexShader returned.</summary>
    public (uint[] Declaration, byte[] Function, uint Usage) VertexShaderOf(uint handle)
    {
        var entry = _vertexShaders[(int)(handle >> 1)];
        return (entry.Declaration, entry.Function, entry.Usage);
    }
    /// <summary>The GL program of a handle CreateVertexShader returned (null once deleted).</summary>
    public EnbOpenGlVs11Shader? VertexShaderProgram(uint handle) => _vertexShaders[(int)(handle >> 1)].Shader;
    /// <summary>The current vs.1.1 program (null on the fixed-function path).</summary>
    public EnbOpenGlVs11Shader? CurrentVertexShader => _vertexShader;

    /// <summary>IDirect3DDevice8::DeleteVertexShader (+0x138): the GL program deleted and the handle no longer valid; a
    /// current shader stops being current. Any other handle is D3DERR_INVALIDCALL: nothing.</summary>
    public void DeleteVertexShader(uint handle)
    {
        int index = (int)(handle >> 1);
        if ((handle & 1) == 0 || index >= _vertexShaderCount || _vertexShaders[index].Shader is not { } shader) return;
        // The next FVF finds no shader that is current and binds nothing, so the adapter's own program is bound here.
        if (_vertexShader == shader)
        {
            _vertexShader = null;
            UseProgram(_fixedProgram);
        }
        if (!_on.Gone) _gl.DeleteProgram(shader.Program);
        _vertexShaders[index].Shader = null;
    }

    /// <summary>The vertex shader constants (96 registers), kept as device state; the fixed-function program reads none.</summary>
    public Vector4[] VertexShaderConstants { get; } = new Vector4[96];
    /// <summary>The pixel shader constants (8 registers), kept as device state.</summary>
    public Vector4[] PixelShaderConstants { get; } = new Vector4[8];
    /// <summary>The pixel shader handle, kept as device state (0: fixed function).</summary>
    public uint PixelShader { get; private set; }
    /// <summary>+0x13C. Registers the device lacks are D3DERR_INVALIDCALL: none is written.</summary>
    public void SetVertexShaderConstant(int register, ReadOnlySpan<Vector4> data) => SetConstants(VertexShaderConstants, register, data);
    private static void SetConstants(Vector4[] registers, int register, ReadOnlySpan<Vector4> data)
    {
        if (register < 0 || (long)register + data.Length > registers.Length) return;
        data.CopyTo(registers.AsSpan(register));
    }
    public void SetPixelShader(uint handle) => PixelShader = handle;
    public void SetPixelShaderConstant(int register, ReadOnlySpan<Vector4> data) => SetConstants(PixelShaderConstants, register, data);

    public void SetIndices(IEnbDX8IndexBuffer? buffer, int baseVertexIndex)
    {
        ((Buffer?)buffer)?.AddRef();
        _indices?.Release();
        _indices = (Buffer?)buffer; _baseVertex = baseVertexIndex;
        if (_indices is not null) _on.Sent.BindBuffer(_gl, EnbGlConstants.GL_ELEMENT_ARRAY_BUFFER, _indices.Name);
    }

    public void SetTransform(uint state, in Matrix4x4 matrix)
    {
        switch (state)
        {
            case WorldTransform: _world = matrix; break;
            case ViewTransform:
                if (_view != matrix) _on.Sent.Lighting = false; // it has the place of the viewer
                _view = matrix;
                break;
            case ProjectionTransform: _projection = matrix; break;
            case >= TextureTransform0 and < TextureTransform0 + 8: _textureTransforms[state - TextureTransform0] = matrix; break;
            // The other world matrices (0x101..0x1FF) only blend vertices, which the caps do not offer; no other state exists.
        }
    }

    public Matrix4x4 GetTransform(uint state) => state switch
    {
        WorldTransform => _world,
        ViewTransform => _view,
        ProjectionTransform => _projection,
        >= TextureTransform0 and < TextureTransform0 + 8 => _textureTransforms[state - TextureTransform0],
        _ => default,
    };

    public void DrawIndexedPrimitive(int type, int minIndex, int numVertices, int startIndex, int primitiveCount)
    {
        if (_stream0 is null || _indices is null) return; // D3DERR_INVALIDCALL
        int mode, count;
        switch (type)
        {
            // D3DPRIMITIVETYPE; an indexed point list (1) is refused by D3D8, as a type it does not have.
            case 2: mode = 0x0001; count = primitiveCount * 2; break;
            case 3: mode = 0x0003; count = primitiveCount + 1; break;
            case 4: mode = EnbGlConstants.GL_TRIANGLES; count = primitiveCount * 3; break;
            case 5: mode = GlTriangleStrip; count = primitiveCount + 2; break;
            case 6: mode = 0x0006; count = primitiveCount + 2; break;
            default: return;
        }
        _on.Sent.BindBuffer(_gl, EnbGlConstants.GL_ARRAY_BUFFER, _stream0.Name);
        if (_vertexShader is { } shader)
        {
            _on.Sent.ForgetAttributes();
            BindDeclaredAttributes(shader, _stride0, _baseVertex * _stride0);
            WriteVertexShaderUniforms(shader);
            WriteClip(shader.ClipLocation);
            WritePixelState(shader.PixelLocation);
            BindTextures(shader.StagesLocation, shader.BumpLocation);
            _on.Sent.BindBuffer(_gl, EnbGlConstants.GL_ELEMENT_ARRAY_BUFFER, _indices.Name);
            _gl.DrawElements(mode, count, EnbGlConstants.GL_UNSIGNED_SHORT, (IntPtr)(startIndex * sizeof(ushort)));
            return;
        }
        if (!_on.Sent.HasAttributes(_stream0.Name, _fvf, _stride0, _baseVertex * _stride0)) BindVertexAttributes(_fvf, _stride0, _baseVertex * _stride0);
        WriteClip(_clipLocation);
        WritePixelState(_pixelLocation);
        WriteMatrix(EnbOpenGlSent.Uniform.World, _worldLocation, ref _world);
        WriteMatrix(EnbOpenGlSent.Uniform.View, _viewLocation, ref _view);
        WriteMatrix(EnbOpenGlSent.Uniform.Projection, _projectionLocation, ref _projection);
        if (!_on.Sent.Lighting && (_lightingLocation >= 0 || _lightsLocation >= 0)) WriteLighting();
        BindTextures(_stagesLocation, OwnProgram?.BumpLocation ?? -1);
        WriteTexGen();
        _on.Sent.BindBuffer(_gl, EnbGlConstants.GL_ELEMENT_ARRAY_BUFFER, _indices.Name);
        _gl.DrawElements(mode, count, EnbGlConstants.GL_UNSIGNED_SHORT, (IntPtr)(startIndex * sizeof(ushort)));
    }

    // The value of an attribute the vertex lacks: white for the diffuse colour, 0 for the others.
    private void Missing(int index)
    {
        _gl.DisableVertexAttribArray(index);
        float v = index == DiffuseAttribute ? 1f : 0f;
        _gl.VertexAttrib4f(index, v, v, v, v);
    }

    /// <summary>GL's clip position of a transformed vertex before the clip step, as the program's ffTransformed computes it: the
    /// one the viewport (X, Y, width, height) puts at its x and y, with its z and w = 1 / rhw.</summary>
    public static Vector4 TransformedPosition(Vector4 p, Vector4 view)
    {
        float w = 1f / p.W;
        return new(((p.X - view.X) / view.Z * 2f - 1f) * w, (1f - (p.Y - view.Y) / view.W * 2f) * w, p.Z * w, w);
    }

    // The position bits of an FVF: 2 XYZ, 4 XYZRHW, 6..0xE XYZ with 1..5 blend weights.
    private const uint FvfPositionMask = 0x00E;
    private bool TransformedVertices => (_fvf & FvfPositionMask) == FvfXyzrhw;

    /// <summary>The D3D8 FVF layout: position (XYZ 3 floats, XYZRHW 4, or XYZ and blend weights, which nothing reads), normal 3 floats, diffuse and specular D3DCOLOR
    /// (bytes B,G,R,A, which the program puts in order: GLES has no GL_BGRA attribute), then TEXCOUNT pairs of floats; the base vertex
    /// moves every pointer by base * stride. What the FVF lacks reads D3D8's default, not the last draw's array.</summary>
    private void BindVertexAttributes(uint fvf, int stride, int baseOffset)
    {
        int offset = baseOffset;
        uint position = fvf & FvfPositionMask;
        if (position == FvfXyzrhw) { Attribute(PositionAttribute, 4, EnbGlConstants.GL_FLOAT, 0, stride, offset); offset += 16; }
        else if (position >= FvfXyz) { Attribute(PositionAttribute, 3, EnbGlConstants.GL_FLOAT, 0, stride, offset); offset += position == FvfXyz ? 12 : 12 + 2 * ((int)position - 4); }
        if ((fvf & FvfNormal) != 0) { Attribute(NormalAttribute, 3, EnbGlConstants.GL_FLOAT, 0, stride, offset); offset += 12; }
        else Missing(NormalAttribute);
        if ((fvf & FvfDiffuse) != 0) { Attribute(DiffuseAttribute, 4, EnbGlConstants.GL_UNSIGNED_BYTE, 1, stride, offset); offset += 4; }
        else Missing(DiffuseAttribute);
        if ((fvf & FvfSpecular) != 0) { Attribute(SpecularAttribute, 4, EnbGlConstants.GL_UNSIGNED_BYTE, 1, stride, offset); offset += 4; }
        else Missing(SpecularAttribute);
        int texCount = (int)((fvf & FvfTexCountMask) >> 8);
        // An array a wider vertex left on would be fetched all the same.
        for (int i = texCount; i < VertexAttributes - TexCoordAttribute; i++) Missing(TexCoordAttribute + i);
        for (int i = 0; i < texCount; i++) { Attribute(TexCoordAttribute + i, 2, EnbGlConstants.GL_FLOAT, 0, stride, offset); offset += 8; }
    }

    /// <summary>A vs.1.1 program's stream 0 inputs at attribute vN: FLOAT1..4 floats, D3DCOLOR normalized bytes
    /// (B,G,R,A, which the program puts in order), UBYTE4 four unsigned bytes, SHORT2 / SHORT4 signed shorts, all unnormalized but the colour; the missing
    /// components are D3D8's (0, 0, 0, 1) defaults, as GL's.</summary>
    private void BindDeclaredAttributes(EnbOpenGlVs11Shader shader, int stride, int baseOffset)
    {
        uint inputs = shader.InputMask;
        for (int i = 0; i < VertexAttributes; i++)
            if ((inputs >> i & 1) == 0) _gl.DisableVertexAttribArray(i);
        foreach (var element in shader.Elements)
        {
            int offset = baseOffset + element.Offset;
            switch (element.Type)
            {
                case <= 3: Attribute(element.Register, element.Type + 1, EnbGlConstants.GL_FLOAT, 0, stride, offset); break;
                case 4: Attribute(element.Register, 4, EnbGlConstants.GL_UNSIGNED_BYTE, 1, stride, offset); break;
                case 5: Attribute(element.Register, 4, EnbGlConstants.GL_UNSIGNED_BYTE, 0, stride, offset); break;
                case 6: Attribute(element.Register, 2, GlShort, 0, stride, offset); break;
                case 7: Attribute(element.Register, 4, GlShort, 0, stride, offset); break;
            }
        }
    }
    private const int GlShort = 0x1402;

    // The constant registers, the program stages' coordinate selectors (TEXCOORDINDEX, TEXTURETRANSFORMFLAGS) and the
    // state vector (+infinity, -FLT_MAX and how far a colour may go above 1), the two samplers on units 0 and 1.
    private void WriteVertexShaderUniforms(EnbOpenGlVs11Shader shader)
    {
        if (shader.ConstantsLocation >= 0)
            fixed (Vector4* c = VertexShaderConstants) _gl.Uniform4fv(shader.ConstantsLocation, VertexShaderConstants.Length, (float*)c);
        if (shader.TexGenLocation >= 0)
        {
            Span<Vector4> gens = stackalloc Vector4[ProgramStages];
            for (int s = 0; s < ProgramStages; s++) gens[s] = TexGen(s);
            fixed (Vector4* p = gens) _gl.Uniform4fv(shader.TexGenLocation, ProgramStages, (float*)p);
        }
        if (shader.StateLocation >= 0)
        {
            var state = new Vector4(0f, float.PositiveInfinity, -float.MaxValue, HighRange ? BrighterThanWhite : 0f);
            _gl.Uniform4fv(shader.StateLocation, 1, (float*)&state);
        }
        if (shader.Sampler0Location >= 0) _gl.Uniform1i(shader.Sampler0Location, 0);
        if (shader.Sampler1Location >= 0) _gl.Uniform1i(shader.Sampler1Location, 1);
        if (shader.Cube0Location >= 0) _gl.Uniform1i(shader.Cube0Location, ProgramStages);
        if (shader.Cube1Location >= 0) _gl.Uniform1i(shader.Cube1Location, ProgramStages + 1);
    }

    private void Attribute(int index, int size, int type, int normalized, int stride, int offset)
    {
        _gl.VertexAttribPointer(index, size, type, normalized, stride, (IntPtr)offset);
        _gl.EnableVertexAttribArray(index);
    }

    /// <summary>The fixed-function lighting state of the next draw: the render states, the material, the enabled lights
    /// (up to four, in index order), the camera position (the view's inverse) and which vertex colours the FVF has.</summary>
    public EnbOpenGlDX8Lighting.State LightingState()
    {
        var lights = new EnbOpenGlDX8Lighting.LightSet();
        for (int i = 0; i < _lights.Length && lights.Count < EnbOpenGlDX8Lighting.MaxLights; i++)
            if (_lightEnabled[i]) lights.Add(_lights[i]);
        Matrix4x4.Invert(_view, out var cameraWorld);
        return new EnbOpenGlDX8Lighting.State(
            _renderStates[0x89] != 0, _renderStates[0x8D] != 0, _renderStates[0x8E] != 0, _renderStates[0x8F] != 0,
            _renderStates[0x1D] != 0, _renderStates[0x91], _renderStates[0x92], _renderStates[0x93], _renderStates[0x94],
            EnbOpenGlDX8Lighting.FromD3DColor(_renderStates[0x8B]), Material, lights, cameraWorld.Translation,
            (_fvf & FvfDiffuse) != 0, (_fvf & FvfSpecular) != 0)
        {
            FarViewer = -new Vector3(cameraWorld.M31, cameraWorld.M32, cameraWorld.M33),
        };
    }

    private void WriteLighting()
    {
        Span<Vector4> globals = stackalloc Vector4[EnbOpenGlDX8Lighting.GlobalVectors];
        Span<Vector4> lights = stackalloc Vector4[EnbOpenGlDX8Lighting.MaxLights * EnbOpenGlDX8Lighting.LightVectors];
        EnbOpenGlDX8Lighting.Pack(LightingState(), globals, lights);
        WriteVectors(EnbOpenGlSent.Uniform.Lighting, _lightingLocation, globals);
        WriteVectors(EnbOpenGlSent.Uniform.Lights, _lightsLocation, lights);
        _on.Sent.Lighting = true;
    }

    private void WriteMatrix(EnbOpenGlSent.Uniform uniform, int location, ref Matrix4x4 matrix)
    {
        if (location < 0 || _on.Sent.Has(uniform, MemoryMarshal.Cast<Matrix4x4, Vector4>(new ReadOnlySpan<Matrix4x4>(ref matrix)))) return;
        fixed (Matrix4x4* p = &matrix) _gl.UniformMatrix4fv(location, 1, false, p);
    }

    // A vs.1.1 program has uniforms of its own; what the fixed-function program has is kept.
    private void WriteVectors(EnbOpenGlSent.Uniform uniform, int location, ReadOnlySpan<Vector4> vectors)
    {
        if (location < 0 || _vertexShader is null && _on.Sent.Has(uniform, vectors)) return;
        fixed (Vector4* p = vectors) _gl.Uniform4fv(location, vectors.Length, (float*)p);
    }

    /// <summary>+0xA0 SetViewport: the rect on the bound target (WindowY for the window) and MinZ / MaxZ as GL's depth
    /// range.</summary>
    public void SetViewport(in EnbDX8Viewport viewport)
    {
        _viewport = viewport;
        // Always sent: what the four numbers mean to GL goes by the target (EnbGlApi.DrawScale), and other code sets it too.
        _gl.Viewport((int)viewport.X, ViewportY(viewport), (int)viewport.Width, (int)viewport.Height);
        if ((viewport.MinZ, viewport.MaxZ) == _depthRange) return;
        _depthRange = (viewport.MinZ, viewport.MaxZ);
        _gl.DepthRange(viewport.MinZ, viewport.MaxZ);
    }
    private int ViewportY(in EnbDX8Viewport viewport) => Offscreen ? (int)viewport.Y : WindowY((int)viewport.Y, (int)viewport.Height);
    private EnbDX8Viewport? _viewport;
    // The depth range GL has: its default at first.
    private (float Near, float Far) _depthRange = (0f, 1f);

    // A pixel whose centre lies on an edge belongs to the rect right of a left edge or below a top edge. A driver that draws the
    // window's rows bottom first (ANGLE does) decides that the other way up, so the window's y goes 1/256 of a pixel (the step
    // of the rasterizer) less far down than the half: the centre then lies inside the top edge and outside the bottom one.
    private const float WindowHalfPixelY = 1f - 2f / 256f;

    /// <summary>The programs' uClip for the bound target and viewport.</summary>
    public Vector4 ClipVector => new(_viewport is { Width: > 0 } w ? 1f / w.Width : 0f,
        _viewport is { Height: > 0 } h ? (Offscreen ? 1f : WindowHalfPixelY) / h.Height : 0f, Offscreen ? -1f : 1f, 0f);

    /// <summary>GL's clip position of a D3D8 one, as EnbOpenGlDX8Program.ClipGlsl computes it from uClip.</summary>
    public static Vector4 ClipPosition(Vector4 p, Vector4 clip)
        => new(p.X + p.W * clip.X, (p.Y - p.W * clip.Y) * clip.Z, 2f * p.Z - p.W, p.W);

    /// <summary>Next's own (EnbNextScenePicture): colours above 1 stay as they are, as far as a half float goes. False: they end at 1, as in D3D8.</summary>
    internal bool HighRange;
    private const float BrighterThanWhite = 65000f;

    /// <summary>Next's own (EnbNextScenePicture): the anisotropy of the textures of the world, 0 none.</summary>
    internal int SceneAnisotropy;

    // What is not blended and has smaller levels that are used and smoothed.
    private bool IsSharpened(uint min, uint mip, int levels) => SceneAnisotropy > 1 && levels > 1 && mip != 0 && min > 1 && _renderStates[0x1B] == 0;

    /// <summary>The programs' uPixel from the render states: ALPHATESTENABLE (0xF), ALPHAFUNC (0x19), ALPHAREF (0x18); FOGENABLE
    /// (0x1C), FOGCOLOR (0x22); TEXTUREFACTOR (0x3C); FOGVERTEXMODE (0x8C), FOGSTART (0x24), FOGEND (0x25). FOGTABLEMODE (0x23)
    /// stays 0 in retail (00921880) and RANGEFOGENABLE (0x30) follows the caps, which have it as a card does; its only
    /// vertex mode is 3, linear: the exponential modes have no mapping.</summary>
    public void PixelState(Span<Vector4> vectors)
    {
        uint Rs(int state) => _renderStates[state];
        vectors[0] = new(Rs(0xF) != 0 ? Rs(0x19) : 0f, Rs(0x18) & 0xFF, _vertexShader is null && TransformedVertices ? 1f : 0f, HighRange ? BrighterThanWhite : 0f);
        vectors[1] = EnbOpenGlDX8Lighting.FromD3DColor(Rs(0x22)) with { W = Rs(0x1C) != 0 ? 1f : 0f };
        vectors[2] = EnbOpenGlDX8Lighting.FromD3DColor(Rs(0x3C));
        vectors[3] = new(Rs(0x8C), BitConverter.UInt32BitsToSingle(Rs(0x24)), BitConverter.UInt32BitsToSingle(Rs(0x25)), 0f);
        vectors[4] = _viewport is { } v ? new(v.X, v.Y, v.Width, v.Height) : Vector4.One;
        vectors[5] = new(Rs(0x1D) != 0 ? 1f : 0f, Rs(0x30) != 0 ? 1f : 0f, 0f, 0f);
    }

    private void WritePixelState(int location)
    {
        if (location < 0) return;
        Span<Vector4> vectors = stackalloc Vector4[EnbOpenGlDX8Program.PixelStateVectors];
        PixelState(vectors);
        WriteVectors(EnbOpenGlSent.Uniform.Pixel, location, vectors);
    }

    /// <summary>The fog factor of a vertex (1: no fog; the pixel keeps it within 0 and 1) as the fixed-function program has it, from uPixel, the distance (along the
    /// view axis, or with RANGEFOGENABLE to the eye) and the specular colour's alpha.</summary>
    public static float FogFactor(ReadOnlySpan<Vector4> pixel, float depth, float specularAlpha)
    {
        var fog = pixel[3];
        if (fog.X != 3f) return specularAlpha;
        float range = fog.Z - fog.Y;
        return range == 0f ? 0f : (fog.Z - depth) / range;
    }

    /// <summary>What the programs do with a pixel after its stages and the specular sum, from uPixel: none when the alpha test
    /// drops it, else its colour with the fog.</summary>
    public static Vector4? FinishPixel(ReadOnlySpan<Vector4> pixel, Vector4 color, float fog)
    {
        float a = MathF.Floor(Math.Clamp(color.W, 0f, 1f) * 255f + 0.5f), reference = pixel[0].Y;
        bool passes = pixel[0].X switch
        {
            1f => false, 2f => a < reference, 3f => a == reference, 4f => a <= reference, 5f => a > reference, 6f => a != reference,
            7f => a >= reference, _ => true,
        };
        if (!passes) return null;
        return pixel[1].W != 0f ? Vector4.Lerp(pixel[1], color, Math.Clamp(fog, 0f, 1f)) with { W = color.W } : color;
    }

    private void WriteClip(int location)
    {
        var clip = ClipVector;
        WriteVectors(EnbOpenGlSent.Uniform.Clip, location, new ReadOnlySpan<Vector4>(in clip));
    }

    /// <summary>Re-applies the GL side of the device state the wrapper set (the depth, blend and cull render states that
    /// were set, the viewport): other GL code that ran between the wrapper's draws (the Next layers at MainView's
    /// transitional point) leaves GL out of step with that state, and the wrapper's own state cache does not send a
    /// state again that it believes is set.</summary>
    public void ResyncGlState()
    {
        ForgetSent();
        foreach (uint state in GlMappedStates)
            if (state != 0x14 && (_renderStateSet[state] || state == 0x35 && (_renderStateSet[0x36] || _renderStateSet[0x37])
                || state == 0x38 && (_renderStateSet[0x39] || _renderStateSet[0x3A]))) SetRenderState(state, _renderStates[state]);
        if (!_renderStateSet[0x13] && _renderStateSet[0x14]) SetRenderState(0x14, _renderStates[0x14]);
        if (_viewport is not { } viewport) return;
        _depthRange = (float.NaN, float.NaN); // sent again whatever it is
        SetViewport(viewport);
    }
    /// <summary>The next draw sends everything.</summary>
    internal void ForgetSent() => _on.Sent.Forget();

    /// <summary>Something draws between the device's draws that does not know of it (a film): the program, the vertex array and the states are put back behind it.</summary>
    internal void DrawPlain(EnbGlApi gl, Action<EnbGlApi> draw)
    {
        gl.GetIntegerv(0x8B8D, out int program);
        gl.GetIntegerv(0x85B5, out int array);
        try { draw(gl); }
        finally
        {
            gl.UseProgram(program);
            gl.BindVertexArray(array);
            ResyncGlState();
        }
    }
    private static readonly uint[] GlMappedStates = [0x7, 0x17, 0xE, 0x2F, 0x1B, 0x13, 0x14, 0x16, 0x34, 0x35, 0x38, 0x3B, 0xA8];
    private readonly bool[] _renderStateSet = new bool[256];

    /// <summary>The bound depth-stencil with a reference for the caller, or none (D3DERR_NOTFOUND): before any SetRenderTarget
    /// the GL default framebuffer's, reported as D24S8 (0x4B).</summary>
    public IEnbDX8Surface? GetDepthStencilSurface()
    {
        var bound = _renderTarget is null ? _depthStencil : _boundDepthStencil;
        bound?.AddRef();
        return bound;
    }
    private IEnbDX8Surface? _boundDepthStencil;
    private readonly DepthStencilSurface _depthStencil = new();
    /// <summary>+0x6C CreateImageSurface: a system-memory surface of the format's bytes (<see cref="EnbDX8ImageSurface"/>);
    /// none (D3DERR_INVALIDCALL) for a side of 0 or a format without one.</summary>
    public IEnbDX8Surface? CreateImageSurface(int width, int height, uint format)
        => EnbDX8ImageSurface.TryMake(width, height, format);
    /// <summary>+0x70 CopyRects with D3D8 semantics: from the back buffer or a texture target the framebuffer is read
    /// (CopyTarget), between other surfaces their bits are copied (<see cref="EnbDX8ImageSurface.CopyRects"/>).</summary>
    public int CopyRects(IEnbDX8Surface source, EnbD3DXRect rect, IEnbDX8Surface destination, int x, int y)
        => source is BackBufferSurface or EnbOpenGlDX8Texture.LevelSurface { Level: 0, Owner.Framebuffer: not 0 }
            ? CopyTarget(source, rect, destination, x, y) : EnbDX8ImageSurface.CopyRects(source, rect, destination, x, y);

    private const int GlReadFramebuffer = 0x8CA8, GlRgba = 0x1908;
    // So many bytes are read back at once.
    internal const int MostRead = 4 << 20;

    // A target's rect into a surface of its 32-bit format (any other: D3DERR_INVALIDCALL), the top row first; GL reads R, G, B, A
    // where D3D keeps B, G, R, A or X. The rect lies where SetViewport puts a viewport with the same numbers: the window's rows
    // through WindowY, a texture target's as they are. A supersampled scene has 2 x 2 samples a pixel; their mean is the pixel.
    private int CopyTarget(IEnbDX8Surface source, EnbD3DXRect rect, IEnbDX8Surface destination, int x, int y)
    {
        int width = rect.Right - rect.Left, height = rect.Bottom - rect.Top;
        uint format = source.GetDesc().Format;
        if (width <= 0 || height <= 0 || format is not (EnbOpenGlDX8Texture.A8R8G8B8 or EnbOpenGlDX8Texture.X8R8G8B8)
            || destination.GetDesc().Format != format) return EnbD3DX.InvalidCall;
        var texture = (source as EnbOpenGlDX8Texture.LevelSurface)?.Owner;
        var bits = destination.LockRect(new EnbD3DXRect(x, y, x + width, y + height), 0, out int pitch).Span;
        if (bits.IsEmpty) return EnbD3DX.InvalidCall;
        int drawn = _gl.DrawFramebuffer;
        int read = texture?.Framebuffer ?? (Offscreen ? _backBufferFramebuffer : drawn);
        int scale = read == drawn ? _gl.DrawScale : 1;
        _gl.BindFramebuffer(GlReadFramebuffer, read);
        int rowBytes = width * 4 * scale;
        int lowest = WindowY(rect.Top, height);
        // Many rows at a time: for each reading ANGLE makes a copy on the card and waits until it is there.
        int most = Math.Clamp(MostRead / (rowBytes * scale), 1, height);
        byte[] kept = System.Buffers.ArrayPool<byte>.Shared.Rent(most * rowBytes * scale);
        for (int row = 0; row < height; row++)
        {
            int band = row / most * most, rows = Math.Min(most, height - band); // the rows that were read together, from the upper one on
            if (row == band)
            {
                int glRow = texture is null ? lowest + height - band - rows : rect.Top + band;
                fixed (byte* p = kept)
                    _gl.ReadPixels(rect.Left * scale, glRow * scale, width * scale, rows * scale, GlRgba, EnbGlConstants.GL_UNSIGNED_BYTE, p);
            }

            int from = texture is null ? band + rows - 1 - row : row - band; // the lowest one of a window comes first
            var samples = kept.AsSpan(from * scale * rowBytes, scale * rowBytes);
            var to = bits.Slice(row * pitch, width * 4);
            for (int i = 0; i < width; i++)
            {
                int at = i * 4 * scale;
                for (int c = 0; c < 3; c++)
                    to[i * 4 + 2 - c] = scale == 1 ? samples[at + c]
                        : (byte)((samples[at + c] + samples[at + 4 + c] + samples[rowBytes + at + c] + samples[rowBytes + at + 4 + c] + 2) >> 2);
                to[i * 4 + 3] = format == EnbOpenGlDX8Texture.A8R8G8B8 ? samples[at + 3] : (byte)0xFF; // only a texture has alpha, unscaled
            }
        }
        System.Buffers.ArrayPool<byte>.Shared.Return(kept);
        _gl.BindFramebuffer(GlReadFramebuffer, drawn);
        destination.UnlockRect();
        return 0;
    }
    // The device holds the first reference, so a Release never frees it.
    internal sealed class DepthStencilSurface : IEnbDX8Surface
    {
        internal int References { get; private set; } = 1;
        public EnbDX8SurfaceDesc GetDesc() => new() { Format = 0x4B };
        public void AddRef() => References++;
        public void Release() => References--;
        /// <summary>D3D8 refuses to lock a D24S8 surface: no bits.</summary>
        public Memory<byte> LockRect(EnbD3DXRect? rect, uint flags, out int pitch) { pitch = 0; return default; }
        public void UnlockRect() { }
    }

    /// <summary>+0x90 Clear over the whole viewport and no further, whatever the write masks are (GL's clear obeys them, so they
    /// are opened for it and set back). D3D8 refuses the whole call when it names depth or stencil and none is
    /// bound.</summary>
    public void Clear(uint flags, uint color, float z, uint stencil)
    {
        if ((flags & (ClearZBuffer | ClearStencil)) != 0 && _renderTarget is not null && _boundDepthStencil is null) return;
        int bits = 0;
        if ((flags & ClearTarget) != 0)
        {
            _gl.ClearColor(((color >> 16) & 0xFF) / 255f, ((color >> 8) & 0xFF) / 255f, (color & 0xFF) / 255f, (color >> 24) / 255f);
            bits |= EnbGlConstants.GL_COLOR_BUFFER_BIT;
        }
        if ((flags & ClearZBuffer) != 0) { _gl.ClearDepth(z); bits |= EnbGlConstants.GL_DEPTH_BUFFER_BIT; }
        if ((flags & ClearStencil) != 0) { _gl.ClearStencil((int)stencil); bits |= GlStencilBufferBit; }
        if (bits == 0) return;
        bool openColor = (flags & ClearTarget) != 0 && _renderStates[0xA8] != 0xF, openDepth = (flags & ClearZBuffer) != 0 && _renderStates[0xE] == 0,
            openStencil = (flags & ClearStencil) != 0 && _renderStates[0x3B] != 0xFFFFFFFF;
        if (openColor) SendColorMask(0xF);
        if (openDepth) _gl.DepthMask(1);
        if (openStencil) _gl.StencilMask(0xFFFFFFFF);
        var part = PartialViewport();
        IsWindowCleared |= part is null && _renderTarget is null && (flags & ClearTarget) != 0;
        if (part is { } p)
        {
            _gl.Enable(GlScissorTest);
            _gl.Scissor((int)p.X, ViewportY(p), (int)p.Width, (int)p.Height);
        }
        _gl.Clear(bits);
        if (part is not null) _gl.Disable(GlScissorTest);
        if (openColor) SendColorMask(_renderStates[0xA8]);
        if (openDepth) _gl.DepthMask(0);
        if (openStencil) _gl.StencilMask(_renderStates[0x3B]);
    }

    private const int GlScissorTest = 0x0C11;

    /// <summary>The colours of the whole window were cleared since the last picture: nothing of that one is seen in this one.</summary>
    internal bool IsWindowCleared { get; private set; }

    // The viewport when it is not known to be the whole target.
    private EnbDX8Viewport? PartialViewport()
    {
        if (_viewport is not { } v) return null;
        var (width, height) = _renderTarget is EnbOpenGlDX8Texture.LevelSurface level ? (level.Owner.Width, level.Owner.Height) : (_backBufferWidth, _backBufferHeight);
        return v.X == 0 && v.Y == 0 && v.Width == width && v.Height == height ? null : v;
    }

    public void BeginScene() { }
    public void EndScene() { }
    /// <summary>+0x3C Present: D3D_OK (a GL context is not lost the D3D8 way). Nothing is done here: the frame goes to the window when the host
    /// swaps (SdlGameWindow.Swap), after the layers that still draw behind WW3DEndRender(1). D3D8's Present does not wait for the
    /// picture to be drawn, but blocks while too many frames are queued; here the frame queue does that (EnbOpenGlFrameQueue, two
    /// frames), before the application draws the next frame. The swap itself limits nothing.</summary>
    public int Present()
    {
        if (_next is not null) return DeviceLost;
        ForgetSent(); // nothing is kept from one picture to the next
        Shown?.Invoke();
        IsWindowCleared = false;
        return Lost?.Invoke() == true ? DeviceLost : 0;
    }

    /// <summary>The host of the ported client: the picture is complete, and goes to the window here, as with D3D8. None: it goes there behind the whole frame.</summary>
    public Action? Shown { get; set; }
    private const int DeviceLost = unchecked((int)0x88760868), DeviceNotReset = unchecked((int)0x88760869);
    /// <summary>+0x0C: D3DERR_DEVICELOST while the host has no device, D3DERR_DEVICENOTRESET as soon as it has given another one
    /// (<see cref="Renew"/>), D3D_OK after the Reset that retail answers that with.</summary>
    public int TestCooperativeLevel() => _next is not null ? DeviceNotReset : Lost?.Invoke() == true ? DeviceLost : 0;
    /// <summary>The host's: is the graphics device gone? None: it is never asked.</summary>
    public Func<bool>? Lost { get; set; }
    /// <summary>The program that this adapter draws with, when it is its own.</summary>
    internal EnbOpenGlDX8Program? OwnProgram { get; init; }
    /// <summary>What has a GL side now.</summary>
    internal int GlObjects => _on.Count;
    private EnbGlApi? _next;

    /// <summary>There is another context in place of the one that this device was made on (a lost device, another card), and it is
    /// bound. From here to the next Reset nothing is given to GL; the Reset makes everything there again, with its contents.</summary>
    internal void Renew(EnbGlApi gl)
    {
        _next = gl;
        _on.Leave(gl);
    }

    // The states stay as they are, as at a Reset for another size, and are sent again: the new context has GL's own.
    private void MakeAgain(EnbGlApi gl)
    {
        _anisotropic = EnbOpenGlAnisotropy.SupportsAnisotropicFiltering(gl.ContextInfo.Extensions);
        if (OwnProgram is { } own)
        {
            own.Link(gl);
            _fixedProgram = own.Program;
            (_worldLocation, _viewLocation, _projectionLocation) = (own.WorldLocation, own.ViewLocation, own.ProjectionLocation);
            (_lightingLocation, _lightsLocation, _stagesLocation) = (own.LightingLocation, own.LightsLocation, own.StagesLocation);
            (_texTransformLocation, _texGenLocation, _texGenStateLocation) = (own.TexTransformLocation, own.TexGenLocation, own.TexGenStateLocation);
            (_clipLocation, _pixelLocation) = (own.ClipLocation, own.PixelLocation);
        }
        for (int i = 0; i < _vertexShaderCount; i++) _vertexShaders[i].Shader?.Link(gl);
        _on.MakeAgain();
        _next = null;
        _backBufferFramebuffer = gl.DrawFramebuffer;
        if (_renderTarget is not null) SetRenderTarget(_backBuffer, _depthStencil); // as D3D8 has them after a Reset
        UseProgram(_vertexShader?.Program ?? _fixedProgram);
        ResyncGlState();
        if (_renderStateSet[0x1A]) SetRenderState(0x1A, _renderStates[0x1A]);
    }
    /// <summary>+0x14 ResourceManagerDiscardBytes: D3D_OK. This adapter keeps no managed pool apart from the GL objects
    /// (a managed resource's GL copy is its only copy), so there is nothing to evict and reload.</summary>
    public int ResourceManagerDiscardBytes(uint bytes) => 0;

    /// <summary>+0x74 UpdateTexture with D3D8 semantics: a D3DPOOL_SYSTEMMEM (2) source and a D3DPOOL_DEFAULT (0)
    /// destination of this adapter, both 2D or both cube textures, of the same format, size and level count, have every level
    /// (of every face) copied and uploaded; D3DERR_INVALIDCALL (0x8876086C) otherwise, nothing copied.</summary>
    public int UpdateTexture(IEnbDX8BaseTexture source, IEnbDX8BaseTexture destination)
    {
        if (source is EnbOpenGlDX8CubeTexture from && destination is EnbOpenGlDX8CubeTexture to)
        {
            if (from.Pool != 2 || to.Pool != 0 || from.Format != to.Format || from.Edge != to.Edge || from.LevelCount != to.LevelCount)
                return EnbD3DX.InvalidCall;
            for (int face = 0; face < 6; face++)
                for (int level = 0; level < from.LevelCount; level++)
                {
                    from.Bytes(face, level).CopyTo(to.Bytes(face, level));
                    to.Upload(face, level);
                }
            return 0;
        }
        if (source is not EnbOpenGlDX8Texture s || destination is not EnbOpenGlDX8Texture d
            || s.Pool != 2 || d.Pool != 0 || s.Format != d.Format || s.Width != d.Width || s.Height != d.Height
            || s.LevelCount != d.LevelCount)
            return unchecked((int)0x8876086C);
        for (int level = 0; level < s.LevelCount; level++)
        {
            s.LockRect(level).CopyTo(d.LockRect(level));
            d.UnlockRect(level);
        }
        return 0;
    }
    /// <summary>What each of the 256 steps of a colour becomes in the last step before the picture is shown (EnbOpenGlBrightness, by the host); null when the ramp changes nothing, and then there is no such step. Any thread may read it.</summary>
    public byte[]? Brightness { get; private set; }
    /// <summary>+0x48 SetGammaRamp: the 16 bits of the ramp to the 8 of the picture. The three colours have the same one (00926E80).</summary>
    public void SetGammaRamp(uint flags, EnbDX8GammaRamp ramp)
    {
        var table = new byte[256];
        bool plain = true;
        for (int i = 0; i < 256; i++)
        {
            table[i] = (byte)((ramp.Red[i] + 128) / 257);
            plain &= Math.Abs(table[i] - i) <= 1; // at 1.0 the last step of the ramp is 254
        }

        Brightness = plain ? null : table;
    }
    /// <summary>Retail 00921C50 releases and recreates its dynamic buffers and textures itself; on another context (<see cref="Renew"/>) the adapter
    /// makes the GL side of everything again, as D3D8 does with its managed pool.</summary>
    public int Reset(in EnbDX8PresentParameters parameters)
    {
        SetBackBufferSize(parameters);
        if (_next is { } gl) MakeAgain(gl);
        return 0;
    }
    public int ValidateDevice() => 0;

    // The depth a step of ZBIAS moves a pixel towards the viewer, in GL's units, the smallest step of the bound depth buffer. D3D8
    // leaves the size to the device; 84 units of 24 bits are 0.000005 of the range, less than one unit of 16, where two are
    // the least that two rounded depths always show.
    private float ZBiasUnits => (_boundDepthStencil as EnbOpenGlDX8Texture.LevelSurface)?.Owner.Format is 0x46 or 0x50 ? 2f : 84f;
    private void SendZBias()
    {
        uint bias = _renderStates[0x2F];
        Toggle(0x8037, bias != 0);
        if (bias != 0) _gl.PolygonOffset(0f, -ZBiasUnits * bias);
    }

    // D3DSTENCILOP 1..8: KEEP, ZERO, REPLACE, INCRSAT, DECRSAT, INVERT, INCR and DECR (both wrapping).
    private static int GlStencilOp(uint op) => op switch
    {
        2 => 0, 3 => 0x1E01, 4 => 0x1E02, 5 => 0x1E03, 6 => 0x150A, 7 => 0x8507, 8 => 0x8508, _ => 0x1E00,
    };

    private const int GlDither = 0x0BD0;
    private void Toggle(int capability, bool on) { if (on) _gl.Enable(capability); else _gl.Disable(capability); }
    private void SendColorMask(uint channels) => _gl.ColorMask((channels & 1) != 0, (channels & 2) != 0, (channels & 4) != 0, (channels & 8) != 0);

    /// <summary>D3D render states. To GL go depth (ZENABLE, whose FALSE also stops the writes, as GL's depth test does; ZFUNC,
    /// ZWRITEENABLE, ZBIAS as a polygon offset), blend, cull, the stencil states and COLORWRITEENABLE; the alpha test, fog,
    /// texture factor (PixelState) and lighting states stay in the device state the programs read.</summary>
    public void SetRenderState(uint state, uint value)
    {
        if (state is 0x1D or >= 0x89 and <= 0x94) _on.Sent.Lighting = false; // LightingState reads them
        _renderStates[state] = value;
        _renderStateSet[state] = true;
        switch (state)
        {
            case 0x7: Toggle(0x0B71, value != 0); break;
            case 0x2F: SendZBias(); break;
            case 0x34: Toggle(0x0B90, value != 0); break;
            case 0x35 or 0x36 or 0x37: _gl.StencilOp(GlStencilOp(_renderStates[0x35]), GlStencilOp(_renderStates[0x36]), GlStencilOp(_renderStates[0x37])); break;
            case 0x38 or 0x39 or 0x3A: _gl.StencilFunc(GlNever + (int)_renderStates[0x38] - 1, (int)_renderStates[0x39], _renderStates[0x3A]); break;
            case 0x3B: _gl.StencilMask(value); break;
            case 0xA8: SendColorMask(value); break;
            case 0x17: _gl.DepthFunc(GlNever + (int)value - 1); break;
            case 0xE: _gl.DepthMask(value != 0 ? 1 : 0); break;
            case 0x1A: if (value != 0) _gl.Enable(GlDither); else _gl.Disable(GlDither); break; // GL starts with it on
            case 0x1B: if (value != 0) _gl.Enable(GlBlend); else _gl.Disable(GlBlend); break;
            case 0x13 or 0x14: SendBlendFunc(); break;
            case 0x16:
                if (value == 1) { _gl.Disable(GlCullFace); break; }
                _gl.Enable(GlCullFace);
                _gl.CullFace(value == 2 ? EnbGlConstants.GL_BACK : GlFront);
                break;
        }
    }

    /// <summary>The value of a D3D render state as last set (D3D device state).</summary>
    public uint RenderState(uint state) => _renderStates[state];

    /// <summary>+0xCC GetRenderState: the value SetRenderState last stored, D3D's default before any.</summary>
    public uint GetRenderState(uint state) => _renderStates[state];

    /// <summary>Texture stage states are D3D device state the draw program reads (GL has no texture stages).</summary>
    public void SetTextureStageState(int stage, uint type, uint value) => _stageStates[stage * 32 + (int)type] = value;

    /// <summary>The value of a texture stage state as last set.</summary>
    public uint TextureStageState(int stage, uint type) => _stageStates[stage * 32 + (int)type];

    // SRCBLEND BOTHSRCALPHA (12) and BOTHINVSRCALPHA (13) name both factors. A value D3DBLEND does not have, or one of the two as
    // the destination, reaches no device: the factors GL has stay.
    private void SendBlendFunc()
    {
        uint source = _renderStates[0x13], destination = _renderStates[0x14];
        if (source == 12) (source, destination) = (5, 6);
        else if (source == 13) (source, destination) = (6, 5);
        if (source is >= 1 and <= 11 && destination is >= 1 and <= 11) _gl.BlendFunc(GlBlendFactor(source), GlBlendFactor(destination));
    }

    // D3DBLEND 1..11: ZERO, ONE, then GL's own order from SRC_COLOR to SRC_ALPHA_SATURATE.
    private static int GlBlendFactor(uint blend) => blend <= 2 ? (int)blend - 1 : 0x0300 + (int)blend - 3;
    /// <summary>IDirect3DDevice8::SetTexture: the stage's 2D or cube texture is device state, with a reference as D3D8 holds one;
    /// the draw binds it. A texture of another device is refused: nothing.</summary>
    public void SetTexture(int stage, IEnbDX8BaseTexture? texture)
    {
        if (texture is not (null or EnbOpenGlDX8Texture or EnbOpenGlDX8CubeTexture)) return;
        texture?.AddRef();
        _textures[stage]?.Release();
        _textures[stage] = texture;
    }

    /// <summary>The texture SetTexture gave the stage.</summary>
    public IEnbDX8BaseTexture? StageTexture(int stage) => _textures[stage];

    private const int GlTexture2D = 0x0DE1, GlTexture0 = 0x84C0, GlMagFilter = 0x2800, GlMinFilter = 0x2801, GlWrapS = 0x2802,
        GlWrapT = 0x2803, GlMaxLevel = 0x813D, GlMaxAnisotropy = 0x84FE, GlNearest = 0x2600, GlLinear = 0x2601;

    // Each program stage's texture on its unit (a cube one on unit ProgramStages + stage: GL refuses a 2D and a cube
    // sampler on one unit) with the stage's sampler states (MAG 16, MIN 17, MIP 18, ADDRESSU 13,
    // ADDRESSV 14, MAXANISOTROPY 21), then the stages' combiner states for the program.
    private void BindTextures(int stagesLocation, int bumpLocation)
    {
        Span<Vector4> stages = stackalloc Vector4[ProgramStages * 2];
        for (int s = 0; s < ProgramStages; s++)
        {
            uint St(int type) => _stageStates[s * 32 + type];
            var texture = _textures[s];
            // The bound target itself cannot be read (UnbindTextures); D3D8 leaves open what such a stage reads.
            if (texture is not null && _renderTarget is EnbOpenGlDX8Texture.LevelSurface { Owner: var drawn } && ReferenceEquals(texture, drawn)) texture = null;
            stages[s * 2] = StageOps(s);
            stages[s * 2 + 1] = new Vector4(St(5), St(6), St(11) & 0xFFFF, texture is null ? 0f : texture is EnbOpenGlDX8CubeTexture ? 2f : 1f);
            if (texture is null) continue;
            var cube = texture as EnbOpenGlDX8CubeTexture;
            int target = cube is null ? GlTexture2D : EnbOpenGlDX8CubeTexture.GlTextureCubeMap;
            int unit = cube is null ? s : ProgramStages + s;
            _on.Sent.BindTexture(_gl, unit, target, cube?.Name ?? ((EnbOpenGlDX8Texture)texture).Name);
            bool sharpened = IsSharpened(St(17), St(18), texture.GetLevelCount());
            int mag = St(16) == 1 ? GlNearest : GlLinear, min = MinFilter(St(17), sharpened ? 2 : St(18)), wrapS = Address(St(13)), wrapT = Address(St(14));
            // MAXANISOTROPY counts only with the ANISOTROPIC minification filter, and GL keeps it in the texture.
            uint anisotropy = !_anisotropic ? 0 : sharpened ? (uint)SceneAnisotropy : St(17) == 3 ? Math.Clamp(St(21), 1u, 255u) : 1u;
            ulong sampled = (ulong)(ushort)min << 48 | (ulong)(ushort)wrapS << 32 | (ulong)(ushort)wrapT << 16 | (ulong)(byte)mag << 8 | (byte)anisotropy;
            if (sampled == (cube?.Sampled ?? ((EnbOpenGlDX8Texture)texture).Sampled)) continue;
            if (cube is not null) cube.Sampled = sampled; else ((EnbOpenGlDX8Texture)texture).Sampled = sampled;
            _on.Sent.Activate(_gl, unit);
            _gl.TexParameteri(target, GlMagFilter, mag);
            _gl.TexParameteri(target, GlMinFilter, min);
            _gl.TexParameteri(target, GlWrapS, wrapS);
            _gl.TexParameteri(target, GlWrapT, wrapT);
            _gl.TexParameteri(target, GlMaxLevel, texture.GetLevelCount() - 1);
            if (_anisotropic) _gl.TexParameterf(target, GlMaxAnisotropy, anisotropy);
        }
        WriteVectors(EnbOpenGlSent.Uniform.Stages, stagesLocation, stages);
        if (bumpLocation < 0 || stages[0].X is not (22f or 23f)) return;
        // BUMPENVMAT00, 01, 10, 11 (7 to 10), BUMPENVLSCALE (22), BUMPENVLOFFSET (23) of stage 0.
        float Of(int type) => BitConverter.UInt32BitsToSingle(_stageStates[type]);
        Span<Vector4> bump = [new(Of(7), Of(8), Of(9), Of(10)), new(Of(22), Of(23), 0f, 0f)];
        WriteVectors(EnbOpenGlSent.Uniform.Bump, bumpLocation, bump);
    }

    /// <summary>The colour op with its arguments and the alpha op of a stage as the program gets them, after what Windows' own d3d8.dll does on a card (measured). A stage whose colour op reads
    /// TEXTURE where none is set is off, and so are all behind it: what came in goes out. It goes by the arguments the op uses; the ops that blend by the texture's alpha do not count by themselves,
    /// and what else reads such a texture (they, or the alpha op) finds the alpha 1. ALPHAOP DISABLE leaves CURRENT, but at stage 0 it is 1 when the colour op has no use for the vertex's
    /// colour.</summary>
    public Vector4 StageOps(int stage)
    {
        uint colour = _stageStates[stage * 32 + 1], first = _stageStates[stage * 32 + 2], second = _stageStates[stage * 32 + 3], alpha = _stageStates[stage * 32 + 4];
        const uint Disable = 1, ModulateAlphaAddColor = 18, SelectFirst = 2, SelectSecond = 3, BlendDiffuseAlpha = 12, BlendCurrentAlpha = 16, Premodulate = 17, Texture = 2;
        // From MODULATEALPHA_ADDCOLOR on they are for the colour alone; an alpha op of them does nothing.
        if (alpha is >= ModulateAlphaAddColor and < EnbOpenGlDX8Program.AlphaOne) alpha = Disable;
        if (colour != Disable)
        {
            // D3DTA_SELECTMASK; DIFFUSE and CURRENT are 0 and 1.
            uint a = colour == SelectSecond ? uint.MaxValue : first & 0xF, b = colour is SelectFirst or Premodulate ? uint.MaxValue : second & 0xF;
            if (colour is 22 or 23) { } // the two of BUMPENVMAP have their own way without one
            else if (_textures[stage] is null && (a == Texture || b == Texture)) colour = Disable;
            else if (stage == 0 && alpha == Disable && a > 1 && b > 1 && colour is not (BlendDiffuseAlpha or BlendCurrentAlpha)) alpha = EnbOpenGlDX8Program.AlphaOne;
        }
        return new(colour, first, second, alpha);
    }

    /// <summary>The program's uTexGen for a stage: (TEXCOORDINDEX (11) low word, its high word / 0x10000,
    /// TEXTURETRANSFORMFLAGS (24), 0).</summary>
    public Vector4 TexGen(int stage)
    {
        uint index = _stageStates[stage * 32 + 11];
        return new Vector4(index & 0xFFFF, index >> 16, _stageStates[stage * 32 + 24], 0f);
    }

    // The program stages' texture transforms, coordinate sources and flags, and NORMALIZENORMALS (0x8F) / LOCALVIEWER
    // (0x8E) for the generated coordinates.
    private void WriteTexGen()
    {
        if (_texTransformLocation >= 0)
        {
            var transforms = _textureTransforms.AsSpan(0, ProgramStages);
            if (!_on.Sent.Has(EnbOpenGlSent.Uniform.TexTransform, MemoryMarshal.Cast<Matrix4x4, Vector4>(transforms)))
                fixed (Matrix4x4* p = transforms) _gl.UniformMatrix4fv(_texTransformLocation, ProgramStages, false, p);
        }
        if (_texGenLocation >= 0)
        {
            Span<Vector4> gens = stackalloc Vector4[ProgramStages];
            for (int s = 0; s < ProgramStages; s++) gens[s] = TexGen(s);
            WriteVectors(EnbOpenGlSent.Uniform.TexGen, _texGenLocation, gens);
        }
        if (_texGenStateLocation >= 0)
        {
            var state = new Vector4(_renderStates[0x8F] != 0 ? 1f : 0f, _renderStates[0x8E] != 0 ? 1f : 0f, 0f, 0f);
            WriteVectors(EnbOpenGlSent.Uniform.TexGenState, _texGenStateLocation, new ReadOnlySpan<Vector4>(in state));
        }
    }

    /// <summary>The texture coordinate the program samples a stage at, after the projective divide: D3D8's fixed-function
    /// rule for one vertex given its first two UV sets and its camera-space position and normal (the normal as the program has it:
    /// normalized when NORMALIZENORMALS is set), with this device's TEXCOORDINDEX, TEXTURETRANSFORMFLAGS, D3DTS_TEXTUREn and
    /// LOCALVIEWER. EnbOpenGlDX8Program's ffStageCoord is the same math in GLSL.</summary>
    public Vector2 StageTexCoord(int stage, Vector2 uv0, Vector2 uv1, Vector3 cameraPosition, Vector3 cameraNormal)
        => StageTexCoord(TexGen(stage), _textureTransforms[stage], _renderStates[0x8E] != 0, uv0, uv1, cameraPosition, cameraNormal);

    /// <summary>StageTexCoord over explicit state: texGen as TexGen gives it, the stage's D3D matrix (row vectors).</summary>
    public static Vector2 StageTexCoord(Vector4 texGen, in Matrix4x4 transform, bool localViewer, Vector2 uv0, Vector2 uv1,
        Vector3 cameraPosition, Vector3 cameraNormal)
    {
        Vector4 c = texGen.Y switch
        {
            1f => new Vector4(cameraNormal, 1f),
            2f => new Vector4(cameraPosition, 1f),
            3f => new Vector4(Reflect(localViewer ? Vector3.Normalize(cameraPosition) : Vector3.UnitZ, cameraNormal), 1f),
            _ => new Vector4(texGen.X == 1f ? uv1 : uv0, 1f, 0f),
        };
        float count = texGen.Z % 256f;
        if (count == 0f) return new Vector2(c.X, c.Y);
        var t = Vector4.Transform(c, transform);
        var uv = count == 1f ? new Vector2(t.X, 0f) : new Vector2(t.X, t.Y);
        float q = texGen.Z < 256f ? 1f : count switch { 4f => t.W, 3f => t.Z, 2f => t.Y, _ => t.X };
        return uv / q;
    }

    // GLSL reflect(i, n) = i - 2 dot(n, i) n: with i the eye-to-vertex direction, D3D8's 2 (E.N) N - E for E = -i.
    private static Vector3 Reflect(Vector3 i, Vector3 n) => i - 2f * Vector3.Dot(n, i) * n;

    // D3DTEXF: 1 POINT, 2 LINEAR, 3 ANISOTROPIC; the mip filter 0 NONE, 1 POINT, 2 LINEAR.
    private static int MinFilter(uint min, uint mip)
    {
        bool linear = min != 1;
        return mip switch
        {
            0 => linear ? GlLinear : GlNearest,
            1 => linear ? 0x2701 : 0x2700,
            _ => linear ? 0x2703 : 0x2702,
        };
    }

    // D3DTADDRESS: 1 WRAP, 2 MIRROR, 3 CLAMP.
    private static int Address(uint mode) => mode switch { 2 => 0x8370, 3 => 0x812F, _ => 0x2901 };
    /// <summary>D3DTOP bits (1 &lt;&lt; (op - 1)) of the ops EnbOpenGlDX8Program's ffOp implements: DISABLE, SELECTARG1,
    /// SELECTARG2, MODULATE, MODULATE2X, MODULATE4X, ADD, ADDSIGNED, ADDSIGNED2X, SUBTRACT, ADDSMOOTH, the five that blend by an alpha and the four MODULATE ... ADD ones (18 to 21) and the two of BUMPENVMAP
    /// (at stage 0, over the format V8U8). Not PREMODULATE, which the card of the reference has not either, DOTPRODUCT3, MULTIPLYADD and LERP.</summary>
    public const uint ProgramTextureOps = 1u << 0 | 1u << 1 | 1u << 2 | 1u << 3 | 1u << 4 | 1u << 5 | 1u << 6 | 1u << 7 | 1u << 8 | 1u << 9 | 1u << 10
        | 1u << 11 | 1u << 12 | 1u << 13 | 1u << 14 | 1u << 15 | 1u << 17 | 1u << 18 | 1u << 19 | 1u << 20 | 1u << 21 | 1u << 22;

    /// <summary>IDirect3DDevice8::GetDeviceCaps (+0x1C): the D3DCAPS8 of what this adapter implements, every other field
    /// 0. MaxTextureWidth / Height: GL_MAX_TEXTURE_SIZE. MaxSimultaneousTextures: the stages the program combines
    /// (ProgramStages). DevCaps: HWTRANSFORMANDLIGHT (0x10000), since the program transforms and lights on the GPU.
    /// TextureFilterCaps: MINF / MAGF POINT and LINEAR and MIPF POINT and LINEAR (BindTextures maps them), plus MINF / MAGF
    /// ANISOTROPIC only when the context has anisotropic filtering (BindTextures sets the GL anisotropy). TextureOpCaps:
    /// ProgramTextureOps. TextureCaps (+0x3C): MIPMAP (0x4000), CUBEMAP (0x800) and MIPCUBEMAP (0x10000), since
    /// EnbOpenGlDX8Texture and EnbOpenGlDX8CubeTexture keep a level chain; not POW2 (0x2), CUBEMAP_POW2 (0x20000) nor
    /// SQUAREONLY (0x20), as GL textures take any size; no VOLUMEMAP / MIPVOLUMEMAP, as the adapter makes none. MaxVolumeExtent (+0x60): 0, no volume textures. MaxTextureAspectRatio
    /// (+0x68): GL_MAX_TEXTURE_SIZE, GL setting no aspect limit below the size limit.</summary>
    /// <summary>RasterCaps (+0x24): D3DPRASTERCAPS_ZBIAS, which retail asks for (caps +0x11C) before it raises geometry itself.</summary>
    public const uint ZBiasRasterCaps = 0x4000;
    /// <summary>D3DPRASTERCAPS_FOGRANGE: with it retail sets RANGEFOGENABLE (00921880), and the fog goes by the distance.</summary>
    public const uint FogRangeRasterCaps = 0x10000;
    /// <summary>D3DPTEXTURECAPS_MIPMAP.</summary>
    public const uint MipMapTextureCaps = 0x4000;
    /// <summary>D3DPTEXTURECAPS_CUBEMAP and D3DPTEXTURECAPS_MIPCUBEMAP.</summary>
    public const uint CubeTextureCaps = 0x800 | 0x10000;

    /// <summary>IDirect3DDevice8::GetDirect3D (+0x18): the IDirect3D8 semantics over the same GL context, one object with a
    /// reference more for each caller (EnbOpenGlD3D8 holds no state of its own, so it answers as the object the device came
    /// from).</summary>
    public IEnbD3D8 GetDirect3D()
    {
        _direct3D ??= new EnbOpenGlD3D8(_gl, this);
        _direct3D.AddRef();
        return _direct3D;
    }
    private EnbOpenGlD3D8? _direct3D;

    /// <summary>IDirect3DDevice8::GetDisplayMode (+0x20): the window's format, X8R8G8B8 (EnbOpenGlD3D8.DisplayFormat).</summary>
    public uint GetDisplayModeFormat() => EnbOpenGlD3D8.DisplayFormat;

    public EnbD3DCaps8 GetDeviceCaps()
    {
        _gl.GetIntegerv(0x0D33, out int maxTextureSize); // GL_MAX_TEXTURE_SIZE
        uint filters = 0x100 | 0x200 | 0x10000 | 0x20000 | 0x1000000 | 0x2000000;
        if (EnbOpenGlAnisotropy.SupportsAnisotropicFiltering(_gl.ContextInfo.Extensions)) filters |= 0x400 | 0x4000000;
        return new EnbD3DCaps8
        {
            MaxTextureWidth = (uint)maxTextureSize,
            MaxTextureHeight = (uint)maxTextureSize,
            TextureCaps = MipMapTextureCaps | CubeTextureCaps,
            MaxVolumeExtent = 0,
            MaxTextureAspectRatio = (uint)maxTextureSize,
            MaxSimultaneousTextures = ProgramStages,
            DevCaps = 0x10000,
            RasterCaps = ZBiasRasterCaps | FogRangeRasterCaps,
            TextureFilterCaps = filters,
            TextureOpCaps = ProgramTextureOps,
        };
    }

    /// <summary>The D3DMATERIAL8 SetMaterial stored (device state the lighting reads).</summary>
    public EnbDX8Material Material { get; private set; }
    public void SetMaterial(in EnbDX8Material material)
    {
        Material = material;
        _on.Sent.Lighting = false;
    }
    /// <summary>D3DLIGHT8 per index, kept as device state; no GL call (lighting arrives with the light environment).</summary>
    public void SetLight(int index, in EnbDX8Light light)
    {
        _lights[index] = light;
        _on.Sent.Lighting = false;
    }
    /// <summary>The enable flag per index, kept as device state; no GL call.</summary>
    public void LightEnable(int index, bool enable)
    {
        _lightEnabled[index] = enable;
        _on.Sent.Lighting = false;
    }
}
