using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>SegmentedLineClass's own slots (vtable 00B121BC): the bounds, the level of detail, the ray cast, the destructor
/// and the way into the renderer 009BEB20. Expected values by hand from the client's code.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbSegmentedLineRenderTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbStaticSortListClass? _savedList = EnbWW3D.StaticSortList;
    private readonly bool _savedAdmission = EnbWW3D.StaticSortAdmissionEnabled;
    private readonly RecordingDX8Device _device = new();

    public EnbSegmentedLineRenderTests()
    {
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.ReleaseGlobalBuffers();
        EnbPredictiveLodOptimizer.Clear();
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() } };
        EnbVertexMaterialPresets.Init();
        EnbWW3D.StaticSortAdmissionEnabled = false;
    }

    public void Dispose()
    {
        EnbPredictiveLodOptimizer.Clear();
        EnbVertexMaterialPresets.Release();
        EnbWW3D.StaticSortAdmissionEnabled = _savedAdmission;
        EnbWW3D.StaticSortList = _savedList;
        EnbW3DAssetManager.Instance = _savedAssets;
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.ReleaseGlobalBuffers();
    }

    private static EnbSegmentedLineClass Line(float width, params Vector3[] points)
    {
        var line = new EnbSegmentedLineClass();
        line.SetShader(EnbRenderStateEffectPass.ShaderPresets[0]);
        line.SetPoints(points.Length, points);
        line.SetWidth(width);
        return line;
    }

    private static readonly Vector3[] Bent = [new(0, 0, 0), new(10, 0, 0), new(10, 4, -2)];

    [Fact]
    public void The_box_is_the_range_of_the_points_and_half_the_width()
    {
        var line = Line(2f, Bent);
        var box = new EnbAABoxClass();
        line.GetObjectBox(ref box);
        Assert.Equal((new Vector3(5, 2, -1), new Vector3(6, 3, 2)), (box.Center, box.Extent));
        var sphere = new EnbSphereClass();
        line.GetObjectSphere(ref sphere);
        Assert.Equal((new Vector3(5, 2, -1), 7f), (sphere.Center, sphere.Radius));

        // Without a level the noise does not count.
        line.SetNoiseAmplitude(3f);
        line.GetObjectBox(ref box);
        Assert.Equal((new Vector3(5, 2, -1), new Vector3(6, 3, 2)), (box.Center, box.Extent));

        // The midpoints (5, 0, 0) and (10, 2, -1), 7 = 2 * noise + half the width around them.
        line.SetSubdivisionLevels(2);
        line.GetObjectBox(ref box);
        Assert.Equal((new Vector3(7.5f, 1, -0.5f), new Vector3(9.5f, 8, 7.5f)), (box.Center, box.Extent));

        // The points reach farther than the midpoints.
        line.SetNoiseAmplitude(0.5f);
        line.GetObjectBox(ref box);
        Assert.Equal((new Vector3(5.5f, 1.5f, -0.5f), new Vector3(6.5f, 3.5f, 2.5f)), (box.Center, box.Extent));

        var empty = new EnbSegmentedLineClass();
        empty.GetObjectBox(ref box);
        Assert.Equal((Vector3.Zero, Vector3.One), (box.Center, box.Extent));
    }

    [Fact]
    public void The_box_takes_a_nan_as_the_new_minimum_except_in_z()
    {
        var box = new EnbAABoxClass();
        Line(0f, new Vector3(1), new Vector3(float.NaN, 2, 3), new Vector3(5, 6, 7)).GetObjectBox(ref box);
        // x: the minimum is NaN, and 5 is not below it but unordered, so it takes its place.
        Assert.Equal((5f, 0f), (box.Center.X, box.Extent.X));
        Line(0f, new Vector3(1), new Vector3(2, 3, float.NaN), new Vector3(5, 6, 7)).GetObjectBox(ref box);
        Assert.Equal((4f, 3f), (box.Center.Z, box.Extent.Z));
    }

    [Fact]
    public void The_level_of_detail_is_the_renderers_subdivision()
    {
        var line = Line(1f, Bent);
        Assert.Equal((4, 0, 0), (line.GetNumPolys(), line.GetLodLevel(), line.GetLodCount()));
        Assert.Equal(0f, new EnbSegmentedLineClass().GetValue() - EnbPredictiveLodOptimizer.AtMinLod);
        line.SetSubdivisionLevels(3);
        line.SetLodLevel(2);
        Assert.Equal((16, 2, 3, 2u), (line.GetNumPolys(), line.GetLodLevel(), line.GetLodCount(), line.LineRenderer.Word1C));
        Assert.Equal(16f, line.GetCost());
        line.ScreenSize = 8f;
        Assert.Equal(0.4990234375f, line.GetValue());           // (1 - 0.5 / 256) * 8 / 16
        Assert.Equal(0.2498779296875f, line.GetPostIncrementValue()); // (1 - 0.5 / 1024) * 8 / 32
        line.IncrementLod();
        Assert.Equal((3, EnbPredictiveLodOptimizer.AtMaxLod), (line.GetLodLevel(), line.GetPostIncrementValue()));
        line.IncrementLod();
        Assert.Equal(3, line.GetLodLevel());
        for (int i = 2; i >= 0; i--)
        {
            line.DecrementLod();
            Assert.Equal(i, line.GetLodLevel());
        }
        line.DecrementLod();
        Assert.Equal((0, EnbPredictiveLodOptimizer.AtMinLod), (line.GetLodLevel(), line.GetValue()));
        line.SetLodLevel(9);
        Assert.Equal(3, line.GetLodLevel());
        line.SetLodLevel(-1);
        Assert.Equal(0, line.GetLodLevel());
    }

    [Fact]
    public void Only_a_line_with_levels_is_listed_for_the_optimizer()
    {
        var camera = new EnbCameraClass();
        var line = Line(1f, new Vector3(-1, 0, -10), new Vector3(1, 0, -10));
        line.LineRenderer.Word1C = 5;
        line.PrepareLod(camera);
        Assert.Equal((0, 0, 2f), (line.GetLodLevel(), EnbPredictiveLodOptimizer.ObjectCount, EnbPredictiveLodOptimizer.TotalCost));
        Assert.True(line.ScreenSize > 0f);
        Assert.Equal(line.GetScreenSize(camera), line.ScreenSize);
        line.SetSubdivisionLevels(4);
        line.LineRenderer.Word1C = 5;
        line.PrepareLod(camera);
        Assert.Equal((4, 1, 2f + 32f), (line.GetLodLevel(), EnbPredictiveLodOptimizer.ObjectCount, EnbPredictiveLodOptimizer.TotalCost));
        Assert.Same(line, EnbPredictiveLodOptimizer.Listed[0]);
    }

    private static EnbRayCollisionTest Ray(Vector3 from, Vector3 direction, float length) => new()
    {
        CollisionType = 1,
        Result = new EnbCastResultStruct { Fraction = 1f },
        Ray = new EnbLineSegClass { P0 = from, P1 = from + direction * length, Delta = direction * length, Direction = direction, Length = length },
    };

    [Fact]
    public void A_ray_hits_where_it_passes_the_line_within_its_width()
    {
        var line = Line(1f, new Vector3(-10, 0, 0), new Vector3(10, 0, 0));
        line.SetTransform(new EnbMatrix3D { M11 = 1, M22 = 1, M33 = 1, M34 = 5 });
        var down = -Vector3.UnitZ;
        var test = Ray(new Vector3(3, 0.5f, 10), down, 10);
        Assert.True(line.CastRay(ref test));
        Assert.Equal(0.5f, test.Result.Fraction, 6); // 00447C40 is an approximation, so not exactly
        Assert.Equal(0xD, test.Result.SurfaceType);
        Assert.Same(line, test.CollidedRenderObj);

        line.SetWidth(0.5f);
        test = Ray(new Vector3(3, 0.5f, 10), down, 10);
        Assert.True(line.CastRay(ref test));     // as far away as it is wide
        line.SetWidth(0.4f);
        test = Ray(new Vector3(3, 0.5f, 10), down, 10);
        Assert.False(line.CastRay(ref test));    // too far beside it
        Assert.Null(test.CollidedRenderObj);
        line.SetWidth(1f);
        test = Ray(new Vector3(3, 0, 10), down, 10) with { CollisionType = 0 };
        Assert.False(line.CastRay(ref test));
        test = Ray(new Vector3(3, 0, 0), down, 10);
        Assert.False(line.CastRay(ref test));    // behind the start
        test = Ray(new Vector3(3, 0, 10), Vector3.UnitX, 10);
        Assert.False(line.CastRay(ref test));    // parallel
        test = Ray(new Vector3(3, 0, 10), down, 10);
        test.Result.Fraction = 0.4f;
        Assert.False(line.CastRay(ref test));    // something nearer was hit before
        test = Ray(new Vector3(50, 0, 10), down, 10);
        Assert.True(line.CastRay(ref test));     // the ends of a segment do not count, as in retail
    }

    [Fact]
    public void The_first_segment_that_is_hit_ends_the_cast()
    {
        // The second segment runs back 1.4 above the first at x = 3.
        var line = Line(1f, new Vector3(-10, 0, 0), new Vector3(10, 0, 0), new Vector3(-10, 0, 4));
        var test = Ray(new Vector3(3, 0, 5), -Vector3.UnitZ, 10);
        Assert.True(line.CastRay(ref test));
        Assert.Equal(0.5f, test.Result.Fraction, 6);
        // From the side: only the second segment is within reach.
        line.SetPoint(0, new Vector3(-10, 5, 0));
        line.SetPoint(1, new Vector3(10, 5, 0));
        line.SetWidth(3f);
        test = Ray(new Vector3(-10, 0, 9), -Vector3.UnitZ, 10);
        Assert.True(line.CastRay(ref test));
    }

    [Fact]
    public unsafe void The_last_reference_gives_back_the_texture_and_the_points()
    {
        var texture = new EnbTextureClass(EnbW3DAssetManager.Instance!.Dx8!, "line.tga", 0, 0, false);
        var line = Line(1f, Bent);
        line.SetTexture(texture);
        Assert.Equal(2, texture.RefCount);
        Assert.True(line.PointLocations.Data != null);
        line.ReleaseRef();
        Assert.Equal(1, texture.RefCount);
        Assert.Null(line.LineRenderer.Texture);
        Assert.True(line.PointLocations.Data == null);
    }

    private int Draws() => _device.Calls.Count(c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal));

    [Fact]
    public unsafe void One_point_is_no_line_and_a_drawn_line_gives_its_blocks_back()
    {
        var info = new EnbRenderInfoClass(new EnbCameraClass());
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        var world = Matrix4x4.CreateTranslation(1f, 2f, 3f);
        dx8.SetWorldTransform(world);
        var single = Line(1f);
        single.PointLocations.Add(new Vector3(0, 0, -10)); // SetPoints takes no fewer than two
        single.Render(ref info);
        Assert.Equal((1, 0), (single.PointLocations.Count, Draws()));
        // It does not reach the renderer, which would draw nothing of it either but leaves the identity as the world.
        Assert.Equal(world, dx8.World);
        var line = Line(1f, new Vector3(-1, 0, -10), new Vector3(1, 0, -10), new Vector3(1, 3, -10));
        // This collection runs alone, so the process's heap is this test's.
        uint before = EnbNext.RetailMath.EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        for (int i = 0; i < 20; i++) line.Render(ref info);
        Assert.Equal(20, Draws());
        Assert.Equal(Matrix4x4.Identity, dx8.World);
        Assert.Equal(before, EnbNext.RetailMath.EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
    }

    [Fact]
    public void A_visible_line_is_drawn_and_a_translucent_one_waits_in_the_static_sort_list()
    {
        var info = new EnbRenderInfoClass(new EnbCameraClass());
        var line = Line(1f, new Vector3(-1, 0, -10), new Vector3(1, 0, -10), new Vector3(1, 3, -10));
        line.SetHidden(true);
        line.Render(ref info);
        Assert.Equal(0, Draws());
        line.SetHidden(false);
        line.Render(ref info);
        Assert.Equal(1, Draws());
        line.SetSubdivisionLevels(6);
        line.SetLodLevel(6);
        line.Render(ref info);   // 3 points a chunk at level 6: still one chunk
        Assert.Equal(2, Draws());
        line.SetSubdivisionLevels(7);
        line.SetLodLevel(7);
        // 2 points a chunk: the second chunk of a line without colours of its points reads through null in retail (009BF36E adds the
        // offset to the null pointer), so a line has at most (0x80 >> level) + 1 points.
        Assert.ThrowsAny<Exception>(() => { var i = new EnbRenderInfoClass(new EnbCameraClass()); line.Render(ref i); });
        Assert.Equal(3, Draws());
        line.SetPoints(2, [new(-1, 0, -10), new(1, 0, -10)]);
        line.Render(ref info);
        Assert.Equal(4, Draws());
        new EnbSegmentedLineClass().Render(ref info);
        Assert.Equal(4, Draws());

        var list = new EnbStaticSortList();
        EnbWW3D.StaticSortList = list;
        EnbWW3D.StaticSortAdmissionEnabled = true;
        line.Render(ref info);   // opaque: no level
        Assert.Equal(5, Draws());
        uint blended = 0;
        foreach (uint preset in EnbRenderStateEffectPass.ShaderPresets)
            if (blended == 0 && EnbSphereRenderObjClass.StaticSortLevel(preset) != 0) blended = preset;
        Assert.NotEqual(0u, blended);
        line.SetShader(blended);
        int references = line.RefCount;
        line.Render(ref info);
        Assert.Equal((5, references + 1), (Draws(), line.RefCount));
    }
}
