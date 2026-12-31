using EnbNext.Engine;
using EnbNext.Rendering.OpenGL;
using EnbNext.RetailRender;
using System.Numerics;
using System.Runtime.InteropServices;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>A draw of the GL adapter builds its uniforms on the stack. The GL functions here do nothing and make nothing, so
/// what is counted is the adapter's own.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbOpenGlDX8NoAllocationTests
{
    private static int s_name;
    private static readonly nint s_text = Marshal.StringToHGlobalAnsi("");

    [UnmanagedCallersOnly] private static void Nothing() { }
    [UnmanagedCallersOnly] private static int One() => 1;
    [UnmanagedCallersOnly] private static nint Text(int name) => s_text;
    [UnmanagedCallersOnly] private static void Names(int n, int* names) { for (int i = 0; i < n; i++) names[i] = ++s_name; }
    [UnmanagedCallersOnly] private static void Integer(int name, int* value) => *value = 4096;
    [UnmanagedCallersOnly] private static void Status(int name, int what, int* value) => *value = 1;

    // A mapped buffer is written to, so it is a real block; a longer one is not mapped (0), and the adapter uploads it.
    private const int MapSize = 1 << 20;
    private static readonly nint s_mapped = Marshal.AllocHGlobal(MapSize);
    [UnmanagedCallersOnly] private static nint Map(int target, nint offset, nint size, int access) => size <= MapSize ? s_mapped : 0;
    [UnmanagedCallersOnly] private static byte Unmap(int target) => 1;

    internal static nint Resolve(string name) => name switch
    {
        "glMapBufferRange" => (nint)(delegate* unmanaged<int, nint, nint, int, nint>)&Map,
        "glUnmapBuffer" => (nint)(delegate* unmanaged<int, byte>)&Unmap,
        "glCreateProgram" or "glCreateShader" or "glGetUniformLocation" or "glGetAttribLocation"
            => (nint)(delegate* unmanaged<int>)&One,
        "glGetString" => (nint)(delegate* unmanaged<int, nint>)&Text,
        "glGenBuffers" or "glGenTextures" or "glGenFramebuffers" => (nint)(delegate* unmanaged<int, int*, void>)&Names,
        "glGetIntegerv" => (nint)(delegate* unmanaged<int, int*, void>)&Integer,
        "glGetShaderiv" or "glGetProgramiv" => (nint)(delegate* unmanaged<int, int, int*, void>)&Status,
        _ => (nint)(delegate* unmanaged<void>)&Nothing,
    };

    // vs.1.1: mov oPos, v0; the declaration gives v0 as FLOAT4 and constant 3.
    private static readonly uint[] Declaration = [0x20000000, 0x40030000, 0x82000003, 0x3F800000, 0, 0, 0, 0xFFFFFFFF];
    private static readonly byte[] Function = MemoryMarshal.AsBytes<uint>([0xFFFE0101, 0x00000001, 0xC00F0000, 0x90E40000, 0x0000FFFF]).ToArray();

    [Theory]
    [InlineData(false, 4u)]
    [InlineData(true, 4u)]
    [InlineData(false, 18u)]
    [InlineData(true, 18u)]
    [InlineData(true, 22u)]
    public void A_draw_allocates_nothing(bool programmable, uint op)
    {
        var gl = new EnbGlApi(new(EnbGlProfileType.OpenGLES, 3, 0), Resolve);
        var device = new EnbOpenGlDX8Device(gl, 10, 11, 12, 13, 14, 15, texTransformLocation: 20, texGenLocation: 21, texGenStateLocation: 22);
        device.SetStreamSource(0, device.CreateVertexBuffer(0x2C * 4, 0, 0x252, 0), 0x2C);
        device.SetIndices(device.CreateIndexBuffer(12, 0, 0x65, 0), 0);
        Assert.Equal(0, device.CreateTexture(4, 4, 1, 0, 21, 1, out var texture));
        device.SetTexture(0, texture);
        device.SetTextureStageState(0, 1, op);
        for (int i = 0; i < 6; i++)
        {
            device.SetLight(i, new EnbDX8Light { Type = 3, Direction = Vector3.UnitZ });
            device.LightEnable(i, true);
        }
        uint shader = programmable ? device.CreateVertexShader(Declaration, Function, 0) : 0x252;
        Draw();
        EnbAllocations.None(100, () => Draw());
        if (programmable) Assert.Equal(1f, device.VertexShaderConstants[3].X);

        void Draw()
        {
            device.SetVertexShader(shader);
            device.DrawIndexedPrimitive(4, 0, 4, 0, 2);
        }
    }

    [Fact]
    public void Only_the_first_four_enabled_lights_are_read()
    {
        var gl = new EnbGlApi(new(EnbGlProfileType.OpenGLES, 3, 0), Resolve);
        var device = new EnbOpenGlDX8Device(gl, 10, 11, 12);
        for (int i = 1; i < 8; i++)
        {
            device.SetLight(i, new EnbDX8Light { Range = i });
            device.LightEnable(i, i != 3);
        }
        var lights = device.LightingState().Lights;
        Assert.Equal((4, 1f, 2f, 4f, 5f), (lights.Count, lights[0].Range, lights[1].Range, lights[2].Range, lights[3].Range));
    }
}
