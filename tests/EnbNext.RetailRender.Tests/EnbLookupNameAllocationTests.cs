using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>The names the asset manager's look-ups make lie on the stack or in retail's strings: a look-up takes no managed memory, and
/// leaves no temporary string behind.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbLookupNameAllocationTests
{
    private static EnbW3DAssetManager Manager() => new() { Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() } };

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    private static void TakesNoMemory(Action look)
    {
        look();
        uint temporary = EnbStringClass.TemporaryMask;
        EnbNext.RetailRender.Tests.EnbAllocations.None(1000, () => look());
        Assert.Equal(temporary, EnbStringClass.TemporaryMask);
    }

    private static EnbHTreeClass Tree(string name) => new() { Name = name };

    [Fact]
    public void ATextureThatIsThere()
    {
        var manager = Manager();
        var texture = manager.GetTexture("Hull01.TGA", 0, 0, false)!;
        TakesNoMemory(() => manager.GetTexture("HULL01.tga", 0, 0, false)!.ReleaseRef());
        Assert.Equal(2, texture.RefCount);
    }

    [InstalledRetailFact]
    public void ARecolouredTextureThatIsThere()
    {
        var manager = Manager();
        float[] hsv = [30f, 0.5f, -1.25e-7f];
        var made = manager.GetTextureWithHsv("Hull01.TGA", hsv, 0)!;
        int count = made.RefCount;
        TakesNoMemory(() => manager.GetTextureWithHsv("HULL01.tga", hsv, 0)!.ReleaseRef());
        Assert.Equal(count, made.RefCount);
        Assert.Contains(("#hull01.tga!H30S0.5V-1.25e-007", made), manager.NamedTextures());
    }

    [InstalledRetailFact]
    public void TheSweepOfUnusedTexturesTakesNoMemory()
    {
        var manager = Manager();
        var textures = new EnbTextureClass[50];
        for (int i = 0; i < textures.Length; i++) textures[i] = manager.GetTexture("t" + i + ".tga", 0, 0, false)!;
        manager.ReleaseUnusedTextures();
        foreach (var texture in textures[..25]) texture.ReleaseRef();
        manager.ReleaseTextures([textures[25]]); // the code runs once before it is measured
        long before = GC.GetAllocatedBytesForCurrentThread();
        manager.ReleaseUnusedTextures();
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        Assert.Equal(24, manager.NamedTextures().Count);
    }

    [Fact]
    public void ATree()
    {
        var trees = new EnbHTreeManager();
        var tree = Tree("SkelMale");
        trees.Put(Tree("Other"));
        trees.Put(tree);
        EnbHTreeClass? found = null;
        TakesNoMemory(() => found = trees.Find("SKELmale"));
        Assert.Same(tree, found);
        TakesNoMemory(() => found = trees.Find("skelmal"));
        Assert.Null(found);
    }

    [Fact]
    public void TheTreesOfAFreedTableAreGoneAndNewOnesFound()
    {
        var trees = new EnbHTreeManager();
        for (int i = 0; i < 20; i++) trees.Put(Tree("old" + i));
        Assert.Equal((32, 20), (trees.Names.Capacity, trees.Count));
        trees.FreeAll();
        Assert.Equal((32, 0), (trees.Names.Capacity, trees.Count));
        Assert.Null(trees.Find("old3"));
        Assert.All(trees.Slots, x => Assert.Null(x));
        var made = new List<EnbHTreeClass>();
        for (int i = 0; i < 40; i++)
        {
            made.Add(Tree("New" + i));
            trees.Put(made[i]);
        }
        for (int i = 0; i < 40; i++) Assert.Same(made[i], trees.Find("nEW" + i));
        Assert.Equal(64, trees.Names.Capacity);
    }

    [Fact]
    public void AnAnimationAndAMissingOne()
    {
        var manager = Manager();
        var anim = new EnbHRawAnimClass { Name = "Skel.Walk" };
        manager.HAnims.Animations.Add(anim);
        manager.HAnims.AddMissing("skel.fly");
        manager.AutoLoad = true;
        TakesNoMemory(() => manager.GetHAnim("SKEL.walk")!.ReleaseRef());
        TakesNoMemory(() => Assert.Null(manager.GetHAnim("Skel.FLY")));
        Assert.Equal(1, anim.RefCount);
    }

    [Fact]
    public void ABoneOfATree()
    {
        var tree = new EnbHTreeClass().SetPivots([new() { Name = "Root" }, new() { Name = "Arm" }, new() { Name = "ARM" }]);
        int bone = -1;
        TakesNoMemory(() => bone = tree.GetBoneIndex("aRM"));
        Assert.Equal(1, bone);
        TakesNoMemory(() => bone = tree.GetBoneIndex("arm "));
        Assert.Equal(0, bone);
    }

    [Fact]
    public void ACountedName()
    {
        var statistics = new EnbAssetStatistics { CountRequests = true };
        TakesNoMemory(() => statistics.CountRequested("Hull01"));
        var key = EnbStringClass.LoweredCopy("HULL01");
        int entry = statistics.RequestedNames.Find(in key);
        key.Free();
        unsafe { Assert.Equal(1001, statistics.RequestedNames.Entries[entry].Value); }
    }

    [Fact]
    public void EachOfManyTreesIsFoundByItsOwnName()
    {
        var trees = new EnbHTreeManager();
        EnbHTreeClass first = Tree("First"), second = Tree("Second");
        trees.Put(first);
        trees.Put(second);
        Assert.Same(first, trees.Find("FIRST"));
        Assert.Same(second, trees.Find("SECOND"));
    }

    [InstalledRetailFact]
    public unsafe void TheNamesOfATextureThatIsTakenOutAreFreed()
    {
        var manager = Manager();
        manager.GetTexture("a.tga", 0, 0, false)!.ReleaseRef();
        manager.ReleaseUnusedTextures();
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        for (int i = 0; i < 20; i++)
        {
            manager.GetTexture("a.tga", 0, 0, false)!.ReleaseRef();
            manager.ReleaseUnusedTextures();
        }
        Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
    }

    [InstalledRetailFact]
    public void ARoundOfTexturesUsesTheEntriesOfTheOnesBefore()
    {
        var manager = Manager();
        for (int round = 0; round < 6; round++)
        {
            for (int i = 0; i < 30; i++) manager.GetTexture("r" + round + "t" + i + ".tga", 0, 0, false)!.ReleaseRef();
            manager.ReleaseUnusedTextures();
        }
        Assert.Empty(manager.NamedTextures());
        Assert.Equal(32, manager.TextureTable.Capacity);
    }
}
