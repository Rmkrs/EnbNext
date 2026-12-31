using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The slider (gd_slider.cpp, 0066DFC0..00670440) and the one of the slot windows (gd_inv_slider.cpp, 00669FB0..0066A4E0).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbSliderGadgetTests : IDisposable
{
    private static readonly List<string> s_log = [];

    /// <summary>A picture: an arrow, the thumb, or the window's object with its bones.</summary>
    private sealed class Picture(string name) : EnbRenderObjClass
    {
        public readonly string Name = name;
        public readonly Dictionary<string, (int Index, Vector3 Place)> Bones = [];
        public EnbRenderObjClass? Region;
        public int Level = 9;
        public (EnbHAnimClass? Anim, float Frame, int Mode) Played;
        public Vector3 Extent = new(9f, 5f, 0f);
        private EnbMeshClass? _mesh;
        private EnbAABoxClass _box;
        public bool OwnMaterial => _mesh!.Model!.MaterialInfo.VertexMaterials[0].Reserved64 != 0;
        public Vector3 Place => new(Transform.M14, Transform.M24, Transform.M34);
        public Vector3 Emissive => _mesh!.Model!.MaterialInfo.VertexMaterials[0].Material.Emissive is var e ? new(e.X, e.Y, e.Z) : default;
        public override int GetClassId() => 5;
        public override int GetNumSubObjects() => 1;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            if (_mesh is null)
            {
                var model = new EnbMeshModelClass { Name = "m", VertexCount = 1, Positions = [default], Normals = [default] };
                model.CurrentMaterial.SetShader(0x000984C0, 0);
                model.MaterialInfo.VertexMaterials.Add(new EnbVertexMaterialClass());
                _mesh = new EnbMeshClass { Model = model };
            }
            _mesh.AddRef();
            return _mesh;
        }
        public override EnbRenderObjClass Clone() => new Picture(Name + "'");
        protected override void Destruct()
        {
            _mesh?.ReleaseRef();
            _mesh = null;
            base.Destruct();
        }
        public override int GetStaticSortLevel() => Level;
        public override void SetStaticSortLevel(int level) => Level = level;
        public override int GetBoneIndex(ReadOnlySpan<char> name) => Bones.TryGetValue(name.ToString(), out var bone) ? bone.Index : 0;
        public override EnbMatrix3D GetBoneTransform(int index)
        {
            var at = EnbMatrix3D.Identity;
            foreach (var bone in Bones.Values)
                if (bone.Index == index) (at.M14, at.M24, at.M34) = (bone.Place.X, bone.Place.Y, bone.Place.Z);
            return at;
        }
        public override EnbRenderObjClass? GetSubObjectByName(ReadOnlySpan<char> name)
        {
            s_log.Add(name.ToString());
            Region?.AddRef();
            return Region;
        }
        public override void SetAnimation(EnbHAnimClass? anim, float frame, int playMode) => Played = (anim, frame, playMode);
        public override ref readonly EnbAABoxClass GetBoundingBox()
        {
            _box = new EnbAABoxClass { Center = Place, Extent = Extent };
            return ref _box;
        }
    }

    private sealed class Clip(string name) : EnbHAnimClass
    {
        public override string GetName() => name;
        public override int Load(EnbChunkLoadClass loader) => 0;
        public override int GetNumFrames() => 10;
        public override float GetFrameRate() => 30f;
        public override Vector3 GetTranslation(int pivot, float frame) => default;
        public override Quaternion GetOrientation(int pivot, float frame) => default;
        public override EnbMatrix3D GetTransform(int pivot, float frame) => new();
        public override bool GetVisibility(int pivot, float frame) => true;
        public override int GetNumPivots() => 1;
        public override bool IsNodeMotionPresent(int pivot) => false;
    }

    private sealed class Assets : EnbW3DAssetManager
    {
        public readonly HashSet<string> Missing = [];
        public readonly Dictionary<string, Picture> Made = [];
        public Clip? Anim;
        public override EnbHAnimClass? GetHAnim(ReadOnlySpan<char> name)
        {
            if (Missing.Contains(name.ToString())) return null;
            return Anim = new Clip(name.ToString());
        }
        public override EnbRenderObjClass? CreateRenderObj(ReadOnlySpan<char> name)
            => Missing.Contains(name.ToString()) ? null : Made[name.ToString()] = new Picture(name.ToString());
    }

    private sealed class View(EnbSimpleSceneClass scene) : IEnbGadgetView
    {
        private EnbRenderLayer _layer = new() { Scene1C = scene };
        public Vector2 Size40 => default;
        public ref readonly EnbRenderLayer Layer00 => ref _layer;
        public IEnbSceneClass? GetScene() => _layer.Scene1C;
    }

    private sealed class Listener : IEnbGadgetListener
    {
        public readonly List<uint> Events = [];
        public void OnGadgetEvent(uint events, ref EnbInputEvent e, EnbGadget gadget) => Events.Add(events);
    }

    private sealed class Dragged : EnbGadget
    {
        public int Answer;
        public Dragged() : base(0) { }
        public override int Slot10() => Answer;
    }

    private sealed class Slots(int count) : IEnbSlotData
    {
        public int Refs = 1, Count = count;
        public nuint SignalKey { get; } = EnbSignalMap.NewKey(0x20);
        public int GetSlotCount() => Count;
        public void AddRef() => Refs++;
        public void ReleaseRef() => Refs--;
    }

    private sealed class SlotWindow(Slots? slots) : IEnbSlotWindow
    {
        public readonly List<(uint, uint)> Pages = [];
        public IEnbSlotData? SlotData98 => slots;
        public void SetPageByNotch(uint notch, uint size) => Pages.Add((notch, size));
    }

    private readonly EnbInterfaceTextTestSetup _setup = new();
    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;
    private readonly EnbInputEvent _eventBefore = EnbGadget.LastEvent;
    private readonly List<int> _lines = [];
    /// <summary>The addresses of the texts that were reported.</summary>
    private readonly List<uint> _names = [];
    private readonly Assets _assets;
    private readonly EnbSimpleSceneClass _scene = new();
    private readonly Picture _window = new("window");
    private readonly Listener _listener = new();
    private readonly List<int> _notches = [];
    private uint _now = 5000;
    private readonly long _blocks = EnbMaterialBlocks.LiveOfThread;

    public EnbSliderGadgetTests()
    {
        s_log.Clear();
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, text) =>
        {
            _lines.Add(line);
            _names.Add(text);
        };
        EnbRslSoundSystem.LoadAudioResource = static (name, kind) =>
        {
            s_log.Add(Encoding.ASCII.GetString(name) + " " + kind);
            return null;
        };
        EnbW3DAssetManager.Instance = _assets = new Assets { Dx8 = _setup.Dx8, FileFactory = _setup.Files };
        EnbTimerOrigin.Reset(() => _now);
        EnbTimerOrigin.GetMilliseconds();
        EnbGadget.LastEvent = default;
        EnbGadget.StickyLeft = EnbGadget.StickyRight = null;
        _window.Bones["slider_01_min"] = (3, new Vector3(-100f, 50f, 1f));
        _window.Bones["slider_01_max"] = (4, new Vector3(100f, 50f, 2f));
        _window.Bones["slider_12_min"] = (5, new Vector3(30f, 80f, 0f));
        _window.Bones["slider_12_max"] = (6, new Vector3(30f, -80f, 0f));
    }

    public void Dispose()
    {
        EnbGadget.StickyLeft = EnbGadget.StickyRight = null;
        EnbGadget.LastEvent = _eventBefore;
        EnbTimerOrigin.Reset();
        EnbRslSoundSystem.LoadAudioResource = _soundsBefore;
        EnbRetailReport.DiagnosticManager = _reportBefore;
        _setup.Dispose();
        _window.ReleaseRef();
        // What a test made it let go again.
        Assert.Equal((true, _blocks), (_window.Freed, EnbMaterialBlocks.LiveOfThread));
    }

    private Picture Thumb(bool lies = true) => _assets.Made[lies ? "slider_hor" : "slider_vert"];
    private Picture Min(bool lies = true) => _assets.Made[lies ? "slider_lt" : "slider_up"];
    private Picture Max(bool lies = true) => _assets.Made[lies ? "slider_rt" : "slider_dn"];

    /// <summary>One that lies from -100 to 100 at 50, arrows of 16, 10 with 2 seen: the values 0..8, the thumb 33.6 long.</summary>
    private EnbSliderGadget Lying(float count = 10f, float seen = 2f)
    {
        var slider = new EnbSliderGadget(false, in new View(_scene).Layer00);
        slider.SetListener(_listener);
        slider.Attach(_window, true, 1);
        slider.SetRange(count, seen, false);
        Listen(slider);
        s_log.Clear();
        return slider;
    }

    private void Listen(EnbSliderGadget slider)
        => EnbSignalMap.Interface.Connect<EnbGadgetSliderEvent>(slider.SignalKey, _notches, static (object target, ref EnbGadgetSliderEvent e, nuint _, object? _) => ((List<int>)target).Add(e.Notch));

    private void Destroy(EnbSliderGadget slider)
    {
        EnbSignalMap.Interface.Disconnect<EnbGadgetSliderEvent>(slider.SignalKey, _notches, static (object target, ref EnbGadgetSliderEvent e, nuint _, object? _) => ((List<int>)target).Add(e.Notch));
        EnbGadget.Destroy(slider);
    }

    private static bool Hit(EnbSliderGadget slider, float x, float y) => slider.HitTest((x + 320f) / 640f, (240f - y) / 480f);

    private bool Send(EnbSliderGadget slider, uint events, float x, float y, ushort key = 1)
    {
        var e = new EnbInputEvent { Key = key };
        return slider.OnEvent(ref e, (x + 320f) / 640f, (240f - y) / 480f, events);
    }

    [Fact]
    public void ANewOneIsEmpty()
    {
        var slider = new EnbSliderGadget(true);
        Assert.Equal((0x1077u, true, -1, -1, 0f), (slider.EventMask10, slider.PastEnd124, slider.MinBone78, slider.MaxBone7C, slider.Value_D4));
        Assert.Equal((1, null), (_scene.RefCount, slider.Layer38.Scene1C));
        Assert.False(slider.HitTest(0.5f, 0.5f));
        Assert.Equal(0u, slider.OutsideTime100);
        slider.Attach(null, true, 1);
        Assert.Empty(_lines);
        Assert.False(slider.Layout(true));
        slider.PlaceThumb();
        Assert.Equal([0x2DD, 0x356], _lines);
        EnbGadget.Destroy(slider);
        slider = new EnbSliderGadget(false, in new View(_scene).Layer00);
        Assert.Same(_scene, slider.Layer38.Scene1C);
        EnbGadget.Destroy(slider);
        Assert.Equal(1, _scene.RefCount);
    }

    [Fact]
    public void ItLiesBetweenTwoBonesOfTheWindow()
    {
        var slider = Lying();
        Assert.Equal((3, 4, 16f, true), (slider.MinBone78, slider.MaxBone7C, slider.ArrowLength80, slider.Horizontal84));
        Assert.Equal((-100f, 42f, 100f, 58f), (slider.Left_A4, slider.Bottom_A8, slider.Right_AC, slider.Top_B0));
        Assert.Equal((50f, -84f, 84f, 168f), (slider.Across_A0, slider.WayStart_B4, slider.WayEnd_B8, slider.WayLength_BC));
        Assert.Equal((new Vector3(-100f, 50f, 0f), new Vector3(100f, 50f, 0f)), (Min().Place, Max().Place));
        Assert.Equal((10f, 8f, 2f), (slider.Count_C0, slider.Largest_C4, slider.Seen_C8));
        float length = 2f / 10f * 168f;
        Assert.Equal((length, 168f - length, -84f), (slider.ThumbLength_CC, slider.Room_D0, slider.ThumbPlace_DC));
        Assert.Equal(((EnbHAnimClass?)_assets.Anim, length - 16f, 0), Thumb().Played);
        Assert.Equal("slider_hor.slider_hor-1", _assets.Anim!.GetName());
        Assert.True(Thumb().OwnMaterial && Min().OwnMaterial && Max().OwnMaterial);
        // The thumb in front of the window's object, the arrows beside the thumb.
        Assert.Equal((8, 8, 8), (Thumb().Level, Min().Level, Max().Level));
        // The window and, as nothing else is there for the wheel, the window again.
        Assert.Equal((3, 3, 1, 1, 1), (_window.RefCount, Thumb().RefCount + 1, Min().RefCount, Max().RefCount, _assets.Anim.RefCount));
        Assert.Same(Thumb(), slider.Object30);
        Assert.Same(_window, slider.WheelRegion70);
        slider.SetValue(4f, false);
        Assert.Equal(new Vector3(0.5f * (168f - length) - 84f, 50f, 0f), Thumb().Place);

        // Nothing moved: nothing is done, unless asked.
        Min().SetPosition(Vector3.One);
        Assert.False(slider.Layout(false));
        Assert.Equal(Vector3.One, Min().Place);
        for (int i = 0; i < 6; i++)
        {
            string bone = i < 3 ? "slider_01_min" : "slider_01_max";
            var (index, place) = _window.Bones[bone];
            place[i % 3] += 1f;
            _window.Bones[bone] = (index, place);
            Assert.True(slider.Layout(false));
            Assert.False(slider.Layout(false));
        }
        Assert.Equal((new Vector3(-99f, 51f, 2f), new Vector3(101f, 51f, 3f)), (slider.MinPlace88, slider.MaxPlace94));
        _window.Bones["slider_01_max"] = (4, new Vector3(151f, 51f, 3f));
        slider.Layout(false);
        Assert.Equal((218f, 2f / 10f * 218f), (slider.WayLength_BC, slider.ThumbLength_CC));

        var (thumb, min, max, anim) = (Thumb(), Min(), Max(), _assets.Anim);
        slider.Attach(null, true, 1);
        Assert.Equal((1, null, null, null, 1), (_window.RefCount, slider.Object30, slider.Slider60, slider.WheelRegion70, anim.RefCount));
        Assert.Equal((true, true, true), (thumb.Freed, min.Freed, max.Freed));
        // A new one lets the old animation go.
        slider.Attach(_window, true, 1);
        Assert.Equal((0, 1), (anim.RefCount, _assets.Anim.RefCount));
        anim = _assets.Anim;
        Destroy(slider);
        Assert.Equal(0, anim.RefCount);
        Assert.Empty(_lines);
    }

    [Fact]
    public void ItStandsWithTheFirstValueOnTop()
    {
        var region = new Picture("region");
        _window.Region = region;
        var slider = new EnbSliderGadget(false, in new View(_scene).Layer00);
        slider.Attach(_window, false, 12);
        Assert.Equal(["slider_12_regio"], s_log);
        Assert.Same(region, slider.WheelRegion70);
        Assert.Equal("slider_vert.slider_vert-1", _assets.Anim!.GetName());
        slider.SetRange(4f, 1f, false);
        Assert.Equal((5, 6, 8f), (slider.MinBone78, slider.MaxBone7C, slider.ArrowLength80));
        Assert.Equal((26f, -80f, 34f, 80f), (slider.Left_A4, slider.Bottom_A8, slider.Right_AC, slider.Top_B0));
        Assert.Equal((30f, 72f, -72f, 144f), (slider.Across_A0, slider.WayStart_B4, slider.WayEnd_B8, slider.WayLength_BC));
        Assert.Equal((new Vector3(30f, 80f, 0f), new Vector3(30f, -80f, 0f)), (Min(false).Place, Max(false).Place));
        Assert.Equal((36f, 108f, 3f), (slider.ThumbLength_CC, slider.Room_D0, slider.Largest_C4));
        slider.SetValue(1f, false);
        Assert.Equal((36f, new Vector3(30f, 36f, 0f)), (slider.ThumbPlace_DC, Thumb(false).Place));
        Thumb(false).SetHidden(true);
        Assert.True(Hit(slider, 30f, 20f));
        Assert.Equal(4, slider.Part_E0);
        Thumb(false).SetHidden(false);
        // The parts from the top: the upper arrow, before the thumb, the thumb, behind it, the lower arrow.
        (float, int)[] parts = [(80f, 1), (72.5f, 1), (72f, 2), (36.5f, 2), (36f, 3), (0.5f, 3), (0f, 4), (-71.5f, 4), (-72f, 5), (-80f, 5)];
        foreach (var (y, part) in parts)
        {
            Assert.True(Hit(slider, 30f, y));
            Assert.Equal((y, part), (slider.MouseY_F0, slider.Part_E0));
        }
        Assert.False(Hit(slider, 30f, 80.5f));
        Assert.False(Hit(slider, 30f, -80.5f));
        Assert.False(Hit(slider, 25.5f, 0f));
        Assert.False(Hit(slider, 34.5f, 0f));
        // The bones the other way round give the same.
        (_window.Bones["slider_12_min"], _window.Bones["slider_12_max"]) = ((5, new Vector3(30f, -80f, 0f)), (6, new Vector3(30f, 80f, 0f)));
        Assert.True(slider.Layout(false));
        Assert.Equal((-80f, 80f, 144f), (slider.Bottom_A8, slider.Top_B0, slider.WayLength_BC));
        EnbGadget.Destroy(slider);
        Assert.Equal((1, 1), (region.RefCount, _window.RefCount));
        Assert.Empty(_lines);
    }

    [Fact]
    public void AMissingPartIsReportedAndItStaysWithoutAnObject()
    {
        (string, int, uint)[] parts = [("slider_hor.slider_hor-1", 0xB0, 0x00B8D484), ("slider_hor", 0xB1, 0x00B8D47C), ("slider_rt", 0xB2, 0x00B8D470), ("slider_lt", 0xB3, 0x00B8D464)];
        foreach (var (name, line, text) in parts)
        {
            _assets.Missing.Clear();
            _assets.Missing.Add(name);
            _lines.Clear();
            _names.Clear();
            var slider = new EnbSliderGadget(false);
            slider.Attach(_window, true, 1);
            Assert.Equal([line], _lines);
            Assert.Equal([text], _names);
            Assert.Equal((null, null), (slider.Slider60, slider.Object30));
            EnbGadget.Destroy(slider);
            Assert.Equal(1, _window.RefCount);
        }
        // Bones that are not there have the number 0.
        _assets.Missing.Clear();
        _lines.Clear();
        var last = new EnbSliderGadget(false);
        last.Attach(_window, true, 7);
        Assert.Equal([0x95, 0x99], _lines);
        EnbGadget.Destroy(last);
        // The wheel works in the object that holds the window's.
        var holder = new Picture("holder");
        _window.Container = holder;
        last = new EnbSliderGadget(false);
        last.Attach(_window, true, 1);
        Assert.Same(holder, last.WheelRegion70);
        Assert.Equal(2, holder.RefCount);
        EnbGadget.Destroy(last);
        Assert.Equal((1, 1), (holder.RefCount, _window.RefCount));
    }

    [Fact]
    public void AWayShorterThanOneIsNone()
    {
        _window.Bones["slider_01_max"] = (4, new Vector3(-70f, 50f, 0f));
        var slider = Lying();
        // From -100 to -70 with two arrows of 16: the way is -2; retail takes half of it off, not on.
        Assert.Equal((0f, -83f, -83f), (slider.WayLength_BC, slider.WayStart_B4, slider.WayEnd_B8));
        Assert.Equal((16f, 0f), (slider.ThumbLength_CC, slider.Room_D0));
        Assert.True(Thumb().IsHidden() && Min().IsHidden() && Max().IsHidden());
        Assert.Equal((-99f, -67f), (Min().Place.X, Max().Place.X));
        // 13 long: the arrows without the thumb; 14: all.
        _window.Bones["slider_01_max"] = (4, new Vector3(-55f, 50f, 0f));
        slider.Layout(false);
        Assert.Equal((13f, true, false, false, true), (slider.WayLength_BC, Thumb().IsHidden(), Min().IsHidden(), Max().IsHidden(), slider.Works108));
        _window.Bones["slider_01_max"] = (4, new Vector3(-54f, 50f, 0f));
        slider.Layout(false);
        Assert.Equal((14f, false), (slider.WayLength_BC, Thumb().IsHidden()));
        Destroy(slider);
        // One that stands.
        _window.Bones["slider_12_max"] = (6, new Vector3(30f, 66f, 0f));
        slider = new EnbSliderGadget(false);
        slider.Attach(_window, false, 12);
        Assert.Equal((0f, 71f, 71f), (slider.WayLength_BC, slider.WayStart_B4, slider.WayEnd_B8));
        EnbGadget.Destroy(slider);
    }

    [Fact]
    public void WhatIsSeenOfHowManyMakesTheRange()
    {
        var slider = Lying();
        slider.SetValue(8f, false);
        slider.SetRange(5f, 2f, false);
        Assert.Equal((3f, 3f), (slider.Largest_C4, slider.Value_D4));
        // All is seen: one value, everything hidden.
        slider.SetRange(1f, 2f, false);
        Assert.Equal((2f, 2f, 0f, 0f, 168f, 0f), (slider.Count_C0, slider.Seen_C8, slider.Largest_C4, slider.Value_D4, slider.ThumbLength_CC, slider.Room_D0));
        Assert.True(Thumb().IsHidden() && Min().IsHidden() && !slider.Works108);
        Assert.False(Hit(slider, 0f, 50f));
        // The same again: nothing, as a value that is changed by hand shows.
        slider.SetRange(2.5f, 2f, false);
        slider.Largest_C4 = 77f;
        slider.SetRange(2.5f, 2f, false);
        Assert.Equal(77f, slider.Largest_C4);
        slider.SetRange(2.5f, 2f, true);
        Assert.Equal(0.5f, slider.Largest_C4);
        // A thumb is 16 at least.
        slider.SetRange(1000f, 2f, false);
        Assert.Equal((16f, 152f, 0f), (slider.ThumbLength_CC, slider.Room_D0, Thumb().Played.Frame));
        slider.SetRange(1000f, 0.00005f, false);
        Assert.Equal((1000f, 0f, 16f, 998f), (slider.Count_C0, slider.Seen_C8, slider.ThumbLength_CC, slider.Largest_C4));
        slider.SetRange(0.00005f, 3f, false);
        Assert.Equal((0f, 0f, 168f, 0f, 998f), (slider.Count_C0, slider.Seen_C8, slider.ThumbLength_CC, slider.Room_D0, slider.Largest_C4));
        Destroy(slider);
        slider = new EnbSliderGadget(true);
        slider.Attach(_window, true, 1);
        slider.SetRange(5f, 2f, false);
        Assert.Equal(6f, slider.Largest_C4);
        EnbGadget.Destroy(slider);
    }

    [Fact]
    public void AnotherWholeNumberSoundsAndIsSent()
    {
        var slider = Lying();
        slider.SetValue(0.75f, false);
        Assert.Empty(_notches);
        Assert.NotEqual(-84f, Thumb().Place.X);
        slider.SetValue(1.25f, false);
        slider.SetValue(1.25f, false);
        slider.SetValue(99f, false);
        slider.SetValue(-3f, false);
        Assert.Equal([1, 8, 0], _notches);
        Assert.Equal(["slider_bar_1.wav 2", "slider_bar_1.wav 2", "slider_bar_1.wav 2"], s_log);
        Assert.Equal((0f, 0), (slider.Value_D4, slider.Notch_D8));
        Thumb().SetPosition(Vector3.One);
        slider.SetValue(0f, false);
        Assert.Equal(Vector3.One, Thumb().Place);
        slider.SetValue(0f, true);
        Assert.Equal(-84f, Thumb().Place.X);
        Destroy(slider);
    }

    [Fact]
    public void TheMouseIsOnOneOfItsParts()
    {
        var slider = Lying(4f, 1f);
        slider.SetValue(1f, false);
        // The way -84..84, the thumb 42 long at -42.
        Assert.Equal((42f, -42f), (slider.ThumbLength_CC, slider.ThumbPlace_DC));
        (float, int)[] parts = [(-100f, 1), (-84.5f, 1), (-84f, 2), (-42.5f, 2), (-42f, 3), (-0.5f, 3), (0f, 4), (83.5f, 4), (84f, 5), (100f, 5)];
        foreach (var (x, part) in parts)
        {
            Assert.True(Hit(slider, x, 50f));
            Assert.Equal((x, 50f, part), (slider.MouseX_EC, slider.MouseY_F0, slider.Part_E0));
        }
        Thumb().SetHidden(true);
        Assert.True(Hit(slider, -20f, 50f));
        Assert.Equal(4, slider.Part_E0);
        uint inside = slider.OutsideTime100;
        _now += 10;
        foreach (var (x, y) in new[] { (-100.5f, 50f), (100.5f, 50f), (0f, 41.5f), (0f, 58.5f) })
        {
            Assert.False(Hit(slider, x, y));
            Assert.Equal(0, slider.Part_E0);
        }
        Assert.Equal(inside + 10, slider.OutsideTime100);
        _now += 10;
        Assert.True(Hit(slider, 0f, 42f));
        Assert.True(Hit(slider, 0f, 58f));
        Assert.Equal(inside + 10, slider.OutsideTime100);
        slider.SetEnabled(false);
        Assert.False(Hit(slider, 0f, 50f));
        Assert.True(Thumb().IsHidden() && Max().IsHidden());
        slider.SetEnabled(true);
        Assert.True(Hit(slider, 0f, 50f));
        Destroy(slider);
    }

    [Fact]
    public void TheWheelWorksInItsRegion()
    {
        var region = new Picture("region") { Extent = new Vector3(20f, 10f, 0f) };
        region.SetPosition(new Vector3(200f, -100f, 0f));
        _window.Region = region;
        var slider = Lying();
        slider.SetValue(4f, false);
        _notches.Clear();
        EnbGadget.LastEvent.Key = 0x102;
        Edges(200f, -100f, 20f, 10f);
        Hit(slider, 200f, -100f);
        Assert.Equal(6, slider.Part_E0);
        Assert.True(Send(slider, 0x1000, 200f, -100f, 0x102));
        Assert.True(Send(slider, 0x1000, 200f, -100f, 0x102));
        EnbGadget.LastEvent.Key = 0x101;
        Assert.True(Hit(slider, 200f, -100f));
        Assert.True(Send(slider, 0x1000, 200f, -100f, 0x101));
        Assert.Equal([5, 6, 5], _notches);
        Assert.Equal([0x1000, 0x1000, 0x1000], _listener.Events);
        Assert.Empty(_lines);
        Assert.False(Send(slider, 0x1000, 200f, -100f, 1));
        Assert.Equal([0x1DF], _lines);
        Assert.Equal(3, _listener.Events.Count);
        // A box of its own in place of the region's.
        Assert.True(slider.SetWheelBox(new EnbAABoxClass { Center = new Vector3(-150f, -15f, 0f), Extent = new Vector3(5f, 15f, 0f) }, true));
        Assert.False(Hit(slider, 200f, -100f));
        Edges(-150f, -15f, 5f, 15f);
        // Neither: nothing.
        slider.HasWheelBox109 = false;
        slider.WheelRegion70 = null;
        Assert.False(Hit(slider, 200f, -100f));
        region.ReleaseRef();
        Destroy(slider);

        void Edges(float x, float y, float w, float h)
        {
            Assert.True(Hit(slider, x - w, y - h));
            Assert.True(Hit(slider, x + w, y + h));
            Assert.False(Hit(slider, x - w - 0.5f, y));
            Assert.False(Hit(slider, x + w + 0.5f, y));
            Assert.False(Hit(slider, x, y - h - 0.5f));
            Assert.False(Hit(slider, x, y + h + 0.5f));
        }
    }

    [Fact]
    public void AHeldArrowStepsAtOnceThenAfterHalfASecondThenFaster()
    {
        var slider = Lying();
        Hit(slider, 90f, 50f);
        Assert.True(Send(slider, 1, 90f, 50f));
        Assert.Same(slider, EnbGadget.StickyLeft);
        Assert.Same(Max(), slider.Pressed104);
        Assert.Equal((2, slider.GetDimColour()), (Max().RefCount, Max().Emissive));
        Assert.Equal(1f, slider.Value_D4);
        Held(499, 1f);
        Held(1, 2f);
        Held(99, 2f);
        Held(1, 3f);
        // Beside the arrow it waits.
        Hold(0f, 200f);
        _now += 500;
        Hold(0f, 200f);
        Assert.Equal(3f, slider.Value_D4);
        Held(0, 4f);
        Assert.True(Send(slider, 4, 90f, 50f));
        Assert.Null(EnbGadget.StickyLeft);
        Assert.Null(slider.Pressed104);
        Assert.Equal((1, Vector3.One), (Max().RefCount, Max().Emissive));
        // The other arrow, with the right button.
        EnbGadget.EventFlags = 0;
        Hit(slider, -90f, 50f);
        Assert.True(Send(slider, 0x10, -90f, 50f));
        Assert.Same(slider, EnbGadget.StickyRight);
        Assert.Same(Min(), slider.Pressed104);
        Assert.Equal(3f, slider.Value_D4);
        Assert.True(Send(slider, 0x40, -90f, 50f));
        Assert.Null(EnbGadget.StickyRight);
        Assert.Equal((1, Vector3.One), (Min().RefCount, Min().Emissive));
        // One that ends with an arrow held.
        Hit(slider, -90f, 50f);
        Send(slider, 1, -90f, 50f);
        var min = Min();
        Destroy(slider);
        Assert.True(min.Freed);
        Assert.Empty(_lines);

        void Hold(float x, float y) => Assert.True(Send(slider, 2, x, y));
        void Held(uint ms, float value)
        {
            _now += ms;
            Hold(90f, 50f);
            Assert.Equal(value, slider.Value_D4);
        }
    }

    [Fact]
    public void BesideTheThumbItGoesByWhatIsSeen()
    {
        var slider = Lying(40f, 4f);
        slider.SetValue(20f, false);
        Hit(slider, 80f, 50f);
        Assert.Equal(4, slider.Part_E0);
        Send(slider, 1, 80f, 50f);
        Assert.Equal((24f, null), (slider.Value_D4, slider.Pressed104));
        Send(slider, 4, 80f, 50f);
        Hit(slider, -80f, 50f);
        Assert.Equal(2, slider.Part_E0);
        Send(slider, 1, -80f, 50f);
        Assert.Equal(20f, slider.Value_D4);
        Send(slider, 4, -80f, 50f);
        // An arrow that is still held as another part is pressed: reported and let go.
        Max().AddRef();
        slider.Pressed104 = Max();
        Send(slider, 1, -80f, 50f);
        Assert.Equal([0x1B4], _lines);
        Assert.Equal((1, null), (Max().RefCount, slider.Pressed104));
        // Off: nothing at all.
        Send(slider, 4, -80f, 50f);
        int events = _listener.Events.Count;
        slider.SetEnabled(false);
        Assert.False(Send(slider, 1, -80f, 50f));
        Assert.Equal(events, _listener.Events.Count);
        Destroy(slider);
    }

    [Fact]
    public void TheThumbGoesWithTheMouse()
    {
        var slider = Lying(4f, 1f);
        // 42 long, 126 of room for 3: 42 for each.
        Hit(slider, -80f, 50f);
        Send(slider, 1, -80f, 50f);
        Assert.Equal((3, 4f, 0f), (slider.PressedPart_E4, slider.PressedOffset_F8, slider.Value_D4));
        Send(slider, 2, -38f, 50f);
        Assert.Equal((1f, -42f), (slider.Value_D4, slider.ThumbPlace_DC));
        Send(slider, 2, -17f, 58f);
        Assert.Equal(1.5f, slider.Value_D4);
        // Up to 32 beside the slider it goes on; further away the value from before comes back.
        Send(slider, 2, 4f, 90f);
        Assert.Equal(2f, slider.Value_D4);
        foreach (var (x, y) in new[] { (4f, 90.5f), (4f, 9.5f), (-132.5f, 50f), (132.5f, 50f) })
        {
            Send(slider, 2, x, y);
            Assert.Equal(0f, slider.Value_D4);
            Send(slider, 2, 4f, 10f);
            Assert.Equal(2f, slider.Value_D4);
        }
        Send(slider, 2, 132f, 50f);
        Assert.Equal(3f, slider.Value_D4);
        Send(slider, 2, -132f, 50f);
        Assert.Equal(0f, slider.Value_D4);
        Send(slider, 4, 0f, 50f);
        slider.SetValue(1f, false);
        Hit(slider, -20f, 50f);
        Send(slider, 1, -20f, 50f);
        Send(slider, 2, 22f, 50f);
        Assert.Equal(2f, slider.Value_D4);
        Send(slider, 2, 22f, 200f);
        Assert.Equal(1f, slider.Value_D4);
        Send(slider, 4, 0f, 50f);
        // No room: 0.
        slider.Room_D0 = 0f;
        slider.Value_D4 = 2f;
        slider.MoveThumbToMouse();
        Assert.Equal(0f, slider.Value_D4);
        Destroy(slider);

        slider = new EnbSliderGadget(false, in new View(_scene).Layer00);
        slider.Attach(_window, false, 12);
        slider.SetRange(4f, 1f, false);
        Hit(slider, 30f, 70f);
        Send(slider, 1, 30f, 70f);
        Assert.Equal((3, -2f), (slider.PressedPart_E4, slider.PressedOffset_F8));
        Send(slider, 2, 30f, 34f);
        Assert.Equal((1f, 36f), (slider.Value_D4, slider.ThumbPlace_DC));
        Send(slider, 4, 30f, 34f);
        EnbGadget.Destroy(slider);
    }

    [Fact]
    public void AThingThatIsDraggedOverItForASecondMovesTheThumb()
    {
        var slider = Lying(4f, 1f);
        var item = new Dragged { Answer = 1 };
        EnbGadget.StickyLeft = item;
        Hit(slider, 0f, 200f);
        _now += 1000;
        Assert.True(Hit(slider, 0f, 50f));
        Assert.Equal(0f, slider.Value_D4);
        _now += 1;
        item.Answer = 0;
        Hit(slider, 0f, 50f);
        Assert.Equal(0f, slider.Value_D4);
        item.Answer = 1;
        Hit(slider, 90f, 50f);
        Assert.Equal(0f, slider.Value_D4);
        slider.SetValue(1f, false);
        Hit(slider, -90f, 50f);
        Assert.Equal(1f, slider.Value_D4);
        slider.SetValue(0f, false);
        EnbGadget.StickyLeft = slider;
        Hit(slider, 0f, 50f);
        Assert.Equal(0f, slider.Value_D4);
        EnbGadget.StickyLeft = item;
        Assert.True(Hit(slider, 0f, 50f));
        Assert.Equal(2f, slider.Value_D4);
        EnbGadget.StickyLeft = null;
        EnbGadget.Destroy(item);
        Destroy(slider);
    }

    [Fact]
    public void ThePartUnderTheMouseFlashesOrTheOneAskedFor()
    {
        var slider = Lying(4f, 1f);
        Assert.Null(Flash(out var place, out float frame));
        Assert.Equal((Vector3.Zero, 7f), (place, frame));
        slider.Part_E0 = 1;
        Assert.Same(Min(), Flash(out place, out frame));
        Assert.Equal((new Vector3(-100f, 50f, 0f), 7f), (place, frame));
        slider.Part_E0 = 5;
        Assert.Same(Max(), Flash(out place, out _));
        Assert.Equal(100f, place.X);
        slider.Part_E0 = 3;
        Assert.Same(Thumb(), Flash(out place, out frame));
        Assert.Equal((-84f, 42f - 16f), (place.X, frame));
        // Hidden: the one asked for, and that is forgotten when the mouse is on it.
        slider.FlashPart_E8 = 5;
        Thumb().SetHidden(true);
        Assert.Same(Max(), Flash(out _, out _));
        slider.Part_E0 = 5;
        Max().SetHidden(true);
        Assert.Null(Flash(out _, out _));
        Assert.Equal(0, slider.FlashPart_E8);
        Max().SetHidden(false);
        slider.Part_E0 = 2;
        slider.AddToLayer();
        Assert.True(slider.FlashMaxArrow());
        Assert.Equal(5, slider.FlashPart_E8);
        Assert.Same(Max(), slider.Flash20.Object0);
        slider.RemoveFromLayer();
        Destroy(slider);
        _lines.Clear();

        // Asked for before it has its parts: nothing flashes, and that is reported.
        _names.Clear();
        slider = new EnbSliderGadget(false, in new View(_scene).Layer00);
        Assert.True(slider.FlashMaxArrow());
        Assert.False(slider.Flash20.Present);
        slider.Part_E0 = 1;
        Assert.Null(Flash(out place, out frame));
        slider.Part_E0 = 3;
        Assert.Null(Flash(out place, out frame));
        Assert.Equal((Vector3.Zero, 7f), (place, frame));
        Assert.Equal([0, 0, 0, 0, 0], _lines);
        // The right arrow; the left one and it; the thumb and it.
        Assert.Equal([0x00B8D470u, 0x00B8D464, 0x00B8D470, 0x00B8D47C, 0x00B8D470], _names);
        EnbGadget.Destroy(slider);

        EnbRenderObjClass? Flash(out Vector3 at, out float f)
        {
            at = Vector3.One;
            f = 7f;
            return slider.GetFlashObject(ref at, ref f, false);
        }
    }

    [Fact]
    public void TheArrowsGoIntoTheSceneWithTheThumb()
    {
        var manager = new EnbGadgetListManager();
        var slider = Lying();
        slider.AddToList(manager, 1);
        Assert.Equal((_scene, _scene, _scene), (Thumb().PeekScene(), Min().PeekScene(), Max().PeekScene()));
        slider.RemoveFromList(manager);
        Assert.Equal((null, null, null), (Thumb().PeekScene(), Min().PeekScene(), Max().PeekScene()));
        // One that ends while it is shown takes its arrows out as well.
        slider.AddToList(manager, 1);
        var (min, max) = (Min(), Max());
        slider.RemoveFromList(manager);
        slider.AddToLayer();
        Destroy(slider);
        Assert.True(min.Freed && max.Freed);
        Assert.Equal(1, _scene.RefCount);
    }

    [Fact]
    public void TheSlotWindowsSliderHasANotchForARow()
    {
        var slots = new Slots(17);
        var window = new SlotWindow(slots);
        var slider = new EnbInventorySliderGadget(window, in new View(_scene).Layer00);
        Assert.Equal((2, false), (slots.Refs, slider.PastEnd124));
        slider.Attach(_window, false, 12);
        Assert.Empty(window.Pages);
        slider.SetSlots(2, 4);
        // It stands: the 4 columns are a notch's slots, 2 rows are seen; 17 slots are 5 rows.
        Assert.Equal((4, 2, 17), (slider.SlotsPerNotch130, slider.VisibleNotches134, slider.SlotCount138));
        Assert.Equal((5f, 2f, 3f), (slider.Count_C0, slider.Seen_C8, slider.Largest_C4));
        Assert.Equal([(0u, 4u)], window.Pages);
        slider.SetValue(1.5f, false);
        slider.SetValue(1.4f, false);
        Assert.Equal([(0u, 4u), (2u, 4u), (1u, 4u)], window.Pages);
        // The change 2 of its list, and no other, shows the slots again.
        window.Pages.Clear();
        Change(1);
        Assert.Empty(window.Pages);
        Change(2);
        Assert.Equal([(1u, 4u)], window.Pages);
        // The mouse counts them again; the same number: nothing.
        window.Pages.Clear();
        Assert.True(slider.HitTest(350f / 640f, 0.5f));
        Assert.Empty(window.Pages);
        slots.Count = 16;
        slider.HitTest(0f, 0f);
        Assert.Equal((4f, 16, 1), (slider.Count_C0, slider.SlotCount138, window.Pages.Count));
        slider.Attach(_window, true, 1);
        slider.SetSlots(2, 4);
        Assert.Equal((2, 4), (slider.SlotsPerNotch130, slider.VisibleNotches134));
        Assert.Empty(_lines);
        slider.SetSlots(0, 4);
        slider.SetSlots(1, 0);
        slider.Attach(null, true, 1);
        slider.CountSlots(true);
        slider.SetSlots(2, 4);
        slider.Window128 = null;
        slider.SetSlots(2, 4);
        Assert.Equal([0x6D, 0x6E, 0x6A, 0x5B, 0x5A], _lines);
        slider.Window128 = window;
        slider.Attach(_window, true, 1);
        slider.Window128 = null;
        slider.CountSlots(true);
        Assert.Equal(0x6C, _lines[^1]);
        slider.SlotsPerNotch130 = 0;
        Assert.Equal(1, EnbSlotSignals.Map.SlotCount(slots.SignalKey));
        EnbGadget.Destroy(slider);
        Assert.Equal((1, 0), (slots.Refs, EnbSlotSignals.Map.SlotCount(slots.SignalKey)));

        _lines.Clear();
        EnbGadget.Destroy(new EnbInventorySliderGadget(null));
        EnbGadget.Destroy(new EnbInventorySliderGadget(new SlotWindow(null)));
        Assert.Equal([0x22, 0x25], _lines);
        EnbSignalMap.FreeKey(slots.SignalKey);

        void Change(int kind)
        {
            var e = new EnbSlotDataChangeEvent { Kind = kind };
            EnbSlotSignals.Map.Emit(slots.SignalKey, slots, ref e);
        }
    }

    [Fact]
    public void AStepOfItAllocatesNothing()
    {
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        var slider = new EnbSliderGadget(false, in new View(_scene).Layer00);
        slider.Attach(_window, true, 1);
        slider.SetRange(10f, 2f, false);
        _window.Bones.Clear();
        Step();
        EnbAllocations.None(1000, () => Step());
        EnbGadget.Destroy(slider);

        void Step()
        {
            Hit(slider, 90f, 50f);
            Send(slider, 1, 90f, 50f);
            Send(slider, 2, 90f, 50f);
            Send(slider, 4, 90f, 50f);
            slider.SetValue(0f, false);
            slider.Layout(false);
        }
    }
}
