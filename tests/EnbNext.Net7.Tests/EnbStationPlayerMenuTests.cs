using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using static EnbNext.Net7.Tests.EnbStationRoomTests;
using static EnbNext.Net7.Tests.EnbStationTestWorld;

namespace EnbNext.Net7.Tests;

/// <summary>The menu over another player in a room of a station, and what it does.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStationPlayerMenuTests : IDisposable
{
    private readonly EnbSClientSequenceTests _around = new();

    public void Dispose()
    {
        EnbSoundDelayedRelease.StartOver();
        _around.Dispose();
    }

    private static void OnDeck(Action<Rig, Visitor, EnbStationRoom, EnbStationPlayerMenu> body) => With((rig, client) =>
    {
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "Vale");
        EnbSClientSequenceTests.Meet(client, 77, "Loric", "Vale");
        Dock(client);
        TellAll(client, 0, [], [], []);
        client.Countdown = 0;
        Run(client, rig, 1);
        Enter(rig, client, 1);
        EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(0.5f, 0.5f);
        var room = client.Room;
        room.Byte1FC = room.Byte1FD = false;
        Come(client, 1);
        client.Actions.Clear();
        body(rig, client, room, (EnbStationPlayerMenu)room.Signs1F8!);
    });

    private static void Come(Visitor client, int doing) => Packet(client, 0x9E, new EnbPacketTestFrame().Int(77).Float(0f, 10f, 20f, 3f).Int(doing, 1));

    private static void Ask(EnbStationRoom room) => Assert.True(room.OnAction(EnbStationRoom.ActionOthers + 77));

    private static void Choose(EnbStationRoom room, EnbStationPlayerMenu menu, int what)
    {
        Ask(room);
        Assert.True(menu.OnAction(what));
        room.Key214 = room.Key21A = room.Byte1B3 = true;
        room.Step();
        Assert.False(menu.Open7C);
        Assert.False(room.Key214 || room.Key21A || room.Byte1B3);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsLines() => OnDeck((_, client, room, menu) =>
    {
        Assert.Equal((0, false), (menu.Count, menu.Open7C));
        EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(0.25f, 0.75f);
        Ask(room);
        Assert.Equal((77, true, 4), (room.FieldC8, menu.Open7C, menu.Count));
        Assert.Equal(["Cancel", "Chat", "Trade", "Group Invite"], Enumerable.Range(0, 4).Select(i => Text(menu.GetText(i))));
        Assert.All(Enumerable.Range(0, 4), i => Assert.True(menu.GetGadget(i).IsEnabled()));
        Assert.Same(client.View.GetScene(), menu.GetText(0).PeekScene());
        var frame = menu.Window88;
        Assert.InRange(frame.GetMiddle().X, -161f, -159f);
        Assert.InRange(frame.GetMiddle().Y, -121f, -119f);

        // It is open: no second one, nothing else can be pressed.
        Assert.False(room.OnAction(EnbStationRoom.ActionOthers + 77));
        var first = menu.GetGadget(0);
        menu.Fill();
        Assert.Same(first, menu.GetGadget(0));
        menu.Close();
        Assert.Null(menu.GetText(0).PeekScene());
        Assert.False(menu.OnAction(0));

        // In a group that another one leads nobody can be asked into it.
        var group = Join(client);
        Ask(room);
        Assert.Equal((4, "Group Invite"), (menu.Count, Text(menu.GetText(3))));
        Assert.Equal([true, true, true, false], Enumerable.Range(0, 4).Select(i => menu.GetGadget(i).IsEnabled()));
        Assert.NotEqual(menu.GetText(0).Colour494, menu.GetText(3).Colour494);
        menu.Close();
        group->IsGroupLeader.Value = 1;
        Ask(room);
        Assert.True(menu.GetGadget(3).IsEnabled());
    });

    private static EnbGroupInfoAuxData* Join(EnbSClient client)
    {
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.GroupInfo);
        var group = (EnbGroupInfoAuxData*)EnbAuxDataTrees.FindObject(client.LocalPlayer.Player, &name);
        group->Object.Property.State = 1;
        var text = &((EnbGroupMemberAuxData*)group->Members.Begin[1])->Name;
        EnbRuntimeHeap.Free(text->Value);
        fixed (byte* p = "Tara\0"u8) text->Value = EnbRuntimeHeap.StrDup(p);
        Assert.True(client.IsInGroup() && !client.IsGroupLeader());
        return group;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsChosenIsDoneOnce() => OnDeck((_, client, room, menu) =>
    {
        Choose(room, menu, EnbStationPlayerMenu.Cancel);
        Assert.Empty(client.Actions);
        Choose(room, menu, EnbStationPlayerMenu.Trade);
        Assert.Equal([(0x14, 77u, 0)], client.Actions);
        client.Actions.Clear();
        client.View.Trade1A4!.Open();
        Ask0(room, menu, EnbStationPlayerMenu.Trade);
        Assert.Empty(client.Actions);
        client.View.Trade1A4.Close();
        Choose(room, menu, EnbStationPlayerMenu.Invite);
        Assert.Equal([(0xA, 77u, 0)], client.Actions);
        client.Actions.Clear();
        Choose(room, menu, EnbStationPlayerMenu.Chat);
        Assert.Empty(client.Actions);
        Assert.Equal([false], client.Tells);
        Assert.Equal("Loric", System.Text.Encoding.Latin1.GetString(((EnbChatPanel)client.ChatPanel!).Player).TrimEnd('\0'));

        // Nothing chosen: it stays.
        Ask(room);
        room.Step();
        Assert.True(menu.Open7C);
        Assert.Empty(client.Actions);
    });

    // With a window open beside it: it closes, and what was chosen is looked at all the same.
    private static void Ask0(EnbStationRoom room, EnbStationPlayerMenu menu, int what)
    {
        menu.Fill();
        menu.Open();
        room.FieldC8 = 77;
        menu.OnAction(what);
        room.Step();
        Assert.False(menu.Open7C);
    }

    /// <summary>A click anywhere else closes it as Cancel does and does nothing else, with either button; Escape closes it and nothing more, however long it is held. In retail neither does.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AClickBesideItOrEscapeClosesIt() => OnDeck((rig, client, room, menu) =>
    {
        var before = EnbInputHandlers.State;
        EnbInputHandlers.State = new();
        try
        {
            var view = client.View;
            EnbInputEvent Put(ushort key, ushort flags, float x, float y)
            {
                EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(x, y);
                var e = new EnbInputEvent { Key = key, Flags = flags, X = x, Y = y };
                EnbInputHandlers.PutEvent(ref e);
                var got = EnbGadget.RunInput(view.Gadgets2C!);
                client.HandleEvent(ref got);
                return got;
            }

            // What lies beside it: something of the room that hears a press there.
            Ask(room);
            (float X, float Y)? beside = null;
            for (int i = 0; i < 1600 && beside is null; i++)
            {
                float x = i % 40 / 40f, y = i / 40 / 40f;
                if (!menu.Back90.HitTest(x, y) && EnbSymbolChatTests.FirstUnder(view, x, y) is { } gadget && gadget.Group08 == room.Key) beside = (x, y);
            }

            Assert.NotNull(beside);
            var (atX, atY) = beside.Value;
            var chat = (EnbChatPanel)client.ChatPanel!;
            foreach (ushort button in new ushort[] { 1, 2 })
            {
                if (!menu.Open7C) Ask(room);
                Assert.Equal(0, Put(button, 0, atX, atY).Key);
                Assert.Null(EnbGadget.EventGadget);
                Assert.Equal(0, view.Gadgets2C!.UnderMouse3C.Count);
                room.Step();
                Assert.False(menu.Open7C);
                Assert.Equal(0, Put(button, 0x1000, atX, atY).Key);
                Assert.Null(EnbGadget.EventGadget);
                Assert.False(room.Key21A || room.FloorB8 is { WasPressed: true });
                Assert.Empty(client.Actions);
            }

            // On the menu: nobody closes it, and its line hears the press.
            Ask(room);
            var middle = menu.Window88.GetMiddle();
            float inX = (middle.X + 320f) / 640f, inY = (240f - middle.Y) / 480f;
            Assert.True(menu.Back90.HitTest(inX, inY));
            Assert.NotEqual(0, Put(1, 0, inX, inY).Key);
            Assert.True(menu.Open7C);
            Put(1, 0x1000, inX, inY);
            room.Step();
            if (menu.Open7C) menu.Close();
            client.Actions.Clear();

            Ask(room);
            for (int i = 0; i < 3; i++)
            {
                Assert.Equal(0, Put(0x1B, 0, atX, atY).Key);        // held: Windows repeats it
                room.Step();
                chat.Step();
                Assert.False(menu.Open7C);
                Assert.Null(chat.Page104);
            }

            Assert.Equal(0, Put(0x1B, 0x1000, atX, atY).Key);
            Assert.Empty(client.Actions);

            // The next one is no matter of the menu's, nor is the next press.
            Assert.Equal(0x1B, Put(0x1B, 0, atX, atY).Key);
            Put(0x1B, 0x1000, atX, atY);
            Assert.NotEqual(0, Put(1, 0, atX, atY).Key);       // the gadget that took it has its number there
            Assert.NotEqual(0, view.Gadgets2C!.UnderMouse3C.Count);
            Put(1, 0x1000, atX, atY);
        }
        finally { EnbInputHandlers.State = before!; }
    });

    /// <summary>The release of the click that closed it can be lost (a talk empties the queue). The next click is heard all the same, and what is under the mouse lights up.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(2)]
    public void AReleaseThatIsLostTakesNoClickWithIt(int which) => OnDeck((rig, client, room, menu) =>
    {
        var (state, keyboard) = (EnbInputHandlers.State, EnbInputHandlers.Keyboard);
        var keys = new EnbSymbolChatTests.Buttons();
        (EnbInputHandlers.State, EnbInputHandlers.Keyboard) = (new(), keys);
        try
        {
            var (view, button) = (client.View, (ushort)which);
            Ask(room);
            var (x, y) = (from i in Enumerable.Range(0, 1600) select (X: i % 40 / 40f, Y: i / 40 / 40f)).First(p => !menu.Back90.HitTest(p.X, p.Y) && EnbSymbolChatTests.FirstUnder(view, p.X, p.Y) is { } gadget && gadget.Group08 == room.Key);
            EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(x, y);
            void Queue(bool down)
            {
                keys.Down = down ? button : 0;
                var e = new EnbInputEvent { Key = button, Flags = (ushort)(down ? 0 : 0x1000), X = x, Y = y };
                EnbInputHandlers.PutEvent(ref e);
            }
            int Heard() => EnbGadget.RunInput(view.Gadgets2C!).Key;
            void Closes()
            {
                if (!menu.Open7C) Ask(room);
                Queue(true);
                Assert.Equal(0, Heard());
                room.Step();
                Assert.False(menu.Open7C);
                Assert.Equal(0, Heard());       // it is still held
                Assert.Equal(0, view.Gadgets2C!.UnderMouse3C.Count);
            }
            void IsFree(string what)
            {
                Assert.Equal(0, Heard());
                Assert.True(view.Gadgets2C!.UnderMouse3C.Count != 0, what);
                Queue(true);
                Assert.True(Heard() != 0, what);
                Queue(false);
                Assert.True(Heard() != 0, what);
            }

            Closes();
            Queue(false);
            EnbInputHandlers.Flush();
            IsFree("the queue was emptied");

            Closes();
            Queue(false);
            EnbInputHandlers.State.Read = EnbInputHandlers.State.Write;
            IsFree("the button is up");

            // The release is lost, and before anybody has looked it is pressed again.
            Closes();
            Queue(false);
            EnbInputHandlers.State.Read = EnbInputHandlers.State.Write;
            Queue(true);
            Assert.NotEqual(0, Heard());
            Queue(false);
            Assert.NotEqual(0, Heard());
        }
        finally { (EnbInputHandlers.State, EnbInputHandlers.Keyboard) = (state!, keyboard!); }
    });

    /// <summary>A question that comes up over it closes it, and one click is the answer. What was chosen of it in that moment is not done to the next one.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AQuestionOverItClosesIt() => OnDeck((rig, client, room, menu) =>
    {
        var state = EnbInputHandlers.State;
        EnbInputHandlers.State = new();
        try
        {
            var question = client.ShownQuestion!;
            Ask(room);
            Assert.True(menu.OnAction(EnbStationPlayerMenu.Trade));
            question.Ask("YES_NO"u8, false, "Well?"u8, 0x140, true, false);
            Assert.True(question.Open7C);
            Assert.False(menu.Open7C);
            room.Step();
            var answer = question.AnswerGadget(0)!;
            var (x, y) = (from i in Enumerable.Range(0, 40000) select (X: i % 200 / 200f, Y: i / 200 / 200f)).First(p => EnbSymbolChatTests.FirstUnder(client.View, p.X, p.Y) == answer);
            EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(x, y);
            foreach (ushort flags in new ushort[] { 0, 0x1000 })
            {
                var e = new EnbInputEvent { Key = 1, Flags = flags, X = x, Y = y };
                EnbInputHandlers.PutEvent(ref e);
                var got = EnbGadget.RunInput(client.View.Gadgets2C!);
                client.HandleEvent(ref got);
            }

            Assert.False(question.Open7C);
            Ask(room);
            room.Step();
            Assert.True(menu.Open7C);
            Assert.Empty(client.Actions);
        }
        finally { EnbInputHandlers.State = state!; }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void HeGoes() => OnDeck((rig, client, room, menu) =>
    {
        Ask(room);
        Come(client, 0x10);         // at a terminal
        room.FindOther(77)!.Person04!.ClearWay(false);          // he stands: only what he does counts
        room.Step();
        Assert.False(menu.Open7C);
        Assert.Empty(client.Heard);
        Come(client, 1);
        room.FindOther(77)!.Person04!.ClearWay(false);

        Ask(room);
        Packet(client, 0x9E, new EnbPacketTestFrame().Int(77).Float(0f, 90f, 20f, 3f).Int(1, 1));
        Assert.NotEqual(0, room.FindOther(77)!.Person04!.Way318.Count);
        room.Step();
        Assert.False(menu.Open7C);

        // Not beside a window.
        room.FindOther(77)!.Person04!.ClearWay(false);
        Ask(room);
        client.View.OpenWindow(EnbStationView.Jobs, 0);
        Assert.True(client.View.HasPanel);
        Assert.False(menu.Open7C);      // at once; in retail with the next step of the room, which Ask0 has
        room.Step();
        client.View.CloseWindow();
        Assert.False(client.View.HasPanel);
        room.Byte1FC = room.Byte1FD = false;

        room.FindOther(77)!.Person04!.ClearWay(false);
        Ask(room);
        room.FieldC8 = 78;
        client.Heard.Clear();
        room.Step();
        Assert.False(menu.Open7C);
        Assert.Contains((0x13, "The player you are interacting with has left the area."), client.Heard);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredTimesLeaveNothing() => OnDeck((rig, client, room, menu) =>
    {
        void Round()
        {
            Ask(room);
            room.Step();
            menu.Close();
        }

        for (int i = 0; i < 20; i++) Round();
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        for (int i = 0; i < 100; i++) Round();
        Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        Ask(room);
        long before = GC.GetAllocatedBytesForCurrentThread();
        var step = typeof(EnbStationRoom).GetMethod("StepApproach", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.CreateDelegate<Action>(room);
        step();
        before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) step();
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        _ = (rig, client);
    });
}
