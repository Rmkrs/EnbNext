using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The buffs (gd_buffgadg.cpp), the slots (gd_slot_data.cpp) and the button whose texture runs while it is dark (00671740).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSlotGadgetTests : IDisposable
{
    private sealed class Client : IEnbInterfaceClient
    {
        public uint Now = 10000;
        public IEnbInterfaceClient? GetSClient() => this;
        public EnbClientGameObject? GetPlayerObject() => null;
        public bool IsStateCurrent() => true;
        public uint FrameTime10BC => Now;
        public bool IsOutside117C => true;
        public IEnbInterfaceMouse Mouse1274 => null!;
        public IEnbChatPanel? ChatPanel127C => null;
        public EnbClientBridge? Bridge128C => null;
        public IEnbInterfaceCamera Camera12A8 => null!;
        public void SetCameraTurned(uint time12B0, int field12B4) { }
        public long AvatarId12E8 => 0;
        public EnbClientGameObject? GetMainViewTarget() => null;
        public bool IsHeld1368 => false;
        public void AddChatMessage(int kind, byte* text, bool plain) { }
        public Net7.Retail.EnbAuxDataString* FindAuxDataText(EnbClientGameObject obj, ReadOnlySpan<byte> name) => null;
    }

    /// <summary>A picture with one mesh, whose opacity and light can be asked for.</summary>
    private sealed class Picture : EnbRenderObjClass
    {
        private readonly EnbMeshClass _mesh;
        public readonly List<EnbRenderObjClass> Parts = [];
        public Picture()
        {
            var model = new EnbMeshModelClass { Name = "m", VertexCount = 1, Positions = [default], Normals = [default] };
            model.CurrentMaterial.SetShader(0x000984C0, 0);
            var material = new EnbVertexMaterialClass();
            material.Mappers[0] = new EnbLinearOffsetMapperClass(Vector2.Zero, Vector2.Zero, false, Vector2.One, 0, 0);
            model.MaterialInfo.VertexMaterials.Add(material);
            _mesh = new EnbMeshClass { Model = model };
        }
        private EnbVertexMaterialClass Material => _mesh.Model!.MaterialInfo.VertexMaterials[0];
        public float Opacity => Material.Material.Diffuse.W;
        public Vector3 Light => Material.Material.Emissive is var e ? new(e.X, e.Y, e.Z) : default;
        public Vector2 Offset => new(((EnbLinearOffsetMapperClass)Material.Mappers[0]!).UCurrent, ((EnbLinearOffsetMapperClass)Material.Mappers[0]!).VCurrent);
        public override EnbMaterialInfoClass GetMaterialInfo() => _mesh.GetMaterialInfo();
        public override int GetNumSubObjects() => 1;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            _mesh.AddRef();
            return _mesh;
        }
        public override int AddSubObject(EnbRenderObjClass obj)
        {
            Parts.Add(obj);
            obj.AddRef();
            return 1;
        }
        public override int RemoveSubObject(EnbRenderObjClass obj)
        {
            Assert.True(Parts.Remove(obj));
            obj.ReleaseRef();
            return 1;
        }
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
        protected override void Destruct()
        {
            _mesh.ReleaseRef();
            base.Destruct();
        }
    }

    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _filesBefore = EnbClientGameObject.Files;
    private readonly uint _connected = EnbSignalMap.Interface.Count;
    private readonly List<int> _lines = [];
    private readonly EnbInterfaceTextTestSetup _setup = new();
    private readonly Client _client = new();
    private EnbHeapString _scratch, _other;

    public EnbSlotGadgetTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbGadget.ForgetTooltips(); // other tests have read theirs
        EnbClientGameObject.Files = new EnbIniTestDocs.TextFiles("[GD_SLOT_DATA]\r\nNORMAL_SLOT=%s\r\nITEM=An item: %s\r\n");
        EnbGadget.StickyLeft = EnbGadget.StickyRight = null;
        _scratch.Construct();
        _other.Construct();
    }

    public void Dispose()
    {
        _scratch.Destruct();
        _other.Destruct();
        EnbGadget.StickyLeft = EnbGadget.StickyRight = null;
        EnbClientGameObject.Files = _filesBefore;
        EnbGadget.ForgetTooltips();
        _setup.Dispose();
        EnbRetailReport.DiagnosticManager = _reportBefore;
        Assert.Equal(_connected, EnbSignalMap.Interface.Count);
    }

    // These tests run alone (the collection), so what the retail heap holds is theirs.
    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    private void Pass(uint milliseconds)
    {
        _setup.Dx8.PreviousTextureClock = _setup.Dx8.TextureClock;
        _setup.Dx8.TextureClock += milliseconds;
    }

    private static void Set(ref EnbHeapString text, string value)
    {
        fixed (byte* p = Encoding.Latin1.GetBytes(value + "\0")) text.Assign(p);
    }

    private void Add(ref EnbBuffState state, string name, string amount, int value, long until, bool active)
    {
        Set(ref _scratch, name);
        Set(ref _other, amount);
        EnbBuffSource source = default;
        source.Construct(in _scratch, in _other, value, until, active);
        state.Add(in source);
        EnbBuffSource.Free(&source);
    }

    private static string TooltipOf(EnbGadget gadget) => Encoding.Latin1.GetString(EnbGadget.TextOf(gadget.GetTooltip()));

    private static string CountOf(EnbBuffGadget gadget)
    {
        var bytes = gadget.Count.String2F0.Bytes;
        return Encoding.Latin1.GetString(bytes[..bytes.IndexOf((byte)0)]);
    }

    // ---- the buffs ----

    [Fact]
    public void TheSourcesOfABuffStandInTheirOrder()
    {
        EnbBuffState state = default;
        state.Construct();
        Add(ref state, "b", "1", 5, 9, false);
        Add(ref state, "Zed", "1", 5, 9, true);
        Add(ref state, "abe", "2", 5, 9, true);
        Add(ref state, "Abe", "1", 5, 9, true);
        Add(ref state, "late", "1", 5, 0x100000000, true);
        Add(ref state, "much", "1", 7, 1, true);
        Add(ref state, "lots", "1", 70, 1, false);
        Add(ref state, "zoe", "0", 5, 9, true);
        Add(ref state, "ABE", "3", 5, 9, true);
        state.Sort();
        var order = new List<string>();
        for (int i = 0; i < state.Sources20.Count; i++) order.Add(state.Sources20.First[i].Name00.ToString() + state.Sources20.First[i].Amount10);
        Assert.Equal(["much1", "late1", "Abe1", "abe2", "ABE3", "Zed1", "zoe0", "lots1", "b1"], order);
        state.Destruct();
        Assert.True(state.Sources20.First == null);
    }

    private EnbBuffGadget New(Picture picture, EnbBuffInfo* info, ref EnbBuffState state, Picture? textured = null) => new(_client, info, in state, picture, textured, new EnbRenderLayer());

    [Fact]
    public void ABuffSaysWhatItIsAndWhoGivesIt()
    {
        fixed (byte* text = "Shields up\0"u8, longer = "All about shields\0"u8)
        {
            var info = new EnbBuffInfo { Text08 = text, LongText0C = longer };
            EnbBuffState state = default;
            state.Construct();
            state.Until18 = 50000;
            var picture = new Picture();
            var gadget = New(picture, &info, ref state);
            Assert.Equal(("Shields up", "", 0u), (TooltipOf(gadget), CountOf(gadget).Trim(), gadget.Looks60 & 3));
            Assert.Equal((2, gadget.Count), (gadget.Count.RefCount, Assert.Single(picture.Parts)));

            Set(ref state.Name00, "Level 3");
            Add(ref state, "Tada", "+5%", 5, 0, true);
            Assert.True(gadget.Update(in state, 10000)); // one more source
            Assert.False(gadget.Update(in state, 10000));
            Assert.Equal("Shields up\n(Level 3)\n +Tada: +5%", TooltipOf(gadget));
            Assert.Equal("", CountOf(gadget).Trim());
            Add(ref state, "", "+2%", 2, 0, false);
            Assert.True(gadget.Update(in state, 10000));
            Assert.Equal(("Shields up\n(Level 3)\n +Tada: +5%\n  (unknown): +2%", "2"), (TooltipOf(gadget), CountOf(gadget)));
            // The names it has are its own.
            Set(ref state.Name00, "");
            Assert.Equal("Level 3", gadget.State88.Name00.ToString());
            // Longer than before: only while it is not over by then, and it was not one without an end.
            state.Until18 = 60000;
            Assert.False(gadget.Update(in state, 60000));
            state.Until18 = 60001;
            Assert.True(gadget.Update(in state, 60000));
            state.Permanent10 = true;
            state.Until18 = 60002;
            Assert.True(gadget.Update(in state, 60000));
            state.Until18 = 70000;
            Assert.False(gadget.Update(in state, 60000));

            // The long text, whose tooltip comes sooner.
            gadget.ShowLongText(true);
            Assert.Equal(("All about shields", 0x40u), (TooltipOf(gadget), gadget.Flags2C & 0x40));
            state.Sources20.Clear(&EnbBuffSource.Free);
            gadget.Update(in state, 0);
            Assert.Equal("All about shields", TooltipOf(gadget));
            gadget.ShowLongText(false);
            Assert.Equal(("Shields up", 0u, ""), (TooltipOf(gadget), gadget.Flags2C & 0x40, CountOf(gadget).Trim()));
            var count = gadget.Count;
            EnbGadget.Destroy(gadget);
            Assert.Equal((0, true, 1), (picture.Parts.Count, count.Freed, picture.RefCount));
            state.Destruct();
        }
        Assert.Empty(_lines);
    }

    [Fact]
    public void ABuffFlashesAndPulsesBeforeItEnds()
    {
        EnbBuffState state = default;
        state.Construct();
        state.Until18 = 100000;
        Picture picture = new(), textured = new();
        var gadget = New(picture, null, ref state, textured);
        Assert.Null((object?)(gadget.GetTooltip() == null ? null : "text"));
        gadget.Flash();
        Pass(250);
        gadget.Step();
        Assert.Equal(0.25f, picture.Opacity);
        Pass(750);
        gadget.Step();
        Assert.Equal(1f, picture.Opacity); // its whole second
        Pass(1);
        gadget.Step();
        Assert.Equal(1f, picture.Opacity);
        Pass(500);
        gadget.Step(); // no flash now, and more than half a minute left
        Assert.Equal(1f, picture.Opacity);
        gadget.Flash();
        Pass(1500); // more than all of it at once
        gadget.Step();
        Assert.Equal(1f, picture.Opacity);

        // 30 s: from there on, 3 at first.
        _client.Now = 70000;
        Pass(100);
        gadget.Step();
        Assert.Equal(1f, picture.Opacity);
        _client.Now = 70001;
        float angle = 0f;
        for (int i = 0; i < 3; i++)
        {
            gadget.Step();
            angle = 3 * (100f * 0.001f) + angle;
            Assert.Equal((float)(Math.Cos((double)angle) + 1.0) * 0.5f, picture.Opacity);
        }
        _client.Now = 80300; // 10.3 s gone: 5.15, cut to 5
        gadget.Step();
        angle = 5 * (100f * 0.001f) + angle;
        Assert.Equal((float)(Math.Cos((double)angle) + 1.0) * 0.5f, picture.Opacity);
        _client.Now = 90000; // 20 s gone: (int)(20000 * 0.0005) = 10
        gadget.Step();
        angle = 10 * (100f * 0.001f) + angle;
        Assert.Equal((float)(Math.Cos((double)angle) + 1.0) * 0.5f, picture.Opacity);
        _client.Now = 100000; // 15 at most, also when it is over
        gadget.Step();
        angle = 15 * (100f * 0.001f) + angle;
        Assert.Equal((float)(Math.Cos((double)angle) + 1.0) * 0.5f, picture.Opacity);
        Assert.False(gadget.IsOver());
        _client.Now = 100001;
        Assert.True(gadget.IsOver());
        gadget.Step();
        angle = 15 * (100f * 0.001f) + angle;
        Assert.Equal((float)(Math.Cos((double)angle) + 1.0) * 0.5f, picture.Opacity);

        // A flash goes before the pulse; one without an end has neither.
        gadget.Flash();
        gadget.Step();
        Assert.Equal(100f * 0.001f, picture.Opacity);
        state.Permanent10 = true;
        gadget.Update(in state, 0);
        gadget.Step();
        Assert.Equal((1f, false), (picture.Opacity, gadget.IsOver()));
        state.Permanent10 = false;
        state.Until18 = 0;
        gadget.Update(in state, 0);
        _client.Now = 0;
        Assert.True(gadget.IsOver());
        _client.Now = 3000000000; // none left is none left, however long ago
        gadget.Step();
        Assert.Equal((float)(Math.Cos((double)(15 * (100f * 0.001f))) + 1.0) * 0.5f, picture.Opacity);
        _client.Now = 0;

        // The texture: one a second, one way.
        Assert.Equal(Vector2.Zero, textured.Offset);
        gadget.Run(9f);
        gadget.Step();
        gadget.Step();
        Assert.Equal(new Vector2(100f * 0.001f + 100f * 0.001f, 0f), textured.Offset);
        gadget.RunDimmed(false, 0f);
        Assert.Equal((false, Vector2.Zero, 0f), (gadget.Runs74, textured.Offset, picture.Light.X));
        gadget.RunDimmed(true, 2f);
        Assert.Equal((true, 2f, 0.35f), (gadget.Runs74, gadget.Speed70, picture.Light.X));
        gadget.RunDimmed(false, 0f);
        Assert.Equal((false, 1f), (gadget.Runs74, picture.Light.X));
        gadget.RunDimmed(true, 2f);
        EnbAllocations.None(300, () => gadget.Step());
        EnbGadget.Destroy(gadget);
        state.Destruct();
        Assert.Empty(_lines);
    }

    [Fact]
    public void AHundredBuffsLeaveNothing()
    {
        EnbBuffState state = default;
        state.Construct();
        for (int i = 0; i < 5; i++) Add(ref state, "source " + i, "+" + i, i, i, true);
        EnbBuffState one = default;
        one.Construct();
        Add(ref one, "only", "+1", 1, 1, true);
        var picture = new Picture();
        int blocks = 0, surfaces = 0;
        uint used = 0;
        for (int i = 0; i < 102; i++)
        {
            var gadget = New(picture, null, ref one, picture);
            gadget.Update(in state, 0);
            Assert.Equal(5, gadget.State88.Sources20.Count);
            EnbGadget.Destroy(gadget);
            Assert.True(gadget.State88.Sources20.First == null);
            if (i == 1) (blocks, surfaces, used) = (EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, Used);
        }
        Assert.Equal((blocks, surfaces, used, 1, 0), (EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, Used, picture.RefCount, picture.Parts.Count));
        Assert.Empty(_lines);
        // Without an object.
        var bare = new EnbBuffGadget(_client, null, in state, null, null, new EnbRenderLayer());
        Assert.Equal([0xA7], _lines);
        EnbGadget.Destroy(bare);
        Assert.Equal([0xA7, 0xB6], _lines);
        one.Destruct();
        state.Destruct();
        // The texts are shared and counted: only when all that have them are gone is a count that was forgotten seen.
        Round();
        Assert.Equal(Round(), Round());

        uint Round()
        {
            EnbBuffState own = default;
            own.Construct();
            Set(ref own.Name00, "Level 1");
            Add(ref own, "a source", "+1", 1, 1, true);
            Add(ref own, "another", "+2", 1, 1, true);
            EnbGadget.Destroy(New(picture, null, ref own));
            own.Destruct();
            return Used;
        }
    }

    [Fact]
    public void AnAreaIsWhereItsElementIs()
    {
        var element = new EnbDynamicRow(0);
        element.Place(new Vector2(10f, 20f), new Vector2(40f, 30f));
        var gadget = new EnbDynamicAreaGadget(element);
        gadget.GetBox(out var box);
        Assert.Equal((new Vector3(20f, 15f, 0f), new Vector3(30f, 5f, 0f), 0x55u), (box.Extent, box.Center, gadget.EventMask10));
        foreach (var (x, y, hit) in ((float, float, bool)[])[(10f, 0f, true), (50f, 0f, true), (9f, 0f, false), (51f, 0f, false), (30f, 20f, true), (30f, -10f, true), (30f, 21f, false), (30f, -11f, false)])
            Assert.Equal(hit, gadget.HitTest((x + 320f) / 640f, (240f - y) / 480f));
        Assert.False(gadget.HitTest(float.NaN, 0.5f));
        EnbGadget.Destroy(gadget);
        Assert.Equal(1, element.RefCount);
        element.ReleaseRef();
    }

    // ---- the slots ----

    private sealed class Render(EnbRenderObjClass? robj) : IEnbSlotRender
    {
        public int Refs = 1, Slots = -2, Shortcuts;
        public byte[]? Key;
        private byte[] _text = [0];
        public string Text { set => _text = Encoding.Latin1.GetBytes(value + "\0"); }
        public Vector3? Colour;
        public readonly List<string> Log = [];
        private readonly byte* _key = (byte*)EnbRetailHeap.AllocateMemory(0x20);
        public IEnbSlotData? Data08 => null;
        public EnbRenderObjClass? Object0C => robj;
        public int Slot20 => Slots;
        public byte* GetTooltip(ref EnbHeapString text)
        {
            if (Key is null) return null;
            fixed (byte* p = _text) text.Assign(p);
            Key.CopyTo(new Span<byte>(_key, 0x20));
            return _key;
        }
        public void Step(bool anew) => Log.Add("step " + anew);
        public bool GetColour(ref Vector3 colour)
        {
            if (Colour is not { } own) return false;
            colour = own;
            return true;
        }
        public void OnPress() => Log.Add("press");
        public void SetSlot(int slot) => Slots = slot;
        public void Slot30(uint value) => Log.Add("kind " + value);
        public void DropObject10() => Shortcuts++;
        public void AddToScene(IEnbSceneClass scene) { }
        public void RemoveFromScene() { }
        public void SetPosition(Vector3 place) { }
        public void AddRef() => Refs++;
        public void ReleaseRef()
        {
            if (--Refs == 0) EnbRetailHeap.FreeMemory(_key);
        }
    }

    private sealed class Listener : IEnbSlotListener
    {
        public readonly List<uint> Heard = [];
        public void OnSlotEvent(EnbSlotGadget gadget, ref EnbInputEvent e, uint events) => Heard.Add(events);
    }

    private sealed class Heard : IEnbGadgetListener
    {
        public readonly List<uint> Events = [];
        public void OnGadgetEvent(uint events, ref EnbInputEvent e, EnbGadget gadget) => Events.Add(events);
    }

    private static bool Send(EnbGadget gadget, uint events)
    {
        var e = new EnbInputEvent();
        return gadget.OnEvent(ref e, 0f, 0f, events);
    }

    [Fact]
    public void ASlotTellsItsWindowWhatTheMouseDoes()
    {
        var picture = new Picture();
        var render = new Render(picture);
        var window = new Listener();
        var gadget = new EnbSlotGadget(window, render);
        Assert.Equal((2, "Unused Slot", 0u, 0xE55u, picture), (render.Refs, TooltipOf(gadget), gadget.Flags2C & 0x40, gadget.EventMask10, gadget.Object30));
        Assert.Equal((1, null, -2), (gadget.Slot10(), gadget.AsShortcutSlot(), gadget.GetSlot()));
        gadget.SetSlot(3);
        Assert.Equal((3, 3, "Empty Slot"), (render.Slots, gadget.GetSlot(), TooltipOf(gadget)));
        var heard = new Heard();
        gadget.SetListener(heard);

        Assert.False(Send(gadget, 8));
        Assert.True(Send(gadget, 1));
        Assert.Equal((gadget, 0.35f), (EnbGadget.StickyLeft, picture.Light.X));
        Assert.Equal(["press"], render.Log);
        Assert.True(Send(gadget, 2));
        Assert.False(Send(gadget, 0x20)); // the other button is not held
        Assert.False(Send(gadget, 0x40));
        Assert.True(Send(gadget, 4));
        Assert.Equal((null, 1f), (EnbGadget.StickyLeft, picture.Light.X));
        Assert.False(Send(gadget, 4));
        Assert.Equal([1u, 2u, 4u], window.Heard);
        Assert.Equal([1u, 2u, 4u], heard.Events);
        gadget.Tells68 = false;
        Assert.True(Send(gadget, 0x10));
        Assert.True(Send(gadget, 0x40));
        Assert.Equal(3, window.Heard.Count);
        gadget.Tells68 = true;
        gadget.Listener60 = null;
        Assert.True(Send(gadget, 1));
        Assert.True(Send(gadget, 4));
        Assert.Equal([0xE1, 0xE1], _lines);
        gadget.SetEnabled(false);
        Assert.False(Send(gadget, 1));
        Assert.Equal((0.35f, false), (picture.Light.X, gadget.IsEnabled()));
        gadget.SetEnabled(true);
        Assert.Equal(1f, picture.Light.X);

        // The colour of what is in it.
        render.Colour = new Vector3(0.5f, 0.25f, 1f);
        Assert.Equal((new Vector3(0.5f, 0.25f, 1f), new Vector3(0.5f * 0.35f, 0.25f * 0.35f, 0.35f)), (gadget.GetPlainColour(), gadget.GetDimColour()));
        // And its tooltip.
        gadget.Slot20(0);
        Assert.Equal("Empty Slot", TooltipOf(gadget));
        (render.Key, render.Text) = ("ITEM\0"u8.ToArray(), "a beam");
        gadget.Slot20(0);
        Assert.Equal("An item: a beam", TooltipOf(gadget));
        uint used = Used;
        EnbAllocations.None(300, () => gadget.Slot20(0));
        Assert.Equal(used, Used);
        gadget.Step(false);
        Assert.Equal("step False", render.Log[^1]);
        _lines.Clear();
        gadget.SetTexture(null);
        Assert.Equal([0x109], _lines);
        EnbGadget.Destroy(gadget);
        Assert.Equal((1, -1, 1), (render.Refs, render.Slots, picture.RefCount));
        Assert.Equal([0x109], _lines);
        render.ReleaseRef();
    }

    [Fact]
    public void ASlotWithoutItsPartsSaysSo()
    {
        var gadget = new EnbSlotGadget(null, null);
        Assert.Equal([0x45, 0x46], _lines);
        _lines.Clear();
        gadget.Slot20(0);
        gadget.Step(true);
        gadget.SetSlot(1);
        Assert.Equal(-1, gadget.GetSlot());
        Assert.Null(gadget.GetData());
        Assert.Equal(new Vector3(0.35f), gadget.GetDimColour());
        EnbGadget.Destroy(gadget);
        Assert.Equal([0x8A, 0xEF, 0x62, 0x6E, 0x80, 0x62], _lines);
        _lines.Clear();
        var shortcut = new EnbShortcutSlotGadget(new Listener(), null, new EnbRenderLayer());
        Assert.Equal([0x46, 0x129], _lines);
        EnbGadget.Destroy(shortcut);
    }

    private sealed class Bar(bool forgets = true) : IEnbShortcutOwner
    {
        public int Removed;
        public void RemoveGadget(EnbRenderObjectGadget gadget)
        {
            Removed++;
            if (forgets) gadget.ClearShortcutOwner(this);
        }
    }

    [Fact]
    public void ASlotInTheShortcutBarBelongsToIt()
    {
        var render = new Render(new Picture()) { Key = "ITEM\0"u8.ToArray(), Text = "x" };
        var camera = new EnbCameraClass();
        var layer = new EnbRenderLayer();
        layer.SetCamera(camera);
        var gadget = new EnbShortcutSlotGadget(new Listener(), render, in layer);
        layer.Release();
        Assert.Same(camera, gadget.Layer38.Camera20);
        Assert.Equal((1, false, gadget), (render.Shortcuts, gadget.Slot88(), gadget.AsShortcutSlot()));
        var bar = new Bar();
        gadget.SetShortcutOwner(bar);
        Assert.Equal((true, "step True"), (gadget.Slot88(), render.Log[^1]));
        // The place that shows it has its tooltip while that is up.
        var place = new EnbShortcutGadget(null!, new Picture(), new EnbRenderLayer(), 0, 0);
        gadget.StepShortcut(place);
        Assert.True(place.GetTooltip() == null);
        Assert.Equal("step False", render.Log[^1]);
        place.Flags2C |= 0x100;
        gadget.StepShortcut(place);
        Assert.Equal("An item: x", TooltipOf(place));
        Assert.Empty(_lines);
        gadget.StepShortcut(null);
        gadget.SetShortcutOwner(bar);
        gadget.ClearShortcutOwner(bar);
        gadget.ClearShortcutOwner(bar);
        Assert.Equal([0x15F, 0x144, 0x153], _lines);
        gadget.SetShortcutOwner(bar);
        EnbGadget.Destroy(gadget);
        Assert.Equal((1, 1, 1), (bar.Removed, render.Refs, camera.RefCount));
        gadget = new EnbShortcutSlotGadget(new Listener(), render, new EnbRenderLayer());
        gadget.SetShortcutOwner(new Bar(false));
        EnbGadget.Destroy(gadget);
        Assert.Equal([0x15F, 0x144, 0x153, 0x138], _lines);
        EnbGadget.Destroy(place);
        render.ReleaseRef();
    }
}
