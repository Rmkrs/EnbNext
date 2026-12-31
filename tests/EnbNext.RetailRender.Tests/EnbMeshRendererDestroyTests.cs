namespace EnbNext.RetailRender.Tests;

public sealed unsafe class EnbMeshRendererDestroyTests
{
    private sealed class Scene
    {
        public readonly EnbDX8Wrapper Dx8 = new(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        public readonly EnbMeshRenderer Renderer;
        public readonly EnbRigidContainer Container = new(0x112, false);
        public readonly EnbTextureClass Texture;
        public readonly EnbVertexMaterialClass Material = new();
        public readonly CategoryView First, Second;
        public readonly EnbMeshModelClass Model = new();
        public readonly RangeView FirstRecord, SecondRecord;
        public readonly EnbVertexBufferClass Vertices = EnbVertexBufferClass.CreateSorting(4);
        public readonly EnbIndexBufferClass Indices = EnbIndexBufferClass.CreateSorting(6);

        // One model with a range in each of two pass-0 categories of one container.
        public Scene()
        {
            Renderer = new EnbMeshRenderer(Dx8);
            Renderer.FvfGroups.Add(MultiListTestExtensions.ListOf(Container));
            Container.SharedVertexBuffer = Vertices;
            Container.SharedIndexBuffer = Indices;
            Texture = new EnbTextureClass(Dx8, "a", 1, 0, false);
            First = new CategoryView(Container, Texture, null, 0, Material, 0);
            Second = new CategoryView(Container, null, null, 0, null, 0);
            Container.Categories(0).AddTail(First);
            Container.Categories(0).AddTail(Second);
            Container.Frame(0).AddTail(First);
            FirstRecord = new RangeView(3, Model, First, 0, 0, false);
            First.Ranges().AddTail(FirstRecord);
            SecondRecord = new RangeView(3, Model, Second, 0, 3, false);
            Second.Ranges().AddTail(SecondRecord);
            Renderer.RegisteredModels.AddTail(Model);
        }
    }

    [Fact]
    public void ACategoryTakesReferencesToItsTexturesAndMaterial()
    {
        var scene = new Scene();
        Assert.Equal((2, 2), (scene.Texture.RefCount, scene.Material.RefCount));
    }

    [Fact]
    public void ACategoryDeleteDeletesItsModelsRecordsAndQueuesWhatEmpties()
    {
        var scene = new Scene();
        var renderer = scene.Renderer;
        renderer.PendingCategories().AddTail(scene.First);
        renderer.DrainPendingDeletes();
        // The model's two records were deleted: the second emptied the other category, which emptied the container's
        // pass lists, so both were queued (00977830) and taken by the same drain.
        Assert.Empty(scene.Model.Ranges().Items());
        Assert.True(scene.Model.RangeRecords == null);
        Assert.Empty(renderer.RegisteredModels.Items());
        Assert.Equal((1, 1), (scene.Texture.RefCount, scene.Material.RefCount));
        Assert.Empty(scene.Container.Categories(0).Items());
        Assert.Empty(scene.Container.Frame(0).Items());
        Assert.Empty(renderer.PendingCategories().Items());
        Assert.Empty(renderer.PendingFVFContainerDeletes.Items());
        Assert.Null(scene.Container.SharedVertexBuffer);
        Assert.Null(scene.Container.SharedIndexBuffer);
        Assert.Equal((0, 0), (scene.Vertices.RefCount, scene.Indices.RefCount));
        Assert.Empty(renderer.FvfGroups[0].Items());
    }

    [Fact]
    public void AContainerDeleteDeletesItsCategoriesInPassOrder()
    {
        var scene = new Scene();
        var renderer = scene.Renderer;
        renderer.PendingFVFContainerDeletes.AddTail(scene.Container);
        renderer.DrainPendingDeletes();
        // The first category's delete took the model's records, which took the second category off the pass list and
        // queued it; the categories were already drained, so it waits for the next drain.
        Assert.Equal([scene.Second], renderer.PendingCategories().Items());
        Assert.Empty(renderer.PendingFVFContainerDeletes.Items());
        Assert.Empty(scene.Container.Categories(0).Items());
        Assert.Equal((0, 0), (scene.Vertices.RefCount, scene.Indices.RefCount));
        Assert.Equal((1, 1), (scene.Texture.RefCount, scene.Material.RefCount));
        Assert.Empty(renderer.FvfGroups[0].Items());
        renderer.DrainPendingDeletes();
        Assert.Empty(renderer.PendingCategories().Items());
    }

    [Fact]
    public void ARecordDeleteLeavesANonEmptyCategoryAlone()
    {
        var scene = new Scene();
        var other = new RangeView(3, new EnbMeshModelClass(), scene.First, 0, 6, false);
        scene.First.Ranges().AddTail(other);
        scene.FirstRecord.Destroy(scene.Renderer);
        Assert.Equal([other], scene.First.Ranges().Items());
        Assert.Empty(scene.Renderer.PendingCategories().Items());
        Assert.Equal([scene.SecondRecord], scene.Model.Ranges().Items());
    }
}
