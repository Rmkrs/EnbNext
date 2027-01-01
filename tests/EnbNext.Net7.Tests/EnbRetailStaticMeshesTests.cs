using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.Rendering;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbRetailStaticMeshesTests
{
    // A D3D8 object that supports no format, and a device that only answers the calls the caps constructor makes.
    internal sealed class NoD3D8 : IEnbD3D8
    {
        public uint Release() => 0;
        public int GetAdapterIdentifier(uint adapter, uint flags, ref EnbD3DAdapterIdentifier identifier) => 0;
        public bool CheckDeviceFormat(uint adapter, uint deviceType, uint adapterFormat, uint usage, uint resourceType, uint checkFormat) => false;
        public uint GetAdapterDisplayMode(uint adapter) => 0;
        public uint GetAdapterModeCount(uint adapter) => 0;
        public EnbD3DDisplayMode EnumAdapterModes(uint adapter, uint mode) => default;
        public bool CheckDepthStencilMatch(uint adapter, uint deviceType, uint adapterFormat, uint renderTargetFormat, uint depthStencilFormat) => false;
        public int GetDeviceCaps(uint adapter, uint deviceType, out EnbD3DCaps8 caps) { caps = default; return 0; }
        public int CreateDevice(uint adapter, uint deviceType, nint focusWindow, uint behaviorFlags, ref EnbDX8PresentParameters parameters, out IEnbDX8Device? device) { device = null; return unchecked((int)0x8876086A); }
    }

    internal sealed class CapsOnlyDevice : IEnbDX8Device
    {
        public int CreateVertexShader(uint[] declaration, byte[] function, out uint handle, uint usage) => throw new NotSupportedException();
        public uint CreatePixelShader(byte[] function) => throw new NotSupportedException();
        public void DeleteVertexShader(uint handle) => throw new NotSupportedException();
        public void DeletePixelShader(uint handle) => throw new NotSupportedException();
        public void SetRenderTarget(IEnbDX8Surface target, IEnbDX8Surface? depthStencil) => throw new NotSupportedException();
        public IEnbDX8Surface GetRenderTarget() => throw new NotSupportedException();
        public int ResourceManagerDiscardBytes(uint bytes) => throw new NotSupportedException();
        public IEnbDX8Surface? CreateImageSurface(int width, int height, uint format) => throw new NotSupportedException();
        public IEnbDX8Surface? GetBackBuffer(int backBuffer, int type) => throw new NotSupportedException();
        public int CopyRects(IEnbDX8Surface source, EnbD3DXRect rect, IEnbDX8Surface destination, int x, int y) => throw new NotSupportedException();
        public int UpdateTexture(IEnbDX8BaseTexture source, IEnbDX8BaseTexture destination) => throw new NotSupportedException();
        public void SetGammaRamp(uint flags, EnbDX8GammaRamp ramp) => throw new NotSupportedException();
        public IEnbD3D8 GetDirect3D() => throw new NotSupportedException();
        public uint GetDisplayModeFormat() => throw new NotSupportedException();
        public void SetRenderState(uint state, uint value) { }
        public uint GetRenderState(uint state) => 0;
        public EnbD3DCaps8 GetDeviceCaps() => default;
        public void SetTextureStageState(int stage, uint type, uint value) => throw new NotSupportedException();
        public void SetTexture(int stage, IEnbDX8BaseTexture? texture) => throw new NotSupportedException();
        public void SetMaterial(in EnbDX8Material material) => throw new NotSupportedException();
        public void SetLight(int index, in EnbDX8Light light) => throw new NotSupportedException();
        public void LightEnable(int index, bool enable) => throw new NotSupportedException();
        public void SetTransform(uint state, in Matrix4x4 matrix) => throw new NotSupportedException();
        public Matrix4x4 GetTransform(uint state) => throw new NotSupportedException();
        public void SetStreamSource(int stream, IEnbDX8VertexBuffer? buffer, int stride) => throw new NotSupportedException();
        public void SetVertexShader(uint fvf) => throw new NotSupportedException();
        public void SetVertexShaderConstant(int register, ReadOnlySpan<Vector4> data) => throw new NotSupportedException();
        public void SetPixelShader(uint handle) => throw new NotSupportedException();
        public void SetPixelShaderConstant(int register, ReadOnlySpan<Vector4> data) => throw new NotSupportedException();
        public void SetIndices(IEnbDX8IndexBuffer? buffer, int baseVertexIndex) => throw new NotSupportedException();
        public void DrawIndexedPrimitive(int type, int minIndex, int numVertices, int startIndex, int primitiveCount) => throw new NotSupportedException();
        public int ValidateDevice() => throw new NotSupportedException();
        public int CreateVertexBuffer(int length, uint usage, uint fvf, int pool, out IEnbDX8VertexBuffer? buffer) => throw new NotSupportedException();
        public int CreateIndexBuffer(int length, uint usage, uint format, int pool, out IEnbDX8IndexBuffer? buffer) => throw new NotSupportedException();
        public int CreateTexture(int width, int height, int levels, uint usage, uint format, int pool, out IEnbDX8Texture? texture) => throw new NotSupportedException();
        public int CreateCubeTexture(uint edge, uint levels, uint usage, uint format, uint pool, out IEnbDX8CubeTexture? texture) => throw new NotSupportedException();
        public void SetViewport(in EnbDX8Viewport viewport) => throw new NotSupportedException();
        public IEnbDX8Surface? GetDepthStencilSurface() => throw new NotSupportedException();
        public void Clear(uint flags, uint color, float z, uint stencil) => throw new NotSupportedException();
        public void BeginScene() => throw new NotSupportedException();
        public void EndScene() => throw new NotSupportedException();
        public int Present() => throw new NotSupportedException();
        public int TestCooperativeLevel() => throw new NotSupportedException();
        public int Reset(in EnbDX8PresentParameters parameters) => throw new NotSupportedException();
    }

    private sealed class ArrayFileClass(byte[] bytes) : IEnbFileClass
    {
        public int Create() => 0;
        public int Delete() => 0;
        public void Error(int error, int canRetry, string? name) { }
        public bool SetDateTime(uint stamp) => false;
        public void Bias(int start, int length) { }
        private int _position;
        public bool IsAvailable(int forced) => true;
        public bool IsOpen { get; private set; }
        public int Open(int mode) { IsOpen = true; _position = 0; return 1; }
        public int Read(Span<byte> buffer)
        {
            int n = Math.Min(buffer.Length, bytes.Length - _position);
            bytes.AsSpan(_position, n).CopyTo(buffer);
            _position += n;
            return n;
        }
        // As 006846C0 on a member of a package: a place before the start or past the end is the start or the end.
        public int Seek(int offset, int origin) => _position = (int)Math.Clamp((long)offset + (origin == 0 ? 0 : origin == 1 ? _position : bytes.Length), 0, bytes.Length);
        public int Write(ReadOnlySpan<byte> buffer) => 0;
        public int Size() => bytes.Length;
        public uint GetDateTime() => 0;
        public string FileName() => "";
        public void Close() => IsOpen = false;
        public int Tell() => _position;
    }

    internal sealed class Files(string name, byte[] bytes) : IEnbFileFactory
    {
        public int Opened;
        public IEnbFileClass? GetFile(string asked)
        {
            if (!string.Equals(asked, name, StringComparison.OrdinalIgnoreCase)) return null;
            Opened++;
            return new ArrayFileClass(bytes);
        }
        public void ReturnFile(IEnbFileClass file) { }
    }

    private static byte[] Chunk(uint id, bool container, byte[] payload)
    {
        var bytes = new byte[8 + payload.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, id);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), (uint)payload.Length | (container ? 0x80000000u : 0));
        payload.CopyTo(bytes, 8);
        return bytes;
    }

    private static byte[] Floats(params float[] values)
    {
        var bytes = new byte[values.Length * 4];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 4), values[i]);
        return bytes;
    }

    private static byte[] Words(params uint[] values)
    {
        var bytes = new byte[values.Length * 4];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4), values[i]);
        return bytes;
    }

    // One triangle "BOX.BOX" in the mesh's YZ plane, one shader, no vertex material or texture; the header's sort level
    // (+0x38) as given.
    internal static byte[] BoxFile(int sortLevel = 0)
    {
        var header = new byte[0x74];
        BinaryPrimitives.WriteUInt32LittleEndian(header, 0x40002);
        Encoding.ASCII.GetBytes("BOX").CopyTo(header, 8);
        Encoding.ASCII.GetBytes("BOX").CopyTo(header, 24);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(40), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(44), 3);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(0x38), sortLevel);
        Floats(0, -1, -1, 0, 1, 1, 0, 0, 0, 1.5f).CopyTo(header, 0x13 * 4);
        var shader = new byte[16];
        shader[0] = 3; shader[1] = 1; shader[5] = 1; shader[7] = 1;
        return Chunk(0x00, true,
        [
            .. Chunk(0x1F, false, header),
            .. Chunk(0x02, false, Floats(0, -1, -1, 0, 1, -1, 0, 0, 1)),
            .. Chunk(0x03, false, Floats(-1, 0, 0, -1, 0, 0, -1, 0, 0)),
            .. Chunk(0x20, false, [.. Words(0, 1, 2, 0), .. Floats(-1, 0, 0, 0)]),
            .. Chunk(0x28, false, Words(1, 0, 1, 0)),
            .. Chunk(0x29, false, shader),
            .. Chunk(0x38, true, Chunk(0x3A, false, Words(0))),
        ]);
    }

    /// <summary>At the origin, along +X with +Z up, 90 degrees wide.</summary>
    internal static void BeginFrame(EnbRetailStaticMeshes host, int width = 800, int height = 600, float far = 1000)
    {
        float up = (float)height / width;
        var camera = new EnbCameraClass { ViewPlaneMin = new(-1, -up), ViewPlaneMax = new(1, up), ZNear = 1, ZFar = far };
        camera.SetTransform(new EnbMatrix3D { M13 = -1, M21 = -1, M32 = 1 });
        host.BeginFrame(camera, width, height);
    }

    [Fact]
    public void CreateLoadsOnceAndSharesTheModel()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var files = new Files("box.w3d", BoxFile());
            var host = new EnbRetailStaticMeshes(files, device);
            // Create_Render_Obj 0048B0F0 reads the caps byte DAT_00C006A0 +0xDC: the device create made the caps.
            host.Dx8.Caps = new EnbDX8Caps(new NoD3D8(), new EnbDX8Wrapper(new CapsOnlyDevice()), 0, default);
            var first = host.Create("BOX.BOX", "box.w3d", out var diagnostic);
            Assert.Null(diagnostic);
            Assert.NotNull(first);
            var second = host.Create("BOX.BOX", "box.w3d", out _);
            Assert.NotNull(second);
            Assert.NotSame(first, second);
            Assert.Same(first!.Model, second!.Model);
            Assert.Single(host.Assets.Prototypes.Items());
            Assert.Equal(1, files.Opened);
        });

    /// <summary>The program begins without one and gets that of Windows, and nothing else of it ever sets one. A test process has one of its own from the beginning, which stays.</summary>
    [Fact]
    public void TheProgramReadsTheRegistryOfWindowsAndATestItsOwn()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var own = EnbRegistryClass.LocalMachine;
            Assert.IsType<EnbTestRegistry>(own);
            using (new EnbRetailStaticMeshes(new Files("box.w3d", BoxFile()), device)) Assert.Same(own, EnbRegistryClass.LocalMachine);
            EnbRegistryClass.LocalMachine = null;
            try
            {
                using (new EnbRetailStaticMeshes(new Files("box.w3d", BoxFile()), device)) Assert.IsType<EnbWindowsRegistryHive>(EnbRegistryClass.LocalMachine);
            }
            finally { EnbRegistryClass.LocalMachine = own; }

            string? root = AppContext.BaseDirectory;
            while (root is not null && !File.Exists(Path.Combine(root, "EnbNext.slnx"))) root = Path.GetDirectoryName(root);
            string[] set = [.. Directory.GetFiles(Path.Combine(root!, "src"), "*.cs", SearchOption.AllDirectories).SelectMany(File.ReadLines).Where(static l => System.Text.RegularExpressions.Regex.IsMatch(l, @"\bEnbRegistryClass\.LocalMachine\s*(\?\?)?=(?!=)")).Select(static l => l.Trim())];
            Assert.Equal(["EnbRegistryClass.LocalMachine ??= new EnbWindowsRegistryHive();"], set);
        });

    [Fact]
    public void AnUnknownNameGivesNullAndADiagnostic()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var host = new EnbRetailStaticMeshes(new Files("box.w3d", BoxFile()), device);
            Assert.Null(host.Create("NOPE.NOPE", "box.w3d", out var diagnostic));
            Assert.Equal("'NOPE.NOPE' is not in box.w3d", diagnostic);
        });

    [Fact]
    public void ThreeMeshesInFrontDrawLastFirstAndOneBehindDrawsNothing()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var host = new EnbRetailStaticMeshes(new Files("box.w3d", BoxFile()), device);
            // The wrapper reads the caps object DAT_00C006A0 on every apply; this test does not run the device create tail
            // (CreateDevice needs the retail missing-texture tables), so it gives the wrapper caps with no stages.
            host.Dx8.Caps = new EnbDX8Caps(new NoD3D8(), new EnbDX8Wrapper(new CapsOnlyDevice()), 0, default);
            var meshes = Enumerable.Range(0, 4).Select(i => host.Create("BOX.BOX", "box.w3d", out _)!).ToArray();
            BeginFrame(host);
            EnbOpenGlDX8DeviceTests.Calls.Clear();
            host.Render(meshes[0], Matrix4x4.CreateTranslation(10, 3, 0));
            host.Render(meshes[1], Matrix4x4.CreateTranslation(11, 0, 0));
            host.Render(meshes[2], Matrix4x4.CreateTranslation(12, -3, 0));
            host.Render(meshes[3], Matrix4x4.CreateTranslation(-10, 0, 0));
            host.Flush();
            var draws = EnbOpenGlDX8DeviceTests.Calls.Where(c => c.StartsWith("DrawElements", StringComparison.Ordinal)).ToList();
            Assert.Equal(3, draws.Count);
            // 009776F0 pushes each task at the head: the last rendered mesh draws first. Its world translation is the
            // last world matrix written before its draw (UniformMatrix4fv 10 <M41>).
            var worlds = EnbOpenGlDX8DeviceTests.Calls.Where(c => c.StartsWith("UniformMatrix4fv 10 ", StringComparison.Ordinal)).ToList();
            Assert.Equal(["UniformMatrix4fv 10 12", "UniformMatrix4fv 10 11", "UniformMatrix4fv 10 10"], worlds);
        });
}
