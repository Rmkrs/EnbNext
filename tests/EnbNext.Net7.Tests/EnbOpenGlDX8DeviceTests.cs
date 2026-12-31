using System.Numerics;
using System.Runtime.InteropServices;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.Rendering.OpenGL;

namespace EnbNext.Net7.Tests;

[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbOpenGlDX8DeviceTests
{
    internal static readonly List<string> Calls = [];
    private static int nextName;
    private static nint text;

    [UnmanagedCallersOnly] private static nint String(int name) => text;
    [UnmanagedCallersOnly] private static void Unused() { }
    [UnmanagedCallersOnly] private static void Gen(int n, int* names) { for (int i = 0; i < n; i++) names[i] = ++nextName; }
    [UnmanagedCallersOnly] private static void Bind(int target, int name) => Calls.Add($"BindBuffer {target:X} {name}");
    [UnmanagedCallersOnly] private static void Data(int target, nint size, nint data, int usage) => Calls.Add($"BufferData {target:X} {size} {(data == 0 ? "null" : "data")} {usage:X}");
    [UnmanagedCallersOnly] private static void SubData(int target, nint offset, nint size, nint data) => Calls.Add($"BufferSubData {target:X} {offset} {size} {Marshal.ReadByte(data, 0)}");
    private static nint mapped;
    [UnmanagedCallersOnly] private static nint Map(int target, nint offset, nint size, int access)
    {
        Calls.Add($"MapBufferRange {target:X} {offset} {size} {access:X}");
        return mapped = Marshal.AllocHGlobal(size);
    }
    [UnmanagedCallersOnly] private static byte Unmap(int target)
    {
        Calls.Add($"UnmapBuffer {target:X} {Marshal.ReadByte(mapped, 0)}");
        Marshal.FreeHGlobal(mapped);
        mapped = 0;
        return 1;
    }
    [UnmanagedCallersOnly] private static void DeleteBuf(int count, int* names) { for (int i = 0; i < count; i++) Calls.Add($"DeleteBuffer {names[i]}"); }
    /// <summary>The fake framebuffer: the pixel at GL's (x, y) is R = x, G = y, B = x + y, A = 7.</summary>
    [UnmanagedCallersOnly] private static void Read(int x, int y, int w, int h, int format, int type, byte* pixels)
    {
        Calls.Add($"ReadPixels {x} {y} {w} {h} {format:X} {type:X}");
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                byte* p = pixels + (j * w + i) * 4;
                p[0] = (byte)(x + i); p[1] = (byte)(y + j); p[2] = (byte)(x + i + y + j); p[3] = 7;
            }
    }
    [UnmanagedCallersOnly] private static void Pointer(int index, int size, int type, byte norm, int stride, nint offset) => Calls.Add($"VertexAttribPointer {index} {size} {type:X} {norm} {stride} {offset}");
    [UnmanagedCallersOnly] private static void Enable(int index) => Calls.Add($"EnableVertexAttribArray {index}");
    [UnmanagedCallersOnly] private static void Elements(int mode, int count, int type, nint offset) => Calls.Add($"DrawElements {mode} {count} {type:X} {offset}");
    [UnmanagedCallersOnly] private static void Matrix(int location, int n, byte transposed, void* values) => Calls.Add($"UniformMatrix4fv {location} {((float*)values)[12]}");
    [UnmanagedCallersOnly] private static void View(int x, int y, int w, int h) => Calls.Add($"Viewport {x} {y} {w} {h}");
    [UnmanagedCallersOnly] private static void ClearColour(float r, float g, float b, float a) => Calls.Add($"ClearColor {r} {g} {b} {a}");
    [UnmanagedCallersOnly] private static void ClearBits(int bits) => Calls.Add($"Clear {bits:X}");
    [UnmanagedCallersOnly] private static void Toggle(int what) => Calls.Add($"Enable {what:X}");
    [UnmanagedCallersOnly] private static void Untoggle(int what) => Calls.Add($"Disable {what:X}");
    [UnmanagedCallersOnly] private static void Blend(int source, int destination) => Calls.Add($"BlendFunc {source:X} {destination:X}");
    [UnmanagedCallersOnly] private static void Cull(int mode) => Calls.Add($"CullFace {mode:X}");
    [UnmanagedCallersOnly] private static void DepthFn(int func) => Calls.Add($"DepthFunc {func:X}");
    [UnmanagedCallersOnly] private static void DepthWrite(byte flag) => Calls.Add($"DepthMask {flag}");
    /// <summary>The first vector of the last glUniform4fv at a location.</summary>
    internal static readonly Dictionary<int, Vector4> Vectors = [];
    [UnmanagedCallersOnly] private static void Vec4Array(int location, int count, float* values)
    {
        Vectors[location] = new(values[0], values[1], values[2], values[3]);
        if (location == PixelLocation) LastPixelState = new ReadOnlySpan<Vector4>(values, count).ToArray();
        Calls.Add($"Uniform4fv {location} {count} {values[0]}");
    }
    [UnmanagedCallersOnly] private static void NoAttribute(int index) => Calls.Add($"DisableVertexAttribArray {index}");
    [UnmanagedCallersOnly] private static void Attribute4(int index, float x, float y, float z, float w) => Calls.Add($"VertexAttrib4f {index} {x} {y} {z} {w}");
    [UnmanagedCallersOnly] private static void StencilTest(int function, int reference, uint mask) => Calls.Add($"StencilFunc {function:X} {reference} {mask:X}");
    [UnmanagedCallersOnly] private static void StencilOps(int fail, int depthFail, int pass) => Calls.Add($"StencilOp {fail:X} {depthFail:X} {pass:X}");
    [UnmanagedCallersOnly] private static void StencilWrite(uint mask) => Calls.Add($"StencilMask {mask:X}");
    [UnmanagedCallersOnly] private static void StencilClear(int value) => Calls.Add($"ClearStencil {value}");
    [UnmanagedCallersOnly] private static void Offset(float factor, float units) => Calls.Add($"PolygonOffset {factor} {units}");
    [UnmanagedCallersOnly] private static void ColorWrite(byte r, byte g, byte b, byte a) => Calls.Add($"ColorMask {r} {g} {b} {a}");
    [UnmanagedCallersOnly] private static void ScissorRect(int x, int y, int w, int h) => Calls.Add($"Scissor {x} {y} {w} {h}");
    [UnmanagedCallersOnly] private static void Front(int mode) => Calls.Add($"FrontFace {mode:X}");
    [UnmanagedCallersOnly] private static void Range(float near, float far) => Calls.Add($"DepthRange {near} {far}");
    /// <summary>Where the fake programs have uClip.</summary>
    internal const int ClipLocation = 36;
    /// <summary>Where the fake programs have uPixel.</summary>
    internal const int PixelLocation = 37;
    /// <summary>All vectors of the last uPixel.</summary>
    internal static Vector4[] LastPixelState = [];
    internal static byte[] LastPixels = [];
    /// <summary>The target of the last glTexImage2D / glCompressedTexImage2D.</summary>
    internal static int LastTexImageTarget;
    [UnmanagedCallersOnly] private static void TexImage(int target, int level, int internalFormat, int w, int h, int border, int format, int type, void* pixels)
    {
        LastTexImageTarget = target;
        int texel = type != 0x1401 ? 2 : format switch { 0x1903 => 1, 0x1907 => 3, _ => 4 };
        LastPixels = pixels == null ? new byte[w * h * texel] : new ReadOnlySpan<byte>(pixels, w * h * texel).ToArray();
        LastImage = (internalFormat, format, type);
        Calls.Add($"TexImage2D {level} {internalFormat:X} {w} {h} {format:X} {type:X}");
    }
    /// <summary>The internal format, format and type of the last glTexImage2D.</summary>
    internal static (int Internal, int Format, int Type) LastImage;
    [UnmanagedCallersOnly] private static void TexSubImage(int target, int level, int x, int y, int w, int h, int format, int type, void* pixels)
    {
        int texel = type == 0x1401 ? 4 : 2;
        new ReadOnlySpan<byte>(pixels, w * h * texel).CopyTo(LastPixels.AsSpan((y * w + x) * texel));
        Calls.Add($"TexSubImage2D {level} {x} {y} {w} {h} {format:X} {type:X}");
    }
    [UnmanagedCallersOnly] private static void Store(int name, int value) => Calls.Add($"PixelStorei {name:X} {value}");
    [UnmanagedCallersOnly] private static void CompressedTexImage(int target, int level, int internalFormat, int w, int h, int border, int size, void* data)
    {
        LastTexImageTarget = target;
        Calls.Add($"CompressedTexImage2D {level} {internalFormat:X} {w} {h} {size}");
    }
    [UnmanagedCallersOnly] private static void DeleteTex(int count, int* names) { for (int i = 0; i < count; i++) Calls.Add($"DeleteTexture {names[i]}"); }
    [UnmanagedCallersOnly] private static void TexParam(int target, int name, int value) => Calls.Add($"TexParameteri {name:X} {value:X}");
    [UnmanagedCallersOnly] private static void TexParamF(int target, int name, float value) => Calls.Add($"TexParameterf {name:X} {value}");
    [UnmanagedCallersOnly] private static void Active(int unit) => Calls.Add($"ActiveTexture {unit:X}");
    [UnmanagedCallersOnly] private static void BindTex(int target, int name) => Calls.Add($"BindTexture {target:X} {name}");
    [UnmanagedCallersOnly] private static void BindFb(int target, int name) => Calls.Add($"BindFramebuffer {target:X} {name}");
    [UnmanagedCallersOnly] private static void AttachTex(int target, int attachment, int textureTarget, int texture, int level)
        => Calls.Add($"FramebufferTexture2D {target:X} {attachment:X} {textureTarget:X} {texture} {level}");
    /// <summary>The GL_MAX_TEXTURE_SIZE and GL_MAX_CUBE_MAP_TEXTURE_SIZE the fake context reports.</summary>
    internal const int MaxTextureSize = 4096;
    [UnmanagedCallersOnly] private static void GetInteger(int name, int* value) => *value = name is 0x0D33 or 0x851C ? MaxTextureSize : name == 0x8B8D ? currentProgram : 0;
    private static int currentProgram;

    // The shader and program entry points the vs.1.1 programs use: names from the shared counter, every compile and
    // link succeeds, the uniform locations by name (EnbGlVertexShaderTests.Location).
    [UnmanagedCallersOnly] private static int NewName(int type) => ++nextName;
    [UnmanagedCallersOnly] private static int NewProgram() => ++nextName;
    [UnmanagedCallersOnly] private static void StatusOk(int name, int what, int* value) => *value = 1;
    [UnmanagedCallersOnly] private static void UseProg(int program) { currentProgram = program; Calls.Add($"UseProgram {program}"); }
    [UnmanagedCallersOnly] private static void DeleteProg(int program) => Calls.Add($"DeleteProgram {program}");
    [UnmanagedCallersOnly] private static void BindAttrib(int program, int index, nint name) => Calls.Add($"BindAttribLocation {program} {index} {Marshal.PtrToStringAnsi(name)}");
    [UnmanagedCallersOnly] private static int UniformLocation(int program, nint name) => EnbGlVertexShaderTests.Location(Marshal.PtrToStringAnsi(name)!);
    [UnmanagedCallersOnly] private static void Int1(int location, int value) => Calls.Add($"Uniform1i {location} {value}");

    private static nint Resolve(string name) => name switch
    {
        "glCreateShader" => (nint)(delegate* unmanaged<int, int>)&NewName,
        "glCreateProgram" => (nint)(delegate* unmanaged<int>)&NewProgram,
        "glGetShaderiv" or "glGetProgramiv" => (nint)(delegate* unmanaged<int, int, int*, void>)&StatusOk,
        "glUseProgram" => (nint)(delegate* unmanaged<int, void>)&UseProg,
        "glDeleteProgram" => (nint)(delegate* unmanaged<int, void>)&DeleteProg,
        "glBindAttribLocation" => (nint)(delegate* unmanaged<int, int, nint, void>)&BindAttrib,
        "glGetUniformLocation" => (nint)(delegate* unmanaged<int, nint, int>)&UniformLocation,
        "glUniform1i" => (nint)(delegate* unmanaged<int, int, void>)&Int1,
        "glGetString" => (nint)(delegate* unmanaged<int, nint>)&String,
        "glGenBuffers" or "glGenTextures" or "glGenFramebuffers" => (nint)(delegate* unmanaged<int, int*, void>)&Gen,
        "glDeleteTextures" => (nint)(delegate* unmanaged<int, int*, void>)&DeleteTex,
        "glBindFramebuffer" => (nint)(delegate* unmanaged<int, int, void>)&BindFb,
        "glFramebufferTexture2D" => (nint)(delegate* unmanaged<int, int, int, int, int, void>)&AttachTex,
        "glBindBuffer" => (nint)(delegate* unmanaged<int, int, void>)&Bind,
        "glBufferData" => (nint)(delegate* unmanaged<int, nint, nint, int, void>)&Data,
        "glBufferSubData" => (nint)(delegate* unmanaged<int, nint, nint, nint, void>)&SubData,
        "glMapBufferRange" => (nint)(delegate* unmanaged<int, nint, nint, int, nint>)&Map,
        "glReadPixels" => (nint)(delegate* unmanaged<int, int, int, int, int, int, byte*, void>)&Read,
        "glDisableVertexAttribArray" => (nint)(delegate* unmanaged<int, void>)&NoAttribute,
        "glVertexAttrib4f" => (nint)(delegate* unmanaged<int, float, float, float, float, void>)&Attribute4,
        "glStencilFunc" => (nint)(delegate* unmanaged<int, int, uint, void>)&StencilTest,
        "glStencilOp" => (nint)(delegate* unmanaged<int, int, int, void>)&StencilOps,
        "glStencilMask" => (nint)(delegate* unmanaged<uint, void>)&StencilWrite,
        "glClearStencil" => (nint)(delegate* unmanaged<int, void>)&StencilClear,
        "glPolygonOffset" => (nint)(delegate* unmanaged<float, float, void>)&Offset,
        "glColorMask" => (nint)(delegate* unmanaged<byte, byte, byte, byte, void>)&ColorWrite,
        "glScissor" => (nint)(delegate* unmanaged<int, int, int, int, void>)&ScissorRect,
        "glFrontFace" => (nint)(delegate* unmanaged<int, void>)&Front,
        "glDepthRangef" => (nint)(delegate* unmanaged<float, float, void>)&Range,
        "glUnmapBuffer" => (nint)(delegate* unmanaged<int, byte>)&Unmap,
        "glDeleteBuffers" => (nint)(delegate* unmanaged<int, int*, void>)&DeleteBuf,
        "glVertexAttribPointer" => (nint)(delegate* unmanaged<int, int, int, byte, int, nint, void>)&Pointer,
        "glEnableVertexAttribArray" => (nint)(delegate* unmanaged<int, void>)&Enable,
        "glDrawElements" => (nint)(delegate* unmanaged<int, int, int, nint, void>)&Elements,
        "glUniformMatrix4fv" => (nint)(delegate* unmanaged<int, int, byte, void*, void>)&Matrix,
        "glViewport" => (nint)(delegate* unmanaged<int, int, int, int, void>)&View,
        "glClearColor" => (nint)(delegate* unmanaged<float, float, float, float, void>)&ClearColour,
        "glClear" => (nint)(delegate* unmanaged<int, void>)&ClearBits,
        "glEnable" => (nint)(delegate* unmanaged<int, void>)&Toggle,
        "glDisable" => (nint)(delegate* unmanaged<int, void>)&Untoggle,
        "glBlendFunc" => (nint)(delegate* unmanaged<int, int, void>)&Blend,
        "glCullFace" => (nint)(delegate* unmanaged<int, void>)&Cull,
        "glDepthFunc" => (nint)(delegate* unmanaged<int, void>)&DepthFn,
        "glDepthMask" => (nint)(delegate* unmanaged<byte, void>)&DepthWrite,
        "glUniform4fv" => (nint)(delegate* unmanaged<int, int, float*, void>)&Vec4Array,
        "glTexImage2D" => (nint)(delegate* unmanaged<int, int, int, int, int, int, int, int, void*, void>)&TexImage,
        "glTexSubImage2D" => (nint)(delegate* unmanaged<int, int, int, int, int, int, int, int, void*, void>)&TexSubImage,
        "glPixelStorei" => (nint)(delegate* unmanaged<int, int, void>)&Store,
        "glCompressedTexImage2D" => (nint)(delegate* unmanaged<int, int, int, int, int, int, int, void*, void>)&CompressedTexImage,
        "glTexParameteri" => (nint)(delegate* unmanaged<int, int, int, void>)&TexParam,
        "glTexParameterf" => (nint)(delegate* unmanaged<int, int, float, void>)&TexParamF,
        "glActiveTexture" => (nint)(delegate* unmanaged<int, void>)&Active,
        "glBindTexture" => (nint)(delegate* unmanaged<int, int, void>)&BindTex,
        "glGetIntegerv" => (nint)(delegate* unmanaged<int, int*, void>)&GetInteger,
        _ => (nint)(delegate* unmanaged<void>)&Unused
    };

    internal static void WithDevice(Action<EnbOpenGlDX8Device> body, int lightingLocation = -1, int lightsLocation = -1, int stagesLocation = -1)
        => WithDeviceAndGl((device, _) => body(device), lightingLocation, lightsLocation, stagesLocation);

    /// <summary>WithDevice, also handing over the fake context the device draws on; glGetString answers glStrings for every
    /// name (so an extension list there is the context's GL_EXTENSIONS).</summary>
    internal static void WithDeviceAndGl(Action<EnbOpenGlDX8Device, EnbGlApi> body, int lightingLocation = -1, int lightsLocation = -1,
        int stagesLocation = -1, string glStrings = "")
    {
        text = Marshal.StringToHGlobalAnsi(glStrings);
        try
        {
            Calls.Clear(); nextName = 0;
            var gl = new EnbGlApi(new(EnbGlProfileType.OpenGLES, 3, 0), Resolve);
            body(new EnbOpenGlDX8Device(gl, 10, 11, 12, lightingLocation, lightsLocation, stagesLocation, clipLocation: ClipLocation, pixelLocation: PixelLocation), gl);
        }
        finally { Marshal.FreeHGlobal(text); text = 0; }
    }

    [Fact]
    public void TheCapsAreWhatTheAdapterImplements()
        => WithDeviceAndGl((device, gl) =>
        {
            var caps = device.GetDeviceCaps();
            Assert.Equal((4096u, 4096u, (uint)EnbOpenGlDX8Device.ProgramStages, 0x10000u), (caps.MaxTextureWidth, caps.MaxTextureHeight,
                caps.MaxSimultaneousTextures, caps.DevCaps));
            // No anisotropic extension in the fake context: POINT and LINEAR only.
            Assert.Equal(0x3030300u, caps.TextureFilterCaps);
            Assert.Equal(EnbOpenGlDX8Device.ProgramTextureOps, caps.TextureOpCaps);
            // What D3DX 008E3754 reads: TextureCaps MIPMAP, CUBEMAP and MIPCUBEMAP (no POW2 0x2, CUBEMAP_POW2 0x20000,
            // SQUAREONLY 0x20 or volume bits); no volume textures; the aspect ratio limit the size limit itself.
            Assert.Equal(0x14800u, caps.TextureCaps);
            Assert.Equal(0u, caps.MaxVolumeExtent);
            Assert.Equal(4096u, caps.MaxTextureAspectRatio);
            Assert.IsType<EnbOpenGlD3D8>(device.GetDirect3D());
            Assert.Equal(22u, device.GetDisplayModeFormat());
            var d3d = new EnbOpenGlD3D8(gl);
            Assert.Equal(22u, d3d.GetAdapterDisplayMode(0));
            Assert.True(d3d.CheckDeviceFormat(0, 1, 22, 0, 3, EnbOpenGlDX8Texture.A4R4G4B4));
            Assert.False(d3d.CheckDeviceFormat(0, 1, 22, 0, 3, EnbOpenGlDX8Texture.Dxt1));
            Assert.False(d3d.CheckDeviceFormat(0, 1, 22, 1, 1, EnbOpenGlDX8Texture.A8R8G8B8));
            Assert.False(d3d.CheckDeviceFormat(0, 1, 22, 0, 3, 52));
            Assert.Equal((0x10DEu, 0x1002u, 0x1002u, 0x8086u, 0u), (EnbOpenGlD3D8.VendorId("NVIDIA Corporation"),
                EnbOpenGlD3D8.VendorId("ATI Technologies Inc."), EnbOpenGlD3D8.VendorId("AMD"), EnbOpenGlD3D8.VendorId("Intel"),
                EnbOpenGlD3D8.VendorId("Mesa")));
            var texture = device.MakeTexture(64, 32, 0, 0, EnbOpenGlDX8Texture.Dxt1, 1);
            var desc = texture.GetLevelDesc(1);
            Assert.Equal((EnbOpenGlDX8Texture.Dxt1, 1u, 0u, 1u, 32, 16, 8u * 4 * 8), (desc.Format, desc.Type, desc.Usage, desc.Placement,
                desc.Width, desc.Height, desc.Size));
        });

    internal static void ListDraw(EnbOpenGlDX8Device device)
    {
        var vertices = device.CreateVertexBuffer(32 * 8, 0, 0x152, 0);
        var indices = device.CreateIndexBuffer(64, 0, 101, 0);
        device.SetStreamSource(0, vertices, 32);
        device.SetVertexShader(0x112);
        device.SetIndices(indices, 0);
        Calls.Clear();
        device.DrawIndexedPrimitive(4, 0, 4, 0, 2);
    }

    [Fact]
    public void TheDrawWritesTheLightingState()
        => WithDevice(device =>
        {
            var material = new EnbDX8Material { Diffuse = new Vector4(0.25f, 0.5f, 0.75f, 1f), Power = 3 };
            device.SetMaterial(material);
            Assert.Equal(material, device.Material);
            ListDraw(device);
            Assert.Contains("Uniform4fv 13 10 1", Calls);
            Assert.Contains("Uniform4fv 14 28 0", Calls);
        }, lightingLocation: 13, lightsLocation: 14);

    [Fact]
    public void NoLightingLocationsWriteNoLightingUniforms()
        => WithDevice(device =>
        {
            device.SetMaterial(new EnbDX8Material { Diffuse = Vector4.One });
            ListDraw(device);
            // What a draw always sends is the clip step's vector and the pixel state.
            Assert.All(Calls.Where(call => call.StartsWith("Uniform4fv", StringComparison.Ordinal)),
                call => Assert.True(call.StartsWith($"Uniform4fv {ClipLocation} ", StringComparison.Ordinal) || call.StartsWith($"Uniform4fv {PixelLocation} ", StringComparison.Ordinal)));
        });

    [Fact]
    public void TheLightingStateReadsTheDeviceState()
        => WithDevice(device =>
        {
            var state = device.LightingState();
            Assert.True(state.Lighting && state.ColorVertex && state.LocalViewer);
            Assert.Equal((1u, 2u, 0u, 0u), (state.DiffuseSource, state.SpecularSource, state.AmbientSource, state.EmissiveSource));
            device.SetRenderState(0x89, 0);
            device.SetRenderState(0x8B, 0xFF336699);
            device.SetRenderState(0x93, 1);
            device.SetLight(0, new EnbDX8Light { Type = 3, Range = 1 });
            device.SetLight(2, new EnbDX8Light { Type = 1, Range = 2 });
            device.SetLight(5, new EnbDX8Light { Type = 2, Range = 5 });
            device.LightEnable(2, true);
            device.LightEnable(5, true);
            device.SetTransform(EnbOpenGlDX8Device.ViewTransform, Matrix4x4.CreateTranslation(-1, -2, -3));
            state = device.LightingState();
            Assert.False(state.Lighting);
            Assert.Equal(1u, state.AmbientSource);
            Assert.Equal(new Vector4(0x33 / 255f, 0x66 / 255f, 0x99 / 255f, 1f), state.GlobalAmbient);
            Assert.Equal((2, 2f, 5f), (state.Lights.Count, state.Lights[0].Range, state.Lights[1].Range));
            Assert.Equal(new Vector3(1, 2, 3), state.CameraPosition);
        });

    [Fact]
    public void LightsAreDeviceStateWithoutGlCalls()
        => WithDevice(device =>
        {
            Calls.Clear();
            device.SetLight(0, new EnbDX8Light());
            device.LightEnable(0, true);
            device.LightEnable(3, false);
            Assert.Empty(Calls);
        });

    [Fact]
    public void CreationMakesTheStorageAndUnlockUploadsTheLock()
        => WithDevice(device =>
        {
            var buffer = device.CreateVertexBuffer(48, 0x200, 0x142, 0);
            Assert.Equal(["BindBuffer 8892 1", "BufferData 8892 48 null 88E8"], Calls);
            Calls.Clear();
            buffer.Lock(0, 0, 0)[0] = 7;
            buffer.Unlock();
            Assert.Equal(["BufferSubData 8892 0 48 7"], Calls); // it is bound already
        });

    [Fact]
    public void ListDrawIssuesOneDrawElementsWithCountAndOffset()
        => WithDevice(device =>
        {
            var vertices = device.CreateVertexBuffer(32 * 8, 0, 0x152, 0);
            var indices = device.CreateIndexBuffer(64, 0, 101, 0);
            device.SetTransform(EnbOpenGlDX8Device.WorldTransform, Matrix4x4.CreateTranslation(5, 0, 0));
            device.SetStreamSource(0, vertices, 32);
            device.SetVertexShader(0x112);
            device.SetIndices(indices, 2);
            Calls.Clear();
            device.DrawIndexedPrimitive(4, 0, 4, 6, 2);
            Assert.Single(Calls, call => call.StartsWith("DrawElements", StringComparison.Ordinal));
            Assert.Equal("DrawElements 4 6 1403 12", Calls[^1]);
            Assert.Contains("VertexAttribPointer 0 3 1406 0 32 64", Calls);
            Assert.Contains("VertexAttribPointer 1 3 1406 0 32 76", Calls);
            Assert.Contains("VertexAttribPointer 4 2 1406 0 32 88", Calls);
            Assert.Contains("UniformMatrix4fv 10 5", Calls);
            device.DrawIndexedPrimitive(5, 0, 4, 0, 2);
            Assert.Equal("DrawElements 5 4 1403 0", Calls[^1]);
        });

    [Fact]
    public void RenderStatesMapToGlAndStageStatesStayDeviceState()
        => WithDevice(device =>
        {
            device.SetRenderState(0x17, 4);
            device.SetRenderState(0x13, 5);
            device.SetRenderState(0x14, 6);
            device.SetRenderState(0x1B, 1);
            device.SetRenderState(0x16, 2);
            device.SetRenderState(0x16, 1);
            device.SetRenderState(0x18, 0x60);
            device.SetTextureStageState(1, 1, 4);
            Assert.Equal(["DepthFunc 203", "BlendFunc 302 0", "BlendFunc 302 303", "Enable BE2", "Enable B44", "CullFace 405", "Disable B44"], Calls);
            Assert.Equal(0x60u, device.RenderState(0x18));
            Assert.Equal(4u, device.TextureStageState(1, 1));
        });

    [Fact]
    public void FrameCallsMapToGl()
        => WithDevice(device =>
        {
            device.SetViewport(new EnbDX8Viewport { X = 1, Y = 2, Width = 640, Height = 480, MaxZ = 1 });
            device.Clear(1, 0xFF000000, 1, 0);
            device.Present();
            Assert.Equal(["Viewport 1 2 640 480", "ClearColor 0 0 0 1", "Enable C11", "Scissor 1 2 640 480", "Clear 4000", "Disable C11"], Calls);
        });
}
