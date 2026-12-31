namespace EnbNext.RetailRender.Tests;

/// <summary>Free_Assets 0048F2C0 (vt+0x10 of 00AEA5C8) and its callees 00964BE0, 00964090, 0048F1A0 / 0048ECA0 /
/// 0048F720 and 0091EA10.</summary>
public sealed class EnbAssetManagerFreeTests
{
    private static EnbW3DAssetManager Manager() => new() { Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() } };

    private sealed class Counted : EnbRefCountClass
    {
        public int Destructs;
        protected override void Destruct() => Destructs++;
    }

    [Fact]
    public void PrototypesGoLastFirstAndTheBucketsEmpty()
    {
        var manager = Manager();
        var order = new List<string>();
        var a = new OrderedPrototype("a", order);
        var b = new OrderedPrototype("b", order);
        manager.AddPrototype(a);
        manager.AddPrototype(b);
        manager.FreeAssets();
        Assert.Equal(["b", "a"], order);
        Assert.Empty(manager.Prototypes.Items());
        Assert.All(manager.Buckets, x => Assert.Null(x));
        Assert.Null(manager.FindPrototype("a"));
    }

    private sealed class OrderedPrototype(string name, List<string> order) : EnbPrototypeClass
    {
        public override string? GetName() => name;
        public override int GetClassId() => 0;
        public override EnbRenderObjClass Create() => new TestRenderObjClass();
        public override void Destroy() => order.Add(name);
    }

    [Fact]
    public unsafe void UnusedTexturesLeaveTheTableAndUsedOnesStay()
    {
        var manager = Manager();
        var unused = manager.GetTexture("a.tga", 0, 0, false)!;
        var used = manager.GetTexture("b.tga", 0, 0, false)!;
        unused.ReleaseRef(); // the caller's reference: the table's alone is left (1)
        int freeBefore = manager.TextureTable.FreeHead;
        manager.FreeAssets();
        Assert.Equal(0, unused.RefCount);
        Assert.True(unused.Freed);
        Assert.Equal(2, used.RefCount);
        Assert.Equal([used], manager.Textures());
        // The removed entry heads the unused list, linked to the old head.
        int removed = manager.TextureTable.FreeHead;
        Assert.Equal("a.tga"u8, manager.TextureTable.Entries[removed].Key.Text);
        Assert.Equal(freeBefore, manager.TextureTable.Entries[removed].Next);
        // A new texture of the same name is a new object in the reused entry.
        var again = manager.GetTexture("a.tga", 0, 0, false)!;
        Assert.NotSame(unused, again);
    }

    [InstalledRetailFact]
    public void TheHsvKeyIsRemovedBeforeThePlainName()
    {
        var manager = Manager();
        var texture = manager.GetTexture("c.tga", 0, 0, false)!;
        texture.ReleaseRef();
        texture.HsvShift[0] = 0.5f;
        texture.HsvShift[1] = -0.25f;
        // Link the HSV key "#c.tga!H0.5S-0.25V0" (00B71F54) to the same texture, as an HSV variant entry.
        var key = EnbNext.RetailMath.EnbStringClass.LoweredCopy("#c.tga!h0.5s-0.25v0");
        foreach (int i in new[] { 7, 11, 17 }) key.Bytes[i] -= 0x20;
        var value = default(EnbNext.RetailMath.EnbManagedRef);
        value.TakeOver(texture);
        manager.TextureTable.Add(in key, value);
        key.Free();
        manager.ReleaseTextures([texture]);
        Assert.Equal(0, texture.RefCount);
        // The plain name stays (retail removes only the key it found), now pointing at the released texture.
        Assert.Equal([("c.tga", texture)], manager.NamedTextures());
    }

    [Fact]
    public void BatchesOf256AreTakenUntilNoneIsUnused()
    {
        var manager = Manager();
        var textures = Enumerable.Range(0, 300).Select(i => manager.GetTexture($"t{i}.tga", 0, 0, false)!).ToList();
        textures.ForEach(t => t.ReleaseRef());
        manager.ReleaseUnusedTextures();
        Assert.All(textures, t => Assert.Equal(0, t.RefCount));
        Assert.Empty(manager.Textures());
    }

    [InstalledRetailTheory]
    [InlineData(0.0, "0")]
    [InlineData(0.5, "0.5")]
    [InlineData(0.25, "0.25")]
    [InlineData(-0.1f, "-0.1")]
    [InlineData(1.0, "1")]
    [InlineData(123456.0, "123456")]
    [InlineData(1234567.0, "1.23457e+006")]
    [InlineData(0.0001, "0.0001")]
    [InlineData(0.00001, "1e-005")]
    [InlineData(0.333333343267, "0.333333")]
    public void TheCrtPercentG(double value, string expected) => Assert.Equal(expected, EnbTableTexts.G(value));

    [Fact]
    public void TheAnimationsAreReleasedAndTheMissingNamesStay()
    {
        var manager = Manager();
        var anim = new EnbHRawAnimClass();
        anim.AddRef();
        manager.HAnims.Animations.Buckets[3] = anim;
        manager.HAnims.AddMissing("gone.anim");
        manager.HAnims.FreeAll();
        Assert.Equal(1, anim.RefCount);
        Assert.All(manager.HAnims.Animations.Buckets, x => Assert.Null(x));
        Assert.True(manager.HAnims.IsMissing("gone.anim"));
    }

    [Fact]
    public unsafe void TheTreesAreFreedAndTheirEntriesJoinTheUnusedList()
    {
        var trees = new EnbHTreeManager();
        foreach (string name in new[] { "a", "e", "c" }) trees.Put(new EnbHTreeClass { Name = name });
        ref var names = ref trees.Names;
        Assert.Equal([-1, 1, -1, 2], new[] { names.Buckets[0], names.Buckets[1], names.Buckets[2], names.Buckets[3] });
        Assert.Equal((0, 3), (names.Entries[1].Next, names.FreeHead));
        trees.FreeAll();
        // Bucket 1's chain 1 -> 0 joins first (its tail 0 linked to the old head 3), then bucket 3's chain.
        Assert.Equal(2, names.FreeHead);
        Assert.Equal([3, 0, 1, -1], new[] { names.Entries[0].Next, names.Entries[1].Next, names.Entries[2].Next, names.Entries[3].Next });
        Assert.Equal([-1, -1, -1, -1], new[] { names.Buckets[0], names.Buckets[1], names.Buckets[2], names.Buckets[3] });
        Assert.Equal("e"u8, names.Entries[1].Key.Text);
        Assert.All(trees.Slots, s => Assert.Null(s));
        Assert.Equal(0, trees.Count);
    }

    [Fact]
    public void Font3DDataWithOneReferenceIsRemoved()
    {
        var manager = Manager();
        var alone = new Counted();
        var held = new Counted();
        held.AddRef();
        manager.Font3DDatas.AddTail(alone);
        manager.Font3DDatas.AddTail(held);
        manager.ReleaseUnusedFont3DDatas();
        Assert.Equal(1, alone.Destructs);
        Assert.Same(held, Assert.Single(manager.Font3DDatas.Items()));
        Assert.Equal(2, held.RefCount);
    }

    [Fact]
    public void TheHLodPrototypeReleasesItsObject()
    {
        var def = new EnbHLodDefinition();
        var prototype = new EnbHLodPrototype(def);
        prototype.Destroy();
        Assert.Null(def.Object20);
    }
}
