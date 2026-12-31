using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The view under the screens of the front end (charview.cpp 00678450), with the installed models and people.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbCharacterViewTests : IDisposable
{
    private readonly EnbPersonalityManager? _personalities = EnbPersonalityManager.Current;
    private readonly EnbTutorialManager? _tutorial = EnbTutorialManager.Current;
    private readonly EnbReadFiles _read = new();
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _load = EnbRslSoundSystem.LoadAudioResource;

    public void Dispose()
    {
        EnbPersonalityManager.Current = _personalities;
        EnbTutorialManager.Current = _tutorial;
        _read.Dispose();
        EnbRslSoundSystem.LoadAudioResource = _load;
    }

    internal static void With(Action<Rig> body) => Rig.With(rig =>
    {
        using var read = new EnbReadFiles();
        EnbReadFiles.Looks = null;
        EnbTutorialManager.SetCurrent(new EnbTutorialManager(rig.Files)); // the start of the client makes it
        EnbRslSoundSystem.LoadAudioResource = (_, _) => null;
        EnbPersonalityManager.SetCurrent(new EnbPersonalityManager(rig.Files));
        body(rig);
    });

    internal sealed class Mouse : IEnbInterfaceMouse
    {
        public readonly List<string> Said = [];
        public void Restore00515400() => Said.Add("restore");
        public void Hide005153B0() { }
        public int SetPicture00515120(int picture)
        {
            Said.Add("picture " + picture);
            return 0;
        }
        public Vector2 Place14 => default;
        public Vector2 Size1C => default;
    }

    private sealed class Window(EnbUiView view, IEnbSceneClass scene, List<string> said) : EnbInterfaceWindow(view, scene, 0x84)
    {
        public override void Load() => said.Add("load");
        public override void Open()
        {
            said.Add("open");
            base.Open();
        }
        public override void Close()
        {
            said.Add("close");
            base.Close();
        }
        protected override void Destruct()
        {
            said.Add("gone");
            base.Destruct();
        }
    }

    private sealed class Login : IEnbCharacterViewTask
    {
        public readonly Mouse Mouse = new();
        public readonly List<string> Said = [];
        public bool HasWindows;
        public IEnbInterfaceMouse? Mouse18 => Mouse;
        public void Quit() => Said.Add("quit");
        public EnbInterfaceWindow? MakeScreen(EnbCharacterView view, IEnbSceneClass scene, int mode, int modeBefore)
        {
            Said.Add($"mode {mode} after {modeBefore}");
            return HasWindows ? new Window(view, scene, Said) : null;
        }
    }

    private sealed class Proto(string name, Func<EnbRenderObjClass> create) : EnbPrototypeClass
    {
        public override string? GetName() => name;
        public override int GetClassId() => 0;
        public override EnbRenderObjClass Create() => create();
        public override void Destroy() { }
    }

    private sealed class Part(EnbRenderObjClass[] parts) : EnbRenderObjClass
    {
        public int Lod;
        public override int GetClassId() => 0x7777;
        public override EnbRenderObjClass Clone() => new Part(parts);
        public override int GetLodCount() => 4;
        public override int GetLodLevel() => Lod;
        public override void SetLodLevel(int level) => Lod = level;
        public override int GetNumSubObjects() => parts.Length;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            parts[index].AddRef();
            return parts[index];
        }
    }

    /// <summary>Whether the fix of the vertex colours was on when a file was asked for.</summary>
    private sealed class Watched(EnbNext.RetailRender.IEnbFileFactory files) : EnbNext.RetailRender.IEnbFileFactory
    {
        public readonly List<bool> Fixed = [];
        public IEnbFileClass? GetFile(string name)
        {
            Fixed.Add(EnbMeshModelClass.PriGradientFix);
            return files.GetFile(name);
        }
        public void ReturnFile(IEnbFileClass file) => files.ReturnFile(file);
    }

    private sealed class Question : IEnbViewQuestion
    {
        public string Asked = "";
        public int Answer, Closed;
        public void Ask(ReadOnlySpan<byte> kind, ReadOnlySpan<byte> text, int width)
            => Asked = System.Text.Encoding.ASCII.GetString(kind[..^1]) + "|" + System.Text.Encoding.ASCII.GetString(text[..^1]) + "|" + width;
        public int TakeAnswer(ReadOnlySpan<byte> kind) => kind.SequenceEqual("YES_NO\0"u8) ? Answer : 0;
        public void Close() => Closed++;
    }

    internal static void Drop(EnbCharacterView view)
    {
        view.ReleaseClientViewRenderResources();
        view.Destroy();
    }

    private static void SetAll(EnbCharacterView view)
    {
        view.SetModel(0, "FE01A");
        view.SetModel(1, "FE01C");
        view.SetModel(3, "comp00a");
        view.SetModel(4, "FE_NAR_AGG");
        view.ShowNarrator();
        view.ShowPair(1, 2);
        view.SetRoomLights(0);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void It_has_four_scenes_and_the_people_of_all_nine_classes() => With(rig =>
    {
        var view = new EnbCharacterView(null, 1);
        Assert.Equal((2, 1, 1, 45f), (view.ViewType18, view.Mode1AC, view.ModeBefore1B0, view.FieldOfView64));
        Assert.Equal((Vector3.Zero, Vector3.One, Vector3.Zero, Vector3.One),
            (view.Scene6C!.Ambient, view.Scene7C!.Ambient, view.Scene84!.Ambient, view.View1C!.Scene.Ambient));
        static (float, float, float, float, float) Of(EnbCameraClass c) => (c.Transform.M34, c.ZNear, c.ZFar, c.DepthMin, c.DepthMax);
        Assert.Equal((0f, 1f, 1000f, 0.5f, 1f), Of(view.Camera68!));
        Assert.Equal((640f, 1f, 10000f, 0f, 1f), Of(view.Camera78!));
        Assert.Equal((640f, 1f, 1000f, 0.25f, 0.5f), Of(view.Camera80!));
        Assert.Equal(0.7853982f, view.Camera68!.GetHorizontalFieldOfView(), 5);
        Assert.Equal((EnbCharacterView.RaceColours[0], EnbCharacterView.RaceColours[0]), (view.RoomColour4C8, view.RoomColour4D4));
        Assert.True(view.Palettes400.All(p => p == new Vector2(0.5f)) && view.BodyPlaces4A0.All(p => p == new Vector2(0.5f)) && view.TattooPlaces4B0.All(c => c == new Vector3(0.5f, 0.5f, 1f)));
        Assert.Equal((0, 0), (view.Ship244->Race, view.Ship244->Profession));

        // Not in the original client: a man and a woman for each class, those retail had blocked as well.
        for (int i = 0; i < 18; i++)
        {
            var data = view.People3B8[i]!.AvatarData;
            Assert.Equal((i / 6, i / 2 % 3, i % 2), (data.ReadInt32(0x10), data.ReadInt32(0x14), data.ReadInt32(0x18)));
            Assert.NotNull(view.People3B8[i]!.F2BC);
            float Weight(int at) => BitConverter.ToSingle(data.Bytes, at);
            Assert.Equal(1f, Enumerable.Range(0, 5).Sum(k => Weight(0xAC + k * 4)), 5);
            // 0.5, 0, 0.25, 0.25, 0.25 or 0.5 and 0.25, made to weigh 1 together.
            if (i % 2 == 0) Assert.Equal((0.4f, 0.2f, 0.2f, 0.2f), (MathF.Round(Weight(0xAC), 4), MathF.Round(Weight(0xB4), 4), MathF.Round(Weight(0xB8), 4), MathF.Round(Weight(0xBC), 4)));
            else Assert.Equal((2f / 3f, 1f / 3f), (Weight(0xAC), Weight(0xB0)));
        }
        Assert.NotEmpty(view.Reflections3A4!.Entries.AsSpan().ToArray());
        Drop(view);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_model_goes_into_its_scene_and_out_again() => With(rig =>
    {
        var view = new EnbCharacterView(null, 1);
        EnbSimpleSceneClass[] scenes = [view.View1C!.Scene, view.Scene6C!, view.Scene6C!, view.Scene7C!, view.Scene84!];
        string[] names = ["FE01A", "FE01C", "FE_ROOM", "comp00a", "FE_NAR_AGG"];
        var files = new Watched(rig.Files);
        rig.Assets.FileFactory = files;
        for (int i = 0; i < 5; i++)
        {
            EnbMeshModelClass.PriGradientFix = i != 2; // off afterwards in any case
            // What goes into the interface's scene goes into a layer; the window of the screen gives it its own.
            var sort = new EnbLocalInterfaceSort(view.GetScene() as EnbClientUiView, false);
            files.Fixed.Clear();
            view.SetModel(i, names[i]);
            if (i == 2) Assert.True(files.Fixed.Count > 0 && files.Fixed.All(f => f)); // only this one is read with it
            var model = view.Models1B8[i]!;
            Assert.Equal((names[i].ToUpperInvariant(), false), (model.GetName()!.ToUpperInvariant(), EnbMeshModelClass.PriGradientFix));
            Assert.Same(scenes[i], model.PeekScene());
            if (i is 1 or 2)
                for (int k = 0; k < model.GetNumSubObjects(); k++)
                {
                    var part = model.GetSubObject(k)!;
                    Assert.Equal(part.GetLodCount() - 1, part.GetLodLevel());
                    part.ReleaseRef();
                }
            model.AddRef();
            view.SetModel(i, names[i]);
            Assert.NotSame(model, view.Models1B8[i]);
            Assert.Equal((1, true), (model.RefCount, model.PeekScene() is null));
            model.ReleaseRef();
            sort.Close();
        }
        // The room's lights go with its model, the narrator's come with his.
        view.SetRoomLights(1);
        Assert.True(view.RoomLights3A8.All(l => l is not null) && view.NarratorLights3B0.All(l => l is not null));
        view.Marked1CC[1] = view.Marked1CC[3] = true;
        view.DropMarkedModels();
        Assert.Equal([true, false, true, false, true], view.Models1B8.Select(m => m is not null));
        Assert.True(view.RoomLights3A8.All(l => l is null) && view.Marked1CC.All(m => !m) && view.Scene6C!.LightList.IsEmpty);
        view.DropModel(4);
        Assert.True(view.NarratorLights3B0.All(l => l is null) && view.Scene84!.LightList.IsEmpty);
        Assert.Empty(rig.Said);

        // The parts of the rooms are at their finest; what the other models are made of stays as it was.
        foreach (int i in (int[])[1, 2, 0])
        {
            var part = new Part([]);
            rig.Assets.AddPrototype(new Proto("made up " + i, () => new Part([part])));
            view.SetModel(i, "made up " + i);
            Assert.Equal((i == 0 ? 0 : 3, 1), (part.Lod, part.RefCount));
            view.DropModel(i);
            part.ReleaseRef();
        }

        rig.Assets.FileFactory = rig.Files;
        view.SetModel(3, "no such model");
        Assert.Contains(rig.Said, s => s.StartsWith("693", StringComparison.Ordinal));
        Assert.Null(view.Models1B8[3]);
        Drop(view);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_lights_of_the_room_and_of_the_narrator() => With(rig =>
    {
        var view = new EnbCharacterView(null, 1);
        static (float, Vector3, Vector3, Vector3, Vector3, float, float, bool) Of(EnbLightClass? l)
            => (l!.Intensity, l.Ambient, l.Diffuse, l.Specular, l.Direction, l.AttenuationStart, l.AttenuationEnd, l.IsForceVisible());
        static (float, Vector3, Vector3, Vector3, Vector3, float, float, bool) Light(float intensity, float ambient, Vector3 diffuse, Vector3 direction)
            => (intensity, new Vector3(ambient), diffuse, Vector3.Zero, direction, 1e6f, 1e6f, true);
        view.SetRoomLights(0);
        var from = new Vector3(-0.66f, -1f, 1f);
        Assert.Equal(Light(3f, 0f, Vector3.One, from), Of(view.RoomLights3A8[0]));
        Assert.Equal(Light(1f, 0f, Vector3.Zero, -from), Of(view.RoomLights3A8[1]));
        view.SetRoomLights(1);
        from = new Vector3(-1f, -0.4f, 0f);
        Assert.Equal(Light(1f, 0f, Vector3.One, from), Of(view.RoomLights3A8[0]));
        Assert.Equal(Light(1f, 0f, new Vector3(0.8f, 0.3f, 0.3f), -from), Of(view.RoomLights3A8[1]));
        Assert.Equal(2, view.Scene6C!.LightList.Items().Length);
        var held = view.RoomLights3A8[0];
        view.SetRoomLights(2);
        Assert.Same(held, view.RoomLights3A8[0]);
        view.SetModel(4, "FE_NAR_AGG");
        Assert.Equal(Light(1f, 0.03f, Vector3.One, new Vector3(1f, 0f, -0.75f)), Of(view.NarratorLights3B0[0]));
        Assert.Equal(Light(1f, 0f, new Vector3(0.8f, 0.3f, 0.3f), new Vector3(-1f, 0f, 0.75f)), Of(view.NarratorLights3B0[1]));
        Drop(view);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void An_animation_runs_once_either_way_or_round_and_round() => With(rig =>
    {
        var view = new EnbCharacterView(null, 1);
        view.SetModel(0, "FE01A");
        Assert.False(view.SetPlay(0, "FE01A.NOTTHERE"));
        view.PlayOnce(0, false); // without one: nothing
        view.PlayLooped(0);
        Assert.Equal((-1f, 0), (view.Plays1D4[0].Frame, view.Plays1D4[0].State));
        Assert.True(view.SetPlay(0, "FE01A.FE01A-1"));
        var animation = view.Plays1D4[0].Animation!;
        float last = animation.GetNumFrames() - 1, rate = animation.GetFrameRate();
        Assert.True(last > 5f && rate > 0f);
        void Step(uint time)
        {
            rig.Pass(time);
            view.Render(true);
        }
        Step(100);
        Assert.Equal(-1f, view.Plays1D4[0].Frame);
        foreach (bool backwards in (bool[])[false, true])
        {
            view.PlayOnce(0, backwards);
            Step(100);
            Assert.Equal((1f, false), (view.Plays1D4[0].Frame, view.TakeEnded(0)));
            Step(100);
            Assert.Equal(rate * 0.1f + 1f, view.Plays1D4[0].Frame, 4);
            Assert.Same(animation, view.Models1B8[0]!.PeekAnimation());
            Assert.Equal(backwards ? last - view.Plays1D4[0].Frame : view.Plays1D4[0].Frame, ((EnbAnimatable3DObjClass)view.Models1B8[0]!).Frame, 4);
            for (int i = 0; i < 1000 && !view.Plays1D4[0].Ended; i++) Step(100);
            Assert.Equal((last, true, false), (view.Plays1D4[0].Frame, view.TakeEnded(0), view.TakeEnded(0)));
            Step(100);
            Assert.Equal((last, false), (view.Plays1D4[0].Frame, view.TakeEnded(0)));
        }
        view.PlayLooped(0);
        float stays = view.Plays1D4[0].Frame;
        Step(100);
        Assert.Equal((1, stays), (view.Plays1D4[0].State, view.Plays1D4[0].Frame));
        Assert.False(view.SetPlay(0, "FE01A.NOTTHERE"));
        Assert.Same(animation, view.Plays1D4[0].Animation);
        view.StopPlay(0);
        Assert.Null(view.Plays1D4[0].Animation);
        Drop(view);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_camera_stands_at_its_marker_and_the_platform_turns() => With(rig =>
    {
        var view = new EnbCharacterView(null, 1);
        view.SetModel(1, "FE01C");
        view.SetModel(4, "FE_NAR_AGG");
        rig.Pass(500);
        var own = new EnbNextHooksTests.Own { OnDraw = v => Assert.True(v == view && EnbWW3D.InRender && EnbWW3D.CurrentCamera == view.Camera20) };
        EnbOwnInterface.Open(own);      // Next's own windows: over the interface, under the mouse
        try
        {
            view.Render(true);
            Assert.True(EnbOwnInterface.IsOpen(own));
        }
        finally { EnbOwnInterface.CloseAll(); }
        Assert.Equal(["draw"], own.Calls);
        Assert.Same(view.Camera28, EnbWW3D.CurrentCamera);
        var marker = view.Models1B8[1]!.GetBoneTransform("CAMERA");
        Assert.Equal(marker, view.Camera68!.Transform);
        Assert.Equal(0.1f, view.PlatformAngle1A0, 5);
        int platform = view.Models1B8[4]!.GetBoneIndex("platform");
        Assert.True(platform != 0 && view.Models1B8[4]!.IsBoneCaptured(platform));

        var offset = new Vector3(2f, 3f, 5f);
        view.SetCamera(offset, new Vector3(30f, 45f, 60f), 90f);
        Assert.Equal(90f, view.FieldOfView64);
        Assert.Equal(1.5707964f, view.Camera68.GetHorizontalFieldOfView(), 5);
        view.Render(true);
        // The same by whole matrices: the marker, about x, y (with the sign of 00551270) and z, then along.
        float d = MathF.PI / 180f;
        var m = view.Camera68.Transform;
        static Matrix4x4 Turn(EnbMatrix3D a) => new(a.M11, a.M21, a.M31, 0, a.M12, a.M22, a.M32, 0, a.M13, a.M23, a.M33, 0, a.M14, a.M24, a.M34, 1);
        var expected = Matrix4x4.CreateTranslation(offset) * Matrix4x4.CreateRotationZ(60f * d) * Matrix4x4.CreateRotationY(45f * d) * Matrix4x4.CreateRotationX(30f * d) * Turn(marker);
        var actual = Turn(m);
        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 4; c++) Assert.True(MathF.Abs(expected[r, c] - actual[r, c]) < 0.002f, $"{r} {c}: {expected} {actual}");
        Drop(view);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_room_takes_the_colour_of_a_race() => With(rig =>
    {
        var view = new EnbCharacterView(null, 1);
        view.SetRace(1, false);
        view.Render(true);
        Assert.Equal(EnbCharacterView.RaceColours[0], view.RoomColour4C8); // without model 3 nothing glows
        view.SetModel(3, "comp00a");
        view.SetModel(4, "FE_NAR_AGG");
        var from = view.RoomColour4C8;
        var lamp = view.Models1B8[3]!.GetSubObjectByName("box02")!;
        int counted = lamp.RefCount;
        view.Render(true);
        Assert.Equal(counted, lamp.RefCount);
        lamp.ReleaseRef();
        var now = EnbCharacterView.RaceColours[1] * 0.05f + from * 0.95f;
        Assert.True(Vector3.Distance(now, view.RoomColour4C8) < 1e-6f);
        var box = view.Models1B8[3]!.GetSubObjectByName("box02")!;
        var info = box.GetMaterialInfo();
        var glow = info.VertexMaterials[0]!.Material.Emissive;
        Assert.Equal(view.RoomColour4C8, new Vector3(glow.X, glow.Y, glow.Z));
        info.ReleaseRef();
        box.ReleaseRef();
        static float Up(float v) => v < 0.5f ? (v + 0.5f) * 0.5f : v;
        Assert.Equal(new Vector3(Up(view.RoomColour4C8.X), Up(view.RoomColour4C8.Y), Up(view.RoomColour4C8.Z)), view.NarratorLights3B0[1]!.Diffuse);
        Assert.True(view.NarratorLights3B0[1]!.Diffuse.Z > 0.25f);
        view.SetRace(2, true);
        Assert.Equal((EnbCharacterView.RaceColours[2], EnbCharacterView.RaceColours[2]), (view.RoomColour4C8, view.RoomColour4D4));
        view.SetRace(3, true);
        view.SetRace(-1, true);
        Assert.Equal(EnbCharacterView.RaceColours[2], view.RoomColour4C8);
        Drop(view);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_narrator_comes_and_goes() => With(rig =>
    {
        var view = new EnbCharacterView(null, 1);
        view.ShowNarrator();
        Assert.Null(view.Narrator198); // there is no place for him yet
        view.SetModel(4, "FE_NAR_AGG");
        view.ShowNarrator();
        var narrator = view.Narrator198!;
        Assert.Same(view.Models1B8[4], narrator.GetContainer());
        Assert.Equal((true, false, 3, true, 1, 1), (view.NarratorAway19C, view.NarratorLeaves19D, view.FramesUntilSeen22C, narrator.IsBodyHidden(), narrator.F204, narrator.AvatarData.ReadInt32(8)));
        view.ShowNarrator();
        Assert.Same(narrator, view.Narrator198);
        view.SetNarratorAway(true); // he is on his way in
        Assert.False(view.NarratorLeaves19D);
        void Step()
        {
            rig.Pass(50);
            view.Render(true);
        }
        for (int left = 2; left >= 0; left--)
        {
            Step();
            Assert.Equal((left, true, true), (view.FramesUntilSeen22C, view.NarratorAway19C, narrator.IsBodyHidden()));
        }
        Step();
        Assert.Equal((false, false), (view.NarratorAway19C, narrator.IsBodyHidden()));
        view.SetNarratorAway(false);
        Assert.Equal(0, view.FramesUntilSeen22C);

        view.SetNarratorAway(true);
        Assert.Equal((true, false, (byte)0), (view.NarratorLeaves19D, view.NarratorAway19C, narrator.F220));
        for (int i = 0; i < 4; i++) Step();
        Assert.Equal(("AFDEFAULTSKEL.ABANIM07-58", "AFDEFAULTSKEL.ABANIM07-59"), (narrator.FC0[0]?.GetName(), narrator.FC0[1]?.GetName())); // from walking on to walking off
        var going = (narrator.F24C, narrator.F214);
        Assert.NotEqual((-1, (byte)1), going);
        view.SetNarratorAway(true); // he is on his way out: he does not begin again
        Assert.Equal(going, (narrator.F24C, narrator.F214));
        int frames = 0;
        for (; frames < 2000 && !view.NarratorAway19C; frames++) Step();
        Assert.True(frames is > 5 and < 2000 && narrator.IsBodyHidden(), frames + "");

        // A visit: seen, and gone when he is through.
        narrator.Say("/walk_on\0"u8.ToArray(), true, true);
        view.NarratorVisits19E = true;
        view.FramesUntilSeen22C = 1;
        Step();
        Assert.True(narrator.IsBodyHidden());
        Step();
        Assert.True(!narrator.IsBodyHidden() && view.NarratorVisits19E);
        for (frames = 0; frames < 2000 && view.NarratorVisits19E; frames++) Step();
        Assert.True(frames is > 5 and < 2000 && narrator.IsBodyHidden(), frames + "");
        narrator.AddRef();
        view.DropNarrator();
        Assert.Equal((true, 1), (view.Narrator198 is null, narrator.RefCount));
        narrator.ReleaseRef();
        view.SetNarratorAway(true);
        view.DropNarrator();
        Drop(view);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_two_of_a_class_are_beamed_in_for_all_nine() => With(rig =>
    {
        var view = new EnbCharacterView(null, 1);
        view.ShowPair(0, 0);
        Assert.Null(view.Pair1A4[0]);
        view.SetModel(4, "FE_NAR_AGG");
        var stage = view.Models1B8[4]!;
        int male = stage.GetBoneIndex("male"), female = stage.GetBoneIndex("female");
        Assert.True(male != 0 && female != 0 && male != female);
        for (int race = 0; race < 3; race++)
            for (int profession = 0; profession < 3; profession++)
            {
                view.ShowPair(race, profession);
                int at = (race * 3 + profession) * 2;
                Assert.Equal((view.People3B8[at], view.People3B8[at + 1]), (view.Pair1A4[0], view.Pair1A4[1]));
                Assert.Equal((male, female), (stage.GetSubObjectBoneIndex(view.Pair1A4[0]!), stage.GetSubObjectBoneIndex(view.Pair1A4[1]!)));
                foreach (var who in view.Pair1A4)
                    Assert.Equal((4, true, 1, (byte)0, (byte)1, (byte)1, 2), (who!.F380, who.IsBodyHidden(), who.F204, who.F231, who.F214, who.F232, who.RefCount - 1));
            }
        // Half a second later they stand there.
        for (int i = 0; i < 12; i++)
        {
            rig.Pass(50);
            view.Render(true);
        }
        Assert.True(view.Pair1A4.All(w => !w!.IsBodyHidden() && w.F380 == 0));
        view.ShowPlatform(false);
        var platform = stage.GetSubObjectByName("platform")!;
        Assert.True(platform.IsHidden());
        view.ShowPlatform(true);
        Assert.False(platform.IsHidden());
        platform.ReleaseRef();
        view.ShowPair(0, 1);
        Assert.All(view.Pair1A4, w => Assert.Equal(4, w!.F380));
        view.ShowPair(3, 0); // in the middle of it
        Assert.All(view.People3B8, w => Assert.Equal(0, w!.F380));
        Assert.True(view.Pair1A4.All(w => w is null) && view.People3B8.All(w => w!.RefCount == 1 && w.GetContainer() is null));
        Drop(view);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_person_that_is_shown() => With(rig =>
    {
        var view = new EnbCharacterView(null, 1);
        var looks = EnbClientAvatarData.CreateDefault(2, 1, 1);
        looks.Bytes[0x25] = 3;
        view.ShowPerson(looks, false);
        var who = view.Person194!;
        Assert.Equal((byte)3, who.AvatarData.Bytes[0x25]);
        Assert.Equal((1, (byte)0, (byte)1, (byte)1), (who.F204, who.F231, who.F214, who.F232));
        Assert.NotNull(who.F2B4); // its parts can still be changed
        view.ShowPerson(looks, true);
        Assert.Same(who, view.Person194);
        who.AddRef();
        view.DropPerson();
        Assert.Equal((1, true), (who.RefCount, view.Person194 is null));
        who.ReleaseRef();
        view.ShowPerson(looks, true);
        Assert.Equal(EnbClientAvatarData.CreateDefault(2, 1, 1).Bytes[0x25], view.Person194!.AvatarData.Bytes[0x25]);
        view.DropPerson();
        view.DropPerson();
        Drop(view);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_person_that_is_shown_moves() => With(rig =>
    {
        var view = new EnbCharacterView(null, 1);
        view.SetModel(1, "FE01C");
        view.ShowPerson(EnbClientAvatarData.CreateDefault(0, 0, 0), false);
        HashSet<Vector3> head = [];
        for (int i = 0; i < 100; i++)
        {
            rig.Pass(50);
            view.Render(true);
            var at = view.Person194!.F2BC!.GetBoneTransform("K_HEAD");
            head.Add(new Vector3(at.M14, at.M24, at.M34));
        }
        Assert.True(head.Count > 10, head.Count + " places");
        view.DropPerson();
        Drop(view);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_mode_has_its_window_and_the_mouse() => With(rig =>
    {
        var login = new Login { HasWindows = true };
        var view = new EnbCharacterView(login, 1);
        Assert.Empty(login.Said);
        view.SetMode(1);
        Assert.Equal(["mode 1 after 1", "load", "open"], login.Said);
        Assert.Equal(["restore", "picture 2"], login.Mouse.Said);
        Assert.True(view.Screen1B4!.Open7C && ReferenceEquals(view.Screen1B4.View48, view));
        login.Said.Clear();
        view.DropScreen();
        Assert.Equal(["close", "gone"], login.Said);
        // Its question is all it has then.
        Assert.True(view.Screen1B4 is null && view.Windows08.Head is { Next0: null } only && ReferenceEquals(EnbSList<IEnbMainViewInterface>.DataOf(only), view.Object34));
        view.DropScreen();
        login.Said.Clear();
        view.SetMode(5);
        view.DropScreen();
        view.SetMode(6);
        Assert.Contains("mode 6 after 5", login.Said);

        // 7 and 8 leave what is there; 13 and 14 load it again.
        login.Said.Clear();
        login.Mouse.Said.Clear();
        view.SetMode(7);
        view.SetMode(8);
        Assert.Equal(["open", "open"], login.Said);
        Assert.Empty(login.Mouse.Said);
        Assert.Equal((8, 7), (view.Mode1AC, view.ModeBefore1B0));
        var there = view.Screen1B4;
        view.SetMode(13);
        Assert.Equal(["open", "open", "load", "open"], login.Said);
        Assert.Same(there, view.Screen1B4);
        Assert.True(view.Detach(there)); // it is in the view twice now, as in retail
        view.SetMode(8);
        login.Said.Clear();
        Assert.Empty(rig.Said);
        view.SetMode(15);
        view.SetMode(-1);
        Assert.Equal(["505", "505"], rig.Said);
        Assert.Equal(8, view.Mode1AC);
        view.SetPresented(false);
        Assert.False(view.Screen1B4!.Open7C);

        // Whether the player wants to leave.
        var question = new Question();
        Assert.False(view.StepQuitQuestion());
        view.AskToQuit(); // nobody asks
        Assert.False(view.StepQuitQuestion());
        view.Asks228 = false;
        view.Object34 = question;
        question.Answer = 2;
        Assert.False(view.StepQuitQuestion());
        view.AskToQuit();
        Assert.Equal("YES_NO|Are you sure you want to quit?|320", question.Asked);
        question.Answer = 0;
        Assert.False(view.StepQuitQuestion());
        question.Answer = 2;
        Assert.True(view.StepQuitQuestion());
        Assert.Equal((1, false), (question.Closed, view.StepQuitQuestion()));
        view.AskToQuit();
        question.Answer = 1;
        login.Said.Clear();
        Assert.False(view.StepQuitQuestion());
        Assert.Equal(["quit"], login.Said);
        Assert.Equal(2, question.Closed);
        view.Object34 = null;
        Drop(view);
        Assert.Equal(["quit", "close", "gone"], login.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_music_goes_round_and_one_speech_follows_the_other() => With(rig =>
    {
        var miles = new EnbMilesSoftwareDevice();
        using var sounds = new EnbWWAudioRig(miles);
        EnbW3DAssetManager.Instance = rig.Assets;
        foreach (string n in (string[])["a", "b"]) sounds.Files[n + ".wav"] = EnbWWAudioPlaylistTests.Tone(1, 44100);
        sounds.Files["sounds.ini"] = "[fe_music.mp3]\r\nSoundFilename=a.wav\r\nSoundType=0\r\n"u8.ToArray();
        EnbSoundLibrary.Startup();
        try
        {
            var engine = EnbWWAudio.Engine;
            var view = new EnbCharacterView(null, 1);
            Assert.True(view.Music224 != null);
            Assert.Equal((0, true), (view.Music224->Vt->GetLoopCount(view.Music224), view.Music224->Vt->IsPlaying(view.Music224)));
            view.Say("a.wav\0 and what lies behind it"u8);
            view.Say(""u8);
            view.Say("\0nothing"u8);
            view.Say("b.wav"u8);
            Assert.Equal((2, false), (view.WaitingSpeeches, EnbSoundLibrary.IsDialogPlaying));
            var mix = new short[8820];
            void Step()
            {
                fixed (short* p = mix) miles.Mix(p, 4410);
                sounds.Time += 100;
                view.Render(true);
            }
            EnbAudibleSound* Speech(string name)
            {
                for (int i = 0; i < engine->Playlists[0].ActiveCount; i++)
                {
                    var s = (EnbAudibleSound*)engine->Playlists[0].Vector[i];
                    if (s != view.Music224 && System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)s->Vt->GetFileName(s)) == name) return s;
                }
                return null;
            }
            Step();
            var first = Speech("a.wav");
            Assert.True(first != null);
            Assert.Equal((1, 2), (view.WaitingSpeeches, first->Base.Counted.RefCount)); // the library's and the playlist's
            for (int i = 0; i < 8; i++) Step();
            Assert.Equal(1, view.WaitingSpeeches);
            for (int i = 0; i < 6 && view.WaitingSpeeches != 0; i++) Step();
            Assert.True(view.WaitingSpeeches == 0 && Speech("b.wav") != null);
            view.Say("a.wav"u8);
            view.StopSpeech();
            Assert.Equal((0, false), (view.WaitingSpeeches, EnbSoundLibrary.IsDialogPlaying));

            // The listener is where the room's camera stands, and looks along with it.
            view.SetModel(1, "FE01C");
            Step();
            Step();
            EnbMatrix3D ear;
            EnbSoundLibrary.GetListenerTransform(&ear);
            var camera = view.Camera68!.Transform;
            Assert.Equal((camera.M14, camera.M24, camera.M34), (ear.M14, ear.M24, ear.M34));
            // Forward (its x) is the camera's -z, up (its z) the camera's y.
            Assert.True(Vector3.Distance(new Vector3(-camera.M13, -camera.M23, -camera.M33), new Vector3(ear.M11, ear.M21, ear.M31)) < 1e-4f);
            Assert.True(Vector3.Distance(new Vector3(camera.M12, camera.M22, camera.M32), new Vector3(ear.M13, ear.M23, ear.M33)) < 1e-4f);
            view.Say("a.wav"u8);
            Step();
            Assert.True(EnbSoundLibrary.IsDialogPlaying);
            Drop(view);
            Assert.False(EnbSoundLibrary.IsDialogPlaying);
            Assert.True(view.Music224 == null);
            EnbWWAudioClass.OnFrameUpdate(engine, 0);
            Assert.Equal(0, engine->Playlists[0].ActiveCount);
        }
        finally { EnbSoundLibrary.Shutdown(); }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_frame_moves_the_person_and_draws_the_dazzles_and_the_end_takes_all() => With(rig =>
    {
        var view = new EnbCharacterView(null, 1);
        view.SetModel(1, "FE01C");
        view.SetModel(4, "FE_NAR_AGG");
        rig.Pass(50);
        view.Render(true);
        Assert.Same(view.Dazzles230, EnbDazzleLayer.Active);

        // The meshes that are known are asked for again when somebody new comes.
        var meshes = EnbWW3D.MeshRenderer!;
        view.ShowPair(0, 0);
        rig.Pass(50);
        view.Render(true);
        Assert.NotNull(meshes.RegisteredModels.First);
        view.ShowPerson(view.Looks88, true);
        Assert.Null(meshes.RegisteredModels.First);

        // A frame: the person moves; the dazzles of the room are drawn, and with that given back; what lies over the interface is drawn.
        var person = view.Person194!;
        var stepped = person.FE4;
        Assert.NotEqual(0u, EnbDazzleTables.TypeCount);
        var dazzle = new EnbDazzleRenderObjClass(0) { OnLayer = true };
        dazzle.AddRef();
        view.Dazzles230!.Lists[0] = dazzle;
        view.View1C!.Byte98 = false;
        for (int i = 0; i < 3; i++)
        {
            rig.Pass(50);
            view.Render(true);
        }
        Assert.NotEqual(stepped, person.FE4); // the frame it has moved in last
        Assert.Equal((1, false), (dazzle.RefCount, dazzle.OnLayer));
        Assert.Null(view.Dazzles230.Lists[0]);
        Assert.True(view.View1C.Byte98);
        dazzle.ReleaseRef();

        // The second model of the room has the room's lights too.
        view.SetModel(2, "FE_ROOM");
        view.SetRoomLights(0);
        view.DropModel(2);
        Assert.All(view.RoomLights3A8, Assert.Null);

        // An end that nobody has asked for does not count for the next movement.
        view.SetModel(0, "FE01A");
        view.Plays1D4[0].Ended = true;
        Assert.True(view.SetPlay(0, "FE01A.FE01A-1"));
        Assert.False(view.TakeEnded(0));

        view.ShowNarrator();
        var narrator = view.Narrator198!;
        narrator.AddRef();
        narrator.F2EC = "Welcome";
        view.DropNarrator();
        Assert.Null(narrator.F2EC);
        Assert.Equal(1, narrator.RefCount);
        narrator.ReleaseRef();
        Drop(view);
        Assert.Null(EnbDazzleLayer.Active);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_places_on_the_palettes() => With(rig =>
    {
        var view = new EnbCharacterView(null, 1);
        Vector2[] some = [new(1f, 2f), new(3f, 4f), new(5f, 6f)];
        view.SetPalettes(some, 1);
        var back = new Vector2[3];
        view.GetPalettes(back, 1);
        Assert.Equal(some, back);
        view.GetPalettes(back, 0);
        Assert.All(back, p => Assert.Equal(new Vector2(0.5f), p));
        Assert.Equal(some[1], view.Palettes400[3]);
        view.GetPalettes(new Vector2[10], 1);
        Assert.Empty(rig.Said);
        view.GetPalettes(new Vector2[11], 0);
        view.SetPalettes(new Vector2[11], 0);
        Assert.Equal(["1274", "1285"], rig.Said);
        Assert.Equal(new Vector2(0.5f), view.Palettes400[0]);
        Drop(view);
    });

    /// <summary>The loader's thread is held back, as by a busy machine: the textures of a person are asked for in frames of the game then, one after the other, each when what is drawn before
    /// it is there. Each made its pixels on the GC heap in its frame (one of 256 x 256 with four levels 348,624 bytes, one of 512 x 512 1.4 million).</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void A_texture_that_is_asked_for_late_makes_only_its_few_objects() => With(rig =>
    {
        var seen = new EnbCharacterView(null, 1);
        void Frames(uint time)
        {
            rig.Pass(time);
            seen.Render(true);
        }
        seen.SetModel(0, "FE01A");
        seen.SetModel(1, "FE01C");
        seen.SetModel(3, "comp00a");
        seen.SetModel(4, "FE_NAR_AGG");
        seen.SetPlay(0, "FE01A.FE01A-1");
        seen.PlayOnce(0, false);
        while (!seen.TakeEnded(0)) Frames(16);
        seen.ShowNarrator();
        seen.ShowPair(1, 2);
        int late = 0;
        long most = 0;
        EnbTextureLoader.Acquire(ref EnbTextureLoader.LoaderLock);
        try
        {
            seen.ShowPerson(seen.Looks88, true);
            for (int i = 0; i < 300; i++) Frames(50);
        }
        finally { EnbTextureLoader.Release(ref EnbTextureLoader.LoaderLock); }
        EnbClientAvatarObject[] people = [seen.Narrator198!, seen.Pair1A4[0]!, seen.Pair1A4[1]!, seen.Person194!];
        (EnbHAnimClass?, EnbHAnimClass?, byte, byte)[] Playing() => [.. people.Select(p => (p.FC0[0], p.FC0[1], p.FC8[0], p.FC8[1]))];
        for (int i = 0; i < 2000 && late < 8; i++)
        {
            var before = Playing();
            Thread.Sleep(1); // the loader's turn; how long it takes decides only in which frame a texture is counted
            int made = EnbNativeBlock.MadeByThread;
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            Frames(1);
            bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
            made = EnbNativeBlock.MadeByThread - made;
            if (made == 0 || !before.SequenceEqual(Playing())) continue; // a movement that begins has bytes of its own
            late += made;
            most = Math.Max(most, bytes / made);
        }
        Drop(seen);
        Assert.True(late >= 8, late + " textures came late");
        Assert.True(most is > 0 and <= 500, most + " bytes for one");
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_views_and_their_frames_leave_nothing_behind() => With(rig =>
    {
        // A frame makes nothing.
        var seen = new EnbCharacterView(null, 1);
        seen.SetModel(0, "FE01A");
        seen.SetPlay(0, "FE01A.FE01A-1");
        seen.PlayOnce(0, false);
        seen.SetModel(1, "FE01C");
        seen.SetModel(3, "comp00a");
        seen.SetModel(4, "FE_NAR_AGG");
        void Frames(uint time)
        {
            rig.Pass(time);
            seen.Render(true);
        }
        while (!seen.TakeEnded(0)) Frames(16); // what comes in sight on the way has its buffers after that
        seen.PlayOnce(0, false);
        // Not one byte, but in a frame that asks for a texture, which on a busy machine comes late here too: its few objects then (see the test above).
        void Quiet(uint time, string where, Func<bool>? counts = null)
        {
            int made = EnbNativeBlock.MadeByThread;
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            Frames(time);
            bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
            made = EnbNativeBlock.MadeByThread - made;
            if (counts is null || counts()) Assert.True(made == 0 ? bytes == 0 : bytes <= made * 500, where + ": " + bytes + " bytes with " + made + " textures");
        }
        for (int i = 0; i < 200; i++) Quiet(16, "the room, frame " + i);
        // With everybody there too, in each frame in which nobody begins another movement: an animation that is read for the first time makes some 2 KB then (EnbAvatarMovementAllocationTests has those that were played before).
        seen.ShowNarrator();
        seen.ShowPair(1, 2);
        seen.ShowPerson(seen.Looks88, true);
        for (int i = 0; i < 300; i++) Frames(50);
        EnbClientAvatarObject[] people = [seen.Narrator198!, seen.Pair1A4[0]!, seen.Pair1A4[1]!, seen.Person194!];
        var played = new (EnbHAnimClass?, byte)[people.Length * 2];
        int quiet = 0;
        for (int i = 0; i < 400; i++)
        {
            Quiet(16, "with everybody, frame " + i, () =>
            {
                bool same = true;
                for (int k = 0; k < played.Length; k++)
                {
                    var now = (people[k / 2].FC0[k & 1], people[k / 2].FC8[k & 1]); // a movement at its end counts as one that begins: the next is picked then
                    if (now != played[k]) same = false;
                    played[k] = now;
                }
                if (same) quiet++;
                return same;
            });
        }
        Assert.True(quiet > 200, quiet + "");
        Drop(seen);

        (int, int, int, int, int) before = default;
        (int, int, int, int, int) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread, EnbBridgeMeshPoolNode.TotalCount);
        var login = new Login { HasWindows = true };
        for (int i = 0; i < 100; i++)
        {
            var view = new EnbCharacterView(login, 1);
            SetAll(view);
            view.ShowPerson(view.Looks88, (i & 1) == 0);
            view.SetPlay(0, "FE01A.FE01A-1");
            view.PlayOnce(0, false);
            view.SetMode(1);
            rig.Pass(50);
            view.Render(true);
            view.Say("a speech that waits.wav"u8); // there is no sound here to say it
            Assert.Equal(1, view.WaitingSpeeches);
            EnbSimpleSceneClass[] scenes = [view.Scene6C!, view.Scene7C!, view.Scene84!];
            EnbCameraClass[] cameras = [view.Camera68!, view.Camera78!, view.Camera80!];
            foreach (var one in (EnbRefCountClass[])[.. scenes, .. cameras]) one.AddRef();
            view.SetPlay(2, "FE01A.FE01A-1"); // an animation without a model
            var loose = view.Plays1D4[2].Animation!;
            loose.AddRef();
            var man = view.People3B8[0]!;
            man.AddRef();
            Drop(view);
            Assert.Equal(1, man.RefCount);
            Assert.All((EnbRefCountClass[])[.. scenes, .. cameras], s => Assert.Equal(1, s.RefCount));
            Assert.All(scenes, s => Assert.True(s.RenderList.IsEmpty && s.LightList.IsEmpty));
            Assert.Equal(2, loose.RefCount); // the asset manager's and this one
            loose.ReleaseRef();
            Assert.Equal(0, view.WaitingSpeeches);
            foreach (var one in (EnbRefCountClass[])[.. scenes, .. cameras]) one.ReleaseRef();
            man.ReleaseRef();
            if (i == 9) before = Now();
        }
        Assert.Equal(before, Now());
    });
}
