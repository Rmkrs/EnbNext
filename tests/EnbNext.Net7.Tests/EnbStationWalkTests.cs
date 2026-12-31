using System.Numerics;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using static EnbNext.Net7.Tests.EnbStationRoomTests;
using static EnbNext.Net7.Tests.EnbStationTestWorld;

namespace EnbNext.Net7.Tests;

/// <summary>The frame of a room of a station: the player walks by the keys and by the mouse, the walls hold him, the camera goes with him.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStationWalkTests : IDisposable
{
    private readonly EnbSClientSequenceTests _around = new();
    private readonly Held _held = new();

    public void Dispose()
    {
        EnbSoundDelayedRelease.StartOver();
        _around.Dispose();
    }

    private sealed class Held : EnbKeyboardHandler
    {
        public readonly HashSet<int> Down = [];
        public override bool Query(int key, int withModifiers) => Down.Contains(key);
    }

    private sealed class Names : IEnbClientKeys
    {
        public readonly List<(string Name, int Id, ushort Flags)> Added = [];
        public readonly List<(string Name, ushort Flags)> Removed = [];
        public nuint SignalKey => default;
        public int AddKeys(EnbWindowKeys list, ReadOnlySpan<byte> name, int id, ushort flags = 0) { Added.Add((System.Text.Encoding.ASCII.GetString(name), id, flags)); return 1; }
        public int RemoveKeys(EnbWindowKeys list, ReadOnlySpan<byte> name, ushort flags = 0) { Removed.Add((System.Text.Encoding.ASCII.GetString(name), flags)); return 1; }
    }

    private void Walk(Action<Rig, Visitor, EnbStationRoom, EnbClientAvatarObject> body, int room = 1, Who[]? people = null) => With((rig, client) =>
    {
        EnbInputHandlers.Keyboard = _held;
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "Vale");
        Dock(client);
        TellAll(client, 0, [], [], people ?? []);
        client.Countdown = 0;
        Run(client, rig, 1);
        if (room != 0) Enter(rig, client, room);
        client.Room.Byte1FC = client.Room.Byte1FD = false;
        body(rig, client, client.Room, client.Room.PlayerCC!.Person04!);
    });

    private static void Mouse(float x, float y) => EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(x, y);

    /// <summary>The names of the player's keys, each with what it is here, pressed and let go.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheKeysOfARoom() => Walk((_, client, room, _) =>
    {
        var names = new Names();
        const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        typeof(EnbStationRoom).GetMethod("AddKeys", hidden)!.Invoke(room, [names]);
        typeof(EnbStationRoom).GetMethod("RemoveKeys", hidden)!.Invoke(room, [names]);
        Assert.Equal([("Move Forward Toggle", 0x1D, (ushort)0), ("First Person", 0x1B, (ushort)0), ("Avatar Run", 0x1C, (ushort)0), ("Move Backward", 0x1F, (ushort)0), ("Move Backward", 0x20, (ushort)0x1000), ("Move Forward", 0x21, (ushort)0),
            ("Move Forward", 0x22, (ushort)0x1000), ("Tilt Down", 0x27, (ushort)0), ("Tilt Down", 0x28, (ushort)0x1000), ("Tilt Up", 0x29, (ushort)0), ("Tilt Up", 0x2A, (ushort)0x1000), ("Turn Left", 0x23, (ushort)0), ("Turn Left", 0x24, (ushort)0x1000),
            ("Turn Right", 0x25, (ushort)0), ("Turn Right", 0x26, (ushort)0x1000), ("Restore Camera", 0x1E, (ushort)0)], names.Added);
        Assert.Equal(names.Added.Select(x => (x.Name, x.Flags)), names.Removed);
        _ = client;
    });

    /// <summary>What the person is told: bit 1 forward, 2 back, 4 and 8 a turn, 0x10 and 0x20 down and up, 0x40 and 0x80 aside.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ByTheKeys() => Walk((_, client, room, person) =>
    {
        person.F2F5 = 1;
        Mouse(0.5f, 0.5f);
        int Steer() { room.Steer(); return person.F2F8; }
        void None() => room.Key214 = room.Key215 = room.Key216 = room.Key217 = room.Key218 = room.Key219 = room.Key21A = room.Byte1B3 = false;
        Assert.Equal(0, Steer());
        room.Key214 = true;
        Assert.Equal(1, Steer());
        room.Key214 = false;
        room.Byte1B3 = true;                // he goes on by himself
        Assert.Equal(1, Steer());
        room.Key215 = true;
        Assert.Equal(2, Steer());
        None();
        room.Key217 = true;
        Assert.Equal((8, 1f), (Steer(), person.F2FC));
        room.Key216 = true;                 // the right one goes before
        Assert.Equal(8, Steer());
        room.Key217 = false;
        Assert.Equal((4, 1f), (Steer(), person.F2FC));
        _held.Down.Add(0x11);               // with Ctrl round him
        Assert.Equal(0x40, Steer());
        (room.Key216, room.Key217) = (false, true);
        Assert.Equal(0x80, Steer());
        None();
        Mouse(0.995f, 0.5f);
        Assert.Equal(0x80, Steer());
        Mouse(0.005f, 0.5f);
        Assert.Equal(0x40, Steer());
        Mouse(0.5f, 0.995f);
        Assert.Equal(0x20, Steer() & 0x3F);
        Mouse(0.5f, 0.005f);
        Assert.Equal(0x10, Steer() & 0x3F);
        _held.Down.Clear();
        Mouse(0.995f, 0.995f);
        Assert.Equal(0, Steer());
        room.Key218 = true;
        Assert.Equal((0x10, 1f), (Steer(), person.F300));
        (room.Key218, room.Key219) = (false, true);
        Assert.Equal((0x20, 1f), (Steer(), person.F300));

        // Something else has him.
        (room.Key214, room.Byte1FD) = (true, true);
        ((EnbInterfaceMouse)client.Mouse!).SetPicture00515120(0x12);
        Assert.Equal(0, Steer());
        Assert.Equal((false, false, 2), (room.Key214, room.Key219, ((EnbInterfaceMouse)client.Mouse!).Picture0C));
        room.Byte1FD = false;
        ((EnbInterfaceMouse)client.Mouse!).SetPicture00515120(0x17);
        room.Byte1FE = true;
        Steer();
        Assert.Equal(0x17, ((EnbInterfaceMouse)client.Mouse!).Picture0C);       // a picture of another window stays
        room.Byte1FE = false;
        Assert.Equal(client.Options!.GetBoolean("Starbase_Default_Run"u8), person.F2F4 != 0);
        client.Options.FindBoolean("Starbase_Default_Run"u8)->Value ^= 1;
        byte before = person.F2F4;
        Steer();
        Assert.NotEqual(before, person.F2F4);
    });

    /// <summary>With the right button down the mouse leads him, and its picture says where to.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ByTheMouse() => Walk((_, client, room, person) =>
    {
        person.F2F5 = 1;
        (int, float, float, int) Steer(float x, float y)
        {
            Mouse(x, y);
            room.Key21A = true;
            room.Steer();
            return (person.F2F8, person.F2FC, person.F300, ((EnbInterfaceMouse)client.Mouse!).Picture0C);
        }

        _held.Down.Add(2);
        Assert.Equal((1 | 4 | 0x10, 0.5f - 0.45f, 0.5f - 0.25f, 0x12), Steer(0.45f, 0.25f));
        Assert.Equal((1 | 8 | 0x20, 0.7f - 0.5f, 0.75f - 0.5f, 0x15), Steer(0.7f, 0.75f));
        Assert.Equal((1 | 8 | 0x10, 0.7f - 0.5f, 0.5f - 0.25f, 0x13), Steer(0.7f, 0.25f));
        Assert.Equal((1 | 4 | 0x10, 0.5f - 0.3f, 0.5f - 0.25f, 0x11), Steer(0.3f, 0.25f));
        Assert.Equal((1 | 4 | 0x20, 0.5f - 0.3f, 0.75f - 0.5f, 0xF), Steer(0.3f, 0.75f));
        Assert.Equal((4 | 0x20, 0.5f - 0.1f, 0.75f - 0.5f, 0xF), Steer(0.1f, 0.75f));      // at the edge he only turns
        Assert.Equal((8 | 0x20, 0.9f - 0.5f, 0.75f - 0.5f, 0x15), Steer(0.9f, 0.75f));
        _held.Down.Add(0x11);
        Assert.Equal(0x40 | 0x20, Steer(0.3f, 0.75f).Item1);
        Assert.Equal(0x80 | 0x20, Steer(0.7f, 0.75f).Item1);
        _held.Down.Clear();
        room.Steer();
        Assert.False(room.Key21A);          // the button is up again
    });

    /// <summary>00787F40 by itself: a step in the open stays as it is; one into a wall is turned back out of it, and no step is asked twice.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OneStep() => Walk((_, _, room, person) =>
    {
        var model = room.Mesh84.Model1C!;
        float[] at = person.F330;
        var start = new Vector3(at[3], at[7], at[11]);
        int open = 0, walls = 0;
        foreach (float length in new[] { 0.01f, 60f })
            for (int i = 0; i < 16; i++)
            {
                var d = new Vector3(MathF.Cos(i * MathF.PI / 8f), MathF.Sin(i * MathF.PI / 8f), 0f);
                var step = d * length;
                (person.F360, person.F364, person.F368) = (step.X, step.Y, step.Z);
                (at[3], at[7], at[11]) = (start.X + step.X, start.Y + step.Y, start.Z);
                person.SetPosition(start);
                bool hit = person.CollideStep(model);
                var now = new Vector3(at[3], at[7], at[11]);
                var made = new Vector3(person.F360, person.F364, person.F368);
                Assert.True((now - (start + made)).Length() < 0.001f, $"{i} {now} {start} {made}");
                if (hit)
                {
                    walls++;
                    Assert.True(Vector3.Dot(made, d) < length, $"{i} {made}");
                }
                else
                {
                    open++;
                    Assert.Equal(step, made);
                }
            }

        Assert.True(open > 0 && walls > 0, $"{open} {walls}");
        (person.F360, person.F364, person.F368) = (0f, 0f, 0f);
        Assert.False(person.CollideStep(model) || person.CollideStep(null));
    });

    // Walls that are in the way so many times, and turn nothing.
    private sealed class Walls(int count) : EnbRenderObjClass
    {
        public int Asked;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
        public override bool CastOBBox(ref EnbOBBoxCollisionTest test) => ++Asked <= count;
    }

    /// <summary>0063BC30: nine tries at the most; with the tenth he is put back, whether it finds something or not.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TenTries() => Walk((_, _, room, person) =>
    {
        var keep = typeof(EnbStationRoom).GetMethod("KeepInRoom", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var model = room.Mesh84.Model1C;
        float[] at = person.F330;
        var start = At(person.GetPlaceBefore());
        try
        {
            foreach (var (count, asked, back) in new[] { (0, 1, false), (8, 9, false), (9, 10, true), (20, 10, true) })
            {
                var walls = new Walls(count);
                room.Mesh84.Model1C = walls;
                (person.F360, person.F364, person.F368) = (0.5f, 0f, 0f);
                (at[3], at[7], at[11]) = (start.X + 0.5f, start.Y, start.Z);
                var placed = start + new Vector3(100f, 50f, 0f);
                typeof(EnbStationRoom).GetProperty("Placed1EC")!.SetValue(room, placed);
                keep.Invoke(room, [person]);
                Assert.Equal((count, asked), (count, walls.Asked));
                Assert.Equal((count, back ? placed : start + new Vector3(0.5f, 0f, 0f)), (count, new Vector3(at[3], at[7], at[11])));
                Assert.Equal((count, back ? placed : start), (count, room.Placed1EC));
            }
        }
        finally { room.Mesh84.Model1C = model; }
    });

    private static Vector3 At(in EnbMatrix3D m) => new(m.M14, m.M24, m.M34);

    /// <summary>He walks on and on, in every direction: the walls hold him, and the camera is behind him.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheWallsHoldHim() => Walk((rig, client, room, person) =>
    {
        Mouse(0.5f, 0.5f);
        var model = room.Mesh84.Model1C!;
        var box = new EnbAABoxClass();
        model.GetObjectBox(ref box);
        int hits = 0;
        float far = 0f;
        var from = room.Placed1EC;
        for (int i = 0; i < 1200; i++)
        {
            room.Key214 = true;
            room.Key217 = i % 150 > 130;
            Run(client, rig, 1);
            Assert.Same(person, room.PlayerCC!.Person04);
            var at = new Vector3(person.F330[3], person.F330[7], person.F330[11]);
            Assert.True(MathF.Abs(at.X - box.Center.X) <= box.Extent.X && MathF.Abs(at.Y - box.Center.Y) <= box.Extent.Y, $"{i} {at} {box.Center} {box.Extent}");
            var step = new Vector2(person.F360, person.F364);
            // Along a wall the step is not where he looks to.
            if (step.Length() > 0.001f && MathF.Abs(step.X * person.F330[4] - step.Y * person.F330[0]) > 0.01f * step.Length()) hits++;
            far = MathF.Max(far, (at - from).Length());
        }

        Assert.True(hits > 20 && far > 5f, $"{hits} {far}");
        Assert.True((room.Placed1EC - from).Length() > 1f);
    });

    /// <summary>0063B310.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheCameraGoesWithHim() => Walk((_, client, room, person) =>
    {
        var view = client.View;
        EnbMatrix3D Expected()
        {
            var was = view.Rest84;
            view.PutCamera(person.GetCameraPlace());
            var now = view.Rest84;
            view.Rest84 = was;
            return now;
        }

        room.Byte1B1 = false;
        person.F330[3] += 1f;
        var expected = Expected();
        room.FollowPlayer();
        Assert.Equal(expected.M14, view.Rest84.M14);
        // It stays while he speaks to somebody, stands at a terminal, or a window has the room.
        foreach (int which in Enumerable.Range(0, 6))
        {
            var before = view.Rest84;
            person.F330[3] += 1f;
            (room.SpeakerC4, room.ChosenC0, room.Byte21B, room.Byte200, room.Byte1B2, room.Byte1FD) = (which == 0 ? 0 : -1, which == 1 ? 0 : -1, which == 2, which == 3, which == 4, which == 5);
            room.FollowPlayer();
            Assert.Equal((which, before.M14), (which, view.Rest84.M14));
        }

        (room.SpeakerC4, room.ChosenC0, room.Byte1FD) = (-1, -1, false);
        // On its way to him.
        room.Byte1B1 = true;
        view.SecondsE4 = 0.5f;
        var goal = view.GoalB4;
        person.F330[3] += 1f;
        room.FollowPlayer();
        Assert.True(room.Byte1B1);
        Assert.Equal(1f, view.SecondsE4);
        Assert.NotEqual(goal.M14, view.GoalB4.M14);         // and its goal goes with him
        view.SecondsE4 = 0f;
        room.FollowPlayer();
        Assert.False(room.Byte1B1);
    });

    /// <summary>The player, one who belongs to the room and another player: all of them move with the frames.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AllOfThemMove() => Walk((rig, client, room, person) =>
    {
        EnbSClientSequenceTests.Meet(client, 77, "Loric", "Vale");
        Packet(client, 0x9E, new EnbPacketTestFrame().Int(77).Float(0f, 1f, 2f, 0f).Int(0, 1));
        var others = room.People13C.Where(x => x?.Person04 is not null).Select(x => x!.Person04!).Append(room.FindOther(77)!.Person04!).Append(person).ToArray();
        Assert.True(others.Length > 2);
        var before = others.Select(x => x.FE4).ToArray();
        Run(client, rig, 3);
        for (int i = 0; i < others.Length; i++) Assert.NotEqual((i, before[i]), (i, others[i].FE4));
    }, 1, [.. Enumerable.Range(0, 14).Select(i => new Who(1, i, 8, 0, "somebody", "A", "B"))]);

    /// <summary>Who has docked: "camera_3rd" until the ship is in; then he stands in the hangar in a beam, and the camera goes to him.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HeArrives() => Walk((rig, client, room, _) =>
    {
        room.Byte200 = true;
        room.Mesh84.QueueAnimation(0, 0, "tsd01a.tsd01a-in", 0, 0, 0, 0, -1);      // 006415B0 (20g)
        room.Mesh84.Step();
        for (int i = 0; i < 2000 && room.Byte200; i++)
        {
            rig.Pass(33);
            room.Mesh84.Step();
            room.StepArrival();
        }

        var person = room.PlayerCC!.Person04!;
        Assert.Equal((false, true, true, 2, 0x40), (room.Byte200, room.Byte1FC, room.Byte1B1, person.F380, room.DoingD0));
        Assert.Same(client.View.Scene70, person.PeekScene());
        var spawns = Enumerable.Range(0, 0x12).Select(i => (room.ExtraBC ?? room.Mesh84.Model1C!).GetBoneTransform($"Spawn{i:00}")).Select(m => (m.M14, m.M24)).ToArray();
        Assert.Contains((person.F330[3], person.F330[7]), spawns);
        Assert.Equal(1f, client.View.SecondsE4);
        room.StepArrival();
        Assert.True(room.Byte1FC);
        client.View.SecondsE4 = 0f;
        room.StepArrival();
        Assert.False(room.Byte1FC);         // nothing was chosen: no window

        // He leaves.
        room.Byte201 = true;
        person.EndBeam();
        person.SetBodyHidden(true);
        room.StepArrival();
        Assert.False(room.Byte201);
        Assert.Null(person.PeekScene());
        Assert.False(person.IsBodyHidden());
        Assert.True(room.PlayerCC.Name0C!.IsHidden());
    }, 0);
}
