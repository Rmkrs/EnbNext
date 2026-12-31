using System.Text;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The chat (ui_chat_panel.cpp) with its installed model: made, opened and closed, the person, the window of the lines.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbChatPanelTests : IDisposable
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

    private static readonly string[] s_places = [.. Enumerable.Range(0, EnbChatPanel.Places).Select(i => Encoding.ASCII.GetString(EnbChatPanel.PlaceName(i)))];

    internal sealed class View : EnbClientView;

    /// <summary>What it asks of the client goes into <see cref="Asked"/>.</summary>
    private sealed class Station : IEnbCockpitView
    {
        public IEnbCockpitObject174? Object174 => null;
        public void SetPresented(bool presented) { }
        public IEnbClientViewBase? GetClientViewBase() => null;
        public object? GetBoundSceneObject() => null;
        public void UpdateView() { }
        public int Render(bool flag) => 0;
    }

    internal sealed class Client : EnbSClient, IEnbInterfaceClient
    {
        public readonly List<string> Asked = [];
        /// <summary>What the frame does with the number of packets that wait (00742D09).</summary>
        public void Trouble(bool on) => ShowTrouble(on);
        /// <summary>What the picture of a frame does before the loading map (007446D8).</summary>
        public void Leave() => LeaveChatWindow();
        /// <summary>The corpse whose hold is open.</summary>
        public uint Hulk;
        public override uint OpenHulk => Hulk;
        public override void CloseHulk() => Hulk = 0;
        void IEnbInterfaceClient.OpenTell00744E70(bool reply) => Asked.Add("tell " + reply);
        void IEnbInterfaceClient.AcceptPending00750800() => Asked.Add("yes");
        bool IEnbInterfaceClient.RunCommand34(byte* command)
        {
            Asked.Add(Text(command));
            return true;
        }
        void IEnbInterfaceClient.PlayEmote00781760(EnbClientAvatarObject person, byte* command) => Asked.Add("emote " + Text(command));
        void IEnbInterfaceClient.SendChatRequest(int what, byte* player, byte* channel, byte* text, EnbClientAvatarObject? speaker)
            => Asked.Add($"{what} {(player == null ? "" : "@" + Text(player) + " ")}{(channel == null ? "-" : Text(channel))}|{(text == null ? "-" : Text(text))}|");
        void IEnbInterfaceClient.ClosePlayerWindows00695F40() => Asked.Add("closed");
        void IEnbInterfaceClient.SendPlayerAction(int action, uint target, int value) => Asked.Add($"action {action} {target} {value}");
        void IEnbInterfaceClient.SendPlayerActionByName(int action, byte* name, int value) => Asked.Add($"action {action} {Text(name)} {value}");
        void IEnbInterfaceClient.SendGroupRequest(uint target, int what) => Asked.Add($"group {(int)target} {what}");
        void IEnbInterfaceClient.SendTargetsTarget(uint target) => Asked.Add($"target of {target}");
        void IEnbInterfaceClient.SendOption(int what, bool on) => Asked.Add($"option {what} {on}");
        void IEnbInterfaceClient.SendGuildRanksRequest() => Asked.Add("ranks");
        void IEnbInterfaceClient.SendPetition(int kind, byte* subject, byte* text, byte* players) => Asked.Add($"petition {kind} {Text(subject)}|{Text(text)}|{(players == null ? "-" : Text(players))}|");
        void IEnbInterfaceClient.SendLine(byte* text, int kind, byte* other) => Asked.Add($"line {Text(text)} {kind}");
    }

    private static string Text(byte* text) => System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)text)!;

    internal sealed class Cockpit : IEnbSClientCockpit
    {
        public EnbClientGameObject? ShownTarget { get; set; }
        public void ResetForStart() { }
        public bool Byte7C => false;
        public void Vt58() { }
        public int Count3C { get; set; } = 1;
        public void Vt60() { }
        public void Vt64() { }
        public void Vt5C() { }
        public void Vt88(EnbRenderObjClass? obj) { }
    }

    internal sealed class Camera : IEnbSClientCamera
    {
        public float Heading08 { get; set; }
        public float Distance0C { get; set; }
        public float Tilt10 { get; set; }
        public bool Moved28 { get; set; }
        public void Process() { }
        public void QueueEvent(int cameraEvent) { }
        public bool RunsEngine => false;
        public bool Follows => false;
    }

    /// <summary>Stands for a window that is not there yet.</summary>
    internal sealed class Page(Client client, string name) : EnbChatPanelBase(client, 0xA0)
    {
        public readonly string Name = name;
        public string Did = "";
        public override void Load() => Did += "load ";
        public override void Open()
        {
            OpenPanel();
            Did += "open ";
        }
        public void Finish() => Value98 = 1;
        protected override void Destruct()
        {
            Did += "gone";
            base.Destruct();
        }
    }

    internal sealed class Panel(Client client) : EnbChatPanel(client)
    {
        public readonly List<Page> Pages = [];
        /// <summary>The client's own windows, not those that stand for them.</summary>
        public bool Real;
        internal override EnbInterfaceWindow? MakePage(EnbChatPage page, int what, bool fromChat)
        {
            if (Real) return base.MakePage(page, what, fromChat);
            Pages.Add(new Page(client, $"{page} {what} {fromChat}"));
            return Pages[^1];
        }
    }

    internal sealed class Stage : IDisposable
    {
        public readonly Rig Rig;
        public readonly Client Client;
        public readonly Cockpit Cockpit = new();
        public readonly View View = new();
        public readonly List<string> Sounds = [];
        private readonly IEnbControlKeys? _keys = EnbChatGadget.Keys;
        private readonly (EnbInputEvent, uint) _event = (EnbGadget.LastEvent, EnbGadget.EventFlags);
        private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _sound = EnbRslSoundSystem.LoadAudioResource;
        private readonly Action<uint, uint, int>? _fails = EnbClientGameObject.ReportFailIfTriggered;
        public Panel Panel;
        private readonly Station _station = new();

        /// <summary>The view that is shown is that of a station, or the main one again; the client does that when the player docks (00742530).</summary>
        public void Dock(bool on)
        {
            Client.CockpitView135C = on ? _station : null;
            Client.ActiveView1350 = on ? _station : View;
        }

        public Stage(Rig rig, params string[] on)
        {
            Rig = rig;
            rig.Pass(10);
            EnbClientGameObject.ReportFailIfTriggered = EnbRetailReport.ReportFailIfTriggered;
            Client = new Client { FrameTime = 1000, PlayerObjectId = 9, ShipObjectId = 9, Options = EnbStarMapPipTests.Options(), MainView1354 = new EnbMainView { Interface1D0 = Cockpit }, Camera = new Camera() };
            Client.LocalPlayer.Initialize(9);
            Client.Connection1124 = EnbPacketCacheConnection.Create(EnbConnection.CreateNothing());
            for (int i = 0; i < EnbChatPanel.Places; i++) Client.Options.FindBoolean(EnbChatPanel.PlaceOption(i))->Value = on.Contains(s_places[i]) ? (byte)1 : (byte)0;
            foreach (var name in new[] { "Chat_Tell", "Channel_Private", "Chat_Errors_IC", "Chat_Errors_System", "Chat_Warnings" }) Client.Options.FindBoolean(Encoding.ASCII.GetBytes(name))->Value = 1;
            Assert.True(EnbControlKeysManager.Add(Client, rig.Files));
            EnbChatGadget.Keys = EnbControlKeysManager.Instance;
            View.Client4C = Client;
            View.InitializeClientViewRenderResources();
            Client.ActiveView1350 = View;
            EnbGadget.EventFlags = 0;
            EnbRslSoundSystem.LoadAudioResource = (name, _) =>
            {
                Sounds.Add(Encoding.ASCII.GetString(name));
                return null;
            };
            rig.Said.Clear();
            Panel = Make();
        }

        public Panel Make(bool open = true)
        {
            var panel = new Panel(Client);
            Client.ChatPanel = panel;
            panel.Load();
            panel.SetView(View, open);
            return panel;
        }

        public static void Free(Panel panel)
        {
            panel.SetView(null, false);
            panel.Release();
        }

        public void Frame(uint milliseconds = 16)
        {
            Rig.Pass(milliseconds);
            var sort = new EnbLocalInterfaceSort(Panel);
            Panel.Step();
            Panel.Window138?.Step();
            sort.Close();
        }

        /// <summary>The newest lines, the last one last.</summary>
        public string[] Lines(int count)
        {
            var lines = new string[count];
            for (int i = 0; i < count; i++) lines[count - 1 - i] = Encoding.Latin1.GetString(Panel.Log13C!.FromNewest((uint)i, out int kind, out _).Span) + "|" + kind;
            return lines;
        }

        public string Destination => Rig.TextOf(Panel.Window138!.DestinationTextE0!);

        public string[] Texts(int menu)
        {
            var box = Panel.MenusC0[menu]!;
            var texts = new List<string>();
            for (int i = 0; box.GetText(i).Length > 1; i++) texts.Add(Encoding.ASCII.GetString(box.GetText(i)[..^1]));
            return [.. texts];
        }

        /// <summary>The player opens a menu and takes that text.</summary>
        public void Choose(int menu, string text)
        {
            Assert.True(Panel.OnAction(8 + menu));
            int at = Array.IndexOf(Texts(menu), text);
            Assert.True(at >= 0, text);
            Panel.MenusC0[menu]!.Select(at);
        }

        public EnbClientGameObject Add(uint id, byte type)
        {
            var obj = EnbClientGameObject.Create(Client, type, id);
            Client.AddGameObject(obj);
            Rig.Said.Clear(); // its tree
            return obj;
        }

        public EnbClientAvatarObject Person(uint id, string name, int gender = 0)
        {
            var data = EnbClientAvatarData.CreateDefault(0, 0, gender);
            data.Bytes.AsSpan(0xD4, 0x14).Clear();
            Encoding.ASCII.GetBytes(name).CopyTo(data.Bytes.AsSpan(0xD4));
            var person = new EnbClientAvatarObject(data, 1, 1, null);
            Client.Avatars.Set(id, person);
            Rig.Said.Clear();
            return person;
        }

        public void SetGuild(int rank) => ((EnbShipAuxData*)Client.FindClientObjectByObjectId(9)!.AuxDataTree)->GuildRank.Value = (EnbGuildRank)rank;

        public void SetGroup(byte* name)
        {
            var group = &((EnbLocalPlayerAuxData*)Client.LocalPlayer.Player)->GroupInfo;
            group->Object.Property.State = 1;
            var own = &((EnbGroupMemberAuxData*)group->Members.Begin[1])->Name; // a text of the tree is a block of the C runtime, which goes with the tree
            EnbRuntimeHeap.Free(own->Value);
            own->Value = name == null ? null : EnbRuntimeHeap.StrDup(name);
        }

        public void Dispose()
        {
            Free(Panel);
            Client.ChatPanel = null;
            Client.ActiveView1350 = null;
            Client.MainView1354 = null;
            EnbConnection.Delete((EnbConnection*)Client.Connection1124);
            Client.Connection1124 = null;
            View.ReleaseClientViewRenderResources();
            View.Destroy();
            Client.DeleteGameObjects();
            Client.LocalPlayer.Destroy();
            (EnbGadget.LastEvent, EnbGadget.EventFlags) = _event;
            EnbControlKeysManager.Remove(Client);
            EnbControlKeysManager.Forget();
            EnbChatGadget.Keys = _keys;
            EnbRslSoundSystem.LoadAudioResource = _sound;
            EnbClientGameObject.ReportFailIfTriggered = _fails;
        }
    }

    private static bool Hidden(EnbChatPanel panel, string name)
    {
        var part = panel.Model84!.GetSubObjectByName(name)!;
        bool hidden = part.IsHidden();
        part.ReleaseRef();
        return hidden;
    }

    internal static void Give(string text, Action<nint> to)
    {
        fixed (byte* bytes = Encoding.ASCII.GetBytes(text + "\0")) to((nint)bytes);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void Its_parts_are_in_the_installed_model() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast", "Local", "General", "Market");
        var panel = s.Panel;
        Assert.Empty(rig.Said); // every part, text, tooltip, picture, bone and key
        foreach (var button in panel.ButtonsA8) Assert.NotNull(button);
        Assert.NotNull(panel.Cockpit114);
        Assert.True(panel.Lamp258!.GetContainer() is not null && panel.Lamp258.IsHidden());
        Assert.Equal((true, 1), (panel.Open7C, panel.Keys4C.Count > 0 ? 1 : 0));
        Assert.True(panel.Window138!.Open7C);
        Assert.False(panel.Reply1E8!.Open7C);
        Assert.Equal((false, true), (panel.ButtonsA8[3]!.IsEnabled(), panel.ButtonsA8[2]!.IsEnabled()));
        Assert.NotNull(panel.ButtonsA8[2]!.GetTexture());
        Assert.Equal(panel.ButtonsA8[4]!.Sort0C - 1, panel.ButtonsA8[5]!.Sort0C);
        Assert.Equal((panel.ButtonsA8[5]!.Sort0C - 1, panel.ButtonsA8[5]!.Sort0C - 1), (panel.ButtonsA8[0]!.Sort0C, panel.ButtonsA8[1]!.Sort0C));
        Assert.Equal(["Set Channels", "Set Messages", "Ignore List", "Reply List", "Private Channel", "---------------------", "-send to:-", "Broadcast", "Local", "General", "Market"], s.Texts(0));
        Assert.Equal(["Find / Leave", "Friends List", "Guild Info"], s.Texts(1));
        Assert.Equal(["Camera", "Control", "Interface", "Graphics", "Sound", "Chat Font", "Credits"], s.Texts(2));
        Assert.Equal(["Commands", "Get Help", "Self Help", "Captain's Log"], s.Texts(3));
        Assert.Equal(["Loop", "Dive", "Barrel Left", "Barrel Right", "Spin Left", "Spin Right", "Wing Wave"], s.Texts(4));
        foreach (var menu in panel.MenusC0) Assert.Equal((true, true), (menu!.IsMenu114, menu.Open7C));
        panel.Close();
        Assert.Equal((false, false, 0), (panel.Open7C, panel.Window138.Open7C, panel.Keys4C.Count));
        panel.SetView(s.View, true); // the same view: nothing
        Assert.False(panel.Open7C);
        panel.Open();
        Assert.True(panel.Window138.Open7C);
        Assert.False(panel.OnAction(7));
        // A menu stands on the place for all lines, and its list comes out with the frames.
        var menu0 = panel.MenusC0[0]!;
        s.Client.Options!.FindString("Channel_Label"u8)->Value.AssignManaged("Market");
        s.Client.Options.FindInteger("Chat_Default_Channel"u8)->Value = 5;
        Stage.Free(panel);
        panel = s.Panel = s.Make();
        menu0 = panel.MenusC0[0]!;
        Assert.True(panel.OnAction(8));
        Assert.Equal("Market\0", Encoding.ASCII.GetString(menu0.GetText(menu0.SelectedE0)));
        menu0.OnAction(1);
        for (int i = 0; i < 100; i++) s.Frame();
        Assert.Equal(EnbComboBox.Way.Open, menu0.StateC8);
        Assert.False(panel.OnAction(13));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_first_frame_asks_for_the_channels() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast", "General", "New Players", "Enforcers");
        s.Client.Options!.FindBoolean("RestrictedStatus"u8)->Value = 0;
        s.Frame();
        Assert.Equal(["6 General| |", "6 New Players| |", "6 Enforcers| |", "29 -|-|"], s.Client.Asked);
        s.Frame();
        Assert.Equal(4, s.Client.Asked.Count);
        s.Client.Asked.Clear();
        s.Client.Options.FindBoolean("RestrictedStatus"u8)->Value = 1;
        foreach (var name in new[] { "Channel_General", "Channel_Newbie", "Channel_Enforcers" }) s.Client.Options.FindBoolean(Encoding.ASCII.GetBytes(name))->Value = 0;
        Stage.Free(s.Panel);
        s.Panel = s.Make();
        s.Frame();
        Assert.Equal(["28 -|-|"], s.Client.Asked);

        // The lamp.
        var panel = s.Panel;
        s.Client.Asked.Clear();
        var seen = new List<bool>();
        for (int i = 0; i < 12; i++)
        {
            s.Client.Trouble(true);
            s.Frame(125);
            seen.Add(!panel.Lamp258!.IsHidden());
        }
        Assert.Equal([false, false, false, false, true, true, true, true, false, false, false, false], seen); // above half a second, not at it
        s.Client.Trouble(true);
        while (panel.Lamp258!.IsHidden()) s.Frame(125);
        s.Client.Trouble(false);
        Assert.True(panel.Lamp258.IsHidden());
        s.Frame(600);
        Assert.Equal((false, true), (panel.IsTrouble25C, panel.Lamp258!.IsHidden()));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_window_of_the_lines_changes_and_keeps_them() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        var panel = s.Panel;
        int Option() => s.Client.Options!.FindInteger("DefaultChatWindow"u8)->Value;
        int first = panel.Kind134;
        Assert.Equal(first, Option());
        s.Client.AddChatMessage(9, "a line of a player"u8, false);
        var seen = new HashSet<int>();
        uint listeners = EnbSignalMap.Windows.Count;
        for (int i = 0; i < 4; i++)
        {
            var before = panel.Window138!;
            var picture = panel.ButtonsA8[2]!.GetTexture();
            s.Panel.OnAction(3);
            Assert.NotSame(before, panel.Window138);
            Assert.NotSame(picture, panel.ButtonsA8[2]!.GetTexture());
            Assert.Equal((listeners, 1), (EnbSignalMap.Windows.Count, EnbSignalMap.Windows.SlotCount(panel.Window138!.Key)));
            Assert.Equal((panel.Kind134, panel.Kind134 - 1, true), (Option(), panel.Window138!.KindE8, panel.Window138.Open7C));
            Assert.Equal(panel.Kind134 == 1 ? 1 : 2, panel.Window138.PanesA8.Length);
            Assert.Equal((1, "Broadcast:"), (panel.Window138.PanesA8[0].Lines18.Count, s.Destination));
            seen.Add(panel.Kind134);
        }
        Assert.Equal((3, first % 3 + 1), (seen.Count, panel.Kind134));
        EnbGadget.EventFlags = 0x20;
        panel.OnAction(3);
        Assert.Equal((first % 3 + 1, true), (panel.Kind134, panel.Window138!.HiddenE4));
        EnbGadget.EventFlags = 0;
        // The same three once more keep the picture no longer; a chat that is shut gets a window that is.
        var texture = panel.ButtonsA8[2]!.GetTexture()!;
        int kept = texture.RefCount;
        for (int i = 0; i < 3; i++) panel.OnAction(3);
        Assert.Same(texture, panel.ButtonsA8[2]!.GetTexture());
        Assert.Equal(kept, panel.ButtonsA8[2]!.GetTexture()!.RefCount);
        Assert.Same(panel, panel.Window138.Local78);
        panel.Close();
        for (int i = 0; i < 3; i++)
        {
            panel.OnAction(3);
            Assert.False(panel.Window138!.Open7C);
        }
        panel.Open();
        Assert.True(panel.Window138!.Open7C);
        // A window of the fonts goes with the change.
        s.Choose(2, "Chat Font");
        Assert.Equal("Fonts " + (panel.Kind134 == 1 ? 1 : 2) + " True", panel.Pages[^1].Name);
        panel.OnAction(3);
        Assert.Equal((null, "load open gone"), (panel.PageF8, panel.Pages[^1].Did));
        s.Choose(1, "Friends List");
        panel.OnAction(3);
        Assert.NotNull(panel.PageF8);
        // A number that is none.
        Stage.Free(panel);
        s.Client.Options!.FindInteger("DefaultChatWindow"u8)->Value = 77;
        s.Panel = s.Make();
        Assert.Equal((1, 1), (s.Panel.Kind134, Option()));
        Assert.Empty(rig.Said);
        Stage.Free(s.Panel);
        s.Client.Options.FindInteger("DefaultChatWindow"u8)->Value = 0;
        s.Panel = s.Make();
        Assert.Equal((0, null), (s.Panel.Kind134, s.Panel.Window138));
        Assert.Equal(["2404", "2420"], rig.Said);
        Assert.True(s.Panel.SelectChannel(3)); // no window, no question
        rig.Said.Clear();
        s.Frame();
        s.Client.AddChatMessage(9, "nowhere to be seen"u8, false);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_person_who_speaks() => EnbCharacterViewTests.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        var panel = s.Panel;
        var pip = panel.Person110!;
        string Name() => Rig.TextOf(EnbAttachedTexts.Instance!.Get("avatar_name_TSI05B\0"u8, panel.Model84)).Trim(); // without a text the element shows a space
        (bool, bool, bool, bool) Parts() => (Hidden(panel, "FRAME_DETAIL"), Hidden(panel, "RESIZE_MIN01"), Hidden(panel, "FRAME_DETAIL_MI"), Hidden(panel, "RESIZE_MAX01"));
        s.Add(9, 1);
        s.Add(20, 1);
        s.Add(21, 1);
        s.Person(20, "Ann");
        var bob = s.Person(21, "Bobbobbobbobbobbobbo"); // no end: 0x14 letters
        s.Frame();
        Assert.Equal(((true, true, true, true), "", 0u, false), (Parts(), Name(), panel.Target118, panel.ButtonsA8[4]!.IsEnabled()));

        // The player's target.
        panel.SetTarget(20, true);
        s.Frame();
        Assert.Equal((20u, 20u, 1, "Ann"), (panel.Target118, panel.Kept11C, pip.Person2C!.F204, Name()));
        Assert.Equal(((false, false, true, true), false), (Parts(), panel.Cockpit114!.IsHidden()));
        Assert.Equal((true, false, true), (panel.ButtonsA8[1]!.IsEnabled(), panel.ButtonsA8[0]!.IsEnabled(), panel.ButtonsA8[4]!.IsEnabled()));
        Assert.Equal((false, true), (panel.ButtonsA8[1]!.Object30!.IsHidden(), panel.ButtonsA8[0]!.Object30!.IsHidden()));

        // In a station nobody comes.
        s.Dock(true);
        panel.SetTarget(21, true);
        Assert.Equal(20u, panel.Target118);
        s.Dock(false);

        // Another one speaks, and when he has finished the target is there again.
        ((EnbNext.Engine.Packets.IEnbServerChat)panel).SetSpeaker(21);
        s.Frame();
        Assert.Equal((21u, 20u, 2, "Ann", "Bobbobbobbobbobbobbo"), (panel.Target118, panel.Kept11C, bob.F204, Name(), Encoding.ASCII.GetString(panel.PersonName[..^1]))); // the name below stays the target's (retail)
        Assert.Same(bob, pip.Person2C);
        bob.SetF204(0);
        s.Frame();
        Assert.Equal((20u, 20u), (panel.Target118, panel.Kept11C));
        s.Frame();
        Assert.Same(s.Client.FindAvatar(20), pip.Person2C);

        // Small: no picture, and the name stays.
        s.Sounds.Clear();
        panel.OnAction(2);
        Assert.Equal(("TextClick01.wav vidscreen_1.wav", false), (string.Join(" ", s.Sounds), panel.Large120));
        s.Frame();
        Assert.Equal(((true, true, false, false), true, (EnbClientAvatarObject?)null), (Parts(), panel.Cockpit114.IsHidden(), pip.Person2C));
        Assert.Equal((false, true, false), (panel.ButtonsA8[1]!.IsEnabled(), panel.ButtonsA8[0]!.IsEnabled(), panel.ButtonsA8[4]!.IsEnabled()));
        Assert.Equal((true, false), (panel.ButtonsA8[1]!.Object30!.IsHidden(), panel.ButtonsA8[0]!.Object30!.IsHidden()));
        panel.OnAction(1);
        s.Frame();
        Assert.Equal(((false, false, true, true), 20u), (Parts(), panel.Target118));
        Assert.NotNull(pip.Person2C);

        // The view's own target is one that stays, whoever tells it.
        s.Cockpit.ShownTarget = s.Client.FindClientObjectByObjectId(21);
        panel.SetTarget(21, false);
        Assert.Equal((21u, 21u, 1), (panel.Target118, panel.Kept11C, bob.F204));
        s.Frame();
        Assert.Equal("Bobbobbobbobbobbobbo", Name()); // a new target has its name
        s.Cockpit.ShownTarget = null;
        s.Client.RemoveGameObject(21);
        rig.Said.Clear();
        s.Frame();
        Assert.Equal((0u, 0u, "", (true, true, true, true)), (panel.Target118, panel.Kept11C, Name(), Parts()));
        panel.SetTarget(20, true);
        panel.SetTarget(0, false);
        Assert.Equal((0u, 0u), (panel.Target118, panel.Kept11C));
        s.Frame();
        Assert.Equal("", Name());

        // Somebody speaks and there is no target: he goes when he has finished.
        var ann = s.Client.FindAvatar(20)!;
        panel.SetTarget(20, false);
        s.Frame();
        Assert.Equal((20u, 0u, 2, "Ann"), (panel.Target118, panel.Kept11C, ann.F204, Name()));
        ann.SetF204(0);
        s.Frame();
        Assert.Equal((0u, "", (EnbClientAvatarObject?)null), (panel.Target118, Name(), pip.Person2C));

        // What the server asks.
        Assert.True(panel.ButtonsA8[3]!.Object30!.IsHidden());
        panel.Ask(true, "Join the group?\0"u8);
        Assert.False(panel.ButtonsA8[3]!.Object30!.IsHidden());
        Assert.Equal((true, true, "Join the group?"), (panel.IsAsking264, panel.ButtonsA8[3]!.IsEnabled(), Rig.TextOf(EnbAttachedTexts.Instance!.Get("message_TSI05B\0"u8, panel.Model84))));
        s.Client.Asked.Clear();
        panel.OnAction(4);
        Assert.Equal(("yes", false), (string.Join(" ", s.Client.Asked), panel.ButtonsA8[3]!.IsEnabled()));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_frame_makes_nothing_and_a_hundred_of_them_leave_nothing() => EnbCharacterViewTests.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast", "Local", "General");
        s.Add(9, 1);
        s.Add(20, 1);
        s.Person(20, "Ann");
        s.Panel.SetTarget(20, true);
        s.Panel.SetTrouble(true);
        for (int i = 0; i < 100; i++) s.Frame();
        EnbAllocations.None(300, () => s.Frame());
        s.Panel.OnAction(2);
        s.Frame();
        EnbAllocations.None(300, () => s.Frame());
        void Line()
        {
            s.Client.AddChatMessage(9, "a line of a player, which comes, scrolls and leaves"u8, false);
            s.Frame();
        }
        for (int i = 0; i < 300; i++) Line();
        EnbAllocations.None(300, Line);
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        for (int i = 0; i < 100; i++) Line();
        Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        Stage.Free(s.Panel);
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        (uint, int, int, int, int) before = default;
        for (int i = 0; i < 130; i++)
        {
            s.Panel = s.Make(i % 2 == 0);
            if (i % 2 == 1) s.Panel.Open();
            s.Panel.SetTarget(20, true);
            s.Panel.SetPrivateChannel("miners"u8);
            s.Panel.OnAction(3);
            s.Frame();
            if (i % 3 == 0) s.Panel.Close();
            Stage.Free(s.Panel);
            var now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), (int)EnbSignalMap.Interface.Count, (int)EnbSignalMap.Windows.Count, (int)s.View.Dispatcher04.Count, EnbHAnimComboEntryPool.TotalCount - EnbHAnimComboEntryPool.FreeCount);
            if (i == 29) before = now;
            else if (i > 29) Assert.True(before == now, $"{i}: {before} {now}");
        }
        Assert.Empty(rig.Said);
        s.Panel = s.Make();
    });
}
