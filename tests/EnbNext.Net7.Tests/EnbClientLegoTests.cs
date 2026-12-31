using EnbNext.Assets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The parts of a ship, from the packets 0x1B (its "Legos") and 0xB4 to the model.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbClientLegoTests : EnbEffectPacketTestBase, IDisposable
{
    private const int LegosId = 1254, ScaleId = 1255, Part0 = 1257, Part1 = 1262;
    private readonly (Action<uint, uint, int>?, Action<uint, uint, int>?, Action<uint, uint, int>?) _saved = (EnbLegoNode.ReportFailIfTriggered, EnbLegoNode.ReportAssertionFailure, EnbClientGameObject.ReportAssertionFailure);

    private readonly IDisposable _jets;

    public EnbClientLegoTests()
    {
        EnbClientGameObject.ReportAssertionFailure = EnbLegoNode.ReportAssertionFailure = EnbRetailReport.ReportAssertionFailure;        // other tests leave null there
        EnbReadFiles.Legos = EnbRetailIniDocument.Parse("[BASE-3]\nRadius=10\n[BASE-3/Mount00]\nBoneName=MOUNT\nBoneIndex=1\n[BASE-3/Mount01]\nBoneName=WING\nBoneIndex=2\n");
        _jets = EnbTestJets.Make();
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse("[BASE-20]\nNULLOBJECT=1\n[BASE-21]\nNULLOBJECT=1\n" + EnbTestJets.Sections);
    }

    void IDisposable.Dispose()
    {
        _jets.Dispose();        // what the base put there, and then what was there before it
        Dispose();
        (EnbLegoNode.ReportFailIfTriggered, EnbLegoNode.ReportAssertionFailure, EnbClientGameObject.ReportAssertionFailure) = _saved;
        EnbLegoDefinition.Registry.Clear();
    }

    private static EnbHLodClass Model()
    {
        var model = new EnbMeshModelClass { Name = "SHIP.HULL", VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2], Positions = [new(-1f, -1f, 0f), new(1f, 0f, 0f), new(0f, 1f, 1f)] };
        model.CurrentMaterial.UVSetIndex[0] = -1;
        var mesh = new EnbMeshClass { Model = model };
        var hlod = new EnbHLodClass("SHIP", [mesh], 1);
        mesh.ReleaseRef();
        var root = new EnbTestPivot { Name = "ROOTTRANSFORM", Transform = EnbMatrix3D.Identity };
        hlod.HTree!.SetPivots([root, .. new[] { "MOUNT", "WING" }.Select((name, i) => new EnbTestPivot { Name = name, Index = i + 1, Parent = root, Transform = EnbMatrix3D.Identity })]);
        return hlod;
    }

    private void Tell(uint id, params (int Property, object Value)[] values)
    {
        byte[] data = EnbAuxDataTestData.Of(values);
        Run(0x1B, new EnbPacketTestFrame().Int((int)id).Short((short)data.Length).Byte(data));
    }

    private static string Parts(EnbClientGameObject obj)
    {
        List<string> parts = [];
        foreach (var (name, entry) in ((EnbLegoNode)obj.AttachmentController!).Children.Entries()) parts.Add($"{name}:{entry.Child!.BaseId}");
        return string.Join(' ', parts.Order());
    }

    // Whether what a ship shows was made anew (006FCB70) since the last look: it takes the bounds anew.
    private static bool Anew(EnbClientGameObject obj)
    {
        bool anew = obj.BoundingSphere.Radius != -1f;
        obj.BoundingSphere.Radius = -1f;
        return anew;
    }

    [Fact]
    public void TheDataOfTheShipHangPartsOnItsModel()
    {
        var model = Model();
        model.AddRef();
        var ship = Add(5, model);
        ship.Process();
        Assert.Equal("", Parts(ship));

        Tell(5, (ScaleId, 2f), (Part0 + 1, "MOUNT"), (Part0 + 2, 1), (Part0 + 3, 20), (Part1 + 1, "WING"), (Part1 + 2, 1), (Part1 + 3, 21));
        ship.Process();
        Assert.Equal("MOUNT:20 WING:21", Parts(ship));
        Assert.Equal((1, 1), (model.GetNumSubObjectsOnBone(1), model.GetNumSubObjectsOnBone(2)));
        ship.NormalizeAuxData();

        // Nothing changed: nothing is made, and it costs the heap of the program nothing.
        var before = ((EnbLegoNode)ship.AttachmentController!).Children.Find("MOUNT")!.Child;
        for (int i = 0; i < 300; i++) ship.Process();
        long managed = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) ship.Process();
        Assert.Equal(managed, GC.GetAllocatedBytesForCurrentThread());
        Assert.Same(before, ((EnbLegoNode)ship.AttachmentController).Children.Find("MOUNT")!.Child);

        // Only the size changes: the parts are not looked at.
        Anew(ship);
        Tell(5, (ScaleId, 3f));
        ship.Process();
        ship.NormalizeAuxData();
        Assert.False(Anew(ship));

        // The name of the bone changes: the part goes from where it was, and there is no such bone.
        Tell(5, (Part1 + 1, "GONE"));
        ship.Process();
        Assert.True(Anew(ship));
        ship.NormalizeAuxData();
        Assert.Equal("GONE:21 MOUNT:20", Parts(ship));
        Assert.Equal((1, 0), (model.GetNumSubObjectsOnBone(1), model.GetNumSubObjectsOnBone(2)));

        // Another picture for a part: as in retail only the part has it, the model keeps the one it had (0072CE40 only takes the bone anew).
        Tell(5, (Part0 + 3, 21));
        ship.Process();
        Assert.Equal("GONE:21 MOUNT:21", Parts(ship));
        Assert.Equal(1, model.GetNumSubObjectsOnBone(1));
        Assert.DoesNotContain(Lines, line => line != 0x704);       // the client of the test has no pictures for damage, which each frame says
        Assert.Equal(1, Client.RemoveGameObject(5) is { } gone ? End(gone) : 0);
        Assert.Equal(1, model.RefCount);
        model.ReleaseRef();

        static int End(EnbClientGameObject obj)
        {
            obj.Destroy();
            return 1;
        }
    }

    private void Give(int id, params (string Name, int Asset)[] parts)
    {
        var frame = new EnbPacketTestFrame().Net(id, parts.Length);
        foreach (var (name, asset) in parts) frame.Text(name).Net(asset);
        Run(0xB4, frame);
    }

    [Fact]
    public void ThePartsOfThePacketTakeThePlaceOfThoseBefore()
    {
        var model = Model();
        model.AddRef();
        var ship = Add(5, model);
        var other = Add(6, Model());
        Anew(ship);
        Anew(other);
        Give(5, ("MOUNT", 20), ("WING", 21), ("WING/TIP", 20));
        Assert.Equal(("MOUNT:20 WING:21", true), (Parts(ship), Anew(ship)));
        Assert.Equal((1, 1), (model.GetNumSubObjectsOnBone(1), model.GetNumSubObjectsOnBone(2)));
        Assert.Equal(["MOUNT", "WING", "WING/TIP"], ship.PartChains0B8!.AsSpan().ToArray().Select(c => string.Join('/', c.AsSpan().ToArray())));
        var wing = ((EnbLegoNode)ship.AttachmentController!).Children.Find("WING")!.Child!;
        Assert.Equal((20, 1), (wing.Children.Find("TIP")!.Child!.BaseId, wing.Value50));

        // The last one goes first: the tip is still on its wing then.
        wing.AddRef();
        Give(5, ("WING", 20), ("MOUNT", -1));
        Assert.Null(wing.Children.Find("TIP"));
        wing.Release();
        Assert.Equal(("WING:20", true, 0), (Parts(ship), Anew(ship), wing.RefCount));
        Assert.Equal((0, 1, 2), (model.GetNumSubObjectsOnBone(1), model.GetNumSubObjectsOnBone(2), ship.PartChains0B8.Count));
        Assert.Equal(0, ((EnbLegoNode)ship.AttachmentController).Orphans.Count);

        Give(5);
        Assert.Equal(("", true, 0), (Parts(ship), Anew(ship), ship.PartChains0B8.Count));
        Give(77, ("MOUNT", 20));        // nobody has the number
        Assert.Equal((false, false), (Anew(ship), Anew(other)));
        Assert.Empty(Lines);

        ship.Client = null;
        EnbHeapVector<Engine.Packets.EnbSubPart> none = default;
        ship.SetParts(&none);
        Assert.Equal([0x8EC], Lines);
        ship.Client = Client;
        model.ReleaseRef();
    }

    [Fact]
    public void AMapThatHoldsNothingHasNoBuckets()
    {
        _ = new EnbLegoHashMap<string>();
        long before = GC.GetAllocatedBytesForCurrentThread();
        var map = new EnbLegoHashMap<string>();
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 1, 100);
        Assert.Equal((193, 0, 0, false), (map.BucketCount, map.Count, map.EraseKey("A"), map.Remove("A")));
        Assert.True(map.Find("A") == null && map.Find("A"u8) == null);
        foreach (var _ in map.Entries()) Assert.Fail("nothing is there");
        map.Clear(null);
        map.Set("A", "1");
        Assert.Equal((193, 1, "1"), (map.BucketCount, map.Count, map.Find("A"u8)));
        Assert.True(map.Remove("A"));
        Assert.Null(map.Find("A"));
    }
}
