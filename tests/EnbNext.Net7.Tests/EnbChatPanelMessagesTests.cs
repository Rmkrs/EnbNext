using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using static EnbNext.Net7.Tests.EnbChatPanelTests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The channels, the menus and the lines of the chat (ui_chat_panel.cpp). The stage is that of <see cref="EnbChatPanelTests"/>, which makes the chat with the client's own class and shows it in a view.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbChatPanelMessagesTests
{
    private sealed class Ear : IEnbChatListener
    {
        public readonly List<string> Lines = [];
        public void Add(int kind, ref readonly EnbHeapString line) => Lines.Add(line + "|" + kind);
    }

    private sealed class Buttons : EnbKeyboardHandler
    {
        public int Down;
        public override bool Query(int key, int modifiers) => key == Down;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void Where_a_line_goes() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast", "Local", "Guild", "Group", "General", "Market");
        var panel = s.Panel;
        var options = s.Client.Options!;
        s.Add(9, 1);
        string Place() => Encoding.ASCII.GetString(panel.Place[..^1]);
        string Label() => Encoding.ASCII.GetString(panel.Label[..^1]);
        string Kept() => options.FindInteger("Chat_Default_Channel"u8)->Value + " " + options.FindString("Channel_Label"u8)->Value;

        Assert.Equal(["|0"], s.Lines(1)); // the place of the options is there
        Assert.Equal(("Broadcast", "0 Broadcast", 0, "Broadcast:"), (Label(), Kept(), panel.DefaultChannel144, s.Destination));
        // The button in the window, before anybody has asked for the places.
        panel.Window138!.OnAction(1);
        Assert.Equal(("Local", 3), (Place(), panel.Destinations - 1));
        panel.NextDestination(true);
        Assert.Equal("Broadcast", Place());
        s.Sounds.Clear();

        // From one to the next: those that are open, without a guild and a group.
        panel.RebuildDestinations();
        Assert.Equal(4, panel.Destinations);
        var way = new List<string>();
        for (int i = 0; i < 5; i++)
        {
            panel.NextDestination(false);
            way.Add($"{Place()} {panel.Channel148} {s.Destination} {Kept()}");
        }
        Assert.Equal(["Local 1 Local: 1 Local", "General 5 General: 5 General", "Market 5 Market: 5 Market", "Broadcast 0 Broadcast: 0 Broadcast", "Local 1 Local: 1 Local"], way);
        panel.NextDestination(true);
        panel.NextDestination(true);
        Assert.Equal(("Market", "Market"), (Place(), Encoding.ASCII.GetString(panel.PublicName[..^1])));
        Assert.Equal(7, s.Sounds.Count(x => x == "Roll_Select02b.wav"));

        // The button in the window does the same.
        s.Sounds.Clear();
        panel.Window138!.OnAction(1);
        Assert.Equal(("Broadcast", 1), (Place(), s.Sounds.Count(x => x == "TextClick03.wav")));

        // By number.
        Assert.False(panel.SelectChannel(2));
        Assert.False(panel.SelectChannel(3));
        Assert.Equal((0, "Broadcast"), (panel.Channel148, Place())); // the one before stays
        Assert.Equal(["COMPUTER: Not in a guild.|17", "COMPUTER: Not in a group.|17"], s.Lines(2));
        Assert.False(panel.SelectChannel(4));
        Assert.Equal(4, panel.Channel148);
        Assert.Equal(["COMPUTER: Not subscribed to any private channel.|17"], s.Lines(1));
        Assert.False(panel.SelectChannel(7));
        Assert.Equal(["COMPUTER: No one to talk to.|17"], s.Lines(1));
        Assert.False(panel.SelectChannel(9));
        Assert.Equal(["COMPUTER: No one to reply to.|17"], s.Lines(1));
        Assert.False(panel.SelectChannel(-1));
        Assert.Equal(["COMPUTER: No valid default channel set.|17"], s.Lines(1));
        Assert.True(panel.SelectChannel(1));
        Assert.Empty(rig.Said);
        Assert.False(panel.SelectChannel(10));
        Assert.Equal(("1980", 1), (string.Join(" ", rig.Said), panel.Channel148));
        rig.Said.Clear();
        Assert.True(panel.SelectChannel(5));
        Assert.Equal(("Broadcast:", "Broadcast"), (s.Destination, Place())); // the label, whatever it is (retail)
        Assert.True(panel.SelectLastChannel());
        Assert.Equal((0, "Broadcast"), (panel.Channel148, Encoding.ASCII.GetString(panel.PublicName[..^1])));

        // A guild and a group: the menu has them with the next frame.
        s.SetGuild(3);
        s.Frame();
        Assert.Contains("Guild", s.Texts(0));
        Assert.DoesNotContain("Group", s.Texts(0));
        Give("Other", name =>
        {
            s.SetGroup((byte*)name);
            s.Frame();
            Assert.Contains("Group", s.Texts(0));
            Assert.True(panel.SelectChannel(3));
            Assert.Equal("To Group", s.Destination);
            Assert.True(panel.SelectChannel(2));
            Assert.Equal(("To Guild:", "Guild"), (s.Destination, Place()));
            panel.RebuildDestinations();
            Assert.Equal(6, panel.Destinations);
            s.Choose(0, "Group");
            Assert.Equal(("3 Group", "SYSTEM: Setting chat channel to Group.|19"), (Kept(), s.Lines(1)[0]));
            s.SetGroup(null);
        });
        s.Frame();
        Assert.Equal(("0 Broadcast", "SYSTEM: Defaulting chat channel to Broadcast.|19"), (Kept(), s.Lines(1)[0])); // it is no longer there
        s.SetGuild(-1);
        s.Frame();

        // Without a name for the place the first one is taken.
        options.FindString("Channel_Label"u8)->Value.AssignManaged("");
        Stage.Free(panel);
        panel = s.Panel = s.Make();
        Assert.Equal(("0 Broadcast", "SYSTEM: Defaulting chat channel to Broadcast.|19"), (Kept(), s.Lines(1)[0]));

        // Nothing is open.
        foreach (var i in Enumerable.Range(0, EnbChatPanel.Places)) options.FindBoolean(EnbChatPanel.PlaceOption(i))->Value = 0;
        s.SetGuild(1);
        s.Frame();
        Assert.Equal(("-1 ", "SYSTEM: No default destination available for chat.|19"), (Kept(), s.Lines(1)[0]));
        Assert.False(panel.SelectChannel(5));
        Assert.Equal(["COMPUTER: Not monitoring any public channel.|17"], s.Lines(1));
        panel.RebuildDestinations();
        s.Sounds.Clear();
        panel.NextDestination(false);
        Assert.Empty(s.Sounds);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_private_channel() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        var panel = s.Panel;
        string Private() => Encoding.ASCII.GetString(panel.PrivateName[..^1]);
        string Kept() => s.Client.Options!.FindInteger("Chat_Default_Channel"u8)->Value + " " + s.Client.Options.FindString("Channel_Label"u8)->Value;
        void Changed(int what, string channel, bool isPlayer) => Give(channel, name =>
        {
            EnbHeapString text = default;
            text.Construct((byte*)name);
            panel.ChannelChanged(what, &text, &text, isPlayer);
            text.Destruct();
        });
        s.Sounds.Clear();
        Changed(9, "miners", true);
        Assert.Equal(("miners", true, 8, "success_1.wav"), (Private(), panel.OwnsChannel224, panel.NextPageFC, s.Sounds[^1]));
        Assert.Equal("Private miners", s.Texts(0)[^1]);
        s.Frame();
        Assert.Equal(("PrivateChannel 3 True", "load open ", 0), (panel.Pages[^1].Name, panel.Pages[^1].Did, panel.NextPageFC));
        Changed(0x18, "miners", true);
        Assert.False(panel.OwnsChannel224);
        Changed(0x17, "others", true);
        Changed(0x17, "miners", false);
        Assert.False(panel.OwnsChannel224);
        Changed(0x17, "miners", true);
        Assert.True(panel.OwnsChannel224);
        Changed(7, "miners", false);
        Assert.True(panel.OwnsChannel224);
        Changed(7, "others", false);
        Assert.False(panel.OwnsChannel224);
        Changed(0x17, "miners", true);
        panel.SetPrivateChannel("others"u8);
        Assert.False(panel.OwnsChannel224); // another channel
        panel.SetPrivateChannel("miners"u8);

        Assert.True(panel.SelectChannel(4));
        Assert.Equal("Private miners:", s.Destination);
        panel.RebuildDestinations();
        Assert.Equal(2, panel.Destinations);
        panel.SelectChannel(0);
        panel.NextDestination(false);
        Assert.Equal(("4 Private miners:", 4, "Private miners:"), (Kept(), panel.Channel148, s.Destination)); // with the ':' (retail)
        s.Choose(0, "Private miners");
        Assert.Equal((4, "SYSTEM: Setting chat channel to Private miners.|19"), (panel.DefaultChannel144, s.Lines(1)[0]));
        Assert.Equal("Private miners", Encoding.ASCII.GetString(panel.Label[..^1]));
        Assert.Equal("4 Private miners:", Kept()); // the menu does not keep its name (retail)

        Changed(8, "miners", false);
        Changed(8, "others", true);
        Assert.Equal("miners", Private());
        Changed(8, "miners", true);
        Assert.Equal(("", "0 Broadcast"), (Private(), Kept()));
        Assert.Equal("Broadcast", s.Texts(0)[^1]);

        foreach (var (why, page, clears, sound) in new[] { (2, 4, true, true), (10, 3, true, true), (12, 6, false, false), (13, 7, false, true), (3, 0, false, false) })
        {
            Give("miners", name => panel.SetPrivateChannel(new ReadOnlySpan<byte>((byte*)name, 6)));
            panel.SetNextPage(0);
            s.Sounds.Clear();
            panel.ChannelRefused(why);
            Assert.Equal((page, clears ? "" : "miners", sound), (panel.NextPageFC, Private(), s.Sounds.Contains("cost.wav")));
        }
        // A name longer than the button: as much as there is room for.
        panel.SetPrivateChannel(Encoding.ASCII.GetBytes(new string('m', 100)));
        Assert.True(panel.SelectChannel(4));
        Assert.Equal("Private " + new string('m', 55), s.Destination);
        s.Client.Options!.FindBoolean("Channel_Private"u8)->Value = 0;
        panel.SetPrivateChannel("a"u8);
        Assert.Equal("Broadcast", s.Texts(0)[^1]);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Who_is_written_to_and_who_wrote() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        var panel = s.Panel;
        string To() => Encoding.ASCII.GetString(panel.Player[..^1]);
        void Tell(string name) => Give(name, x => panel.SelectPlayer((byte*)x));
        void Heard(string name) => Give(name, x => panel.HeardFrom((byte*)x));
        foreach (var name in new[] { "Ann", "Bob", "Cid", "Dan" }) Tell(name);
        Assert.Equal((6, "Dan", "To Dan:"), (panel.Channel148, To(), s.Destination));
        Tell("Bob");
        Assert.Equal((8, "Bob"), (panel.Channel148, To()));
        Assert.True(panel.SelectChannel(7));
        Assert.Equal("Cid", To());
        Tell("Ann"); // no longer among the three
        Assert.Equal((6, "Ann"), (panel.Channel148, To()));
        Assert.True(panel.SelectChannel(8));
        Assert.Equal("Cid", To());

        // The answers.
        panel.OpenReplyMenu(true);
        Assert.Equal(("COMPUTER: Unable to reply - no one to reply to.|17", false), (s.Lines(1)[0], panel.Reply1E8!.Open7C));
        foreach (var name in new[] { "V", "W", "X", "Y", "Z", "Q" }) Heard(name);
        Heard("X");
        Assert.Equal(3, panel.Writer150);
        Assert.True(panel.SelectChannel(9));
        Assert.Equal(("X", "To X:"), (To(), s.Destination)); // who wrote last
        panel.OpenReplyMenu(false);
        Assert.False(panel.Reply1E8.Open7C);
        s.Choose(0, "Reply List");
        Assert.Equal((true, 5), (panel.Reply1E8.Open7C, panel.Reply1E8.Count));
        var gadget = panel.Reply1E8.GetGadget(0);
        Heard("New"); // it comes again
        Assert.NotSame(gadget, panel.Reply1E8.GetGadget(0));
        Assert.True(panel.Reply1E8.Open7C);
        panel.Reply1E8.OnAction(3);
        s.Client.Asked.Clear();
        s.Client.Options!.FindBoolean("RestrictedStatus"u8)->Value = 0;
        s.Frame();
        Assert.Equal((false, "Z", 9, "To Z:", 2), (panel.Reply1E8.Open7C, To(), panel.Channel148, s.Destination, panel.Writer150));
        Assert.Equal(["tell True", "29 -|-|"], s.Client.Asked);

        // A press beside it, but not the one that opened it.
        var before = EnbInputHandlers.Keyboard;
        var buttons = new Buttons { Down = 1 };
        EnbInputHandlers.Keyboard = buttons;
        panel.OpenReplyMenu(true);
        s.Frame();
        Assert.True(panel.Reply1E8.Open7C);
        buttons.Down = 0;
        s.Frame();
        Assert.True(panel.Reply1E8.Open7C);
        buttons.Down = 2;
        s.Frame();
        Assert.False(panel.Reply1E8.Open7C);
        EnbInputHandlers.Keyboard = before;

        // The player's target, by its picture.
        s.Client.Asked.Clear();
        panel.OnAction(5);
        s.Cockpit.ShownTarget = s.Add(30, 0x19);
        panel.OnAction(6);
        Assert.Empty(s.Client.Asked);
        s.Cockpit.ShownTarget = s.Add(3, 1);
        panel.OnAction(6);
        Assert.Equal(("tell True", "Unknown"), (string.Join(" ", s.Client.Asked), To()));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_menus_open_their_windows() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        var panel = s.Panel;
        s.Client.Asked.Clear();
        (int, string, string)[] all =
        [
            (0, "Set Channels", "Channels 0 True"), (0, "Set Messages", "Messages 0 True"), (0, "Ignore List", "Ignored 0 True"), (0, "Private Channel", "PrivateChannel 0 True"),
            (1, "Find / Leave", "GroupFinder 0 True"), (1, "Friends List", "Friends 0 True"), (1, "Guild Info", "Guild 0 True"),
            (2, "Camera", "Messages 1 True"), (2, "Control", "Controls 0 True"), (2, "Interface", "Options 2 True"), (2, "Graphics", "Options 0 True"), (2, "Sound", "Options 1 True"), (2, "Chat Font", "Fonts 1 True"),
            (2, "Credits", "Browser 5 True"), (3, "Commands", "Commands 0 True"), (3, "Get Help", "Help 0 True"), (3, "Self Help", "Browser 0 True"), (3, "Captain's Log", "CaptainsLog 0 True"),
        ];
        while (panel.Kind134 != 1) panel.OnAction(3);
        foreach (var (menu, text, page) in all)
        {
            var before = panel.PageF8 as Page;
            s.Choose(menu, text);
            Assert.Equal((page, "load open "), (panel.Pages[^1].Name, panel.Pages[^1].Did));
            Assert.Same(panel.Pages[^1], panel.PageF8);
            if (before is not null) Assert.EndsWith("gone", before.Did);
        }
        Assert.Equal(all.Length, panel.Pages.Count);
        panel.OnAction(0x10);
        Assert.Equal("Browser 6 True", panel.Pages[^1].Name);
        // The heads of the menu, and a choice without a menu.
        s.Choose(0, "-send to:-");
        Assert.True(panel.OnAction(0xF));
        Assert.Equal(all.Length + 1, panel.Pages.Count);
        // Done: it goes with the next frame, and the next one comes in the same.
        panel.Pages[^1].Finish();
        panel.SetNextPage(10);
        s.Frame();
        Assert.Equal(("Members 0 True", all.Length + 2), (panel.Pages[^1].Name, panel.Pages.Count));
        panel.SetNextPage(2);
        s.Frame();
        Assert.Equal((2, all.Length + 2), (panel.NextPageFC, panel.Pages.Count)); // not while one is open
        var pages = new List<string>();
        for (int i = 1; i <= 11; i++)
        {
            panel.ClosePage();
            panel.SetNextPage(i);
            int count = panel.Pages.Count;
            s.Frame();
            pages.Add(panel.Pages.Count > count ? panel.Pages[^1].Name[..^5] : "none");
            Assert.Equal(0, panel.NextPageFC);
        }
        Assert.Equal(["PrivateChannel 0", "PrivateChannel 1", "JoinChannel 0", "JoinChannel 1", "PrivateChannel 2", "ChannelPassword 0", "ChannelPassword 1", "PrivateChannel 3", "ChannelPassword 2", "Members 0", "none"], pages);

        // Those of the options.
        pages.Clear();
        s.Client.Asked.Clear();
        foreach (int i in new[] { 5, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 13 })
        {
            panel.CloseOptionsPage();
            Assert.Null(panel.Page104);
            panel.SetNextOptionsPage(i);
            int count = panel.Pages.Count;
            s.Frame();
            pages.Add(panel.Pages.Count > count ? panel.Pages[^1].Name : "none");
            Assert.Equal((0, panel.Pages.Count > count), (panel.NextPage108, panel.Page104 is not null));
        }
        Assert.Equal(["Options 0 True", "OptionsMenu 0 False", "OptionsMenu2 1 False", "Messages 0 False", "Messages 1 False", "Options 0 False", "Options 1 False", "Options 2 False", "Controls 0 False",
            "OptionsQuestion 0 False", "OptionsQuestion 1 False", "Browser 5 False", "none"], pages);
        Assert.Equal(12, s.Client.Asked.Count(x => x == "closed"));
        panel.SetNextOptionsPage(3);
        s.Frame();
        panel.Pages[^1].Finish();
        panel.SetNextOptionsPage(12);
        s.Frame();
        Assert.Equal((null, "Fonts 1 True"), (panel.Page104, (panel.PageF8 as Page)!.Name));
        panel.SetNextOptionsPage(5); // the fonts and the pages from the menus forget that the menu of the options was there
        s.Frame();
        Assert.Equal("Options 0 True", panel.Pages[^1].Name);
        panel.CloseOptionsPage();
        panel.SetNextOptionsPage(1);
        s.Frame();
        panel.CloseOptionsPage();
        s.Choose(2, "Sound");
        panel.SetNextOptionsPage(5);
        s.Frame();
        Assert.Equal("Options 0 True", panel.Pages[^1].Name);
        panel.CloseOptionsPage();
        // From the client: a new view, and the loading map.
        ((IEnbSClientInterface)s.Client).ClearViewPanels();
        Assert.Null(panel.PageF8);
        panel.SetNextPage(10);
        panel.SetNextOptionsPage(3);
        s.Frame();
        Assert.True(panel.PageF8 is not null && panel.Page104 is not null);
        // They go into another view with the chat, but do not open there.
        panel.SetView(null, false);
        Assert.Equal((null, null, null), (panel.PageF8.View48, panel.Page104.View48, panel.MenusC0[1]!.View48));
        panel.SetView(s.View, true);
        Assert.Equal((s.View, s.View, false), (panel.PageF8.View48, panel.Page104.View48, panel.PageF8.Open7C));
        s.Client.Leave();
        Assert.True(panel.PageF8 is null && panel.Page104 is null);

        // In space what a ship can do.
        s.Client.Asked.Clear();
        s.Choose(4, "Barrel Left");
        // Not while the client's own camera is with a landing, a dock or a take off, and not without one.
        var usual = s.Client.Camera;
        var camera = new EnbCameraManager(s.Client);
        s.Client.Camera = camera;
        var state = typeof(EnbCameraManager).GetProperty(nameof(EnbCameraManager.Current))!;
        foreach (var now in Enum.GetValues<EnbCameraManager.State>())
        {
            s.Client.Asked.Clear();
            state.SetValue(camera, now);
            s.Choose(4, "Barrel Left");
            Assert.Equal((now, (int)now is 5 or 6 or 7 or 9 ? 0 : 1), (now, s.Client.Asked.Count));
        }
        s.Client.Asked.Clear();
        s.Client.Camera = null;
        s.Choose(4, "Barrel Left");
        Assert.Empty(s.Client.Asked);
        s.Client.Camera = usual;
        // In a station the emotes, those of a man or of a woman.
        s.Client.Asked.Clear();
        foreach (int gender in new[] { 0, 1 })
        {
            var data = EnbClientAvatarData.CreateDefault(0, 0, gender);
            s.Client.Avatars.Set(9, new EnbClientAvatarObject(data, 0, 1, null) { F221 = 1 });
            rig.Said.Clear();
            s.Dock(true);
            panel.SetView(null, false);
            panel.SetView(s.View, true); // the menu is filled again with another view
            var texts = s.Texts(4);
            Assert.Equal((0x21, "Agree", gender == 0 ? "Moonwalk" : "Rumpshake"), (texts.Length, texts[0], texts[^1]));
            s.Choose(4, "Bow");
            s.Choose(4, gender == 0 ? "Doh" : "Flip");
        }
        Assert.Equal(["emote /bow", "emote /gender1", "emote /bow", "emote /gender1"], s.Client.Asked);
        for (int i = 0; i < 0x21; i++) Assert.True(EnbChatPanel.EmoteCommand(i)[0] == '/' && !EnbChatPanel.Emote(i, false).IsEmpty);
        s.Dock(false);
        rig.Said.Clear();
        for (int i = 0; i <= 6; i++) Assert.True(EnbChatPanel.FlightCommand(i)[0] == '/' && !EnbChatPanel.Flight(i).IsEmpty);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_line_comes_in_with_its_head() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        var client = s.Client;
        var options = client.Options!;
        (int, string, string)[] all =
        [
            (0, "COMPUTER: ", ""), (0x11, "COMPUTER: ", "Text_Error"), (6, "TIP: ", ""), (0x15, "WARNING: ", ""), (0x13, "SYSTEM: ", "Text_Error"), (1, "OUTDATED MESSAGE TYPE: ", ""), (0x12, "OUTDATED MESSAGE TYPE: ", ""),
            (0x14, "OUTDATED MESSAGE TYPE: ", ""), (3, "", ""), (9, "", ""), (2, "", ""),
        ];
        foreach (var (kind, head, sound) in all)
        {
            s.Sounds.Clear();
            client.AddChatMessage(kind, "said"u8, false);
            client.AddChatMessage(kind, "plain"u8, true);
            Assert.Equal([$"{head}said|{kind}", $"plain|{kind}"], s.Lines(2));
            Assert.Equal(sound.Length == 0 ? [] : [sound, sound], s.Sounds.Where(x => x.StartsWith("Text_")));
        }
        // One more can hear them, and gets the same line.
        var ear = new Ear();
        client.ChatListener = ear;
        client.AddChatMessage(0x13, "heard"u8, false);
        client.ChatListener = null;
        client.AddChatMessage(2, "plain"u8, true);
        Assert.Equal(["SYSTEM: heard|19"], ear.Lines);
        client.AddChatMessage(0x16, "quick"u8, false);
        client.AddChatMessage(9, ""u8, false);
        client.AddChatMessage(0, ""u8, false);
        client.AddChatMessage(9, (byte*)null, false);
        Assert.Equal(["plain|2"], s.Lines(1));
        foreach (var name in new[] { "Chat_Errors_IC", "Chat_Errors_System", "Chat_Warnings" }) options.FindBoolean(Encoding.ASCII.GetBytes(name))->Value = 0;
        s.Sounds.Clear();
        foreach (int kind in new[] { 0x11, 0x13, 0x15 }) client.AddChatMessage(kind, "quiet"u8, false);
        Assert.Equal(["Text_Warning"], s.Sounds.Where(x => x.StartsWith("Text_"))); // the wrong way round (retail)
        Assert.False(s.Panel.Command("/chat extra 2\0"u8));
        Assert.Empty(rig.Said);
        var panel = client.ChatPanel;
        client.ChatPanel = null;
        client.AddChatMessage(9, "nobody hears"u8, false);
        Assert.Equal(["4593"], rig.Said);
        client.ChatPanel = panel;
    });
}
