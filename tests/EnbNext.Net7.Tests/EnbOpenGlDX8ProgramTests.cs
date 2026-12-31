using System.Runtime.InteropServices;
using EnbNext.Engine;
using EnbNext.Rendering.OpenGL;

namespace EnbNext.Net7.Tests;

[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbOpenGlDX8ProgramTests
{
    private static readonly List<string> Calls = [];
    private static int nextName;
    private static nint text;

    [UnmanagedCallersOnly] private static nint String(int name) => text;
    [UnmanagedCallersOnly] private static void Unused() { }
    [UnmanagedCallersOnly] private static int Shader(int type) { Calls.Add($"CreateShader {type:X}"); return ++nextName; }
    [UnmanagedCallersOnly] private static int ProgramObject() { Calls.Add("CreateProgram"); return ++nextName; }
    [UnmanagedCallersOnly] private static void Status(int name, int what, int* value) => *value = 1;
    [UnmanagedCallersOnly] private static void Attach(int program, int shader) => Calls.Add($"AttachShader {program} {shader}");
    [UnmanagedCallersOnly] private static void Link(int program) => Calls.Add($"LinkProgram {program}");
    [UnmanagedCallersOnly] private static void Attribute(int program, int index, nint name) => Calls.Add($"BindAttribLocation {index} {Marshal.PtrToStringAnsi(name)}");
    [UnmanagedCallersOnly] private static int Uniform(int program, nint name) { Calls.Add($"GetUniformLocation {Marshal.PtrToStringAnsi(name)}"); return 20 + Calls.Count(c => c.StartsWith("GetUniformLocation", StringComparison.Ordinal)); }

    private static nint Resolve(string name) => name switch
    {
        "glGetString" => (nint)(delegate* unmanaged<int, nint>)&String,
        "glCreateShader" => (nint)(delegate* unmanaged<int, int>)&Shader,
        "glCreateProgram" => (nint)(delegate* unmanaged<int>)&ProgramObject,
        "glGetShaderiv" or "glGetProgramiv" => (nint)(delegate* unmanaged<int, int, int*, void>)&Status,
        "glAttachShader" => (nint)(delegate* unmanaged<int, int, void>)&Attach,
        "glLinkProgram" => (nint)(delegate* unmanaged<int, void>)&Link,
        "glBindAttribLocation" => (nint)(delegate* unmanaged<int, int, nint, void>)&Attribute,
        "glGetUniformLocation" => (nint)(delegate* unmanaged<int, nint, int>)&Uniform,
        _ => (nint)(delegate* unmanaged<void>)&Unused
    };

    [Fact]
    public void CreateBindsTheAttributesBeforeLinkingAndReadsTheUniforms()
    {
        text = Marshal.StringToHGlobalAnsi("");
        try
        {
            Calls.Clear(); nextName = 0;
            var program = EnbOpenGlDX8Program.Create(new EnbGlApi(new(EnbGlProfileType.OpenGL, 3, 2), Resolve));
            int link = Calls.IndexOf($"LinkProgram {program.Program}");
            Assert.True(link > 0);
            string[] names = ["aPosition", "aNormal", "aDiffuse", "aSpecular", "aTexCoord", "aTexCoord1", "aTexCoord2", "aTexCoord3", "aTexCoord4", "aTexCoord5", "aTexCoord6", "aTexCoord7"];
            for (int i = 0; i < names.Length; i++)
            {
                int at = Calls.IndexOf($"BindAttribLocation {i} {names[i]}");
                Assert.InRange(at, 0, link - 1);
            }
            Assert.Equal(["GetUniformLocation uWorld", "GetUniformLocation uView", "GetUniformLocation uProjection", "GetUniformLocation uLighting", "GetUniformLocation uLights",
                "GetUniformLocation uStages", "GetUniformLocation uBump", "GetUniformLocation uTexTransform", "GetUniformLocation uTexGen", "GetUniformLocation uTexGenState", "GetUniformLocation uClip", "GetUniformLocation uPixel",
                "GetUniformLocation uSampler0", "GetUniformLocation uSampler1", "GetUniformLocation uCube0", "GetUniformLocation uCube1"],
                Calls.Where(c => c.StartsWith("GetUniformLocation", StringComparison.Ordinal)));
            Assert.Equal((21, 22, 23, 24, 25), (program.WorldLocation, program.ViewLocation, program.ProjectionLocation, program.LightingLocation, program.LightsLocation));
            Assert.Equal((28, 29, 30), (program.TexTransformLocation, program.TexGenLocation, program.TexGenStateLocation));
            Assert.NotNull(program.CreateDevice());
        }
        finally { Marshal.FreeHGlobal(text); text = 0; }
    }
}
