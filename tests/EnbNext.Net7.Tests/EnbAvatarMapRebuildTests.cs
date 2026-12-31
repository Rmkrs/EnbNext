using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The avatar map +0x1394 as retail's own hashtable (007569D0 sizing, 00759660 growth, Begin 007567B0 / Advance 00757680,
/// ClearNodes 00757700), AvatarData_CopyCtor 004BED80 and CreateAndCacheAvatar 0074C3B0 with its avatar object 0077B870 up to the 0053B7A0
/// call (EnbBridgeAvatarTests).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAvatarMapRebuildTests
{
    private static EnbClientAvatarData Data()
    {
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        return data;
    }

    private static EnbClientAvatarObject Avatar() => new(Data(), 0, 0, null);

    private static List<uint> Walk(EnbClientAvatarMap map)
    {
        var keys = new List<uint>();
        for (var n = map.Begin(); n is not null; n = map.Advance(n)) keys.Add(n.Key);
        return keys;
    }

    [Fact]
    public void TheConstructorSizesTheBucketsToTheLowerBoundOf0x64()
    {
        var map = new EnbClientAvatarMap();
        Assert.Equal(0xC1, map.BucketCount);
        Assert.Equal(0, map.Count);
        Assert.Null(map.Begin());
    }

    [Fact]
    public void TheWalkGoesBucketByBucketAndEachChainFromItsHead()
    {
        var map = new EnbClientAvatarMap();
        // 5 and 5 + 0xC1 share bucket 5; the later insert is its head. 2 is in an earlier bucket, 0xC0 the last.
        map.Set(5, null);
        map.Set(5 + 0xC1, null);
        map.Set(0xC0, null);
        map.Set(2, null);
        Assert.Equal([2u, 5 + 0xC1u, 5u, 0xC0u], Walk(map));
        Assert.Equal(4, map.Count);
    }

    [Fact]
    public void SettingAKeyAgainKeepsItsNodeAndReplacesTheObject()
    {
        var map = new EnbClientAvatarMap();
        var a = Avatar();
        var first = map.Set(4, null);
        var again = map.Set(4, a);
        Assert.Same(first, again);
        Assert.Same(a, first.Avatar);
        Assert.Equal(1, map.Count);
    }

    [Fact]
    public void TheMapGrowsToTheNextPrimeWhenTheCountPassesTheBucketCountAndRechainsFromEachHead()
    {
        var map = new EnbClientAvatarMap();
        for (uint k = 0; k < 0xC1; k++) map.Set(k, null);
        Assert.Equal(0xC1, map.BucketCount);
        // The 0xC2nd insert first resizes for count + 1 = 0xC2: the lower bound 0x185.
        map.Set(0x1000, null);
        Assert.Equal(0x185, map.BucketCount);
        Assert.Equal(0xC2, map.Count);
        var walk = Walk(map);
        Assert.Equal(0xC2, walk.Count);
        // Each key alone in its bucket below 0xC1, then 0x1000 in bucket 0x1000 % 0x185 = 0xCE.
        Assert.Equal(0u, walk[0]);
        Assert.Equal(0xC0u, walk[0xC0]);
        Assert.Equal(0x1000u, walk[0xC1]);
    }

    [Fact]
    public void ClearNodesEmptiesEveryBucketAndKeepsTheBucketCount()
    {
        var map = new EnbClientAvatarMap();
        for (uint k = 0; k < 0xC2; k++) map.Set(k, null);
        map.ClearNodes();
        Assert.Equal(0, map.Count);
        Assert.Equal(0x185, map.BucketCount);
        Assert.Null(map.Begin());
        Assert.Null(map.Find(3));
    }

    [Fact]
    public void CreateAndCacheAvatarOfAKeyAlreadyThereDoesNothing()
    {
        var map = new EnbClientAvatarMap();
        var a = Avatar();
        map.Set(11, a);
        map.CreateAndCacheAvatar(11, 11, new EnbClientAvatarData(), null);
        Assert.Same(a, map.Find(11)!.Avatar);
        Assert.Equal(1, map.Count);
    }

    [Fact]
    public void CreateAndCacheAvatarOfANewKeyBuildsTheAvatarObjectFromACopy()
    {
        var map = new EnbClientAvatarMap();
        var data = Data();
        data.Bytes[0x30] = 7;
        map.CreateAndCacheAvatar(0, 12, data, null);
        var avatar = map.Find(12)!.Avatar!;
        Assert.NotSame(data, avatar.AvatarData);
        Assert.Equal(7, avatar.AvatarData.Bytes[0x30]);
        Assert.Equal(1, map.Count);
    }

    [Fact]
    public void TheClientsOwnKeyGoesTo0053B7A0AfterTheSet()
    {
        var map = new EnbClientAvatarMap();
        var bridge = EnbBridgeAvatarTests.Bridge();
        EnbBridgeAvatarTests.WithNoModels(() => map.CreateAndCacheAvatar(12, 12, Data(), bridge));
        Assert.Equal("t_i_bridge", bridge.Name0C);
        Assert.NotNull(map.Find(12)!.Avatar);
    }

    [Fact]
    public void TheCopyTakesTheDataButNotTheVtablesOrThePaddingAndSharesTheName()
    {
        var source = new EnbClientAvatarData { Text = [(byte)'a', (byte)'b'] };
        for (int i = 0; i < 0xFC; i++) source.Bytes[i] = (byte)(i + 1);
        var copy = EnbClientAvatarData.Copy(source);
        for (int i = 0; i < 0xFC; i++)
        {
            bool skipped = i < 8 || i is 0xE or 0xF or 0x2E or 0x2F;
            Assert.Equal(skipped ? (byte)0 : (byte)(i + 1), copy.Bytes[i]);
        }
        Assert.Same(source.Text, copy.Text);
        copy.Release();
        Assert.Null(copy.Text);
        Assert.NotNull(source.Text);
    }

    [Fact]
    public void AnEmptyNameCopiesAsTheEmptyString()
    {
        var copy = EnbClientAvatarData.Copy(new EnbClientAvatarData { Text = [] });
        Assert.Null(copy.Text);
    }

    // The rebuild saves keys in walk order: the first CreateAndCacheAvatar is the first walked key.
    [Fact]
    public void TheRebuildRecreatesInWalkOrderAfterTheMapIsCleared()
    {
        var map = new EnbClientAvatarMap();
        var a = Avatar();
        var b = Avatar();
        a.AvatarData.Bytes[0x30] = 1;
        b.AvatarData.Bytes[0x30] = 2;
        a.AddRef();
        b.AddRef();
        map.Set(9, a);
        map.Set(9 + 0xC1, b);
        // The walk takes 9 + 0xC1 (the bucket's head) first; as the client's key it goes to the bridge (0053B7A0).
        var bridge = EnbBridgeAvatarTests.Bridge();
        EnbBridgeAvatarTests.WithNoModels(() => map.Rebuild(9 + 0xC1, bridge));
        Assert.Equal("t_i_bridge", bridge.Name0C);
        Assert.Equal(2, map.Count);
        Assert.Equal(2, map.Find(9 + 0xC1)!.Avatar!.AvatarData.Bytes[0x30]);
        Assert.Equal(1, map.Find(9)!.Avatar!.AvatarData.Bytes[0x30]);
        Assert.Equal(1, a.RefCount);
        Assert.Equal(1, b.RefCount);
        map.Rebuild(0, null);
        Assert.Equal(2, map.Count);
    }
}
