namespace EnbNext.RetailRender.Tests;

/// <summary>The LandClass destructor 0046A480 (vt+4 004691A0) with the displacement object's 00466F10 / 00466D40 and the
/// projector vector's release loop (0047D8E0's body, inline): every counted part loses the one reference the land holds.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbLandDestroyTests
{
    private static T Held<T>(T obj) where T : EnbRefCountClass
    {
        obj.AddRef();
        return obj;
    }

    [Fact]
    public void TheDestructorDropsEveryCountByOne()
        => EnbTextureLoadTests.WithFiles((dx8, _, _) =>
        {
            var saved = EnbLandDisplacement.Current;
            EnbLandDisplacement.Current = null;
            try
            {
                var land = new EnbLandClass { HasSea = true, PatchCount = 2 };
                EnbTextureClass Tex() => Held(new EnbTextureClass(dx8, "a.tga", 0, 0, false));
                var textures = new[] { Tex(), Tex(), Tex(), Tex(), Tex() };
                (land.Textures118[0], land.Textures118[1], land.Texture120, land.DetailTexture, land.DecorationTexture) =
                    (textures[0], textures[1], textures[2], textures[3], textures[4]);
                var materials = new[] { Held(new EnbVertexMaterialClass()), Held(new EnbVertexMaterialClass()), Held(new EnbVertexMaterialClass()), Held(new EnbVertexMaterialClass()), Held(new EnbVertexMaterialClass()) };
                (land.VertexMaterial, land.DecorationMaterial, land.DecorationMaterialS, land.SeaVertexMaterials[0], land.SeaVertexMaterials[1]) =
                    (materials[0], materials[1], materials[2], materials[3], materials[4]);
                var sea = new[] { Tex(), Tex(), Tex(), Tex() };
                for (int i = 0; i < 4; i++) land.SeaTextures[i] = sea[i];
                var vb = Held(EnbVertexBufferClass.CreateSorting(4));
                var patch = new EnbLandPatch(land) { Vertices = vb };
                land.Patches = [null, patch];
                var slotRefs = new List<EnbRefCountClass>();
                var slots = new[] { new EnbLandPatchSlot(), new EnbLandPatchSlot() };
                foreach (var slot in slots)
                    for (int k = 0; k < 4; k++) { var ib = Held(EnbIndexBufferClass.CreateSorting(3)); slot.Refs[k] = ib; slotRefs.Add(ib); }
                land.PatchSlots = slots;
                var strips = new EnbIndexBufferClass[5];
                var edges = new EnbIndexBufferClass[5];
                for (int level = 0; level < 5; level++)
                {
                    land.StripIndexBuffers[level] = strips[level] = Held(EnbIndexBufferClass.CreateSorting(3));
                    land.EdgeIndexBuffers[level] = edges[level] = Held(EnbIndexBufferClass.CreateSorting(3));
                }
                var field = new EnbLandHeightField { Size = 2, Count = 4, Heights = new ushort[4] };
                land.HeightField = field;
                var p1 = new EnbTexProjectClass();
                var p2 = new EnbTexProjectClass();
                land.AddProjector(p1);
                land.AddProjector(null);
                land.AddProjector(p2);

                land.ReleaseRef();

                Assert.True(land.Freed);
                Assert.All(textures, t => Assert.Equal(1, t.RefCount));
                Assert.All(sea, t => Assert.Equal(1, t.RefCount));
                Assert.All(materials, m => Assert.Equal(1, m.RefCount));
                Assert.Equal(1, vb.RefCount);
                Assert.Null(patch.Vertices);
                Assert.Equal([null, null], land.Patches);
                Assert.All(slotRefs, r => Assert.Equal(1, r.RefCount));
                Assert.All(slots, s => Assert.All(s.Refs, Assert.Null));
                Assert.Null(land.PatchSlots);
                Assert.All(strips, b => Assert.Equal(1, b.RefCount));
                // The edge buffer of level 0 is not one 0046A480 releases.
                Assert.Equal([2, 1, 1, 1, 1], edges.Select(b => b.RefCount));
                Assert.Same(edges[0], land.EdgeIndexBuffers[0]);
                Assert.Empty(field.Heights);
                Assert.Equal((1, 1), (p1.RefCount, p2.RefCount));
                Assert.Empty(land.Projectors.AsSpan().ToArray());
                Assert.Null(land.Textures118[0]);
                Assert.Null(land.VertexMaterial);
                Assert.Null(land.SeaTextures[3]);
                return 0;
            }
            finally { EnbLandDisplacement.Current = saved; }
        });

    [Fact]
    public void WithoutASeaTheSeaPartsKeepTheirReferences()
    {
        var land = new EnbLandClass();
        var m = new EnbVertexMaterialClass();
        m.AddRef();
        land.SeaVertexMaterials[0] = m;
        land.ReleaseRef();
        Assert.Equal(2, m.RefCount);
        Assert.Same(m, land.SeaVertexMaterials[0]);
    }

    [Fact]
    public void TheDestructorDeletesTheDisplacementObject()
        => EnbLandDisplacementTests.Matrox(3, 8, (dx8, device, d) =>
        {
            Assert.Equal(1u, d.VertexShader);
            int calls = dx8.CallCount;
            var land = new EnbLandClass();
            land.ReleaseRef();
            Assert.Null(EnbLandDisplacement.Current);
            Assert.True(d.Freed);
            Assert.Equal("DeleteVertexShader 1", device.Calls[^1]);
            Assert.Equal(calls + 1, dx8.CallCount);
            Assert.Equal(0u, d.VertexShader);
            Assert.Null(d.DisplacementTexture);
            Assert.Null(d.HeightTexture);
            Assert.Null(d.Quads);
            Assert.NotNull(d.VertexBuffer);
            return 0;
        });

    [Fact]
    public void ADisabledDisplacementObjectIsOnlyFreed()
        => EnbLandDisplacementTests.Matrox(3, 8, (dx8, device, d) =>
        {
            d.Enabled = false;
            int calls = dx8.CallCount;
            EnbLandDisplacement.DestroyCurrent();
            Assert.Null(EnbLandDisplacement.Current);
            Assert.True(d.Freed);
            Assert.Equal(1u, d.VertexShader);
            Assert.NotNull(d.HeightTexture);
            Assert.Equal(calls, dx8.CallCount);
            return 0;
        });
}
