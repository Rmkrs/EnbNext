using System.Numerics;
using System.Runtime.InteropServices;

namespace EnbNext.RetailRender.Tests;

/// <summary>Line3DClass (00B115E8 with 00AE8754): the line as a thin box.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbLine3DTests : IDisposable
{
    private sealed class Holder : EnbRenderObjClass
    {
        public int Updated;
        public override void UpdateObjSpaceBoundingVolumes() => Updated++;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 0;
    }

    private sealed class SortList : EnbStaticSortListClass
    {
        public readonly List<(EnbRenderObjClass, uint)> Added = [];
        public override void Add(EnbRenderObjClass obj, uint level) => Added.Add((obj, level));
        public override void RenderBuckets(ref EnbRenderInfoClass rinfo, EnbMeshRenderer renderer) { }
    }

    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly RecordingDX8Device _device = new();

    public EnbLine3DTests()
    {
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.ReleaseGlobalBuffers();
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() } };
        EnbVertexMaterialPresets.Init();
    }

    public void Dispose()
    {
        EnbVertexMaterialPresets.Release();
        EnbW3DAssetManager.Instance = _saved;
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.ReleaseGlobalBuffers();
    }

    private static EnbLine3DClass Line(float opacity = 0.5f) => new(new Vector3(1f, 2f, 3f), new Vector3(1f, 2f, 13f), 4f, 0.25f, 0.5f, 1f, opacity);

    [Fact]
    public void ItIsABoxFromPointToPoint()
    {
        var line = Line();
        Assert.Equal((10f, 4f, 0x884B3u, 0, 6, 12), (line.Length, line.Width, line.Shader, line.SortLevel, line.GetClassId(), line.GetNumPolys()));
        Assert.Equal([new(0f, -2f, -2f), new(0f, 2f, -2f), new(0f, -2f, 2f), new(0f, 2f, 2f), new(10f, -2f, -2f), new(10f, 2f, -2f), new(10f, -2f, 2f), new(10f, 2f, 2f)], line.Corners);
        Assert.Equal(EnbMatrix3D.BuildTransformBetweenPoints(new Vector3(1f, 2f, 3f), new Vector3(1f, 2f, 13f), 0f), line.Transform);
        Assert.Equal((1f, 1f), (line.Transform.M31, line.Transform.M11 + 1f)); // its x goes up
        var sphere = new EnbSphereClass();
        line.GetObjectSphere(ref sphere);
        var box = new EnbAABoxClass { Extent = Vector3.One };
        line.GetObjectBox(ref box);
        Assert.Equal((new Vector3(5f, 0f, 0f), 5f, new Vector3(5f, 0f, 0f), new Vector3(5f, 0f, 0f)), (sphere.Center, sphere.Radius, box.Center, box.Extent));
        Assert.Equal(0x8441Bu, Line(1f).Shader);
        Assert.Equal(0x884B3u, Line(float.NaN).Shader);
    }

    [Fact]
    public void ItsSizeAndItsEndsChange()
    {
        var line = Line();
        var holder = new Holder();
        line.SetContainer(holder);
        line.Bits |= EnbRenderObjBits.BoundsValid;
        line.Scale(2f);
        Assert.Equal((20f, 8f, new Vector3(20f, 4f, -4f), 1, false), (line.Length, line.Width, line.Corners[5], holder.Updated, line.Bits.HasFlag(EnbRenderObjBits.BoundsValid)));
        line.Scale(0.5f, 3f, 5f);
        Assert.Equal((10f, 24f, new Vector3(10f, 12f, -20f), 2), (line.Length, line.Width, line.Corners[5], holder.Updated));
        line.SetEndpoints(Vector3.Zero, new Vector3(0f, 5f, 0f));
        Assert.Equal((5f, 24f, new Vector3(5f, 12f, -20f), 4), (line.Length, line.Width, line.Corners[5], holder.Updated));
        Assert.Equal((0f, 1f, 0f), (line.Transform.M11, line.Transform.M21, line.Transform.M31));
        line.SetEndpoints(Vector3.One, Vector3.One);
        Assert.Equal((0.001f, 0.001f), (line.Length, line.Corners[7].X));
        line.SetEndpoints(Vector3.Zero, new Vector3(float.NaN, 0f, 0f));
        Assert.Equal(0.001f, line.Length);
        for (int i = 1; i < 100; i++) // the length is written, not worked out from the scale
        {
            line.SetEndpoints(Vector3.Zero, new Vector3(i * 0.37f, 0f, 0f));
            Assert.Equal(MathF.Sqrt(i * 0.37f * (i * 0.37f)), line.Length);
        }
        line.SetEndpoints(Vector3.Zero, new Vector3(3f, 0f, 0f)); // and it comes back
        Assert.Equal((3f, 3f), (line.Length, line.Corners[7].X), (a, b) => a.Item1 == b.Item1 && MathF.Abs(a.Item2 - b.Item2) < 1e-4f);
    }

    [Fact]
    public void ACopyHasItsOwnCorners()
    {
        var line = Line();
        line.SetStaticSortLevel(7);
        var copy = Assert.IsType<EnbLine3DClass>(line.Clone());
        line.Scale(2f);
        Assert.Equal((10f, 4f, 0x884B3u, new Vector4(0.25f, 0.5f, 1f, 0.5f), 7, new Vector3(10f, 2f, 2f)), (copy.Length, copy.Width, copy.Shader, copy.Color, copy.GetStaticSortLevel(), copy.Corners[7]));
        Assert.Equal(line.Transform, copy.Transform);
    }

    [Fact]
    public void ItDrawsTwelveTrianglesInOneColour()
    {
        var line = Line();
        var rinfo = new EnbRenderInfoClass();
        line.Render(ref rinfo);
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        Assert.Contains("DrawIndexedPrimitive 4 0 8 0 12", _device.Calls);
        Assert.Equal(0x884B3u, dx8.Shader);
        var t = line.Transform;
        Assert.Equal(new Matrix4x4(t.M11, t.M21, t.M31, 0f, t.M12, t.M22, t.M32, 0f, t.M13, t.M23, t.M33, 0f, t.M14, t.M24, t.M34, 1f), dx8.World);
        var vertices = ((RecordingDX8Device.Buffer)EnbDynamicVBAccess.GpuBuffer!.DeviceBuffer!).Bytes;
        for (int i = 0; i < 8; i++)
        {
            Assert.Equal(line.Corners[i], MemoryMarshal.Read<Vector3>(vertices.AsSpan(i * 0x2C)));
            Assert.Equal(0x7F3F7FFFu, MemoryMarshal.Read<uint>(vertices.AsSpan(i * 0x2C + 0x18)));
        }
        var indices = MemoryMarshal.Cast<byte, ushort>(((RecordingDX8Device.Buffer)EnbDynamicIBAccess.GpuBuffer!.DeviceBuffer!).Bytes.AsSpan(0, 72)).ToArray();
        Assert.Equal([3, 5, 1, 7, 5, 3, 1, 5, 0, 5, 4, 0, 4, 2, 0, 4, 6, 2, 7, 3, 2, 6, 7, 2, 7, 6, 5, 5, 6, 4, 2, 3, 1, 2, 1, 0], indices);
        // Every edge of the closed box is walked once each way.
        var edges = new HashSet<(int, int)>();
        for (int i = 0; i < 36; i += 3)
            foreach (var edge in new[] { (indices[i], indices[i + 1]), (indices[i + 1], indices[i + 2]), (indices[i + 2], indices[i]) }) Assert.True(edges.Add(edge));
        Assert.All(edges, e => Assert.Contains((e.Item2, e.Item1), edges));

        _device.Calls.Clear();
        line.SetHidden(true);
        line.Render(ref rinfo);
        Assert.Empty(_device.Calls);
        line.SetHidden(false);

        _device.Calls.EnsureCapacity(100000);
        ((RecordingDX8Device.Buffer)EnbDynamicVBAccess.GpuBuffer!.DeviceBuffer!).Locks.EnsureCapacity(300);
        ((RecordingDX8Device.Buffer)EnbDynamicIBAccess.GpuBuffer!.DeviceBuffer!).Locks.EnsureCapacity(300);
        int material = EnbVertexMaterialPresets.Get(0) is { } preset ? preset.RefCount : 0;
        line.Render(ref rinfo);
        Assert.Equal(material, EnbVertexMaterialPresets.Get(0) is { } again ? again.RefCount - 1 : 0);
    }

    private static byte[] Drawn(EnbLine3DClass line, int first = 0)
    {
        var rinfo = new EnbRenderInfoClass();
        line.Render(ref rinfo);
        return ((RecordingDX8Device.Buffer)EnbDynamicVBAccess.GpuBuffer!.DeviceBuffer!).Bytes.AsSpan(first * 0x2C, 8 * 0x2C).ToArray();
    }

    private static Vector3[] Places(byte[] vertices) => [.. Enumerable.Range(0, 8).Select(i => MemoryMarshal.Read<Vector3>(vertices.AsSpan(i * 0x2C)))];

    [Fact]
    public void ALineWithoutALengthAndAnyWidthIsDrawnAllTheSame()
    {
        var none = new EnbLine3DClass(Vector3.One, Vector3.One, 4f, 1f, 1f, 1f, 1f);
        Assert.Equal(0f, none.Length);
        var places = Places(Drawn(none));
        Assert.Equal([new(0f, -2f, -2f), new(0f, 2f, -2f), new(0f, -2f, 2f), new(0f, 2f, 2f), new(0f, -2f, -2f), new(0f, 2f, -2f), new(0f, -2f, 2f), new(0f, 2f, 2f)], places);
        Assert.Contains("DrawIndexedPrimitive 4 0 8 0 12", _device.Calls);

        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.ReleaseGlobalBuffers();
        foreach (float width in new[] { 0f, 0.5f, 6f })
        {
            EnbDynamicVBAccess.ReleaseGlobalBuffers();
            var line = new EnbLine3DClass(Vector3.Zero, new Vector3(7f, 0f, 0f), width, 1f, 1f, 1f, 1f);
            float h = width / 2f;
            Assert.Equal([new(0f, -h, -h), new(0f, h, -h), new(0f, -h, h), new(0f, h, h), new(7f, -h, -h), new(7f, h, -h), new(7f, -h, h), new(7f, h, h)], Places(Drawn(line)));
        }
    }

    [Fact]
    public void ItsDrawingTakesTheTextureAwayAndGivesTheBuffersBack()
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        var texture = new EnbTextureClass(dx8, "a.tga", 0, 0, false);
        dx8.SetTexture(0, texture);
        Assert.Same(texture, dx8.CachedTextures[0]);
        var line = Line();
        Drawn(line);
        Assert.Null(dx8.CachedTextures[0]);

        // Both ranges are behind it now, nobody holds them, and the next line comes after it in the same buffers.
        Assert.Equal((false, 8, false, 0x24), (EnbDynamicVBAccess.GpuInUse, EnbDynamicVBAccess.GpuCursor, EnbDynamicIBAccess.GpuInUse, EnbDynamicIBAccess.GpuCursor));
        var (vertices, indices) = (EnbDynamicVBAccess.GpuBuffer!, EnbDynamicIBAccess.GpuBuffer!);
        var counts = (vertices.RefCount, indices.RefCount);
        line.Scale(2f);
        Assert.Equal(line.Corners, Places(Drawn(line, 8)));
        Assert.Equal((false, 16, false, 0x48), (EnbDynamicVBAccess.GpuInUse, EnbDynamicVBAccess.GpuCursor, EnbDynamicIBAccess.GpuInUse, EnbDynamicIBAccess.GpuCursor));
        Assert.Same(vertices, EnbDynamicVBAccess.GpuBuffer);
        Assert.Equal(counts, (vertices.RefCount, indices.RefCount));
        Assert.Equal(2, _device.Calls.Count(call => call.StartsWith("DrawIndexedPrimitive") && call.EndsWith(" 12")));

        // Hidden it takes no part of them.
        line.SetHidden(true);
        var rinfo = new EnbRenderInfoClass();
        line.Render(ref rinfo);
        Assert.Equal((16, 0x48), (EnbDynamicVBAccess.GpuCursor, EnbDynamicIBAccess.GpuCursor));
        line.SetHidden(false);

        // With a level, while nothing is sorted, it draws at once and is in no list.
        var (list, admission) = (EnbWW3D.StaticSortList, EnbWW3D.StaticSortAdmissionEnabled);
        try
        {
            var sort = new SortList();
            (EnbWW3D.StaticSortList, EnbWW3D.StaticSortAdmissionEnabled) = (sort, false);
            line.SetStaticSortLevel(5);
            line.Render(ref rinfo);
            Assert.Empty(sort.Added);
            Assert.Equal((24, 3), (EnbDynamicVBAccess.GpuCursor, _device.Calls.Count(call => call.StartsWith("DrawIndexedPrimitive"))));
        }
        finally { (EnbWW3D.StaticSortList, EnbWW3D.StaticSortAdmissionEnabled) = (list, admission); }
        dx8.SetTexture(0, null);
        texture.ReleaseRef();
    }

    [Fact]
    public void WithALevelItWaitsForItsTurn()
    {
        var (list, admission) = (EnbWW3D.StaticSortList, EnbWW3D.StaticSortAdmissionEnabled);
        try
        {
            var sort = new SortList();
            (EnbWW3D.StaticSortList, EnbWW3D.StaticSortAdmissionEnabled) = (sort, true);
            var line = Line();
            var rinfo = new EnbRenderInfoClass();
            line.Render(ref rinfo);
            Assert.Empty(sort.Added);
            line.SetStaticSortLevel(5);
            line.SetHidden(true); // not asked here
            _device.Calls.Clear();
            line.Render(ref rinfo);
            Assert.Equal([(line, 5u)], sort.Added);
            Assert.Empty(_device.Calls);
            EnbWW3D.StaticSortAdmissionEnabled = false;
            line.SetHidden(false);
            line.Render(ref rinfo);
            Assert.Single(sort.Added);
            Assert.NotEmpty(_device.Calls);
        }
        finally { (EnbWW3D.StaticSortList, EnbWW3D.StaticSortAdmissionEnabled) = (list, admission); }
    }
}
