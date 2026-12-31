using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The primitive channels' key vectors and the segment lines' static lists on the retail heap, the LOD list 00C07540
/// and the animation event lists; and three gaps.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbSimpleDynVecUserTests
{
    [Fact]
    public void AKeyVectorGrowsByAQuarterAndAtLeastFour()
    {
        var c = new EnbPrimitiveChannel<EnbPrimitiveFloatKey>();
        var sizes = new List<int>();
        for (int i = 0; i < 26; i++)
        {
            c.Add(new(i, i * 2f));
            if (sizes.Count == 0 || sizes[^1] != c.Keys.Capacity) sizes.Add(c.Keys.Capacity);
        }
        Assert.Equal([4, 8, 12, 16, 20, 25, 31], sizes);
        for (int i = 0; i < 26; i++) Assert.Equal((i, i * 2f), (c.Keys[i].Value, c.Keys[i].Time));
        c.Destruct();
    }

    [Fact]
    public void ANewBlocksSpareSlotsAreConstructedKeys()
    {
        var c = new EnbPrimitiveChannel<EnbPrimitiveVectorKey>();
        // The heap gives a freed block again with its old bytes: fill one of the same size first.
        for (int i = 0; i < 4; i++) c.Add(new(new EnbSphereVector(new Quaternion(9f, 9f, 9f, 9f), 9f), 9f));
        c.Clear();
        c.Add(new(new EnbSphereVector(new Quaternion(1f, 2f, 3f, 4f), 5f), 6f));
        for (int i = 1; i < 4; i++)
        {
            Assert.Equal((new Quaternion(0f, 0f, 0f, 1f), 1f), (c.Keys[i].Value.Rotation, c.Keys[i].Value.Intensity));
            Assert.Equal(0f, c.Keys[i].Time);
        }
        c.Destruct();
        var v = new EnbPrimitiveChannel<EnbPrimitiveVec2Key>();
        v.Add(new(new Vector2(1f, 2f), 3f));
        Assert.Equal((0f, 0f, 0f), (v.Keys[1].Time, v.Keys[2].Time, v.Keys[3].Time));
        v.Destruct();
    }

    [Fact]
    public void ACopyReplacesTheKeysAndTheDestructorFreesTheBlock()
    {
        var a = new EnbPrimitiveChannel<EnbPrimitiveVec3Key>();
        for (int i = 0; i < 5; i++) a.Add(new(new Vector3(i, 0f, 0f), i));
        a.LastIndex = 3;
        var b = new EnbPrimitiveChannel<EnbPrimitiveVec3Key>();
        for (int i = 0; i < 9; i++) b.Add(new(new Vector3(-1f, 0f, 0f), -1f));
        b.LastIndex = 7;
        b.CopyFrom(a);
        Assert.Equal((5, 8, 3), (b.Keys.Count, b.Keys.Capacity, b.LastIndex));
        Assert.Equal(a.Keys.Entries.ToArray(), b.Keys.Entries.ToArray());
        b.Destruct();
        Assert.Equal((0, 0, 0), (b.Keys.Count, b.Keys.Capacity, b.LastIndex));
        Assert.Equal(5, a.Keys.Count);
        a.Destruct();
    }

    [Fact]
    public void TheResizeCutsTheCountAndKeepsTheFirstSlots()
    {
        var v = new EnbHeapSimpleDynVec<int>();
        for (int i = 0; i < 10; i++) v.Add(i);
        Assert.True(v.Resize(3));
        Assert.Equal((3, 3), (v.Count, v.Capacity));
        Assert.Equal([0, 1, 2], v.Entries.ToArray());
        // A capacity below 4 keeps its block through a reset with shrink.
        v.Reset(true);
        Assert.Equal((0, 3), (v.Count, v.Capacity));
        v.Resize(4);
        v.Reset(true);
        Assert.Equal(0, v.Capacity);
    }

    [Fact]
    public void TheFirstLodBlockIsReplacedAtTheSecondObject()
    {
        EnbPredictiveLodOptimizer.Free();
        var objects = new EnbRenderObjClass[102];
        for (int i = 0; i < objects.Length; i++) objects[i] = new EnbCollectionClass();
        EnbPredictiveLodOptimizer.Add(objects[0]);
        Assert.Equal((100, 0), (EnbPredictiveLodOptimizer.Objects!.Length, EnbPredictiveLodOptimizer.ObjectCapacity));
        EnbPredictiveLodOptimizer.Add(objects[1]);
        Assert.Equal((101, 101), (EnbPredictiveLodOptimizer.Objects!.Length, EnbPredictiveLodOptimizer.ObjectCapacity));
        for (int i = 2; i < 101; i++) EnbPredictiveLodOptimizer.Add(objects[i]);
        Assert.Equal(101, EnbPredictiveLodOptimizer.ObjectCapacity);
        EnbPredictiveLodOptimizer.Add(objects[101]);
        Assert.Equal(201, EnbPredictiveLodOptimizer.ObjectCapacity);
        Assert.Equal(objects, EnbPredictiveLodOptimizer.Listed.ToArray());
        Assert.Equal(2, objects[101].RefCount);
        var block = EnbPredictiveLodOptimizer.Objects;
        EnbPredictiveLodOptimizer.Clear();
        Assert.Same(block, EnbPredictiveLodOptimizer.Objects);
        Assert.Equal((0, null, null, 1), (EnbPredictiveLodOptimizer.ObjectCount, block![0], block[101], objects[101].RefCount));
        EnbPredictiveLodOptimizer.Free();
        Assert.Null(EnbPredictiveLodOptimizer.Objects);
        Assert.Equal(0, EnbPredictiveLodOptimizer.ObjectCapacity);
    }

    [Fact]
    public void AShutdownKeepsTheSizeOfTheListOfEventLists()
    {
        EnbAnimationEventTable.Shutdown();
        EnbAnimationEventTable.AllLists.VectorDestruct();
        EnbAnimationEventTable.LoadText("[A]\nx=1,a.wav\n[B]\nx=2,b.wav\ny=3,c.wav,2\nz=4,d.wav\nw=5,e.wav\nv=6,f.wav\n");
        Assert.Equal((2, 10), (EnbAnimationEventTable.AllLists.Count, EnbAnimationEventTable.AllLists.VectorMax));
        Assert.Equal((5, 8), (EnbAnimationEventTable.AllLists[1].Events.Count, EnbAnimationEventTable.AllLists[1].Events.Capacity));
        EnbAnimationEventTable.Shutdown();
        Assert.Equal((0, 10), (EnbAnimationEventTable.AllLists.Count, EnbAnimationEventTable.AllLists.VectorMax));
        Assert.Null(EnbAnimationEventTable.AllLists[0]);
    }

    [Fact]
    public void ACollectionSizesItsSubObjectsToTheDefinitionAndToTheSource()
    {
        var def = new EnbCollectionDefinition { Name = "C" };
        for (int i = 0; i < 3; i++) def.ObjectNames.Add("A");
        var assets = new EnbW3DAssetManager();
        assets.AddPrototype(new TestPrototypeClass("A", () => new EnbCollectionClass()));
        var c = new EnbCollectionClass(def, assets);
        Assert.Equal((3, 3), (c.SubObjects.Count, c.SubObjects.VectorMax));
        // The assignment onto a collection without a block.
        var target = new EnbCollectionClass();
        target.Assign(c);
        Assert.Equal((3, 3), (target.SubObjects.Count, target.SubObjects.VectorMax));
    }

    [Fact]
    public void AVertexMaterialIsNewAgainstTheMaterialsNotTheChecksums()
    {
        // 009BDBC7 compares the found index with +0xD4, the count of the materials: a 0x2A chunk adds materials without
        // checksums, so the first old-format entry after one gets index 0 and is not added.
        var context = new EnbMeshLoadContext();
        context.VertexMaterials.Add(new EnbVertexMaterialClass());
        var vmat = new EnbVertexMaterialClass();
        context.AddMaterialRecord(1, vmat, null);
        Assert.Equal((1, 0), (context.VertexMaterials.Count, context.VertexMaterialChecksums.Count));
        Assert.Equal((0, 1), (context.MaterialRecord(0).VertexMaterial, vmat.RefCount));
    }
}

/// <summary>The keys of a channel come from the retail heap and go back to it.</summary>
[Collection(LoadSensitiveCollection.Name)]
public sealed class EnbChannelKeyAllocationTests
{
    [Fact]
    public void CopyingAndDestructingAChannelTakesNothingFromTheGcHeap()
    {
        EnbPrimitiveChannel<EnbPrimitiveVec3Key> a = new(), b = new();
        for (int i = 0; i < 6; i++) a.Add(new(new Vector3(i, i, i), i));
        void Rounds()
        {
            for (int i = 0; i < 1000; i++)
            {
                b.CopyFrom(a);
                EnbSphereRenderObjClass.Evaluate(b, 2.5f);
                b.Destruct();
            }
        }
        Rounds();
        long before = GC.GetAllocatedBytesForCurrentThread();
        Rounds();
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        a.Destruct();
    }
}
