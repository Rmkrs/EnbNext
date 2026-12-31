using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Xunit.Abstractions;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The controls of the windows of a character: a field with a puller, the choices of a part, the colour of a place on a palette, and the person or the ship in a window
/// (ship_pip.cpp).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbLooksControlsTests(ITestOutputHelper output)
{
    private sealed class View : EnbClientView
    {
        public readonly EnbCharacterViewTests.Mouse Mouse = new();
        public override IEnbInterfaceMouse? GetMouse() => Mouse;
    }

    private sealed class Window(EnbUiView view) : EnbInterfaceWindow(view, view.GetScene(), 0x84);

    /// <summary>A gadget with a box.</summary>
    private sealed class Spot(EnbAABoxClass box) : EnbGadget(0)
    {
        public override void GetBox(out EnbAABoxClass to) => to = box;
    }

    /// <summary>Something with a sphere.</summary>
    private sealed class Thing : EnbRenderObjClass
    {
        public EnbSphereClass Room = new() { Center = new Vector3(1f, 2f, 3f), Radius = 10f };
        public override ref readonly EnbSphereClass GetBoundingSphere() => ref Room;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
    }

    /// <summary>A mouse that can be put somewhere.</summary>
    private sealed class Pointer : EnbMouseHandler
    {
        private float _x, _y;
        public override void GetPosition(out float x, out float y) => (x, y) = (_x, _y);
        public override void SetPosition(float x, float y) => (_x, _y) = (x, y);
    }

    private sealed class Stage(Rig rig, View view, EnbShipPip pip) 
    {
        public Rig Rig => rig;
        public View View => view;
        public EnbShipPip Pip => pip;
        public void Mouse(uint events, float x, float y, bool answer = true)
        {
            var e = new EnbInputEvent();
            EnbGadget.EventFlags = events; // as the manager's step leaves it for Capture
            Assert.Equal(answer, pip.OnEvent(ref e, x, y, events));
        }
        public Vector3 Eye => new(pip.Camera38!.Transform.M14, pip.Camera38.Transform.M24, pip.Camera38.Transform.M34);
        public Vector3 Looks => pip.Camera38!.Transform.RotateVector(new Vector3(0f, 0f, -1f));
    }

    private static void With(int kind, Action<Stage> body) => EnbCharacterViewTests.With(rig =>
    {
        EnbInputHandlers.Mouse = new Pointer();                    // the rig puts the old one back
        var view = new View();
        view.InitializeClientViewRenderResources();
        var window = new Window(view);
        var sort = new EnbLocalInterfaceSort(window);
        var pip = new EnbShipPip(kind);
        Assert.True(pip.Init(view));
        pip.Place(new Vector2(200f, 100f), new Vector2(-20f, 50f), 7);
        pip.SetLights(1);
        rig.Pass(100);
        body(new Stage(rig, view, pip));
        EnbGadget.StickyLeft = EnbGadget.StickyRight = null;
        EnbGadget.Destroy(pip);
        sort.Close();
        window.SetView(null, false);
        window.Release();
        view.ReleaseClientViewRenderResources();
        view.Destroy();
    });

    private static void Near(Vector3 expected, Vector3 actual, float within = 1e-3f) => Assert.True((expected - actual).Length() <= within, $"{expected} expected, {actual}");

    [Fact]
    public void A_puller_goes_to_the_middle_of_its_field()
    {
        var field = EnbLooksField.Empty;
        Assert.Equal((null, null, false, 0.5f), (field.Gadget00, field.Puller04, field.Drags08, field.Value0C));
        field.MoveToGadget();
        field.Release();
        var spot = new Spot(new EnbAABoxClass { Center = new Vector3(10f, -20f, 5f), Extent = new Vector3(3f, 4f, 0f) });
        field.Gadget00 = spot;
        field.MoveToGadget();
        var puller = new Thing();
        puller.AddRef();
        field.Puller04 = puller;
        var at = EnbMatrix3D.Identity;
        (at.M11, at.M34) = (2f, 9f);
        puller.SetTransform(in at);
        var scene = new EnbSimpleSceneClass();
        puller.AddToScene(scene);
        field.MoveToGadget();
        Assert.Equal((2f, 10f, -20f, 9f), (puller.Transform.M11, puller.Transform.M14, puller.Transform.M24, puller.Transform.M34));
        field.Release();
        Assert.Equal((1, null, null, 0x200u), (puller.RefCount, field.Gadget00, field.Puller04, spot.Flags2C & 0x200));
        Assert.Null(puller.Scene);
        puller.ReleaseRef();
        scene.ReleaseRef();
    }

    [Fact]
    public void The_choices_go_round_through_none()
    {
        var picture = new Thing();
        EnbGadget.Destroy(new Spot(default));   // the first gadget of a process makes the texts of all tooltips (an ini, four blocks), which stay
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        var choices = new EnbLooksChoices(picture, "a"u8, default, "EAR"u8, true) { Count20 = 3 };
        Assert.Equal((2, 0, true), (picture.RefCount, choices.Chosen18, choices.Hundreds1C));
        Assert.True(choices.Texture10 == null && choices.Model0C[0] == 'a' && choices.Model0C[1] == 0 && choices.Text14[2] == 'R' && choices.Text14[3] == 0);
        List<int> seen = [];
        for (int i = 0; i < 5; i++, choices.Next()) seen.Add(choices.Chosen18);
        for (int i = 0; i < 5; i++, choices.Previous()) seen.Add(choices.Chosen18);
        Assert.Equal([0, 1, 2, 3, 0, 1, 0, 3, 2, 1], seen);
        choices.Arrow00 = new Spot(default);
        choices.Arrow04 = new Spot(default);
        var (first, second) = (choices.Arrow00, choices.Arrow04);
        choices.Release();
        Assert.Equal((1, null, null, null), (picture.RefCount, choices.Picture08, choices.Arrow00, choices.Arrow04));
        Assert.Equal(0x400u, (first.Flags2C & 0x200) + (second.Flags2C & 0x200));
        Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        picture.ReleaseRef();
    }

    [Fact]
    public void As_many_as_are_installed_can_be_chosen() => EnbCharacterViewTests.With(rig =>
    {
        var picture = new Thing();
        int Of(string? model, string? texture, bool hundreds)
        {
            var choices = new EnbLooksChoices(picture, model is null ? default : System.Text.Encoding.ASCII.GetBytes(model), texture is null ? default : System.Text.Encoding.ASCII.GetBytes(texture), default, hundreds);
            choices.Count();
            int count = choices.Count20;
            choices.Release();
            return count;
        }
        bool Has(string name)
        {
            if (rig.Files.GetFile(name) is not { } file) return false;
            bool there = file.IsAvailable(0);
            rig.Files.ReturnFile(file);
            return there;
        }
        int Files(string first, string last)
        {
            int n = 0;
            while (Has($"{first}{n + 1:00}{last}") || last == ".tga" && Has($"{first}{n + 1:00}.dds")) n++;
            return n;
        }
        bool before = EnbMeshModelClass.PriGradientFix;
        List<string> said = [];
        foreach (string part in (string[])["hair", "beard", "GOGGLE", "ear"])
            foreach (string who in (string[])["AMT", "AFJ", "AMP"])
            {
                int count = Of(who + part, null, false);
                said.Add($"{who}{part} {count}");
                Assert.Equal(Files(who + part, ".w3d"), count);
            }
        int bodies = Of("AMTBODY", null, true), tattoos = Of(null, "atattoo", false);
        output.WriteLine(string.Join(", ", said) + $"; bodies {bodies}, tattoos {tattoos}");
        Assert.Equal((Files("AMTBODY", "00.w3d"), Files("atattoo", ".tga")), (bodies, tattoos));
        Assert.True(bodies > 0 && tattoos > 3);
        Assert.Contains(said, s => s.StartsWith("AMThair") && !s.EndsWith(" 0"));
        Assert.Equal(tattoos, Of("AMThair", "atattoo", false));    // the textures count, not the models
        Assert.Equal((0, 0), (Of("nothing", null, false), Of(null, "nothing", false)));
        Assert.Equal((before, 1), (EnbMeshModelClass.PriGradientFix, picture.RefCount));
        // What was asked for is let go again.
        var tattoo = EnbW3DAssetManager.Instance!.GetTexture("atattoo01.tga", 0, 0, true)!;
        int count01 = tattoo.RefCount;
        Of(null, "atattoo", false);
        Assert.Equal(count01, tattoo.RefCount);
        tattoo.ReleaseRef();
        Of("AMThair", null, false);
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        int handles = EnbManagedHandles.Live;
        Of("AMThair", null, false);
        Assert.Equal((blocks, handles), (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbManagedHandles.Live));
        picture.ReleaseRef();
    });

    private sealed class Palette(string? name) : EnbRenderObjClass
    {
        public bool Bare;
        public override EnbMaterialInfoClass GetMaterialInfo()
        {
            if (Bare) return default;
            var info = new EnbMaterialInfoClass();
            if (name is null) return info;
            var texture = EnbW3DAssetManager.Instance!.GetTexture(name, 1, 0, true)!;
            info.Textures.Add(texture);                            // it takes the reference
            return info;
        }
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
    }

    [Fact]
    public void A_palette_gives_the_colour_of_a_place() => EnbCharacterViewTests.With(rig =>
    {
        var palette = new Palette("fa_avatar_color.tga");
        EnbLooksPicture.GetColour(palette, 0f, 0f);
        var texture = EnbW3DAssetManager.Instance!.GetTexture("fa_avatar_color.tga", 1, 0, true)!;
        Assert.True(texture.Loaded);
        var surface = texture.GetSurfaceLevel(0);
        var (format, width, height) = surface.GetDescription();
        int size = EnbSurfaceClass.BytesPerPixel(format);
        output.WriteLine($"format {format}, {width} x {height}");
        var bits = surface.Lock(out int pitch).ToArray();
        surface.Unlock();
        Vector3 At(int x, int y) => EnbSurfaceClass.ColourOf(format, bits.AsSpan(y * pitch + x * size));
        HashSet<Vector3> seen = [];
        for (int i = 0; i < 40; i++)
        {
            float x = i * 0.025f, y = (i * 7 % 40) * 0.025f;
            var colour = EnbLooksPicture.GetColour(palette, x, y);
            Assert.Equal(At((int)(width * x), (int)(height * y)), colour);
            Assert.InRange(MathF.Max(colour.X, MathF.Max(colour.Y, colour.Z)), 0f, 1f);
            seen.Add(colour);
        }
        Assert.True(seen.Count > 10, seen.Count + " colours");
        Assert.Equal(At(width - 1, height - 1), EnbLooksPicture.GetColour(palette, 1f, 5f));
        surface.ReleaseRef();
        int count = texture.RefCount;
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        EnbLooksPicture.GetColour(palette, 0.5f, 0.5f);
        Assert.Equal((count, blocks), (texture.RefCount, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks()));
        texture.ReleaseRef();
        Assert.Empty(rig.Said);
        Assert.Equal(Vector3.Zero, EnbLooksPicture.GetColour(new Palette(null) { Bare = true }, 0f, 0f));
        Assert.Equal(Vector3.Zero, EnbLooksPicture.GetColour(new Palette(null), 0f, 0f));
        Assert.Equal([$"{0x16D}", $"{0x16F}"], rig.Said);
    });

    [Fact]
    public void The_colour_of_each_format()
    {
        static Vector3 Of(int format, params byte[] bits) => EnbSurfaceClass.ColourOf(format, bits) * 255f;
        for (int format = 1; format < 4; format++) Near(new Vector3(30f, 20f, 10f), Of(format, 10, 20, 30, 40));
        Near(new Vector3(0xF8, 0, 0), Of(4, 0, 0xF8));
        Near(new Vector3(0, 0xFC, 0), Of(4, 0xE0, 7));
        Near(new Vector3(0, 0, 0xF8), Of(4, 0x1F, 0));
        Near(new Vector3(0xF8, 0, 0), Of(6, 0, 0xFC));             // the first bit is not of the red
        Near(new Vector3(0, 0xF8, 0), Of(6, 0xE0, 3));
        Near(new Vector3(0, 0, 0xF8), Of(6, 0x1F, 0x80));
        Near(new Vector3(0x20, 0x30, 0x40), Of(7, 0x34, 0xF2));
        Assert.Equal(Vector3.Zero, Of(5, 255, 255));
        Assert.Equal(new Vector3(1f, 1f, 1f), EnbSurfaceClass.ColourOf(2, [255, 255, 255, 0]));
    }

    [Fact]
    public void A_point_of_the_world_on_the_picture()
    {
        var camera = new EnbCameraClass();
        camera.SetProjectionBounds(new Vector2(-0.5f, -0.25f), new Vector2(1.5f, 0.25f));    // 2 wide, 0.5 high
        var at = EnbMatrix3D.Identity;
        (at.M14, at.M34) = (1f, 10f);
        camera.SetTransform(in at);
        Near(new Vector3(0.15f, -0.8f, -10f), EnbLooksPicture.Project(camera, new Vector3(4f, 4f, 0f)));
        Near(new Vector3(-0.3f, 1.6f, 5f), EnbLooksPicture.Project(camera, new Vector3(4f, 4f, 15f)));
        Near(new Vector3(-15000f, 80000f, 1e-4f), EnbLooksPicture.Project(camera, new Vector3(4f, 4f, 10f)), 1f);
        camera.ReleaseRef();
    }

    [Theory]
    [InlineData(0f, 0f, 0.4f, 0f, 30f, 0f, -1f, 0f)]         // the eye goes the other way
    [InlineData(0f, 0f, 0f, 0.4f, 30f, 1f, 0f, 0f)]
    [InlineData(-0.4f, 0f, 0.4f, 0f, 60f, 0f, -1f, 0f)]
    [InlineData(0.8f, 0f, 0.8f, 0f, 0f, 0f, 0f, 0f)]
    public void A_ball_is_turned_by_the_hand_on_it(float x0, float y0, float x1, float y1, float degrees, float ax, float ay, float az)
    {
        var q = EnbShipPip.Trackball(x0, y0, x1, y1, 0.8f);
        double half = degrees * Math.PI / 360;
        Assert.Equal(Math.Cos(half), q.W, 3);
        Near(new Vector3(ax, ay, az) * (float)Math.Sin(half), new Vector3(q.X, q.Y, q.Z));
    }

    /// <summary>Far beside the ball its place is on a hyperbola: 0.32 / 1.6 high there; the way is longer than the ball is wide, so it is half a turn.</summary>
    [Fact]
    public void Beside_the_ball()
    {
        var q = EnbShipPip.Trackball(0f, 0f, 1.6f, 0f, 0.8f);
        Assert.Equal(0f, q.W, 3);
        Near(new Vector3(0f, -1f, 0f), new Vector3(q.X, q.Y, q.Z));
        q = EnbShipPip.Trackball(1f, 0f, 1.2f, 0f, 0.8f);          // from 0.32 to 0.32 / 1.2
        double t = Math.Sqrt(0.04 + Math.Pow(0.32 - 0.32 / 1.2, 2)) / 1.6;
        Assert.Equal(Math.Sqrt(1 - t * t), q.W, 4);
        Assert.Equal(-t, q.Y, 3);
    }

    [Fact]
    public void A_person_is_seen_from_the_front() => With(EnbShipPip.Person, s =>
    {
        var pip = s.Pip;
        var thing = new Thing();
        var hold = pip.ParentD4!.GetBoneTransform("NewShipScale");
        var away = EnbMatrix3D.Identity;
        (away.M14, away.M24) = (50f, 60f);
        thing.SetTransform(in away);                              // where it was does not matter
        pip.SetObject(thing);
        Assert.Equal((30f, 7.5f, 30f, 3), (pip.FarthestAC, pip.NearestB0, pip.DistanceB4, thing.RefCount));
        Assert.Equal(new Vector3(1f, 2f, 3f), pip.Centre58);
        Near(new Vector3(30f, 0f, 2.5f), s.Eye);
        Near(new Vector3(-1f, 0f, 0f), s.Looks);
        // Its middle is where the camera looks.
        pip.ParentD4!.ValidateTransform();
        pip.ParentD4.UpdateSubObjectTransforms();
        var bone = pip.ParentD4.GetBoneTransform("NewShipScale");
        Near(new Vector3(hold.M14, hold.M24, hold.M34) - new Vector3(1f, 2f, 3f), new Vector3(bone.M14, bone.M24, bone.M34));
        Assert.Same(pip.ParentD4, thing.Container);
        // The scene in the view, in the layer it was given, and both lights in it.
        var entry = s.View.GetSortList()!.PipScenes.Find(pip.Scene3C!)!.Value!;
        Assert.Equal((pip.Camera38, 50000f, 7u), (entry.Camera, entry.PolyBudget, entry.Level));
        Assert.Equal((pip.Scene3C, pip.Scene3C, pip.Scene3C), (pip.Light4C!.Scene, pip.Light50!.Scene, pip.ParentD4.Scene));
        Assert.Equal((false, Vector3.Zero), (pip.Scene3C!.FogEnabled, pip.Scene3C.Ambient));
        // From near.
        pip.NearDC = true;
        pip.ResetOffset();
        pip.ResetView();
        Assert.Equal((7.5f, new Vector2(0f, 4f)), (pip.DistanceB4, pip.OffsetCC));
        Near(new Vector3(7.5f, 0f, 4f), s.Eye);
        pip.TakeOut();
        Assert.Equal((1, null, null, null, 0), (thing.RefCount, pip.Object54, pip.Light4C.Scene, pip.Light50.Scene, s.View.GetSortList()!.PipScenes.Count));
        Assert.Null(thing.Container);
        thing.ReleaseRef();
        Assert.Empty(s.Rig.Said);
    });

    [Fact]
    public void A_tall_person_is_seen_higher() => With(EnbShipPip.Person, s =>
    {
        var person = new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(0, 0, 0), 1, 1, null);
        s.Pip.NearDC = true;
        s.Pip.SetObject(person);
        Assert.InRange(person.F234, 5f, 9f);
        Assert.Equal(4f + (person.F234 - 7.3f), s.Pip.OffsetCC.Y, 5);
        Assert.Equal(person.GetBoundingSphere().Radius * 0.75f, s.Pip.DistanceB4, 4);
        s.Pip.TakeOut();
        person.ReleaseRef();
    });

    /// <summary>What a player does in the window of a new character: the person stands there and turns, then gets other hair, another colour, another beard.</summary>
    [Fact]
    public void A_person_that_turns_makes_nothing_and_a_new_look_little() => With(EnbShipPip.Person, s =>
    {
        var pip = s.Pip;
        long a = GC.GetAllocatedBytesForCurrentThread();
        var person = new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(0, 0, 0), 1, 1, null);
        long made = GC.GetAllocatedBytesForCurrentThread() - a;
        a = GC.GetAllocatedBytesForCurrentThread();
        var second = new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(0, 1, 0), 1, 1, null);
        long again = GC.GetAllocatedBytesForCurrentThread() - a;
        pip.SetObject(person);
        person.SetF204(1);                                        // who shows a person lets it move
        void Frame()
        {
            s.Rig.Pass(16);
            person.AnimateFrame();
            pip.TurnB8 = new Vector2(1f, 0f);
            pip.Step();
            s.View.Render(true);
        }
        // Its own movements begin with a few objects each; those are not of this window.
        float moved = 0f;
        long Quiet(int frames)
        {
            long most = 0;
            var start = person.F2BC!.GetBoneTransform("K_HEAD");
            for (int i = 0; i < frames; i++)
            {
                var before = (person.FC0[0], person.FC0[1], EnbNativeBlock.MadeByThread);
                long at = GC.GetAllocatedBytesForCurrentThread();
                Frame();
                long bytes = GC.GetAllocatedBytesForCurrentThread() - at;
                if (before == (person.FC0[0], person.FC0[1], EnbNativeBlock.MadeByThread)) most = Math.Max(most, bytes);
                var head = person.F2BC.GetBoneTransform("K_HEAD");
                moved = MathF.Max(moved, new Vector3(head.M14 - start.M14, head.M24 - start.M24, head.M34 - start.M34).Length());
            }
            return most;
        }
        for (int i = 0; i < 60; i++)
        {
            Thread.Sleep(1);                                       // the loader's turn
            Frame();
        }
        Assert.Equal(0, Quiet(300));
        Assert.True(moved > 0.001f, "it stands still");
        output.WriteLine($"its head moved {moved}");
        var palette = new Palette("fa_avatar_color.tga");
        long Of(Action change)
        {
            change();
            for (int i = 0; i < 20; i++) Frame();
            long at = GC.GetAllocatedBytesForCurrentThread();
            change();
            long bytes = GC.GetAllocatedBytesForCurrentThread() - at;
            for (int i = 0; i < 20; i++) Frame();
            return bytes;
        }
        int n = 0;
        Span<byte> red = stackalloc byte[12];
        byte[] colour = [.. red];
        long hair = Of(() => person.SetHair(1 + n++ % 5, true)), beard = Of(() => person.SetBeard(1 + n++ % 3, true));
        long hue = Of(() =>
        {
            var c = EnbLooksPicture.GetColour(palette, n++ * 0.1f % 1f, 0.5f);
            System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(colour, c.X);
            person.SetHairColour(colour, 0);
        });
        long bare = Of(() => person.SetHair(1 + n++ % 5, false)), head = Of(person.RebuildHeadAppearanceResources);
        long copy = Of(() => person.F2B0!.Clone().ReleaseRef());
        long own = Of(() =>
        {
            var it = person.F2B0!.Clone();
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(it, true);
            it.ReleaseRef();
        });
        output.WriteLine($"a copy with meshes of its own {own}");
        output.WriteLine($"of it the hair alone {bare}, the head made anew {head}, its copy {copy}");
        output.WriteLine($"a person {made} bytes, a second one {again}; other hair {hair}, a beard {beard}, a colour {hue}");
        Assert.True(hair < again / 3 && beard < again / 3 && hue < 5_000, "a new look makes much");
        Assert.Equal(0, Quiet(100));
        pip.TakeOut();
        person.ReleaseRef();
        second.ReleaseRef();
    });

    [Fact]
    public void The_lights_go_with_the_eye() => With(EnbShipPip.Person, s =>
    {
        var pip = s.Pip;
        var thing = new Thing();
        pip.SetObject(thing);
        var eye = pip.Camera38!.Transform;
        Near(eye.RotateVector(new Vector3(0.5f, -1f, -2f)), pip.Light4C!.Direction);
        Near(eye.RotateVector(new Vector3(-0.75f, 1f, 1f)), pip.Light50!.Direction);
        foreach (var (which, ambient, diffuse, diffuse2) in ((int, Vector3, Vector3, Vector3)[])[(0, new(0.15f, 0.1f, 0.09f), new(0.9f, 0.9f, 0.75f), new(0.5f, 0f, 0f)),
            (1, new(0.15f, 0.1f, 0.1f), new(0.9f, 0.8f, 0.85f), new(0.5f, 0.4f, 0.1f)), (2, new(0.15f, 0.1f, 0.1f), new(0.9f, 0.8f, 0.85f), new(0.1f, 0.45f, 0.45f))])
        {
            pip.TakeOut();
            pip.SetLights(which);
            pip.SetObject(thing);
            Assert.Equal((ambient, diffuse, Vector3.Zero, 1f), (pip.Light4C.Ambient, pip.Light4C.Diffuse, pip.Light4C.Specular, pip.Light4C.Intensity));
            Assert.Equal((Vector3.Zero, diffuse2, Vector3.Zero, 1f), (pip.Light50.Ambient, pip.Light50.Diffuse, pip.Light50.Specular, pip.Light50.Intensity));
            Assert.Equal((1, 1, 1e6f, 1e6f), (pip.Light4C.Type, pip.Light50.Type, pip.Light4C.AttenuationStart, pip.Light50.AttenuationEnd));
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => pip.SetLights(3));
        pip.TakeOut();
        thing.ReleaseRef();
    });

    [Fact]
    public void A_ship_is_seen_from_below_and_turns() => With(EnbShipPip.Ship, s =>
    {
        var pip = s.Pip;
        var thing = new Thing();
        pip.SetObject(thing);
        Assert.Equal((21f, 5f, 21f, new Vector2(0f, -3f)), (pip.FarthestAC, pip.NearestB0, pip.DistanceB4, pip.OffsetCC));
        var towards = -Vector3.Normalize(new Vector3(128f, -100f, 21f));
        Near(towards, s.Looks);
        Assert.Equal((3f, 1.3f, Vector3.One, new Vector3(0.06f, 0.42f, 0.83f)), (pip.Light4C!.Intensity, pip.Light50!.Intensity, pip.Light4C.Diffuse, pip.Light50.Diffuse));
        Near(pip.Camera38!.Transform.RotateVector(new Vector3(1f, -1f, -1f)), pip.Light4C.Direction);
        Near(pip.Camera38.Transform.RotateVector(new Vector3(-1f, 1f, 1f)), pip.Light50.Direction);
        s.Rig.Pass(2000);
        pip.Step();
        var m = pip.ParentD4!.Transform;
        Near(new Vector3(MathF.Cos(0.1f), MathF.Sin(0.1f), 0f), new Vector3(m.M11, m.M21, m.M31));
        Near(new Vector3(-MathF.Sin(0.1f), MathF.Cos(0.1f), 0f), new Vector3(m.M12, m.M22, m.M32));
        Near(towards, s.Looks);
        pip.StepsE8 = false;
        pip.Step();
        Assert.Equal(m.M11, pip.ParentD4.Transform.M11);
        pip.TakeOut();
        thing.ReleaseRef();
    });

    // The picture is 200 x 100 with its middle at (-20, 50): its left top corner is (200, 140) of 640 x 480.
    private const float MiddleX = 300f / 640f, MiddleY = 190f / 480f;

    [Fact]
    public void The_mouse_finds_it() => With(EnbShipPip.Person, s =>
    {
        var pip = s.Pip;
        Assert.Equal(new Vector2(200f, 140f), pip.Corner64);
        Assert.True(pip.HitTest(MiddleX, MiddleY));
        Assert.Equal((100, 50), (pip.MouseXA4, pip.MouseYA8));
        Assert.True(pip.HitTest(200.5f / 640f, 140.5f / 480f));
        Assert.True(pip.HitTest(400.5f / 640f, 240.5f / 480f));
        Assert.False(pip.HitTest(401.5f / 640f, MiddleY));
        Assert.False(pip.HitTest(198.5f / 640f, MiddleY));
        Assert.False(pip.HitTest(MiddleX, 241.5f / 480f));
        Assert.False(pip.HitTest(MiddleX, 138.5f / 480f));
        Assert.Equal((100, -1), (pip.MouseXA4, pip.MouseYA8));
        pip.SetEnabled(false);
        Assert.False(pip.HitTest(MiddleX, MiddleY));
        Assert.Equal(-1, pip.MouseYA8);
        s.Mouse(1, MiddleX, MiddleY, false);
        pip.SetEnabled(true);
    });

    [Fact]
    public void The_left_button_turns_it() => With(EnbShipPip.Person, s =>
    {
        var pip = s.Pip;
        var thing = new Thing();
        pip.SetObject(thing);
        s.Mouse(2, MiddleX, MiddleY, false);                       // not taken yet
        s.Mouse(1, MiddleX, MiddleY);
        Assert.Same(pip, EnbGadget.StickyLeft);
        // 40 pixels to the right and 20 down: 0.4 of the half width; a person does not tip over.
        s.Rig.Pass(100);
        s.Mouse(2, MiddleX + 40f / 640f, MiddleY + 20f / 480f);
        double angle = Math.PI / 6;
        Assert.Equal(["picture 24"], s.View.Mouse.Said);
        var flat = new Vector2(s.Eye.X, s.Eye.Y);
        Assert.Equal((30.0, 2.5f), (Math.Round(flat.Length(), 2), MathF.Round(s.Eye.Z, 2)));
        Assert.Equal(angle, Math.Acos(flat.X / flat.Length()), 2);
        Assert.True(flat.Y < 0f, "it turns with the hand");
        Near(new Vector3(-flat.X, -flat.Y, 0f) / flat.Length(), s.Looks);
        Assert.Equal((4f, -4f), (MathF.Round(pip.SpinE0.X, 3), MathF.Round(pip.SpinE0.Y, 3)));   // 0.4 in a tenth of a second
        Assert.Equal((false, 140, 70), (pip.StepsE8, pip.LastX9C, pip.LastYA0));
        // The hand stands still: two thirds of it; below 1 nothing is left.
        s.Mouse(2, MiddleX + 40f / 640f, MiddleY + 20f / 480f);
        Assert.Equal((2.64f, -2.64f), (MathF.Round(pip.SpinE0.X, 3), MathF.Round(pip.SpinE0.Y, 3)));
        for (int i = 0; i < 5; i++) s.Mouse(2, MiddleX + 40f / 640f, MiddleY + 20f / 480f);
        Assert.Equal(Vector2.Zero, pip.SpinE0);
        // Let go: it turns on, a hundredth slower in each frame.
        s.Mouse(2, MiddleX, MiddleY + 20f / 480f);
        float spin = pip.SpinE0.X;
        Assert.Equal(-4f, spin, 3);
        s.View.Mouse.Said.Clear();
        s.Mouse(4, MiddleX, MiddleY);
        Assert.Equal((null, true), (EnbGadget.StickyLeft, pip.StepsE8));
        Assert.Contains("picture 2", s.View.Mouse.Said);
        var before = s.Looks;
        pip.Step();
        Assert.Equal(spin * 0.99f, pip.SpinE0.X, 4);
        Assert.Equal(Math.Cos(2 * Math.Asin(ChordOf(0.396))), Vector3.Dot(before, s.Looks), 2);
        // A button turns it faster than that.
        pip.TurnB8 = new Vector2(1f, 0f);
        before = s.Looks;
        pip.Step();
        Assert.Equal(0f, pip.SpinE0.X);
        Assert.Equal(Math.Cos(2 * Math.Asin(ChordOf(0.1))), Vector3.Dot(before, s.Looks), 3);
        // A person does not tip over by a button either, and a turn of less than a ten thousandth is none.
        pip.TurnB8 = new Vector2(0f, 1f);
        var still = pip.Eye6C;
        pip.Step();
        Near(new Vector3(still.M13, still.M23, still.M33), new Vector3(pip.Eye6C.M13, pip.Eye6C.M23, pip.Eye6C.M33), 1e-5f);
        pip.TurnB8 = default;
        pip.SpinE0 = new Vector2(9e-4f, 0f);
        still = pip.Eye6C;
        pip.Step();
        Assert.Equal(still, pip.Eye6C);
        pip.TurnB8 = new Vector2(1f, 0f);
        s.Mouse(1, MiddleX, MiddleY);
        s.Mouse(2, MiddleX + 0.1f, MiddleY, false);                // the button holds it
        s.Mouse(4, MiddleX, MiddleY);
        pip.TakeOut();
        thing.ReleaseRef();

        static double ChordOf(double x) => Math.Sqrt(x * x + Math.Pow(0.8 - Math.Sqrt(0.64 - x * x), 2)) / 1.6;
    });

    [Fact]
    public void A_ship_is_tipped_too() => With(EnbShipPip.Ship, s =>
    {
        var pip = s.Pip;
        var thing = new Thing();
        pip.SetObject(thing);
        var before = pip.Eye6C;
        s.Mouse(1, MiddleX, MiddleY);
        s.Mouse(2, MiddleX, MiddleY + 20f / 480f);                 // 0.4 of the half height down
        // About its own right: that stays, and it looks 30 degrees elsewhere.
        Near(new Vector3(before.M11, before.M21, before.M31), new Vector3(pip.Eye6C.M11, pip.Eye6C.M21, pip.Eye6C.M31));
        Assert.Equal(Math.Cos(Math.PI / 6), before.M13 * pip.Eye6C.M13 + before.M23 * pip.Eye6C.M23 + before.M33 * pip.Eye6C.M33, 3);
        // About the middle of the scene: as far from it as before.
        Assert.Equal(new Vector3(before.M14, before.M24, before.M34).Length(), new Vector3(pip.Eye6C.M14, pip.Eye6C.M24, pip.Eye6C.M34).Length(), 2);
        Assert.True(pip.Eye6C.M34 > before.M34, "the hand goes down, the eye up");
        s.Mouse(4, MiddleX, MiddleY);
        pip.SpinE0 = new Vector2(0f, 5f);
        pip.TurnB8 = new Vector2(0f, 1f);
        before = pip.Eye6C;
        s.Rig.Pass(100);
        pip.Step();
        Assert.Equal(0f, pip.SpinE0.Y);
        Assert.NotEqual(before.M13, pip.Eye6C.M13);
        Near(new Vector3(before.M11, before.M21, before.M31), new Vector3(pip.Eye6C.M11, pip.Eye6C.M21, pip.Eye6C.M31));
        pip.TakeOut();
        thing.ReleaseRef();
    });

    [Fact]
    public void The_right_button_brings_it_nearer_and_both_move_it() => With(EnbShipPip.Person, s =>
    {
        var pip = s.Pip;
        var thing = new Thing();
        pip.SetObject(thing);
        s.Mouse(0x10, MiddleX, MiddleY);
        Assert.Same(pip, EnbGadget.StickyRight);
        s.Mouse(0x20, MiddleX, MiddleY + 10f / 480f);              // a tenth of its height down: 0.1 * 30 * 3 nearer
        Assert.Equal((21f, "picture 22"), (pip.DistanceB4, s.View.Mouse.Said[^1]));
        // The mouse stands in the middle of the screen now (320, 240), and counts from there.
        Assert.Equal((0.5f, 0.5f, 100), (EnbInputHandlers.GetMouseX(), EnbInputHandlers.GetMouseY(), pip.LastYA0));
        s.Mouse(0x20, 0.5f, 0.5f + -10f / 480f);
        Assert.Equal((27.3f, "picture 23"), (MathF.Round(pip.DistanceB4, 3), s.View.Mouse.Said[^1]));
        Near(new Vector3(27.3f, 0f, 2.5f), s.Eye);
        s.Mouse(0x20, 0.5f, 0.5f + -10f / 480f);
        Assert.Equal(30f, pip.DistanceB4);                        // not farther than that
        s.Mouse(0x20, 0.5f, 0.5f + 90f / 480f);
        Assert.Equal(7.5f, pip.DistanceB4);
        Near(new Vector3(7.5f, 0f, 2.5f), s.Eye);
        s.Mouse(0x20, 0.5f, 0.5f);
        Assert.Equal(7.5f, pip.DistanceB4);
        // Both: 0.6 of its distance for the whole picture.
        EnbGadget.StickyLeft = pip;
        // To the side it counts from where the button went down: the right one alone does not keep that place.
        s.Mouse(0x22, 0.5f + 20.5f / 640f, 0.5f + 10.5f / 480f);
        Assert.Equal((-0.9f, 2.95f), (MathF.Round(pip.OffsetCC.X, 3), MathF.Round(pip.OffsetCC.Y, 3)));
        Assert.Equal("picture 24", s.View.Mouse.Said[^1]);
        Assert.Equal((120, 100), (pip.LastX9C, pip.LastYA0));
        Near(new Vector3(7.5f, -0.9f, 2.95f), s.Eye);
        s.Mouse(0x22, 0.5f, 0.5f);
        Assert.Equal(-0.9f, pip.OffsetCC.X, 3);
        pip.MoveOffset(-100f, 100f);
        Assert.Equal(new Vector2(-2f, 4.75f), pip.OffsetCC);
        pip.MoveOffset(100f, -100f);
        Assert.Equal(new Vector2(2f, -4.75f), pip.OffsetCC);
        s.View.Mouse.Said.Clear();
        pip.StepsE8 = false;
        s.Mouse(0x40, 0.5f, 0.5f);
        Assert.Equal((null, true), (EnbGadget.StickyRight, pip.StepsE8));
        EnbGadget.StickyLeft = null;
        // The right one alone does not make it turn on.
        pip.StepsE8 = false;
        s.Mouse(0x10, 0.5f, 0.5f);
        s.Mouse(0x40, 0.5f, 0.5f);
        Assert.False(pip.StepsE8);
        pip.TakeOut();
        thing.ReleaseRef();
    });

    [Fact]
    public void Buttons_move_it_and_bring_it_nearer() => With(EnbShipPip.Ship, s =>
    {
        var pip = s.Pip;
        var thing = new Thing();
        pip.SetObject(thing);
        s.Rig.Pass(500);
        pip.MoveC0 = new Vector2(1f, -0.5f);
        pip.ZoomC8 = -1f;                                          // it waits for the other
        pip.Step();
        Assert.Equal((new Vector2(30f, -18f), 21f), (pip.OffsetCC, pip.DistanceB4));
        pip.MoveOffset(100f, -100f);
        Assert.Equal(new Vector2(70f, -50f), pip.OffsetCC);
        pip.MoveC0 = default;
        s.Rig.Pass(100);
        pip.Step();
        Assert.Equal(15f, pip.DistanceB4, 4);
        pip.Step();
        pip.Step();
        Assert.Equal(5f, pip.DistanceB4);
        pip.ZoomC8 = 0f;
        // Another ship: the eye stays, but not too near.
        var large = new Thing { Room = new EnbSphereClass { Radius = 20f } };
        pip.Exchange(large);
        Assert.Equal((42f, 10f, 10f, 1, 3), (pip.FarthestAC, pip.NearestB0, pip.DistanceB4, thing.RefCount, large.RefCount));
        Assert.Same(pip.ParentD4, large.Container);
        pip.Exchange(thing);
        Assert.Equal((10f, 1), (pip.DistanceB4, large.RefCount));
        thing.Room.Radius = 2f;
        pip.Exchange(thing);
        Assert.Equal((4.2f, 4.2f, 3), (pip.FarthestAC, pip.DistanceB4, thing.RefCount));
        pip.TakeOut();
        thing.ReleaseRef();
        large.ReleaseRef();
    });

    [Fact]
    public void All_that_it_counts_is_let_go() => With(EnbShipPip.Person, s =>
    {
        var pip = new EnbShipPip(EnbShipPip.Person);
        pip.Init(s.View);
        pip.Place(new Vector2(10f, 20f), default, 1);
        pip.SetLights(0);
        var (first, second) = (pip.Light4C!, pip.Light50!);
        first.AddRef();
        second.AddRef();
        pip.SetLights(1);
        Assert.Equal((1, 1), (first.RefCount, second.RefCount));
        var (parent, light, scene, camera) = (pip.ParentD4!, pip.Light4C!, pip.Scene3C!, pip.Camera38!);
        parent.AddRef();
        light.AddRef();
        scene.AddRef();
        camera.AddRef();
        pip.Clear();
        Assert.Equal((Vector2.Zero, null, null, null, 1, 1, 1), (pip.Size40, pip.ParentD4, pip.Scene3C, pip.Camera38, parent.RefCount, scene.RefCount, camera.RefCount));
        pip.Init(s.View);
        parent.ReleaseRef();
        parent = pip.ParentD4!;
        parent.AddRef();
        var thing = new Thing();
        pip.SetObject(thing);
        EnbGadget.Destroy(pip);
        Assert.Equal((1, 1, 1), (parent.RefCount, light.RefCount, thing.RefCount));
        foreach (var held in (EnbRenderObjClass[])[parent, light, first, second, thing, camera]) held.ReleaseRef();
        scene.ReleaseRef();
    });

    [Fact]
    public void Nothing_stays_behind() => With(EnbShipPip.Person, s =>
    {
        var pip = s.Pip;
        var things = new[] { new Thing(), new Thing() };
        void Round(int i)
        {
            pip.SetObject(things[i & 1]);
            pip.SetObject(things[1 - (i & 1)]);
            pip.Exchange(things[i & 1]);
            if (i % 3 == 0) pip.Clear();
            else pip.TakeOut();
            if (i % 3 == 0) Assert.True(pip.Init(s.View));
            pip.SetLights(i % 3);
        }
        for (int i = 0; i < 6; i++) Round(i);
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        int handles = EnbManagedHandles.Live;
        for (int i = 0; i < 30; i++) Round(i);
        Assert.Equal((blocks, handles, 1, 1), (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbManagedHandles.Live, things[0].RefCount, things[1].RefCount));
        long a = GC.GetAllocatedBytesForCurrentThread();
        pip.SetObject(things[0]);
        output.WriteLine($"shown: {GC.GetAllocatedBytesForCurrentThread() - a} bytes");
        s.Mouse(1, MiddleX, MiddleY);
        s.Mouse(2, MiddleX + 0.01f, MiddleY);
        pip.Step();
        s.View.Mouse.Said.Clear();
        s.View.Mouse.Said.EnsureCapacity(400);
        pip.StepsE8 = true;
        a = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 300; i++)
        {
            pip.HitTest(MiddleX, MiddleY);
            pip.Step();
            pip.SpinE0 = Vector2.One;
            pip.ResetView();
        }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - a);
        var view = pip.View34;
        pip.TakeOut();
        Assert.False(pip.Init(null));
        Assert.Contains($"{0xFD}", s.Rig.Said);
        Assert.True(pip.Init(view));
        foreach (var thing in things) thing.ReleaseRef();
        _ = new EnbShipPip(2);
        Assert.Contains($"{0x84}", s.Rig.Said);
    });
}
