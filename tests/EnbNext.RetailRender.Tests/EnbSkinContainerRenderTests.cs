using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbSkinContainerRenderTests : IDisposable
{
    public EnbSkinContainerRenderTests() => EnbDynamicVBAccess.ReleaseGlobalBuffers();
    public void Dispose() => EnbDynamicVBAccess.ReleaseGlobalBuffers();

    private sealed class TreeHolder(EnbHTreeClass tree) : EnbRenderObjClass
    {
        public override EnbHTreeClass? GetHTree() => tree;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 0;
    }

    private static EnbHTreeClass Tree() => new EnbHTreeClass().SetPivots([
            new EnbTestPivot { Index = 0, Transform = new EnbMatrix3D { M11 = 1, M22 = 1, M33 = 1, M14 = 10 } },
            new EnbTestPivot { Index = 1, Transform = new EnbMatrix3D { M11 = 2, M22 = 2, M33 = 2, M34 = 5 } },
        ]);

    private static EnbMeshModelClass Skin(bool colours = true)
    {
        var model = new EnbMeshModelClass
        {
            VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2],
            Positions = [Vector3.Zero, Vector3.UnitX, Vector3.UnitY], Normals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitX],
            VertexInfluences = [0, 0, 1], Bits = EnbMeshModelBits.Skin,
        };
        model.CurrentMaterial.UVArrays[0] = [new(0.25f, 0.5f), Vector2.UnitX, Vector2.UnitY];
        if (colours) model.CurrentMaterial.DiffuseColors = [0xFF102030, 2, 3];
        return model;
    }

    private static (RecordingDX8Device Device, EnbMeshRenderer Renderer, EnbRenderInfoClass Info) Scene()
    {
        var device = new RecordingDX8Device();
        var renderer = new EnbMeshRenderer(new EnbDX8Wrapper(device) { Caps = TestCaps.Make() });
        return (device, renderer, new EnbRenderInfoClass(new EnbCameraClass()));
    }

    [Fact]
    public void ASkinnedModelRegistersInASkinContainerOnly()
    {
        var (_, renderer, _) = Scene();
        var model = Skin();
        renderer.RegisterModel(model);
        var skin = Assert.Single(renderer.SkinContainers.Items());
        Assert.Equal((0x112u, false, 0), (skin.Fvf, skin.Sorting, skin.VertexTotal));
        Assert.Empty(renderer.FvfGroups.Items());
        Assert.Empty(renderer.RegisteredModels.Items());
        Assert.Same(skin, Assert.Single(model.Ranges().Items()).Category.Container);
        Assert.Equal(0, model.Ranges().Items()[0].VertexBase);
        // A second skinned model fits in the same container.
        renderer.RegisterModel(Skin());
        Assert.Single(renderer.SkinContainers.Items());
    }

    [Fact]
    public void TheFitCheckCountsPassesPolygonsAndIndicesUsed()
    {
        var skin = new EnbSkinContainer(false);
        var model = Skin();
        Assert.True(skin.CheckModelFits(model));
        skin.AddModel(model, new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() }, false, 0);
        // 12000 indices made, 3 used.
        skin.UsedIndices = 12000 - 3;
        Assert.True(skin.CheckModelFits(model));
        skin.UsedIndices = 12000 - 2;
        Assert.False(skin.CheckModelFits(model));
    }

    [Fact]
    public void VisibleMeshesLinkNewestFirstAndSumTheirVertices()
    {
        var skin = new EnbSkinContainer(false);
        var a = new EnbMeshClass { Model = Skin() };
        var b = new EnbMeshClass { Model = Skin() };
        skin.AddVisibleMesh(a);
        skin.AddVisibleMesh(b);
        Assert.Same(b, skin.VisibleHead);
        Assert.Same(a, b.NextVisibleSkin);
        Assert.Null(a.NextVisibleSkin);
        Assert.Equal(6, skin.VertexTotal);
    }

    [Fact]
    public void TheDrawDeformsEachVisibleMeshIntoTheDynamicBuffer()
    {
        var (device, renderer, info) = Scene();
        var holder = new TreeHolder(Tree());
        var first = new EnbMeshClass { Model = Skin(), Container = holder };
        var second = new EnbMeshClass { Model = Skin(colours: false), Container = holder };
        first.Render(ref info, renderer, false);
        second.Render(ref info, renderer, false);
        var skin = Assert.Single(renderer.SkinContainers.Items());
        Assert.Same(second, skin.VisibleHead);
        Assert.Equal(6, skin.VertexTotal);
        int calls = renderer.Dx8.SkinMeshes;
        RetailCallerFlush.Flush(renderer);
        Assert.Equal(calls + 2, renderer.Dx8.SkinMeshes);
        // The list order: the second mesh first, at base 0; the first at base 3.
        Assert.Equal((3, 0), (first.BaseVertex, second.BaseVertex));
        Assert.Equal((null, 0, false), (skin.VisibleHead, skin.VertexTotal, skin.HasWork));
        var bytes = ((RecordingDX8Device.Buffer)EnbDynamicVBAccess.GpuBuffer!.DeviceBuffer!).Lock(0, 0, 0).ToArray();
        float F(int vertex, int offset) => BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(vertex * 0x2C + offset));
        uint U(int vertex, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(vertex * 0x2C + offset));
        // First mesh, vertex 0 (bone 0: + (10, 0, 0)), at 3.
        Assert.Equal((10f, 0f, 0f), (F(3, 0), F(3, 4), F(3, 8)));
        Assert.Equal((0f, 0f, 1f), (F(3, 12), F(3, 16), F(3, 20)));
        Assert.Equal(0xFF102030u, U(3, 24));
        Assert.Equal((0.25f, 0.5f, 0f, 0f), (F(3, 28), F(3, 32), F(3, 36), F(3, 40)));
        // Vertex 2 (bone 1: scale 2, + (0, 0, 5)); its normal scaled, not renormalised.
        Assert.Equal((0f, 2f, 5f), (F(5, 0), F(5, 4), F(5, 8)));
        Assert.Equal((2f, 0f, 0f), (F(5, 12), F(5, 16), F(5, 20)));
        // The second mesh has no colours: diffuse 0.
        Assert.Equal(0u, U(0, 24));
        Assert.Equal(2, device.Calls.Count(c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal)));
        Assert.True(EnbSkinContainer.PositionScratch.Size >= 3);
    }

    /// <summary>Not in retail: what a mesh without its skeleton throws leaves its container empty; the others are drawn, and in the next picture this one as well.</summary>
    [Fact]
    public void AContainerThatThrowsIsEmptied()
    {
        var (device, renderer, info) = Scene();
        var holder = new TreeHolder(Tree());
        EnbMeshClass good = new() { Model = Skin(), Container = holder }, broken = new() { Model = Skin() }, far = new() { Model = Skin(), Container = holder };
        good.Render(ref info, renderer, false);
        broken.Render(ref info, renderer, false);
        renderer.SkinContainers.First!.UsedIndices = 12000;       // the third gets a container of its own
        far.Render(ref info, renderer, false);
        Assert.Equal(2, renderer.SkinContainers.Items().Count());
        var skin = renderer.SkinContainers.First!;
        int Drawn() => device.Calls.Count(c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal));
        void Clean()
        {
            foreach (var each in renderer.SkinContainers.Items())
                Assert.Equal((null, 0, false, null, null), (each.VisibleHead, each.VertexTotal, each.HasWork, each.MaterialPassHead, each.Frame(0).First));
            foreach (var mesh in new[] { good, broken, far }) Assert.Equal((1, null), (mesh.RefCount, mesh.NextVisibleSkin));
        }

        // Without anybody who takes it the fault goes on, and nothing is left for the next picture.
        Assert.Throws<NullReferenceException>(() => RetailCallerFlush.Flush(renderer));
        Assert.Equal(0, Drawn());
        Clean();
        Assert.False(EnbDynamicVBAccess.GpuInUse);

        List<object> told = [];
        renderer.TakesFault = (what, fault) => { told.Add(what); return fault is NullReferenceException; };
        for (int picture = 1; picture <= 5; picture++)
        {
            good.Render(ref info, renderer, false);
            broken.Render(ref info, renderer, false);
            far.Render(ref info, renderer, false);
            RetailCallerFlush.Flush(renderer);
            Assert.Equal((picture, picture), (Drawn(), told.Count));
            Clean();
        }

        Assert.All(told, x => Assert.Same(skin, x));
        broken.Container = holder;
        good.Render(ref info, renderer, false);
        broken.Render(ref info, renderer, false);
        RetailCallerFlush.Flush(renderer);
        Assert.Equal(7, Drawn());
        Clean();
    }

    /// <summary>A picture that ended before the flush leaves its meshes on the list: they come once, and the list has an end.</summary>
    [Fact]
    public void AMeshIsOnTheListOnce()
    {
        var (_, renderer, info) = Scene();
        var holder = new TreeHolder(Tree());
        EnbMeshClass a = new() { Model = Skin(), Container = holder }, b = new() { Model = Skin(), Container = holder };
        a.Render(ref info, renderer, false);
        b.Render(ref info, renderer, false);
        a.Render(ref info, renderer, false);
        b.Render(ref info, renderer, false);
        var skin = renderer.SkinContainers.First!;
        Assert.Equal((6, b, a, null), (skin.VertexTotal, skin.VisibleHead, b.NextVisibleSkin, a.NextVisibleSkin));
        renderer.Empty();
        Assert.Equal((1, 1, false), (a.RefCount, b.RefCount, skin.HasWork));
        a.Render(ref info, renderer, false);
        Assert.Equal((3, a, null), (skin.VertexTotal, skin.VisibleHead, a.NextVisibleSkin));
        b.Render(ref info, renderer, false);
        renderer.Invalidate();
        b.Render(ref info, renderer, false);
        skin = renderer.SkinContainers.First!;
        Assert.Equal((3, b, null), (skin.VertexTotal, skin.VisibleHead, b.NextVisibleSkin));
        renderer.Empty();
    }

    private static unsafe nint Block() => (nint)EnbSkinContainer.PositionScratch.Data;

    [Fact]
    public void TheScratchArraysGrowAndKeepTheirSize()
    {
        var (_, renderer, info) = Scene();
        var holder = new TreeHolder(Tree());
        EnbSkinContainer.PositionScratch.Free();
        EnbSkinContainer.NormalScratch.Free();
        new EnbMeshClass { Model = Skin(), Container = holder }.Render(ref info, renderer, false);
        RetailCallerFlush.Flush(renderer);
        nint positions = Block();
        Assert.Equal((3, 3), (EnbSkinContainer.PositionScratch.Size, EnbSkinContainer.NormalScratch.Size));
        new EnbMeshClass { Model = Skin(), Container = holder }.Render(ref info, renderer, false);
        RetailCallerFlush.Flush(renderer);
        Assert.Equal(positions, Block());
    }
}
