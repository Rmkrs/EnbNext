using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>What the screens tell an avatar (00784A50, 00784E00, 00786370, 007896B0, 00788EF0, 00785F20) and its end (0077C080), with the installed people.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAvatarCommandTests : IDisposable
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

    private static void With(Action<Rig> body) => Rig.With(rig =>
    {
        EnbReadFiles.Looks = null;
        EnbTutorialManager.Current = null;
        EnbRslSoundSystem.LoadAudioResource = (_, _) => null;
        EnbPersonalityManager.SetCurrent(new EnbPersonalityManager(rig.Files));
        body(rig);
    });

    private static EnbClientAvatarObject Person(int race = 0, int profession = 0, int gender = 0, byte keepParts = 0)
        => new(EnbClientAvatarData.CreateDefault(race, profession, gender), 1, keepParts, null);

    private sealed class Sound : IEnbRslSound
    {
        public readonly List<string> Said = [];
        public void SetTransform(in EnbMatrix3D transform) { }
        public void Slot6C(int value) { }
        public void Slot70() { }
        public void SlotA0(int value) => Said.Add("stop " + value);
        public void SlotA4(int value) { }
        public void SlotAC(int value) { }
        public bool IsPlaying() => true;
        public void SlotE4(uint once) { }
        public void Release() => Said.Add("release");
        public void AddRef() { }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void A_text_becomes_what_it_does() => With(rig =>
    {
        var who = new EnbClientAvatarObject(EnbClientAvatarData.Create(1, null), 1, 0, null); // the narrator knows the two ways
        who.F24C = 7;
        who.F220 = 1;
        who.Say("/walk_on\0"u8.ToArray(), true, true);
        Assert.Equal((2, 1, -1, 0, 1), (who.F2A4.Count, who.F214, who.F24C, who.F220, who.F215));
        int on = who.F2A4[0]!.Number;
        Assert.Equal((sbyte)who.Nlp!.GetBodyAnimNumber("walk_on\0"u8), on);
        Assert.Equal(who.F2A4[1]!.Number, (sbyte)who.Nlp!.GetBodyAnimNumber("breathe1\0"u8)); // then it stands
        Assert.Equal(1, who.F208);

        // Not at once, and with the blend: what plays goes on.
        who.F24C = 7;
        who.Say("/walk_off\0"u8.ToArray(), false, false);
        Assert.Equal((2, 0, 7, 0), (who.F2A4.Count, who.F214, who.F24C, who.F215));
        Assert.NotEqual(on, who.F2A4[0]!.Number);
        Assert.Equal((sbyte)who.Nlp!.GetBodyAnimNumber("walk_off\0"u8), who.F2A4[0]!.Number);

        // While it walks it does not listen.
        who.F2F8 = 1;
        who.Say("/walk_on\0"u8.ToArray(), true, true);
        who.F2F8 = 0;
        who.F308 = 0.5f;
        who.Say("/walk_on\0"u8.ToArray(), true, true);
        who.F308 = 0f;
        Assert.Equal((0, 7), (who.F214, who.F24C));

        // Without a parser it is told.
        var nlp = who.Nlp;
        who.Nlp = null;
        rig.Said.Clear();
        who.Say("hello\0"u8.ToArray(), true, true);
        Assert.Equal(["2675", "2676"], rig.Said.Select(s => s.Split(' ')[0]));
        Assert.Equal(0, who.F214);
        who.Nlp = nlp;
        who.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void It_stops_talking_and_hides() => With(rig =>
    {
        var who = Person();
        var sound = new Sound();
        who.F2E8 = sound;
        who.F2EC = "x";
        who.F208 = 3;
        who.F214 = 0;
        var tutorial = new EnbTutorialManager(rig.Files) { Step = new EnbTutorialStep(), LineIndex = 4 };
        EnbTutorialManager.SetCurrent(tutorial);
        who.StopTalking();
        Assert.Equal(["stop 1", "release"], sound.Said);
        Assert.Equal((0, (byte)1, true, true, 0), (who.F208, who.F214, who.F2E8 is null, who.F2EC is null, tutorial.LineIndex));
        Assert.Null(tutorial.Step);
        EnbTutorialManager.SetCurrent(null);
        who.StopTalking();

        Assert.False(who.IsBodyHidden());
        who.SetBodyHidden(true);
        Assert.Equal((true, true, true), (who.IsBodyHidden(), who.F2BC!.IsHidden(), who.F2B8!.IsHidden()));
        who.SetBodyHidden(false);
        Assert.Equal((false, false), (who.F2BC.IsHidden(), who.F2B8.IsHidden()));
        who.ReleaseRef();
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, "av_tele01", 0.7f, 3.2f, false)]
    [InlineData(2, "av_tele03", 0.5f, 1f, true)]
    [InlineData(3, "av_tele02", 0.5f, 1f, false)]
    [InlineData(4, "av_tele04", 0f, 0.5f, true)]
    public void It_is_beamed(int kind, string model, float at, float length, bool hidden) => With(rig =>
    {
        var scene = new EnbSimpleSceneClass();
        var who = Person();
        who.SetTransform(EnbMatrix3D.Identity with { M14 = 3f, M24 = 4f, M34 = 5f });
        who.AddToScene(scene);
        who.Beam(kind);
        var effect = (EnbRenderObjClass)who.F370!;
        Assert.Equal((model, kind, at, length), (effect.GetName()!.ToLowerInvariant(), who.F380, who.F378, who.F37C));
        Assert.Equal((hidden, false, false), (who.IsBodyHidden(), effect.IsHidden(), effect.IsAnimationHidden()));
        Assert.Same(scene, effect.PeekScene());
        Assert.Equal(new System.Numerics.Vector3(3f, 4f, 5f), new System.Numerics.Vector3(effect.Transform.M14, effect.Transform.M24, effect.Transform.M34));
        Assert.Same(who.F374, effect.PeekAnimation());

        // The same kind again changes nothing.
        who.Beam(kind);
        Assert.Same(effect, who.F370);

        // Half a second and more: it has come or gone; at the end the effect is away.
        rig.Pass(0);
        for (float left = length; left > 0f; left -= 0.1f)
        {
            rig.Pass(100);
            who.UpdateTimedSwap();
        }
        rig.Pass(100);
        who.UpdateTimedSwap();
        Assert.Equal((0, true, true, -100f, 0f), (who.F380, who.F370 is null, who.F374 is null, who.F378, who.F37C));
        Assert.Equal(!hidden, who.IsBodyHidden());
        Assert.Null(effect.PeekScene());

        who.F36C = 1;
        who.F330[3] = 9f;
        who.Beam(kind);
        Assert.Equal(9f, ((EnbRenderObjClass)who.F370!).Transform.M14);
        var animation = who.F374!;
        int count = animation.RefCount;
        animation.AddRef();
        who.EndBeam();
        Assert.Equal(count - 2, animation.RefCount - 1); // the model had it too
        animation.ReleaseRef();
        Assert.Equal((0, true, true), (who.F380, who.F370 is null, who.F374 is null));
        who.Beam(0);
        who.Beam(5);
        Assert.Equal((0, true), (who.F380, who.F370 is null));
        who.RemoveFromScene();
        who.ReleaseRef();
        scene.ReleaseRef();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void As_a_render_object_it_is_its_body() => With(rig =>
    {
        var scene = new EnbSimpleSceneClass();
        var who = Person();
        var body = who.F2BC!;
        Assert.Equal(1, who.GetNumSubObjects());
        Assert.Null(who.GetSubObject(1));
        Assert.Same(body, who.GetSubObject(0));
        body.ReleaseRef();
        who.AddToScene(scene);
        Assert.Same(scene, body.PeekScene());

        var place = EnbMatrix3D.Identity with { M14 = 3f, M24 = 4f, M34 = 5f };
        who.SetTransform(place);
        Assert.Equal((place, place, 3f, 5f), (who.Transform, body.Transform, who.F330[3], who.F330[11]));
        who.SetPosition(new(9f, 8f, 7f));
        Assert.Equal((9f, 7f, 3f), (who.Transform.M14, body.Transform.M34, who.F330[3]));
        var rinfo = new EnbRenderInfoClass();
        who.SetHidden(true);
        body.SetHidden(true);
        who.Render(ref rinfo);
        Assert.Equal((place, place), (who.Transform, body.Transform));
        who.F36C = 1;
        who.SetTransform(place with { M14 = 6f });
        Assert.Equal((6f, 6f, 3f), (who.Transform.M14, body.Transform.M14, who.F330[3]));

        who.SetLodLevel(100);
        Assert.Equal((body.GetLodCount() - 1, body.GetLodCount()), (who.GetLodLevel(), who.GetLodCount()));
        Assert.Equal(who.F2B8!.GetLodCount() - 1, who.F2B8.GetLodLevel());
        int most = who.GetLodLevel();
        who.SetLodLevel(-1);
        Assert.Equal(most, who.GetLodLevel());
        who.SetLodLevel(0);
        Assert.Equal((0, 0), (body.GetLodLevel(), who.F2B8.GetLodLevel()));
        // A model that does not look at the level itself: it gets none above what it has.
        var head = who.F2B8;
        Leveled other = new(3), otherHead = new(2);
        (who.F2BC, who.F2B8) = (other, otherHead);
        who.SetLodLevel(100);
        Assert.Equal((2, 1), (other.Level, otherHead.Level));
        who.SetLodLevel(1);
        Assert.Equal((1, 1), (other.Level, otherHead.Level));
        (who.F2BC, who.F2B8) = (body, head);
        other.ReleaseRef();
        otherHead.ReleaseRef();

        float Cost()
        {
            EnbPredictiveLodOptimizer.Clear();
            who.PrepareLod(new EnbCameraClass());
            return EnbPredictiveLodOptimizer.TotalCost;
        }
        body.SetHidden(false);
        float hidden = Cost();
        who.SetHidden(false);
        Assert.True(hidden == 0f && Cost() > 0f, hidden + "");
        EnbPredictiveLodOptimizer.Clear();
        who.RemoveFromScene();
        Assert.Null(body.PeekScene());
        who.ReleaseRef();
        scene.ReleaseRef();

        // Without a body it is nothing.
        var none = new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(0, 0, 0), 0, 1, null);
        none.SetTransform(place);
        none.SetPosition(new(1f, 1f, 1f));
        none.Render(ref rinfo);
        none.Beam(4);
        none.SetLodLevel(1);
        Assert.Equal((0, 0, 1, 0f, true), (none.GetNumSubObjects(), none.GetLodLevel(), none.GetLodCount(), none.Transform.M14, none.F370 is null));
        none.ReleaseRef();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_shadow_lies_on_its_reference() => With(rig =>
    {
        var who = Person();
        who.SetShadow(true);
        var shadow = who.F2C4!;
        Assert.Same(who.F2BC, shadow.GetContainer());
        shadow.AddRef();
        who.SetShadow(true);
        Assert.NotSame(shadow, who.F2C4);
        Assert.Equal((1, true), (shadow.RefCount, shadow.GetContainer() is null));
        shadow.ReleaseRef();
        who.SetShadow(false);
        Assert.Null(who.F2C4);
        who.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_narrator_is_a_person_of_its_own() => With(rig =>
    {
        var data = EnbClientAvatarData.Create(1, null);
        Assert.Equal((1, (byte)2), (data.ReadInt32(8), data.Bytes[0xD]));
        Assert.NotEqual(EnbClientAvatarData.Create(0, null).Bytes, data.Bytes);
        var who = new EnbClientAvatarObject(data, 1, 0, null);
        Assert.NotNull(who.F2BC);
        who.ReleaseRef();
        Assert.Empty(rig.Said);
    });

    private sealed class Leveled(int count) : EnbRenderObjClass
    {
        public int Level;
        public override int GetClassId() => 0x7777;
        public override EnbRenderObjClass Clone() => new Leveled(count);
        public override int GetLodCount() => count;
        public override int GetLodLevel() => Level;
        public override void SetLodLevel(int level) => Level = level;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_people_leave_nothing_behind() => With(rig =>
    {
        var scene = new EnbSimpleSceneClass();
        (int, int, int, int) before = default;
        (int, int, int, int) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread);
        for (int i = 0; i < 108; i++)
        {
            var who = Person(i % 3, i / 3 % 3, i / 9 % 2, (byte)(i & 1));
            who.AddToScene(scene);
            who.SetShadow(true);
            who.Say("/walk_on\0"u8.ToArray(), true, true);
            who.Beam(1 + (i & 3));
            for (int k = 0; k < 3; k++)
            {
                rig.Pass(60);
                who.AnimateFrame();
            }
            var body = who.F2BC!;
            var head = who.F2B8!;
            body.AddRef();
            head.AddRef();
            who.RemoveFromScene();
            // What it shares with the others: one count less of each, and two of the beam's animation, which its model had too, and of that model, which the scene had.
            EnbRefCountClass?[] shared = [who.FC0[0] ?? who.FC0[1], who.FBC, who.F374, who.F370];
            var counts = shared.Select(s => s!.RefCount).ToArray();
            foreach (var one in shared) one!.AddRef();
            var stream = who.FE8;
            Assert.True(stream.Size > 0);
            int neck = body.GetBoneIndex("K_Head");
            body.CaptureBone(neck); // as the noise of the head does
            Assert.True(neck != 0 && body.IsBoneCaptured(neck));
            var lines = who.F2A4;
            lines.PushBack(new EnbAvatarQueuedLine());
            who.ReleaseRef();
            Assert.Equal((false, 0, 0), (body.IsBoneCaptured(neck), lines.Count, lines.Capacity));
            Assert.Equal([counts[0], counts[1], counts[2] - 1, counts[3] - 1], shared.Select(s => s!.RefCount));
            foreach (var one in shared) one!.ReleaseRef();
            Assert.True(stream.Size == 0 && stream.Buffer == null);
            Assert.Equal((1, 1, true), (body.RefCount, head.RefCount, head.GetContainer() is null));
            body.ReleaseRef();
            head.ReleaseRef();
            if (i == 53) before = Now();
        }
        Assert.Equal(before, Now());
        Assert.True(scene.RenderList.IsEmpty && scene.UpdateList.IsEmpty);
        scene.ReleaseRef();
    });
}
