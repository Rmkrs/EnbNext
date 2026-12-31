namespace EnbNext.Rendering.OpenGL;

/// <summary>The world of the ported client drawn twice as wide and high (supersampling), and brought down: the colours as the mean of four, by the driver, and the depth by a program of its own. <para>The driver's own copy of a 24-bit depth at half the size
/// (glBlitFramebuffer) is wrong for the first 0.2 seconds of a device on an NVIDIA card: it takes the lower left quarter as it is. So the depth is a texture here, and each pixel gets the lower left one of its four samples, as most have it from the driver's
/// copy once that is right (it rounds, and takes the one beside it in some columns).</para></summary>
public sealed unsafe class EnbOpenGlLargePicture
{
    private const int Framebuffer = 0x8D40, ReadFramebuffer = 0x8CA8, DrawFramebuffer = 0x8CA9, Renderbuffer = 0x8D41, Texture2D = 0x0DE1, Depth24 = 0x81A6;

    private int _framebuffer, _colour, _depth, _program, _array, _width, _height, _destination;
    private (int Width, int Height, bool Hdr) _asked;
    private bool _begun;
    private delegate* unmanaged<int, int, int, int, int, int, int, int, int, int, void> _blit;

    private static nint Load(EnbGlApi gl, string name) => gl.GetProcAddress(name) is var found && found != 0 ? found : throw new NotSupportedException(name + " is missing.");

    /// <summary>What is drawn from here on goes into the large picture, whose depth is empty; its framebuffer. Not <paramref name="enabled"/>, or when it cannot be made: the one that was given.</summary>
    public int Begin(EnbGlApi gl, int destination, int width, int height, bool enabled, out string? failure)
    {
        failure = null;
        if (!enabled)
        {
            Deinitialize(gl);
            return destination;
        }
        var asked = (width, height, gl.HighDynamicRange);
        if (asked != _asked)
        {
            Deinitialize(gl);
            _asked = asked;
        }
        (_destination, _width, _height) = (destination, width, height);
        try
        {
            if (_framebuffer == 0) Make(gl);
        }
        catch (Exception e) when (e is InvalidOperationException or NotSupportedException)
        {
            Deinitialize(gl);
            failure = "Supersampling unavailable: " + e.Message;
            for (int i = 0; i < 8 && gl.GetError() != 0; i++) { }
            gl.BindFramebuffer(Framebuffer, destination);
            gl.Viewport(0, 0, width, height);
            return destination;
        }
        gl.BindFramebuffer(Framebuffer, _framebuffer);
        gl.Disable(0x0C11); // scissor
        gl.DepthMask(1);
        gl.ClearDepth(1);
        gl.Clear(0x0100);
        gl.SupersamplingFramebuffer = _framebuffer;
        gl.Viewport(0, 0, width, height); // times two for this one
        _begun = true;
        return _framebuffer;
    }

    private void Make(EnbGlApi gl)
    {
        int most = 0, wide = _width * 2, high = _height * 2;
        int* viewport = stackalloc int[2];
        var get = (delegate* unmanaged<int, int*, void>)Load(gl, "glGetIntegerv");
        get(0x0D33, &most); // the depth is a texture
        int buffer = 0;
        get(0x84E8, &buffer);
        get(0x0D3A, viewport);
        if (_width <= 0 || _height <= 0 || wide > Math.Min(most, buffer) || high > Math.Min(most, buffer) || wide > viewport[0] || high > viewport[1]) throw new NotSupportedException("Doubled scene exceeds graphics device dimensions.");
        _blit = (delegate* unmanaged<int, int, int, int, int, int, int, int, int, int, void>)Load(gl, "glBlitFramebuffer");
        MakeProgram(gl);
        var bind = (delegate* unmanaged<int, int, void>)Load(gl, "glBindRenderbuffer");
        var store = (delegate* unmanaged<int, int, int, int, void>)Load(gl, "glRenderbufferStorage");
        var attach = (delegate* unmanaged<int, int, int, int, void>)Load(gl, "glFramebufferRenderbuffer");
        var attachTexture = (delegate* unmanaged<int, int, int, int, int, void>)Load(gl, "glFramebufferTexture2D");
        var parameter = (delegate* unmanaged<int, int, int, void>)Load(gl, "glTexParameteri");
        _framebuffer = gl.GenFramebuffer();
        gl.BindFramebuffer(Framebuffer, _framebuffer);
        int id;
        ((delegate* unmanaged<int, int*, void>)Load(gl, "glGenRenderbuffers"))(1, &id);
        _colour = id;
        bind(Renderbuffer, _colour);
        store(Renderbuffer, _asked.Hdr ? 0x881A : 0x8058, wide, high);
        bind(Renderbuffer, 0);
        attach(Framebuffer, 0x8CE0, Renderbuffer, _colour);
        _depth = gl.GenTexture();
        gl.ActiveTexture(0x84C0);
        gl.BindTexture(Texture2D, _depth);
        gl.TexImage2D(Texture2D, 0, Depth24, wide, high, 0, 0x1902, 0x1405, null);
        foreach (int filter in (ReadOnlySpan<int>)[0x2800, 0x2801]) parameter(Texture2D, filter, 0x2600);
        foreach (int side in (ReadOnlySpan<int>)[0x2802, 0x2803]) parameter(Texture2D, side, 0x812F);
        gl.BindTexture(Texture2D, 0);
        attachTexture(Framebuffer, 0x8D00, Texture2D, _depth, 0);
        if (((delegate* unmanaged<int, int>)Load(gl, "glCheckFramebufferStatus"))(Framebuffer) != 0x8CD5) throw new InvalidOperationException("Doubled scene framebuffer is incomplete.");
        if (gl.GetError() != 0) throw new InvalidOperationException("Doubled scene storage allocation failed.");
    }

    private void MakeProgram(EnbGlApi gl)
    {
        string header = gl.ContextInfo.Version.Type == EnbGlProfileType.OpenGLES ? "#version 300 es\nprecision highp float;\nprecision highp sampler2D;\n" : "#version 150\n";
        int vertex = gl.CreateShader(0x8B31), fragment = gl.CreateShader(0x8B30);
        try
        {
            string? error = gl.CompileShaderAndGetError(vertex, header + "void main(){vec2 p=vec2((gl_VertexID<<1)&2,gl_VertexID&2);gl_Position=vec4(p*2.0-1.0,0,1);}");
            if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
            error = gl.CompileShaderAndGetError(fragment, header + "uniform sampler2D depth;void main(){gl_FragDepth=texelFetch(depth,ivec2(gl_FragCoord.xy)*2,0).r;}");
            if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
            _program = gl.CreateProgram();
            gl.AttachShader(_program, vertex);
            gl.AttachShader(_program, fragment);
            error = gl.LinkProgramAndGetError(_program);
            if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
            _array = gl.GenVertexArray();
        }
        finally
        {
            gl.DeleteShader(vertex);
            gl.DeleteShader(fragment);
        }
    }

    /// <summary>The large picture is brought down to where it was to go, which is drawn on from here on. The program, the vertex array, the viewport and the states are the caller's to put back; all colours are written, and the depth.</summary>
    public int Complete(EnbGlApi gl, int current)
    {
        if (!_begun) return current;
        _begun = false;
        gl.SupersamplingFramebuffer = 0;
        foreach (int state in (ReadOnlySpan<int>)[0x0C11, 0x0B44]) gl.Disable(state); // scissor, cull
        gl.BindFramebuffer(ReadFramebuffer, _framebuffer);
        gl.BindFramebuffer(DrawFramebuffer, _destination);
        _blit(0, 0, _width * 2, _height * 2, 0, 0, _width, _height, 0x4000, 0x2601);
        gl.BindFramebuffer(Framebuffer, _destination);
        gl.DepthRange(0, 1);
        gl.Viewport(0, 0, _width, _height);
        gl.ColorMask(false, false, false, false);
        gl.DepthMask(1);
        gl.Enable(0x0B71);
        gl.DepthFunc(0x0207); // whatever is there
        gl.UseProgram(_program);
        gl.BindVertexArray(_array);
        gl.ActiveTexture(0x84C0);
        gl.BindTexture(Texture2D, _depth);
        gl.DrawArrays(4, 0, 3);
        gl.BindTexture(Texture2D, 0);
        gl.DepthFunc(0x0203);
        gl.ColorMask(true, true, true, true);
        return _destination;
    }

    /// <summary>All of it goes. Null: the card is gone, and its names with it.</summary>
    public void Deinitialize(EnbGlApi? gl)
    {
        if (gl is not null)
        {
            if (gl.SupersamplingFramebuffer == _framebuffer) gl.SupersamplingFramebuffer = 0;
            if (_colour != 0)
            {
                int id = _colour;
                ((delegate* unmanaged<int, int*, void>)Load(gl, "glDeleteRenderbuffers"))(1, &id);
            }
            if (_depth != 0) gl.DeleteTexture(_depth);
            if (_framebuffer != 0) gl.DeleteFramebuffer(_framebuffer);
            if (_array != 0) gl.DeleteVertexArray(_array);
            if (_program != 0) gl.DeleteProgram(_program);
        }
        _framebuffer = _colour = _depth = _program = _array = _width = _height = _destination = 0;
        _asked = default;
        _begun = false;
        _blit = null;
    }
}
