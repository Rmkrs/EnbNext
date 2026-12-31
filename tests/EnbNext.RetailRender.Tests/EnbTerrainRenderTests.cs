using System.Numerics;
using System.Runtime.InteropServices;

namespace EnbNext.RetailRender.Tests;

/// <summary>The land's Render 00474B30.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbTerrainRenderTests : IDisposable
{
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;
    private EnbRenderInfoClass _info = new() { Camera = Camera(0f) };

    public EnbTerrainRenderTests()
    {
        Reset();
        _dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() };
    }

    public void Dispose() => Reset();

    private static void Reset()
    {
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.ReleaseGlobalBuffers();
        EnbLandClass.SeaVertices.Clear();
        EnbLandDisplacement.Current = null;
        EnbLandClass.ProjectorVertices.Destruct();
    }

    // A land of 2 x 2 patches of span 4, with strips and edges for the levels 0..2.
    private EnbLandClass Land()
    {
        var land = new EnbLandClass
        {
            HeightField = new EnbLandHeightField { ScaleX = 2f, ScaleY = 3f, ScaleZ = 0.5f, Size = 8, Half = 4, Shift = 3, Mask = 7, Heights = new ushort[64] },
            PatchSpan = 4, PatchVertsPerSide = 5, PatchGridWidth = 2, PatchCount = 4, PatchGridMask = 1, PatchGridHalf = 1,
            Patches = new EnbLandPatch?[4], SeaLevel = 1.5f,
        };
        for (int level = 0; level < 3; level++)
        {
            land.StripIndexCounts[level] = 46 - level * 10;
            land.StripIndexBuffers[level] = EnbIndexBufferClass.CreateDevice(_dx8, 48, 0);
            land.EdgeIndexCounts[level] = 48 / (level + 1);
            land.EdgeIndexBuffers[level] = EnbIndexBufferClass.CreateDevice(_dx8, 48, 0);
        }
        for (int i = 0; i < 4; i++)
            land.Patches[i] = new EnbLandPatch(land)
            {
                Vertices = EnbVertexBufferClass.CreateStatic(_dx8, 0x202, 25, 0), VertexCount = 25, Side = 5,
                X = i % 2 * 8f - 8f, Y = i / 2 * 12f - 12f, Visible = true,
            };
        EnbLandDisplacement.Create(_dx8, land.HeightField, 1f, 1f);
        EnbLandDisplacement.Current!.Active = false;
        _device.Calls.Clear();
        return land;
    }

    private string[] Draws() => [.. _device.Calls.Where(c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal))];

    [Fact]
    public void The_visible_patches_are_drawn_level_by_level_with_their_edges()
    {
        var land = Land();
        land.Patches![0]!.Level = 2;
        land.Patches[0]!.EdgeFlags = 1 | 4;
        land.Patches[1]!.Visible = false;
        land.Patches[2]!.Level = 0;
        land.Patches[2]!.EdgeFlags = 2; // level 0 draws no edges
        land.Patches[3]!.Level = 1;
        land.Patches[3]!.EdgeFlags = 2 | 8;
        land.RenderPatches(_dx8, ref _info);
        // Type 5, then the edge lists: a quarter of the level's edge indices each, from its bit's place.
        Assert.Equal(
        [
            "DrawIndexedPrimitive 5 0 25 0 46",
            "DrawIndexedPrimitive 5 0 25 0 36",
            "DrawIndexedPrimitive 4 0 25 6 2",
            "DrawIndexedPrimitive 4 0 25 18 2",
            "DrawIndexedPrimitive 5 0 25 0 26",
            "DrawIndexedPrimitive 4 0 25 0 1",
            "DrawIndexedPrimitive 4 0 25 8 1",
        ], Draws());
        // The last patch's world: the field's scales and the patch position in the fourth row.
        Assert.Equal(new Matrix4x4(2, 0, 0, 0, 0, 3, 0, 0, 0, 0, 0.5f, 0, -8, -12, 0, 1), _dx8.World);
        Assert.Equal(0, EnbLandClass.SeaVertices.ActiveCount);
    }

    [Fact]
    public void The_state_set_up_takes_the_textures_the_shader_and_the_material()
    {
        var land = Land();
        for (int i = 0; i < 4; i++) land.Patches![i]!.Visible = false;
        land.Textures118[0] = new EnbTextureClass(_dx8, "t.tga", 0, 0, false, null);
        land.Textures118[1] = new EnbTextureClass(_dx8, "t.tga", 0, 0, false, null);
        land.DetailTexture = new EnbTextureClass(_dx8, "t.tga", 0, 0, false, null);
        land.VertexMaterial = new EnbVertexMaterialClass();
        int before = land.Textures118[1]!.RefCount;
        land.RenderPatches(_dx8, ref _info);
        Assert.Same(land.Textures118[0], _dx8.CachedTextures[0]);
        land.Field137 = true;
        land.RenderPatches(_dx8, ref _info);
        Assert.Same(land.Textures118[1], _dx8.CachedTextures[0]);
        Assert.Same(land.DetailTexture, _dx8.CachedTextures[1]);
        Assert.Same(land.VertexMaterial, _dx8.CachedMaterial);
        Assert.Equal(before + 1, land.Textures118[1]!.RefCount);
        Assert.Equal(before, land.Textures118[0]!.RefCount);
        Assert.Equal(land.Shader, _dx8.Shader);
        Assert.Empty(Draws());
    }

    [Fact]
    public void A_sea_adds_a_quad_a_visible_patch_and_the_displacement_object_draws_no_strips()
    {
        var land = Land();
        land.HasSea = true;
        land.Patches![1]!.Visible = false;
        land.Patches[2]!.Visible = false;
        land.Patches[0]!.Level = 3;
        var displacement = EnbLandDisplacement.Current!;
        displacement.Active = true;
        displacement.VertexBuffer = _device.CreateVertexBuffer(0x34, 0, 0, 0);
        displacement.VertexCount = 1;
        displacement.IndexCount = 3;
        land.RenderPatches(_dx8, ref _info);
        Assert.Equal(["DrawIndexedPrimitive 4 0 1 0 1"], Draws()); // the displacement draw
        // Patch 3 (level 0) comes before patch 0 (level 3).
        Assert.Equal(
        [
            new(0, 0, 1.5f), new(8, 0, 1.5f), new(8, 12, 1.5f), new(0, 12, 1.5f),
            new(-8, -12, 1.5f), new(0, -12, 1.5f), new(0, 0, 1.5f), new(-8, 0, 1.5f),
        ], EnbLandClass.SeaVertices.Items());
        Assert.Equal(10, EnbLandClass.SeaVertices.VectorMax);
    }

    [Fact]
    public void The_sea_draws_its_skirt_once_a_pass()
    {
        var land = Land();
        foreach (var patch in land.Patches!) patch!.Visible = false;
        land.HasSea = true;
        land.SeaPassCount = 2;
        land.Shaders150[1] = 0x1234;
        land.SeaDetailScales[0] = 2f;
        land.SeaDetailScales[1] = 4f;
        land.SeaDetailScales[2] = 8f;
        land.SeaDetailScales[3] = 16f;
        land.SeaTextures[2] = new EnbTextureClass(_dx8, "s.tga", 0, 0, false, null);
        land.SeaVertexMaterials[1] = new EnbVertexMaterialClass();
        land.RenderPatches(_dx8, ref _info);
        _device.Calls.Clear();
        land.RenderSea(_dx8);
        // 10 rings of 4 * (2 + 10) quads.
        Assert.Equal(1920, EnbLandClass.SeaVertices.ActiveCount);
        Assert.Equal(["DrawIndexedPrimitive 4 0 1920 0 960", "DrawIndexedPrimitive 4 0 1920 0 960"], Draws());
        var v = EnbLandClass.SeaVertices.Items();
        // dx = 8, dy = 12, h = 4 * 2 = 8. Ring 0, patch 0: above, right, below, left.
        Assert.Equal([new(-8, 8, 1.5f), new(0, 8, 1.5f), new(0, 20, 1.5f), new(-8, 20, 1.5f)], v[..4]);
        Assert.Equal((new Vector3(8, -8, 1.5f), new Vector3(-8, -20, 1.5f), new Vector3(-16, -8, 1.5f)), (v[4], v[8], v[12]));
        // Its first corner quads, after the 2 patches.
        Assert.Equal((new Vector3(-88, 8, 1.5f), new Vector3(8, 8, 1.5f), new Vector3(8, -20, 1.5f), new Vector3(-16, -20, 1.5f)),
            (v[32], v[36], v[40], v[44]));
        // Ring 9's last quad.
        Assert.Equal(new Vector3(-88, -128, 1.5f), v[1916]);
        var ib = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ushort>(((RecordingDX8Device.Buffer)EnbDynamicIBAccess.GpuBuffer!.DeviceBuffer!).Bytes);
        Assert.Equal([0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7], ib[..12].ToArray());
        Assert.Equal((ushort)1919, ib[2879]);
        // The second pass's first vertex: position, normal, no diffuse, then u = (-8 / 2 + 4) / 8 and v = (8 / 3 + 4) / 8 times 8 and 16.
        var vb = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(((RecordingDX8Device.Buffer)EnbDynamicVBAccess.GpuBuffer!.DeviceBuffer!).Bytes);
        float cell = (8f / 3f + 4f) * 0.125f;
        Assert.Equal([-8f, 8f, 1.5f, 0f, 0f, 1f, 0f, 0f, 8f * cell, 0f, 16f * cell], vb.Slice(1920 * 11, 11).ToArray());
        // The second vertex is at x = 0: u = (0 / 2 + 4) / 8.
        Assert.Equal([8f * 0.5f, 8f * cell, 16f * 0.5f, 16f * cell], vb.Slice(1921 * 11 + 7, 4).ToArray());
        Assert.Equal((0x1234u, land.SeaTextures[2], null, land.SeaVertexMaterials[1]),
            (_dx8.Shader, _dx8.CachedTextures[0], _dx8.CachedTextures[1], _dx8.CachedMaterial));
        Assert.Equal(Matrix4x4.Identity, _dx8.World);
        Assert.Equal((3840, 2880, false, false), ((int)EnbDynamicVBAccess.GpuCursor, (int)EnbDynamicIBAccess.GpuCursor,
            EnbDynamicVBAccess.GpuInUse, EnbDynamicIBAccess.GpuInUse));
    }

    [Fact]
    public void A_land_without_a_sea_draws_none()
    {
        var land = Land();
        land.SeaPassCount = 1;
        land.RenderPatches(_dx8, ref _info);
        _device.Calls.Clear();
        land.RenderSea(_dx8);
        Assert.Empty(_device.Calls);
        Assert.Equal(0, EnbLandClass.SeaVertices.ActiveCount);
    }

    private static EnbTexProjectClass Projector(Vector3 center, Vector3 extent)
    {
        var projector = new EnbTexProjectClass();
        projector.WorldBox = new EnbOBBoxClass { M12 = -1f, M21 = 1f, M33 = 1f, Center = center, Extent = extent };
        projector.MaterialPass!.Shader = 0x777;
        return projector;
    }

    [Fact]
    public void The_footprint_is_the_cells_under_the_turned_box_widened_by_one()
    {
        var field = Land().HeightField!;
        for (int i = 0; i < 64; i++) field.Heights[i] = (ushort)i;
        var vertices = new EnbNext.RetailMath.EnbHeapVector<Vector3>();
        // Turned a quarter: the reach is 1 on x (extent y) and 3 on y (extent x). x: (5 -+ 1) / 2 + 4 = 6, 7, so columns 5..8; y:
        // (0 -+ 3) / 3 + 4 = 3, 5, so rows 2..6.
        field.AddFootprint(new EnbOBBoxClass { M12 = -1f, M21 = 1f, M33 = 1f, Center = new(5f, 0f, 0f), Extent = new(3f, 1f, 9f) }, ref vertices);
        Assert.Equal(4 * 5 * 6, vertices.Count);
        // Row 2, column 5: heights 21, 22 and in the next row 29, 30, halved.
        Assert.Equal([new(2, -6, 10.5f), new(4, -3, 15f), new(2, -3, 14.5f), new(2, -6, 10.5f), new(4, -6, 11f), new(4, -3, 15f)],
            vertices.Items()[..6]);
        // Column 8 wraps to column 0 of the heights, at its own place.
        Assert.Equal(new Vector3(8, -6, 8f), vertices[18]);
    }

    /// <summary>A negative cell size turns the low and the high cell round, and 00465D30 puts them back.</summary>
    [Fact]
    public void The_footprint_of_a_field_with_negative_cell_sizes()
    {
        var field = Land().HeightField!;
        (field.ScaleX, field.ScaleY) = (-2f, -3f);
        var vertices = new EnbNext.RetailMath.EnbHeapVector<Vector3>();
        field.AddFootprint(new EnbOBBoxClass { M12 = -1f, M21 = 1f, M33 = 1f, Center = new(5f, 0f, 0f), Extent = new(3f, 1f, 9f) }, ref vertices);
        // x: (5 -+ 1) / -2 + 4 = 2, 1, so columns 0..3; y: (0 -+ 3) / -3 + 4 = 5, 3, so rows 2..6.
        Assert.Equal(4 * 5 * 6, vertices.Count);
        Assert.Equal(new Vector3(8, 6, 0), vertices[0]);
    }

    [Theory]
    [InlineData(true, 0f)]
    [InlineData(false, 3f)]
    public void Each_projector_draws_the_land_under_it_with_a_z_bias(bool zBias, float raise)
    {
        var land = Land();
        _dx8.Caps!.ZBias = zBias;
        land.Projectors.PushBack(Projector(new(5f, 0f, 0f), new(3f, 1f, 9f)));
        land.Projectors.PushBack(Projector(new(5f, 0f, 0f), new(1f, 1f, 9f)));
        land.RenderProjectors(_dx8);
        // 20 cells, then columns 5..8 of rows (0 -+ 1) / 3 + 4 -+ 1, cut to 2..5: 16 cells.
        Assert.Equal(["DrawIndexedPrimitive 4 0 120 0 40", "DrawIndexedPrimitive 4 0 96 120 32"], Draws());
        int bias = _device.Calls.IndexOf("SetRenderState 2F 1"), draw = _device.Calls.IndexOf(Draws()[0]);
        Assert.True(bias >= 0 && bias < draw && _device.Calls.IndexOf("SetRenderState 2F 0") > draw);
        // The storage doubles: 1, 2, 4 .. 128 for the first 120, and is kept.
        Assert.Equal((0x777u, 96, 128), (_dx8.Shader, EnbLandClass.ProjectorVertices.Count, EnbLandClass.ProjectorVertices.Room));
        var vb = MemoryMarshal.Cast<byte, float>(((RecordingDX8Device.Buffer)EnbDynamicVBAccess.GpuBuffer!.DeviceBuffer!).Bytes);
        Assert.Equal([4f, -3f, raise], vb.Slice(11, 3).ToArray());
        Assert.Equal((216, 1), ((int)EnbDynamicVBAccess.GpuCursor, EnbDynamicVBAccess.GpuBuffer.RefCount - 1));
    }

    [Fact]
    public void A_projector_over_30000_vertices_draws_30000()
    {
        var land = Land();
        land.Projectors.PushBack(Projector(Vector3.Zero, new(150f, 100f, 1f)));
        land.RenderProjectors(_dx8);
        Assert.True(EnbLandClass.ProjectorVertices.Count > 30000);
        Assert.Equal(["DrawIndexedPrimitive 4 0 30000 0 10000"], Draws());
        Assert.Equal(30000, EnbDynamicVBAccess.GpuCapacity);
    }

    // Slots with n vertices and 3 * n indices for ".d", 2 * n and 6 * n for ".s", n = 4, 5, 6, 7.
    private EnbLandPatchSlot[] Slots() => [.. Enumerable.Range(4, 4).Select(n =>
    {
        var slot = new EnbLandPatchSlot { Field20 = true };
        slot.Refs[0] = EnbVertexBufferClass.CreateStatic(_dx8, 0x252, (ushort)n, 0);
        slot.Refs[1] = EnbIndexBufferClass.CreateDevice(_dx8, (ushort)(n * 3), 0);
        slot.Refs[2] = EnbVertexBufferClass.CreateStatic(_dx8, 0x252, (ushort)(n * 2), 0);
        slot.Refs[3] = EnbIndexBufferClass.CreateDevice(_dx8, (ushort)(n * 6), 0);
        (slot.Field10[0], slot.Field10[1], slot.Field10[2], slot.Field10[3]) = ((uint)n, (uint)n * 3, (uint)n * 2, (uint)n * 6);
        return slot;
    })];

    [Fact]
    public void The_decorations_draw_the_near_slots_in_view()
    {
        var land = Land();
        land.PatchSlots = Slots();
        land.PatchSlots[1].Field20 = false;
        land.PatchSlots[2].Field24 = 3;
        land.PatchSlots[3].Field24 = 2;
        land.PatchSlots[3].Field10[2] = 0;
        (land.Shader17C, land.Shader184) = (0x111, 0x222);
        land.DecorationTexture = new EnbTextureClass(_dx8, "d.tga", 0, 0, false, null);
        land.DecorationMaterialS = new EnbVertexMaterialClass();
        _dx8.SetTexture(1, land.DecorationTexture);
        land.RenderDecorations(_dx8);
        Assert.Empty(Draws());
        land.Field190 = true;
        land.RenderDecorations(_dx8);
        Assert.Equal(["DrawIndexedPrimitive 4 0 4 0 4", "DrawIndexedPrimitive 4 0 7 0 7"], Draws());
        Assert.Equal((0x111u, land.DecorationTexture, null), (_dx8.Shader, _dx8.CachedTextures[0], _dx8.CachedTextures[1]));
        Assert.DoesNotContain("SetRenderState 2F 1", _device.Calls);
        _device.Calls.Clear();
        (land.Field190, land.Field191) = (false, true);
        land.RenderDecorations(_dx8);
        Assert.Equal(["DrawIndexedPrimitive 4 0 8 0 8"], Draws());
        Assert.Equal((0x222u, land.DecorationMaterialS), (_dx8.Shader, _dx8.CachedMaterial));
        int draw = _device.Calls.IndexOf(Draws()[0]);
        Assert.True(_device.Calls.IndexOf("SetRenderState 2F 1") < draw && _device.Calls.IndexOf("SetRenderState 2F 0") > draw);
        _device.Calls.Clear();
        land.Field192 = false;
        land.RenderDecorations(_dx8);
        Assert.Empty(_device.Calls);
    }

    [Fact]
    public void The_render_draws_the_patches_the_sea_the_projected_land_and_the_decorations_in_that_order()
    {
        var land = Land();
        for (int i = 1; i < 4; i++) land.Patches![i]!.Visible = false;
        land.HasSea = true;
        land.SeaPassCount = 1;
        land.Projectors.PushBack(Projector(new(5f, 0f, 0f), new(3f, 1f, 9f)));
        land.PatchSlots = Slots();
        for (int i = 1; i < 4; i++) land.PatchSlots[i].Field20 = false;
        land.Field190 = land.Field191 = true;
        land.RenderLand(_dx8, ref _info);
        Assert.Equal(
        [
            "DrawIndexedPrimitive 5 0 25 0 46", "DrawIndexedPrimitive 4 0 1924 0 962", "DrawIndexedPrimitive 4 0 120 2886 40",
            "DrawIndexedPrimitive 4 0 4 0 4", "DrawIndexedPrimitive 4 0 8 0 8",
        ], Draws());
    }

    // The displacement object with a grid of one quad over the unit square, as the Matrox branch would have made it.
    private EnbLandDisplacement Displacement()
    {
        Land();
        var d = EnbLandDisplacement.Current!;
        d.Active = true;
        d.VertexCount = 4;
        d.IndexCount = 6;
        d.VertexBuffer = _device.CreateVertexBuffer(4 * 0x34, 0, 0, 0);
        d.IndexBuffer = _device.CreateIndexBuffer(12, 0, 0x65, 0);
        d.QuadCount = 1;
        d.Quads = [new() { Center = new(0f, 0f, 0.5f), Extent = new(0.5f), Index0 = 0, Index1 = 1, Index2 = 2, Index3 = 3 }];
        d.VertexShader = 7;
        _device.SetRenderState(0x24, 0x40000000);
        _device.SetRenderState(0x25, 0x40A00000);
        _device.Calls.Clear();
        _device.Transforms.Clear();
        return d;
    }

    private static EnbCameraClass Camera(float x)
    {
        var camera = new EnbCameraClass();
        camera.SetTransform(EnbMatrix3D.Identity with { M14 = x, M34 = 50f });
        return camera;
    }

    [Fact]
    public void The_displacement_draw_sends_its_states_and_restores_the_view_and_world()
    {
        var d = Displacement();
        d.Field12 = true;
        int calls = _dx8.CallCount;
        var info = new EnbRenderInfoClass { Camera = Camera(0f) };
        d.Render(ref info);
        int at = _device.Calls.IndexOf("SetVertexShaderConstant 6 4");
        Assert.Equal(
        [
            "SetTransform 2", "SetVertexShaderConstant 6 4", "SetVertexShaderConstant 10 1", "SetVertexShaderConstant 11 1",
            "SetVertexShaderConstant 4 1", "SetVertexShaderConstant 5 1",
            "SetTextureStageState 4 10 2", "SetTextureStageState 4 11 2", "SetTextureStageState 4 12 2",
            "SetTextureStageState 4 D 1", "SetTextureStageState 4 E 1", "SetTexture 4", "SetVertexShader 7",
            "SetRenderState 8 2", "SetStreamSource 0 52", "SetIndices 0", "SetTransform 100",
            "DrawIndexedPrimitive 4 0 4 0 2", "SetRenderState 8 3", "SetTransform 2", "SetTransform 100",
        ], _device.Calls.Skip(at - 1));
        Assert.Equal(new Vector4(2f, 5f, 3f, 0f), d.Fog);
        Assert.Equal(d.Fog, _device.VertexConstants[10]);
        Assert.Equal(new Vector4(0f, 1f, 0.5f, 2f), _device.VertexConstants[11]);
        Assert.Equal((d.TessellationRate, 32f, 1), (_device.VertexConstants[4].X, _device.VertexConstants[4].Z,
            BitConverter.SingleToInt32Bits(_device.VertexConstants[4].W)));
        // S = (2, 3, 0.5) * 8; the view restored is the camera's, the one drawn with has its third column turned.
        Assert.Equal(Matrix4x4.CreateScale(16f, 24f, 4f), _device.Transforms[^3]);
        var view = _device.Transforms[^2];
        var v = info.Camera.GetViewMatrix();
        Assert.Equal(new Matrix4x4(v.M11, v.M21, v.M31, 0, v.M12, v.M22, v.M32, 0, v.M13, v.M23, v.M33, 0, v.M14, v.M24, v.M34, 1), view);
        Assert.Equal((view.M33, view.M43), (-_device.Transforms[^4].M33, -_device.Transforms[^4].M43));
    }

    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(100000f, 0f)]
    public void The_tessellation_factor_is_set_on_the_quads_in_view(float cameraX, float factor)
    {
        var d = Displacement();
        var info = new EnbRenderInfoClass { Camera = Camera(cameraX) };
        d.Render(ref info);
        var vertices = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(((RecordingDX8Device.Buffer)d.VertexBuffer!).Bytes);
        for (int i = 0; i < 4; i++) Assert.Equal(factor, vertices[i * 13 + 10]);
    }

    /// <summary>Each plane against the clip position of points: -(w - x), -(w + x), -(w - y), -(w + y), with the camera's own view.</summary>
    [Fact]
    public void The_four_planes_are_the_sides_of_the_view()
    {
        var d = Displacement();
        d.Field0C = 1;
        var projection = new Matrix4x4(2, 0, 0, 0, 0, 3, 0, 0, 0.25f, -0.5f, -1.5f, -1, 0, 0, -1, 0);
        _device.SetTransform(3, projection);
        var camera = new EnbCameraClass();
        camera.SetTransform(new EnbMatrix3D { M12 = -1, M21 = 1, M33 = 1, M14 = 3, M24 = -7, M34 = 50 });
        var info = new EnbRenderInfoClass { Camera = camera };
        d.Render(ref info);
        var v = camera.GetViewMatrix();
        var view = new Matrix4x4(v.M11, v.M21, v.M31, 0, v.M12, v.M22, v.M32, 0, v.M13, v.M23, v.M33, 0, v.M14, v.M24, v.M34, 1);
        var whole = Matrix4x4.CreateScale(16f, 24f, 4f) * view * projection;
        foreach (var p in new Vector4[] { new(0, 0, 0, 1), new(1, 0, 0, 1), new(0, 1, 0, 1), new(0, 0, 1, 1), new(-2, 3, 5, 1) })
        {
            var clip = Vector4.Transform(p, whole);
            float[] expected = [clip.X - clip.W, -clip.X - clip.W, clip.Y - clip.W, -clip.Y - clip.W];
            for (int i = 0; i < 4; i++) Assert.Equal(expected[i], Vector4.Dot(d.Planes[i], p), 1e-3f);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void The_box_test_takes_each_axis_by_its_sign(int axis)
    {
        Land();
        var d = EnbLandDisplacement.Current!;
        for (int i = 1; i < 4; i++) d.Planes[i] = new Vector4(0f, 0f, 0f, -1f);
        foreach (float sign in new[] { 1f, -1f })
        {
            var plane = new Vector4(0f, 0f, 0f, -1f);
            plane[axis] = sign;
            d.Planes[0] = plane;
            int At(float place) { var c = Vector3.Zero; c[axis] = sign * place; return d.TestBox(c, Vector3.One); }
            Assert.Equal((0, 1, 1, 2), (At(3f), At(2f), At(0f), At(-1f)));
        }
    }

    [Fact]
    public void The_box_test_is_outside_crossing_or_inside()
    {
        Land();
        var d = EnbLandDisplacement.Current!;
        // x at most 1; the other three planes never decide.
        d.Planes[0] = new Vector4(1f, 0f, 0f, -1f);
        for (int i = 1; i < 4; i++) d.Planes[i] = new Vector4(0f, 0f, 0f, -1f);
        Assert.Equal(0, d.TestBox(new(3f, 0f, 0f), Vector3.One));
        Assert.Equal(1, d.TestBox(new(2f, 0f, 0f), Vector3.One)); // the near corner on the plane is not outside
        Assert.Equal(1, d.TestBox(new(0f, 0f, 0f), Vector3.One)); // the far corner on the plane is crossing
        Assert.Equal(2, d.TestBox(new(-1f, 0f, 0f), Vector3.One));
        d.Planes[0] = new Vector4(-1f, 0f, 0f, -1f);
        Assert.Equal(0, d.TestBox(new(-3f, 0f, 0f), Vector3.One));
        Assert.Equal(2, d.TestBox(new(1f, 0f, 0f), Vector3.One));
    }

    [Fact]
    public void The_vector_grows_by_its_step_and_its_slot_lowers_the_count()
    {
        var v = EnbNext.RetailMath.EnbHeapDynamicVector<Vector3>.Empty;
        for (int i = 0; i < 21; i++) Assert.True(v.Add(new Vector3(i)));
        Assert.Equal((21, 30, true), (v.ActiveCount, v.VectorMax, v.IsAllocated));
        Assert.Equal(new Vector3(20), v[20]);
        Assert.True(v.Resize(5));
        Assert.Equal((5, 5), (v.ActiveCount, v.VectorMax));
        // Full, with no growth step: nothing is added.
        v.GrowthStep = 0;
        Assert.False(v.Add(Vector3.One));
        Assert.Equal(5, v.ActiveCount);
        v.Destruct();
    }
}
