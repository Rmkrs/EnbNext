using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The gadget that is a render object (gd_robj.cpp, 0066BDF0..0066C890) and its layer (00967880..00967B60).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbRenderObjectGadgetTests : IDisposable
{
    /// <summary>An object with one mesh as its part, that says whether the ray hits it.</summary>
    private sealed class Model : EnbRenderObjClass
    {
        public readonly EnbVertexMaterialClass Material = new();
        private readonly EnbMeshClass _mesh;
        public bool Hit;
        public (float X, float Y) Ray;
        public Model()
        {
            var model = new EnbMeshModelClass { Name = "m" };
            model.CurrentMaterial.SetShader(0x000984C0, 0);
            model.MaterialInfo.VertexMaterials.Add(Material);
            _mesh = new EnbMeshClass { Model = model };
        }
        public int PartRefs => _mesh.RefCount;
        public Vector3 Emissive => new(Material.Material.Emissive.X, Material.Material.Emissive.Y, Material.Material.Emissive.Z);
        public override int GetClassId() => 5;
        public override int GetNumSubObjects() => 1;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            _mesh.AddRef();
            return _mesh;
        }
        public override EnbRenderObjClass Clone() => new Model();
        public override bool Intersect(ref EnbIntersectionClass intersection, ref EnbIntersectionResultClass result)
        {
            Ray = (intersection.ScreenX, intersection.ScreenY);
            return Hit;
        }
        public override ref readonly EnbAABoxClass GetBoundingBox() => ref _box;
        private readonly EnbAABoxClass _box = new() { Center = new(1f, 2f, 3f), Extent = new(4f, 5f, 6f) };
    }

    private sealed class View : IEnbGadgetView
    {
        private EnbRenderLayer _layer = new();
        public View(EnbSimpleSceneClass scene, EnbCameraClass? camera) => (_layer.Scene1C, _layer.Camera20, _layer.Colour10) = (scene, camera, Vector3.UnitX);
        public Vector2 Size40 => default;
        public ref readonly EnbRenderLayer Layer00 => ref _layer;
        public IEnbSceneClass? GetScene() => _layer.Scene1C;
    }

    /// <summary>A class behind it with slots of its own.</summary>
    private sealed class Derived(EnbRenderObjClass? robj) : EnbRenderObjectGadget(robj, 0x1FF)
    {
        public readonly List<string> Calls = [];
        /// <summary>What happens while the old object is taken out.</summary>
        public Action? WhileRemoved;
        public override void AddToLayer()
        {
            Calls.Add("add");
            base.AddToLayer();
        }
        public override void RemoveFromLayer()
        {
            Calls.Add("remove");
            base.RemoveFromLayer();
            WhileRemoved?.Invoke();
        }
        public override void SetHidden(bool on)
        {
            Calls.Add("hide " + on);
            base.SetHidden(on);
        }
        public override Vector3 GetPlainColour() => new(0.5f);
        public override Vector3 GetDimColour() => new(0.25f);
    }

    private readonly EnbInterfaceTextTestSetup _setup = new();
    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];
    private readonly EnbSimpleSceneClass _scene = new(), _other = new();
    private readonly EnbCameraClass _camera = new();
    private readonly EnbGadgetListManager _manager = new();
    private readonly Model _model = new();

    public EnbRenderObjectGadgetTests() => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _reportBefore;
        _setup.Dispose();
    }

    private EnbRenderObjectGadget New(uint mask = 0x1FF)
    {
        var gadget = new EnbRenderObjectGadget(_model, mask);
        gadget.SetView(in new View(_scene, _camera).Layer00);
        return gadget;
    }

    private string _name = "";

    [Fact]
    public unsafe void ThePacketOfTheServerHidesItAndTurnsItOff()
    {
        var files = EnbClientGameObject.Files;
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        using var client = new EnbPacketTestClient { Gadgets1278 = _manager };
        EnbClientGameObject.Files = files!;
        void Run(int what, string? of = null)
        {
            string name = of ?? _name;
            var packet = new EnbPacketTestFrame().Short((short)name.Length).Int(what).Chars(name).Make(0x67);
            Assert.True(packet->Vt->ProcessPacket(packet, client));
            Retail.EnbPacket.Delete(packet);
        }
        var gadget = new Derived(_model);
        gadget.SetView(in new View(_scene, _camera).Layer00);
        gadget.SetName("Warp\0"u8);
        _name = System.Text.Encoding.ASCII.GetString(EnbGadget.TextOf(gadget.Name24));      // with a number behind it
        gadget.AddToList(_manager, 1);
        gadget.Calls.Clear();
        Run(1);
        Run(2);
        Run(3);
        Assert.Equal(["hide True", "hide False", "hide True", "hide False"], gadget.Calls);
        Run(8);
        Assert.False(gadget.IsEnabled());
        Run(4);
        Assert.True(gadget.IsEnabled());
        Run(0xC);                               // on, then off
        Assert.False(gadget.IsEnabled());
        Run(4);
        _lines.Clear();
        Run(1, "warp");                         // no such gadget
        Run(1, "");
        client.Gadgets1278 = null;
        Run(1);
        Assert.Equal([0x73B, 0x73B, 0x73B], _lines.Where(static line => line == 0x73B));
        gadget.RemoveFromList(_manager);
        EnbGadget.Destroy(gadget);
    }

    [Fact]
    public void InAListItsObjectIsInTheLayersScene()
    {
        var gadget = New();
        Assert.Same(gadget, gadget.AsRenderObjectGadget());
        Assert.Equal((2, 2, 2, 8), (_model.RefCount, _scene.RefCount, _camera.RefCount, gadget.Flags5C));
        Assert.Equal((false, true, Vector3.UnitX), (gadget.Layer38.Clear0C, gadget.Layer38.ClearDepth0D, gadget.Layer38.Colour10));
        Assert.Null(_model.PeekScene());
        gadget.AddToList(_manager, 1);
        Assert.Same(_scene, _model.PeekScene());
        Assert.Same(gadget, new EnbGadgetIterator(_manager).Current());
        // Another layer takes a shown object over; the old one is let go.
        gadget.SetView(in new View(_other, null).Layer00);
        Assert.Same(_other, _model.PeekScene());
        Assert.Equal((1, 2, 1), (_scene.RefCount, _other.RefCount, _camera.RefCount));
        gadget.RemoveFromList(_manager);
        Assert.Null(_model.PeekScene());
        gadget.SetView(in new View(_scene, _camera).Layer00);
        Assert.Null(_model.PeekScene());
        EnbGadget.Destroy(gadget);
        Assert.Equal((1, 1, 1, 1), (_model.RefCount, _scene.RefCount, _other.RefCount, _camera.RefCount));

        var layer = new EnbRenderLayer();
        layer.Assign(new View(_scene, _camera).Layer00);
        gadget = new EnbRenderObjectGadget(_model, in layer, 1);
        Assert.Equal((3, 3, 1u), (_scene.RefCount, _camera.RefCount, gadget.EventMask10));
        layer.Release();
        EnbGadget.Destroy(gadget);
        Assert.Equal((1, 1), (_scene.RefCount, _camera.RefCount));
        Assert.Empty(_lines);
    }

    [Fact]
    public void DimmedItGlowsLessAndItsTextIsActive()
    {
        var gadget = New();
        var text = _setup.Element("A");
        int count = text.RefCount;
        gadget.SetTextElement(text);
        gadget.SetTextElement(text);
        Assert.Equal(count + 1, text.RefCount);
        gadget.Undim();
        Assert.Equal(Vector3.Zero, _model.Emissive);
        gadget.Dim();
        Assert.Equal((new Vector3(0.35f), 1, 9), (_model.Emissive, text.Field44C, gadget.Flags5C));
        gadget.SetEmissive(Vector3.UnitY);
        gadget.Dim();
        Assert.Equal(Vector3.UnitY, _model.Emissive);
        gadget.Flags2C |= 0x400;
        gadget.Undim();
        gadget.SetEmissive(Vector3.UnitX);
        Assert.Equal((Vector3.UnitY, 1, 9), (_model.Emissive, text.Field44C, gadget.Flags5C));
        gadget.Flags2C &= ~0x400u;
        gadget.Undim();
        Assert.Equal((Vector3.One, 0, 8), (_model.Emissive, text.Field44C, gadget.Flags5C));
        gadget.SetOpacity(0.25f);
        Assert.Equal(0.25f, _model.Material.Material.Diffuse.W);
        // A part is given back each time.
        Assert.Equal(1, _model.PartRefs);
        Assert.False(EnbEffectMaterials.SetOpacityRecursive(null, 1f));
        gadget.SetHidden(true);
        Assert.Equal((true, true, 12), (_model.IsHidden(), text.IsHidden(), gadget.Flags5C));
        // It is hidden already: what someone else did stays.
        _model.SetHidden(false);
        gadget.SetHidden(true);
        Assert.False(_model.IsHidden());
        gadget.SetHidden(false);
        Assert.False(text.IsHidden());
        EnbGadget.Destroy(gadget);
        Assert.Equal(count, text.RefCount);
    }

    [Fact]
    public void ANewObjectGetsWhatTheOldOneHad()
    {
        var gadget = new Derived(_model);
        gadget.SetView(in new View(_scene, _camera).Layer00);
        gadget.AddToList(_manager, 1);
        gadget.Dim();
        gadget.SetHidden(true);
        gadget.Calls.Clear();
        var next = new Model();
        gadget.SetObject(next);
        Assert.Equal(["remove", "hide False", "add", "hide True"], gadget.Calls);
        Assert.Equal((new Vector3(0.5f), false, 1), (_model.Emissive, _model.IsHidden(), _model.RefCount));
        Assert.Null(_model.PeekScene());
        // The scene has one of the three.
        Assert.Equal((new Vector3(0.25f), true, 3, 15), (next.Emissive, next.IsHidden(), next.RefCount, gadget.Flags5C));
        Assert.Same(_scene, next.PeekScene());
        gadget.Calls.Clear();
        gadget.SetObject(next);
        Assert.Empty(gadget.Calls);
        // At the end the slots are the class's own: the derived ones are not called, the colour is 1.
        EnbGadget.Destroy(gadget);
        Assert.Empty(gadget.Calls);
        Assert.Equal((Vector3.One, false, 1), (next.Emissive, next.IsHidden(), next.RefCount));
        Assert.Null(next.PeekScene());
    }

    [Fact]
    public void TheFlashEndsWhenTheObjectLeavesItsScene()
    {
        var gadget = New();
        gadget.AddToLayer();
        var copy = new Model();
        copy.AddToScene(_scene);
        _model.AddRef();
        gadget.Flash20 = new EnbGadgetFlashBlock { Present = true, Object0 = _model, Object4 = copy };
        gadget.RemoveFromLayer();
        Assert.False(gadget.Flash20.Present);
        Assert.Null(copy.PeekScene());
        Assert.Equal(2, _model.RefCount);
        EnbGadget.Destroy(gadget);
    }

    [Fact]
    public void WithoutTheFlashAChangeOfTheObjectPaintsNothing()
    {
        var gadget = new Derived(_model);
        gadget.SetView(in new View(_scene, _camera).Layer00);
        var text = _setup.Element("A");
        gadget.SetTextElement(text);
        gadget.Dim();
        gadget.Flags2C |= 0x400;
        var next = new Model();
        gadget.SetObject(next);
        Assert.Equal((new Vector3(0.25f), Vector3.Zero, 1, 9), (_model.Emissive, next.Emissive, text.Field44C, gadget.Flags5C));
        // The flag that comes while the old one goes: that one is plain, the new one is left as it is.
        gadget.Flags2C &= ~0x400u;
        gadget.AddToLayer();
        gadget.WhileRemoved = () => gadget.Flags2C |= 0x400;
        gadget.SetObject(_model);
        Assert.Equal((new Vector3(0.5f), new Vector3(0.25f), 0, 10), (next.Emissive, _model.Emissive, text.Field44C, gadget.Flags5C));
        EnbGadget.Destroy(gadget);
    }

    [Fact]
    public void ADimmedObjectThatGoesLeavesAPlainText()
    {
        var gadget = New();
        var text = _setup.Element("A");
        gadget.SetTextElement(text);
        gadget.Dim();
        gadget.SetObject(null);
        Assert.Equal((0, 8, Vector3.One), (text.Field44C, gadget.Flags5C, _model.Emissive));
        // The gadget has the only count: the same text again is not freed on the way.
        while (text.RefCount > 1) text.ReleaseRef();
        gadget.SetTextElement(text);
        Assert.Equal((1, false), (text.RefCount, text.Freed));
        EnbGadget.Destroy(gadget);
        Assert.True(text.Freed);
    }

    [Fact]
    public void ThePointOfTheScreenHitsTheObject()
    {
        var gadget = New();
        _model.Hit = true;
        Assert.False(gadget.HitTest(0.25f, 0.75f));
        gadget.AddToLayer();
        Assert.True(gadget.HitTest(0.25f, 0.75f));
        Assert.Equal((0.25f, 0.75f), _model.Ray);
        _model.Hit = false;
        Assert.False(gadget.HitTest(0.25f, 0.75f));
        _model.Hit = true;
        _model.SetHidden(true);
        Assert.False(gadget.HitTest(0.25f, 0.75f));
        _model.SetHidden(false);
        Assert.Empty(_lines);
        gadget.SetView(in new View(_scene, null).Layer00);
        Assert.False(gadget.HitTest(0.25f, 0.75f));
        gadget.Layer38.Release();
        Assert.False(gadget.HitTest(0.25f, 0.75f));
        Assert.Equal([0x140, 0x13F], _lines);
        gadget.RemoveFromLayer();
        gadget.SetObject(null);
        Assert.False(gadget.HitTest(0.25f, 0.75f));
        EnbGadget.Destroy(gadget);
    }

    [Fact]
    public void ItsBoxItsPlaceAndItsTransformAreTheObjects()
    {
        var gadget = New();
        gadget.GetBox(out var box);
        Assert.Equal((new Vector3(1f, 2f, 3f), new Vector3(4f, 5f, 6f)), (box.Center, box.Extent));
        _model.SetPosition(new Vector3(7f, 8f, 9f));
        Vector3 position = default;
        float frame = 5f;
        Assert.Same(_model, gadget.GetFlashObject(ref position, ref frame, false));
        Assert.Equal((new Vector3(7f, 8f, 9f), 5f), (position, frame));
        Assert.Equal(8f, gadget.GetTransform().M24);
        gadget.Flags5C &= 0xF7;
        position = Vector3.One;
        Assert.Null(gadget.GetFlashObject(ref position, ref frame, false));
        Assert.Equal(Vector3.One, position);
        gadget.Flags5C |= 8;
        gadget.SetObject(null);
        Assert.Null(gadget.GetFlashObject(ref position, ref frame, false));
        Assert.Equal(Vector3.Zero, position);
        Assert.Equal(EnbMatrix3D.Identity, gadget.GetTransform());
        Assert.Empty(_lines);
        gadget.GetBox(out box);
        Assert.Equal((Vector3.Zero, Vector3.Zero), (box.Center, box.Extent));
        Assert.Equal([0xFA], _lines);
        EnbGadget.Destroy(gadget);
    }

    [Fact]
    public void AStepOfItAllocatesNothing()
    {
        var gadget = New();
        gadget.AddToLayer();
        Step();
        EnbAllocations.None(1000, () => Step());
        EnbGadget.Destroy(gadget);

        void Step()
        {
            gadget.Dim();
            gadget.HitTest(0.5f, 0.5f);
            gadget.SetHidden(true);
            gadget.SetHidden(false);
            gadget.SetOpacity(1f);
            gadget.Undim();
        }
    }
}
