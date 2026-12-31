using System.Numerics;
using System.Text;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using static EnbNext.Net7.Tests.EnbStationRoomTests;
using static EnbNext.Net7.Tests.EnbStationTestWorld;

namespace EnbNext.Net7.Tests;

/// <summary>The keys, the terminals, the talks, the way out, and what the mouse says in a room of a station.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStationClickTests : IDisposable
{
    private readonly EnbSClientSequenceTests _around = new();

    public void Dispose()
    {
        EnbSoundDelayedRelease.StartOver();
        _around.Dispose();
    }

    private static readonly Who[] s_people = [.. Enumerable.Range(0, 14).Select(i => new Who(1, i, i == 1 ? 7 : 8, 0, "Barkeeper", "Moe", "Tender"))];

    // The main deck of a Terran station with somebody on every place, a booth of the black market, and a terminal for jobs wherever there can be one.
    private static void OnDeck(Action<Rig, Visitor, EnbStationRoom, EnbClientAvatarObject> body, int room = 1) => With((rig, client) =>
    {
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "Vale");
        var ship = EnbClientGameObject.Create(client, 1, 9);
        client.AddGameObject(ship);
        ship.SetRenderObj(rig.Assets.CreateRenderObj("jbar06")!, ship.BaseId, 1f);
        Dock(client);
        TellAll(client, 0, [], [.. Enumerable.Range(0, 4).Select(i => (1, i, 3)), (0, 0, 3), (0, 1, 3)], s_people);
        client.Countdown = 0;
        Run(client, rig, 1);
        if (room != 0) Enter(rig, client, room);
        EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(0.5f, 0.5f);
        var here = client.Room;
        here.Byte1FC = here.Byte1FD = false;
        client.Places.Clear();
        client.Changes.Clear();
        body(rig, client, here, here.PlayerCC!.Person04!);
    });

    private static Vector3 At(in EnbMatrix3D m) => new(m.M14, m.M24, m.M34);
    private static void Near(Vector3 expected, Vector3 actual, float by = 0.001f) => Assert.True((expected - actual).Length() < by, $"{expected} {actual}");

    private static void Put(EnbStationRoom room, Vector3 at)
    {
        var place = EnbMatrix3D.Identity;
        (place.M14, place.M24, place.M34) = (at.X, at.Y, at.Z);
        room.PutPlayer(in place);
        room.PlayerCC!.Person04!.F330[11] = at.Z;         // not where the floor has him
        room.PlayerCC.Person04.SetPosition(at);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheKeys() => OnDeck((_, client, room, person) =>
    {
        (int On, int Off, Func<bool> Is)[] keys = [(0x1F, 0x20, () => room.Key215), (0x21, 0x22, () => room.Key214), (0x23, 0x24, () => room.Key216), (0x25, 0x26, () => room.Key217), (0x27, 0x28, () => room.Key219), (0x29, 0x2A, () => room.Key218), (0x2B, 0x2C, () => room.Key21A)];
        foreach (var (on, off, key) in keys)
        {
            Assert.False(key());
            Assert.True(room.OnAction(on) && key());
            Assert.Single(keys, x => x.Is());
            Assert.True(room.OnAction(off) && !key());
        }

        Assert.False(room.OnAction(0x2D));      // the floor
        // On by himself, and off.
        Assert.True(room.OnAction(0x1D) && room.Byte1B3 && (person.F2F8 & 1) != 0);
        Assert.True(room.OnAction(0x1D) && !room.Byte1B3 && (person.F2F8 & 3) == 0);
        (person.F310, person.F30C) = (1f, 2f);
        room.OnAction(0x1E);
        Assert.Equal((0f, 0f), (person.F310, person.F30C));
        bool runs = client.Options!.GetBoolean("Starbase_Default_Run"u8);
        room.OnAction(0x1C);
        Assert.Equal(!runs, client.Options.GetBoolean("Starbase_Default_Run"u8));
        // The first person and the third; not while the camera is on its way.
        byte third = person.F2F5;
        room.Byte1B1 = true;
        room.OnAction(0x1B);
        Assert.Equal(third, person.F2F5);
        room.Byte1B1 = false;
        room.OnAction(0x1B);
        Assert.Equal((third ^ 1, third == 0), (person.F2F5, client.Options.GetBoolean("Starbase_Third_Person_Mode"u8)));
        Assert.Equal(At(person.GetCameraPlace()), At(room.Camera1BC));

        foreach (int which in Enumerable.Range(0, 6))
        {
            (room.Byte1FC, room.Byte1FD, room.Byte1FE, room.Byte1FF, room.Byte200, room.Byte201) = (which == 0, which == 1, which == 2, which == 3, which == 4, which == 5);
            Assert.False(room.OnAction(0x1F));
            Assert.False(room.Key215);
        }

        (room.Byte1FC, room.Byte201) = (false, false);
    });

    /// <summary>Not in retail (the Modern UI): the camera stays where it is, he turns and the window opens all the same; without it the camera goes to the terminal.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, true)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(0, false)]
    public void ATerminalWithTheCameraWhereItIs(int number, bool stays) => OnDeck((rig, client, room, person) =>
    {
        client.View.KeepRoom(stays);
        int slot = Array.FindIndex(room.TerminalsF8, x => x is not null);
        for (int i = 0; i < 200 && client.View.SecondsE4 != 0f; i++) Run(client, rig, 1);
        room.Byte1FC = room.Byte1FD = false;
        var rest = client.View.Rest84;
        Assert.True(room.OnAction(EnbStationRoom.ActionTerminals + slot));
        Assert.Equal((slot, true, 1), (room.ChosenC0, room.Byte1FC, person.Way318.Count));
        Assert.Equal((stays ? 0f : 1f, stays), (client.View.SecondsE4, rest.Equals(client.View.GoalB4)));
        for (int i = 0; i < 400 && client.View.Window64 is not { Open7C: true }; i++) Run(client, rig, 1);
        Assert.Same(client.View.Jobs194, client.View.Window64);
        Assert.Equal(stays, rest.Equals(client.View.Rest84));
    }, number);

    private sealed class InputState : IDisposable
    {
        private readonly EnbInputState? _before = EnbInputHandlers.State;
        public void Dispose() => EnbInputHandlers.State = _before!;
    }

    /// <summary>The same by the mouse, through the station: he stands before a terminal and presses it where it is on the screen.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true)]
    [InlineData(false)]
    public void AClickOnATerminal(bool stays) => OnDeck((rig, client, room, person) =>
    {
        using var state = new InputState();
        var view = client.View;
        view.KeepRoom(stays);
        for (int i = 0; i < 200 && view.SecondsE4 != 0f; i++) Run(client, rig, 1);
        room.Byte1FC = room.Byte1FD = false;
        int slot = Array.FindIndex(room.TerminalsF8, x => x is not null);
        var terminal = room.TerminalsF8[slot]!;
        Assert.Same(room.Terminals108[slot], terminal.Object30);
        var to = At(terminal.Object30!.Transform);
        (float X, float Y)? spot = null;
        for (int turn = 0; turn < 16 && spot is null; turn++)
        {
            var d = new Vector3(MathF.Cos(turn * MathF.PI / 8), MathF.Sin(turn * MathF.PI / 8), 0f);
            var from = to - d * 8f;
            var place = EnbMatrix3D.Identity;
            (place.M11, place.M21, place.M12, place.M22, place.M14, place.M24, place.M34) = (d.X, d.Y, -d.Y, d.X, from.X, from.Y, 0f);
            room.PutPlayer(in place);
            Run(client, rig, 2);
            (float X, float Y)[] on = [.. from i in Enumerable.Range(0, 1600) select (X: i % 40 / 40f, Y: i / 40 / 40f) into p where terminal.HitTest(p.X, p.Y) select p];
            if (on.Length != 0) spot = on[on.Length / 2];
        }

        Assert.NotNull(spot);
        EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(spot.Value.X, spot.Value.Y);
        EnbInputHandlers.State = new();
        void Turns(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var none = EnbGadget.RunInput(view.Gadgets2C!);
                view.Dispatcher04.Dispatch(ref none);
                Run(client, rig, 1);
            }
        }

        Turns(3);
        Assert.True(terminal.IsEnabled());
        var camera = view.Rest84;
        Assert.False(camera.Equals(view.GoalB4));          // where it would go if nobody held it
        foreach (ushort flags in new ushort[] { 0, 0x1000 })
        {
            var e = new EnbInputEvent { Key = 1, Flags = flags, X = spot.Value.X, Y = spot.Value.Y };
            EnbInputHandlers.PutEvent(ref e);
            var got = EnbGadget.RunInput(view.Gadgets2C!);
            view.Dispatcher04.Dispatch(ref got);
        }

        Assert.Equal((slot, true), (room.ChosenC0, room.Byte1FC));
        Assert.Equal((stays ? 0f : 1f, stays), (view.SecondsE4, camera.Equals(view.GoalB4)));
        for (int i = 0; i < 400 && view.Window64 is not { Open7C: true }; i++) Run(client, rig, 1);
        Assert.Same(view.Jobs194, view.Window64);
        Assert.Equal(stays, camera.Equals(view.Rest84));
    });

    /// <summary>A terminal: he turns to it, the camera goes there, its window opens; and when that is closed he is free again.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ATerminal() => OnDeck((rig, client, room, person) =>
    {
        int slot = Array.FindIndex(room.TerminalsF8, x => x is not null);
        var terminal = room.Terminals108[slot]!;
        room.Key214 = true;
        Assert.True(room.OnAction(EnbStationRoom.ActionTerminals + slot));
        Assert.Equal((slot, -1, -1, true), (room.ChosenC0, room.SpeakerC4, room.FieldC8, room.Byte1FC));
        Assert.Equal((1, 0x10 | person.F2F4), (client.Places[^1].Room, client.Places[^1].Doing));
        Assert.Equal(1f, client.View.SecondsE4);
        Assert.Equal(1, person.Way318.Count);
        var goal = new ReadOnlySpan<float>(person.Way318.First->Value.At, 12).ToArray();
        var d = Vector3.Normalize(At(terminal.Transform) - At(person.Transform));
        Near(d, new Vector3(goal[0], goal[4], goal[8]));
        Near(At(person.Transform), new Vector3(goal[3], goal[7], goal[11]));
        Near(new Vector3(person.Transform.M13, person.Transform.M23, person.Transform.M33), new Vector3(goal[2], goal[6], goal[10]));
        Near(Vector3.Cross(new Vector3(goal[2], goal[6], goal[10]), d), new Vector3(goal[1], goal[5], goal[9]));
        Assert.False(room.OnAction(0x1F));

        for (int i = 0; i < 400 && client.View.Window64 is not { Open7C: true }; i++) Run(client, rig, 1);
        Assert.Same(client.View.Jobs194, client.View.Window64);
        Assert.True(room.Byte1FD);                  // the window has the room
        client.View.CloseWindow();
        for (int i = 0; i < 200 && room.Byte1FD; i++) Run(client, rig, 1);
        Assert.Equal((false, -1, -1), (room.Byte1FD, room.ChosenC0, room.SpeakerC4));
        for (int i = 0; i < 200 && room.Byte1FC; i++) Run(client, rig, 1);
        Run(client, rig, 2);
        Assert.Equal(0, room.DoingD0);
        Assert.True(room.OnAction(0x1F));

        // The pages of the browser are open already: only a line in the chat.
        TellAll(client, 0, [], [.. Enumerable.Range(0, 4).Select(i => (1, i, 4))], s_people);
        room.OnAction(0x20);
        client.Places.Clear();
    });

    /// <summary>Somebody: both turn to each other, the camera stands beside them.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ATalk() => OnDeck((rig, client, room, person) =>
    {
        int slot = Array.FindIndex(room.People13C, x => x?.Person04 is not null);
        var other = room.People13C[slot]!.Person04!;
        Put(room, At(other.Transform) + new Vector3(8f, 3f, 0f));
        client.Places.Clear();
        // He turns, something is chosen still, and the mouse says something: all that is over.
        (room.ChosenC0, room.FieldC8) = (3, 78);
        person.TurnLeft(0.5f);
        Assert.NotEqual(0, person.F2F8);
        client.View.ShowMouseText("A door\0"u8);
        Assert.True(room.OnAction(EnbStationRoom.ActionPeople + slot));
        Assert.True(person.F2F8 == 0 && client.View.MouseText1B8!.IsHidden(), person.F2F8.ToString());
        Assert.Equal((-1, slot, -1, true), (room.ChosenC0, room.SpeakerC4, room.FieldC8, room.Byte1FC));
        Assert.Equal(0x20 | person.F2F4, client.Places[^1].Doing);
        Near(At(person.GetTalkCamera(other)), At(client.View.GoalB4), 0.01f);
        var mine = new ReadOnlySpan<float>(person.Way318.First->Value.At, 12).ToArray();
        var his = new ReadOnlySpan<float>(other.Way318.First->Value.At, 12).ToArray();
        var d = Vector3.Normalize(At(person.Transform) - At(other.Transform));
        Near(d, new Vector3(his[0], his[4], his[8]));
        Near(-d, new Vector3(mine[0], mine[4], mine[8]));
        Near(new Vector3(his[1], his[5], his[9]), -new Vector3(mine[1], mine[5], mine[9]));
        Near(At(person.Transform), new Vector3(mine[3], mine[7], mine[11]));
        Near(At(other.Transform), new Vector3(his[3], his[7], his[11]));

        for (int i = 0; i < 400 && client.View.Talk190 is null; i++) Run(client, rig, 1);
        Assert.NotNull(client.View.Talk190);        // it is seen with the first word of the server
        Assert.True(room.Byte1FD);
        // What he says he says himself: a line without a sound that is there.
        client.Room.Say("Hello\0"u8);
        client.View.CloseWindow();
        for (int i = 0; i < 200 && room.Byte1FD; i++) Run(client, rig, 1);
        Assert.Equal(-1, room.SpeakerC4);
    });

    /// <summary>00787450 by its geometry.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheCameraOfATalk() => OnDeck((_, _, room, person) =>
    {
        var other = room.People13C.First(x => x?.Person04 is not null)!.Person04!;
        Put(room, At(other.Transform) + new Vector3(8f, 3f, 0f));
        person = room.PlayerCC!.Person04!;
        var camera = person.GetTalkCamera(other);
        Vector3 a = At(person.F2BC!.GetBoneTransform("skel_reference")), b = At(other.F2BC!.GetBoneTransform("skel_reference")), middle = (a + b) / 2f;
        var u = Vector3.Normalize(middle - a);
        var at = a - new Vector3(-u.Y, u.X, 0f) * 3.5f - u * 3.5f + new Vector3(0f, 0f, 8.5f);
        Near(at, At(camera), 0.01f);
        Near(Vector3.Normalize(middle + new Vector3(0f, 0f, 7f) - at), new Vector3(camera.M11, camera.M21, camera.M31), 0.01f);
        Assert.True(MathF.Abs(camera.M32) < 0.001f && camera.M33 > 0f);
        Assert.True(camera.IsBasisOrthonormal());
    });

    /// <summary>The booth of the black market opens and closes; nobody is in it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheBlackMarket() => OnDeck((_, client, room, _) =>
    {
        int slot = Array.FindIndex(room.People13C, x => x is { Person04: null, Ambient08: null });
        Assert.True(slot >= 0);
        room.OnAction(EnbStationRoom.ActionPeople + slot);
        Assert.True(room.Byte1B0);
        Assert.False(client.View.AnimationIsOver(0));
        Assert.False(room.Byte1FC);         // the camera stays
        room.Leave();
        room.Return();
        Assert.False(room.Byte1B0);
        Assert.Equal((-1, false, true, true), (room.SpeakerC4, room.Byte1FD, room.Byte1FC, room.Byte1B1));
        Assert.All(room.TerminalsF8, x => Assert.True(x is null || x.IsEnabled()));
        // What the others see him do; nothing is not told while a window is open.
        client.Places.Clear();
        room.SetDoing(8);
        Assert.Equal(8, room.DoingD0);
        room.SetDoing(0);
        Assert.Equal((0, 2), (room.DoingD0, client.Places.Count));

        // 00638DC0: a room that was not left does not come back. A window that is open while the hangar lets the ship in (006415B0 clears +0x1FD) goes like that.
        (room.ChosenC0, room.Byte1FC, room.Byte1B1) = (0, false, false);
        room.Return();
        Assert.Equal((0, false, false, 2), (room.ChosenC0, room.Byte1FC, room.Byte1B1, client.Places.Count));
        room.ChosenC0 = -1;
    });

    /// <summary>He leaves: the ship lifts off, he goes in a beam, the station is over.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HeLeaves() => OnDeck((rig, client, room, _) =>
    {
        Enter(rig, client, 0);
        room = client.Room;
        room.Byte1FC = room.Byte1FD = false;
        var person = room.PlayerCC!.Person04!;
        client.Places.Clear();
        client.Changes.Clear();
        client.View.Walk1EC = (true, true, true, true, true);
        Assert.True(room.OnAction(EnbStationRoom.ActionShip));
        Assert.Equal((true, true, true, true), (room.Byte21C, room.Byte1FC, room.Byte201, room.Byte1B2));
        Assert.Equal((3, 6f), (person.F380, client.View.SecondsE4));
        Assert.Equal([(-1, 0)], client.Changes);
        Assert.Equal(4 | person.F2F4, Assert.Single(client.Places).Doing);
        Assert.Equal(default, client.View.Walk1EC);
        Assert.False(room.OnAction(EnbStationRoom.ActionShip));
        for (int i = 0; i < 3000 && room.Byte201; i++) Run(client, rig, 1);
        Assert.False(room.Byte201);
        Assert.Single(client.Places);       // on his way out nobody hears where he is
    });

    /// <summary>The ship leaves by the movement of the hangar alone: it goes all the way and turns round, whoever's station it is. (With the way in still in the pose it went half as far and turned half round.)</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0, 0, true)]
    [InlineData(1, 0, true)]
    [InlineData(2, 0, true)]
    [InlineData(2, 0x40, false)] // PSD01A2: its movement has no turn. Orsini Mining Platform is not this one but 0, 0
    public void TheShipFliesOut(int whose, int flags, bool turns) => With((rig, client) =>
    {
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "Vale");
        var ship = EnbClientGameObject.Create(client, 1, 9);
        client.AddGameObject(ship);
        ship.SetRenderObj(rig.Assets.CreateRenderObj("jbar06")!, ship.BaseId, 1f);
        Dock(client);
        TellAll(client, whose, [flags], [], []);
        client.Countdown = 0;
        Run(client, rig, 700);      // it has come in
        var room = client.Room;
        Assert.Same(ship.RenderObject, room.Ship184);
        Assert.True(room.OnAction(EnbStationRoom.ActionShip));
        string model = room.Mesh84.Model1C!.GetName()!;
        var alone = rig.Assets.CreateRenderObj(model)!;
        var way = rig.Assets.GetHAnim($"{model}.{model}-out")!;
        for (int i = 0; i < 300; i++)
        {
            Run(client, rig, 1);
            alone.SetAnimation(way, room.Mesh84.HAnimCombo2C!.Entries[0]!.Frame, 0);
            Near(At(alone.GetBoneTransform("ship")), At(room.Mesh84.Model1C.GetBoneTransform("ship")), 0.01f);
        }

        Assert.True(room.Byte201);
        Assert.Equal(turns, room.Ship184!.Transform.M11 < -0.9f);
        way.ReleaseRef();
        alone.ReleaseRef();
    });

    /// <summary>A hangar whose files have no movement for the way out (TSD07A2 of the installed game) does not hold him.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AHangarWithoutThatMovementLetsHimGo() => With((rig, client) =>
    {
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "Vale");
        Dock(client);
        TellAll(client, 3, [0x40], [], []);
        client.Countdown = 0;
        Run(client, rig, 700);
        var room = client.Room;
        Assert.True(room.OnAction(EnbStationRoom.ActionShip) && room.Byte201);
        Run(client, rig, 2);
        Assert.False(room.Byte201);
        rig.Said.Clear();       // the movement that is missing is reported
    });

    /// <summary>What is under the mouse and near can be pressed, and the mouse says what it is.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatTheMouseSays() => OnDeck((_, client, room, _) =>
    {
        var view = client.View;
        string? Said() => view.MouseText1B8!.IsHidden() ? null : Text(view.MouseText1B8).Trim();
        int Picture() => ((EnbInterfaceMouse)client.Mouse!).Picture0C;
        void Look(EnbGadget? gadget, Vector3 from)
        {
            foreach (var x in room.TerminalsF8.Concat(room.Doors118).Concat(room.People13C.Select(x => x?.Gadget14)).Append(room.Ship180))
                if (x is not null) x.Flags2C &= ~0x14u;
            if (gadget is not null) gadget.Flags2C |= 0x14;
            Put(room, from);
            room.StepNearnessNow();
        }

        int slot = Array.FindIndex(room.TerminalsF8, x => x is not null);
        var terminal = room.TerminalsF8[slot]!;
        var at = At(terminal.Object30!.Transform);
        Look(terminal, at + new Vector3(10f, 0f, 0f));          // 10 less 3 and 5
        Assert.Equal((true, "Jobs", 6), (terminal.IsEnabled(), Said(), Picture()));
        Look(terminal, at + new Vector3(11.5f, 0f, 0f));
        Assert.Equal((false, null), (terminal.IsEnabled(), Said()));
        Look(null, at + new Vector3(10f, 0f, 0f));
        Assert.Equal((false, null), (terminal.IsEnabled(), Said()));

        int one = Array.FindIndex(room.People13C, x => x?.Person04 is not null), booth = Array.FindIndex(room.People13C, x => x is { Person04: null });
        var gadget = room.People13C[one]!.Gadget14!;
        Look(gadget, At(room.People13C[one]!.Person04!.Transform) + new Vector3(11f, 0f, 0f));
        Assert.Equal((true, null, 5), (gadget.IsEnabled(), Said(), Picture()));
        gadget = room.People13C[booth]!.Gadget14!;
        Look(gadget, At(gadget.Object30!.Transform) + new Vector3(11f, 0f, 0f));
        Assert.Equal((true, "Black Market", 5), (gadget.IsEnabled(), Said(), Picture()));

        string[] names = ["To Player Hall", "To Lounge", "To Hangar", "To Bazaar"];
        for (int i = 0; i < 4; i++)
        {
            if (room.Doors118[i] is not { } door) continue;
            Look(door, At(door.Object30!.Transform) + new Vector3(15f, 0f, 0f));
            Assert.Equal((names[i], 7), (Said(), Picture()));
            Look(door, At(door.Object30!.Transform) + new Vector3(16.5f, 0f, 0f));
            Assert.Null(Said());
        }

        // Another player, free and busy.
        EnbSClientSequenceTests.Meet(client, 77, "Loric", "Vale");
        void Tell(int doing) => Packet(client, 0x9E, new EnbPacketTestFrame().Int(77).Float(0f, 1f, 2f, 0f).Int(doing, 1));
        Tell(0);
        var other = room.FindOther(77)!;
        Look(other.Gadget14, new Vector3(5f, 2f, 0f));
        Assert.Equal((true, "", 5), (other.Gadget14!.IsEnabled(), Said(), Picture()));
        other.Doing18 = 8;
        Look(other.Gadget14, new Vector3(5f, 2f, 0f));
        Assert.Equal((false, "Busy"), (other.Gadget14.IsEnabled(), Said()));

        // With the right button nothing is asked; while something else moves him nothing can be pressed.
        other.Doing18 = 0;
        Look(other.Gadget14, new Vector3(5f, 2f, 0f));
        room.Key21A = true;
        other.Gadget14.Flags2C &= ~0x14u;
        room.StepNearnessNow();
        Assert.True(other.Gadget14.IsEnabled());
        room.Byte1FC = true;
        room.StepNearnessNow();
        Assert.False(other.Gadget14.IsEnabled());
    });

    /// <summary>The ship in the hangar.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheMouseOnTheShip() => OnDeck((rig, client, room, _) =>
    {
        Enter(rig, client, 0);
        room = client.Room;
        room.Byte1FC = room.Byte1FD = false;
        var ship = room.Ship180!;
        ship.Flags2C |= 0x14;
        Put(room, At(ship.Object30!.Transform) + new Vector3(105f, 0f, 0f));
        room.StepNearnessNow();
        Assert.True(ship.IsEnabled());
        Assert.Equal("Exit Starbase", Text(client.View.MouseText1B8));
        ship.Flags2C |= 0x14;
        Put(room, At(ship.Object30!.Transform) + new Vector3(107f, 0f, 0f));
        room.StepNearnessNow();
        Assert.False(ship.IsEnabled());
        Assert.True(client.View.MouseText1B8!.IsHidden());        // it went with the mouse
    });

    /// <summary>A door opens for him, stays open while somebody else is there, and closes; one movement after the other.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ADoorOpens() => OnDeck((rig, client, room, _) =>
    {
        int which = Array.FindIndex(room.Doors118, x => x is not null);
        var at = At(room.Doors118[which]!.Object30!.Transform);
        Put(room, at + new Vector3(17f, 0f, 0f));
        room.StepSpeakersNow();
        Assert.False(room.Doors138[which]);
        Put(room, at + new Vector3(15f, 0f, 0f));
        room.StepSpeakersNow();
        Assert.True(room.Doors138[which]);
        Assert.False(client.View.AnimationIsOver(which + 2));
        Put(room, at + new Vector3(100f, 0f, 0f));
        room.StepSpeakersNow();
        Assert.True(room.Doors138[which]);          // it still opens
        for (int i = 0; i < 600 && !client.View.AnimationIsOver(which + 2); i++) Run(client, rig, 1);
        EnbSClientSequenceTests.Meet(client, 77, "Loric", "Vale");
        Packet(client, 0x9E, new EnbPacketTestFrame().Int(77).Float(0f, at.X + 12f, at.Y, at.Z).Int(0, 1));
        Put(room, at + new Vector3(100f, 0f, 0f));
        room.StepSpeakersNow();
        Assert.True(room.Doors138[which]);
        room.FindOther(77)!.Person04!.SetPosition(at + new Vector3(50f, 0f, 0f));
        room.StepSpeakersNow();
        Assert.False(room.Doors138[which]);
    });
}
