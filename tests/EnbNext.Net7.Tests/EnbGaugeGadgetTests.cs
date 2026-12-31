using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The gauges (gd_gauge.cpp) and the ring that shows the range in a slot (shortcut_range_gauge.cpp).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbGaugeGadgetTests : IDisposable
{
    private sealed class Grid() : EnbGridMapperClass(8f, 2, 0, 0, 0, 0);

    /// <summary>A part of a window: a mesh whose texture has one mapper, parts by name, a bone for what is put on it.</summary>
    private sealed class Part : EnbRenderObjClass
    {
        public readonly Dictionary<string, Part> Parts = [];
        public readonly EnbTextureMapperClass Mapper;
        public readonly List<(EnbRenderObjClass Object, int Bone)> Added = [];
        public readonly List<string> Asked = [];
        private readonly EnbMeshClass _mesh;
        private readonly EnbShareBuffer<Vector3> _positions = [default]; // held, so that no other array gets its place
        private EnbAABoxClass _box;
        public int Placed;

        public Part(EnbTextureMapperClass? mapper = null)
        {
            _positions.AddRef();
            var model = new EnbMeshModelClass { Name = "m", VertexCount = 1, Positions = _positions, Normals = [default] };
            model.CurrentMaterial.SetShader(0x000984C0, 0);
            var material = new EnbVertexMaterialClass();
            Mapper = mapper ?? new EnbLinearOffsetMapperClass(Vector2.One, Vector2.Zero, false, Vector2.One, 0, 0);
            Mapper.AddRef();
            material.Mappers[0] = Mapper;
            model.MaterialInfo.VertexMaterials.Add(material);
            _mesh = new EnbMeshClass { Model = model };
        }
        protected override void Destruct()
        {
            _mesh.ReleaseRef();
            _positions.ReleaseRef();
            foreach (var part in Parts.Values) part.ReleaseRef();
            foreach (var (added, _) in Added) added.ReleaseRef();
            base.Destruct();
        }
        public Vector2 Offset
        {
            get => new(((EnbLinearOffsetMapperClass)Mapper).UCurrent, ((EnbLinearOffsetMapperClass)Mapper).VCurrent);
            set => (((EnbLinearOffsetMapperClass)Mapper).UCurrent, ((EnbLinearOffsetMapperClass)Mapper).VCurrent) = (value.X, value.Y);
        }
        public EnbGridMapperClass Pictures => (EnbGridMapperClass)Mapper;
        /// <summary>The material was made its own, and so were the vertices.</summary>
        public bool Own => _mesh.Model!.MaterialInfo.VertexMaterials[0]!.Reserved64 != 0;
        public bool OwnVertices => _mesh.Model!.Positions != _positions;
        public override int GetClassId() => 5;
        public override EnbMaterialInfoClass GetMaterialInfo() => _mesh.GetMaterialInfo();
        public override int GetNumSubObjects() => 1;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            _mesh.AddRef();
            return _mesh;
        }
        public override EnbRenderObjClass Clone() => new Part();
        public override ref readonly EnbAABoxClass GetBoundingBox()
        {
            _box = new EnbAABoxClass { Center = new(Transform.M14, Transform.M24, Transform.M34), Extent = Vector3.One };
            return ref _box;
        }
        public override EnbRenderObjClass? GetSubObjectByName(ReadOnlySpan<char> name)
        {
            Asked.Add(name.ToString());
            if (!Parts.TryGetValue(name.ToString(), out var part)) return null;
            part.AddRef();
            return part;
        }
        public override int GetSubObjectBoneIndex(EnbRenderObjClass obj) => obj == this ? 1 : 7;
        public override bool AddSubObjectToBone(EnbRenderObjClass obj, int bone)
        {
            obj.AddRef();
            Added.Add((obj, bone));
            return true;
        }
        public override void SetTransform(in EnbMatrix3D m)
        {
            Placed++;
            base.SetTransform(in m);
        }
    }

    private sealed class Assets : EnbW3DAssetManager
    {
        public Func<string, EnbRenderObjClass?> Make = _ => null;
        public override EnbRenderObjClass? CreateRenderObj(ReadOnlySpan<char> name) => Make(name.ToString());
    }

    private sealed class Sound : IEnbRslSound
    {
        public int Count = 1, Ended;
        public void SetTransform(in EnbMatrix3D transform) { }
        public void Slot6C(int value) { }
        public void Slot70() { }
        public void SlotA0(int value) => Ended += value;
        public void SlotA4(int value) { }
        public void SlotAC(int value) { }
        public bool IsPlaying() => true;
        public void SlotE4(uint once) { }
        public void Release() => Count--;
        public void AddRef() => Count++;
    }

    private const float Full = 0.46f;

    private readonly EnbInterfaceTextTestSetup _setup = new();
    private readonly long _blocks = EnbMaterialBlocks.LiveOfThread;
    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;
    private readonly Assets _assets;
    private readonly List<int> _lines = [];
    private readonly List<Part> _parts = [];
    private readonly List<(string Name, int Kind, Sound Sound)> _sounds = [];

    public EnbGaugeGadgetTests()
    {
        EnbW3DAssetManager.Instance = _assets = new Assets { Dx8 = _setup.Dx8, FileFactory = _setup.Files };
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbRslSoundSystem.LoadAudioResource = (name, kind) =>
        {
            var sound = new Sound();
            _sounds.Add((Encoding.ASCII.GetString(name), kind, sound));
            return sound;
        };
        Pass(0);
    }

    public void Dispose()
    {
        EnbRslSoundSystem.LoadAudioResource = _soundsBefore;
        EnbRetailReport.DiagnosticManager = _reportBefore;
        foreach (var part in _parts) part.ReleaseRef();
        _setup.Dispose();
        Assert.All(_parts, part => Assert.True(part.Freed));
        Assert.Equal(_blocks, EnbMaterialBlocks.LiveOfThread);
    }

    private Part New(EnbTextureMapperClass? mapper = null)
    {
        var part = new Part(mapper);
        _parts.Add(part);
        return part;
    }

    /// <summary>A window with the parts of these names.</summary>
    private Part Window(params string[] names)
    {
        var window = New();
        foreach (string name in names) window.Parts[name] = new Part();
        return window;
    }

    private void Pass(uint milliseconds)
    {
        _setup.Dx8.PreviousTextureClock = _setup.Dx8.TextureClock;
        _setup.Dx8.TextureClock += milliseconds;
    }

    [Fact]
    public void AGaugeMovesItsTextureAsFarAsTheValue()
    {
        var window = Window("LOVE_BAR_01");
        var bar = window.Parts["LOVE_BAR_01"];
        bar.Offset = new(3f, 3f);
        var gadget = new EnbGaugeGadget(window, "LOVE_BAR_01");
        Assert.Equal((true, bar, 0f, true, true), (gadget.Present60, gadget.Object30, gadget.Value68, bar.Own, bar.OwnVertices));
        Assert.Equal(Vector2.Zero, bar.Offset);
        Assert.True(gadget.SetValue(0.5f));
        Assert.Equal(new Vector2(0f, 0.5f * Full), bar.Offset);
        // The same value: nothing is written.
        bar.Offset = new(9f, 9f);
        Assert.False(gadget.SetValue(0.5f));
        Assert.Equal(new Vector2(9f), bar.Offset);
        Assert.Equal(0.5f, gadget.ResetValue(0.5f));
        Assert.Equal(new Vector2(0f, 0.5f * Full), bar.Offset);
        // 0 to 1.
        Assert.True(gadget.SetValue(7f));
        Assert.Equal((1f, Full), (gadget.Value68, bar.Offset.Y));
        Assert.False(gadget.SetValue(1f));
        Assert.True(gadget.SetValue(-1f));
        Assert.Equal((0f, 0f), (gadget.Value68, bar.Offset.Y));
        gadget.SetValue(1f);
        Assert.True(gadget.SetValue(float.NaN));
        Assert.Equal(0f, gadget.Value68);
        Assert.Equal((1f, 0f, 0f), (gadget.ResetValue(2f), gadget.ResetValue(-2f), gadget.ResetValue(float.NaN)));
        // It flashes only with arrows.
        Vector3 position = default;
        float frame = 5f;
        Assert.Null(gadget.GetFlashObject(ref position, ref frame, false));
        Assert.Same(bar, gadget.GetFlashObject(ref position, ref frame, true));
        Assert.Empty(_lines);

        // Another object: asserted, and the gauge that is empty leaves the new texture as it is.
        var other = New();
        other.Offset = new(4f, 4f);
        gadget.SetObject(other);
        Assert.Equal((other, new Vector2(4f)), (gadget.Object30, other.Offset));
        Assert.Equal([0x65], _lines);
        gadget.SetValue(1f);
        gadget.SetObject(bar);
        Assert.Equal((0f, 0f), (gadget.Value68, bar.Offset.Y));
        gadget.SetObject(null);
        Assert.Equal((false, false, null), (gadget.Present60, gadget.Texture64.Present, gadget.Object30));
        // Without an object a value is not taken, but it can be set.
        Assert.False(gadget.SetValue(0.5f));
        Assert.Equal((0f, 0.5f, 0.5f), (gadget.Value68, gadget.ResetValue(0.5f), gadget.Value68));
        Assert.Equal([0x65, 0x65], _lines);
        EnbGadget.Destroy(gadget);
    }

    [Fact]
    public void AGaugeIsThePartWithTheNameOrTheObjectItself()
    {
        var window = Window("bar_0");
        var gadget = new EnbGaugeGadget(window, "bar_%d");
        Assert.Same(window.Parts["bar_0"], gadget.Object30);
        EnbGadget.Destroy(gadget);
        foreach (string? none in new[] { null, "" })
        {
            gadget = new EnbGaugeGadget(window, none);
            Assert.Same(window, gadget.Object30);
            Assert.Equal(3, window.RefCount);
            EnbGadget.Destroy(gadget);
            Assert.Equal(1, window.RefCount);
        }
        gadget = new EnbGaugeGadget(window, "elsewhere");
        Assert.Equal((false, null, -1f), (gadget.Present60, gadget.Object30, gadget.Value68));
        EnbGadget.Destroy(gadget);
        gadget = new EnbGaugeGadget(null, "bar_0");
        Assert.False(gadget.Present60);
        EnbGadget.Destroy(gadget);
        Assert.Empty(_lines);
        // Longer than the room for it: asserted, and looked for.
        window.Asked.Clear();
        EnbGadget.Destroy(new EnbGaugeGadget(window, new string('a', 32)));
        Assert.Empty(_lines);
        EnbGadget.Destroy(new EnbGaugeGadget(window, new string('a', 33)));
        Assert.Equal([0x41], _lines);
        Assert.Equal([new string('a', 32), new string('a', 33)], window.Asked);
        // Without a mapper that can be moved: reported, and again with every value.
        _lines.Clear();
        gadget = new EnbGaugeGadget(New(new Grid()), null);
        Assert.Equal([0x71, 0x80, 0x94], _lines);
        EnbGadget.Destroy(gadget);
    }

    [Fact]
    public void WhatWasLostIsSeenForAWhile()
    {
        var window = Window("hull_bar_0", "hull_bar_1");
        var (bar, trail) = (window.Parts["hull_bar_0"], window.Parts["hull_bar_1"]);
        trail.Offset = new(3f, 3f);
        var gadget = new EnbTrailingGaugeGadget(window, "hull_bar_%d");
        Assert.Equal((true, 0f, 0f, true, true), (gadget.Trail6C.Present, gadget.Value68, gadget.Shown70, trail.Own, trail.OwnVertices));
        Assert.Equal(0.0001f, gadget.Way74.Rate);
        Assert.Equal((Vector2.Zero, Vector2.Zero), (bar.Offset, trail.Offset));
        // It rises: both at once.
        Pass(100);
        Assert.True(gadget.SetValue(0.8f));
        Assert.Equal((0.8f * Full, 0.8f * Full, 0.8f), (bar.Offset.Y, trail.Offset.Y, gadget.Shown70));
        // It falls: the second one follows, a ten thousandth in a millisecond.
        Pass(1000);
        Assert.True(gadget.SetValue(0.5f));
        float shown = 0.8f - 1000f * 0.0001f;
        Assert.Equal((0.5f * Full, shown, shown * Full), (bar.Offset.Y, gadget.Shown70, trail.Offset.Y));
        Assert.False(gadget.SetValue(0.5f));
        shown -= 1000f * 0.0001f;
        Assert.Equal(shown, gadget.Shown70);
        Pass(5000);
        Assert.False(gadget.SetValue(0.5f));
        Assert.Equal((0.5f, 0.5f * Full, false), (gadget.Shown70, trail.Offset.Y, gadget.Way74.Active));
        // There, nothing is written.
        trail.Offset = new(9f, 9f);
        gadget.SetValue(0.5f);
        Assert.Equal(new Vector2(9f), trail.Offset);
        // It rises while the second one is on its way, but not above what that shows: the way ends at the new value.
        Pass(1000);
        gadget.SetValue(0.1f);
        gadget.SetValue(0.2f);
        Assert.Equal((true, 0.2f), (gadget.Way74.Active, gadget.Way74.Target));
        Pass(9000);
        gadget.SetValue(0.2f);
        Assert.Equal(0.2f, gadget.Shown70);
        // Something added to it.
        gadget.Added84 = 0.25f;
        gadget.SetValue(0.2f);
        Assert.Equal((0.2f + 0.25f, 0.2f), (gadget.Shown70, gadget.Value68));
        // A value that is just what is shown is a way too, as something is added.
        Pass(1000);
        Assert.True(gadget.SetValue(gadget.Shown70));
        Assert.Equal(0.2f + 1000f * 0.0001f, gadget.Way74.Current);
        Pass(9000);
        gadget.SetValue(0.2f);
        gadget.Added84 = 3f;
        gadget.SetValue(0.2f);
        Assert.Equal(1f, gadget.Shown70);
        gadget.Added84 = 0f;
        // Both at once.
        Assert.Equal(1f, gadget.ResetValue(4f));
        Assert.Equal((1f, 1f, Full, Full, false), (gadget.Value68, gadget.Shown70, bar.Offset.Y, trail.Offset.Y, gadget.Way74.Active));
        Assert.Equal(0.3f, gadget.ResetValue(0.3f));
        Assert.Equal(0.3f * Full, trail.Offset.Y);
        Pass(1000);
        gadget.SetValue(0.3f);
        Assert.Equal((0.3f, 0.3f), (gadget.Shown70, gadget.Way74.Current));
        EnbGadget.Destroy(gadget);
        Assert.Equal((1, 1), (bar.RefCount, trail.RefCount));

        // Without a second part, and without any.
        trail.Offset = new(9f, 9f);
        window.Parts["one0"] = bar;
        gadget = new EnbTrailingGaugeGadget(window, "one%d");
        Assert.True(gadget.SetValue(0.5f));
        Assert.False(gadget.SetValue(0.5f));
        Assert.Equal((0.5f, -1f, 0.5f), (gadget.ResetValue(0.5f), gadget.Shown70, gadget.Value68));
        Assert.Equal(new Vector2(9f), trail.Offset);
        EnbGadget.Destroy(gadget);
        window.Parts.Remove("one0");
        window.Asked.Clear();
        gadget = new EnbTrailingGaugeGadget(window, "none%d");
        Assert.Equal((false, -1f), (gadget.SetValue(0.5f), gadget.Value68));
        Assert.Equal(["none0"], window.Asked);
        EnbGadget.Destroy(gadget);
        Assert.Empty(_lines);
        window.Parts[new string('b', 33)] = bar;
        bar.AddRef();
        EnbGadget.Destroy(new EnbTrailingGaugeGadget(window, new string('b', 33)));
        Assert.Equal([0x41, 0x9D], _lines);
    }

    [Fact]
    public void TheRingShowsHowFarTheTargetIsFromTheRange()
    {
        var (slot, holder) = (New(), New());
        slot.SetContainer(holder);
        Part? ring = null;
        _assets.Make = name =>
        {
            Assert.Equal("if_targ", name);
            return ring = new Part(new Grid());
        };
        Pass(100);
        var gauge = new EnbShortcutRangeGauge(slot);
        Assert.Equal((ring, 7), holder.Added[0]);
        Assert.True(ring!.IsHidden());
        Assert.Equal((true, false), (ring.Own, ring.OwnVertices));
        Assert.Equal((-1, 0f, 0, 0), (gauge.Picture08, gauge.Angle0C, gauge.Told14, ring.Pictures.Direction));
        ring.SetPosition(new Vector3(1f, 2f, 3f));
        ring.Placed = 0;

        // Beyond twice the range: the first picture, no sound.
        gauge.Update(201f, 100f, 2, true);
        Assert.Equal((false, 0u, 0), (ring.IsHidden(), ring.Pictures.Frame, gauge.Told14));
        // From there to the range.
        gauge.Update(200f, 100f, 2, true);
        Assert.Equal((0u, 1), (ring.Pictures.Frame, gauge.Told14));
        gauge.Update(150f, 100f, 2, true);
        Assert.Equal((7u, 0, 0), (ring.Pictures.Frame, _sounds.Count, ring.Placed));
        gauge.Update(101f, 100f, 2, true);
        Assert.Equal(14u, ring.Pictures.Frame);
        // Within it, one it does not work on.
        gauge.Update(50f, 100f, 1, true);
        Assert.Equal((14u, 1, 0), (ring.Pictures.Frame, gauge.Told14, _sounds.Count));
        // One it works on: it turns, and a sound tells it, once.
        gauge.Update(100f, 100f, 2, true);
        Assert.Equal((15u, 0f, 2, 0), (ring.Pictures.Frame, gauge.Angle0C, gauge.Told14, ring.Placed));
        gauge.Update(25f, 100f, 2, true);
        float angle = 100f * 0.002f * 0.75f;
        Assert.Equal((angle, 1), (gauge.Angle0C, ring.Placed));
        var (cos, sin) = ((float)Math.Cos(-(double)angle), (float)Math.Sin(-(double)angle));
        Assert.Equal((cos, 0f - sin, 0f, 1f), (ring.Transform.M11, ring.Transform.M12, ring.Transform.M13, ring.Transform.M14));
        Assert.Equal((sin, cos, 0f, 2f), (ring.Transform.M21, ring.Transform.M22, ring.Transform.M23, ring.Transform.M24));
        Assert.Equal((0f, 0f, 1f, 3f), (ring.Transform.M31, ring.Transform.M32, ring.Transform.M33, ring.Transform.M34));
        var (name, kind, sound) = Assert.Single(_sounds);
        Assert.Equal(("weapon_range_green_1.wav", 1, 1, 0), (name, kind, sound.Count, sound.Ended));
        // A quarter of a turn is where it began.
        Pass(1000);
        gauge.Update(0f, 100f, 2, true);
        float further = 1000f * 0.002f + angle;
        Assert.Equal((float)((double)further % 1.5707963705062866), gauge.Angle0C);
        // Out of the range again: it turns back, a fifth less each time, and the sound ends.
        angle = gauge.Angle0C;
        gauge.Update(150f, 100f, 2, true);
        Assert.Equal((angle * 0.8f, 7u, 1), (gauge.Angle0C, ring.Pictures.Frame, gauge.Told14));
        Assert.Equal((0, 1, null), (sound.Count, sound.Ended, gauge.Sound10));
        for (int i = 0; i < 60; i++) gauge.Update(150f, 100f, 2, true);
        Assert.Equal((0f, 1f, 0f), (gauge.Angle0C, ring.Transform.M11, ring.Transform.M12));
        int placed = ring.Placed;
        gauge.Update(150f, 100f, 2, true);
        Assert.Equal(placed, ring.Placed);

        // Without telling.
        gauge.Told14 = 0;
        gauge.Update(150f, 100f, 2, false);
        gauge.Update(50f, 100f, 1, false);
        gauge.Update(50f, 100f, 2, false);
        Assert.Equal((0, 1), (gauge.Told14, _sounds.Count));
        // The sound ends beyond twice the range, and with the target.
        gauge.Update(50f, 100f, 2, true);
        gauge.Update(300f, 100f, 2, true);
        Assert.Equal((0, 0, 1), (gauge.Told14, _sounds[1].Sound.Count, _sounds[1].Sound.Ended));
        foreach (var (distance, range, target) in new[] { (50f, 100f, 0), (-1f, 100f, 2), (float.NaN, 100f, 2), (0f, 0f, 2), (0f, float.NaN, 2), (float.PositiveInfinity, float.PositiveInfinity, 2), (float.PositiveInfinity, 3e38f, 2) })
        {
            gauge.Update(50f, 100f, 2, true);
            Assert.False(ring.IsHidden());
            gauge.Update(distance, range, target, true);
            Assert.Equal((true, 0, null, 0), (ring.IsHidden(), gauge.Told14, gauge.Sound10, _sounds[^1].Sound.Count));
            Assert.True(float.IsFinite(gauge.Angle0C));
        }
        // It ends with a sound, and the ring stays on its bone.
        gauge.Update(50f, 100f, 2, true);
        gauge.Destroy();
        Assert.Equal((0, 1, 1, null), (_sounds[^1].Sound.Count, _sounds[^1].Sound.Ended, ring.RefCount, gauge.Ring00));
        Assert.Equal(2, ring.Mapper.RefCount);
        gauge.Update(50f, 100f, 2, true);
        Assert.Empty(_lines);
        slot.SetContainer(null);
    }

    [Fact]
    public void TheRingWithoutItsObjectOrItsPicturesIsReported()
    {
        var slot = New();
        var gauge = new EnbShortcutRangeGauge(slot);
        Assert.Equal([0x30], _lines);
        gauge.Update(50f, 100f, 2, true);
        Assert.Equal(0, gauge.Told14);
        gauge.Destroy();
        // The slot's object is in nothing: on itself. A mapper of another kind, and none that is one like it.
        foreach (EnbTextureMapperClass? mapper in new EnbTextureMapperClass?[] { null, new EnbAxisGridMapperClass(8f, 2, 0, 0, 2, 0, 0) })
        {
            _lines.Clear();
            Part? ring = null;
            _assets.Make = _ => ring = new Part(mapper);
            gauge = new EnbShortcutRangeGauge(slot);
            Assert.Equal((ring, 1), slot.Added[^1]);
            Assert.Equal([0x71, 0x9F], _lines);
            gauge.Update(50f, 100f, 1, false);
            gauge.Update(50f, 100f, 1, false);
            Assert.Equal([0x71, 0x9F, 0xA5], _lines);
            gauge.Destroy();
        }
    }

    [Fact]
    public void AStepOfThemAllocatesNothingAndAHundredLeaveNoBlock()
    {
        var window = Window("bar_0", "bar_1");
        _assets.Make = _ => new Part(new Grid());
        var sound = new Sound();
        EnbRslSoundSystem.LoadAudioResource = (_, _) => sound;
        var gadget = new EnbTrailingGaugeGadget(window, "bar_%d");
        var gauge = new EnbShortcutRangeGauge(window);
        Step();
        EnbNext.RetailRender.Tests.EnbAllocations.None(300, Step);
        gauge.Destroy();
        EnbGadget.Destroy(gadget);

        var slot = New();
        Round();
        long blocks = EnbMaterialBlocks.LiveOfThread;
        var refs = (window.RefCount, window.Parts["bar_0"].RefCount, window.Parts["bar_1"].RefCount, window.Parts["bar_0"].Mapper.RefCount);
        for (int i = 0; i < 100; i++) Round();
        Assert.Equal(refs, (window.RefCount, window.Parts["bar_0"].RefCount, window.Parts["bar_1"].RefCount, window.Parts["bar_0"].Mapper.RefCount));
        Assert.Equal(blocks, EnbMaterialBlocks.LiveOfThread);
        Assert.Empty(_lines);

        void Step()
        {
            Pass(10);
            gadget.SetValue(1f);
            gadget.SetValue(0.2f);
            gadget.SetValue(0.2f);
            gadget.ResetValue(0.7f);
            gauge.Update(20f, 100f, 2, true);
            gauge.Update(120f, 100f, 2, true);
            gauge.Update(20f, 100f, 0, true);
        }

        void Round()
        {
            EnbGadget.Destroy(new EnbTrailingGaugeGadget(window, "bar_%d"));
            EnbGadget.Destroy(new EnbGaugeGadget(window, "bar_0"));
            var ring = new EnbShortcutRangeGauge(slot);
            ring.Update(20f, 100f, 2, true);
            ring.Destroy();
            foreach (var (added, _) in slot.Added) added.ReleaseRef();
            slot.Added.Clear();
        }
    }
}
