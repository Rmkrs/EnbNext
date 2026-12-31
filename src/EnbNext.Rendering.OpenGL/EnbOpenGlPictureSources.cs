namespace EnbNext.Rendering.OpenGL;

/// <summary>The shaders that show one texture, as every program for pictures begins.</summary>
internal static class EnbOpenGlPictureSources
{
    // A context version's sources are assembled once per process; every view's program of this family compiles them.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<GlVersion,(string VertexShader, string FragmentShader)> s_CreateShaderSources=new();
    internal static (string VertexShader, string FragmentShader) CreateShaderSources(GlVersion version)
        => s_CreateShaderSources.TryGetValue(version,out var sources)?sources:s_CreateShaderSources.GetOrAdd(version,BuildCreateShaderSources(version));

    private static (string VertexShader, string FragmentShader) BuildCreateShaderSources(GlVersion version)
    {
        if ((version.Type != GlProfileType.OpenGL && version.Type != GlProfileType.OpenGLES) || version.Major < 2)
            throw new NotSupportedException($"Shared-backdrop presentation requires OpenGL/OpenGL ES 2.0+, not {version}.");

        if (version.Type == GlProfileType.OpenGLES)
        {
            if (version.Major >= 3)
            {
                return (
                    "#version 300 es\nprecision highp float;\nin vec2 aPosition;\nin vec2 aTexCoord;\nout vec2 vTexCoord;\nvoid main(){ vTexCoord=aTexCoord; gl_Position=vec4(aPosition,0.0,1.0); }\n",
                    "#version 300 es\nprecision mediump float;\nuniform sampler2D uTexture;\nin vec2 vTexCoord;\nout vec4 fragColor;\nvoid main(){ fragColor=texture(uTexture,vTexCoord).bgra; }\n");
            }

            return (
                "precision highp float;\nattribute vec2 aPosition;\nattribute vec2 aTexCoord;\nvarying vec2 vTexCoord;\nvoid main(){ vTexCoord=aTexCoord; gl_Position=vec4(aPosition,0.0,1.0); }\n",
                "precision mediump float;\nuniform sampler2D uTexture;\nvarying vec2 vTexCoord;\nvoid main(){ gl_FragColor=texture2D(uTexture,vTexCoord).bgra; }\n");
        }

        if (version.Major > 3 || (version.Major == 3 && version.Minor >= 2))
        {
            return (
                "#version 150\nin vec2 aPosition;\nin vec2 aTexCoord;\nout vec2 vTexCoord;\nvoid main(){ vTexCoord=aTexCoord; gl_Position=vec4(aPosition,0.0,1.0); }\n",
                "#version 150\nuniform sampler2D uTexture;\nin vec2 vTexCoord;\nout vec4 fragColor;\nvoid main(){ fragColor=texture(uTexture,vTexCoord).bgra; }\n");
        }

        string legacyVersion = version.Major == 2 && version.Minor == 0 ? "110" : "120";
        return (
            $"#version {legacyVersion}\nattribute vec2 aPosition;\nattribute vec2 aTexCoord;\nvarying vec2 vTexCoord;\nvoid main(){{ vTexCoord=aTexCoord; gl_Position=vec4(aPosition,0.0,1.0); }}\n",
            $"#version {legacyVersion}\nuniform sampler2D uTexture;\nvarying vec2 vTexCoord;\nvoid main(){{ gl_FragColor=texture2D(uTexture,vTexCoord).bgra; }}\n");
    }
}
