using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbInterfaceTextTestSetup;

namespace EnbNext.Net7.Tests;

/// <summary>The 2D core of a text (0x84 bytes) and the arrays of the mesh geometry base lie on the retail heap, and go where retail
/// lets them go. These tests run alone, so the heap's counts are theirs.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbTextCoreHeapTests
{
    private static (uint Used, uint Blocks, int Cores, int Handles) Held()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        return (heap->UsedTotal, heap->GetUsedBlocks(), EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live);
    }

    // The free blocks of every size up to 0x400 are full of 0xEE after it.
    private static void Dirty()
    {
        byte** p = stackalloc byte*[256];
        for (int i = 0; i < 256; i++)
        {
            uint bytes = (uint)(i % 64 + 1) * 16 - 4;
            p[i] = (byte*)EnbRetailHeap.AllocateMemory(bytes);
            new Span<byte>(p[i], (int)bytes).Fill(0xEE);
        }
        for (int i = 0; i < 256; i++) EnbRetailHeap.FreeMemory(p[i]);
    }

    /// <summary>009750B0 with 0092A0A0 and 0092A450 writes every field over what the memory held.</summary>
    [Fact]
    public void A_new_core_holds_what_its_constructors_write()
    {
        var before = Held();
        Dirty();
        var core = new EnbRender2DClass(2, 3);
        Assert.Equal((1, (EnbMeshModelBits)0, 2, 3, 0, 0), (core.RefCount, core.Bits, core.PolygonCount, core.VertexCount, core.DynamicPolygonCount, core.DynamicVertexCount));
        Assert.Equal((Vector3.Zero, Vector3.One, Vector3.Zero, 1f), (core.BoxMin, core.BoxMax, core.SphereCenter, core.SphereRadius));
        Assert.Equal(((byte)0, 0u), (core.Geometry.SortLevel, core.Geometry.Attributes));
        Assert.Equal((2, 3), (core.Material.PolygonCount, core.Material.VertexCount));
        Assert.Equal(1, core.MaterialInfo.RefCount);
        Assert.Equal(new ushort[6], core.PolygonIndices.ToArray());
        Assert.Equal(new byte[2], core.Geometry.PolygonSurfaceTypes.ToArray());
        Assert.Equal(new Vector3[3], core.Positions.ToArray());
        Assert.Equal(new Vector3[3], core.Normals.ToArray());
        Assert.Equal((true, true), (core.Geometry.ShadeIndices.IsNull, core.Geometry.VertexInfluences.IsNull));
        Assert.Null(core.Geometry.AABTree);
        core.ReleaseRef();
        Assert.Equal(before, Held());
    }

    /// <summary>0092A450: no arrays when either count is 0.</summary>
    [Theory]
    [InlineData(0, 3)]
    [InlineData(2, 0)]
    public void A_core_without_polygons_or_vertices_has_no_arrays(int polygons, int vertices)
    {
        var before = Held();
        var core = new EnbRender2DClass(polygons, vertices);
        Assert.Equal((polygons, vertices), (core.PolygonCount, core.VertexCount));
        Assert.Equal((true, true, true, true),
            (core.PolygonIndices.IsNull, core.Geometry.PolygonSurfaceTypes.IsNull, core.Positions.IsNull, core.Normals.IsNull));
        core.ReleaseRef();
        Assert.Equal(before, Held());
    }

    /// <summary>00975230 over 0092A200: the arrays are the source's, counted; the info and the description are new.</summary>
    [Fact]
    public void A_copy_shares_the_arrays_and_each_gives_its_own_reference_back()
    {
        var before = Held();
        var source = new EnbRender2DClass(2, 4);
        source.Positions[3] = new(1, 2, 3);
        source.DynamicPolygonCount = 1;
        source.DynamicVertexCount = 3;
        source.Bits |= EnbMeshModelBits.RecomputeNormals;
        source.SphereRadius = 7f;
        source.Geometry.SortLevel = 5;
        source.Geometry.Attributes = 9;
        var copy = new EnbRender2DClass(source);
        Assert.Equal((1, 3, EnbMeshModelBits.RecomputeNormals, 7f), (copy.DynamicPolygonCount, copy.DynamicVertexCount, copy.Bits, copy.SphereRadius));
        Assert.Equal(((byte)5, 9u, 2, 4), (copy.Geometry.SortLevel, copy.Geometry.Attributes, copy.PolygonCount, copy.VertexCount));
        Assert.True(source.Positions == copy.Positions && source.Normals == copy.Normals && source.PolygonIndices == copy.PolygonIndices);
        Assert.True(source.Geometry.PolygonSurfaceTypes == copy.Geometry.PolygonSurfaceTypes);
        Assert.Equal((2, 2, 2, 2), (copy.Positions.RefCount, copy.Normals.RefCount, copy.PolygonIndices.RefCount, copy.Geometry.PolygonSurfaceTypes.RefCount));
        Assert.True(source.Material != copy.Material && source.MaterialInfo != copy.MaterialInfo);
        source.ReleaseRef();
        Assert.Equal((1, new Vector3(1, 2, 3)), (copy.Positions.RefCount, copy.Positions[3]));
        copy.ReleaseRef();
        Assert.Equal(before, Held());
    }

    /// <summary>0092A200 over a geometry that has arrays: the old ones go, the source's are counted; a copy of itself changes nothing.</summary>
    [Fact]
    public void A_geometry_that_takes_another_ones_arrays_lets_its_own_go()
    {
        var before = Held();
        EnbRender2DClass a = new(2, 4), b = new(3, 5);
        a.Geometry.ShadeIndices = [1, 2];
        a.Geometry.CopyFrom(ref b.Geometry, null);
        Assert.True(a.Positions == b.Positions && a.Normals == b.Normals && a.PolygonIndices == b.PolygonIndices);
        Assert.Equal((2, 3, 5, true), (b.Positions.RefCount, a.PolygonCount, a.VertexCount, a.Geometry.ShadeIndices.IsNull));
        b.Geometry.CopyFrom(ref b.Geometry, null);
        Assert.Equal(2, b.Positions.RefCount);
        a.ReleaseRef();
        b.ReleaseRef();
        Assert.Equal(before, Held());
    }

    /// <summary>0092D460: a scaled model gets a scaled copy of its tree, or a new tree, and the old one goes.</summary>
    [Theory]
    [InlineData(2f, 2f)]
    [InlineData(2f, 3f)]
    public void A_scaled_model_lets_its_old_tree_go(float x, float y)
    {
        var before = Held();
        var model = new EnbMeshModelClass();
        model.ResetGeometry(1, 3, 1);
        (model.Positions[1], model.Positions[2]) = (Vector3.UnitX, Vector3.UnitY);
        (model.PolygonIndices[1], model.PolygonIndices[2]) = (1, 2);
        model.BuildAABTree();
        var old = model.AABTree!;
        model.Scale(new(x, y, x));
        Assert.NotSame(old, model.AABTree);
        Assert.Equal((0, 1, x), (old.RefCount, model.AABTree!.RefCount, model.AABTree.Nodes[0].Max.X));
        model.ReleaseRef();
        Assert.Equal(before, Held());
    }

    /// <summary>00975400 (the Reset of 00976760) makes the arrays anew over the capacities and lets the old ones go.</summary>
    [Fact]
    public void A_reset_core_has_zeroed_arrays_and_no_block_more()
    {
        var core = new EnbRender2DClass(2, 4);
        core.Reset();
        var before = Held();
        core.Positions[2] = Vector3.One;
        core.PolygonIndices[5] = 7;
        core.Reset();
        Assert.Equal(new Vector3[4], core.Positions.ToArray());
        Assert.Equal(new ushort[6], core.PolygonIndices.ToArray());
        Assert.Equal((2, 4), (core.PolygonCount, core.VertexCount));
        Assert.Equal(before, Held());
        core.ReleaseRef();
    }

    /// <summary>009BD5A0, 009BCF00: a mesh model and its copy; the tree of each is its own and goes with it.</summary>
    [Fact]
    public void A_mesh_model_and_its_copy_give_back_their_arrays_and_their_trees()
    {
        var before = Held();
        var model = new EnbMeshModelClass();
        model.ResetGeometry(2, 4, 1);
        model.ShadeIndices = [0, 1, 2, 3];
        model.VertexInfluences = [0, 0, 1, 1];
        model.Bits |= EnbMeshModelBits.Skin;
        var tree = new EnbAABTreeClass { PolygonIndices = [0, 1], Model = model };
        model.AABTree = tree;
        var copy = EnbMeshModelClass.ConstructFromCopy(model);
        var own = copy.AABTree!;
        Assert.NotSame(tree, own);
        Assert.Equal((copy, 1, 1), (own.Model, own.RefCount, tree.RefCount));
        Assert.True(model.ShadeIndices == copy.ShadeIndices && model.VertexInfluences == copy.VertexInfluences);
        Assert.Equal((2, 2), (copy.ShadeIndices.RefCount, copy.VertexInfluences.RefCount));
        copy.PostLoad();
        Assert.Equal((null, 0), (copy.AABTree, own.RefCount));
        model.ReleaseRef();
        Assert.Equal((0, null), (tree.RefCount, tree.Model));
        Assert.Equal(1, copy.ShadeIndices.RefCount);
        copy.ReleaseRef();
        Assert.Equal(before, Held());
    }

    /// <summary>1000 cores made, filled, measured, copied, reset and let go: nothing on the GC heap, nothing left on the retail
    /// heap.</summary>
    [Fact]
    public void Cores_that_come_and_go_take_nothing_of_the_GC_heap()
    {
        static void Round()
        {
            var core = new EnbRender2DClass(2, 4);
            for (int i = 0; i < 4; i++) core.Positions[i] = new(i & 1, i >> 1, 0);
            ReadOnlySpan<ushort> tris = [0, 1, 2, 2, 1, 3];
            tris.CopyTo(core.PolygonIndices);
            core.DynamicPolygonCount = 2;
            core.DynamicVertexCount = 4;
            core.UpdateNormals();
            core.ComputeDynamicBounds(default);
            var copy = new EnbRender2DClass(core);
            core.ReleaseRef();
            copy.Reset();
            copy.ReleaseRef();
        }
        Round();
        var before = Held();
        EnbAllocations.None(1000, Round);
        Assert.Equal(before, Held());
    }

    /// <summary>006D64C0 makes the core anew (00976760) when the text needs more quads than ever before: 1000 texts made, changed, made
    /// wider than their texture, changed again and let go leave nothing on the retail heap, and 1000 new cores of one text nothing on
    /// the GC heap.</summary>
    [Fact]
    public void Texts_that_are_made_and_grow_and_change_and_go_leave_nothing()
    {
        using var text = new EnbInterfaceTextTestSetup();
        byte[] wide = Z(new string('!', 300)), small = Z("OK");
        void Life()
        {
            var element = text.Element("HELLO");
            element.SetTextWidgetText(small, 0);
            element.BuildGlyphs(0);
            int polygons = element.Model.PolygonCount;
            element.SetTextWidgetText(wide, 0);
            element.BuildGlyphs(0);
            Assert.True(element.Model.PolygonCount > polygons);
            polygons = element.Model.PolygonCount;
            element.SetTextWidgetText(small, 0);
            element.BuildGlyphs(0);
            Assert.Equal(polygons, element.Model.PolygonCount);
            element.ReleaseRef();
        }
        for (int i = 0; i < 3; i++) Life();
        var before = Held();
        for (int i = 0; i < 1000; i++) Life();
        Assert.Equal(before, Held());

        var kept = text.Element("HELLO");
        kept.Rebuild(4, 8);
        before = Held();
        EnbAllocations.None(1000, () => kept.Rebuild(4, 8));
        Assert.Equal(before, Held());
        kept.ReleaseRef();
    }

    /// <summary>0092C6B0: the plane scratch grows to the largest count, frees the block before, and never shrinks.</summary>
    [Fact]
    public void The_plane_scratch_is_one_block_of_the_largest_count()
    {
        EnbTrianglePlanes.Free();
        var before = Held();
        Assert.True(EnbTrianglePlanes.Grow(0).IsEmpty);
        Assert.Equal(before, Held());
        Assert.Equal(3, EnbTrianglePlanes.Grow(3).Length);
        var planes = EnbTrianglePlanes.Grow(40);
        Assert.Equal((40, before.Blocks + 1, before.Used + 40 * 16 + 4), (planes.Length, Held().Blocks, Held().Used));
        Assert.True(planes == EnbTrianglePlanes.Grow(2));
        EnbTrianglePlanes.Free();
        Assert.Equal(before, Held());
    }
}
