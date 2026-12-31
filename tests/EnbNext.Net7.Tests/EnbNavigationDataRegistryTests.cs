using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The shared-data registry 00BE86E0 and the navigation data (0079F070, 0079DB50, 0079D390, 007BA8B0,
/// 007BA940; decompiles).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbNavigationDataRegistryTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    [Fact]
    public void AnObjectHasNoDataUntilItIsCreatedAndThenAlwaysTheSame()
    {
        var obj = new EnbClientGameObject { ObjectId = 7 };
        Assert.True(EnbNavigationData.FindOrCreate(obj.Address, false) == null);
        var data = EnbNavigationData.FindOrCreate(obj.Address, true);
        Assert.True(data != null);
        Assert.Equal(obj.Address, data->Vt->GetClientObject(data));
        Assert.Equal(0f, data->Signature);
        Assert.Equal(0, data->ByteC);
        Assert.Equal(-1, data->Value10);
        Assert.Equal(0, data->Byte14);
        EnbNavigationData.ApplyPacket(data, 2500f, 1, 3, 1);
        Assert.True(EnbNavigationData.FindOrCreate(obj.Address, true) == data);
        Assert.True(EnbNavigationData.FindOrCreate(obj.Address, false) == data);
        Assert.Equal((2500f, 1, 3, 1), (data->Signature, data->ByteC, data->Value10, data->Byte14));
        Assert.True(EnbNavigationData.Delete(obj.Address));
        Assert.False(EnbNavigationData.Delete(obj.Address));
        Assert.True(EnbNavigationData.FindOrCreate(obj.Address, false) == null);
    }

    [Fact]
    public void TwoObjectsOfOneIdHaveTheirOwnData()
    {
        // Retail's key is the object, not its id: ClientAddGameObject 007274D0 takes a second object of an id.
        var a = new EnbClientGameObject { ObjectId = 9 };
        var b = new EnbClientGameObject { ObjectId = 9 };
        var first = EnbNavigationData.FindOrCreate(a.Address, true);
        Assert.True(EnbNavigationData.FindOrCreate(b.Address, false) == null);
        var second = EnbNavigationData.FindOrCreate(b.Address, true);
        Assert.True(first != second);
        a.Destroy();
        Assert.True(EnbNavigationData.FindOrCreate(a.Address, false) == null);
        Assert.True(EnbNavigationData.FindOrCreate(b.Address, false) == second);
        b.Destroy();
        Assert.True(EnbNavigationData.FindOrCreate(b.Address, false) == null);
    }

    [Fact]
    public void TheValueMapGrowsKeepsEveryNodeAndLeavesTheRegistryWhenItIsEmpty()
    {
        int types = EnbSharedDataRegistry.Instance.Count;
        const uint first = 0x70000000;
        var made = new nint[400];
        for (uint i = 0; i < made.Length; i++) made[i] = (nint)EnbNavigationData.FindOrCreate(first + i, true);
        var values = EnbSharedDataRegistry.Instance.FindValues(EnbNavigationData.TypeName);
        Assert.Equal(types + 1, EnbSharedDataRegistry.Instance.Count);
        Assert.Equal(400, values->Count);
        // 193 buckets (the first prime not below 100), then 389 for the 194th node, then 769 for the 390th.
        Assert.Equal(769u, values->BucketCount);
        for (uint i = 0; i < made.Length; i++) Assert.Equal(made[i], (nint)EnbNavigationData.FindOrCreate(first + i, false));
        for (uint i = 0; i < made.Length; i++) Assert.True(EnbNavigationData.Delete(first + i));
        Assert.True(EnbSharedDataRegistry.Instance.FindValues(EnbNavigationData.TypeName) == null);
        Assert.Equal(types, EnbSharedDataRegistry.Instance.Count);
    }

    [Fact]
    public void ANodeBehindTheHeadOfItsBucketIsErasedAndTheOthersStay()
    {
        var map = EnbUInt32PointerMap.Construct(EnbRetailHeap.AllocateMemory<EnbUInt32PointerMap>());
        Assert.Equal(193u, map->BucketCount);
        foreach (uint key in (uint[])[5, 5 + 193, 5 + 386]) map->Insert(key, (void*)key);
        // The newest is the head; an insert of a key that is there keeps its value.
        Assert.Equal(5u + 386, map->Begin[5]->Key);
        Assert.Equal((nint)5, (nint)map->Insert(5, null)->Value);
        Assert.Equal(1, map->Erase(5 + 193));
        Assert.Equal(1, map->Erase(5 + 386));
        Assert.Equal(0, map->Erase(5 + 386));
        Assert.Equal(1, map->Count);
        Assert.Equal((nint)5, (nint)map->Find(5)->Value);
        map->Destruct();
        EnbRetailHeap.FreeMemory(map);
    }

    [Fact]
    public void AGrowingValueMapKeepsAChainOfTwo()
    {
        var map = EnbUInt32PointerMap.Construct(EnbRetailHeap.AllocateMemory<EnbUInt32PointerMap>());
        // The two keys share bucket 5 of 193 and of 389.
        const uint near = 5, far = 5 + 193 * 389;
        map->Insert(near, (void*)near);
        map->Insert(far, (void*)far);
        for (uint i = 0; i < 191; i++) map->Insert(1200 + i, null);
        Assert.Equal((193u, 193), (map->BucketCount, map->Count));
        // 1356 is in that bucket of 193 too, not in that of 389.
        Assert.Equal((1356u, far, near), (map->Begin[5]->Key, map->Begin[5]->Next->Key, map->Begin[5]->Next->Next->Key));
        map->Insert(1391, null);
        Assert.Equal((389u, 194), (map->BucketCount, map->Count));
        // Moved from the head on, so the older one is the head now.
        Assert.Equal(near, map->Begin[5]->Key);
        Assert.Equal(far, map->Begin[5]->Next->Key);
        Assert.True(map->Begin[5]->Next->Next == null);
        Assert.Equal((nint)far, (nint)map->Find(far)->Value);
        map->Destruct();
        EnbRetailHeap.FreeMemory(map);
    }

    [Fact]
    public void AGrowingRegistryKeepsEveryTypeName()
    {
        // More names than its 193 buckets; of 250 names in 389 buckets many share one.
        int types = EnbSharedDataRegistry.Instance.Count;
        const int names = 250, length = 8;
        var text = (byte*)EnbRetailHeap.AllocateMemory((uint)(names * length));
        ReadOnlySpan<byte> Name(int i) => new(text + i * length, length);
        for (int i = 0; i < names; i++)
            for (int k = 0; k < length; k++) text[i * length + k] = (byte)('a' + ((i >> k) & 1) + 2 * k);
        for (int i = 0; i < names; i++) EnbSharedDataRegistry.Bind(Name(i), 1, (void*)(i + 1));
        Assert.Equal(types + names, EnbSharedDataRegistry.Instance.Count);
        for (int i = 0; i < names; i++)
        {
            Assert.True(EnbSharedDataRegistry.TryGet(Name(i), 1, out var data));
            Assert.Equal(i + 1, (nint)data);
        }
        for (int i = 0; i < names; i++) EnbSharedDataRegistry.Unbind(Name(i), 1);
        Assert.Equal(types, EnbSharedDataRegistry.Instance.Count);
        EnbRetailHeap.FreeMemory(text);
    }

    [Fact]
    public void ANullObjectIsReportedAndItsDataIsStillMade()
    {
        var lines = new List<int>();
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => lines.Add(line);
        var data = EnbNavigationData.FindOrCreate(0, true);
        Assert.True(data != null);
        Assert.Equal(0u, data->ClientObject);
        Assert.Equal([0x2A], lines);
        Assert.True(EnbNavigationData.Delete(0));
    }

    [Fact]
    public void APacketRoundAllocatesNothingOnTheGcHeap()
    {
        var obj = new EnbClientGameObject { ObjectId = 11 };
        void Round()
        {
            var data = EnbNavigationData.FindOrCreate(obj.Address, true);
            EnbNavigationData.ApplyPacket(data, 1f, 0, 2, 0);
            EnbNavigationData.Delete(obj.Address);
        }
        Round();
        EnbAllocations.None(1000, () => Round());
    }
}
