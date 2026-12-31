using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using EnbNext.Rendering.OpenGL;

namespace EnbNext.Engine;

/// <summary>A Direct3D 8 programmable vertex shader (vs.1.0 / vs.1.1) as the D3D8-over-GL adapter runs it: the tokenized
/// program CreateVertexShader received (the walled D3DXAssembleShader 008E89DB output) and its stream declaration,
/// translated to one GLSL statement per vs.1.1 instruction over the D3D8 register file (v0..v15 from the declaration,
/// r0..r11, c0..c95 = uC with SetVertexShaderConstant, a0.x, oPos / oD0 / oD1 / oT0..oT7 / oFog / oPts) with the D3D8
/// instruction semantics (the d3d* GLSL helpers: dp3 / dp4 summed left to right, rcp / rsq with their 1.0 and 0.0 special
/// cases (+infinity), log / logp with -FLT_MAX at 0, expp / logp with the low 8 mantissa bits cleared, lit with the power
/// clamped to +-127.9961, dst, min (src0 &lt; src1) / max (src0 &gt;= src1) as selections, slt / sge, frc, the m4x4 / m4x3
/// / m3x4 / m3x3 / m3x2 macros over consecutive registers, a0 = floor(x) for vs.1.1). The pixel side is the adapter's
/// fixed-function texture stages (EnbOpenGlDX8Program.FragmentMain): oD0 and oD1 reach them saturated, oD1 only with
/// SPECULARENABLE, and each program stage's coordinate is the oT set of its TEXCOORDINDEX (with D3DTTFF_PROJECTED the
/// divide by its last counted component; the texture transforms do not apply to shader output). A token the translation
/// does not know throws NotSupportedException (the D3D8 runtime refuses such a program: D3DERR_INVALIDCALL).</summary>
public sealed class EnbOpenGlVs11Shader
{
    /// <summary>The vs.1.1 constant registers (D3DCAPS8.MaxVertexShaderConst of the adapter).</summary>
    public const int MaxConstants = 96;
    private const int MaxInputs = 16, MaxTemps = 12, MaxTexCoords = 8;
    private const int GlVertexShader = 0x8B31, GlFragmentShader = 0x8B30;

    /// <summary>A declared input: register vN, D3DVSDT type (0 FLOAT1, 1 FLOAT2, 2 FLOAT3, 3 FLOAT4, 4 D3DCOLOR, 5 UBYTE4,
    /// 6 SHORT2, 7 SHORT4) and its byte offset in stream 0's vertex.</summary>
    public readonly record struct Element(int Register, int Type, int Offset);

    private readonly List<string> _statements = [];

    /// <summary>Stream 0's inputs in declaration order.</summary>
    public Element[] Elements { get; private set; } = [];
    /// <summary>A bit for each declared vN.</summary>
    public uint InputMask
    {
        get
        {
            uint mask = 0;
            foreach (var element in Elements) mask |= 1u << element.Register;
            return mask;
        }
    }
    /// <summary>The D3DVSD_CONSTMEM constants of the declaration, loaded into the constant registers at SetVertexShader.</summary>
    public (int Register, Vector4 Value)[] DeclaredConstants { get; private set; } = [];
    /// <summary>The GLSL statement of each instruction, in program order (a nop is an empty statement).</summary>
    public IReadOnlyList<string> Statements => _statements;

    /// <summary>The linked GL program (0 before Link).</summary>
    public int Program;
    /// <summary>uC, uTexGen, uVsState (y +infinity, z -FLT_MAX, w how far a colour may go above 1), uStages, uBump, uSampler0, uSampler1, uCube0, uCube1, uClip, uPixel.</summary>
    public int ConstantsLocation = -1, TexGenLocation = -1, StateLocation = -1, StagesLocation = -1, BumpLocation = -1, Sampler0Location = -1, Sampler1Location = -1,
        Cube0Location = -1, Cube1Location = -1, ClipLocation = -1, PixelLocation = -1;

    private static readonly (string Name, int Sources)[] Opcodes = BuildOpcodes();

    private static (string, int)[] BuildOpcodes()
    {
        var table = new (string, int)[0x50];
        table[0x00] = ("nop", 0); table[0x01] = ("mov", 1); table[0x02] = ("add", 2); table[0x03] = ("sub", 2);
        table[0x04] = ("mad", 3); table[0x05] = ("mul", 2); table[0x06] = ("rcp", 1); table[0x07] = ("rsq", 1);
        table[0x08] = ("dp3", 2); table[0x09] = ("dp4", 2); table[0x0A] = ("min", 2); table[0x0B] = ("max", 2);
        table[0x0C] = ("slt", 2); table[0x0D] = ("sge", 2); table[0x0E] = ("exp", 1); table[0x0F] = ("log", 1);
        table[0x10] = ("lit", 1); table[0x11] = ("dst", 2); table[0x13] = ("frc", 1); table[0x14] = ("m4x4", 2);
        table[0x15] = ("m4x3", 2); table[0x16] = ("m3x4", 2); table[0x17] = ("m3x3", 2); table[0x18] = ("m3x2", 2);
        table[0x4E] = ("expp", 1); table[0x4F] = ("logp", 1);
        return table;
    }

    /// <summary>Parses the declaration and the function tokens and translates the program (no GL work).</summary>
    public static EnbOpenGlVs11Shader Translate(uint[] declaration, byte[] function)
    {
        var shader = new EnbOpenGlVs11Shader();
        shader.ParseDeclaration(declaration);
        shader.TranslateFunction(MemoryMarshal.Cast<byte, uint>(function));
        return shader;
    }

    // D3DVSD tokens: type in bits 29..31 (0 NOP, 1 STREAM, 2 STREAMDATA, 3 TESSELLATOR, 4 CONSTMEM, 5 EXT, 7 END).
    private void ParseDeclaration(uint[] declaration)
    {
        int stream = -1, offset = 0;
        for (int i = 0; i < declaration.Length; i++)
        {
            uint token = declaration[i];
            if (token == 0xFFFFFFFF) return;
            switch (token >> 29)
            {
                case 0: break;
                case 1:
                    if ((token & 0x10000000) != 0) throw new NotSupportedException("D3DVSD_STREAM_TESS has no adapter mapping");
                    stream = (int)(token & 0xF);
                    if (stream != 0) throw new NotSupportedException($"vertex stream {stream}: the adapter binds stream 0 only");
                    offset = 0;
                    break;
                case 2:
                    if (stream < 0) throw new NotSupportedException("D3DVSD_REG before D3DVSD_STREAM");
                    if ((token & 0x10000000) != 0) { offset += 4 * (int)((token >> 16) & 0xF); break; }
                    int register = (int)(token & 0x1F), type = (int)((token >> 16) & 0xF);
                    if (register >= MaxInputs) throw new NotSupportedException($"D3DVSD_REG v{register}");
                    Elements = [.. Elements, new Element(register, type, offset)];
                    offset += type switch
                    {
                        0 => 4, 1 => 8, 2 => 12, 3 => 16, 4 or 5 or 6 => 4, 7 => 8,
                        _ => throw new NotSupportedException($"D3DVSDT {type}"),
                    };
                    break;
                case 4:
                {
                    int count = (int)((token >> 25) & 0xF), address = (int)(token & 0x7F);
                    if (address + count > MaxConstants) throw new NotSupportedException($"D3DVSD_CONST c{address}, {count} registers");
                    if (i + count * 4 >= declaration.Length) throw new NotSupportedException("vertex declaration cut off in its constants");
                    for (int c = 0; c < count; c++, i += 4)
                        DeclaredConstants = [.. DeclaredConstants, (address + c, new Vector4(
                            BitConverter.UInt32BitsToSingle(declaration[i + 1]), BitConverter.UInt32BitsToSingle(declaration[i + 2]),
                            BitConverter.UInt32BitsToSingle(declaration[i + 3]), BitConverter.UInt32BitsToSingle(declaration[i + 4])))];
                    break;
                }
                default: throw new NotSupportedException($"D3DVSD token 0x{token:X8} has no adapter mapping");
            }
        }
        throw new NotSupportedException("vertex declaration without D3DVSD_END");
    }

    private void TranslateFunction(ReadOnlySpan<uint> tokens)
    {
        if (tokens.Length == 0 || (tokens[0] & 0xFFFF0000) != 0xFFFE0000 || (tokens[0] & 0xFFFF) is not (0x0100 or 0x0101))
            throw new NotSupportedException($"vertex shader version token 0x{(tokens.Length > 0 ? tokens[0] : 0):X8}: the adapter runs vs.1.0 / vs.1.1");
        int i = 1;
        while (true)
        {
            if (i >= tokens.Length) throw new NotSupportedException("vertex shader without its end token");
            uint token = tokens[i];
            uint op = token & 0xFFFF;
            if (op == 0xFFFF) return;
            if (op == 0xFFFE) { i += 1 + (int)((token >> 16) & 0x7FFF); continue; }
            if (op >= Opcodes.Length || Opcodes[op].Name is null) throw new NotSupportedException($"vs.1.1 opcode 0x{op:X}");
            var (name, sources) = Opcodes[op];
            if (op == 0) { _statements.Add(";"); i++; continue; }
            if (i + 1 + sources >= tokens.Length) throw new NotSupportedException("vertex shader cut off in an instruction");
            uint dest = tokens[i + 1];
            var src = new uint[sources];
            for (int s = 0; s < sources; s++) src[s] = tokens[i + 2 + s];
            _statements.Add(Statement(name, dest, src));
            i += 2 + sources;
        }
    }

    private string Statement(string name, uint dest, uint[] src)
    {
        string S(int k) => "(" + Source(src[k], 0) + ")";
        string Row(int k, int row) => Source(src[k], row);
        string expr = name switch
        {
            "mov" => S(0),
            "add" => $"{S(0)} + {S(1)}",
            "sub" => $"{S(0)} - {S(1)}",
            "mul" => $"{S(0)} * {S(1)}",
            "mad" => $"{S(0)} * {S(1)} + {S(2)}",
            "dp3" => $"vec4(d3dDp3({S(0)}, {S(1)}))",
            "dp4" => $"vec4(d3dDp4({S(0)}, {S(1)}))",
            "rcp" => $"vec4(d3dRcp({S(0)}.w))",
            "rsq" => $"vec4(d3dRsq({S(0)}.w))",
            "exp" => $"vec4(exp2({S(0)}.w))",
            "log" => $"vec4(d3dLog({S(0)}.w))",
            "expp" => $"d3dExpp({S(0)}.w)",
            "logp" => $"d3dLogp({S(0)}.w)",
            "lit" => $"d3dLit({S(0)})",
            "dst" => $"d3dDst({S(0)}, {S(1)})",
            "min" => $"d3dMin({S(0)}, {S(1)})",
            "max" => $"d3dMax({S(0)}, {S(1)})",
            "slt" => $"vec4(lessThan({S(0)}, {S(1)}))",
            "sge" => $"vec4(greaterThanEqual({S(0)}, {S(1)}))",
            "frc" => $"{S(0)} - floor({S(0)})",
            "m4x4" => $"vec4(d3dDp4({S(0)}, {Row(1, 0)}), d3dDp4({S(0)}, {Row(1, 1)}), d3dDp4({S(0)}, {Row(1, 2)}), d3dDp4({S(0)}, {Row(1, 3)}))",
            "m4x3" => $"vec4(d3dDp4({S(0)}, {Row(1, 0)}), d3dDp4({S(0)}, {Row(1, 1)}), d3dDp4({S(0)}, {Row(1, 2)}), 0.0)",
            "m3x4" => $"vec4(d3dDp3({S(0)}, {Row(1, 0)}), d3dDp3({S(0)}, {Row(1, 1)}), d3dDp3({S(0)}, {Row(1, 2)}), d3dDp3({S(0)}, {Row(1, 3)}))",
            "m3x3" => $"vec4(d3dDp3({S(0)}, {Row(1, 0)}), d3dDp3({S(0)}, {Row(1, 1)}), d3dDp3({S(0)}, {Row(1, 2)}), 0.0)",
            "m3x2" => $"vec4(d3dDp3({S(0)}, {Row(1, 0)}), d3dDp3({S(0)}, {Row(1, 1)}), 0.0, 0.0)",
            _ => throw new NotSupportedException($"vs.1.1 instruction {name}"),
        };
        return Destination(dest, name, expr);
    }

    // Destination parameter: register number bits 0..10, write mask 16..19, result modifier 20..23 and shift 24..27 (none in
    // a vertex shader), register type 28..30.
    private static string Destination(uint token, string name, string expr)
    {
        int number = (int)(token & 0x7FF), type = (int)((token >> 28) & 7), mask = (int)((token >> 16) & 0xF);
        if ((token & 0x0FF03800) != 0) throw new NotSupportedException($"vs.1.1 destination 0x{token:X8}: modifier or relative address");
        if (mask == 0) throw new NotSupportedException($"vs.1.1 destination 0x{token:X8} writes nothing");
        string letters = "";
        for (int c = 0; c < 4; c++) if ((mask & (1 << c)) != 0) letters += "xyzw"[c];
        switch (type)
        {
            case 0:
                if (number >= MaxTemps) throw new NotSupportedException($"r{number}");
                return $"r{number}.{letters} = ({expr}).{letters};";
            case 3:
                if (number != 0 || mask != 1 || name != "mov") throw new NotSupportedException($"vs.1.1 address register write 0x{token:X8}");
                return $"a0 = int(floor(({expr}).x));";
            case 4:
                switch (number)
                {
                    case 0: return $"oPos.{letters} = ({expr}).{letters};";
                    case 1 or 2:
                        // Only x counts; "mov oFog, r0" assembles with all four channels.
                        if ((mask & 1) == 0) throw new NotSupportedException($"vs.1.1 scalar output 0x{token:X8}");
                        return $"{(number == 1 ? "oFog" : "oPts")} = ({expr}).x;";
                    default: throw new NotSupportedException($"vs.1.1 rasterizer output {number}");
                }
            case 5:
                if (number > 1) throw new NotSupportedException($"oD{number}");
                return $"oD{number}.{letters} = ({expr}).{letters};";
            case 6:
                if (number >= MaxTexCoords) throw new NotSupportedException($"oT{number}");
                return $"oT[{number}].{letters} = ({expr}).{letters};";
            default: throw new NotSupportedException($"vs.1.1 destination register type {type}");
        }
    }

    // Source parameter: register number bits 0..10, relative addressing (a0.x) bit 13, swizzle 16..23, modifier 24..27
    // (vertex shaders: none or negate), register type 28..30. A matrix macro's row k reads register number + k.
    private string Source(uint token, int row)
    {
        int number = (int)(token & 0x7FF) + row, type = (int)((token >> 28) & 7), modifier = (int)((token >> 24) & 0xF);
        bool relative = (token & 0x2000) != 0;
        if ((token & 0x1800) != 0 || modifier > 1) throw new NotSupportedException($"vs.1.1 source 0x{token:X8}");
        string register;
        switch (type)
        {
            case 0:
                if (number >= MaxTemps || relative) throw new NotSupportedException($"vs.1.1 source r{number}");
                register = $"r{number}";
                break;
            case 1:
                if (relative || !Array.Exists(Elements, e => e.Register == number)) throw new NotSupportedException($"vs.1.1 source v{number}: not declared");
                register = $"v{number}";
                break;
            case 2:
                if (relative) register = $"d3dC(a0 + {number})";
                else if (number >= MaxConstants) throw new NotSupportedException($"vs.1.1 source c{number}");
                else register = $"uC[{number}]";
                break;
            default: throw new NotSupportedException($"vs.1.1 source register type {type}");
        }
        uint swizzle = (token >> 16) & 0xFF;
        var swz = new StringBuilder(4);
        for (int c = 0; c < 4; c++) swz.Append("xyzw"[(int)((swizzle >> (2 * c)) & 3)]);
        return (modifier == 1 ? "-" : "") + register + "." + swz;
    }

    // The D3D8 semantics the statements call (see the class summary).
    private const string Helpers =
        "uniform vec4 uC[96];\nuniform vec4 uTexGen[2];\nuniform vec4 uVsState;\n" +
        "vec4 d3dC(int i){ return (i >= 0 && i < 96) ? uC[i] : vec4(0.0); }\n" +
        "float d3dDp3(vec4 a, vec4 b){ return (a.x * b.x + a.y * b.y) + a.z * b.z; }\n" +
        "float d3dDp4(vec4 a, vec4 b){ return ((a.x * b.x + a.y * b.y) + a.z * b.z) + a.w * b.w; }\n" +
        "float d3dRcp(float w){ return w == 1.0 ? 1.0 : (w == 0.0 ? uVsState.y : 1.0 / w); }\n" +
        "float d3dRsq(float w){ float v = abs(w); return v == 1.0 ? 1.0 : (v == 0.0 ? uVsState.y : 1.0 / sqrt(v)); }\n" +
        "float d3dLog(float w){ float v = abs(w); return v != 0.0 ? log2(v) : uVsState.z; }\n" +
        "float d3dExponent(float v){ float p = floor(log2(v)); float m = v * exp2(-p); if (m >= 2.0) p += 1.0; else if (m < 1.0) p -= 1.0; return p; }\n" +
        "float d3dTruncate8(float x){ if (x == 0.0) return 0.0; float q = exp2(d3dExponent(abs(x)) - 15.0); return sign(x) * (floor(abs(x) / q) * q); }\n" +
        "vec4 d3dExpp(float w){ float v = floor(w); return vec4(exp2(v), w - v, d3dTruncate8(exp2(w)), 1.0); }\n" +
        "vec4 d3dLogp(float w){ float v = abs(w); if (v == 0.0) return vec4(uVsState.z, 1.0, uVsState.z, 1.0); float p = d3dExponent(v); return vec4(p, v * exp2(-p), d3dTruncate8(log2(v)), 1.0); }\n" +
        "vec4 d3dLit(vec4 s){ vec4 d = vec4(1.0, 0.0, 0.0, 1.0); float power = s.w; if (power < -127.9961) power = -127.9961; else if (power > 127.9961) power = 127.9961;\n" +
        "    if (s.x > 0.0){ d.y = s.x; if (s.y > 0.0) d.z = pow(s.y, power); } return d; }\n" +
        "vec4 d3dDst(vec4 a, vec4 b){ return vec4(1.0, a.y * b.y, a.z, b.w); }\n" +
        "vec4 d3dMin(vec4 a, vec4 b){ return mix(b, a, lessThan(a, b)); }\n" +
        "vec4 d3dMax(vec4 a, vec4 b){ return mix(b, a, greaterThanEqual(a, b)); }\n" +
        "vec3 d3dStage(vec4 g, vec4 oT[8]){ vec4 t = oT[int(min(g.x, 7.0))]; float count = mod(g.z, 256.0);\n" +
        "    float q = (g.z >= 256.0 && count >= 1.0) ? (count == 4.0 ? t.w : (count == 3.0 ? t.z : (count == 2.0 ? t.y : t.x))) : 1.0;\n" +
        "    return vec3(t.xy, q); }\n" +
        "vec3 d3dCube(vec4 g, vec4 oT[8]){ return oT[int(min(g.x, 7.0))].xyz; }\n";

    // A D3DCOLOR lies in the vertex as B, G, R, A: it comes in under a name of its own, and vN is it in order.
    private const int ColorType = 4;
    private static string InputName(Element element)
        => (element.Type == ColorType ? "color" : "v") + element.Register.ToString(CultureInfo.InvariantCulture);

    /// <summary>The GLSL vertex shader (GLSL ES 3.00 or 1.50 core).</summary>
    public string VertexSource(bool es)
    {
        var text = new StringBuilder(es ? "#version 300 es\nprecision highp float;\n" : "#version 150\n");
        foreach (var element in Elements) text.Append("in vec4 ").Append(InputName(element)).Append(";\n");
        text.Append("out vec4 vDiffuse;\nout vec4 vSpecular;\nout vec3 vStage0;\nout vec3 vStage1;\nout vec3 vCube0;\nout vec3 vCube1;\nout float vFog;\n").Append(EnbOpenGlDX8Program.ClipGlsl).Append(Helpers);
        text.Append("void main(){\n");
        foreach (var element in Elements)
            if (element.Type == ColorType) text.Append(CultureInfo.InvariantCulture, $"    vec4 v{element.Register} = {InputName(element)}.zyxw;\n");
        for (int r = 0; r < MaxTemps; r++) text.Append("    vec4 r").Append(r.ToString(CultureInfo.InvariantCulture)).Append(" = vec4(0.0);\n");
        text.Append("    int a0 = 0;\n    vec4 oPos = vec4(0.0);\n    vec4 oD0 = vec4(1.0);\n    vec4 oD1 = vec4(0.0);\n");
        text.Append("    vec4 oT[8];\n    for (int t = 0; t < 8; t++) oT[t] = vec4(0.0);\n    float oFog = 0.0;\n    float oPts = 0.0;\n");
        foreach (string statement in _statements) text.Append("    ").Append(statement).Append('\n');
        text.Append("    gl_Position = d3dClip(oPos);\n");
        // With a vertex shader D3D8 takes the fog from oFog; a program that never writes it leaves it undefined there, and is
        // drawn without fog here.
        text.Append(_statements.Exists(s => s.StartsWith("oFog", StringComparison.Ordinal)) ? "    vFog = oFog;\n" : "    vFog = 1.0;\n");
        text.Append("    vec4 top = vec4(vec3(1.0 + uVsState.w), 1.0);\n    vDiffuse = clamp(oD0, vec4(0.0), top);\n");
        text.Append("    vSpecular = clamp(oD1, vec4(0.0), top);\n");
        text.Append("    vStage0 = d3dStage(uTexGen[0], oT);\n    vStage1 = d3dStage(uTexGen[1], oT);\n");
        text.Append("    vCube0 = d3dCube(uTexGen[0], oT);\n    vCube1 = d3dCube(uTexGen[1], oT);\n}\n");
        return text.ToString();
    }

    /// <summary>Compiles the vertex shader with the adapter's fixed-function pixel stages, binds each declared vN at
    /// attribute N, links, and reads the uniform locations. A compile or link error throws with the driver's log.</summary>
    public void Link(EnbGlApi gl)
    {
        bool es = gl.Version?.Contains("OpenGL ES", StringComparison.Ordinal) ?? false;
        int vertex = gl.CreateShader(GlVertexShader);
        if (gl.CompileShaderAndGetError(vertex, VertexSource(es)) is { } vertexError)
            throw new InvalidOperationException("EnbOpenGlVs11Shader vertex shader: " + vertexError);
        int fragment = gl.CreateShader(GlFragmentShader);
        string fragmentSource = (es ? EnbOpenGlDX8Program.EsFragmentHead : "#version 150\n") + EnbOpenGlDX8Program.FragmentMain;
        if (gl.CompileShaderAndGetError(fragment, fragmentSource) is { } fragmentError)
            throw new InvalidOperationException("EnbOpenGlVs11Shader fragment shader: " + fragmentError);
        int program = gl.CreateProgram();
        gl.AttachShader(program, vertex);
        gl.AttachShader(program, fragment);
        foreach (var element in Elements) gl.BindAttribLocationString(program, element.Register, InputName(element));
        if (gl.LinkProgramAndGetError(program) is { } linkError)
            throw new InvalidOperationException("EnbOpenGlVs11Shader link: " + linkError);
        gl.DeleteShader(vertex);
        gl.DeleteShader(fragment);
        Program = program;
        ConstantsLocation = gl.GetUniformLocationString(program, "uC");
        ClipLocation = gl.GetUniformLocationString(program, "uClip");
        PixelLocation = gl.GetUniformLocationString(program, "uPixel");
        TexGenLocation = gl.GetUniformLocationString(program, "uTexGen");
        StateLocation = gl.GetUniformLocationString(program, "uVsState");
        StagesLocation = gl.GetUniformLocationString(program, "uStages");
        BumpLocation = gl.GetUniformLocationString(program, "uBump");
        Sampler0Location = gl.GetUniformLocationString(program, "uSampler0");
        Sampler1Location = gl.GetUniformLocationString(program, "uSampler1");
        Cube0Location = gl.GetUniformLocationString(program, "uCube0");
        Cube1Location = gl.GetUniformLocationString(program, "uCube1");
    }
}
