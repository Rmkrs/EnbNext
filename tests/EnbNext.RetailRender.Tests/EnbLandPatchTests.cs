using System.Runtime.InteropServices;

namespace EnbNext.RetailRender.Tests;

// The detail map comes through the static EnbW3DAssetManager.Instance, which EnbTextureLoadTests.WithFiles sets.
[Collection("RetailRenderStatics")]
public sealed class EnbLandPatchTests
{
    private static byte[] Text(string s) => System.Text.Encoding.Latin1.GetBytes(s);

    private static ushort[] Indices(EnbIndexBufferClass buffer)
        => MemoryMarshal.Cast<byte, ushort>(((RecordingDX8Device.Buffer)buffer.DeviceBuffer!).Lock(0, 0, 0)).ToArray();

    private static EnbLandClass SetUp(EnbDX8Wrapper dx8, TestFileFactory factory)
    {
        factory.Files["land.ini"] = new ByteFile(Text("[LAND]\nCOLOR_MAP=c.tga\nDETAIL_MAP=d.tga\nXDETAIL_SCALE=4\nPatch_Grid_Width=2\n"
            + "[HEIGHTMAP]\nHEIGHT_MAP=h.hgt\nVSCALE=16\nFLIP_PGM=FALSE\n"));
        factory.Files["h.hgt"] = new ByteFile(Text("P2 4 4 255 " + string.Join(' ', Enumerable.Range(1, 16))));
        factory.Files["h.pld"] = new ByteFile([]) { Available = false, Name = "h.pld" };
        factory.Files["c.tga"] = new ByteFile(EnbTextureLoadTests.Tga(4, 4, 24, 0x20));
        factory.Files["d.tga"] = new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32));
        var land = new EnbLandClass();
        Assert.True(land.Setup(dx8, factory, "land.ini", false));
        return land;
    }

    [Fact]
    public void TheStripAndEdgeIndexBuffersFollowTheAsm()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            var land = SetUp(dx8, factory);
            // Field 4 samples, grid 2: patches span 2 samples, 3 vertices a side.
            Assert.Equal(3, land.PatchVertsPerSide);
            Assert.Equal(new[] { 14, 4, -2, -2, -2 }, land.StripIndexCounts);
            Assert.Equal(new ushort[] { 3, 0, 4, 1, 5, 2, 5, 5, 5, 8, 4, 7, 3, 6, 6, 6 }, Indices(land.StripIndexBuffers[0]!));
            Assert.Equal(new ushort[] { 6, 0, 8, 2, 8, 8 }, Indices(land.StripIndexBuffers[1]!));
            Assert.Equal((ushort)0, land.StripIndexBuffers[4]!.IndexCount);
            Assert.Null(land.EdgeIndexBuffers[0]);
            Assert.Equal(new[] { 0, 12, 0, 0, 0 }, land.EdgeIndexCounts);
            Assert.Equal(new ushort[] { 0, 6, 3, 2, 5, 8, 0, 1, 2, 6, 8, 7 }, Indices(land.EdgeIndexBuffers[1]!));
            return 0;
        });

    [Fact]
    public void EachPatchFillsItsVerticesFromTheHeightField()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            var land = SetUp(dx8, factory);
            Assert.Equal(4, land.Patches!.Length);
            // Index y * grid + x: patch 1 is x 1 (x0 = 2), y 0.
            var patch = land.Patches[1]!;
            Assert.Same(land, patch.Land);
            Assert.Equal((3, 9), (patch.Side, patch.VertexCount));
            Assert.Equal(0x202u, patch.Vertices!.Layout.Fvf);
            var v = MemoryMarshal.Cast<byte, float>(((RecordingDX8Device.Buffer)patch.Vertices.DeviceBuffer!).Lock(0, 0, 0)).ToArray();
            Assert.Equal(9 * 7, v.Length);
            // Heights h(x, y) = y * 4 + x + 1, x wrapping by the mask; ScaleZ = 16 / 16 = 1.
            Assert.Equal(new[] { 0f, 0f, 3f, 0.5f, 0f, 2f, 0f }, v[..7]);
            // Row 1, column 2: x = 4 wraps to 0 for the height (5) but not for u (1.0).
            Assert.Equal(new[] { 2f, 1f, 5f, 1f, 0.25f, 4f, 0.25f }, v[(5 * 7)..(6 * 7)]);
            // Lowest 1 (row 0, column 2), highest 12 (row 2, column 1).
            Assert.Equal(6.5f, patch.MidHeight);
            var corner = land.Patches[2]!; // x 0, y 1: y0 = 2.
            var w = MemoryMarshal.Cast<byte, float>(((RecordingDX8Device.Buffer)corner.Vertices!.DeviceBuffer!).Lock(0, 0, 0)).ToArray();
            Assert.Equal(new[] { 0f, 0f, 9f, 0f, 0.5f, 0f, 0.5f }, w[..7]);
            return 0;
        });
}
