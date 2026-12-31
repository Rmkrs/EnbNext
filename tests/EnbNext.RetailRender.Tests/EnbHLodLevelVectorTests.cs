namespace EnbNext.RetailRender.Tests;

/// <summary>An HLOD level's members sit in retail's 8-byte vector (vtable 00B13490).</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbHLodLevelVectorTests
{
    private static EnbHLodClass Hlod(params EnbRenderObjClass[] objects) => new("H", objects, objects.Length);

    [Fact]
    public void AddLodModelGrowsByTheStepOfTen()
    {
        var hlod = Hlod(new EnbMeshClass());
        Assert.Equal((1, 10), (hlod.GetLodModelCount(0), hlod.Levels[0].SubObjects.VectorMax));
        for (int i = 0; i < 10; i++) hlod.AddLodModel(0, new EnbMeshClass(), 0);
        Assert.Equal((11, 20), (hlod.GetLodModelCount(0), hlod.Levels[0].SubObjects.VectorMax));
    }

    [Fact]
    public void AModelTheLevelCannotTakeKeepsItsReferenceAndContainer()
    {
        var hlod = Hlod(new EnbMeshClass());
        for (int i = 0; i < 9; i++) hlod.AddLodModel(0, new EnbMeshClass(), 0);
        hlod.Levels[0].SubObjects.GrowthStep = 0;
        var refused = new EnbMeshClass();
        int count = refused.RefCount;
        hlod.AddLodModel(0, refused, 0);
        Assert.Equal(10, hlod.GetLodModelCount(0));
        Assert.Equal(count + 1, refused.RefCount);
        Assert.Same(hlod, refused.GetContainer());
    }

    [Fact]
    public void AnAdditionalModelThatDoesNotFitGivesFalse()
    {
        var hlod = Hlod(new EnbMeshClass());
        Assert.True(hlod.AddSubObjectToBone(new EnbMeshClass(), 0));
        for (int i = 1; i < 10; i++) hlod.AddSubObjectToBone(new EnbMeshClass(), 0);
        hlod.AdditionalModels.SubObjects.GrowthStep = 0;
        var refused = new EnbMeshClass();
        Assert.False(hlod.AddSubObjectToBone(refused, 0));
        Assert.Equal(10, hlod.GetAdditionalModelCount());
        Assert.Same(hlod, refused.GetContainer());
    }

    [Fact]
    public void RemovingAMemberMovesTheOthersDownAndLeavesTheLastSlot()
    {
        EnbMeshClass a = new(), b = new(), d = new();
        var hlod = Hlod(a);
        hlod.AddLodModel(0, b, 0);
        hlod.AddLodModel(0, d, 0);
        Assert.Equal(1, hlod.RemoveSubObject(a));
        var entries = hlod.Levels[0].SubObjects;
        Assert.Equal((2, 10), (entries.Count, entries.VectorMax));
        Assert.Same(b, entries[0].RenderObj);
        Assert.Same(d, entries[1].RenderObj);
        Assert.Same(d, entries[2].RenderObj);
        Assert.Equal(0, hlod.RemoveSubObject(a));
    }

    [Fact]
    public void ACopysVectorsAreSizedToTheSourcesCounts()
    {
        var hlod = Hlod(new EnbMeshClass());
        hlod.AddLodModel(0, new EnbMeshClass(), 0);
        hlod.AddLodModel(0, new EnbMeshClass(), 0);
        hlod.AddSubObjectToBone(new EnbMeshClass(), 0);
        var copy = (EnbHLodClass)hlod.Clone();
        Assert.Equal((3, 3), (copy.Levels[0].SubObjects.Count, copy.Levels[0].SubObjects.VectorMax));
        Assert.Equal((1, 1), (copy.AdditionalModels.SubObjects.Count, copy.AdditionalModels.SubObjects.VectorMax));
        copy.AddLodModel(0, new EnbMeshClass(), 0);
        Assert.Equal(13, copy.Levels[0].SubObjects.VectorMax);
    }

    [Fact]
    public void SubObjectsOnABoneAreCountedThroughTheLevelsThenTheAdditionalModels()
    {
        EnbMeshClass a = new(), b = new(), extra = new();
        var hlod = Hlod(a, b);
        hlod.AddSubObjectToBone(extra, 0);
        Assert.Same(a, hlod.GetSubObjectOnBone(0, 0));
        Assert.Same(b, hlod.GetSubObjectOnBone(1, 0));
        Assert.Same(extra, hlod.GetSubObjectOnBone(2, 0));
        Assert.Null(hlod.GetSubObjectOnBone(3, 0));
    }
}
