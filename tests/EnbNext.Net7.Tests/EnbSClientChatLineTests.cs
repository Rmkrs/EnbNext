using System.Numerics;
using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What the server asks the player and what his answers do (0074E710, 0074EB00, 0074F5C0, 0074FA30, 0074FEC0, 00750800, 0074EDB0, 007429B0, 00751660, 00750F70), from the packet to the answer, with the client as it makes
/// itself.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSClientChatLineTests : IDisposable
{
    private readonly EnbSClientSequenceTests _globals = new();
    private readonly EnbInputState? _state = EnbInputHandlers.State;
    private readonly List<int> _reports = [];

    public EnbSClientChatLineTests() => EnbInputHandlers.State = new EnbInputState();

    public void Dispose()
    {
        EnbInputHandlers.State = _state;
        _globals.Dispose();
    }

    internal sealed class Client : EnbSClient, IEnbInterfaceClient
    {
        public readonly List<string> Sent = [];
        private static string Text(byte* text) => text == null ? "none" : Encoding.Latin1.GetString(EnbGadget.TextOf(text));
        void IEnbInterfaceClient.SendActionAnswer(uint action, bool yes) => Sent.Add($"action {action} {yes}");
        void IEnbInterfaceClient.SendLine(byte* text, int kind, byte* other) => Sent.Add($"line {Text(text)} {kind} {Text(other)}");
        void IEnbInterfaceClient.SendGuildLeaderAnswer(byte* name, bool yes) => Sent.Add($"leader {Text(name)} {yes}");
        void IEnbInterfaceClient.SendGuildAction(int action, byte* name) => Sent.Add($"guild {action} {Text(name)}");
        void IEnbInterfaceClient.SendGuildRecruitAnswer(bool yes) => Sent.Add($"recruit {yes}");
        void IEnbInterfaceClient.SendBonusPoints(int points) => Sent.Add($"points {points}");
        public void Lose() => IsConnectionLost = true;
    }

    internal void With(Action<Client> body) => EnbSClientSequenceTests.WithClientFiles(() =>
    {
        var client = new Client { FrameTime = 1000, PlayerObjectId = 9, ShipObjectId = 9, Options = EnbSClientSequenceTests.OwnOptions() };
        client.MakeParts();
        client.Connection1124 = EnbPacketCacheConnection.Create(EnbConnection.CreateNothing());
        client.IsLoading = false;
        client.AddGameObject(EnbClientGameObject.Create(client, 1, 9));
        client.SetMode(0);
        for (int i = 0; i < 4; i++) Frame(client);
        var saved = EnbRetailReport.DiagnosticManager;
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _reports.Add(line);
        try { body(client); }
        finally
        {
            EnbRetailReport.DiagnosticManager = saved;
            var connection = client.Connection1124; // until the end: the windows say goodbye
            EnbSClientSequenceTests.EndClient(client);
            EnbConnection.Delete(&connection->Base.Base);
            Assert.Equal(0, client.ActionCount);
        }
    });

    internal static EnbSClient.FrameResult Frame(EnbSClient client)
    {
        var result = client.RunFrame(client.FrameTime + 16, true);
        client.UpdatePicture();
        return result;
    }

    internal static void Packet(EnbSClient client, short opcode, EnbPacketTestFrame body)
    {
        var packet = body.Make(opcode);
        Assert.True(packet->Vt->ProcessPacket(packet, client));
        EnbPacket.Delete(packet);
    }

    internal static void Offer(EnbSClient client, int kind, int id, string text) => Packet(client, 0xBE, new EnbPacketTestFrame().Net(kind, id).Shared(text));
    internal static void End(EnbSClient client, int kind, int id) => Packet(client, 0xBF, new EnbPacketTestFrame().Net(kind, id));

    private static EnbQuestionWindow Question(EnbSClient client) => (EnbQuestionWindow)client.MainView1354!.Object34!;

    // As a click on the answer: its gadget's number comes to the view.
    private static void Choose(EnbSClient client, int answer)
    {
        var e = new EnbInputEvent { Key = (ushort)Question(client).AnswerGadget(answer - 1)!.Number04 };
        client.HandleEvent(ref e);
    }

    internal static string Says(EnbSClient client) => Encoding.Latin1.GetString(Question(client).Name18C) + (Question(client).Open7C ? " open" : "");

    [InstalledRetailFact(windowsOnly: true)]
    public void TheServerAsksAndThePlayerAnswers() => With(client =>
    {
        Offer(client, 0, 5, "Join?");
        Offer(client, 0, 6, "And this?");
        Offer(client, 0, 7, "And that?");
        Assert.Equal(("CONFIRMED_ACTION_DIALOG open", 2), (Says(client), Question(client).WaitingCount));
        Frame(client);
        Assert.Empty(client.Sent);
        Choose(client, 1);
        Frame(client);
        Assert.Equal(["action 5 True"], client.Sent);
        Assert.Equal(("CONFIRMED_ACTION_DIALOG open", 1), (Says(client), Question(client).WaitingCount));
        Choose(client, 2);
        Frame(client);
        Assert.Equal(["action 5 True", "action 6 False"], client.Sent);
        End(client, 0, 7);
        Assert.Equal("", Says(client));
        Frame(client);
        Assert.Equal(2, client.Sent.Count);
        Assert.Empty(_reports);
    });

    /// <summary>A question whose time is over goes when it is the oldest one; until then it waits, and an answer to it is sent all the same.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AQuestionWhoseTimeIsOverGoes() => With(client =>
    {
        for (int id = 5; id < 9; id++) Offer(client, 0, id, "Join?");
        End(client, 0, 6);
        Assert.Equal(("CONFIRMED_ACTION_DIALOG open", 3), (Says(client), Question(client).WaitingCount));
        End(client, 0, 5);      // both go
        Assert.Equal(("CONFIRMED_ACTION_DIALOG open", 1), (Says(client), Question(client).WaitingCount));
        End(client, 0, 8);
        Choose(client, 1);
        Frame(client);
        Assert.Equal(["action 7 True"], client.Sent);       // and the one behind it, which is over, with it
        Assert.Equal("", Says(client));
        Assert.Empty(_reports);

        End(client, 0, 99);     // nothing is asked: it is kept
        Offer(client, 0, 99, "Late?");
        Frame(client);
        Assert.Equal("", Says(client));
        Offer(client, 0, 1, "Again?");
        End(client, 0, 2);
        Choose(client, 1);
        Frame(client);
        Assert.Equal(["action 7 True", "action 1 True"], client.Sent);

        // A question of the same name that the server did not ask.
        Question(client).Ask("CONFIRMED_ACTION_DIALOG"u8, false, "?"u8, 0x140, false, false);
        Frame(client);
        Assert.Equal([0x13B6], _reports);
        _reports.Clear();
        Frame(client);
        Assert.Empty(_reports);
        Choose(client, 1);
        Frame(client);
        Assert.Equal([0x1389], _reports);
        Assert.Equal(2, client.Sent.Count);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuestionOnTheButtonOfTheChat() => With(client =>
    {
        var chat = (EnbChatPanel)client.ChatPanel!;
        IEnbInterfaceClient window = client;
        window.AcceptPending00750800();
        Assert.Empty(client.Sent);
        Offer(client, 1, 5, "Yes?");
        Offer(client, 1, 6, "Yes?");
        Assert.True(chat.IsAsking264);
        Assert.Equal("", Says(client));
        End(client, 1, 6);
        Assert.True(chat.IsAsking264);
        End(client, 1, 5);
        Assert.True(chat.IsAsking264);      // 6 is the oldest now, and is looked at with the next one that ends
        End(client, 1, 77);
        Assert.False(chat.IsAsking264);
        Offer(client, 1, 7, "Yes?");
        Offer(client, 1, 8, "Yes?");
        End(client, 1, 8);
        window.AcceptPending00750800();
        Assert.Equal((false, "action 7 True"), (chat.IsAsking264, Assert.Single(client.Sent)));
        Assert.Empty(_reports);

        chat.Ask(true, "?\0"u8);
        End(client, 1, 77);
        Assert.False(chat.IsAsking264);     // 8 was the oldest one, and over
        Assert.Empty(_reports);
        chat.Ask(true, "?\0"u8);            // nobody asked that
        End(client, 1, 78);
        Assert.Equal((true, 0), (chat.IsAsking264, client.ActionCount));
        Assert.Equal([0x13D1, 0x1440], Then(window.AcceptPending00750800));
        Assert.False(chat.IsAsking264);
        Assert.Single(client.Sent);
        Offer(client, 2, 1, "?");
        End(client, 2, 1);
        Assert.Equal([0x12B5, 0x12BC], Then(() => { }));

        List<int> Then(Action act)
        {
            act();
            List<int> said = [.. _reports];
            _reports.Clear();
            return said;
        }
    });

    /// <summary>What is over goes out of both lists, by itself or with the answer, and nothing else does.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void NothingIsKeptOfWhatIsAnswered() => With(client =>
    {
        // Two are over before the first one is; the third of them stays over until its turn.
        for (int id = 5; id < 9; id++) Offer(client, 0, id, "Join?");
        End(client, 0, 6);
        End(client, 0, 8);
        End(client, 0, 5);
        Assert.Equal(("CONFIRMED_ACTION_DIALOG open", 3), (Says(client), client.ActionCount));      // 7 and 8, and that 8 is over
        Choose(client, 1);
        Frame(client);
        Assert.Equal(("", 0, "action 7 True"), (Says(client), client.ActionCount, Assert.Single(client.Sent)));

        // It is over while another question stands before it, and the player answers it before the client has looked.
        Question(client).Ask("YES_NO"u8, false, "?"u8, 0x140, false, false);
        Offer(client, 0, 5, "Join?");
        End(client, 0, 5);
        Assert.Equal(("YES_NO open", 2), (Says(client), client.ActionCount));
        Question(client).Close();
        Choose(client, 1);
        Frame(client);
        Assert.Equal(("", 0, "action 5 True"), (Says(client), client.ActionCount, client.Sent[^1]));

        // The same on the button of the chat.
        Offer(client, 1, 7, "Yes?");
        Offer(client, 1, 8, "Yes?");
        End(client, 1, 8);
        client.AcceptPending00750800();
        Offer(client, 1, 9, "Yes?");
        client.AcceptPending00750800();
        Assert.Equal(("action 8 True", 1), (client.Sent[^1], client.ActionCount));
        Assert.Empty(_reports);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsMissingIsReported() => With(client =>
    {
        var view = client.ActiveView1350;
        client.ActiveView1350 = null;
        client.ResetShip1378 = 1;
        Frame(client);
        Assert.Equal([0x2ED, 0x12C4, 0x151F, 0x1372], _reports);
        _reports.Clear();
        client.ActiveView1350 = new Station();
        Offer(client, 0, 5, "?");
        Assert.Equal([0x1299], _reports);
        client.ActiveView1350 = (IEnbPresentedView)client.LoadingView!;
        Offer(client, 0, 5, "?");
        client.ActiveView1350 = null;
        Offer(client, 1, 5, "?");
        End(client, 1, 5);
        Assert.Equal([0x1296, 0x13A4], _reports[^2..]);
        client.ActiveView1350 = view;
        client.ResetShip1378 = 0;
        _reports.Clear();
        var chat = client.ChatPanel;
        client.ChatPanel = null;
        Offer(client, 1, 5, "?");
        End(client, 1, 5);
        client.ChatPanel = chat;
        Assert.Equal([0x13CF], _reports);
        Assert.NotEqual(0, client.ActionCount);      // what is still asked goes with the client
    });

    // The question's name in dialogbox.ini, what is sent for the first answer and for the second one, and whether the open window of the guild asks for its list then.
    private static readonly (string Name, string Yes, string No, bool Asks)[] Guild =
    [
        ("GUILD_LEADER_CONFIRM", "leader Megan True", "leader Megan False", true), ("GUILD_PROMOTE_CONFIRM", "guild 2 Megan", "", true), ("GUILD_NEWLEADER_CONFIRM", "guild 4 Megan", "", true),
        ("GUILD_DEMOTE_CONFIRM", "guild 6 Megan", "", true), ("GUILD_REMOVE_CONFIRM", "guild 8 Megan", "", true), ("GUILD_LEAVE_CONFIRM", "guild 10 Megan", "", false),
        ("GUILD_DISBAND_CONFIRM", "guild 12 Megan", "", false), ("GUILD_RECRUIT_CONFIRM", "recruit True", "recruit False", true), ("GUILD_GM_DISBAND_CONFIRM", "guild 14 Megan", "", false),
        ("GUILD_GM_REMOVE_CONFIRM", "guild 17 Megan", "", false), ("GUILD_GM_PROMOTE_CONFIRM", "guild 19 Megan", "", false), ("GUILD_GM_DEMOTE_CONFIRM", "guild 21 Megan", "", false),
        ("GUILD_GM_RENAME_CONFIRM", "guild 15 ", "", true),
    ];

    private sealed class GuildPage(Client client) : EnbInterfaceWindow(client, 0x84), IEnbServerGuild
    {
        public int Asked;
        bool IEnbServerGuild.Open7C => IsShown;
        public bool IsShown = true;
        public override void Load() { }
        public void AskForList() => Asked++;
        public void ShowMembers(EnbHeapVector<EnbHeapString>* lines) { }
        public void ShowTexts(EnbHeapVector<EnbHeapString>* lines) { }
        public void SetPermissions(uint a, uint b, uint c, uint d) { }
        public void SetRankNames(EnbHeapVector<EnbGuildRankName>* ranks) { }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheAnswersAboutTheGuild() => With(client =>
    {
        var page = new GuildPage(client);
        typeof(EnbChatPanel).GetProperty("PageF8", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(client.ChatPanel, page);
        var rank = &((EnbShipAuxData*)client.GetPlayerObject()!.AuxDataTree)->GuildRank;
        rank->Value = 0;
        client.SetQuestionAbout("Megan"u8);
        foreach (var (name, yes, no, asks) in Guild)
            for (int answer = 1; answer <= 2; answer++)
            {
                client.Sent.Clear();
                page.Asked = 0;
                Question(client).Ask(Encoding.ASCII.GetBytes(name), false, "?"u8, 0x140, false, false);
                Assert.Equal(name + " open", Says(client));
                Frame(client);
                Assert.Empty(client.Sent);
                Choose(client, answer);
                Frame(client);
                Assert.Equal((name, answer, answer == 1 ? yes : no), (name, answer, string.Join("|", client.Sent)));
                Assert.Equal((name, answer, asks && answer == 1 ? 1 : 0), (name, answer, page.Asked));
                Assert.Equal("", Says(client));
            }

        // The end of an action asks too, but not for a window that is closed, and not without a guild.
        page.Asked = 0;
        End(client, 0, 1);
        Assert.Equal(1, page.Asked);
        page.IsShown = false;
        End(client, 0, 1);
        page.IsShown = true;
        rank->Value = (EnbGuildRank)(-1);
        End(client, 0, 1);
        Assert.Equal(1, page.Asked);
        Assert.Empty(_reports);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AShipAsNewAndThePointsForFriends() => With(client =>
    {
        for (int answer = 1; answer <= 2; answer++)
        {
            client.Sent.Clear();
            client.ResetShip1378 = 1;
            Question(client).Ask("YES_NO"u8, false, "?"u8, 0x140, false, false);
            Frame(client);
            Assert.Equal(1, client.ResetShip1378);
            Choose(client, answer);
            Frame(client);
            Assert.Equal(answer == 1 ? ["line /resetship 4 none"] : [], client.Sent);
            Assert.Equal((0, ""), (client.ResetShip1378, Says(client)));

            client.Sent.Clear();
            client.BonusPoints14F4 = 3;
            Question(client).Ask("SPEND_BUDDY_POINTS"u8, false, "?"u8, 0x140, false, false);
            Choose(client, answer);
            Frame(client);
            Assert.Equal(answer == 1 ? ["points 3"] : [], client.Sent);
            Assert.Equal((answer == 1 ? 0 : 3, ""), (client.BonusPoints14F4, Says(client)));
        }

        // Somebody else's question of that name stays with him.
        Question(client).Ask("YES_NO"u8, false, "?"u8, 0x140, false, false);
        Choose(client, 1);
        Frame(client);
        Assert.Equal(("YES_NO open", 1), (Says(client), Question(client).TakeAnswer("YES_NO"u8)));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientEndsWhenThePlayerHasReadThatItIsLost() => With(client =>
    {
        Question(client).Ask("OK"u8, false, "Lost."u8, 0x140, false, false);
        Choose(client, 1);
        Assert.Equal(EnbSClient.FrameResult.GoOn, Frame(client));       // it is not lost
        client.Lose();
        Assert.Equal(EnbSClient.FrameResult.End, Frame(client));
        Assert.Equal((false, ""), (client.IsConnectionLost, Says(client)));
        client.Lose();
        Assert.Equal((EnbSClient.FrameResult.GoOn, true), (Frame(client), client.IsConnectionLost));
    });

    private sealed class Station : IEnbCockpitView, IEnbServerStation, IEnbServerRoom
    {
        public readonly List<string> Marked = [];
        public void MarkSpeaker(byte* name, Vector3 colour) => Marked.Add(Encoding.Latin1.GetString(EnbGadget.TextOf(name)) + " " + colour);
        public IEnbServerRoom? Room60 => this;
        public bool Open7C => true;
        public int RoomAC => 0;
        public void PutAvatar(uint id, float orient, Vector3 position, int action) { }
        public void MoveAvatar(uint id, int room) { }
        public void ReplaceAvatar(uint id, EnbAvatarData* looks) { }
        public IEnbServerJobs? Jobs194 => null;
        public IEnbServerAvatarLooks? AvatarLooks19C => null;
        public IEnbServerShipLooks? ShipLooks1A0 => null;
        public void SetLounge(EnbLoungeNpcPacket* packet) { }
        public IEnbCockpitObject174? Object174 => null;
        public void SetPresented(bool presented) { }
        public IEnbClientViewBase? GetClientViewBase() => null;
        public object? GetBoundSceneObject() => null;
        public void UpdateView() { }
        public int Render(bool flag) => 0;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void WhoSpeaksHasTheColourOfTheLine() => With(client =>
    {
        var ship = client.GetPlayerObject()!;
        client.ChatColours13CC[4] = new Vector3(0.25f, 0.5f, 0.75f);
        fixed (byte* known = "Unknown\0"u8, other = "Nobody\0"u8, empty = "\0"u8)      // a ship that has not told its name yet
        {
            client.MarkSpeaker(null, 4);
            client.MarkSpeaker(empty, 4);
            client.MarkSpeaker(other, 4);
            Assert.Equal(0f, ship.TimeLeft174);
            client.MarkSpeaker(known, 4);
            Assert.Equal((2f, new Vector3(0.25f, 0.5f, 0.75f)), (ship.TimeLeft174, ship.Place178));
            var station = new Station();
            client.CockpitView135C = station;
            client.ActiveView1350 = station;
            ship.StartTime174(default);
            client.MarkSpeaker(empty, 4);
            client.MarkSpeaker(other, 4);
            Assert.Equal("Nobody " + client.ChatColours13CC[4], Assert.Single(station.Marked));
            Assert.Equal(default, ship.Place178);
            client.ActiveView1350 = client.MainView1354;
            client.CockpitView135C = null;
        }
    });
}
