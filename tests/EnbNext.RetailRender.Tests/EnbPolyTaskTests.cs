namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed unsafe class EnbPolyTaskTests
{
    private static (CategoryView Category, RangeView Record) Category(int pass = 1)
    {
        var container = new EnbRigidContainer(0x112, false);
        var category = new CategoryView(container, null, null, 0, null, pass);
        var record = new RangeView(3, new EnbMeshModelClass(), category, 0, 0, false);
        return (category, record);
    }

    [Fact]
    public void AnEmptyFreeListGrowsBy256()
    {
        var taken = new List<EnbPolyTask>();
        int capacity = EnbPolyTaskPool.Capacity;
        while (EnbPolyTaskPool.FreeCount > 0) taken.Add(EnbPolyTaskPool.Take());
        taken.Add(EnbPolyTaskPool.Take());
        Assert.Equal(capacity + 256, EnbPolyTaskPool.Capacity);
        Assert.Equal(255, EnbPolyTaskPool.FreeCount);
        foreach (var task in taken) EnbPolyTaskPool.Return(task);
    }

    [Fact]
    public void EnqueueIsLifoAndJoinsTheFrameListOnce()
    {
        var (category, record) = Category();
        var meshes = new[] { new EnbMeshClass(), new EnbMeshClass(), new EnbMeshClass() };
        foreach (var mesh in meshes) category.EnqueueTask(record, mesh);
        Assert.Same(meshes[2], category.TaskHead!.Mesh);
        Assert.Same(meshes[1], category.TaskHead!.After()!.Mesh);
        Assert.Same(meshes[0], category.TaskHead.After()!.After()!.Mesh);
        Assert.Null(category.TaskHead.After()!.After()!.After());
        Assert.Equal(record, category.TaskHead.Range());
        Assert.Equal([category], category.Container.Frame(1).Items());
        Assert.Empty(category.Container.Frame(0).Items());
        Assert.True(category.Container.HasWork);
        for (var task = category.TaskHead; task is not null;)
        {
            var next = task.After();
            EnbPolyTaskPool.Return(task);
            task = next;
        }
    }

    [Fact]
    public void ReturnGivesTheTaskBackCleared()
    {
        var (_, record) = Category();
        var task = EnbPolyTaskPool.Take();
        task.Record = record.Ptr; task.Mesh = new EnbMeshClass();
        int free = EnbPolyTaskPool.FreeCount;
        EnbPolyTaskPool.Return(task);
        Assert.Equal(free + 1, EnbPolyTaskPool.FreeCount);
        Assert.True(task.Record == null);
        Assert.Null(task.Mesh);
    }
}
