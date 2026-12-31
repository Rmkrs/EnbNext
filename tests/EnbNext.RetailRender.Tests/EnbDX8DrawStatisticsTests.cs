namespace EnbNext.RetailRender.Tests;

/// <summary>The DX8 draw statistics on the wrapper's own paths: EnbDX8BeginStatistics 009246F0 /
/// EnbDX8EndStatistics 00924730, the counters 009254A0 / 009252A0 / 00925070 keep, and 00993260. The material
/// applies 00930910 / 00930C10, the null texture 0094C040 and the texture statistics 00993050.</summary>
public sealed class EnbDX8DrawStatisticsTests
{
    private static EnbDX8Wrapper Wrapper(bool nPatches = false)
    {
        var caps = TestCaps.Make();
        caps.NPatches = nPatches;
        return new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = caps };
    }

    [Fact]
    public void Begin_zeroes_every_counter_and_end_keeps_the_frame()
    {
        var dx8 = Wrapper();
        dx8.SetRenderState(0x23, 5);
        dx8.SetIndexBuffer((EnbIndexBufferClass?)null, 0);
        dx8.ApplyDirtyState();
        Assert.Equal(1, dx8.C00684);
        dx8.EndStatistics();
        Assert.Equal([0, 0, 0, 1, 0, 0, 1, 0, dx8.CallCount, 0], dx8.LastFrameStatistics);
        dx8.BeginStatistics();
        Assert.Equal((0, 0, 0, 0, 0, 0, 0, 0, 0, 0), (dx8.C00678, dx8.C0067C, dx8.C00680, dx8.C00684, dx8.C00688, dx8.C0068C,
            dx8.C00690, dx8.C00694, dx8.CallCount, dx8.C00698));
        Assert.Equal(1, dx8.LastFrameStatistics[3]);
    }

    [Fact]
    public void Apply_counts_streams_index_buffer_and_transforms_with_their_device_calls()
    {
        var dx8 = Wrapper();
        dx8.BeginStatistics();
        dx8.SetVertexBuffer((EnbVertexBufferClass?)null, 0);
        dx8.SetIndexBuffer((EnbIndexBufferClass?)null, 0);
        dx8.SetWorldTransform(System.Numerics.Matrix4x4.CreateTranslation(1, 2, 3));
        dx8.ApplyDirtyState();
        // Two streams (both null), the index buffer, the world matrix: each one device call.
        Assert.Equal((2, 1, 1), (dx8.C00680, dx8.C00684, dx8.C00678));
        Assert.Equal(4, dx8.CallCount);
    }

    private sealed class SizedTexture(params uint[] sizes) : IEnbDX8Texture
    {
        public Memory<byte> LockRect(int level, out int pitch) => throw new NotSupportedException();
        public IEnbDX8Surface GetSurfaceLevel(int level) => throw new NotSupportedException();
        public int LevelCountCalls;
        public int Refs = 1;
        public uint AddRef() => (uint)++Refs;
        public uint Release() => (uint)--Refs;
        public Span<byte> LockRect(int level) => default;
        public void UnlockRect(int level) { }
        public int GetLevelCount() { LevelCountCalls++; return sizes.Length; }
        public EnbDX8SurfaceDesc GetLevelDesc(int level) => new() { Size = sizes[level] };
    }

    [Fact]
    public void The_material_applies_count_C0067C_and_their_SetMaterial()
    {
        var dx8 = Wrapper();
        dx8.BeginStatistics();
        var vm = new EnbVertexMaterialClass();
        dx8.SetMaterial(vm);
        dx8.ApplyDirtyState();
        Assert.Equal(1, dx8.C0067C);
        int calls = dx8.CallCount;
        dx8.SetMaterial(null);
        dx8.ApplyDirtyState();
        Assert.Equal(2, dx8.C0067C);
        // 00930C10: RS 0x89 (new value 0 after 00930910's), SetMaterial, the three other material states only where they
        // change, the eight stages' 0x0B (the stage index) only where changed; SetMaterial is counted among them.
        Assert.True(dx8.CallCount > calls);
    }

    [Fact]
    public void A_stage_losing_its_texture_counts_the_device_SetTexture()
    {
        var dx8 = Wrapper();
        dx8.Caps!.MaxTextureStages = 2;
        dx8.BeginStatistics();
        var applied = new RecordingDX8Device.Texture(1, 1, 1, 0x15);
        dx8.AppliedTextures[0] = applied;
        dx8.SetTexture(0, new object());
        dx8.SetTexture(0, null);
        dx8.ApplyDirtyState();
        Assert.Null(dx8.AppliedTextures[0]);
        Assert.Equal(0, applied.Refs);
        Assert.Equal((1, 1), (dx8.C0068C, dx8.CallCount));
    }

    [Fact]
    public void Texture_statistics_off_count_applies_and_changes_only()
    {
        var dx8 = Wrapper();
        var a = EnbTextureClass.CreateBlank(dx8, 8, 4, 2, 1, 0, false);
        var b = EnbTextureClass.CreateBlank(dx8, 8, 4, 2, 1, 0, false);
        dx8.RecordTextureStatistics(a);
        dx8.RecordTextureStatistics(a);
        dx8.RecordTextureStatistics(b);
        Assert.Equal((3, 2), (dx8.TextureApplies, dx8.TextureApplyChanges));
        Assert.Same(b, dx8.LastStatisticsTexture);
        Assert.Equal(0, dx8.TrackedTextureCount);
        Assert.Equal(0, dx8.TrackedTextures.Capacity);
    }

    [Fact]
    public void Texture_statistics_mode_2_tracks_references_changes_and_bytes()
    {
        var dx8 = Wrapper();
        dx8.TextureStatisticsMode = 2;
        var a = EnbTextureClass.CreateBlank(dx8, 8, 4, 2, 1, 0, false);
        var sized = new SizedTexture(100, 25);
        a.Surface = sized;
        a.PlusName = true;
        a.Byte0F = false;
        var b = EnbTextureClass.CreateBlank(dx8, 8, 4, 2, 1, 0, false);
        b.Surface = null;
        dx8.RecordTextureStatistics(a);
        dx8.RecordTextureStatistics(a);
        dx8.RecordTextureStatistics(b);
        dx8.RecordTextureStatistics(a);
        dx8.RecordTextureStatistics(null);
        Assert.Equal((5, 4), (dx8.TextureApplies, dx8.TextureApplyChanges));
        Assert.Null(dx8.LastStatisticsTexture);
        Assert.Equal(2, dx8.TrackedTextureCount);
        Assert.Equal((2, 4), (dx8.TrackedTextures.Count, dx8.TrackedTextures.Capacity)); // 00993A40 from 0: 0 + 4
        var ea = dx8.TrackedTextures[0];
        Assert.Same(a, ea.Texture);
        Assert.Equal((3, 2), (ea.References, ea.Changes)); // added with 1 / 1; again (same: refs only); after b: both
        Assert.Equal((1, 1), (dx8.TrackedTextures[1].References, dx8.TrackedTextures[1].Changes));
        Assert.Equal((125, 125, 1), (dx8.TrackedTextureBytes, dx8.TrackedPlusNameBytes, dx8.TrackedPlusNameTextures));
        Assert.Equal(6, sized.LevelCountCalls); // 0094C1D0 twice (all, +0x0D), GetLevelCount before each level and after the last
    }

    [Fact]
    public void Texture_statistics_mode_1_finds_without_counting_references()
    {
        var dx8 = Wrapper();
        dx8.TextureStatisticsMode = 1;
        var a = EnbTextureClass.CreateBlank(dx8, 8, 4, 2, 1, 0, false);
        dx8.RecordTextureStatistics(a);
        dx8.RecordTextureStatistics(a);
        Assert.Equal((1, 1), (dx8.TrackedTextures[0].References, dx8.TrackedTextures[0].Changes));
        Assert.Equal(1, dx8.TrackedTextureCount);
    }

    [Fact]
    public void The_draw_record_multiplies_by_the_squared_segments_only_with_N_patches()
    {
        var dx8 = Wrapper(nPatches: true);
        dx8.PatchSegments = 3;
        dx8.RecordDrawStatistics(10, 30);
        Assert.Equal((10, 30), (dx8.DrawnPolygons, dx8.DrawnVertices));
        dx8.SetShader(0x20000);
        dx8.RecordDrawStatistics(10, 30);
        Assert.Equal((100, 60), (dx8.DrawnPolygons, dx8.DrawnVertices));
        var plain = Wrapper();
        plain.SetShader(0x20000);
        plain.PatchSegments = 3;
        plain.RecordDrawStatistics(10, 30);
        Assert.Equal((10, 30), (plain.DrawnPolygons, plain.DrawnVertices));
    }
}
