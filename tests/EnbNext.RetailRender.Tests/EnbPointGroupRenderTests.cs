using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>PointGroupClass Render 00954960, its expansion 00955FE0, the clamp 00490070 and the statics 00957370 /
/// 009579F0 / 009542B0.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbPointGroupRenderTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;

    public EnbPointGroupRenderTests()
    {
        _dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() };
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
        EnbVertexMaterialPresets.Init();
        EnbPointGroupClass.StaticInit(_dx8);
    }

    public void Dispose()
    {
        EnbPointGroupClass.StaticShutdown();
        EnbVertexMaterialPresets.Release();
        EnbW3DAssetManager.Instance = _saved;
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
    }

    /// <summary>00B11D34, the height of a triangle's part of its texture, from the client's own bytes.</summary>
    [InstalledRetailFact]
    public void The_triangles_height_is_the_clients()
    {
        byte[] client = File.ReadAllBytes(EnbNext.Assets.EnbInstalledAssetLocator.TryLocate()!.ClientExecutablePath);
        using var image = new System.Reflection.PortableExecutable.PEReader(new MemoryStream(client));
        int rva = 0xB11D34 - (int)image.PEHeaders.PEHeader!.ImageBase, section = image.PEHeaders.GetContainingSectionIndex(rva);
        var at = image.PEHeaders.SectionHeaders[section];
        Assert.Equal(BitConverter.ToSingle(client, at.PointerToRawData + rva - at.VirtualAddress), EnbPointGroupClass.TriFrameUVs[0]![3]);
    }

    [Fact]
    public void TheInitBuildsTheFrameGridsAndTheIndexBuffers()
    {
        var quad = EnbPointGroupClass.QuadFrameUVs[1]!;
        Assert.Equal(4 * 8, quad.Length);
        Assert.Equal(new[] { 0.5f, 0.5f, 0.5f, 1f, 1f, 1f, 1f, 0.5f }, quad.AsSpan(3 * 8, 8).ToArray());
        var tri = EnbPointGroupClass.TriFrameUVs[1]!;
        float high = 0.5f * 0.866f;
        Assert.Equal(new[] { 0.75f, 0.5f, 0.5f, high + 0.5f, 1f, high + 0.5f }, tri.AsSpan(3 * 6, 6).ToArray());
        Assert.Equal(new[] { 0.5f, 0f, 0f, 0.866f, 1f, 0.866f }, EnbPointGroupClass.TriFrameUVs[0]);
        var q = EnbPointGroupClass.QuadSortIndices!.SystemIndices!;
        Assert.Equal(1800, q.Length);
        Assert.Equal(new ushort[] { 0, 1, 2, 2, 3, 0 }, q.AsSpan(0, 6).ToArray());
        Assert.Equal(new ushort[] { 1196, 1197, 1198, 1198, 1199, 1196 }, q.AsSpan(1794, 6).ToArray());
        var t = EnbPointGroupClass.TriSortIndices!.SystemIndices!;
        Assert.Equal((ushort)1199, t[1199]);
        Assert.Equal(0x708, EnbPointGroupClass.QuadIndices!.IndexCount);
        Assert.NotNull(EnbPointGroupClass.PointMaterial);
        // orientation 0: c = the table at 256 (about 1), s = 0; orientation 64 a quarter turn.
        Assert.Equal(0f, EnbPointGroupClass.TriCorners[0], 5);
        Assert.Equal(-2f, EnbPointGroupClass.TriCorners[1], 5);
        Assert.Equal(2f, EnbPointGroupClass.TriCorners[64 * 9], 3);
        Assert.Equal(0f, EnbPointGroupClass.TriCorners[64 * 9 + 1], 3);
        Assert.Equal(-0.5f, EnbPointGroupClass.QuadCorners[0], 5);
        Assert.Equal(0.5f, EnbPointGroupClass.QuadCorners[1], 5);
        EnbPointGroupClass.StaticShutdown();
        Assert.Null(EnbPointGroupClass.QuadIndices);
        Assert.Null(EnbPointGroupClass.TriFrameUVs[0]);
        Assert.Null(EnbPointGroupClass.PointMaterial);
    }

    [Fact]
    public void TheClampKeepsTheUnitRange()
    {
        float[] c = [-0.5f, 0.25f, 2f, float.NaN];
        bool saved = EnbPointGroupClass.ClampByBits;
        EnbPointGroupClass.ClampByBits = false;
        try { EnbPointGroupClass.ClampColour(c); }
        finally { EnbPointGroupClass.ClampByBits = saved; }
        Assert.Equal(new[] { 0f, 0.25f, 1f, 0f }, c);
        // a positive NaN (0x7FC00000) is above 0x3F7FFFFF by its bits.
        float[] d = [-0.5f, 0.25f, 1f, BitConverter.UInt32BitsToSingle(0x7FC00000)];
        EnbPointGroupClass.ClampByBits = true;
        try { EnbPointGroupClass.ClampColour(d); }
        finally { EnbPointGroupClass.ClampByBits = saved; }
        Assert.Equal(new[] { 0f, 0.25f, 1f, 1f }, d);
        float[] e = [1f, 0.5f, 0.25f, 1f];
        Assert.Equal(0xFFFF7F3Fu, EnbPointGroupClass.PackClamped(e));
    }

    [Fact]
    public void TheQuadExpansionScalesTheOrientedCornersAndCopiesTheFrames()
    {
        var g = new EnbPointGroupClass { PointMode = 1 };
        g.SetFrameLog2Width(1);
        float[] points = [1f, 2f, 3f, -1f, 0f, 5f];
        g.Expand(points, null, [2f, 0.5f], [0, 64], [3, 6], 2, 2, out int vertices, out int polygons);
        Assert.Equal((8, 4), (vertices, polygons));
        var pos = EnbPointGroupClass.VertexPositions.Data;
        var corners = EnbPointGroupClass.QuadCorners;
        for (int c = 0; c < 4; c++)
            for (int j = 0; j < 3; j++)
            {
                Assert.Equal(2f * corners[3 * c + j] + points[j], pos[3 * c + j]);
                Assert.Equal(0.5f * corners[64 * 12 + 3 * c + j] + points[3 + j], pos[12 + 3 * c + j]);
            }
        Assert.Equal(16, EnbPointGroupClass.VertexPositions.Capacity);
        var uv = EnbPointGroupClass.VertexUVs.Data;
        // frame 6 & 3 = 2: row 1, column 0.
        Assert.Equal(EnbPointGroupClass.QuadFrameUVs[1]!.AsSpan(3 * 8, 8).ToArray(), uv.Slice(0, 8).ToArray());
        Assert.Equal(EnbPointGroupClass.QuadFrameUVs[1]!.AsSpan(2 * 8, 8).ToArray(), uv.Slice(8, 8).ToArray());
    }

    [Fact]
    public void TheScreenModeUsesTheResolutionAndTheSecondTriangleAboveOne()
    {
        _dx8.ResolutionWidth = 4;
        _dx8.ResolutionHeight = 2;
        var g = new EnbPointGroupClass { PointMode = 2 };
        g.SetArrays(default, default, default, default, default, default, 0, 0, 0, BitConverter.SingleToInt32Bits(2f), BitConverter.SingleToInt32Bits(1f));
        g.Expand([0f, 0f, 0f, 1f, 1f, 1f], null, [1f, 1.5f], null, null, 2, 2, out int vertices, out _);
        Assert.Equal(6, vertices);
        var pos = EnbPointGroupClass.VertexPositions.Data;
        // sx = 2 / 4, sy = 1 / 2; point 0 the first triangle, point 1 (size 1.5) the second.
        Assert.Equal(new[] { 0.25f, 0f, -1f, 0.5f, 0.5f, -1f, 0f, 0.5f, -1f }, pos.Slice(0, 9).ToArray());
        Assert.Equal(new[] { 1.5f, 0.75f, 0f, 1f + 0.5f * 2.7f, 2f, 0f, 1f + 0.5f * -0.7f, 2f, 0f }, pos.Slice(9, 9).ToArray());
    }

    [Fact]
    public void TheBatchWritesPositionColourAndFirstUv()
    {
        var g = new EnbPointGroupClass { PointMode = 0 };
        g.SetPointColor(1f, 0.5f, 0.25f);
        g.SetPointSize(2f);
        g.Expand([1f, 2f, 3f], null, null, null, null, 1, 1, out int vertices, out _);
        var bytes = new byte[vertices * 0x2C];
        g.FillBatch(bytes, 0, vertices, false);
        float F(int v, int at) => BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(v * 0x2C + at));
        var pos = EnbPointGroupClass.VertexPositions.Data;
        Assert.Equal((pos[6], pos[7], pos[8]), (F(2, 0), F(2, 4), F(2, 8)));
        Assert.Equal(0xFFFF7F3Fu, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(2 * 0x2C + 0x18)));
        Assert.Equal((0f, 0.866f), (F(1, 0x1C), F(1, 0x20)));
    }

    // Points with a size, an orientation and a frame each, straight or by a table: the same picture as from the values themselves.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EachArrayIsTakenForWhatItIsWithAndWithoutATable(bool table)
    {
        const int Room = 5000;                          // the vertices get room for all that the points' buffer holds
        var points = EnbShareBuffer<Vector3>.MakeZeroed(Room);
        EnbShareBuffer<Vector4> colours = [new(1f, 0f, 0f, 1f), new(0f, 1f, 0f, 1f), new(0f, 0f, 1f, 0.5f)];
        EnbShareBuffer<float> sizes = [1f, 2f, 3f];
        EnbShareBuffer<byte> orientations = [10, 70, 200], frames = [1, 2, 3];
        EnbShareBuffer<int> indices = table ? [2, 0] : default;
        for (int i = 0; i < 3; i++) points[i] = new Vector3(i, 10f * i, 100f);
        int[] of = table ? [2, 0] : [0, 1];
        var g = new EnbPointGroupClass { PointMode = 1 };
        g.SetFrameLog2Width(1);
        float[] Seen() => [.. EnbPointGroupClass.VertexPositions.Data[..24], .. EnbPointGroupClass.VertexUVs.Data[..16], .. EnbPointGroupClass.VertexColours.Data[..32]];
        g.Expand([.. of.SelectMany(i => new[] { (float)i, 10f * i, 100f })], [.. of.SelectMany(i => new[] { colours[i].X, colours[i].Y, colours[i].Z, colours[i].W })], [.. of.Select(i => sizes[i])],
            [.. of.Select(i => orientations[i])], [.. of.Select(i => frames[i])], 2, 2, out _, out _);
        var expected = Seen();
        EnbPointGroupClass.VertexPositions.Data[..24].Clear();
        EnbPointGroupClass.VertexUVs.Data[..16].Clear();
        g.SetArrays(points, colours, indices, sizes, orientations, frames, 2, 0, 0, 0, 0);
        var info = default(EnbRenderInfoClass);
        g.Render(ref info!, default);
        Assert.Equal(expected, Seen());
        Assert.True(EnbPointGroupClass.VertexPositions.Capacity >= 4 * Room);
        g.ScalarDeletingDestructor(1);
        Assert.Equal((1, 1, 1, 1, 1), (points.RefCount, colours.RefCount, sizes.RefCount, orientations.RefCount, frames.RefCount));
        points.ReleaseRef();
        colours.ReleaseRef();
        sizes.ReleaseRef();
        orientations.ReleaseRef();
        frames.ReleaseRef();
        indices.ReleaseRef();
    }

    [Fact]
    public void WithoutATableThePointsAndColoursAreReadAsTheyLie()
    {
        var g = new EnbPointGroupClass { PointMode = 1 };
        var points = EnbShareBuffer<Vector3>.MakeZeroed(2);
        var colours = EnbShareBuffer<Vector4>.MakeZeroed(2);
        points[1] = new Vector3(5f, 6f, 7f);
        colours[1] = new Vector4(0.25f, 0.5f, 0.75f, 1f);
        g.SetArrays(points, colours, default, default, default, default, 2, 0, 0, 0, 0);
        var info = default(EnbRenderInfoClass);
        g.Render(ref info!, default);
        // The second point's first corner.
        var corner = EnbPointGroupClass.QuadCorners.AsSpan(0, 3);
        Assert.Equal([g.DefaultSize * corner[0] + 5f, g.DefaultSize * corner[1] + 6f, g.DefaultSize * corner[2] + 7f],
            EnbPointGroupClass.VertexPositions.Data.Slice(12, 3).ToArray());
        Assert.Equal([0.25f, 0.5f, 0.75f, 1f], EnbPointGroupClass.VertexColours.Data.Slice(16, 4).ToArray());
    }

    [Fact]
    public void RenderDrawsInBatchesOfTwelveHundredAndRestoresTheView()
    {
        var view = Matrix4x4.CreateTranslation(1f, 2f, 3f);
        _dx8.SetViewTransform(view);
        var g = new EnbPointGroupClass { PointMode = 1 };
        var pts = EnbShareBuffer<Vector3>.MakeZeroed(400);
        g.SetArrays(pts, default, default, default, default, default, 400, 0, 0, 0, 0);
        var ri153_18 = default(EnbRenderInfoClass);
        g.Render(ref ri153_18!, default);
        var draws = _device.Calls.Where(c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, draws.Count);
        Assert.EndsWith(" 600", draws[0]);
        Assert.EndsWith(" 200", draws[1]);
        Assert.Equal(view, _dx8.View);
        Assert.Equal(Matrix4x4.Identity, _dx8.World);
        Assert.Same(EnbPointGroupClass.PointMaterial, _dx8.CachedMaterial);
        // no texture: 0x10000 off; no colour array and white but not opaque enough? 1.0 > 0.9961: opaque, no texture -> 0x400.
        Assert.Equal((EnbPointGroupClass.PresetShaderC010F8 & 0xFFF7E7FFu | 0x400u) & 0xFFFEFFFFu, g.Shader);
        Assert.Equal(g.Shader, _dx8.Shader);
    }
}
