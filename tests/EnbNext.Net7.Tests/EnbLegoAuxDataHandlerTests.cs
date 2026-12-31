using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The Legos AuxData handler 00732650 / 00732790 / 00732880 with the creation helpers 00729770 / 007294D0 /
/// 00729E00 and the chain parse 00843970 / 004FC2F0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbLegoAuxDataHandlerTests : IDisposable
{
    private readonly EnbReadFiles _read = new();

    public void Dispose() => _read.Dispose();

    private sealed class Client : IEnbGameObjectClient, IEnbBaseAssetClient
    {
        public EnbClientGameObject? FindObject(uint id) => null;
        public void RemoveGameObjectAndNotify(uint id) { }
        public IEnbMainViewSClient? GetSClient() => null;
        public EnbEffectBase? FindLiveEffectById(uint id) => null;
        public uint Id112C => 0;
        public uint Time10BC => 0;
        public float ZMin10D4 => 0f;
        public float ZMax10D8 => 0f;
        public float XMin10DC => 0f;
        public float YMin10E0 => 0f;
        public float XMax10E4 => 0f;
        public float YMax10E8 => 0f;
        public EnbRenderStateListStore? Definitions => null;
        public bool OverbrightOnCreate => false;
    }

    private static void Set(EnbAuxDataValue<int>* value, uint state, int to) => (value->Property.State, value->Value) = (state, to);

    private static void Set(EnbAuxDataString* value, uint state, ReadOnlySpan<byte> to)
    {
        value->Property.State = state;
        EnbRuntimeHeap.Free(value->Value);
        fixed (byte* text = to) value->Value = EnbRuntimeHeap.StrDup(text);
    }

    private static EnbHLodClass Ship()
    {
        var model = new EnbMeshModelClass { Name = "SHIP.HULL", VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2], Positions = [new(-1f, -1f, 0f), new(1f, 0f, 0f), new(0f, 1f, 1f)] };
        model.CurrentMaterial.UVSetIndex[0] = -1;
        var mesh = new EnbMeshClass { Model = model };
        var hlod = new EnbHLodClass("SHIP", [mesh], 1);
        mesh.ReleaseRef();
        var root = EnbTestPivot.Of(hlod.HTree, 0);
        hlod.HTree!.SetPivots([root, new EnbTestPivot { Name = "MOUNT", Index = 1, Parent = root, Transform = EnbMatrix3D.Identity }]);
        return hlod;
    }

    [Fact]
    public void ChainTextSplitsAtTheSeparatorAsRetailDoes()
    {
        var chain = new EnbStdVector<string>();
        chain.PushBack("OLD");
        EnbLegoFactory.ParseChain(chain, "");
        Assert.Empty(chain.AsSpan().ToArray());
        EnbLegoFactory.ParseChain(chain, "MOUNT");
        Assert.Equal(["MOUNT"], chain.AsSpan().ToArray());
        EnbLegoFactory.ParseChain(chain, "A/B");
        Assert.Equal(["A", "B"], chain.AsSpan().ToArray());
        EnbLegoFactory.ParseChain(chain, "A//B/");
        Assert.Equal(["A", "", "B"], chain.AsSpan().ToArray());
        EnbLegoFactory.ParseChain(chain, "/A");
        Assert.Equal(["", "A"], chain.AsSpan().ToArray());
    }

    [Fact]
    public void AnAttachmentsChangeAddsTheChildrenRetailAdds()
    {
        var reports = new List<(uint, uint, int)>();
        EnbLegoNode.ReportFailIfTriggered = (a, b, c) => reports.Add((a, b, c));
        EnbLegoNode.ReportAssertionFailure = (a, b, c) => reports.Add((a, b, c));
        EnbLegoDefinition.Registry.Clear();
        EnbReadFiles.Legos = EnbRetailIniDocument.Parse("[BASE-7]\nRadius=10\n[BASE-7/Mount00]\nBoneName=MOUNT\nBoneIndex=1\n");
        var jets = EnbTestJets.Make();
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse("[BASE-20]\nNULLOBJECT=1\n[BASE-21]\nNULLOBJECT=1\n" + EnbTestJets.Sections);
        try
        {
            var go = EnbClientGameObject.Create(new Client(), 0, 5);
            var legos = &((EnbShipAuxData*)go.AuxDataTree)->Legos;
            legos->Object.Property.State = legos->Attachments.Property.State = 2;
            var controller = (EnbLegoAttachmentController)go.AttachmentController!;
            Assert.True(controller.Legos == legos);
            Assert.Equal(18, controller.LegoChains.Count);
            var ship = Ship();
            go.SetRenderObj(ship, 7, 1f);
            // What a ship shows is made anew (006FCB70) after each change of the parts: it takes the bounds anew.
            bool Anew()
            {
                bool anew = go.BoundingSphere.Radius != -1f;
                go.BoundingSphere.Radius = -1f;
                return anew;
            }

            Anew();

            var e = (EnbAttachmentAuxData*)legos->Attachments.Begin[0];
            e->Object.Property.State = 2;
            Set(&e->BoneName, 2, "MOUNT"u8);
            Set(&e->Data, 2, "x"u8);
            Set(&e->Type, 0, 1);
            Set(&e->Assets, 0, 20);
            controller.Update();
            Assert.Equal(["MOUNT"], controller.LegoChains[0].AsSpan().ToArray());
            var entry = controller.Children.Find("MOUNT")!;
            var child = entry.Child!;
            Assert.Equal(["MOUNT"], child.GetPath().AsSpan().ToArray());
            Assert.Equal(1, child.Value50);
            Assert.Equal(20, child.BaseId);
            Assert.Equal(1, entry.Part!.BoneIndex);
            Assert.Equal(1, ship.GetNumSubObjectsOnBone(1));
            Assert.Equal(1, child.RefCount);
            Assert.True(Anew());

            // The asset alone changes: the same child takes the new render object.
            e->BoneName.Property.State = e->Data.Property.State = 1;
            Set(&e->Assets, 2, 21);
            controller.Update();
            Assert.Same(child, controller.Children.Find("MOUNT")!.Child);
            Assert.Equal(21, child.BaseId);
            Assert.True(Anew());
            Assert.Equal(1, ship.GetNumSubObjectsOnBone(1));

            // An asset that makes nothing: the child is removed.
            e->Assets.Value = -5;
            controller.Update();
            Assert.Null(controller.Children.Find("MOUNT"));
            Assert.Equal(0, child.RefCount);
            Assert.True(Anew());

            // The type changes: a new child of kind 3 (made as kind 2).
            Set(&e->Assets, 1, 20);
            Set(&e->Type, 2, 3);
            controller.Update();
            var made = controller.Children.Find("MOUNT")!.Child!;
            Assert.Equal(2, made.Value50);
            Assert.Equal(20, made.BaseId);
            Assert.True(Anew());

            // A valid but unchanged root runs nothing; an unknown type makes nothing.
            legos->Object.Property.State = 1;
            e->Type.Value = 9;
            controller.Update();
            Assert.Same(made, controller.Children.Find("MOUNT")!.Child);
            Assert.False(Anew());
            legos->Object.Property.State = 2;
            controller.Update();
            Assert.Null(controller.Children.Find("MOUNT"));
            Assert.True(Anew());
            Assert.Empty(reports);

            // An element index past the array, and no client.
            controller.ApplyAttachment(18);
            Assert.Equal([(0x00B95290u, 0x00B9522Cu, 0x6A)], reports);
            go.Client = null;
            Set(&e->Type, 2, 1);
            controller.ApplyAttachment(0);
            Assert.Equal((0x00B82004u, 0x00B9522Cu, 0xAE), reports[^1]);
            go.Destroy();
        }
        finally
        {
            jets.Dispose();
        }
    }
}
