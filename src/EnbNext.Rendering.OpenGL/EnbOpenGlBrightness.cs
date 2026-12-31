namespace EnbNext.Rendering.OpenGL;

/// <summary>The brightness of the options over the whole picture, as the last step before it is shown. Retail gives the ramp to the screen, in a window to the whole desktop (00926E80); Next leaves the desktop alone and changes its own picture by the same ramp.</summary>
public sealed unsafe class EnbOpenGlBrightness
{
    private const int Framebuffer = 0x8D40, ReadFramebuffer = 0x8CA8, DrawFramebuffer = 0x8CA9, Texture2D = 0x0DE1, Texture0 = 0x84C0;

    private int _framebuffer, _picture, _ramp, _program, _array, _width, _height;
    private byte[]? _table;
    private bool _off;
    private delegate* unmanaged<int, int, int, int, int, int, int, int, int, int, void> _blit;

    /// <summary>How many pictures it has changed.</summary>
    public int Drawn { get; private set; }

    private static nint Load(EnbGlApi gl, string name) => gl.GetProcAddress(name) is var found && found != 0 ? found : throw new NotSupportedException(name + " is missing.");

    /// <summary>What stands in the window's own framebuffer goes through the table (256 steps, the same for the three colours). The program, the vertex array and the states are the caller's to put back. A fault is thrown once; then the picture stays as it is until another card comes.</summary>
    public void Draw(EnbGlApi gl, int width, int height, byte[] table)
    {
        if (_off || width <= 0 || height <= 0) return;
        try
        {
            if (_program == 0) Make(gl);
            if ((width, height) != (_width, _height)) Resize(gl, width, height);
            if (!ReferenceEquals(table, _table)) Fill(gl, table);
        }
        catch (Exception)
        {
            for (int i = 0; i < 8 && gl.GetError() != 0; i++) { }
            Deinitialize(gl);
            _off = true;
            gl.BindFramebuffer(Framebuffer, 0);
            throw;
        }

        foreach (int state in (ReadOnlySpan<int>)[0x0C11, 0x0B71, 0x0BE2, 0x0B44, 0x0B90]) gl.Disable(state); // scissor, depth, blending, cull, stencil
        gl.ColorMask(true, true, true, true);
        gl.BindFramebuffer(ReadFramebuffer, 0);
        gl.BindFramebuffer(DrawFramebuffer, _framebuffer);
        _blit(0, 0, width, height, 0, 0, width, height, 0x4000, 0x2600);
        gl.BindFramebuffer(Framebuffer, 0);
        gl.Viewport(0, 0, width, height);
        gl.UseProgram(_program);
        gl.BindVertexArray(_array);
        gl.ActiveTexture(Texture0 + 1);
        gl.BindTexture(Texture2D, _ramp);
        gl.ActiveTexture(Texture0);
        gl.BindTexture(Texture2D, _picture);
        gl.DrawArrays(4, 0, 3);
        gl.BindTexture(Texture2D, 0);
        gl.ActiveTexture(Texture0 + 1);
        gl.BindTexture(Texture2D, 0);
        gl.ActiveTexture(Texture0);
        Drawn++;
    }

    /// <summary>Behind the picture that was shown: the one that was drawn stands in the window's framebuffer again. For a frame that does not clear the colours (0050E6E0, a planet): what it does not draw over would be made brighter with every frame.</summary>
    public void PutBack(EnbGlApi gl)
    {
        if (_framebuffer == 0) return;
        gl.Disable(0x0C11);
        gl.ColorMask(true, true, true, true);
        gl.BindFramebuffer(ReadFramebuffer, _framebuffer);
        gl.BindFramebuffer(DrawFramebuffer, 0);
        _blit(0, 0, _width, _height, 0, 0, _width, _height, 0x4000, 0x2600);
        gl.BindFramebuffer(Framebuffer, 0);
    }

    private static int MakeTexture(EnbGlApi gl)
    {
        int id = gl.GenTexture();
        gl.ActiveTexture(Texture0);
        gl.BindTexture(Texture2D, id);
        foreach (int filter in (ReadOnlySpan<int>)[0x2800, 0x2801]) gl.TexParameteri(Texture2D, filter, 0x2600);
        foreach (int side in (ReadOnlySpan<int>)[0x2802, 0x2803]) gl.TexParameteri(Texture2D, side, 0x812F);
        return id;
    }

    private void Resize(EnbGlApi gl, int width, int height)
    {
        if (_picture != 0) gl.DeleteTexture(_picture);
        if (_framebuffer == 0) _framebuffer = gl.GenFramebuffer();
        _picture = MakeTexture(gl);
        gl.TexImage2D(Texture2D, 0, 0x8058, width, height, 0, 0x1908, 0x1401, null);
        gl.BindTexture(Texture2D, 0);
        gl.BindFramebuffer(Framebuffer, _framebuffer);
        ((delegate* unmanaged<int, int, int, int, int, void>)Load(gl, "glFramebufferTexture2D"))(Framebuffer, 0x8CE0, Texture2D, _picture, 0);
        if (((delegate* unmanaged<int, int>)Load(gl, "glCheckFramebufferStatus"))(Framebuffer) != 0x8CD5) throw new InvalidOperationException("The picture for the brightness is incomplete.");
        (_width, _height) = (width, height);
    }

    private void Fill(EnbGlApi gl, byte[] table)
    {
        if (_ramp == 0) _ramp = MakeTexture(gl);
        else { gl.ActiveTexture(Texture0); gl.BindTexture(Texture2D, _ramp); }
        byte* texels = stackalloc byte[256 * 4];
        for (int i = 0; i < 256; i++) (texels[i * 4], texels[i * 4 + 1], texels[i * 4 + 2], texels[i * 4 + 3]) = (table[i], table[i], table[i], 255);
        gl.TexImage2D(Texture2D, 0, 0x8058, 256, 1, 0, 0x1908, 0x1401, texels);
        gl.BindTexture(Texture2D, 0);
        _table = table;
    }

    private void Make(EnbGlApi gl)
    {
        _blit = (delegate* unmanaged<int, int, int, int, int, int, int, int, int, int, void>)Load(gl, "glBlitFramebuffer");
        string header = gl.ContextInfo.Version.Type == EnbGlProfileType.OpenGLES ? "#version 300 es\nprecision highp float;\nprecision highp sampler2D;\n" : "#version 150\n";
        int vertex = gl.CreateShader(0x8B31), fragment = gl.CreateShader(0x8B30);
        try
        {
            string? error = gl.CompileShaderAndGetError(vertex, header + "void main(){vec2 p=vec2((gl_VertexID<<1)&2,gl_VertexID&2);gl_Position=vec4(p*2.0-1.0,0,1);}");
            if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
            error = gl.CompileShaderAndGetError(fragment, header + "uniform sampler2D picture;uniform sampler2D ramp;out vec4 shown;float through(float c){return texelFetch(ramp,ivec2(int(c*255.0+0.5),0),0).r;}"
                + "void main(){vec3 c=texelFetch(picture,ivec2(gl_FragCoord.xy),0).rgb;shown=vec4(through(c.r),through(c.g),through(c.b),1.0);}");
            if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
            int program = gl.CreateProgram();
            _program = program;
            gl.AttachShader(program, vertex);
            gl.AttachShader(program, fragment);
            error = gl.LinkProgramAndGetError(program);
            if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
            gl.UseProgram(program);
            fixed (byte* name = "ramp\0"u8) gl.Uniform1i(gl.GetUniformLocation(program, (nint)name), 1);
            _array = gl.GenVertexArray();
        }
        finally
        {
            gl.DeleteShader(vertex);
            gl.DeleteShader(fragment);
        }
    }

    /// <summary>All of it goes, and another card is asked anew. Null: the card is gone, and its names with it.</summary>
    public void Deinitialize(EnbGlApi? gl)
    {
        if (gl is not null)
        {
            if (_picture != 0) gl.DeleteTexture(_picture);
            if (_ramp != 0) gl.DeleteTexture(_ramp);
            if (_framebuffer != 0) gl.DeleteFramebuffer(_framebuffer);
            if (_array != 0) gl.DeleteVertexArray(_array);
            if (_program != 0) gl.DeleteProgram(_program);
        }

        _framebuffer = _picture = _ramp = _program = _array = _width = _height = 0;
        _table = null;
        _off = false;
        _blit = null;
    }
}
