namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbW3DAssetManagerTests
{
    [Fact]
    public void HashIsUpperCaseCrc32()
    {
        Assert.Equal(EnbW3DAssetManager.HashName("ABC"), EnbW3DAssetManager.HashName("abc"));
        Assert.Equal(0xA3830348u, EnbW3DAssetManager.HashName("ABC"));
        // Table entry 1 (00BCAB9C[1]) computed with the polynomial is 0x77073096.
        uint value = 1;
        for (int bit = 0; bit < 8; bit++) value = (value & 1) != 0 ? 0xEDB88320 ^ (value >> 1) : value >> 1;
        Assert.Equal(0x77073096u, value);
    }

    [Fact]
    public void AddedPrototypeSitsInItsBucketAndKeepsOrder()
    {
        var manager = new EnbW3DAssetManager();
        var first = new TestPrototypeClass("BOX01");
        var second = new TestPrototypeClass("SHIP01");
        manager.AddPrototype(first);
        manager.AddPrototype(second);
        Assert.Same(first, manager.Buckets[EnbW3DAssetManager.HashName("BOX01") & 0xFFF]);
        Assert.Equal([first, second], manager.Prototypes.Items());
        Assert.Same(first, manager.FindPrototype("box01"));
    }

    [Fact]
    public void SameBucketChainsNewestFirst()
    {
        var seen = new Dictionary<uint, string>();
        string a = "", b = "";
        for (int i = 0; ; i++)
        {
            string name = "N" + i;
            uint bucket = EnbW3DAssetManager.HashName(name) & 0xFFF;
            if (seen.TryGetValue(bucket, out var other)) { a = other; b = name; break; }
            seen[bucket] = name;
        }
        var manager = new EnbW3DAssetManager();
        var older = new TestPrototypeClass(a);
        var newer = new TestPrototypeClass(b);
        manager.AddPrototype(older);
        manager.AddPrototype(newer);
        Assert.Same(newer, manager.Buckets[EnbW3DAssetManager.HashName(a) & 0xFFF]);
        Assert.Same(older, newer.NextInBucket);
        Assert.Same(older, manager.FindPrototype(a.ToLowerInvariant()));
        Assert.Same(newer, manager.FindPrototype(b));
    }

    [Fact]
    public void CreateRenderObjUsesTheNullPrototypeAndMissesReturnNull()
    {
        var manager = new EnbW3DAssetManager();
        var box = new TestPrototypeClass("BOX01");
        manager.AddPrototype(box);
        Assert.Equal("NULL", Assert.IsType<EnbNullRenderObjClass>(manager.CreateRenderObj("null")).GetName());
        Assert.Equal(0x30, ((EnbNullPrototype)EnbW3DAssetManager.NullPrototype).Bytes.Length);
        manager.RemovePrototype("NULL");             // it is in no table
        Assert.NotNull(manager.CreateRenderObj("NULL"));
        Assert.Null(manager.CreateRenderObj("MISSING"));
        Assert.Equal(0, box.Creates);
        Assert.NotNull(manager.CreateRenderObj("Box01"));
        Assert.Equal(1, box.Creates);
    }
}
