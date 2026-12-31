using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The bridge interface mesh load 005B8850 with its lists (005B8260) and VectorClass resizes 005BAD70 /
/// 005BAFA0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbBridgeMeshLoadTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly List<int> _lines = [];

    public EnbBridgeMeshLoadTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
    }

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbW3DAssetManager.Instance = _savedAssets;
    }

    private sealed class Model : EnbRenderObjClass
    {
        public int Removed;
        public override void RemoveFromScene() => Removed++;
        public override EnbRenderObjClass Clone() => new Model();
        public override int GetClassId() => 0;
    }

    private sealed class Item(EnbBridgeInterfaceMesh mesh) : EnbBridgeMeshItem(mesh)
    {
        public EnbBridgeMeshMemberNode Node => Node04;
        public int Deleted;
        public override void ScalarDeletingDestructor()
        {
            Deleted++;
            base.ScalarDeletingDestructor();
        }
    }

    [Fact]
    public void ALoadTakesTheModelAndBuildsOneLinkedListPerEntry()
    {
        var model = new Model();
        var assets = new EnbBridgeAvatarTests.Assets(_ => model);
        EnbW3DAssetManager.Instance = assets;
        var mesh = new EnbBridgeInterfaceMesh(null, 0);
        mesh.Load("t_i_bridge", 2);
        Assert.Same(model, mesh.Model1C);
        Assert.NotNull(mesh.HAnimCombo2C);
        Assert.Equal(2, mesh.Count6C);
        Assert.Equal(2, mesh.Entries4C.VectorMax);
        Assert.Equal(1, mesh.Entries4C.IsAllocated);
        Assert.Equal(2, mesh.Flags5C.Vector!.Length);
        for (int i = 0; i < 2; i++)
        {
            var list = mesh.Entries4C.Vector![i]!;
            Assert.Same(list.Tail, list.Head.Next);
            Assert.Same(list.Head, list.Tail.Prev);
            Assert.Null(list.Tail.Next);
        }
        Assert.Empty(_lines);
    }

    [Fact]
    public void NoModelReportsAt0x65()
    {
        EnbW3DAssetManager.Instance = new EnbBridgeAvatarTests.Assets(_ => null);
        var mesh = new EnbBridgeInterfaceMesh(null, 0);
        mesh.Load("x", 1);
        Assert.Null(mesh.Model1C);
        Assert.Null(mesh.HAnimCombo2C);
        Assert.Equal(0, mesh.Count6C);
        Assert.Equal([0x65], _lines);
    }

    [Fact]
    public void AReloadTearsTheOldModelEntriesAndMembersDown()
    {
        var model = new Model();
        model.AddRef();
        EnbW3DAssetManager.Instance = new EnbBridgeAvatarTests.Assets(_ => model);
        var mesh = new EnbBridgeInterfaceMesh(null, 0);
        mesh.Load("a", 1);
        var entry = mesh.Entries4C.Vector![0]!;
        var item = new Item(mesh);
        EnbIniListNode.LinkAfter(entry.Head, item.Node);
        var own = new Item(mesh);
        EnbIniListNode.LinkAfter(mesh.List30.Head, own.Node);
        mesh.Flags5C.Vector![0] = 7;
        mesh.Field70 = 3;
        mesh.Load(null, 1);
        Assert.Equal(1, model.Removed);
        Assert.Equal(1, model.RefCount);
        Assert.Null(mesh.Model1C);
        Assert.Null(mesh.HAnimCombo2C);
        Assert.Equal(1, item.Deleted);
        Assert.Equal(1, own.Deleted);
        Assert.Null(mesh.Entries4C.Vector[0]);
        Assert.Equal(0, mesh.Flags5C.Vector[0]);
        Assert.Equal(0, mesh.Count6C);
        Assert.Equal(0, mesh.Field70);
        // 005B8260 leaves the sentinels linked: the tail's next and the head's previous are 0.
        Assert.Same(entry.Tail, entry.Head.Next);
        Assert.Same(entry.Head, entry.Tail.Prev);
    }

    [Fact]
    public void AResizeCopiesTheSmallerCountAndMarksTheArrayAllocated()
    {
        var vector = new EnbBridgeVector<int>();
        vector.Resize(3, null);
        vector.Vector![0] = 1;
        vector.Vector[1] = 2;
        vector.Vector[2] = 3;
        vector.Resize(2, null);
        Assert.Equal([1, 2], vector.Vector);
        var given = new int[4];
        vector.Resize(4, given);
        Assert.Same(given, vector.Vector);
        Assert.Equal(0, vector.IsAllocated);
        Assert.Equal([1, 2, 0, 0], given);
        // Size 0: vt+0xC Clear (005BAE50): the given array is not the vector's own, so it stays.
        Assert.True(vector.Resize(0, null));
        Assert.Equal((0, (byte)0), (vector.VectorMax, vector.IsAllocated));
        Assert.NotNull(vector.Vector);
    }
}
