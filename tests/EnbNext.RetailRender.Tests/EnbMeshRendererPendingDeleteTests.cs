namespace EnbNext.RetailRender.Tests;

public sealed class EnbMeshRendererPendingDeleteTests
{
    private static EnbMeshRenderer Renderer() => new(new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() });

    [Fact]
    public void BothListsAreDrained()
    {
        var renderer = Renderer();
        var container = new EnbRigidContainer(0x112, false);
        var c1 = new CategoryView(container, null, null, 0, null, 0);
        var c2 = new CategoryView(container, null, null, 0, null, 0);
        renderer.PendingCategories().AddTail(c1);
        renderer.PendingCategories().AddTail(c2);
        renderer.PendingFVFContainerDeletes.AddTail(container);
        renderer.DrainPendingDeletes();
        Assert.Empty(renderer.PendingCategories().Items());
        Assert.Empty(renderer.PendingFVFContainerDeletes.Items());
    }

    [Fact]
    public void DrainingEmptyListsDoesNothing()
    {
        var renderer = Renderer();
        renderer.DrainPendingDeletes();
        Assert.Empty(renderer.PendingCategories().Items());
        Assert.Empty(renderer.PendingFVFContainerDeletes.Items());
    }

    [Fact]
    public void ACategoryIsQueuedOnce()
    {
        var renderer = Renderer();
        var category = new CategoryView(new EnbRigidContainer(0x112, false), null, null, 0, null, 0);
        Assert.True(renderer.PendingCategories().AddTail(category));
        Assert.False(renderer.PendingCategories().AddTail(category));
        Assert.Equal([category], renderer.PendingCategories().Items());
    }
}
