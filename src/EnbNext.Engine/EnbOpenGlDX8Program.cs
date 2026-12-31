using EnbNext.Rendering.OpenGL;

namespace EnbNext.Engine;

/// <summary>The adapter's own GL program: positions through D3D's world, view and projection, coloured by Direct3D 8
/// fixed-function lighting from the device state (EnbOpenGlDX8Lighting, whose GLSL it includes), then the D3D8 texture
/// stages (COLOROP / ALPHAOP over TEXTURE, CURRENT, DIFFUSE, SPECULAR for EnbOpenGlDX8Device.ProgramStages stages; what a stage
/// without its texture does is EnbOpenGlDX8Device.StageOps), the specular sum, the alpha test and the fog. The attributes are bound at EnbOpenGlDX8Device's
/// indices before linking.</summary>
public sealed class EnbOpenGlDX8Program
{
    private const int GlVertexShader = 0x8B31, GlFragmentShader = 0x8B30;

    // The adapter writes each D3D matrix untransposed, so GL sees its rows as columns: uWorld * v is D3D's v * World, and
    // D3D's v * World * View * Projection is uProjection * (uView * (uWorld * v)). The normal goes through the inverse
    // transpose of the world's 3x3 (EnbOpenGlDX8Lighting.TransformNormal).
    //
    // Each program stage's texture coordinate is D3D8's fixed-function one (EnbOpenGlDX8Device.StageTexCoord is the same
    // math on the CPU): uTexGen[s] = (TEXCOORDINDEX low word, its high word / 0x10000, TEXTURETRANSFORMFLAGS); the source
    // is the UV set of the low word (u, v, 1, 0; all eight of D3D8), or generated in camera space (view * world): 1 the normal (normalized
    // with NORMALIZENORMALS), 2 the position, 3 the reflection vector 2(E.N)N - E (E towards the eye: the local viewer's
    // -position normalized, or (0, 0, -1) without LOCALVIEWER), as (x, y, z, 1). With flags other than DISABLE the
    // stage's D3DTS_TEXTUREn multiplies it as a row vector (GL sees the D3D rows as columns: uTexTransform[s] * c); COUNTn
    // keeps n components, PROJECTED divides by the n-th, per fragment. Without flags the first two components pass. A cube
    // texture (uStages[2s + 1].w 2) is looked up by the coordinate's first three components, transformed with flags set.
    /// <summary>The last step of every adapter vertex program, from D3D8's clip position to GL's: z from 0..w to -w..w; half a
    /// pixel right and down (uClip.xy = 1 / the viewport's size), since D3D8 has the pixel centres on whole coordinates and GL
    /// on halves; and y turned (uClip.z -1) for a texture target, so that its first row is D3D's top row.
    /// EnbOpenGlDX8Device.ClipPosition is the same math on the CPU.</summary>
    internal const string ClipGlsl =
        "uniform vec4 uClip;\n" +
        "vec4 d3dClip(vec4 p){ return vec4(p.x + p.w * uClip.x, (p.y - p.w * uClip.y) * uClip.z, 2.0 * p.z - p.w, p.w); }\n";
    /// <summary>The render states both shaders read, in uPixel: [0] the alpha test's D3DCMP function (0: off), its reference
    /// 0..255, 1 for transformed vertices (D3DFVF_XYZRHW) and how far a colour may go above 1 (0 as in D3D8; Next's own), [1] the fog colour and 1 with fog, [2] the texture factor, [3] the vertex fog mode (3 linear), start and
    /// end, [4] the viewport's X, Y, width and height, [5] 1 when the specular colour is added at the end, 1 when the fog goes by the distance.</summary>
    internal const string PixelStateGlsl = "uniform highp vec4 uPixel[6];\n";
    /// <summary>The ALPHAOP the device sends for an alpha of 1; D3DTEXTUREOP has none.</summary>
    internal const uint AlphaOne = 255;
    /// <summary>The vectors of uPixel.</summary>
    internal const int PixelStateVectors = 6;

    // D3D8's vertex fog of the fixed-function path: linear over the camera-space depth, or with RANGEFOGENABLE over the distance to the eye; without a mode the specular colour's
    // alpha. A start that is the end is all fog. 0 and 1 are the limits in the pixel, not at the vertex, so a triangle that reaches over the start or the end has its fog where it is
    // (measured with Windows' own d3d8.dll). EnbOpenGlDX8Device.FogFactor is the same math on the CPU.
    private const string VertexFog =
        "float ffFog(float depth, float specularAlpha){\n" +
        "    if (uPixel[3].x != 3.0) return specularAlpha;\n" +
        "    float range = uPixel[3].z - uPixel[3].y;\n" +
        "    return range == 0.0 ? 0.0 : (uPixel[3].z - depth) / range;\n" +
        "}\n";
    // A transformed vertex (D3DFVF_XYZRHW) is already on the screen: x and y in target pixels, z the depth, w 1 / the clip w. It
    // goes back to the clip position that lands there (EnbOpenGlDX8Device.TransformedPosition), unlit, its texture coordinates
    // as they are, its fog the specular colour's alpha.
    private const string Transformed =
        "vec4 ffTransformed(vec4 p, vec4 view){\n" +
        "    float w = 1.0 / p.w;\n" +
        "    return vec4(((p.x - view.x) / view.z * 2.0 - 1.0) * w, (1.0 - (p.y - view.y) / view.w * 2.0) * w, p.z * w, w);\n" +
        "}\n";
    private const string VertexMain = ClipGlsl + PixelStateGlsl + VertexFog + Transformed +
        "uniform mat4 uWorld;\nuniform mat4 uView;\nuniform mat4 uProjection;\n" +
        "uniform mat4 uTexTransform[2];\nuniform vec4 uTexGen[2];\nuniform vec4 uTexGenState;\n" + EnbOpenGlDX8Lighting.Glsl +
        "vec2 ffSet(float i){\n" +
        "    if (i < 3.5) return i < 1.5 ? (i < 0.5 ? aTexCoord : aTexCoord1) : (i < 2.5 ? aTexCoord2 : aTexCoord3);\n" +
        "    return i < 5.5 ? (i < 4.5 ? aTexCoord4 : aTexCoord5) : (i < 6.5 ? aTexCoord6 : aTexCoord7);\n" +
        "}\n" +
        "vec4 ffSourceCoord(vec4 g, vec3 cameraPosition, vec3 cameraNormal){\n" +
        "    if (g.y == 1.0) return vec4(cameraNormal, 1.0);\n" +
        "    if (g.y == 2.0) return vec4(cameraPosition, 1.0);\n" +
        "    if (g.y == 3.0) return vec4(reflect(uTexGenState.y != 0.0 ? normalize(cameraPosition) : vec3(0.0, 0.0, 1.0), cameraNormal), 1.0);\n" +
        "    return vec4(ffSet(g.x), 1.0, 0.0);\n" +
        "}\n" +
        "vec3 ffCubeCoord(vec4 g, mat4 m, vec3 cameraPosition, vec3 cameraNormal){\n" +
        "    vec4 c = ffSourceCoord(g, cameraPosition, cameraNormal);\n" +
        "    return mod(g.z, 256.0) == 0.0 ? c.xyz : (m * c).xyz;\n" +
        "}\n" +
        "vec3 ffStageCoord(vec4 g, mat4 m, vec3 cameraPosition, vec3 cameraNormal){\n" +
        "    vec4 c = ffSourceCoord(g, cameraPosition, cameraNormal);\n" +
        "    float count = mod(g.z, 256.0);\n" +
        "    if (count == 0.0) return vec3(c.xy, 1.0);\n" +
        "    vec4 t = m * c;\n" +
        "    vec2 uv = count == 1.0 ? vec2(t.x, 0.0) : t.xy;\n" +
        "    float q = g.z < 256.0 ? 1.0 : (count == 4.0 ? t.w : (count == 3.0 ? t.z : (count == 2.0 ? t.y : t.x)));\n" +
        "    return vec3(uv, q);\n" +
        "}\n" +
        "void main(){\n" +
        "    vec4 color1 = aDiffuse.zyxw, color2 = aSpecular.zyxw;\n" +
        "    if (uPixel[0].z != 0.0){\n" +
        "        vDiffuse = color1;\n" +
        "        vSpecular = color2;\n" +
        "        vStage0 = vec3(ffSet(uTexGen[0].x), 1.0);\n" +
        "        vStage1 = vec3(ffSet(uTexGen[1].x), 1.0);\n" +
        "        vCube0 = vStage0;\n" +
        "        vCube1 = vStage1;\n" +
        "        vFog = aSpecular.a;\n" +
        "        gl_Position = d3dClip(ffTransformed(aPosition, uPixel[4]));\n" +
        "        return;\n" +
        "    }\n" +
        "    vec4 world = uWorld * vec4(aPosition.xyz, 1.0);\n" +
        "    vec3 normal = transpose(inverse(mat3(uWorld))) * aNormal;\n" +
        "    ffLight(world.xyz, normal, color1, color2, vDiffuse, vSpecular);\n" +
        "    vec4 camera = uView * world;\n" +
        "    vec3 cameraNormal = transpose(inverse(mat3(uView * uWorld))) * aNormal;\n" +
        "    if (uTexGenState.x != 0.0) cameraNormal = normalize(cameraNormal);\n" +
        "    vStage0 = ffStageCoord(uTexGen[0], uTexTransform[0], camera.xyz, cameraNormal);\n" +
        "    vStage1 = ffStageCoord(uTexGen[1], uTexTransform[1], camera.xyz, cameraNormal);\n" +
        "    vCube0 = ffCubeCoord(uTexGen[0], uTexTransform[0], camera.xyz, cameraNormal);\n" +
        "    vCube1 = ffCubeCoord(uTexGen[1], uTexTransform[1], camera.xyz, cameraNormal);\n" +
        "    vFog = ffFog(uPixel[5].y != 0.0 ? length(camera.xyz) : abs(camera.z), aSpecular.a);\n" +
        "    gl_Position = d3dClip(uProjection * camera);\n" +
        "}\n";
    private const string Attributes = "in vec4 aPosition;\nin vec3 aNormal;\nin vec4 aDiffuse;\nin vec4 aSpecular;\nin vec2 aTexCoord;\nin vec2 aTexCoord1;\nin vec2 aTexCoord2;\nin vec2 aTexCoord3;\nin vec2 aTexCoord4;\nin vec2 aTexCoord5;\nin vec2 aTexCoord6;\nin vec2 aTexCoord7;\n" + // the two colours as D3D keeps them: B, G, R, A
        "out vec4 vDiffuse;\nout vec4 vSpecular;\nout vec3 vStage0;\nout vec3 vStage1;\nout vec3 vCube0;\nout vec3 vCube1;\nout float vFog;\n";

    // D3DTA: 0 DIFFUSE, 1 CURRENT, 2 TEXTURE, 3 TFACTOR (uPixel[2]), 4 SPECULAR; +0x10 COMPLEMENT,
    // +0x20 ALPHAREPLICATE. D3DTOP: 1 DISABLE, 2 SELECTARG1, 3 SELECTARG2, 4 MODULATE, 5 MODULATE2X, 6 MODULATE4X, 7 ADD,
    // 8 ADDSIGNED, 9 ADDSIGNED2X, 10 SUBTRACT, 11 ADDSMOOTH, 12 BLENDDIFFUSEALPHA, 13 BLENDTEXTUREALPHA, 14 BLENDFACTORALPHA, 15 BLENDTEXTUREALPHAPM, 16 BLENDCURRENTALPHA,
    // 18 MODULATEALPHA_ADDCOLOR, 19 MODULATECOLOR_ADDALPHA, 20 MODULATEINVALPHA_ADDCOLOR, 21 MODULATEINVCOLOR_ADDALPHA; others take arg 1. Measured with Windows' own d3d8.dll (EnbOpenGlD3D8NumbersTests).
    // A colour above 1 (Next's own, uPixel[0].w) takes no more away than 1 does.
    // 22 BUMPENVMAP and 23 BUMPENVMAPLUMINANCE at stage 0: CURRENT goes on as it is, whatever the stage's arguments and alpha op say, and the texture of stage 1 is read (u, v) * the matrix further, which is
    // D3DTSS_BUMPENVMAT00 to 11 (uBump[0]); with luminance its colour is taken times the blue of the bump texture (V8U8 shows 1) * BUMPENVLSCALE + BUMPENVLOFFSET (uBump[1]). Without its texture the stage is not off: it moves nothing and has the luminance 0.
    // The specular sum, then the alpha test on the 8-bit alpha, then the fog on the colour (EnbOpenGlDX8Device.FinishPixel is the
    // same math on the CPU).
    /// <summary>The D3D8 texture stages, the specular sum, the alpha test and the fog; the vs.1.1 programs (EnbOpenGlVs11Shader) share it: with a
    /// vertex shader D3D8 keeps the fixed-function pixel pipeline.</summary>
    internal const string FragmentMain = """
        in vec4 vDiffuse;
        in vec4 vSpecular;
        in vec3 vStage0;
        in vec3 vStage1;
        in vec3 vCube0;
        in vec3 vCube1;
        in float vFog;
        uniform highp vec4 uPixel[6];
        uniform sampler2D uSampler0;
        uniform sampler2D uSampler1;
        uniform samplerCube uCube0;
        uniform samplerCube uCube1;
        uniform vec4 uStages[4];
        uniform vec4 uBump[2];
        out vec4 fragColor;
        vec4 ffArg(float arg, vec4 current, vec4 tex){
            float selector = mod(arg, 16.0);
            vec4 v = selector == 0.0 ? vDiffuse : (selector == 2.0 ? tex : (selector == 4.0 ? vSpecular : (selector == 3.0 ? uPixel[2] : current)));
            float modifiers = arg - selector;
            if (modifiers >= 32.0){ v = vec4(v.a); modifiers -= 32.0; }
            if (modifiers >= 16.0) v = vec4(1.0) - v;
            return v;
        }
        vec4 ffOp(float op, vec4 a1, vec4 a2, vec4 tex, vec4 current){
            vec4 top = vec4(vec3(1.0 + uPixel[0].w), 1.0);
            if (op == 3.0) return a2;
            if (op == 4.0) return a1 * a2;
            if (op == 5.0) return clamp(2.0 * a1 * a2, vec4(0.0), top);
            if (op == 6.0) return clamp(4.0 * a1 * a2, vec4(0.0), top);
            if (op == 7.0) return clamp(a1 + a2, vec4(0.0), top);
            if (op == 8.0) return clamp(a1 + a2 - 0.5, vec4(0.0), top);
            if (op == 10.0) return clamp(a1 - a2, 0.0, 1.0);
            if (op == 12.0) return mix(a2, a1, vDiffuse.a);
            if (op == 13.0) return mix(a2, a1, tex.a);
            if (op == 16.0) return mix(a2, a1, current.a);
            if (op == 9.0) return clamp(2.0 * (a1 + a2) - 1.0, vec4(0.0), top);
            if (op == 11.0) return clamp(a1 + a2 - min(a1, 1.0) * min(a2, 1.0), vec4(0.0), top);
            if (op == 14.0) return mix(a2, a1, uPixel[2].a);
            if (op == 15.0) return clamp(a1 + a2 * (1.0 - tex.a), vec4(0.0), top);
            if (op == 18.0) return clamp(vec4(a1.rgb + a1.a * a2.rgb, a1.a), vec4(0.0), top);
            if (op == 19.0) return clamp(vec4(a1.rgb * a2.rgb + a1.a, a1.a), vec4(0.0), top);
            if (op == 20.0) return clamp(vec4(a1.rgb + (1.0 - a1.a) * a2.rgb, a1.a), vec4(0.0), top);
            if (op == 21.0) return clamp(vec4((1.0 - min(a1.rgb, 1.0)) * a2.rgb + a1.a, a1.a), vec4(0.0), top);
            return a1;
        }
        vec4 ffStage(vec4 s, vec4 t, vec4 tex, vec4 current){
            vec4 color = ffOp(s.x, ffArg(s.y, current, tex), ffArg(s.z, current, tex), tex, current);
            float alpha = s.w == 1.0 ? current.a : s.w == 255.0 ? 1.0 : ffOp(s.w, ffArg(t.x, current, tex), ffArg(t.y, current, tex), tex, current).a;
            return vec4(color.rgb, alpha);
        }
        bool ffAlphaPasses(float function, float reference, float alpha){
            float a = floor(clamp(alpha, 0.0, 1.0) * 255.0 + 0.5);
            if (function == 1.0) return false;
            if (function == 2.0) return a < reference;
            if (function == 3.0) return a == reference;
            if (function == 4.0) return a <= reference;
            if (function == 5.0) return a > reference;
            if (function == 6.0) return a != reference;
            if (function == 7.0) return a >= reference;
            return true;
        }
        void main(){
            vec4 current = vDiffuse;
            if (uStages[0].x != 1.0){
                bool bumps = uStages[0].x == 22.0 || uStages[0].x == 23.0;
                vec4 tex = uStages[1].w > 1.5 ? texture(uCube0, vCube0) : (uStages[1].w > 0.5 ? texture(uSampler0, vStage0.xy / vStage0.z) : bumps ? vec4(0.0, 0.0, 0.0, 1.0) : vec4(1.0));
                if (!bumps) current = ffStage(uStages[0], uStages[1], tex, current);
                if (uStages[2].x != 1.0){
                    vec2 at = vStage1.xy / vStage1.z;
                    if (bumps) at += tex.x * uBump[0].xy + tex.y * uBump[0].zw;
                    vec4 tex1 = uStages[3].w > 1.5 ? texture(uCube1, vCube1) : (uStages[3].w > 0.5 ? texture(uSampler1, at) : vec4(1.0));
                    if (uStages[0].x == 23.0) tex1.rgb *= clamp(tex.z * uBump[1].x + uBump[1].y, 0.0, 1.0);
                    current = ffStage(uStages[2], uStages[3], tex1, current);
                }
            }
            // The stages have it as an argument also when it is not added (the Gloss Mask and Bump Specular shaders take it so).
            vec3 color = uPixel[5].x != 0.0 ? clamp(current.rgb + vSpecular.rgb, 0.0, 1.0 + uPixel[0].w) : current.rgb;
            if (!ffAlphaPasses(uPixel[0].x, uPixel[0].y, current.a)) discard;
            fragColor = vec4(uPixel[1].w != 0.0 ? mix(uPixel[1].rgb, color, clamp(vFog, 0.0, 1.0)) : color, current.a);
        }

        """;
    private const string EsVertex = "#version 300 es\nprecision highp float;\n" + Attributes + VertexMain;
    /// <summary>The head of a GLES fragment shader: its samplers are lowp by default.</summary>
    internal const string EsFragmentHead = "#version 300 es\nprecision highp float;\nprecision highp sampler2D;\nprecision highp samplerCube;\n";
    private const string EsFragment = EsFragmentHead + FragmentMain;
    private const string CoreVertex = "#version 150\n" + Attributes + VertexMain;
    private const string CoreFragment = "#version 150\n" + FragmentMain;

    private EnbGlApi _gl;

    private EnbOpenGlDX8Program(EnbGlApi gl) => _gl = gl;

    /// <summary>The linked program.</summary>
    public int Program;
    /// <summary>uWorld.</summary>
    public int WorldLocation;
    /// <summary>uView.</summary>
    public int ViewLocation;
    /// <summary>uProjection.</summary>
    public int ProjectionLocation;
    /// <summary>uLighting (EnbOpenGlDX8Lighting.GlobalVectors vec4s).</summary>
    public int LightingLocation;
    /// <summary>uLights (MaxLights * LightVectors vec4s).</summary>
    public int LightsLocation;
    /// <summary>uStages (two vec4s a stage: colour op and args with the alpha op, then alpha args, coordinate index and
    /// the bound texture: 0 none, 1 2D, 2 cube).</summary>
    public int StagesLocation;
    /// <summary>uBump: the matrix and the luminance of stage 0, sent when its op asks for them.</summary>
    public int BumpLocation;
    /// <summary>uTexTransform (D3DTS_TEXTURE0 / 1), uTexGen (a vec4 a stage) and uTexGenState.</summary>
    public int TexTransformLocation, TexGenLocation, TexGenStateLocation;
    /// <summary>uClip.</summary>
    public int ClipLocation;
    /// <summary>uPixel.</summary>
    public int PixelLocation;

    /// <summary>Compiles both shaders, binds the attribute names at the adapter's indices, links and reads the four
    /// uniform locations (the three matrices and the two lighting arrays). A compile or link error throws with the driver's log.</summary>
    public static EnbOpenGlDX8Program Create(EnbGlApi gl)
    {
        var result = new EnbOpenGlDX8Program(gl);
        result.Link(gl);
        return result;
    }

    /// <summary>The program on this context: at the start, and again on another one in place of a lost one.</summary>
    internal void Link(EnbGlApi gl)
    {
        bool es = gl.Version?.Contains("OpenGL ES", StringComparison.Ordinal) ?? false;
        _gl = gl;
        int vertex = gl.CreateShader(GlVertexShader);
        if (gl.CompileShaderAndGetError(vertex, es ? EsVertex : CoreVertex) is { } vertexError)
            throw new InvalidOperationException("EnbOpenGlDX8Program vertex shader: " + vertexError);
        int fragment = gl.CreateShader(GlFragmentShader);
        if (gl.CompileShaderAndGetError(fragment, es ? EsFragment : CoreFragment) is { } fragmentError)
            throw new InvalidOperationException("EnbOpenGlDX8Program fragment shader: " + fragmentError);
        int program = gl.CreateProgram();
        gl.AttachShader(program, vertex);
        gl.AttachShader(program, fragment);
        gl.BindAttribLocationString(program, EnbOpenGlDX8Device.PositionAttribute, "aPosition");
        gl.BindAttribLocationString(program, EnbOpenGlDX8Device.NormalAttribute, "aNormal");
        gl.BindAttribLocationString(program, EnbOpenGlDX8Device.DiffuseAttribute, "aDiffuse");
        gl.BindAttribLocationString(program, EnbOpenGlDX8Device.SpecularAttribute, "aSpecular");
        gl.BindAttribLocationString(program, EnbOpenGlDX8Device.TexCoordAttribute, "aTexCoord");
        for (int i = 1; i < 8; i++) gl.BindAttribLocationString(program, EnbOpenGlDX8Device.TexCoordAttribute + i, "aTexCoord" + i);
        if (gl.LinkProgramAndGetError(program) is { } linkError)
            throw new InvalidOperationException("EnbOpenGlDX8Program link: " + linkError);
        Program = program;
        WorldLocation = gl.GetUniformLocationString(program, "uWorld");
        ViewLocation = gl.GetUniformLocationString(program, "uView");
        ProjectionLocation = gl.GetUniformLocationString(program, "uProjection");
        LightingLocation = gl.GetUniformLocationString(program, "uLighting");
        LightsLocation = gl.GetUniformLocationString(program, "uLights");
        StagesLocation = gl.GetUniformLocationString(program, "uStages");
        BumpLocation = gl.GetUniformLocationString(program, "uBump");
        TexTransformLocation = gl.GetUniformLocationString(program, "uTexTransform");
        TexGenLocation = gl.GetUniformLocationString(program, "uTexGen");
        TexGenStateLocation = gl.GetUniformLocationString(program, "uTexGenState");
        ClipLocation = gl.GetUniformLocationString(program, "uClip");
        PixelLocation = gl.GetUniformLocationString(program, "uPixel");
        gl.UseProgram(program);
        gl.Uniform1i(gl.GetUniformLocationString(program, "uSampler0"), 0);
        gl.Uniform1i(gl.GetUniformLocationString(program, "uSampler1"), 1);
        gl.Uniform1i(gl.GetUniformLocationString(program, "uCube0"), EnbOpenGlDX8Device.ProgramStages);
        gl.Uniform1i(gl.GetUniformLocationString(program, "uCube1"), EnbOpenGlDX8Device.ProgramStages + 1);
    }

    /// <summary>The adapter writing this program's uniforms; SetVertexShader of an FVF code binds this program again after a
    /// vs.1.1 program.</summary>
    public EnbOpenGlDX8Device CreateDevice()
        => new(_gl, WorldLocation, ViewLocation, ProjectionLocation, LightingLocation, LightsLocation, StagesLocation,
            TexTransformLocation, TexGenLocation, TexGenStateLocation, Program, ClipLocation, PixelLocation) { OwnProgram = this };
}
