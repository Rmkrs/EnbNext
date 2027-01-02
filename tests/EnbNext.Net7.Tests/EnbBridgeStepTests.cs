using System.Numerics;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The bridge in each frame (0053BD40, 0053CB40) and how it turns to a window (0053C670), with the installed bridges, their animations and a person of each race.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbBridgeStepTests
{
    private static Vector3 s_rate;

    private sealed class Options : IEnbMainViewOptions
    {
        public bool CameraBridge = true;
        public bool GetBoolean(string name) => name == "Camera_Bridge" && CameraBridge;
        public float GetFloat(string name) => 0f;
    }

    private sealed class Stage
    {
        public required Rig Rig;
        public required EnbItemsTestWorld World;
        public required EnbClientBridge Bridge;
        public required Options Options;
        public readonly EnbSimpleSceneClass Scene = new();
        public readonly EnbCameraClass Camera = new();
        public EnbRenderObjClass Model => Bridge.Mesh8!.Model1C!;
        public EnbClientAvatarObject Person => Bridge.Avatar10!;

        public void Frame(uint milliseconds = 20)
        {
            Rig.Pass(milliseconds);
            World.Now += milliseconds;
            Camera.SetTransform(EnbMatrix3D.Identity);
            if (Bridge.Avatar10 is { } person) person.FE4++; // as if a frame had been drawn (00BFAE58)
            Bridge.Step(Camera);
        }
    }

    private static void GetTurnRate(EnbPositionState* self, Vector3* to, uint time) => *to = s_rate;

    private static void With(int race, Action<Stage> body) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        var (personalities, tutorial, definitions) = (EnbPersonalityManager.Current, EnbTutorialManager.Current, new EnbReadFiles());
        EnbReadFiles.Looks = null;
        EnbTutorialManager.SetCurrent(new EnbTutorialManager(rig.Files));
        EnbPersonalityManager.SetCurrent(new EnbPersonalityManager(rig.Files));
        s_rate = default;
        // The ship turns as the test says.
        var table = stackalloc EnbPositionStateVt[1];
        var state = stackalloc EnbPositionState[1];
        var before = world.Ship!.PositionState;
        *table = *before->Vt;
        table->GetTurnRate = &GetTurnRate;
        state->Vt = table;
        world.Ship.PositionState = state;
        var options = new Options();
        var stage = new Stage { Rig = rig, World = world, Options = options, Bridge = new EnbClientBridge(world, options, rig.Files) };
        try
        {
            stage.Bridge.SetAvatar(EnbClientAvatarData.CreateDefault(race, 0, 0));
            stage.Bridge.SwitchHeld(stage.Scene);
            rig.Said.Clear();
            body(stage);
        }
        finally
        {
            stage.Bridge.Destroy();
            stage.Camera.ReleaseRef();
            world.Ship.PositionState = before;
            (EnbPersonalityManager.Current, EnbTutorialManager.Current) = (personalities, tutorial);
            definitions.Dispose();
        }
    });

    // ---- the same in doubles, by another way ----

    private static double[,] Of(in EnbMatrix3D m) => new double[,] { { m.M11, m.M12, m.M13, m.M14 }, { m.M21, m.M22, m.M23, m.M24 }, { m.M31, m.M32, m.M33, m.M34 }, { 0, 0, 0, 1 } };
    private static double[,] AboutX(double a) => new[,] { { 1, 0, 0, 0 }, { 0, Math.Cos(a), -Math.Sin(a), 0 }, { 0, Math.Sin(a), Math.Cos(a), 0 }, { 0, 0, 0, 1 } };
    private static double[,] AboutY(double a) => new[,] { { Math.Cos(a), 0, Math.Sin(a), 0 }, { 0, 1, 0, 0 }, { -Math.Sin(a), 0, Math.Cos(a), 0 }, { 0, 0, 0, 1 } };
    private static double[,] AboutZ(double a) => new[,] { { Math.Cos(a), -Math.Sin(a), 0, 0 }, { Math.Sin(a), Math.Cos(a), 0, 0 }, { 0, 0, 1, 0 }, { 0, 0, 0, 1 } };

    private static double[,] Times(params double[][,] all)
    {
        var now = all[0];
        foreach (var next in all.Skip(1))
        {
            var to = new double[4, 4];
            for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) for (int k = 0; k < 4; k++) to[i, j] += now[i, k] * next[k, j];
            now = to;
        }
        return now;
    }

    private static void Near(double[,] expected, in EnbMatrix3D actual, double within = 2e-4)
    {
        var there = Of(in actual);
        for (int i = 0; i < 3; i++) for (int j = 0; j < 4; j++) Assert.True(Math.Abs(expected[i, j] - there[i, j]) <= within, $"[{i},{j}] {expected[i, j]} expected, {there[i, j]}");
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void TheEyeIsAtTheCameraOfTheBridgeAndThePersonMoves(int race) => With(race, s =>
    {
        s.Frame();
        // The model stands as at the chair, for nothing turns; and the eye where its camera is.
        Near(Of(in EnbClientBridge.ChairTransform), in s.Model.Transform, 1e-6);
        Assert.NotEqual(0, s.Bridge.CameraBone24);
        Assert.Equal(s.Model.GetBoneIndex("cam_main"), s.Bridge.CameraBone24);
        Near(Of(s.Model.GetBoneTransform("cam_main")), in s.Camera.Transform);
        Assert.NotEqual(0f, s.Camera.Transform.M34);
        Assert.NotEqual((EnbRenderObjBits)0, s.Model.Bits & EnbRenderObjBits.ForceVisible);
        // The camera of the view goes with it from where it was.
        s.Rig.Pass(20);
        var at = EnbMatrix3D.Identity;
        (at.M11, at.M12, at.M21, at.M22) = (0.6f, -0.8f, 0.8f, 0.6f);
        (at.M14, at.M24, at.M34) = (100f, 20f, -3f);
        s.Camera.SetTransform(in at);
        s.Bridge.Step(s.Camera);
        Near(Times(Of(in at), Of(s.Model.GetBoneTransform("cam_main"))), in s.Camera.Transform);
        // The person breathes.
        var hands = new HashSet<Vector3>();
        for (int i = 0; i < 100; i++)
        {
            s.Frame(40);
            var hand = s.Person.F2BC!.GetBoneTransform("K_HEAD");
            hands.Add(new Vector3(hand.M14, hand.M24, hand.M34));
        }
        Assert.True(hands.Count > 20, "only " + hands.Count + " places of the head");
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void TheHeadTurnsTheEyeAndGoesBack(int race) => With(race, s =>
    {
        s.Frame();
        var bone = Of(s.Model.GetBoneTransform("cam_main"));
        s.Bridge.SetHeading(0.2f);
        s.Bridge.SetTilt(-0.15f);
        s.Frame();
        Near(Times(AboutX(-0.15f), AboutY(0.2f), bone), in s.Camera.Transform);
        Assert.Equal((0.2f, -0.15f, 0), (s.Bridge.Heading74, s.Bridge.Tilt70, s.Bridge.Byte78));
        s.Frame();
        Near(Times(AboutX(-0.15f), AboutY(0.2f), bone), in s.Camera.Transform);
        // It waits for as long as a picture at 60 a second takes; from then on 0.85 is left behind each such time.
        float left = MathF.Pow(.85f, (20 - 1000f / 60) / (1000f / 60));
        Assert.Equal(0.2f * left, s.Bridge.Heading74, 1e-5f);
        Assert.Equal(-0.15f * left, s.Bridge.Tilt70, 1e-5f);
        s.Frame();
        Near(Times(AboutX(-0.15f * left), AboutY(0.2f * left), bone), in s.Camera.Transform);
        for (int i = 0; i < 100; i++) s.Frame();
        Near(bone, in s.Camera.Transform);
        // An eye beside the bone: along its axes.
        s.Bridge.EyeOffset58 = new Vector3(0.5f, -0.25f, 2f);
        s.Frame();
        var beside = EnbMatrix3D.Identity;
        (beside.M14, beside.M24, beside.M34) = (0.5f, -0.25f, 2f);
        Near(Times(bone, Of(in beside)), in s.Camera.Transform);
        // And with the head turned, so that all three axes count.
        s.Bridge.SetHeading(0.2f);
        s.Bridge.SetTilt(-0.15f);
        s.Frame();
        Near(Times(AboutX(-0.15f), AboutY(0.2f), bone, Of(in beside)), in s.Camera.Transform, 1e-3);
        Assert.Empty(s.Rig.Said);
    });

    /// <summary>However many pictures there are, the head is back and the bridge leans as far after the same time; a slow hand, which moves the mouse only now and then, holds the head; and a picture that took long makes no jump.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItGoesByTimeAndNotByPictures() => With(0, s =>
    {
        (float Head, float Lean) After(int milliseconds, int pictures)
        {
            s_rate = default;
            for (int i = 0; i < 300; i++) s.Frame();
            s_rate = new Vector3(0f, 0f, 0.004f);
            s.Bridge.SetHeading(0.2f);
            s.Frame(0);
            int gone = 0;
            for (int i = 1; i <= pictures; i++)
            {
                int now = milliseconds * i / pictures;
                s.Frame((uint)(now - gone));
                gone = now;
            }

            return (s.Bridge.Heading74, s.Bridge.Turn64.Z);
        }

        var at60 = After(200, 12);
        Assert.Equal(0.2 * Math.Pow(.85, 11), at60.Head, 0.002);
        Assert.Equal(0.2 * (1 - Math.Pow(.8, 12)), at60.Lean, 0.002);
        foreach (int pictures in new[] { 29, 60, 72, 200 })
        {
            var many = After(200, pictures);
            Assert.Equal(at60.Head, many.Head, 0.002f);
            Assert.Equal(at60.Lean, many.Lean, 0.002f);
        }

        // 100 points of the mouse a second and 300 pictures: in two of three nothing moves.
        s.Bridge.SetHeading(0.2f);
        for (int i = 0; i < 90; i++)
        {
            if (i % 3 == 0) s.Bridge.SetHeading(s.Bridge.Heading74);
            s.Frame((uint)(i % 3 == 0 ? 4 : 3));
        }

        Assert.Equal(0.2f, s.Bridge.Heading74);
        s.Frame(400);
        Assert.InRange(s.Bridge.Heading74, 0.2f * .61f, 0.2f * .9f);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheBridgeLeansWithTheShipAndThePersonSteers() => With(0, s =>
    {
        s.Frame();
        Assert.Equal((default, 0x60000), (s.Bridge.Turn64, s.Bridge.Field7C));
        s_rate = new Vector3(0.001f, -0.002f, 0.004f);
        s.Frame();
        // A fifth of the way to 50 times the rate for each sixtieth of a second; the hands follow with the next frame.
        float share = 1 - MathF.Pow(.8f, 20 / (1000f / 60));
        Assert.True(Vector3.Distance(new Vector3(0.05f, -0.1f, 0.2f) * share, s.Bridge.Turn64) < 1e-6f, s.Bridge.Turn64.ToString());
        Assert.Equal(0x60000, s.Bridge.Field7C);
        var t = s.Bridge.Turn64;
        Near(Times(AboutZ(t.Z), AboutY(-t.Z), AboutX(t.Y), Of(in EnbClientBridge.ChairTransform)), in s.Model.Transform, 1e-6);
        s.Frame();
        // The eye stands in the bridge as it is at the chair, not as it leans: it is the bridge that moves in the picture.
        s.Model.SetTransform(in EnbClientBridge.ChairTransform);
        Near(Of(s.Model.GetBoneTransform("cam_main")), in s.Camera.Transform);
        Assert.Equal(0x40000, s.Bridge.Field7C);
        t = s.Bridge.Turn64;
        s.Frame();
        // As far as it turns, with half of how it pitches.
        int slot = s.Person.FC0[1] is not null ? 1 : 0;
        Assert.Equal(((MathF.Abs(t.Z) + t.Y * 0.5f) * 5.7295775f, 2), (s.Person.FD4[slot], s.Person.FDC[slot]));
        for (int i = 0; i < 40; i++) s.Frame();
        Assert.Equal(0x40000, s.Bridge.Field7C);
        Assert.Equal(0.2f, s.Bridge.Turn64.Z, 1e-4f);
        // The most it goes, and the least.
        s_rate = new Vector3(0f, 0f, 0.02f);
        for (int i = 0; i < 40; i++) s.Frame();
        slot = s.Person.FC0[1] is not null ? 1 : 0;
        Assert.Equal((1f, 2), (s.Person.FD4[slot], s.Person.FDC[slot]));
        s_rate = new Vector3(0f, -0.1f, 0.02f);
        for (int i = 0; i < 40; i++) s.Frame();
        slot = s.Person.FC0[1] is not null ? 1 : 0;
        Assert.Equal((0f, 2), (s.Person.FD4[slot], s.Person.FDC[slot]));
        // The other way: at once, for both weigh the same.
        s_rate = new Vector3(0f, 0f, -0.002f);
        for (int i = 0; i < 40; i++) s.Frame();
        Assert.Equal(0x40001, s.Bridge.Field7C);
        t = s.Bridge.Turn64;
        s.Frame();
        slot = s.Person.FC0[1] is not null ? 1 : 0;
        Assert.Equal((MathF.Abs(t.Z) + t.Y * 0.5f) * 5.7295775f, s.Person.FD4[slot], 1e-4f);
        Assert.InRange(s.Person.FD4[slot], 0.5f, 1f);
        // Straight on: back, and the gesture is over.
        s_rate = default;
        for (int i = 0; i < 200; i++) s.Frame();
        Assert.Equal(0x60000, s.Bridge.Field7C);
        Near(Of(in EnbClientBridge.ChairTransform), in s.Model.Transform, 1e-4);
        // Very little is a turn too, to either side.
        foreach (var (turn, hands) in new[] { (0.0002f, 0x40000), (-0.0002f, 0x40001) })
        {
            s_rate = new Vector3(0f, 0f, turn);
            for (int i = 0; i < 60; i++) s.Frame();
            Assert.Equal(hands, s.Bridge.Field7C);
            s_rate = default;
            for (int i = 0; i < 200; i++) s.Frame();
        }
        // Only from the main place.
        s_rate = new Vector3(0.001f, -0.002f, 0.004f);
        (s.Bridge.CameraIndex18, s.Bridge.CameraIndex1C) = (1, 1);
        var before = s.Bridge.Turn64;
        s.Bridge.Heading74 = 0.2f;
        s.Frame();
        Assert.True(MathF.Abs(s.Bridge.Turn64.Z) < MathF.Abs(before.Z));
        Near(Of(s.Model.GetBoneTransform("cam_main")), in s.Camera.Transform, 1e-3);
        Assert.Empty(s.Rig.Said);
    });

    // How far one place of the eye is from another, with where it looks.
    private static double Apart(in EnbMatrix3D a, in EnbMatrix3D b)
    {
        double[,] x = Of(in a), y = Of(in b);
        double sum = 0;
        for (int i = 0; i < 3; i++) for (int j = 0; j < 4; j++) sum += (x[i, j] - y[i, j]) * (x[i, j] - y[i, j]);
        return Math.Sqrt(sum);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheSoundsOfTheBridgeGoOnWithTheFrames() => With(0, s =>
    {
        var load = EnbRslSoundSystem.LoadAudioResource;
        try
        {
            int asked = 0;
            EnbRslSoundSystem.LoadAudioResource = (_, _) =>
            {
                asked++;
                return null;
            };
            for (int i = 0; i < 600; i++) s.Frame(1000);
            Assert.True(asked > 0, "nothing is heard in ten minutes");
        }
        finally { EnbRslSoundSystem.LoadAudioResource = load; }
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void ItTurnsToEachWindow(int race) => With(race, s =>
    {
        string[] places = ["cam_main", "cam_left", "cam_right", "cam_front"];
        s.Frame();
        var rest = places.Select(name => s.Model.GetBoneTransform(name)).ToArray(); // before an animation has moved the main one
        for (int from = 0; from < 4; from++)
        {
            for (int to = 0; to < 4; to++)
            {
                if (s.Bridge.CameraIndex18 != from)
                {
                    Assert.True(s.Bridge.TurnTo(from));
                    for (int i = 0; i < 300 && s.Bridge.CameraIndex1C != from; i++) s.Frame();
                }
                Assert.Equal((from, from), (s.Bridge.CameraIndex18, s.Bridge.CameraIndex1C));
                s.Frame();
                var start = s.Camera.Transform;
                Near(Of(s.Model.GetBoneTransform(places[from])), in start);
                Assert.Equal(from != to, s.Bridge.TurnTo(to));
                if (from == to) continue;
                Assert.Equal((to, from), (s.Bridge.CameraIndex18, s.Bridge.CameraIndex1C));
                Assert.False(s.Bridge.TurnTo(to == 3 ? 2 : 3));
                Assert.Equal(1, s.Bridge.Mesh8!.Field70 & 1);
                s.Frame();
                // It begins where the eye was and ends where it is to be.
                var there = rest[to];
                Assert.True(Apart(in start, in s.Camera.Transform) < Apart(in there, in s.Camera.Transform), $"{from} to {to} begins at the wrong end");
                // On its way, from where it was; the eye is the main one, which the animation moves.
                Assert.Equal((1, s.Model.GetBoneIndex("cam_main")), (s.Bridge.Byte20, s.Bridge.CameraBone24));
                int frames = 1;
                var last = s.Camera.Transform;
                for (; frames < 300 && s.Bridge.CameraIndex1C != to; frames++)
                {
                    last = s.Camera.Transform;
                    s.Frame();
                }
                Assert.True(Apart(in there, in last) < Apart(in start, in last), $"{from} to {to} ends at the wrong end");
                Assert.InRange(frames, 5, 200);
                Assert.Equal((0, s.Model.GetBoneIndex(places[to])), (s.Bridge.Byte20, s.Bridge.CameraBone24));
                s.Frame();
                Near(Of(s.Model.GetBoneTransform(places[to])), in s.Camera.Transform);
                Assert.True((new Vector3(start.M14, start.M24, start.M34) - new Vector3(s.Camera.Transform.M14, s.Camera.Transform.M24, s.Camera.Transform.M34)).Length() > 0.01f || start.M13 != s.Camera.Transform.M13);
            }
        }
        // Without the option, and while the bridge is not shown: at once, and the eye stays the main one without the option.
        s.Options.CameraBridge = false;
        Assert.True(s.Bridge.TurnTo(1));
        Assert.Equal((1, 1, s.Model.GetBoneIndex("cam_main")), (s.Bridge.CameraIndex18, s.Bridge.CameraIndex1C, s.Bridge.CameraBone24));
        s.Options.CameraBridge = true;
        s.Bridge.SwitchHeld(null);
        Assert.True(s.Bridge.TurnTo(2));
        Assert.Equal((2, 2, s.Model.GetBoneIndex("cam_right")), (s.Bridge.CameraIndex18, s.Bridge.CameraIndex1C, s.Bridge.CameraBone24));
        s.Bridge.Byte20 = 1;
        Assert.True(s.Bridge.TurnTo(3));
        Assert.Equal(s.Model.GetBoneIndex("cam_main"), s.Bridge.CameraBone24);
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsMissingIsReportedAndAFrameMakesNoGarbage() => With(1, s =>
    {
        s.Bridge.Step(null);
        Assert.Equal([$"{0x13B}"], s.Rig.Said);
        s.Rig.Said.Clear();
        var ship = s.World.Ship;
        s.World.Ship = null;
        s.Frame();
        Assert.Equal([$"{0x14C}"], s.Rig.Said);
        s.Rig.Said.Clear();
        s.World.Ship = ship;
        var bare = new EnbClientBridge(s.World, s.Options, new EnbIniTestDocs.TextFiles(""));
        bare.Step(s.Camera);
        Assert.Equal([$"{0x13E}"], s.Rig.Said);
        s.Rig.Said.Clear();
        Assert.True(bare.TurnTo(1));
        Assert.Equal([$"{0x1CE}"], s.Rig.Said);
        s.Rig.Said.Clear();
        bare.Destroy();

        // The person's own movements begin with a few objects each, about one in 300 frames; every other frame makes nothing.
        void Quiet()
        {
            int quiet = 0;
            for (int i = 0; i < 300; i++)
            {
                long at = GC.GetAllocatedBytesForCurrentThread();
                s.Frame();
                if (GC.GetAllocatedBytesForCurrentThread() == at) quiet++;
            }
            Assert.True(quiet >= 295, quiet + " frames");
        }
        for (int i = 0; i < 300; i++) s.Frame();
        Quiet();
        s_rate = new Vector3(0f, 0.001f, 0.004f);
        for (int i = 0; i < 30; i++) s.Frame();
        Quiet();
        Assert.Empty(s.Rig.Said);
    });
}
