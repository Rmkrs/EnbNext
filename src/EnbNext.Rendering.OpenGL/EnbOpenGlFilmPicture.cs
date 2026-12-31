using System.Runtime.InteropServices;
using EnbNext.Assets;
using EnbNext.Rendering;

namespace EnbNext.Rendering.OpenGL;

/// <summary>One picture of a film on the device: a tile of the movie, or its subtitle.</summary>
public sealed class EnbOpenGlFilmPicture
{
    private const int GlTexture2D = 0x0DE1, GlTexture0 = 0x84C0, GlRgba = 0x1908, GlUnsignedByte = 0x1401;
    private const int GlTextureMagFilter = 0x2800, GlTextureMinFilter = 0x2801, GlTextureWrapS = 0x2802, GlTextureWrapT = 0x2803;
    private const int GlLinear = 0x2601, GlClampToEdge = 0x812F, GlUnpackAlignment = 0x0CF5, GlTriangleStrip = 0x0005;
    private const int GlBlend = 0x0BE2, GlDepthTest = 0x0B71, GlCullFace = 0x0B44;

    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void GlGenTexturesProc(int count, out int texture);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void GlDeleteTexturesProc(int count, ref int texture);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void GlActiveTextureProc(int textureUnit);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void GlBindTextureProc(int target, int texture);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void GlTexParameteriProc(int target, int parameterName, int value);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void GlPixelStoreiProc(int parameterName, int value);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void GlTexImage2DProc(int target, int level, int internalFormat, int width, int height, int border, int format, int type, IntPtr pixels);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void GlTexSubImage2DProc(int target, int level, int x, int y, int width, int height, int format, int type, IntPtr pixels);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void GlBlendFuncSeparateProc(int source, int destination, int sourceAlpha, int destinationAlpha);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void GlUniform1fProc(int location, float value);

    private GlGenTexturesProc? _genTextures;
    private GlDeleteTexturesProc? _deleteTextures;
    private GlActiveTextureProc? _activeTexture;
    private GlBindTextureProc? _bindTexture;
    private GlTexParameteriProc? _texParameteri;
    private GlPixelStoreiProc? _pixelStorei;
    private GlTexImage2DProc? _texImage2D;
    private GlTexSubImage2DProc? _texSubImage2D;
    private GlBlendFuncSeparateProc? _blendFuncSeparate;
    private GlUniform1fProc? _uniform1f;

    private int _program, _vertexBuffer, _vertexArray, _texture;
    private EnbOpenGlSharedProgram? _sharedProgram;
    private int _textureUniform = -1, _nativeRgbaUniform = -1, _opacityUniform = -1, _brightnessUniform = -1, _fillRUniform = -1, _fillGUniform = -1, _fillBUniform = -1;
    // The subtitle its texture holds, and the revision uploaded.
    private EnbTextureImage? _subtitle;
    private int _subtitleRevision;
    private byte[]? _uploadedVideo;
    // The texture size whose storage holds a tile written row by row from the movie's own picture.
    private (int Width, int Height) _videoRows;

    private static (string Vertex, string Fragment) ShaderSources(GlVersion version)
    {
        (string vertex, string fragment) = EnbOpenGlPictureSources.CreateShaderSources(version);
        string sample = fragment.Contains("texture2D(", StringComparison.Ordinal) ? "texture2D" : "texture";
        fragment = fragment.Replace("uniform sampler2D uTexture;", "uniform sampler2D uTexture; uniform float uOpacity; uniform float uBrightness; uniform float uFillR; uniform float uFillG; uniform float uFillB;")
            .Replace(".bgra;", ".bgra * vec4(vec3(uBrightness)*vec3(uFillR,uFillG,uFillB),uOpacity);")
            .Replace(sample + "(uTexture,vTexCoord).bgra", "readTexture(vTexCoord)")
            .Replace("void main()", "uniform int uNativeRgba; vec4 readTexture(vec2 uv){vec4 value=" + sample + "(uTexture,uv);return uNativeRgba!=0?value:value.bgra;} void main()");
        return (vertex, fragment);
    }

    public void Initialize(GlInterface gl)
    {
        ArgumentNullException.ThrowIfNull(gl);
        if (_program != 0) throw new InvalidOperationException("The film's picture is already initialized.");
        (string vertexSource, string fragmentSource) = ShaderSources(gl.ContextInfo.Version);
        var shared = EnbOpenGlSharedProgram.Find(gl, vertexSource, fragmentSource);
        int vertexShader = shared is null ? gl.CreateShader(GlConsts.GL_VERTEX_SHADER) : 0;
        int fragmentShader = shared is null ? gl.CreateShader(GlConsts.GL_FRAGMENT_SHADER) : 0;
        int program = 0;
        try
        {
            if (shared is not null) program = shared.Program;
            else
            {
                if (gl.CompileShaderAndGetError(vertexShader, vertexSource) is { } vertexError && !string.IsNullOrWhiteSpace(vertexError))
                    throw new InvalidOperationException($"Film vertex shader compilation failed: {vertexError}");
                if (gl.CompileShaderAndGetError(fragmentShader, fragmentSource) is { } fragmentError && !string.IsNullOrWhiteSpace(fragmentError))
                    throw new InvalidOperationException($"Film fragment shader compilation failed: {fragmentError}");
                program = gl.CreateProgram();
                gl.AttachShader(program, vertexShader);
                gl.AttachShader(program, fragmentShader);
                gl.BindAttribLocationString(program, 0, "aPosition");
                gl.BindAttribLocationString(program, 1, "aTexCoord");
                if (gl.LinkProgramAndGetError(program) is { } linkError && !string.IsNullOrWhiteSpace(linkError))
                    throw new InvalidOperationException($"Film program link failed: {linkError}");
            }
            _textureUniform = gl.GetUniformLocationString(program, "uTexture");
            _nativeRgbaUniform = gl.GetUniformLocationString(program, "uNativeRgba");
            _opacityUniform = gl.GetUniformLocationString(program, "uOpacity");
            _brightnessUniform = gl.GetUniformLocationString(program, "uBrightness");
            _fillRUniform = gl.GetUniformLocationString(program, "uFillR");
            _fillGUniform = gl.GetUniformLocationString(program, "uFillG");
            _fillBUniform = gl.GetUniformLocationString(program, "uFillB");
            if (_textureUniform < 0) throw new InvalidOperationException("Film program did not expose uTexture.");
            _uniform1f = Required<GlUniform1fProc>(gl, "glUniform1f");
            _blendFuncSeparate = Required<GlBlendFuncSeparateProc>(gl, "glBlendFuncSeparate");
            _genTextures = Required<GlGenTexturesProc>(gl, "glGenTextures");
            _deleteTextures = Required<GlDeleteTexturesProc>(gl, "glDeleteTextures");
            _activeTexture = Required<GlActiveTextureProc>(gl, "glActiveTexture");
            _bindTexture = Required<GlBindTextureProc>(gl, "glBindTexture");
            _texParameteri = Required<GlTexParameteriProc>(gl, "glTexParameteri");
            _pixelStorei = Required<GlPixelStoreiProc>(gl, "glPixelStorei");
            _texImage2D = Required<GlTexImage2DProc>(gl, "glTexImage2D");
            _texSubImage2D = Required<GlTexSubImage2DProc>(gl, "glTexSubImage2D");

            bool useVertexArray = gl.IsGenVertexArraysAvailable && gl.IsBindVertexArrayAvailable && gl.IsDeleteVertexArraysAvailable;
            if (EnbOpenGlVertexArrays.RequiresVertexArray(gl.ContextInfo.Version) && !useVertexArray)
                throw new NotSupportedException("The films require a VAO on this core profile, but the GL context did not expose VAO support.");
            if (useVertexArray) gl.BindVertexArray(_vertexArray = gl.GenVertexArray());
            _vertexBuffer = gl.GenBuffer();
            gl.BindBuffer(GlConsts.GL_ARRAY_BUFFER, _vertexBuffer);
            BindVertexLayout(gl);
            if (useVertexArray) gl.BindVertexArray(0);
            gl.BindBuffer(GlConsts.GL_ARRAY_BUFFER, 0);

            _sharedProgram = shared ?? EnbOpenGlSharedProgram.Add(gl, vertexSource, fragmentSource, program);
            _sharedProgram.Users++;
            _program = program;
            program = 0;
        }
        finally
        {
            if (vertexShader != 0) gl.DeleteShader(vertexShader);
            if (fragmentShader != 0) gl.DeleteShader(fragmentShader);
            if (program != 0 && shared is null) gl.DeleteProgram(program);
        }
    }

    /// <summary>Lets go of what is on the device; without GL the context is lost and has already retired it.</summary>
    public void Deinitialize(GlInterface? gl)
    {
        if (_texture != 0 && gl is not null) _deleteTextures?.Invoke(1, ref _texture);
        if (_vertexArray != 0 && gl?.IsDeleteVertexArraysAvailable == true) gl.DeleteVertexArray(_vertexArray);
        if (_vertexBuffer != 0) gl?.DeleteBuffer(_vertexBuffer);
        if (_sharedProgram?.Release(gl) == true) gl?.DeleteProgram(_program);
        _sharedProgram = null;
        _texture = _program = _vertexBuffer = _vertexArray = 0;
        _textureUniform = -1;
        _subtitle = null;
    }

    public unsafe void RenderVideoSubtitle(GlInterface gl, int framebuffer, int width, int height, EnbTextureImage subtitle, System.Numerics.Vector4 bounds)
    {
        Begin(gl, framebuffer, width, height, bounds, new(0, 0, 1, 1));
        if (_texture == 0 || !ReferenceEquals(_subtitle, subtitle) || _subtitleRevision != subtitle.Revision)
        {
            if (_texture == 0) _genTextures!(1, out _texture);
            _activeTexture!(GlTexture0); _bindTexture!(GlTexture2D, _texture);
            Filter();
            _pixelStorei!(GlUnpackAlignment, 1);
            fixed (EnbColor32* pixels = subtitle.MipLevels[0].PixelsWithoutKeeping().Span)
                _texImage2D!(GlTexture2D, 0, GlRgba, subtitle.Width, subtitle.Height, 0, GlRgba, GlUnsignedByte, (IntPtr)pixels);
            _subtitle = subtitle; _subtitleRevision = subtitle.Revision;
        }
        _activeTexture!(GlTexture0); _bindTexture!(GlTexture2D, _texture);
        gl.Enable(GlBlend);
        _blendFuncSeparate!(0x0302, 0x0303, 1, 0x0303);
        gl.DrawArrays(GlTriangleStrip, 0, 4); gl.Disable(GlBlend);
        End(gl);
    }

    /// <summary>The texture has no tile storage, so the next <see cref="RenderVideoRows"/> must upload.</summary>
    public bool VideoTextureMissing => _texture == 0 || _videoRows == default;

    /// <summary>Draws a tile of whole movie rows. The texture's storage is made once per size with zero padding;
    /// <paramref name="upload"/> writes the tile's rows straight from the movie picture (no padded copy).</summary>
    public unsafe void RenderVideoRows(GlInterface gl, int framebuffer, int width, int height, byte[] picture, int movieWidth,
        EnbRetailVideoTile tile, bool upload)
    {
        if (tile.X != 0 || tile.Width != movieWidth) throw new ArgumentException("The tile does not hold whole movie rows.", nameof(tile));
        gl.Disable(GlBlend);
        Begin(gl, framebuffer, width, height, tile.Destination, tile.Uv);
        if (_texture == 0) { _genTextures!(1, out _texture); _uploadedVideo = null; _videoRows = default; }
        _activeTexture!(GlTexture0); _bindTexture!(GlTexture2D, _texture);
        _pixelStorei!(GlUnpackAlignment, 1);
        if (_videoRows != (tile.TextureWidth, tile.TextureHeight))
        {
            Filter();
            // The padding the tile's UVs reach must read as black, as the padded copy's zeros did.
            int bytes = checked(tile.TextureWidth * tile.TextureHeight * 2);
            byte[] zero = System.Buffers.ArrayPool<byte>.Shared.Rent(bytes);
            try
            {
                Array.Clear(zero, 0, bytes);
                fixed (byte* pixels = zero) _texImage2D!(GlTexture2D, 0, 0x1907, tile.TextureWidth, tile.TextureHeight, 0, 0x1907, 0x8363, (IntPtr)pixels);
            }
            finally { System.Buffers.ArrayPool<byte>.Shared.Return(zero); }
            _videoRows = (tile.TextureWidth, tile.TextureHeight); _uploadedVideo = null;
            upload = true;
        }
        if (upload)
            fixed (byte* pixels = picture)
                _texSubImage2D!(GlTexture2D, 0, 0, 0, tile.Width, tile.Height, 0x1907, 0x8363, (IntPtr)(pixels + checked(tile.Y * movieWidth * 2)));
        gl.DrawArrays(GlTriangleStrip, 0, 4);
        End(gl);
    }

    /// <summary>Draws the tile; <paramref name="rewritten"/> uploads the pixels again when the same array holds a new frame.</summary>
    public unsafe void RenderVideoTile(GlInterface gl, int framebuffer, int width, int height, byte[] rgb565, EnbRetailVideoTile tile, bool rewritten)
    {
        gl.Disable(GlBlend);
        Begin(gl, framebuffer, width, height, tile.Destination, tile.Uv);
        if (_texture == 0) { _genTextures!(1, out _texture); _uploadedVideo = null; }
        _activeTexture!(GlTexture0); _bindTexture!(GlTexture2D, _texture);
        if (rewritten || !ReferenceEquals(_uploadedVideo, rgb565))
        {
            _pixelStorei!(GlUnpackAlignment, 1);
            Filter();
            fixed (byte* pixels = rgb565) _texImage2D!(GlTexture2D, 0, 0x1907, tile.TextureWidth, tile.TextureHeight, 0, 0x1907, 0x8363, (IntPtr)pixels);
            _uploadedVideo = rgb565; _videoRows = default;
        }
        gl.DrawArrays(GlTriangleStrip, 0, 4);
        End(gl);
    }

    // The program is shared, so every draw sets all it reads; a fill never set reads as zero and draws black.
    private unsafe void Begin(GlInterface gl, int framebuffer, int width, int height, System.Numerics.Vector4 place, System.Numerics.Vector4 uv)
    {
        gl.BindFramebuffer(GlConsts.GL_FRAMEBUFFER, framebuffer); gl.Viewport(0, 0, width, height);
        gl.Disable(GlDepthTest); gl.DepthMask(0); gl.Disable(GlCullFace);
        gl.UseProgram(_program); gl.Uniform1i(_textureUniform, 0);
        if (_nativeRgbaUniform >= 0) gl.Uniform1i(_nativeRgbaUniform, 1);
        if (_opacityUniform >= 0) _uniform1f!(_opacityUniform, 1);
        if (_brightnessUniform >= 0) _uniform1f!(_brightnessUniform, 1);
        if (_fillRUniform >= 0) _uniform1f!(_fillRUniform, 1);
        if (_fillGUniform >= 0) _uniform1f!(_fillGUniform, 1);
        if (_fillBUniform >= 0) _uniform1f!(_fillBUniform, 1);
        if (_vertexArray != 0) gl.BindVertexArray(_vertexArray);
        gl.BindBuffer(GlConsts.GL_ARRAY_BUFFER, _vertexBuffer);
        if (_vertexArray == 0) BindVertexLayout(gl);
        float left = 2 * place.X - 1, right = 2 * place.Z - 1, top = 1 - 2 * place.Y, bottom = 1 - 2 * place.W;
        ReadOnlySpan<float> corners = [left, bottom, uv.X, uv.W, right, bottom, uv.Z, uv.W, left, top, uv.X, uv.Y, right, top, uv.Z, uv.Y];
        fixed (float* pointer = corners)
            gl.BufferData(GlConsts.GL_ARRAY_BUFFER, corners.Length * sizeof(float), (IntPtr)pointer, GlConsts.GL_STATIC_DRAW);
    }

    private void End(GlInterface gl)
    {
        if (_vertexArray != 0) gl.BindVertexArray(0);
        gl.UseProgram(0); gl.DepthMask(1);
    }

    private void Filter()
    {
        _texParameteri!(GlTexture2D, GlTextureMinFilter, GlLinear); _texParameteri!(GlTexture2D, GlTextureMagFilter, GlLinear);
        _texParameteri!(GlTexture2D, GlTextureWrapS, GlClampToEdge); _texParameteri!(GlTexture2D, GlTextureWrapT, GlClampToEdge);
    }

    private static void BindVertexLayout(GlInterface gl)
    {
        const int stride = sizeof(float) * 4;
        gl.VertexAttribPointer(0, 2, GlConsts.GL_FLOAT, 0, stride, IntPtr.Zero);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(1, 2, GlConsts.GL_FLOAT, 0, stride, new IntPtr(sizeof(float) * 2));
        gl.EnableVertexAttribArray(1);
    }

    private static T Required<T>(GlInterface gl, string name) where T : Delegate
        => gl.GetProcAddress(name) != IntPtr.Zero ? gl.Procedure<T>(name) : throw new NotSupportedException($"OpenGL context did not expose required core procedure {name}.");
}
