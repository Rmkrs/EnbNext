using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;

namespace EnbNext.RetailRender.Tests;

/// <summary>The device branch of the displacement object 00466BE0: a Matrox (0x102B) adapter with pixel shader 1.3 and
/// a device that takes L8. Expected values are worked by hand from the asm of 004677B0, 00467910, 00467A50, 00468920,
/// 00468BE0 and 00467E40.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbLandDisplacementTests
{
    /// <summary>A host without d3d8.dll: 008F15CE's skip branch.</summary>
    internal sealed class NoSystemModules : IEnbSystemModules
    {
        public nint GetModuleHandle(string name) => 0;
        public nint LoadLibrary(string name) => 0;
        public EnbD3DXSystemValidator? GetProcAddress(nint module, string name) => null;
    }

    private sealed class Hive(Dictionary<string, int> values) : IEnbRegistryHive
    {
        public IEnbRegistryKey? Create(string path) => new Key(values);
        public IEnbRegistryKey? Open(string path, uint access) => new Key(values);
        private sealed class Key(Dictionary<string, int> values) : IEnbRegistryKey
        {
            public bool TryQueryDword(string name, out int value) => values.TryGetValue(name, out value);
            public void Close() { }
        }
    }

    // A 4 x 4 height field whose heights have the low byte i * 17 (and a high byte that must not show).
    private static EnbLandHeightField Field()
    {
        var f = new EnbLandHeightField { Size = 4, Count = 16, Mask = 3, Shift = 2, Heights = new ushort[16] };
        for (int i = 0; i < 16; i++) f.Heights[i] = (ushort)(0x1200 + i * 17);
        return f;
    }

    internal static T Matrox<T>(int tessellation, int mapSize, Func<EnbDX8Wrapper, RecordingDX8Device, EnbLandDisplacement, T> body)
        => EnbTextureLoadTests.WithFiles((dx8, device, _) =>
        {
            var (savedHive, savedReadOnly, savedCurrent) = (EnbRegistryClass.LocalMachine, EnbRegistryClass.ReadOnly, EnbLandDisplacement.Current);
            EnbRegistryClass.LocalMachine = new Hive(new() { ["DisplacementMappingEnabled"] = 1, ["BaseTessellationSize"] = tessellation, ["DisplacementMapSize"] = mapSize });
            EnbRegistryClass.ReadOnly = false;
            try
            {
                dx8.AdapterIdentifier = new EnbD3DAdapterIdentifier { VendorId = 0x102B };
                dx8.Caps!.PixelShaderVersion = 0xFFFF0103;
                dx8.SystemModules = new NoSystemModules();
                int calls = dx8.CallCount;
                EnbLandDisplacement.Create(dx8, Field(), 3f, 5f);
                Assert.Equal(calls + 1, dx8.CallCount);
                return body(dx8, device, EnbLandDisplacement.Current!);
            }
            finally { (EnbRegistryClass.LocalMachine, EnbRegistryClass.ReadOnly, EnbLandDisplacement.Current) = (savedHive, savedReadOnly, savedCurrent); }
        });

    private static byte[] Pixels(RecordingDX8Device.Texture t, int level, int size)
    {
        var o = new byte[size * size];
        var bits = t.LockRect(level, out int pitch).Span;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++) o[y * size + x] = bits[y * pitch + x];
        return o;
    }

    [Fact]
    public void TheDeviceCallsComeInTheRetailOrder()
        => Matrox(3, 8, (dx8, device, d) =>
        {
            Assert.True(d.Enabled);
            Assert.True(d.Active);
            Assert.Equal(["CreateTexture", "GetDirect3D", "GetDeviceCaps", "GetDisplayMode", "CreateTexture", "CreateIndexBuffer",
                "CreateVertexBuffer", "CreateVertexShader"], device.Calls.Where(c => !c.StartsWith("Check", StringComparison.Ordinal)));
            Assert.Equal((8, 8, 0, 0u, 0x102B0001u, 0), device.TextureRequests[0]);
            Assert.Equal((8, 8, 4, 0u, 0x32u, 1), device.TextureRequests[1]);
            Assert.Same(device.Textures[0], d.DisplacementTexture);
            Assert.Same(device.Textures[1], d.HeightTexture);
            return 0;
        });

    [Fact]
    public void TheHeightTextureSamplesTheFieldAtSizeOverWidthAndBoxFiltersItsLevels()
        => Matrox(3, 8, (dx8, device, d) =>
        {
            var height = device.Textures[1];
            // scale 4 / 8 = 0.5: texel (x, y) = low byte of height (x >> 1, y >> 1).
            var level0 = new byte[64];
            for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) level0[y * 8 + x] = (byte)(((y >> 1) * 4 + (x >> 1)) * 17);
            Assert.Equal(level0, Pixels(height, 0, 8));
            // The 8-bit box (p00 + p01 + p10 + p11 + 2) >> 2: equal 2 x 2 blocks give the field itself...
            Assert.Equal(Enumerable.Range(0, 16).Select(i => (byte)(i * 17)).ToArray(), Pixels(height, 1, 4));
            // ... (0+17+68+85+2)>>2 = 43, (34+51+102+119+2)>>2 = 77, (136+153+204+221+2)>>2 = 179, (170+187+238+255+2)>>2 = 213
            Assert.Equal(new byte[] { 43, 77, 179, 213 }, Pixels(height, 2, 2));
            Assert.Equal(new byte[] { 128 }, Pixels(height, 3, 1));
            // 00467910 copies every level into the 0x102B0001 texture.
            var displacement = device.Textures[0];
            for (int level = 0; level < 4; level++)
                Assert.Equal(Pixels(height, level, 8 >> level), Pixels(displacement, level, 8 >> level));
            return 0;
        });

    [Fact]
    public void TheIndexAndVertexBuffersFollowTheGrid()
        => Matrox(3, 8, (dx8, device, d) =>
        {
            Assert.Equal((24, 9), (d.IndexCount, d.VertexCount));
            var ib = device.Buffers[0];
            var vb = device.Buffers[1];
            Assert.Same(ib, d.IndexBuffer);
            Assert.Same(vb, d.VertexBuffer);
            Assert.Equal((0, 48, 0u), ib.Locks.Single());
            Assert.Equal(new ushort[] { 1, 3, 0, 4, 3, 1, 2, 4, 1, 5, 4, 2, 4, 6, 3, 7, 6, 4, 5, 7, 4, 8, 7, 5 },
                MemoryMarshal.Cast<byte, ushort>(ib.Bytes).ToArray());
            Assert.Equal(468, vb.Bytes.Length);
            // 00467A50 then 00468920 each lock the whole buffer.
            Assert.Equal(new[] { (0, 468, 0u), (0, 468, 0u) }, vb.Locks);
            var v = MemoryMarshal.Cast<byte, float>(vb.Bytes);
            // vertex (x 2, y 1): u = 1, v = 0.5
            Assert.Equal(new[] { 0.5f, 0f, 0f, 0f, 0f, 1f, 0f, 1f, 0.5f, 1f, 1f, 3f, 2.5f }, v.Slice(5 * 13, 13).ToArray());
            // vertex (x 0, y 0)
            Assert.Equal(new[] { -0.5f, -0.5f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f, 1f, 0f, 0f }, v.Slice(0, 13).ToArray());
            Assert.Equal(("VB", 468, 0x308u, 0u, 0), device.LastBufferCreate);
            return 0;
        });

    [Fact]
    public void AThirdOfAStepRoundsInFloat()
        => Matrox(4, 8, (dx8, device, d) =>
        {
            var v = MemoryMarshal.Cast<byte, float>(device.Buffers[1].Bytes);
            // d = 3.0f; x 1: u = 1/3 (0x3EAAAAAB); u - 0.5 = 0xBE2AAAAA; u * 3 = 1.0 rounded (0x3F800000)
            int at = 1 * 13;
            Assert.Equal(0x3EAAAAABu, BitConverter.SingleToUInt32Bits(v[at + 7]));
            Assert.Equal(0xBE2AAAAAu, BitConverter.SingleToUInt32Bits(v[at + 0]));
            Assert.Equal(0x3F800000u, BitConverter.SingleToUInt32Bits(v[at + 11]));
            return 0;
        });

    [Fact]
    public void TheQuadsTakeTheBoundsOfTheirCornersAndOneUp()
        => Matrox(3, 8, (dx8, device, d) =>
        {
            Assert.Equal(4, d.QuadCount);
            var q = d.Quads!;
            Assert.Equal((0u, 3u, 1u, 4u), (q[0].Index0, q[0].Index1, q[0].Index2, q[0].Index3));
            Assert.Equal((4u, 7u, 5u, 8u), (q[3].Index0, q[3].Index1, q[3].Index2, q[3].Index3));
            Assert.Equal(new Vector3(-0.25f, -0.25f, 0.5f), q[0].Center);
            Assert.Equal(new Vector3(0.25f, 0.25f, 0.5f), q[0].Extent);
            Assert.Equal(new Vector3(0.25f, 0.25f, 0.5f), q[3].Center);
            Assert.Equal(new Vector3(0.25f, -0.25f, 0.5f), q[1].Center);
            return 0;
        });

    [Fact]
    public void TheBoundsTakeAnUnorderedPointAsMaximumOnly()
    {
        var quad = new EnbLandDisplacementQuad();
        Span<Vector3> p = stackalloc Vector3[8];
        for (int i = 0; i < 8; i++) p[i] = new Vector3(i, -i, 1);
        p[7] = new Vector3(float.NaN, -7, 1);
        EnbLandDisplacement.Bounds(ref quad, p);
        // x: the minimum stays 0 (NaN is not greater), the maximum becomes NaN (FCOM sets C0 when unordered).
        Assert.True(float.IsNaN(quad.Center.X));
        Assert.Equal((-3.5f, 1f), (quad.Center.Y, quad.Center.Z));
        Assert.Equal((3.5f, 0f), (quad.Extent.Y, quad.Extent.Z));
    }

    [Fact]
    public void TheShaderIsTheAssembledTextWithTheRetailDeclaration()
        => Matrox(3, 8, (dx8, device, d) =>
        {
            var created = device.VertexShaders.Single();
            Assert.Equal(1u, d.VertexShader);
            Assert.Equal(0u, created.Usage);
            Assert.Equal(23, created.Declaration.Length);
            Assert.Equal(0x88000000u, created.Declaration[0]);
            Assert.Equal(new uint[] { 0x20000000, 0x40020000, 0x40030003, 0x40030007, 0x40010008, 0xFFFFFFFF }, created.Declaration[17..]);
            var shader = new EnbD3DXBufferSlot();
            byte[] text = EnbLandDisplacement.ShaderText;
            Assert.Equal(326, text.Length);
            Assert.Equal(0, EnbD3DXAssemble.AssembleShader(new NoSystemModules(), text, text.Length, 0, null, shader, null));
            Assert.Equal(shader.Value!.GetBufferPointer(), created.Function);
            Assert.Equal(0xFFFE0101u, BinaryPrimitives.ReadUInt32LittleEndian(created.Function));
            return 0;
        });
}
