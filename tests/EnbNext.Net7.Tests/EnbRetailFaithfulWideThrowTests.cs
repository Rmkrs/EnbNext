using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The two Engine throws ported as retail behaves. 0070E7D0 / 0070E6B0 read +0x7C and the holder's render object
/// without a test (the fault is retail's own); the live client's Server Parameters fields before the first 0x0042 packet
/// (and past a short one) hold the ClientBaseCtor 00726100 values (00737F00: sclient +0x10D4..+0x1114 = packet
/// +0xC..+0x4C), +0x136C 0 (no writer).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbRetailFaithfulWideThrowTests : IDisposable
{
    private readonly EnbReadFiles _read = new();

    public void Dispose() => _read.Dispose();

    private sealed class Recorder : EnbRenderObjClass
    {
        public readonly List<string> Calls = [];
        public override EnbRenderObjClass Clone() => new Recorder();
        public override int GetClassId() => 0x7F;
        public override void CaptureBone(int index) => Calls.Add("capture " + index);
        public override void ReleaseBone(int index) => Calls.Add("release " + index);
    }

    private sealed class Client : IEnbGameObjectClient
    {
        public IEnbMainViewSClient? GetSClient() => null;
        public EnbEffectBase? FindLiveEffectById(uint id) => null;
        public uint Id112C => 0;
        public readonly Dictionary<uint, EnbClientGameObject> Objects = new();
        public uint Time10BC => 0;
        public float ZMin10D4 => 0;
        public float ZMax10D8 => 0;
        public float XMin10DC => 0;
        public float YMin10E0 => 0;
        public float XMax10E4 => 0;
        public float YMax10E8 => 0;
        public EnbClientGameObject? FindObject(uint id) => Objects.GetValueOrDefault(id);
        public void RemoveGameObjectAndNotify(uint id) => Objects.Remove(id);
    }

    private static (Client, EnbClientGameObject, EnbClientGameObjectType1C) Mounted()
    {
        var client = new Client();
        EnbReadFiles.Mounts = EnbRetailIniDocument.Parse("[BASE-1]\nMount0=9\n");
        var parent = new EnbClientGameObject { ObjectId = 7, Client = client };
        parent.LoadMountTable(1);
        client.Objects[7] = parent;
        EnbReadFiles.Mounts = EnbRetailIniDocument.Parse("");
        var child = new EnbClientGameObjectType1C { ObjectId = 8, ObjectType = 0x1C, Client = client };
        child.LoadMountTable(2);
        client.Objects[8] = child;
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
        using (EnbTestJets.Make()) parent.SetRenderObj(new Recorder(), parent.BaseId, 1f);
        parent.Mount(child, 0, 0);
        return (client, parent, child);
    }

    [Fact]
    public void TheUnmountReadsTheClientWithoutATest()
    {
        var (_, parent, child) = Mounted();
        child.Client = null;
        Assert.Throws<NullReferenceException>(() => child.OnUnmounted(parent, 0, 0));
    }

    [Fact]
    public void TheUnmountCallsThroughTheHoldersRenderObjectWithoutATest()
    {
        var (client, parent, child) = Mounted();
        client.Objects[7] = new EnbClientGameObject { ObjectId = 7, Client = client };
        Assert.Throws<NullReferenceException>(() => child.OnUnmounted(parent, 0, 0));
        // A holder no longer in the list: nothing is called (the find gives null), the fields still clear.
        var (client2, parent2, child2) = Mounted();
        client2.Objects.Remove(7);
        child2.OnUnmounted(parent2, 0, 0);
        Assert.Equal(0u, child2.HolderId);
        Assert.Equal(-1, child2.HolderSlot);
    }

}
