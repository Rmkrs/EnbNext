using System.Text;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbChatPanelTests;
using static EnbNext.Net7.Tests.EnbSymbolChatTests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The friends (ui_friends.cpp) and the switch with a tick (007E7F20), with their installed models and texts. The chat makes the window (its own menu, <see cref="EnbChatPanel.MakePage"/>).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbFriendsWindowTests
{
    private static EnbFriendsWindow OpenFriends(Stage s)
    {
        s.Panel.Real = true;
        s.Choose(1, "Friends List");
        return Assert.IsType<EnbFriendsWindow>(s.Panel.PageF8);
    }

    private static string Row(EnbFriendsWindow window, int i) => $"{Rig.TextOf(window.Names114[i]!)}@{Rig.TextOf(window.Places130[i]!)}";
    private static string[] Shown(EnbFriendsWindow window) => [.. Enumerable.Range(0, 7).Select(i => Row(window, i)).Where(static row => row.Trim(' ', '@').Length > 0)];
    private static (bool Lit, float Bright) Look(EnbInterfaceTextElementRenderObj? text) => (text!.Field44C != 0, text.Field2FC);

    private static void Give(IEnbServerFriends friends, params string[] entries)
    {
        using var names = new Names([.. entries.Select(static x => x.Split('@')[0])]);
        using var places = new Names([.. entries.Select(static x => x.Split('@')[1])]);
        friends.ShowList(&names.List, &places.List);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void The_friends_are_sorted_by_place_or_by_name() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        s.Client.Asked.Clear();
        var window = OpenFriends(s);
        IEnbServerFriends friends = window;
        Assert.Same(friends, ((IEnbServerChat)s.Panel).FriendsDC);
        Assert.Empty(MissingTooltips(s.View));
        Assert.Empty(rig.Said); // every part, text, tooltip and bone is in tsi28a, fa_tsi28a.ini and the texts
        Assert.Equal(["24 -|-|"], s.Client.Asked);
        s.Client.Asked.Clear();
        PutMouseOn(null);
        Step(window);
        Assert.Equal(["24 -|-|"], s.Client.Asked); // it came into a view, so once more in its first frame (retail)
        Step(window);
        Assert.Single(s.Client.Asked);
        for (int id = 1; id <= 8; id++) Assert.NotNull(window.Button(id));
        foreach (var row in window.RowsF0) Assert.Equal(0x400u, row!.Flags2C & 0x400);
        Assert.Equal([true, true, false, false, false, true, true, false], Enumerable.Range(1, 8).Select(id => window.Button(id)!.IsEnabled())); // no target and no group
        Assert.Empty(Shown(window));

        // Whoever is away comes last, the others by their place and then by their name.
        Give(friends, "Zoe@Jove", "Ann@offline", "Dax@Mars", "Cid@Jove", "bob@Offline", "Eva@zzz", "Fay@Mars", "Gus@Aral");
        Assert.Equal(["Gus@Aral", "Cid@Jove", "Zoe@Jove", "Dax@Mars", "Fay@Mars", "bob@Offline", "Ann@offline"], Shown(window));
        // "zzz" comes behind "offline" in the alphabet, and so behind those who are away (retail).
        window.SliderA0!.SetValue(1f, false);
        Step(window);
        Assert.Equal((8, "Eva@zzz"), (window.Entries, Row(window, 6)));
        // Who is away is dark, without a line below the name.
        Assert.Equal([1f, 1f, 1f, 1f, 0.5f, 0.5f, 1f], window.Names114.ToArray().Select(static text => text!.Field2FC));
        Assert.Equal([1f, 1f, 1f, 1f, 0.5f, 0.5f, 1f], window.Places130.ToArray().Select(static text => text!.Field2FC));
        Assert.Equal([1, 1, 1, 1, 0, 0, 1], window.Names114.ToArray().Select(static text => (int)text!.Byte407));

        // The mouse lights the name alone, a chosen one both; and the dark ones are bright then.
        s.Sounds.Clear();
        Assert.True(window.OnAction(0xD + 4));
        Assert.Equal((5, true, true, "fontclick.wav"), (window.SelectedA8, window.Button(3)!.IsEnabled(), window.Button(5)!.IsEnabled(), string.Join(" ", s.Sounds)));
        PutMouseOn(window.RowsF0[5]);
        Step(window);
        Assert.Equal(((true, 1f), (true, 1f)), (Look(window.Names114[4]), Look(window.Places130[4])));
        Assert.Equal(((true, 1f), (false, 0.5f)), (Look(window.Names114[5]), Look(window.Places130[5])));
        Assert.Equal(((false, 1f), (false, 1f)), (Look(window.Names114[0]), Look(window.Places130[0])));
        PutMouseOn(null);
        Step(window);
        Assert.Equal(((false, 0.5f), (false, 0.5f)), (Look(window.Names114[5]), Look(window.Places130[5])));

        // By the name alone, and back; nobody is chosen then.
        Assert.True(window.OnAction(6));
        Assert.Equal((false, -1, false, false), (window.ByPlaceAC, window.SelectedA8, window.Button(3)!.IsEnabled(), window.Button(5)!.IsEnabled()));
        Assert.Equal(["Cid@Jove", "Dax@Mars", "Eva@zzz", "Fay@Mars", "Gus@Aral", "Zoe@Jove", "bob@Offline"], Shown(window));
        Assert.Equal(1, window.FirstA4);
        With("Abe", name => With("Nix", place => friends.Add((EnbHeapString*)name, (EnbHeapString*)place)));
        window.SliderA0.SetValue(0f, false);
        Step(window);
        Assert.Equal((9, "Abe@Nix", "Ann@offline"), (window.Entries, Row(window, 0), Row(window, 1)));
        With("abe", name => friends.Remove((EnbHeapString*)name)); // to the letter
        Assert.Equal(9, window.Entries);
        With("Abe", name => friends.Remove((EnbHeapString*)name));
        Assert.Equal((8, "Ann@offline"), (window.Entries, Row(window, 0)));
        Assert.True(window.OnAction(7));
        Assert.Equal((true, "Gus@Aral"), (window.ByPlaceAC, Row(window, 0)));

        // Lists of two lengths are refused, and the old one stays.
        Assert.Empty(rig.Said);
        using (var names = new Names("One", "Two"))
        using (var places = new Names("Here"))
            friends.ShowList(&names.List, &places.List);
        Assert.Equal(["610"], rig.Said);
        Assert.Equal(8, window.Entries);
        rig.Said.Clear();

        // All rows of a short list can be pressed; an empty one is nothing.
        Give(friends, "Ann@offline");
        Assert.True(window.RowsF0[3]!.IsEnabled());
        Assert.True(window.OnAction(0xD + 3));
        Assert.Equal((-1, false), (window.SelectedA8, window.Button(3)!.IsEnabled()));
        Assert.False(window.OnAction(9) || window.OnAction(12) || window.OnAction(20));
        s.Sounds.Clear();
        Assert.True(window.OnAction(1));
        Assert.Equal((false, 0, "Roll_Select02b.wav"), (window.Open7C, window.Entries, string.Join(" ", s.Sounds)));
        s.Frame();
        Assert.Equal((null, 0), (s.Panel.PageF8, window.Count3C));
        // One who is away comes behind the one in "zzz" when that one was there first.
        s.Panel.ClosePage();
        window = OpenFriends(s);
        friends = window;
        window.OnAction(7);
        Give(friends, "Eva@zzz", "Ann@offline");
        Assert.Equal(["Eva@zzz", "Ann@offline"], Shown(window));
        // One who comes stands bright in the row of one who was away.
        PutMouseOn(null);
        Give(friends, "Ann@offline");
        Step(window);
        Assert.Equal((0.5f, 0.5f), (Look(window.Names114[0]).Bright, Look(window.Places130[0]).Bright));
        Give(friends, "Ann@Mars");
        Assert.Equal((1f, 1f), (Look(window.Names114[0]).Bright, Look(window.Places130[0]).Bright));
        Give(friends, "Ann@offline");
        Assert.Equal((0.5f, 0.5f), (Look(window.Names114[0]).Bright, Look(window.Places130[0]).Bright));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void What_the_player_does_goes_to_the_server() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        var window = OpenFriends(s);
        IEnbServerFriends friends = window;
        Step(window);
        s.Client.Asked.Clear();
        var entry = window.EntryB0!;
        Assert.Equal((false, true, "Friend Player"), (entry.Open7C, entry.AsNameCD, Rig.TextOf(EnbAttachedTexts.Instance!.Get("TITLE01\0"u8, entry.Mesh84.Model1C))));
        window.OnAction(2);
        entry.SetText("megan\0"u8);
        Step(entry);
        entry.OnAction(3);
        Step(window);
        Assert.Equal(["8 @Megan -|-|"], s.Client.Asked);
        Assert.False(entry.Open7C);

        // Nobody chosen: both are reported.
        window.OnAction(3);
        window.OnAction(5);
        Assert.Equal(["586", "712"], rig.Said);
        Assert.Single(s.Client.Asked);
        rig.Said.Clear();
        Give(friends, "Dax@Mars", "Ann@offline");
        window.OnAction(0xD);
        s.Client.Asked.Clear();
        window.OnAction(3);
        Assert.Equal(["9 @Dax -|-|"], s.Client.Asked);

        // A word to one who is there; the chat comes to the front, and its line is opened for him.
        s.Client.Asked.Clear();
        window.OnAction(5);
        Assert.Equal(["tell True"], s.Client.Asked);
        Assert.Equal("Dax\0", Encoding.ASCII.GetString(s.Panel.Player));
        Assert.Equal("To Dax:", s.Destination);
        window.OnAction(0xE);
        window.OnAction(5);
        Assert.Equal(["COMPUTER: Friend not online.|17"], s.Lines(1));
        Assert.Single(s.Client.Asked);
        // A second click on the chosen one, when it is a double one, is the same.
        void Click(int row, uint milliseconds)
        {
            rig.Pass(milliseconds);
            var button = window.RowsF0[row]!;
            var e = new EnbInputEvent { Key = 1 };
            button.HandleInput(ref e, 0f, 0f, 1);
            window.OnAction(0xD + row);
            rig.Pass(16); // the release comes a frame later
            button.HandleInput(ref e, 0f, 0f, 4);
        }
        s.Panel.SelectLastChannel();
        s.Client.Asked.Clear();
        Click(0, 2000);
        Click(0, 2000);
        Assert.Empty(s.Client.Asked);
        Click(0, 100);
        Assert.Equal(["tell True"], s.Client.Asked);
        Click(1, 2000);
        Click(0, 100); // another one is only chosen
        Assert.Single(s.Client.Asked);
        Click(0, 2000);
        window.OnAction(0xE);
        Click(0, 100); // a double click, but another one was chosen between the two
        Assert.Equal((0, 1), (window.SelectedA8, s.Client.Asked.Count));

        // The target, as with the ignored.
        s.Client.Asked.Clear();
        s.Add(9, 1);
        var other = s.Add(20, 1);
        SetName(other, "Rem");
        s.Cockpit.ShownTarget = other;
        Step(window);
        Assert.True(window.Button(4)!.IsEnabled());
        window.OnAction(4);
        Assert.Equal(["8 @Rem -|-|"], s.Client.Asked);
        s.Cockpit.ShownTarget = null;
        Step(window);
        Assert.False(window.Button(4)!.IsEnabled());

        // The group.
        s.Client.Asked.Clear();
        Assert.False(window.Button(8)!.IsEnabled());
        window.OnAction(8);
        Assert.Empty(s.Client.Asked);
        fixed (byte* name = "Una\0"u8)
        {
            s.SetGroup(name);
            Step(window);
            Assert.True(window.Button(8)!.IsEnabled());
            window.OnAction(8);
            Assert.Equal(["8 @Una -|-|"], s.Client.Asked); // the four others have no name
            s.SetGroup(null);
        }
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Who_may_find_the_player_is_kept_in_the_options() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        var option = s.Client.Options!.FindBoolean("RestrictedStatus"u8);
        option->Value = 0;
        var window = OpenFriends(s);
        Step(window);
        s.Client.Asked.Clear();
        var on = rig.Assets.GetTexture("if_check_on.tga", 0, 0, true)!;
        var off = rig.Assets.GetTexture("if_check_off.tga", 0, 0, true)!;
        void Are(bool everybody, bool friends)
        {
            var (first, second) = (window.Checks10C[0]!, window.Checks10C[1]!);
            Assert.Equal((everybody, friends), (first.On64, second.On64));
            Assert.Same(everybody ? on : off, first.GetTexture());
            Assert.Same(friends ? on : off, second.GetTexture());
        }
        Are(true, false);

        // The mouse: the switch turns over by itself, and then the window says how both stand.
        void Press(int i)
        {
            var check = window.Checks10C[i]!;
            var middle = check.Object30!.GetBoundingBox().Center;
            float x = (middle.X + 320f) / 640f, y = (240f - middle.Y) / 480f;
            Assert.Same(check, FirstUnder(s.View, x, y));
            var e = new EnbInputEvent { Key = 1 };
            Assert.False(check.OnEvent(ref e, x, y, 4));
            Assert.True(check.HandleInput(ref e, x, y, 1));
            Assert.True(s.View.Dispatcher04.Dispatch(in e));
        }
        Press(1);
        Are(false, true);
        Assert.Equal(["28 -|-|"], s.Client.Asked);
        Assert.True(window.RestrictedAD);
        Press(1); // it is so already
        Are(false, true);
        Assert.Single(s.Client.Asked);
        Press(0);
        Are(true, false);
        Assert.Equal(["28 -|-|", "29 -|-|"], s.Client.Asked);
        Press(1);
        Assert.Equal(0, option->Value); // kept when the window goes
        window.OnAction(1);
        s.Frame();
        Assert.Equal((null, (byte)1), (s.Panel.PageF8, option->Value));
        window = OpenFriends(s);
        Are(false, true);
        // One that is off takes no press.
        window.Checks10C[0]!.SetEnabled(false);
        var press = new EnbInputEvent { Key = 1 };
        Assert.False(window.Checks10C[0]!.OnEvent(ref press, 0f, 0f, 1));
        Are(false, true);
        // It turns over by itself, whatever its window does then, and keeps none of the two pictures; it lies before what is behind it.
        var alone = new EnbCheckGadget(window.Checks10C[0]!.Object30, 0x55);
        int kept = on.RefCount + off.RefCount;
        for (int i = 0; i < 10; i++)
        {
            Assert.True(alone.OnEvent(ref press, 0f, 0f, 1));
            Assert.Equal(i % 2 == 0, alone.On64);
        }
        Assert.Equal(kept, on.RefCount + off.RefCount);
        EnbGadget.Destroy(alone);
        s.Panel.ClosePage();
        window = new EnbFriendsWindow(s.Client);
        window.Load();
        Assert.Equal(-1, window.Checks10C[0]!.Sort0C);
        window.Release();
        on.ReleaseRef();
        off.ReleaseRef();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_of_the_friends_leave_nothing_and_a_frame_makes_nothing() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        var window = OpenFriends(s);
        IEnbServerFriends friends = window;
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        Give(friends, "Zoe@Jove", "Ann@offline", "Dax@Mars", "Cid@Jove", "bob@Offline", "Eva@zzz", "Fay@Mars", "Gus@Aral");
        window.OnAction(0xE);
        for (int i = 0; i < 20; i++) Step(window);
        EnbAllocations.None(300, () => Step(window));
        EnbHeapString one = default, place = default;
        one.Construct();
        place.Construct();
        one.AssignManaged("Dax3");
        place.AssignManaged("Mars");
        EnbHeapString* name = &one, where = &place;
        void Change()
        {
            friends.Add(name, where);
            Step(window);
            friends.Remove(name);
            Step(window);
        }
        for (int i = 0; i < 20; i++) Change();
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        EnbAllocations.None(100, Change);
        Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        one.Destruct();
        place.Destruct();
        (uint, int, int, int, int, int) before = default;
        long made = 0;
        for (int i = 0; i < 130; i++)
        {
            long start = GC.GetAllocatedBytesForCurrentThread();
            window = OpenFriends(s);
            made = GC.GetAllocatedBytesForCurrentThread() - start;
            Assert.True(window.Open7C);
            Give(window, "Zoe@Jove", "Ann@offline");
            Assert.Equal(2, window.Entries);
            window.OnAction(0xD);
            if (i % 3 == 0) window.OnAction(2);
            window.OnAction(i % 4 == 0 ? 10 : 11);
            Step(window);
            if (i % 2 == 0) window.OnAction(1);
            s.Panel.ClosePage();
            Assert.Equal(0, window.Count3C);
            var now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), (int)EnbSignalMap.Interface.Count, (int)s.View.Dispatcher04.Count, EnbAttachedTexts.Instance!.Count, EnbManagedHandles.Live,
                EnbHAnimComboEntryPool.TotalCount - EnbHAnimComboEntryPool.FreeCount);
            if (i == 29) before = now;
            else if (i > 29) Assert.True(before == now, $"{i}: {before} {now}");
        }
        Assert.InRange(made, 1, 600_000); // one window of the player's own click
        Assert.Empty(rig.Said);
    });
}
