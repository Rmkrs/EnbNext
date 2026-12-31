using System.Globalization;
using System.Numerics;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using static EnbNext.Net7.Tests.EnbStationTestWorld;

namespace EnbNext.Net7.Tests;

/// <summary>The camera of a station, its people at their places and its animations. The numbers of the camera come from retail's own code (<see cref="EnbStationCameraTrace"/>).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStationCameraTests : IDisposable
{
    private readonly EnbSClientSequenceTests _around = new();

    public void Dispose() => _around.Dispose();

    private static void With(Action<Rig, Guest, View> body) => EnbSClientSequenceTests.With(rig =>
    {
        var client = Arrive(rig);
        EnbSClientSequenceTests.Run(client, rig, 4);
        rig.Said.Clear();
        body(rig, client, client.Station!);
        EnbSClientSequenceTests.End(client);
    });

    /// <summary>A model with one bone wherever it is asked for, which notes the animations it is given.</summary>
    private sealed class Model : EnbRenderObjClass
    {
        public EnbMatrix3D Bone = EnbMatrix3D.Identity;
        public readonly List<string> Asked = [], Played = [];
        public override string GetName() => "model";
        public override int GetClassId() => 5;
        public override EnbRenderObjClass Clone() => this;

        public override EnbMatrix3D GetBoneTransform(ReadOnlySpan<char> name)
        {
            Asked.Add(name.ToString());
            return Bone;
        }

        public override void SetAnimation(EnbHAnimClass? anim, float frame, int playMode) => Played.Add(FormattableString.Invariant($"{(anim is null ? "none" : "it")} {frame:R} {playMode}"));
    }

    private static float[] Floats(string hex) => [.. Enumerable.Range(0, hex.Length / 8).Select(i => BitConverter.UInt32BitsToSingle(uint.Parse(hex.AsSpan(i * 8, 8), NumberStyles.HexNumber)))];

    private static EnbMatrix3D Matrix(string hex)
    {
        EnbMatrix3D m = default;
        float[] from = Floats(hex);
        for (int i = 0; i < 12; i++) ((float*)&m)[i] = from[i];
        return m;
    }

    // Bit for bit, but for the sign of a zero.
    private static void Same(string what, string expected, in EnbMatrix3D actual)
    {
        float[] want = Floats(expected);
        fixed (EnbMatrix3D* m = &actual)
            for (int i = 0; i < 12; i++) Assert.True(want[i] == ((float*)m)[i], FormattableString.Invariant($"{what} [{i}]: {want[i]:R} expected, {((float*)m)[i]:R}"));
    }

    private static EnbMatrix3D Seen(EnbStationView view)
    {
        view.Camera6C!.ValidateTransform();
        return view.Camera6C.Transform;
    }

    /// <summary>0069E260, 0069E510, 0069E6E0, 0069EB20 and 0069ED80 beside retail's own code at 24 bits: to the last bit.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheCameraIsWhereRetailsIs() => With((rig, client, view) =>
    {
        string trace = Environment.GetEnvironmentVariable("ENBNEXT_STATION_CAMERA_TRACE") is { Length: > 0 } file ? File.ReadAllText(file) : EnbStationCameraTrace.Text;
        var room = new Model();
        view.SetModel(1, room);
        var counts = new Dictionary<string, int>();
        foreach (string line in trace.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] w = line.Split(' ');
            counts[w[0]] = counts.GetValueOrDefault(w[0]) + 1;
            string what = $"{w[0]} {counts[w[0]]}";
            var place = Matrix(w[1]);
            switch (w[0])
            {
                case "bone":
                    room.Bone = place;
                    room.Asked.Clear();
                    view.PutCameraAtBone("camera_3rd");
                    Assert.Equal(["camera_3rd"], room.Asked);
                    Same(what, w[2], view.Rest84);
                    Same(what, w[3], Seen(view));
                    break;
                case "put":
                    view.OverE8 = 3f;
                    view.Camera6C!.SetTransform(EnbMatrix3D.Identity);      // the round before had the same place
                    view.PutCamera(in place);
                    Same(what, w[2], view.Rest84);
                    Same(what, w[3], Seen(view));
                    Assert.Equal(0f, view.OverE8);
                    break;
                case "go0" or "go1":
                    room.Bone = place;
                    view.Rest84 = Matrix(w[2]);
                    (view.OverE8, view.Waits1C4) = (3f, 0);
                    view.MoveCameraToBone("cam_bar", 4, w[0] == "go1", Floats(w[3])[0]);
                    Same(what, w[4], view.GoalB4);
                    Assert.Equal((4f, 0f, 3), (view.SecondsE4, view.OverE8, view.Waits1C4));
                    break;
                case "move":
                    (view.OverE8, view.Waits1C4) = (3f, 0);
                    view.MoveCamera(in place, 5, false);
                    Same(what, w[2], view.GoalB4);
                    Assert.Equal((5f, 3f, 0), (view.SecondsE4, view.OverE8, view.Waits1C4));
                    view.MoveCamera(in place, 6, true);
                    Assert.Equal((6f, 0f, 3), (view.SecondsE4, view.OverE8, view.Waits1C4));
                    break;
                case "way":
                    float[] time = Floats(w[3]), after = Floats(w[6]);
                    (view.Rest84, view.GoalB4, view.SecondsE4, view.OverE8, view.Waits1C4) = (place, Matrix(w[2]), time[0], time[1], 0);
                    rig.Pass(uint.Parse(w[4]));
                    view.Render(true);
                    Same(what, w[5], Seen(view));
                    Assert.Equal((what, after[0], after[1]), (what, view.SecondsE4, view.OverE8));
                    if (after[0] == 0f) Same(what, w[2], view.Rest84);
                    break;
                default:
                    Assert.Fail(line);
                    break;
            }
        }

        Assert.Equal(6, counts.Count);
        Assert.All(counts.Values, count => Assert.True(count >= 12));
        view.ClearModel(1);
        Assert.Equal(1, room.RefCount);
    });

    /// <summary>A way of the camera: it waits three pictures, goes, and arrives; then nothing moves it any more. Without a room it does not move at all.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheCameraOnItsWay() => With((rig, client, view) =>
    {
        var start = Seen(view);
        view.PutCameraAtBone("a");
        view.PutCamera(EnbMatrix3D.Identity);
        view.MoveCameraToBone("a", 1, false, 0f);
        view.MoveCamera(EnbMatrix3D.Identity, 1, true);
        Assert.Equal((start, 0f), (Seen(view), view.SecondsE4));

        var room = new Model();
        view.SetModel(1, room);
        view.PutCamera(EnbMatrix3D.Identity);
        var from = Seen(view);
        room.Bone.M14 = 100f;
        view.MoveCameraToBone("cam", 1, true, 0f);
        void Picture(uint time)
        {
            rig.Pass(time);
            view.Render(true);
        }

        for (int i = 0; i < 2; i++)
        {
            Picture(100);
            Assert.Equal(from, Seen(view));
        }

        float before = 0f;
        for (int i = 1; i <= 9; i++)
        {
            Picture(100);
            float x = Seen(view).M14;
            Assert.True(x > before && x < 100f, $"{i}: {before} {x}");
            if (i == 5) Assert.Equal(50f, x, 0.01f);
            before = x;
        }

        Picture(70);
        Assert.True(Seen(view).M14 < 100f && view.SecondsE4 == 1f);
        Picture(130);
        Assert.Equal((100f, 0f), (Seen(view).M14, view.SecondsE4));
        Assert.Equal(view.GoalB4, view.Rest84);
        view.Camera6C!.SetPosition(new Vector3(1f, 2f, 3f));
        Picture(100);
        Assert.Equal(1f, Seen(view).M14);
        view.ClearModel(1);
    });

    /// <summary>0069DC80 and 0069DFC0: on a bone with its axes, or beside it as the player came through the door (+0x1E0) and turned as he was; and his own steps go on from there (+0x330).</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void APersonAtHisPlace() => With((rig, client, view) =>
    {
        var person = new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(0, 0, 0), 0, 0, null) { F2BC = new EnbSegmentedLineClass() }; // without a body it is nowhere
        void At(in EnbMatrix3D expected)
        {
            person.ValidateTransform();
            Assert.Equal(expected, person.Transform);
            var m = expected;
            Assert.Equal(new ReadOnlySpan<float>(&m, 12), person.F330);
        }

        var turned = EnbMatrix3D.Identity;
        EnbMatrix3D.ApplyRotationB(ref turned, 0.5f);
        (turned.M14, turned.M24, turned.M34) = (10f, 20f, 30f);
        view.PlaceAt(person, in turned, false);
        At(in turned);

        // Without a room, and without a person, nothing.
        view.PlaceAtBone(person, "Spawn01", false);
        At(in turned);
        var room = new Model { Bone = EnbMatrix3D.Identity };
        (room.Bone.M14, room.Bone.M24, room.Bone.M34) = (1f, 2f, 3f);
        view.SetModel(1, room);
        view.PlaceAtBone(null, "Spawn01", false);
        view.PlaceAt(null, in turned, true);
        Assert.Empty(room.Asked);

        // Also while it walks by itself, when its own vt+0x50 leaves +0x330 as it is.
        person.F36C = 1;
        view.Offset1E0 = new Vector3(0.5f, 0.25f, 4f);
        view.PlaceAtBone(person, "Spawn01", true);
        Assert.Equal(["Spawn01"], room.Asked);
        var beside = turned;
        (beside.M14, beside.M24, beside.M34) = (1.5f, 2.25f, 7f);
        At(in beside);
        view.PlaceAtBone(person, "Spawn02", false);
        At(in room.Bone);
        var there = turned;
        (there.M14, there.M24, there.M34) = (-10f, -20f, -30f);
        view.PlaceAt(person, in there, true);
        var expected = room.Bone;
        (expected.M14, expected.M24, expected.M34) = (-9.5f, -19.75f, -26f);
        At(in expected);
        person.ReleaseRef();
        view.ClearModel(1);
    });

    /// <summary>0069DBA0 and 0069DB50: counted, one in the place of the other; and what is left goes with the view.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheModelsAreCounted() => With((rig, client, view) =>
    {
        Model one = new(), two = new();
        view.SetModel(1, one);
        view.SetModel(1, one);
        Assert.Equal(2, one.RefCount);
        view.SetModel(1, two);
        Assert.Equal((1, 2), (one.RefCount, two.RefCount));
        view.ClearModel(1);
        view.ClearModel(1);
        Assert.Equal(1, two.RefCount);
        view.SetModel(2, one);
        Assert.Same(one, view.Behind);
        view.Animate(two, "tbar06.tbar06-1", 5, false, false);
        Assert.Equal(2, two.RefCount);
        client.CloseStation(false, 5, 0);
        Assert.Equal((1, 1), (one.RefCount, two.RefCount));
    });

    /// <summary>0069F540, 0069F710, 0069F850 and 0069F480, with an installed animation: forwards the model plays it and the view counts its frames; backwards the view shows each frame; six at a time.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheAnimations() => With((rig, client, view) =>
    {
        const string Name = "tbar06.tbar06-1";      // 0063C590, "%sbar06.%sbar06-1"
        var animation = EnbW3DAssetManager.Instance!.GetHAnim(Name)!;
        int frames = animation.GetNumFrames();
        float rate = animation.GetFrameRate();
        int count = animation.RefCount;
        Assert.True(frames > 4 && rate > 0f);
        var door = new Model();
        void Picture(uint time)
        {
            rig.Pass(time);
            view.Render(true);
        }

        for (int which = 0; which < EnbStationView.Animations; which++) Assert.True(view.AnimationIsOver(which));
        view.Animate(null, Name, 2, false, false);
        Assert.True(view.AnimationIsOver(2));

        // Forwards.
        view.Animate(door, Name, 2, false, false);
        Assert.Empty(door.Played);
        Assert.Equal((2, count + 1, false), (door.RefCount, animation.RefCount, view.AnimationIsOver(2)));
        Assert.True(view.AnimationIsOver(3));
        Picture(100);
        Assert.Equal(["it 0 2"], door.Played);
        Assert.Equal(0f, view.GetFrame(2));
        uint half = (uint)(frames / rate * 500f);
        Picture(half);
        Assert.Equal((float)(rate * (half * 0.001f)), view.GetFrame(2));
        Assert.False(view.AnimationIsOver(2));
        Picture((uint)((frames - 0.5f - view.GetFrame(2)) / rate * 1000f));
        Assert.InRange(view.GetFrame(2), frames - 1f, frames - 0.1f);
        Assert.False(view.AnimationIsOver(2));           // in its last frame
        Picture(half + 100);
        Assert.True(view.AnimationIsOver(2));
        Assert.Equal(["it 0 2"], door.Played);

        // It goes on, in the place of the one before: that is put to its first frame.
        door.Played.Clear();
        view.Animate(door, Name, 2, true, false);
        Assert.Equal(["it 0 0"], door.Played);
        Assert.Equal((2, 0f), (door.RefCount, view.GetFrame(2)));
        Picture(10);
        Assert.Equal(["it 0 0", "it 0 1"], door.Played);

        // Backwards.
        door.Played.Clear();
        view.Animate(door, Name, 0, false, true);
        string last = (frames - 1f).ToString("R", CultureInfo.InvariantCulture);
        Assert.Equal([$"it {last} 2"], door.Played);
        Assert.True(view.AnimationIsOver(0));             // before its first picture
        door.Played.Clear();
        view.StopAnimation(2);
        Assert.Equal(["it 0 0"], door.Played);
        door.Played.Clear();
        Picture(10);
        Assert.Equal([$"it {last} 2"], door.Played);
        Assert.Equal((frames, false), ((int)view.GetFrame(0), view.AnimationIsOver(0)));
        door.Played.Clear();
        Picture(half);
        float now = frames - (float)(rate * (half * 0.001f));
        Assert.Equal((now, false), (view.GetFrame(0), view.AnimationIsOver(0)));
        Assert.Equal([$"it {now.ToString("R", CultureInfo.InvariantCulture)} 0"], door.Played);
        Picture((uint)((view.GetFrame(0) - 0.3f) / rate * 1000f));
        Assert.InRange(view.GetFrame(0), 0.1f, 0.49f);
        Assert.False(view.AnimationIsOver(0));
        Picture(half + 100);
        Assert.True(view.AnimationIsOver(0));

        // The sixth, too.
        door.Played.Clear();
        view.Animate(door, Name, EnbStationView.Animations - 1, false, false);
        Picture(10);
        Assert.Contains("it 0 2", door.Played);
        view.StopAnimation(EnbStationView.Animations - 1);

        // One the files do not have: the one before goes, and there is none.
        view.Animate(door, "tbar06.no such", 0, false, false);
        Assert.Equal((1, true, count), (door.RefCount, view.AnimationIsOver(0), animation.RefCount));
        view.StopAnimation(0);
        animation.ReleaseRef();
    });

    /// <summary>The camera on its way and six animations make nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AMovingPictureMakesNothing() => With((rig, client, view) =>
    {
        var room = client.RoomOf(0).Mesh84.Model1C!;
        view.SetModel(1, room);
        for (int i = 0; i < EnbStationView.Animations; i++) view.Animate(room, "tbar06.tbar06-1", i, false, i % 2 == 1);
        view.PutCamera(EnbMatrix3D.Identity);
        var far = EnbMatrix3D.Identity;
        far.M14 = 500f;
        view.MoveCamera(in far, 20, true);
        EnbSClientSequenceTests.Run(client, rig, 10);
        float before = Seen(view).M14;
        EnbAllocations.None(200, () => EnbSClientSequenceTests.Run(client, rig, 1));
        Assert.True(Seen(view).M14 > before && view.SecondsE4 == 20f);
        for (int i = 0; i < EnbStationView.Animations; i++) view.StopAnimation(i);
        view.ClearModel(1);
    });
}
