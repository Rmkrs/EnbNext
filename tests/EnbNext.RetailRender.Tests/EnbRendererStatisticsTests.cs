using System.Numerics;
using System.Text;

namespace EnbNext.RetailRender.Tests;

/// <summary>EnbRendererBeginStatistics 009933A0 and FinishRendererStatistics 00993450 (with the texture report built into
/// 00C0B7B8), the skin / sorting statistics 00993230 / 00993350, and the camera apply's counted device calls.</summary>
public sealed class EnbRendererStatisticsTests
{
    private sealed class SizedTexture(params uint[] sizes) : IEnbDX8Texture
    {
        public Memory<byte> LockRect(int level, out int pitch) => throw new NotSupportedException();
        public IEnbDX8Surface GetSurfaceLevel(int level) => throw new NotSupportedException();
        public int Refs = 1;
        public uint AddRef() => (uint)++Refs;
        public uint Release() => (uint)--Refs;
        public Span<byte> LockRect(int level) => default;
        public void UnlockRect(int level) { }
        public int GetLevelCount() => sizes.Length;
        public EnbDX8SurfaceDesc GetLevelDesc(int level) => new() { Size = sizes[level] };
    }

    private static EnbDX8Wrapper Wrapper() => new(new RecordingDX8Device()) { Caps = TestCaps.Make() };

    private static string Report(EnbDX8Wrapper dx8) => Encoding.Latin1.GetString(dx8.TextureReport.Text);

    [Fact]
    public void Begin_zeroes_the_renderer_counters_frees_the_tracking_vector_and_begins_the_DX8_frame()
    {
        var dx8 = Wrapper();
        dx8.TextureStatisticsMode = 1;
        dx8.RecordTextureStatistics(EnbTextureClass.CreateBlank(dx8, 8, 4, 2, 1, 0, false));
        dx8.RecordSkinStatistics(10, 20);
        dx8.RecordSortedStatistics(3, 9);
        dx8.SetRenderState(0x23, 7);
        Assert.Equal(4, dx8.TrackedTextures.Capacity);
        dx8.BeginRendererStatistics();
        Assert.Equal((0, 0, 0, 0, 0), (dx8.SkinPolygons, dx8.SkinVertices, dx8.SkinMeshes, dx8.SortedPolygons, dx8.SortedVertices));
        Assert.Equal((0, 0, 0, 0, 0), (dx8.TextureApplies, dx8.TextureApplyChanges, dx8.TrackedTextureCount, dx8.TrackedTextureBytes, dx8.TrackedKeptTextures));
        Assert.Null(dx8.LastStatisticsTexture);
        Assert.Equal((0, 0, null), (dx8.TrackedTextures.Capacity, dx8.TrackedTextures.Count, dx8.TrackedTextures.Data));
        Assert.Equal((0, 0), (dx8.C00690, dx8.CallCount));
    }

    [Fact]
    public void Finish_without_the_report_mode_keeps_the_frame_and_empties_the_report()
    {
        var dx8 = Wrapper();
        dx8.TextureReport.AssignCString("old\0"u8);
        dx8.RecordSkinStatistics(10, 20);
        dx8.RecordSortedStatistics(3, 9);
        dx8.RecordDrawStatistics(5, 15);
        dx8.RecordTextureStatistics(null);
        dx8.FinishRendererStatistics();
        Assert.Equal("", Report(dx8));
        Assert.Equal([0, 0, 0, 0, 0, 0, 1, 0, 10, 20, 1, 5, 15, 3, 9], dx8.LastFrameRendererStatistics);
        Assert.Equal(dx8.CallCount, dx8.LastFrameStatistics[8]); // 00924730 last
    }

    [Fact]
    public void Mode_2_builds_the_texture_report_as_retail_formats_it()
    {
        var dx8 = Wrapper();
        dx8.TextureStatisticsMode = 2;
        var a = EnbTextureClass.CreateBlank(dx8, 8, 4, 2, 1, 0, false);
        a.Surface = new SizedTexture(2048, 1024, 100);
        a.Name = "tex.dds";
        var b = EnbTextureClass.CreateBlank(dx8, 8, 4, 2, 1, 0, false);
        b.Surface = null;
        b.Loaded = false;
        b.Name = "b";
        dx8.RecordTextureStatistics(a);
        dx8.RecordTextureStatistics(a);
        dx8.RecordTextureStatistics(b);
        dx8.FinishRendererStatistics();
        string expected =
            "Set_DX8_Texture count: 3\nactual changes: 2\n\nid      refs changes  size      name\n--------------------------------------\n" +
            "0000  002   001     " + "  " + " " + (a.Loaded ? "  " : "*") + "0003kb         " + "tex.dds" + "\n" +
            "0000  001   001     " + "  " + " " + "*" + "0000kb         " + "b" + "\n" +
            "\nid              = id of texture. Use with command 'flash_texture [id]'\n" +
            "refs          = # of times texture is used when rendering\n" +
            "changes    = # of times texture change needed - BAD IF HIGH!\n" +
            "red         = texture reduction factor\n" +
            "size          = amount of memory needed for texture\n" +
            "(w/o red)     = size of reduction not used\n" +
            "percent    = savings of reduction system, in percents\n" +
            "\n* = thumbnail used\n" +
            "\n";
        Assert.Equal(expected, Report(dx8));
        Assert.Equal(expected.Length, dx8.TextureReport.GetLength());
    }

    [Fact]
    public void Negative_and_wide_values_follow_the_CRT_precision_rule()
    {
        var dx8 = Wrapper();
        dx8.TextureStatisticsMode = 2;
        var a = EnbTextureClass.CreateBlank(dx8, 8, 4, 2, 1, 0, false);
        a.Surface = null;
        a.Name = "n";
        dx8.RecordTextureStatistics(a);
        dx8.TrackedTextures[0].References = -5;
        dx8.TrackedTextures[0].Changes = 12345;
        dx8.FinishRendererStatistics();
        Assert.Contains("0000  -005   12345     ", Report(dx8));
    }

    [Fact]
    public void The_camera_apply_counts_its_viewport_and_projection_sends()
    {
        var dx8 = Wrapper();
        var camera = new EnbCameraClass();
        int calls = dx8.CallCount;
        camera.Apply(dx8);
        Assert.Equal(calls + 2, dx8.CallCount); // 00924E00 and 009457B8; the view goes to the cache 00BFFE8C
    }

    [Fact]
    public void Sorted_triangles_count_their_low_16_bits_only_with_sorting()
    {
        var dx8 = Wrapper();
        var sorting = new EnbSortingRenderer();
        var sphere = new EnbSphereClass { Center = Vector3.Zero, Radius = 1f };
        sorting.InsertTriangles(dx8, false, sphere, 0, 4, 0, 6);
        Assert.Equal((0, 0), (dx8.SortedPolygons, dx8.SortedVertices));
        sorting.InsertTriangles(dx8, true, sphere, 0, 0x10004, 0, 6);
        Assert.Equal((4, 6), (dx8.SortedPolygons, dx8.SortedVertices));
    }
}
