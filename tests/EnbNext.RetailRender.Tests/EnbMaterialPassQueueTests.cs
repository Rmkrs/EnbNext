namespace EnbNext.RetailRender.Tests;

/// <summary>The container material-pass queue 00977940 and the task pool it shares with 00977C20 / 009789F0 / 009797A0.</summary>
public sealed class EnbMaterialPassQueueTests
{
    [Fact]
    public void EnqueueAppendsInOrderWithReferencesAndMarksWork()
    {
        var container = new EnbRigidContainer(0x252, false);
        var pass1 = new EnbMaterialPassClass();
        var pass2 = new EnbMaterialPassClass();
        var mesh = new EnbMeshClass();
        container.EnqueueMaterialPass(pass1, mesh);
        Assert.True(container.HasWork);
        Assert.Same(container.MaterialPassHead, container.MaterialPassTail);
        container.EnqueueMaterialPass(pass2, mesh);
        var head = container.MaterialPassHead!;
        Assert.Same(pass1, head.Pass);
        Assert.Same(mesh, head.Mesh);
        Assert.Same(container.MaterialPassTail, head.Next);
        Assert.Same(pass2, head.Next!.Pass);
        Assert.Null(head.Next.Next);
        Assert.Equal(2, pass1.RefCount);
        Assert.Equal(3, mesh.RefCount);
    }

    [Fact]
    public void ThePoolGrowsBySlabsOf256AndTakesFromTheFreeHead()
    {
        var first = EnbMaterialTaskPool.Allocate();
        int free = EnbMaterialTaskPool.FreeCount, total = EnbMaterialTaskPool.TotalCount;
        Assert.Equal(0, total % 0x100);
        EnbMaterialTaskPool.Free(first);
        Assert.Equal(free + 1, EnbMaterialTaskPool.FreeCount);
        Assert.Same(first, EnbMaterialTaskPool.FreeHead);
        Assert.Same(first, EnbMaterialTaskPool.Allocate());
        Assert.Equal(free, EnbMaterialTaskPool.FreeCount);
        EnbMaterialTaskPool.Free(first);
        Assert.Null(first.Pass);
        Assert.Equal(total, EnbMaterialTaskPool.TotalCount);
    }

    [Fact]
    public void DelayedPassesWithoutTheirFlagDoNothing()
    {
        var container = new EnbRigidContainer(0x252, false);
        var task = new EnbMaterialTask();
        container.DelayedPassHead = task;
        container.RenderDelayedPasses(null!, false);
        Assert.Same(task, container.DelayedPassHead);
    }

    [Fact]
    public void TheDelayedEnqueueTakesTheRigidDelayedListAndTheSkinMaterialList()
    {
        var rigid = new EnbRigidContainer(0x252, false);
        var pass = new EnbMaterialPassClass();
        var mesh = new EnbMeshClass();
        rigid.EnqueueDelayedPass(pass, mesh);
        Assert.True(rigid.HasDelayedWork);
        Assert.False(rigid.HasWork);
        Assert.Null(rigid.MaterialPassHead);
        Assert.Same(pass, rigid.DelayedPassHead!.Pass);
        Assert.Same(rigid.DelayedPassHead, rigid.DelayedPassTail);
        Assert.Equal(2, pass.RefCount);
    }
}
