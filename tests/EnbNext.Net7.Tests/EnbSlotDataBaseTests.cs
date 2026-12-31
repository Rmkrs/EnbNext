using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The base of what is in the slots of a window (slot_data.cpp) and of what draws one (slot_data_render.cpp).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSlotDataBaseTests : IDisposable
{
    /// <summary>A container that keeps its parts, each on a bone.</summary>
    private sealed class Box : EnbRenderObjClass
    {
        public readonly List<(EnbRenderObjClass Part, int Bone)> Parts = [];
        public override int GetNumSubObjects() => Parts.Count;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            if (index >= Parts.Count) return null;
            Parts[index].Part.AddRef();
            return Parts[index].Part;
        }
        public override bool AddSubObjectToBone(EnbRenderObjClass obj, int bone)
        {
            Parts.Add((obj, bone));
            obj.AddRef();
            obj.SetContainer(this);
            return true;
        }
        public override int RemoveSubObject(EnbRenderObjClass obj)
        {
            int at = Parts.FindIndex(p => p.Part == obj);
            if (at < 0) return 0;
            Parts.RemoveAt(at);
            obj.SetContainer(null);
            obj.ReleaseRef();
            return 1;
        }
        public override int GetSubObjectBoneIndex(EnbRenderObjClass obj) => Parts.Find(p => p.Part == obj).Bone;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
        protected override void Destruct()
        {
            while (Parts.Count > 0) RemoveSubObject(Parts[^1].Part);
            base.Destruct();
        }
    }

    /// <summary>Makes the pictures the slots ask for, and keeps what it made.</summary>
    private sealed class Assets : EnbW3DAssetManager
    {
        public readonly List<string> Asked = [];
        public readonly List<EnbRenderObjClass> Made = [];
        public bool HasContainer = true, HasMesh = true;
        public EnbTextureClass? MeshTexture;
        public override EnbRenderObjClass? CreateRenderObj(ReadOnlySpan<char> name)
        {
            Asked.Add(name.ToString());
            if (name is "inv_blank01") return Keep(Mesh(GetTexture("blank.tga", 1, 0, true), true));
            if (!HasContainer) return null;
            var box = new Box();
            if (HasMesh)
            {
                var mesh = Keep(Mesh(MeshTexture, false));
                mesh.SetStaticSortLevel(10);
                box.AddSubObjectToBone(mesh, 3);
                mesh.ReleaseRef();
            }
            return Keep(box);
        }
        private EnbRenderObjClass Keep(EnbRenderObjClass robj)
        {
            Made.Add(robj);
            return robj;
        }
    }

    private static EnbMeshClass Mesh(EnbTextureClass? texture, bool own)
    {
        var model = new EnbMeshModelClass { Name = "m", VertexCount = 1, Positions = [default], Normals = [default] };
        model.MaterialInfo.VertexMaterials.Add(new EnbVertexMaterialClass());
        model.MaterialInfo.Textures.Add(texture!);
        if (texture is not null && !own) texture.AddRef();
        return new EnbMeshClass { Model = model };
    }

    private sealed class Data(IEnbInterfaceClient? client = null) : EnbSlotDataBase(client, 0x50)
    {
        public EnbClientGameObject? World;
        public EnbAuxDataObject* Tree = (EnbAuxDataObject*)0x10;
        public bool New, Other = true;
        public int Looks, Fills;
        public override bool IsNew18() => New;
        protected override EnbAuxDataObject* Find1C()
        {
            Looks++;
            if (World is null) return null;
            Listen(World);
            return Tree;
        }
        protected override bool Fill20()
        {
            Fills++;
            if (!Other) return false;
            Clear();
            foreach (int key in (int[])[4, 5, 9]) Keys40.Append(key);
            foreach (int item in (int[])[0, -1, 1]) Items30.Append(item);
            return true;
        }
    }

    private sealed class Render : EnbSlotRenderBase
    {
        public EnbTextureClass? Icon;
        public Vector3? Colour;
        public string? Empty = "item_dark.TGA";
        protected override EnbTextureClass? GetIcon()
        {
            Icon?.AddRef();
            return Icon;
        }
        public override bool GetColour(ref Vector3 colour)
        {
            if (Colour is null) return false;
            colour = Colour.Value;
            return true;
        }
        protected override string? GetEmptyTextureName() => Empty;
    }

    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly EnbW3DAssetManager? _assetsBefore = EnbW3DAssetManager.Instance;
    private readonly uint _connected = EnbSlotSignals.Map.Count;
    private readonly List<int> _lines = [], _told = [];
    private readonly EnbInterfaceTextTestSetup _setup = new();
    private readonly Assets _assets;

    public EnbSlotDataBaseTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        _assets = new Assets { Dx8 = _setup.Dx8, FileFactory = _setup.Files };
        EnbW3DAssetManager.Instance = _assets;
    }

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _assetsBefore;
        _setup.Dispose();
        EnbW3DAssetManager.Instance = _assetsBefore;
        EnbRetailReport.DiagnosticManager = _reportBefore;
        Assert.Equal(_connected, EnbSlotSignals.Map.Count);
    }

    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    private static void OnTold(object target, ref EnbSlotDataChangeEvent e, nuint key, object? sender) => ((EnbSlotDataBaseTests)target)._told.Add(e.Kind);

    private static void OnNothing(object target, ref EnbSlotDataChangeEvent e, nuint key, object? sender) { }

    private int[] Told()
    {
        int[] told = [.. _told];
        _told.Clear();
        return told;
    }

    private static EnbTextureClass? TextureOf(EnbRenderObjClass? robj) => EnbRenderObjFunctions.GetTexture(robj, 0);

    private EnbTextureClass Texture(string name)
    {
        var texture = _assets.GetTexture(name, 1, 0, true)!;
        texture.ReleaseRef();
        return texture;
    }

    // ---- the data ----

    [Fact]
    public void TheListsComeWithTheObjectAndGoWithIt()
    {
        uint before = Used;
        var data = new Data();
        EnbSlotSignals.Map.Connect<EnbSlotDataChangeEvent>(data.SignalKey, this, OnTold);
        Assert.False(data.Step());
        Assert.Equal((1, 0, 0, -1, -1), (data.Looks, data.Fills, data.GetSlotCount(), data.GetItem(0), data.GetKey(0)));
        Assert.Empty(Told());

        var obj = new EnbClientGameObject();
        data.World = obj;
        Assert.True(data.Step());
        Assert.Equal([2], Told());
        Assert.Equal((3, obj, true), (data.GetSlotCount(), data.Object04, data.AuxData24 == data.Tree));
        Assert.Equal((4, 9, -1, -1), (data.GetKey(0), data.GetKey(2), data.GetKey(3), data.GetKey(-1)));
        Assert.Equal((0, -1, 1, -1), (data.GetItem(0), data.GetItem(1), data.GetItem(2), data.GetItem(3)));

        // Nothing new: nothing is read. The same slots: only what is in them.
        Assert.False(data.Step());
        Assert.Equal((2, 1), (data.Looks, data.Fills));
        (data.New, data.Other) = (true, false);
        Assert.True(data.Step());
        Assert.Equal((2, 2), (data.Looks, data.Fills));
        Assert.Equal([1], Told());

        // Anew, at once: looked for again, though nothing is new.
        (data.New, data.Other) = (false, true);
        data.Refresh();
        Assert.Equal((3, 3, 3), (data.Looks, data.Fills, data.GetSlotCount()));
        Assert.Equal([2], Told());

        // Looked for in vain: no slots, and nobody is told.
        data.World = null;
        data.Refresh();
        Assert.Equal((4, 3, 0, 0), (data.Looks, data.Fills, data.GetSlotCount(), Told().Length));
        data.World = obj;
        Assert.True(data.Step());
        Assert.Equal([2], Told());

        // The object goes: told once, no slots, and it is looked for again.
        data.World = null;
        obj.Destroy();
        Assert.Equal([2], Told());
        Assert.Equal((0, null, true), (data.GetSlotCount(), data.Object04, data.AuxData24 == null));
        Assert.False(data.Step());
        data.Refresh();
        Assert.Empty(Told());

        EnbSlotSignals.Map.Disconnect<EnbSlotDataChangeEvent>(data.SignalKey, this, OnTold);
        data.ReleaseRef();
        Assert.Equal((true, before), (data.Freed, Used));
    }

    [Fact]
    public void AnObjectThatOutlivesTheListIsLetGo()
    {
        var obj = new EnbClientGameObject();
        var data = new Data { World = obj };
        Assert.True(data.Step());
        Assert.NotNull(obj.FirstListener);
        data.ReleaseRef();
        Assert.Null(obj.FirstListener);
        obj.Destroy();
    }

    [Fact]
    public void AFrameAllocatesNothing()
    {
        var obj = new EnbClientGameObject();
        var data = new Data { World = obj, New = true, Other = false };
        EnbSlotSignals.Map.Connect<EnbSlotDataChangeEvent>(data.SignalKey, _assets, OnNothing);
        EnbAllocations.None(200, () => data.Step());
        EnbSlotSignals.Map.Disconnect<EnbSlotDataChangeEvent>(data.SignalKey, _assets, OnNothing);
        var render = NewRender(data);
        render.Icon = Texture("icon.tga");
        render.SetSlot(1);
        EnbAllocations.None(200, () =>
        {
            render.Step(false);
            render.Step(true);
        });
        render.ReleaseRef();
        data.ReleaseRef();
        obj.Destroy();
    }

    // ---- what draws a slot ----

    private Render NewRender(IEnbSlotData? data)
    {
        var render = new Render();
        Assert.True(render.Init(data, null));
        return render;
    }

    [Fact]
    public void ASlotIsAMeshInItsContainer()
    {
        _assets.MeshTexture = Texture("own.tga");
        int own = _assets.MeshTexture.RefCount;
        var data = new Data();
        var render = NewRender(data);
        Assert.Equal(["InvItem", "inv_blank01", "inv_blank01"], _assets.Asked);
        var (mesh, box, ring, mask) = (_assets.Made[0], (Box)_assets.Made[1], _assets.Made[2], _assets.Made[3]);
        Assert.Equal((data, mesh, mesh, box, 3, -1), (render.Data08, render.Mesh0C, render.Object0C, render.Container18, render.Bone1C, render.Slot20));
        Assert.Equal((ring, mask, Texture("icon_mask.tga"), Texture("blank.tga")), (render.Ring10, render.Mask14, TextureOf(mask), TextureOf(ring)));
        Assert.Equal((9, 10, 7), (mesh.GetStaticSortLevel(), ring.GetStaticSortLevel(), mask.GetStaticSortLevel()));
        Assert.Equal((2, 2, 1, 1, 1), (data.RefCount, mesh.RefCount, box.RefCount, ring.RefCount, mask.RefCount));
        Assert.Same(_assets.MeshTexture, render.Blank24);
        Assert.Single(box.Parts);

        render.Slot30(6);
        Assert.Equal(5, mesh.GetStaticSortLevel());
        render.SetPosition(new Vector3(1f, 2f, 3f));
        Assert.Equal(new Vector3(1f, 2f, 3f), new Vector3(box.Transform.M14, box.Transform.M24, box.Transform.M34));

        render.ReleaseRef();
        Assert.Equal((true, true, true, true, true, 1), (render.Freed, mesh.Freed, box.Freed, ring.Freed, mask.Freed, data.RefCount));
        data.ReleaseRef();
        Assert.Empty(_lines);
        Assert.True(_assets.MeshTexture.RefCount <= own + 1, "the texture is held");
    }

    [Fact]
    public void AMeshOfTheCallerIsTakenAsItIs()
    {
        var data = new Data();
        var box = new Box();
        var mesh = Mesh(null, false);
        box.AddSubObjectToBone(mesh, 7);
        var render = new Render();
        Assert.True(render.Init(data, mesh));
        Assert.Equal((3, 2, 7, "BLANK4.TGA".ToLowerInvariant()), (mesh.RefCount, box.RefCount, render.Bone1C, render.Blank24!.Name));
        render.SetRing(Texture("ring.tga"));
        Assert.Equal(2, box.Parts.Count);
        render.ReleaseRef();
        Assert.Equal((2, 1, 1), (mesh.RefCount, box.RefCount, box.Parts.Count)); // the ring is off
        mesh.ReleaseRef();
        box.ReleaseRef();
        Assert.True(mesh.Freed);
        data.ReleaseRef();
        Assert.Empty(_lines);
    }

    [Fact]
    public void WhatIsMissingIsReported()
    {
        var data = new Data();
        var render = new Render();
        Assert.False(render.Init(null, null));
        Assert.Equal([0x59], _lines);
        _lines.Clear();
        _assets.HasContainer = false;
        Assert.False(render.Init(data, null));
        _assets.HasContainer = true;
        _assets.HasMesh = false;
        Assert.False(render.Init(data, null));
        Assert.Equal([0x6E, 0x6E], _lines);
        Assert.Equal(2, data.RefCount); // taken twice, held once
        Assert.True(_assets.Made[^1].Freed);
        _lines.Clear();

        // Nothing it is asked for does more than a report.
        var scene = new EnbSimpleSceneClass();
        render.AddToScene(scene);
        render.AddToScene(null!);
        render.SetPosition(default);
        render.SetSlotOf(null);
        render.SetSlot(3);
        render.SetRing(null);
        render.SetMask(true);
        render.DropObject10();
        render.RemoveFromScene();
        render.Attach(null);
        render.Detach(null);
        var loose = Mesh(null, false);
        render.Attach(loose);
        render.Detach(loose);
        Assert.Equal([0x137, 0x134, 0x151, 0xDB, 0x192, 0x1AD, 0x195], _lines);
        _lines.Clear();
        render.ReleaseRef();
        Assert.Empty(_lines);

        // A mesh that is in nothing: asserted, and no crash behind it.
        render = new Render();
        Assert.False(render.Init(data, loose));
        Assert.Equal([0x83], _lines);
        render.SetSlot(-1);
        render.SetRing(Texture("ring.tga"));
        render.SetMask(true);
        render.ReleaseRef();
        Assert.Equal(1, loose.RefCount);
        loose.ReleaseRef();
        data.ReleaseRef();
        Assert.Single(_lines);
    }

    [Fact]
    public void TheIconOfTheSlotIsOnTheMesh()
    {
        var data = new Data();
        _assets.MeshTexture = Texture("own.tga");
        var render = NewRender(data);
        var box = (Box)render.Container18!;
        var (own, icon, ring) = (_assets.MeshTexture, Texture("icon.tga"), Texture("ring.tga"));
        render.Icon = icon;
        render.SetSlot(2);
        Assert.Equal((2, icon), (render.Slot20, TextureOf(render.Mesh0C)));
        render.SetRing(ring);
        Assert.Equal((ring, 2, (render.Ring10!, 3)), (TextureOf(render.Ring10), box.Parts.Count, box.Parts[1]));
        render.SetRing(ring); // not twice
        Assert.Equal(2, box.Parts.Count);
        render.Step(true);
        Assert.Equal(2, box.Parts.Count);

        // Not anew: nothing.
        render.Icon = null;
        render.Step(false);
        Assert.Equal(icon, TextureOf(render.Mesh0C));
        // A slot without an icon has the texture the mesh came with, and no ring.
        render.Step(true);
        Assert.Equal((own, 1), (TextureOf(render.Mesh0C), box.Parts.Count));

        // An empty slot has a picture of its own, and the ring stays; without that picture as above.
        render.SetRing(ring);
        render.SetSlot(-1);
        Assert.Equal((Texture("item_dark.tga"), 2), (TextureOf(render.Mesh0C), box.Parts.Count));
        render.Empty = "";
        render.Step(true);
        Assert.Equal((own, 1), (TextureOf(render.Mesh0C), box.Parts.Count));
        render.Empty = null;
        render.Icon = icon;
        render.SetSlot(0);
        render.SetSlot(-1);
        Assert.Equal(own, TextureOf(render.Mesh0C));

        // The colour is that of the materials; an empty slot has none.
        render.Colour = new Vector3(0.25f, 0.5f, 0.75f);
        render.Step(true);
        Assert.Equal(Vector3.Zero, LightOf(render.Mesh0C!));
        render.SetSlot(1);
        Assert.Equal(new Vector3(0.25f, 0.5f, 0.75f), LightOf(render.Mesh0C!));

        // The slot of another one.
        var other = NewRender(data);
        other.SetSlot(8);
        render.SetSlotOf(other);
        Assert.Equal(8, render.Slot20);
        other.ReleaseRef();

        // The mesh leaves with the texture it came with.
        var mesh = render.Mesh0C!;
        mesh.AddRef();
        render.ReleaseRef();
        Assert.Equal((own, 1), (TextureOf(mesh), mesh.RefCount));
        mesh.ReleaseRef();
        data.ReleaseRef();
        Assert.Empty(_lines);
    }

    private static Vector3 LightOf(EnbRenderObjClass mesh) => ((EnbMeshClass)mesh).Model!.MaterialInfo.VertexMaterials[0].Material.Emissive is var e ? new(e.X, e.Y, e.Z) : default;

    [Fact]
    public void TheMaskAndOtherPicturesLieWithIt()
    {
        var data = new Data();
        var render = NewRender(data);
        var box = (Box)render.Container18!;
        render.SetMask(true);
        Assert.Equal((render.Mask14!, 3), box.Parts[1]);
        render.SetMask(true);
        Assert.Equal([0x123], _lines);
        render.SetMask(false);
        render.SetMask(false);
        Assert.Single(box.Parts);
        _lines.Clear();

        var picture = Mesh(null, false);
        render.Attach(picture);
        Assert.Equal((picture, 3), box.Parts[1]);
        Assert.Equal(render.Mesh0C!.GetStaticSortLevel() - 1, picture.GetStaticSortLevel());
        render.Attach(picture); // it is there
        Assert.Equal(2, box.Parts.Count);
        var other = NewRender(data);
        other.Attach(picture);
        other.Detach(picture);
        Assert.Equal([0x19B, 0x1B6], _lines);
        Assert.Equal(2, box.Parts.Count);
        render.Detach(picture);
        render.Detach(picture);
        Assert.Equal((1, 1, 2), (box.Parts.Count, picture.RefCount, _lines.Count));
        picture.ReleaseRef();
        other.ReleaseRef();

        // The shortcut bar and the mouse have no ring.
        var ring = render.Ring10!;
        render.DropObject10();
        Assert.Equal((null, true), (render.Ring10, ring.Freed));
        render.SetRing(Texture("ring.tga"));
        render.SetSlot(-1);
        Assert.Single(box.Parts);
        render.ReleaseRef();
        data.ReleaseRef();
    }

    [Fact]
    public void ItIsInOneSceneAtATime()
    {
        var data = new Data();
        var render = NewRender(data);
        var scene = new EnbSimpleSceneClass();
        render.Icon = Texture("icon.tga");
        render.SetSlot(1);
        render.Icon = Texture("other.tga");
        render.AddToScene(scene);
        Assert.Equal((scene, true, render.Icon), (render.Container18!.PeekScene(), render.IsInScene28, TextureOf(render.Mesh0C)));
        render.RemoveFromScene();
        Assert.Equal((null, false), (render.Container18!.PeekScene(), render.IsInScene28));
        render.RemoveFromScene();
        Assert.Empty(_lines);

        // Taken out by somebody else, and let go while in one.
        render.AddToScene(scene);
        render.Container18.RemoveFromScene();
        render.RemoveFromScene();
        Assert.Equal([0x147], _lines);
        _lines.Clear();
        render.AddToScene(scene);
        var box = render.Container18;
        render.ReleaseRef();
        Assert.Equal([0xA4], _lines);
        Assert.Equal((true, null), (box.Freed, box.PeekScene()));
        _lines.Clear();

        // Put in by somebody else: asserted, and done all the same, as in retail; so it is in there more than once.
        render = NewRender(data);
        render.Container18!.AddToScene(scene);
        render.AddToScene(scene);
        Assert.Equal([0x13A], _lines);
        render.AddToScene(scene);
        Assert.Equal([0x13A, 0x139, 0x13A], _lines);
        render.RemoveFromScene();
        render.ReleaseRef();
        data.ReleaseRef();
    }

    // ---- its text ----

    private static string Saved(EnbSlotRenderBase render)
    {
        EnbHeapString text = default;
        text.Construct();
        render.Save(ref text);
        string s = text.ToString();
        Assert.True(render.GetTooltip(ref text) == null);
        Assert.Equal(0u, text.Length);
        text.Destruct();
        return s;
    }

    private static string? Loaded(EnbSlotRenderBase render, string text)
    {
        fixed (byte* p = Encoding.Latin1.GetBytes(text + "\0"))
        {
            byte* rest = render.Load(p);
            return rest == null ? null : Encoding.Latin1.GetString(EnbGadget.TextOf(rest));
        }
    }

    [Fact]
    public void ASlotGoesIntoTheOptionsAndComesBack()
    {
        uint before = Used;
        var render = new Render();
        Assert.Equal("<-1/>", Saved(render));
        render.SetSlot(int.MinValue);
        Assert.Equal("<-2147483648/>", Saved(render));
        Assert.Equal(("<12/>", 47), (Loaded(render, "<47/><12/>"), render.Slot20));
        Assert.Equal(("", -3), (Loaded(render, "<-3/>"), render.Slot20));
        // No number: 0. No end: the rest is the value, and nothing follows.
        Assert.Equal(("x", 0), (Loaded(render, "</>x"), render.Slot20));
        Assert.Equal((null, 21), (Loaded(render, "<21/ >"), render.Slot20));
        Assert.Equal((null, 5), (Loaded(render, "<5"), render.Slot20));
        Assert.Empty(_lines);
        Assert.Equal((null, 0), (Loaded(render, "9/>"), render.Slot20));
        Assert.Equal((null, 0), (Loaded(render, ""), render.Slot20));
        render.SetSlot(6);
        Assert.True(render.Load(null) == null);
        Assert.Equal((6, 3), (render.Slot20, _lines.Count));
        Assert.Equal([0x213, 0x213, 0xC4], _lines);

        EnbHeapString text = default;
        text.Construct();
        EnbSlotRenderBase.AppendElement(null, ref text);
        fixed (byte* a = "a\0"u8, none = "\0"u8)
        {
            EnbSlotRenderBase.AppendElement(a, ref text);
            EnbSlotRenderBase.AppendElement(none, ref text);
        }
        Assert.Equal("</><a/></>", text.ToString());
        Assert.True(EnbSlotRenderBase.ReadElement(null, ref text) == null);
        Assert.Equal((0u, 0x212), (text.Length, _lines[^1]));
        text.Destruct();
        render.ReleaseRef();
        Assert.Equal(before, Used);
    }

    [Fact]
    public void AHundredSlotsLeaveNothingBehind()
    {
        _assets.MeshTexture = Texture("own.tga");
        var icon = Texture("icon.tga");
        void Round()
        {
            var obj = new EnbClientGameObject();
            var data = new Data { World = obj };
            data.Step();
            var render = NewRender(data);
            render.Icon = icon;
            render.SetSlot(data.GetKey(0));
            render.SetRing(icon);
            render.SetMask(true);
            render.ReleaseRef();
            data.ReleaseRef();
            obj.Destroy();
        }
        Round();
        var (used, handles) = (Used, EnbManagedHandles.Live);
        EnbTextureClass[] textures = [_assets.MeshTexture, icon, Texture("icon_mask.tga")];
        int[] held = [.. textures.Select(t => t.RefCount)];
        for (int i = 0; i < 100; i++) Round();
        Assert.Equal(held, textures.Select(t => t.RefCount));
        Assert.Equal((used, handles), (Used, EnbManagedHandles.Live));
        Assert.All(_assets.Made, robj => Assert.True(robj.Freed));
        Assert.Empty(_lines);
    }
}
