using System.Numerics;
using System.Runtime.InteropServices;

namespace EnbNext.Net7.Tests;

/// <summary>The D3D8-over-GL adapter runs the D3D8 vs.1.1 vertex shaders. Each program the live shader types assemble at
/// device create (00A10090's Bump Diffuse mode 1 and 00A12C10's Bump Specular, through the walled D3DXAssembleShader)
/// translates to one GLSL statement per instruction, and a known vertex run through the D3D8 vs.1.1 reference semantics
/// (D3D8Reference below, the D3D8 SDK's instruction definitions) gives the lighting the programs compute; SetVertexShader
/// with the handle binds the program, the draw binds the declared inputs and the constants, an FVF binds the fixed-function
/// program again; DeleteVertexShader deletes it. And the shader-mesh teardown 00A07CF0 at device destroy: 00A07E60's
/// shutdowns delete both live programs (00A0F300: SetVertexShader(0x42), DeleteVertexShader) and DAT_00C406C4 goes. The GL
/// context here is the recording fake: the GLSL is checked as text, not run.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbGlVertexShaderTests
{
    /// <summary>The fake context's uniform locations by name (glGetUniformLocation).</summary>
    internal static int Location(string name) => name switch
    {
        "uC" => 30, "uTexGen" => 31, "uVsState" => 32, "uStages" => 33, "uSampler0" => 34, "uSampler1" => 35, "uClip" => 36, "uPixel" => 37, _ => -1,
    };

    // ---- the D3D8 vs.1.1 reference (the D3D8 SDK's instruction pseudo-code, float, from the tokens) ----
    internal sealed class Machine
    {
        public readonly Vector4[] V = new Vector4[16], C = new Vector4[96], R = new Vector4[12], OT = new Vector4[8];
        public Vector4 OPos, OD0, OD1;
        public float OFog, OPts;
        public int A0;
    }

    internal static class D3D8Reference
    {
        private static float Get(Vector4 v, int c) => c switch { 0 => v.X, 1 => v.Y, 2 => v.Z, _ => v.W };
        private static Vector4 Map(Vector4 a, Func<float, float> f) => new(f(a.X), f(a.Y), f(a.Z), f(a.W));
        private static Vector4 Zip(Vector4 a, Vector4 b, Func<float, float, float> f) => new(f(a.X, b.X), f(a.Y, b.Y), f(a.Z, b.Z), f(a.W, b.W));
        private static float Dp3(Vector4 a, Vector4 b) => (a.X * b.X + a.Y * b.Y) + a.Z * b.Z;
        private static float Dp4(Vector4 a, Vector4 b) => ((a.X * b.X + a.Y * b.Y) + a.Z * b.Z) + a.W * b.W;
        private static float Mask8(float f) => BitConverter.UInt32BitsToSingle(BitConverter.SingleToUInt32Bits(f) & 0xFFFFFF00);

        private static Vector4 Read(Machine m, uint token, int row)
        {
            int n = (int)(token & 0x7FF) + row, type = (int)((token >> 28) & 7);
            Vector4 v;
            if (type == 0) v = m.R[n];
            else if (type == 1) v = m.V[n];
            else
            {
                if ((token & 0x2000) != 0) n += m.A0;
                v = n is >= 0 and < 96 ? m.C[n] : Vector4.Zero;
            }
            uint s = (token >> 16) & 0xFF;
            var r = new Vector4(Get(v, (int)(s & 3)), Get(v, (int)((s >> 2) & 3)), Get(v, (int)((s >> 4) & 3)), Get(v, (int)((s >> 6) & 3)));
            return ((token >> 24) & 0xF) == 1 ? -r : r;
        }

        private static void Write(Machine m, uint token, Vector4 r)
        {
            int n = (int)(token & 0x7FF), type = (int)((token >> 28) & 7), mask = (int)((token >> 16) & 0xF);
            Vector4 Merge(Vector4 old) => new((mask & 1) != 0 ? r.X : old.X, (mask & 2) != 0 ? r.Y : old.Y, (mask & 4) != 0 ? r.Z : old.Z, (mask & 8) != 0 ? r.W : old.W);
            switch (type)
            {
                case 0: m.R[n] = Merge(m.R[n]); break;
                case 3: m.A0 = (int)MathF.Floor(r.X); break;
                case 4: if (n == 0) m.OPos = Merge(m.OPos); else if (n == 1) m.OFog = r.X; else m.OPts = r.X; break;
                case 5: if (n == 0) m.OD0 = Merge(m.OD0); else m.OD1 = Merge(m.OD1); break;
                case 6: m.OT[n] = Merge(m.OT[n]); break;
            }
        }

        public static int Run(uint[] t, Machine m)
        {
            int count = 0;
            for (int i = 1; ; )
            {
                uint token = t[i], op = token & 0xFFFF;
                if (op == 0xFFFF) return count;
                if (op == 0xFFFE) { i += 1 + (int)((token >> 16) & 0x7FFF); continue; }
                count++;
                if (op == 0) { i++; continue; }
                int n = op switch { 1 or 6 or 7 or 0xE or 0xF or 0x10 or 0x13 or 0x4E or 0x4F => 1, 4 => 3, _ => 2 };
                Vector4 a = Read(m, t[i + 2], 0), b = n > 1 ? Read(m, t[i + 3], 0) : default, c = n > 2 ? Read(m, t[i + 4], 0) : default;
                Vector4 Row(int k) => Read(m, t[i + 3], k);
                Vector4 r = op switch
                {
                    1 => a,
                    2 => a + b,
                    3 => a - b,
                    4 => a * b + c,
                    5 => a * b,
                    6 => new Vector4(a.W == 1f ? 1f : a.W == 0f ? float.PositiveInfinity : 1f / a.W),
                    7 => new Vector4(MathF.Abs(a.W) == 1f ? 1f : a.W == 0f ? float.PositiveInfinity : 1f / MathF.Sqrt(MathF.Abs(a.W))),
                    8 => new Vector4(Dp3(a, b)),
                    9 => new Vector4(Dp4(a, b)),
                    0xA => Zip(a, b, (x, y) => x < y ? x : y),
                    0xB => Zip(a, b, (x, y) => x >= y ? x : y),
                    0xC => Zip(a, b, (x, y) => x < y ? 1f : 0f),
                    0xD => Zip(a, b, (x, y) => x >= y ? 1f : 0f),
                    0xE => new Vector4((float)Math.Pow(2, a.W)),
                    0xF => new Vector4(MathF.Abs(a.W) != 0f ? (float)(Math.Log(MathF.Abs(a.W)) / Math.Log(2)) : -float.MaxValue),
                    0x10 => Lit(a),
                    0x11 => new Vector4(1f, a.Y * b.Y, a.Z, b.W),
                    0x13 => Map(a, x => x - MathF.Floor(x)),
                    0x14 => new Vector4(Dp4(a, Row(0)), Dp4(a, Row(1)), Dp4(a, Row(2)), Dp4(a, Row(3))),
                    0x15 => new Vector4(Dp4(a, Row(0)), Dp4(a, Row(1)), Dp4(a, Row(2)), 0f),
                    0x16 => new Vector4(Dp3(a, Row(0)), Dp3(a, Row(1)), Dp3(a, Row(2)), Dp3(a, Row(3))),
                    0x17 => new Vector4(Dp3(a, Row(0)), Dp3(a, Row(1)), Dp3(a, Row(2)), 0f),
                    0x18 => new Vector4(Dp3(a, Row(0)), Dp3(a, Row(1)), 0f, 0f),
                    0x4E => Expp(a.W),
                    0x4F => Logp(a.W),
                    _ => throw new NotSupportedException($"opcode {op:X}"),
                };
                Write(m, t[i + 1], r);
                i += 2 + n;
            }
        }

        private static Vector4 Lit(Vector4 s)
        {
            var d = new Vector4(1f, 0f, 0f, 1f);
            float power = s.W;
            const float MaxPower = 127.9961f;
            if (power < -MaxPower) power = -MaxPower; else if (power > MaxPower) power = MaxPower;
            if (s.X > 0f) { d.Y = s.X; if (s.Y > 0f) d.Z = (float)Math.Pow(s.Y, power); }
            return d;
        }

        private static Vector4 Expp(float w)
        {
            float v = MathF.Floor(w);
            return new Vector4((float)Math.Pow(2, v), w - v, Mask8((float)Math.Pow(2, w)), 1f);
        }

        private static Vector4 Logp(float w)
        {
            float v = MathF.Abs(w);
            if (v == 0f) return new Vector4(-float.MaxValue, 1f, -float.MaxValue, 1f);
            uint bits = BitConverter.SingleToUInt32Bits(v);
            return new Vector4((int)(bits >> 23) - 127, BitConverter.UInt32BitsToSingle((bits & 0x7FFFFF) | 0x3F800000),
                Mask8((float)(Math.Log(v) / Math.Log(2))), 1f);
        }
    }

    // ---- token builders for the hand-written programs ----
    private static uint Dst(int type, int n, int mask = 0xF) => 0x80000000u | (uint)type << 28 | (uint)mask << 16 | (uint)n;
    private static uint Src(int type, int n, uint swizzle = 0xE4, bool negate = false, bool relative = false)
        => 0x80000000u | (uint)type << 28 | (negate ? 1u : 0u) << 24 | swizzle << 16 | (relative ? 0x2000u : 0u) | (uint)n;
    private const uint W = 0xFF, X = 0x00;
    private static byte[] Bytes(params uint[] tokens) => MemoryMarshal.AsBytes(tokens.AsSpan()).ToArray();
    private static readonly uint[] Float4At0 = [0x20000000, 0x40030000, 0xFFFFFFFF];

    [Fact]
    public void EveryVs11InstructionTranslatesToOneGlslStatement()
    {
        uint[] program =
        [
            0xFFFE0101,
            0x01, Dst(0, 0), Src(1, 0),                                     // mov r0, v0
            0x02, Dst(0, 1), Src(0, 0), Src(2, 3, negate: true),            // add r1, r0, -c3
            0x03, Dst(0, 1, 1), Src(0, 1), Src(2, 4, X),                    // sub r1.x, r1, c4.x
            0x04, Dst(0, 2), Src(0, 0), Src(2, 5), Src(0, 1),               // mad r2, r0, c5, r1
            0x05, Dst(0, 2, 2), Src(0, 2), Src(0, 2),                       // mul r2.y, r2, r2
            0x06, Dst(0, 3, 8), Src(0, 2, W),                               // rcp r3.w, r2.w
            0x07, Dst(0, 3, 1), Src(0, 2, X),                               // rsq r3.x, r2.x
            0x08, Dst(0, 4, 1), Src(0, 0), Src(2, 6),                       // dp3 r4.x, r0, c6
            0x09, Dst(0, 4, 2), Src(0, 0), Src(2, 6),                       // dp4 r4.y, r0, c6
            0x0A, Dst(0, 5), Src(0, 0), Src(0, 1),                          // min r5, r0, r1
            0x0B, Dst(0, 5), Src(0, 5), Src(2, 7),                          // max r5, r5, c7
            0x0C, Dst(0, 6), Src(0, 0), Src(0, 1),                          // slt r6, r0, r1
            0x0D, Dst(0, 6), Src(0, 0), Src(0, 1),                          // sge r6, r0, r1
            0x0E, Dst(0, 7, 1), Src(0, 0, W),                               // exp r7.x, r0.w
            0x0F, Dst(0, 7, 2), Src(0, 0, W),                               // log r7.y, r0.w
            0x10, Dst(0, 8), Src(0, 0),                                     // lit r8, r0
            0x11, Dst(0, 8), Src(0, 0), Src(0, 1),                          // dst r8, r0, r1
            0x13, Dst(0, 9, 3), Src(0, 0),                                  // frc r9.xy, r0
            0x4E, Dst(0, 10), Src(0, 0, W),                                 // expp r10, r0.w
            0x4F, Dst(0, 11), Src(0, 0, W),                                 // logp r11, r0.w
            0x01, Dst(3, 0, 1), Src(2, 8, X),                               // mov a0.x, c8.x
            0x01, Dst(0, 0), Src(2, 2, relative: true),                     // mov r0, c[a0.x + 2]
            0x14, Dst(4, 0), Src(1, 0), Src(2, 10),                         // m4x4 oPos, v0, c10
            0x15, Dst(6, 0, 7), Src(1, 0), Src(2, 14),                      // m4x3 oT0.xyz, v0, c14
            0x16, Dst(5, 0), Src(1, 0), Src(2, 20),                         // m3x4 oD0, v0, c20
            0x17, Dst(5, 1, 7), Src(1, 0), Src(2, 24),                      // m3x3 oD1.xyz, v0, c24
            0x18, Dst(6, 1, 3), Src(1, 0), Src(2, 27),                      // m3x2 oT1.xy, v0, c27
            0x01, Dst(4, 1, 1), Src(0, 0, X),                               // mov oFog.x, r0.x
            0x00,                                                           // nop
            0xFFFF,
        ];
        var shader = EnbOpenGlVs11Shader.Translate(Float4At0, Bytes(program));
        Assert.Equal(new EnbOpenGlVs11Shader.Element(0, 3, 0), Assert.Single(shader.Elements));
        Assert.Equal(new[]
        {
            "r0.xyzw = ((v0.xyzw)).xyzw;",
            "r1.xyzw = ((r0.xyzw) + (-uC[3].xyzw)).xyzw;",
            "r1.x = ((r1.xyzw) - (uC[4].xxxx)).x;",
            "r2.xyzw = ((r0.xyzw) * (uC[5].xyzw) + (r1.xyzw)).xyzw;",
            "r2.y = ((r2.xyzw) * (r2.xyzw)).y;",
            "r3.w = (vec4(d3dRcp((r2.wwww).w))).w;",
            "r3.x = (vec4(d3dRsq((r2.xxxx).w))).x;",
            "r4.x = (vec4(d3dDp3((r0.xyzw), (uC[6].xyzw)))).x;",
            "r4.y = (vec4(d3dDp4((r0.xyzw), (uC[6].xyzw)))).y;",
            "r5.xyzw = (d3dMin((r0.xyzw), (r1.xyzw))).xyzw;",
            "r5.xyzw = (d3dMax((r5.xyzw), (uC[7].xyzw))).xyzw;",
            "r6.xyzw = (vec4(lessThan((r0.xyzw), (r1.xyzw)))).xyzw;",
            "r6.xyzw = (vec4(greaterThanEqual((r0.xyzw), (r1.xyzw)))).xyzw;",
            "r7.x = (vec4(exp2((r0.wwww).w))).x;",
            "r7.y = (vec4(d3dLog((r0.wwww).w))).y;",
            "r8.xyzw = (d3dLit((r0.xyzw))).xyzw;",
            "r8.xyzw = (d3dDst((r0.xyzw), (r1.xyzw))).xyzw;",
            "r9.xy = ((r0.xyzw) - floor((r0.xyzw))).xy;",
            "r10.xyzw = (d3dExpp((r0.wwww).w)).xyzw;",
            "r11.xyzw = (d3dLogp((r0.wwww).w)).xyzw;",
            "a0 = int(floor(((uC[8].xxxx)).x));",
            "r0.xyzw = ((d3dC(a0 + 2).xyzw)).xyzw;",
            "oPos.xyzw = (vec4(d3dDp4((v0.xyzw), uC[10].xyzw), d3dDp4((v0.xyzw), uC[11].xyzw), d3dDp4((v0.xyzw), uC[12].xyzw), d3dDp4((v0.xyzw), uC[13].xyzw))).xyzw;",
            "oT[0].xyz = (vec4(d3dDp4((v0.xyzw), uC[14].xyzw), d3dDp4((v0.xyzw), uC[15].xyzw), d3dDp4((v0.xyzw), uC[16].xyzw), 0.0)).xyz;",
            "oD0.xyzw = (vec4(d3dDp3((v0.xyzw), uC[20].xyzw), d3dDp3((v0.xyzw), uC[21].xyzw), d3dDp3((v0.xyzw), uC[22].xyzw), d3dDp3((v0.xyzw), uC[23].xyzw))).xyzw;",
            "oD1.xyz = (vec4(d3dDp3((v0.xyzw), uC[24].xyzw), d3dDp3((v0.xyzw), uC[25].xyzw), d3dDp3((v0.xyzw), uC[26].xyzw), 0.0)).xyz;",
            "oT[1].xy = (vec4(d3dDp3((v0.xyzw), uC[27].xyzw), d3dDp3((v0.xyzw), uC[28].xyzw), 0.0, 0.0)).xy;",
            "oFog = ((r0.xxxx)).x;",
            ";",
        }, shader.Statements);
        // The GLSL program declares the input at its register and calls the D3D8 helpers.
        string source = shader.VertexSource(es: true);
        Assert.Contains("in vec4 v0;", source, StringComparison.Ordinal);
        Assert.Contains("float d3dRcp(float w){ return w == 1.0 ? 1.0 : (w == 0.0 ? uVsState.y : 1.0 / w); }", source, StringComparison.Ordinal);
        // 0 to 1 as in D3D8, where uVsState.w is 0; more only with the high dynamic range of Next (NextGraphicsTests).
        Assert.Contains("vec4 top = vec4(vec3(1.0 + uVsState.w), 1.0);", source, StringComparison.Ordinal);
        Assert.Contains("vDiffuse = clamp(oD0, vec4(0.0), top);", source, StringComparison.Ordinal);
        Assert.Contains("vSpecular = clamp(oD1, vec4(0.0), top);", source, StringComparison.Ordinal);

        // The reference runs the same tokens (the D3D8 special cases of the helpers).
        var m = new Machine();
        m.V[0] = new Vector4(0f, 4f, -2f, 0f);
        m.C[8] = new Vector4(1.7f, 0f, 0f, 0f);
        m.C[3] = new Vector4(3f, 0f, 0f, 0f);
        Assert.Equal(shader.Statements.Count, D3D8Reference.Run(program, m));
        Assert.Equal(1, m.A0); // floor(1.7)
        Assert.Equal(-float.MaxValue, m.R[7].Y); // log of 0
        Assert.Equal(new Vector4(-float.MaxValue, 1f, -float.MaxValue, 1f), m.R[11]);
        Assert.Equal(new Vector4(1f, 0f, 1f, 1f), m.R[10]); // expp(0)
    }

    [Fact]
    public void UnknownTokensAreRefusedAtCreate()
    {
        // tex (a pixel shader instruction) and a saturated destination.
        Assert.Throws<NotSupportedException>(() => EnbOpenGlVs11Shader.Translate(Float4At0, Bytes(0xFFFE0101, 0x42, Dst(0, 0), 0xFFFF)));
        Assert.Throws<NotSupportedException>(() => EnbOpenGlVs11Shader.Translate(Float4At0, Bytes(0xFFFE0101, 0x01, Dst(0, 0) | 0x100000, Src(1, 0), 0xFFFF)));
        // An undeclared input, and a pixel shader version.
        Assert.Throws<NotSupportedException>(() => EnbOpenGlVs11Shader.Translate(Float4At0, Bytes(0xFFFE0101, 0x01, Dst(0, 0), Src(1, 3), 0xFFFF)));
        Assert.Throws<NotSupportedException>(() => EnbOpenGlVs11Shader.Translate(Float4At0, Bytes(0xFFFF0101, 0xFFFF)));
    }

    [Fact]
    public void SetVertexShaderBindsTheProgramAndAnFvfTheFixedFunctionProgramAgain()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((_, gl) =>
        {
            var device = new EnbOpenGlDX8Device(gl, 10, 11, 12, stagesLocation: 13, fixedProgram: 99);
            // D3DVSD_CONSTMEM(5, 1) with (1, 2, 3, 4) before the stream.
            uint[] declaration = [0x82000005, 0x3F800000, 0x40000000, 0x40400000, 0x40800000, 0x20000000, 0x40030000, 0xFFFFFFFF];
            uint handle = device.CreateVertexShader(declaration, Bytes(0xFFFE0101, 0x01, Dst(4, 0), Src(1, 0), 0xFFFF), 0);
            Assert.Equal(1u, handle & 1);
            var shader = device.VertexShaderProgram(handle)!;
            Assert.Contains($"BindAttribLocation {shader.Program} 0 v0", EnbOpenGlDX8DeviceTests.Calls);
            Assert.Equal((30, 31, 32, 33), (shader.ConstantsLocation, shader.TexGenLocation, shader.StateLocation, shader.StagesLocation));

            EnbOpenGlDX8DeviceTests.Calls.Clear();
            device.SetVertexShader(handle);
            Assert.Equal(new Vector4(1f, 2f, 3f, 4f), device.VertexShaderConstants[5]);
            Assert.Same(shader, device.CurrentVertexShader);
            var vb = device.CreateVertexBuffer(32, 0, 0, 0);
            var ib = device.CreateIndexBuffer(6, 0, 0x65, 0);
            device.SetStreamSource(0, vb, 16);
            device.SetIndices(ib, 1);
            device.SetRenderState(0x1D, 1);
            EnbOpenGlDX8DeviceTests.Calls.Clear();
            device.DrawIndexedPrimitive(4, 0, 2, 0, 1);
            Assert.Contains("VertexAttribPointer 0 4 1406 0 16 16", EnbOpenGlDX8DeviceTests.Calls);
            Assert.Contains("Uniform4fv 30 96 0", EnbOpenGlDX8DeviceTests.Calls);
            Assert.Contains("Uniform4fv 32 1 0", EnbOpenGlDX8DeviceTests.Calls); // the state vector
            Assert.Contains("Uniform4fv 33 4 1", EnbOpenGlDX8DeviceTests.Calls); // the stages, at the program's own location: MODULATE by a texture that is not there is off
            Assert.DoesNotContain(EnbOpenGlDX8DeviceTests.Calls, c => c.StartsWith("UniformMatrix4fv", StringComparison.Ordinal));
            Assert.Contains(EnbOpenGlDX8DeviceTests.Calls, c => c.StartsWith("DrawElements", StringComparison.Ordinal));

            EnbOpenGlDX8DeviceTests.Calls.Clear();
            device.SetVertexShader(0x112);
            Assert.Equal(new[] { "UseProgram 99" }, EnbOpenGlDX8DeviceTests.Calls);
            Assert.Null(device.CurrentVertexShader);
            device.SetVertexShader(0x112);
            Assert.Single(EnbOpenGlDX8DeviceTests.Calls);

            device.SetVertexShader(handle);
            device.DeleteVertexShader(handle);
            Assert.Contains($"DeleteProgram {shader.Program}", EnbOpenGlDX8DeviceTests.Calls);
            Assert.Null(device.CurrentVertexShader);
            // The deleted handle is D3DERR_INVALIDCALL to both: nothing reaches GL (EnbOpenGlDX8RefusedCallTests).
            int before = EnbOpenGlDX8DeviceTests.Calls.Count;
            device.SetVertexShader(handle);
            device.DeleteVertexShader(handle);
            Assert.Equal(before, EnbOpenGlDX8DeviceTests.Calls.Count);
            Assert.Null(device.CurrentVertexShader);
        });

    private static Vector4 Normalize3(Vector4 v)
    {
        var n = Vector3.Normalize(new Vector3(v.X, v.Y, v.Z));
        return new Vector4(n, 0f);
    }

    private static float Dp(Vector4 a, Vector4 b) => ((a.X * b.X + a.Y * b.Y) + a.Z * b.Z) + a.W * b.W;
    private static float Dp3(Vector4 a, Vector4 b) => (a.X * b.X + a.Y * b.Y) + a.Z * b.Z;

    private static void Near(Vector4 expected, Vector4 actual)
    {
        for (int i = 0; i < 4; i++)
        {
            float e = expected[i], a = actual[i];
            Assert.True(MathF.Abs(e - a) <= 1e-5f * MathF.Max(1f, MathF.Abs(e)), $"component {i}: expected {e}, got {a}");
        }
    }
}
