using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>What the player types and sends with Enter (0065CCD0, 0074ABC0 and its functions): from the line in the chat that the client made itself to the bytes that go out, and what the chat says to it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbChatCommandTests : IDisposable
{
    private const string Me = "09000000", Start = "14131211";
    internal static readonly List<string> s_sent = [];
    private static bool s_quiet;
    private readonly EnbSClientSequenceTests _globals = new();
    private readonly EnbInputState? _state = EnbInputHandlers.State;
    private readonly IEnbInputHost? _host = EnbInputHandlers.Host;
    private readonly EnbPacketCacheConnectionVt* _vt = (EnbPacketCacheConnectionVt*)NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnectionVt));
    private EnbPacketCacheConnection* _connection;
    private readonly List<int> _reports = [];
    internal List<int> Reports => _reports;

    public EnbChatCommandTests()
    {
        EnbInputHandlers.State = new EnbInputState();
        s_sent.Clear();
        s_quiet = false;
    }

    public void Dispose()
    {
        EnbInputHandlers.State = _state;
        EnbInputHandlers.Host = _host;
        _globals.Dispose();
        NativeMemory.Free(_vt);
    }

    private static bool Send(EnbConnection* self, EnbPacket* packet)
    {
        if (s_quiet) return true;
        var envelope = packet->Vt->MakeEnvelope(packet);
        Assert.Equal((envelope->Buffer.Length + 4, envelope->Buffer.Length), (envelope->Size, envelope->Buffer.Capacity));
        s_sent.Add($"{envelope->Opcode:X2} {Convert.ToHexString(new ReadOnlySpan<byte>(envelope->Buffer.Data, envelope->Buffer.Length))}");
        EnbPacketEnvelope.Delete(envelope);
        return true;
    }

    internal sealed class Client : EnbSClient
    {
        public readonly List<string> Said = [];
        public bool Listens;

        public override void AddChatMessage(int kind, byte* text, bool plain)
        {
            if (Listens) Said.Add($"{kind:X}{(plain ? "!" : "")} {Encoding.Latin1.GetString(EnbGadget.TextOf(text))}");
            base.AddChatMessage(kind, text, plain);
        }
    }

    /// <summary>A client that made itself, with a connection that writes down what goes out (<see cref="s_sent"/>).</summary>
    internal void With(Action<Client> body) => EnbSClientSequenceTests.WithClientFiles(() =>
    {
        // The connection of the client with a line that ends here.
        _connection = EnbPacketCacheConnection.Create(EnbConnection.CreateNothing());
        *_vt = *(EnbPacketCacheConnectionVt*)_connection->Base.Base.Vt;
        _vt->Base.SendPacket = &Send;
        _connection->Base.Base.Vt = &_vt->Base;
        var client = new Client { FrameTime = 1000, PlayerObjectId = 9, ShipObjectId = 9, StartId1138 = 0x11121314, Options = EnbSClientSequenceTests.OwnOptions(), Connection1124 = _connection };
        client.MakeParts();
        client.IsLoading = false;
        client.AddGameObject(EnbClientGameObject.Create(client, 1, 9));
        client.SetMode(0);
        for (int i = 0; i < 4; i++) Frame(client);
        s_sent.Clear();
        client.Listens = true;
        var saved = EnbRetailReport.DiagnosticManager;
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _reports.Add(line);
        try { body(client); }
        finally
        {
            EnbRetailReport.DiagnosticManager = saved;
            EnbSClientSequenceTests.EndClient(client);
            EnbConnection.Delete(&_connection->Base.Base);
        }
    });

    internal static EnbSClient.FrameResult Frame(EnbSClient client)
    {
        var result = client.RunFrame(client.FrameTime + 16, true);
        client.UpdatePicture();
        return result;
    }

    private static EnbChatPanel Chat(EnbSClient client) => (EnbChatPanel)client.ChatPanel!;
    private static byte[] Z(string text) => Encoding.Latin1.GetBytes(text + "\0");

    // The line is in the box of the chat, and Enter is pressed: what went out, and what the chat said.
    private static (string[] Sent, string[] Said) Type(Client client, string line)
    {
        s_sent.Clear();
        client.Said.Clear();
        var input = Chat(client).Input140!;
        input.SetActive(true);
        fixed (byte* text = Z(line)) input.SetText(text, false);
        var e = new EnbInputEvent { Key = 0xD };
        Assert.True(input.OnEvent(ref e, 0.5f, 0.5f, 0x100));
        Assert.False(input.Active3C);
        return ([.. s_sent], [.. client.Said]);
    }

    private static void Goes(Client client, string line, params string[] packets)
    {
        var (sent, said) = Type(client, line);
        Assert.Equal((line, string.Join("\n", packets), ""), (line, string.Join("\n", sent), string.Join("\n", said)));
    }

    private static void Says(Client client, string line, params string[] lines)
    {
        var (sent, said) = Type(client, line);
        Assert.Equal((line, string.Join("\n", lines), ""), (line, string.Join("\n", said), string.Join("\n", sent)));
    }

    private static string Hex(string text) => Convert.ToHexString(Encoding.Latin1.GetBytes(text));
    private static string Size(int length) => Convert.ToHexString(BitConverter.GetBytes((short)length));
    // 0x33 and 0xA3 as EnbOutgoingPacketTests has them.
    private static string Line(string text, int kind) => $"33 {Me}{kind:X2}{Size(text.Length + 1)}{Hex(text)}000000";
    private static string Asked(int what, string player = "", string channel = "", string text = "", string entries = "")
        => $"A3 {Start}{what:X2}000000{Size(player.Length)}{Hex(player)}{Size(channel.Length)}{Hex(channel)}{Size(text.Length)}{Hex(text)}{Convert.ToHexString(BitConverter.GetBytes(entries.Length / 2))}{entries}";
    private static string Action(int action, uint target) => $"2C {Me}{Convert.ToHexString(BitConverter.GetBytes(action))}{Convert.ToHexString(BitConverter.GetBytes(target))}00000000";

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatTheClientAsksTheServerForInThePlayersName() => With(client =>
    {
        // The group: the whole word.
        Says(client, "/group invite", "11 Cannot invite - no target.");
        Says(client, "/group kick", "11 Target required.");
        Goes(client, "/group accept", Action(11, 9));
        Goes(client, "/group refuse", Action(12, 9));
        Goes(client, "/group disband", Action(13, 9));
        Goes(client, "/group remove", Action(14, 9));
        client.AddGameObject(EnbClientGameObject.Create(client, 1, 0x4D));
        ((EnbCockpitWindow)client.MainView1354!.Interface1D0!).ScannerD4!.SetTarget(client.FindClientObjectByObjectId(0x4D));
        Assert.Equal(0x4Du, client.GetMainViewTarget()?.ObjectId);
        _reports.Clear();      // the scanner says what this object, which is nothing, does not have
        Goes(client, "/group invite", Action(10, 0x4D));
        Goes(client, "/group kick", Action(15, 0x4D));
        Says(client, "/group help", "6 Usage: /group [invite | accept | refuse | disband | kick | help]", "6 For commands that need an object to act on, the target is used.");
        Goes(client, "/group", Line("/group", 4));
        Goes(client, "/group Accept", Line("/group Accept", 4));
        Goes(client, "/chatter ignore Bo", Line("/chatter ignore Bo", 4));

        // What a ship can do: the first letters.
        foreach (var (word, kind) in new[] { ("wave", 0), ("loop", 1), ("dive", 2), ("roll", 3), ("rightroll", 3), ("leftroll", 4), ("spin", 5), ("rightspin", 5), ("leftspin", 6), ("spinning round", 5) })
            Goes(client, "/" + word, $"A1 00000009{kind:X2}000000");
        Goes(client, "/Wave", Line("/Wave", 4));

        // One word, in any case.
        foreach (string word in new[] { "/beacon", "/BEACON" }) Goes(client, word, "8E 0000000901");
        Goes(client, "/beacon off", "8E 0000000900");
        Goes(client, "/beacon of", Line("/beacon of", 4));
        Goes(client, "/rescue", "8F 00000009");
        Assert.False(client.AsksForTow13C1);
        Goes(client, "/g a word", Line("a word", 1));
        Goes(client, "/GU a word", Line("a word", 2));
        Goes(client, "/G a word", Line("/G a word", 4));

        // What nobody here knows goes to the server as it is.
        Goes(client, "/gc list all", Line("/gc list all", 4));
        Goes(client, "/starbase reset", Line("/starbase reset", 4));
        Goes(client, "/art name", Line("/art name", 4));
        Assert.Empty(_reports);

        client.Connection1124 = null;
        fixed (byte* line = Z("/group accept")) Assert.False(client.RunCommand34(line));
        client.Connection1124 = _connection;
        Assert.Equal(0xAC1, Assert.Single(_reports));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatTheChatServerIsAsked() => With(client =>
    {
        foreach (var (line, packet) in new[]
        {
            ("channel Den create", Asked(4, "", "Den")), ("channel Den remove", Asked(5, "", "Den")), ("channel Den enter", Asked(6, "", "Den")), ("channel Den enter key", Asked(6, "", "Den", "key")),
            ("channel Den exit", Asked(7, "", "Den")), ("channel Den say a  word ", Asked(0, "", "Den", "a  word ")), ("channel Den ban Bo", Asked(0xE, "Bo", "Den")), ("channel Den unban Bo", Asked(0xF, "Bo", "Den")),
            ("channel Den gag Bo", Asked(0x10, "Bo", "Den")), ("channel Den ungag Bo", Asked(0x11, "Bo", "Den")), ("channel Den invite Bo", Asked(0xC, "Bo", "Den")), ("channel Den uninvite Bo", Asked(0xD, "Bo", "Den")),
            ("channel Den kick Bo", Asked(0x14, "Bo", "Den")), ("channel Den owner Bo", Asked(0x12, "Bo", "Den")), ("channel Den unowner Bo", Asked(0x13, "Bo", "Den")), ("channel Den members", Asked(0x1B, "", "Den")),
            ("channel Den access open", Asked(0x15, "", "Den", "open")), ("channel Den password key", Asked(0x16, "", "Den", "key")),
            ("tell Bo a  word", Asked(1, "Bo", "", "a  word")), ("all a word", Asked(3, "", "", "a word")), ("ignore Bo Reed", Asked(0xA, "Bo Reed")), ("unignore Bo", Asked(0xB, "Bo")), ("friend Bo", Asked(8, "Bo")), ("unfriend Bo", Asked(9, "Bo")),
            ("gmgag Bo", Asked(0x1F, "Bo")), ("gmungag Bo", Asked(0x20, "Bo")), ("list ignores", Asked(0x17)), ("list friends", Asked(0x18)), ("list channels", Asked(0x19)), ("  list   all_channels", Asked(0x1A)),
        }) Goes(client, "/chat " + line, packet);

        // A word that is missing or wrong is no command, and goes out as it is.
        foreach (string line in new[]
        {
            "", " ", " channel", " channel Den", " channel Den dance", " channel Den say", " channel Den ban", " channel Den access", " channel Den password", " tell", " tell Bo", " all", " ignore", " unfriend", " gmgag", " list", " list all",
            " dance", " Help", "ter", " Channel Den create",
        }) Goes(client, "/chat" + line, Line("/chat" + line, 4));

        var (sent, said) = Type(client, "/chat help");
        Assert.Empty(sent);
        Assert.Equal(26, said.Length);
        Assert.Equal(("17 /chat tell PERSON TEXT...", "17 /chat list all_channels", "17 /chat channel CHANNEL ban\tPERSON", "17 /chat channel CHANNEL members"), (said[0], said[7], said[17], said[25]));
        Assert.Empty(_reports);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatTheClientDoesItself() => With(client =>
    {
        foreach (string word in new[] { "/camp", "/CAMPING", "/cam" }) Says(client, word, "11 Unable to camp - insufficient marshmallows.");
        Says(client, "/fps", "17 FPS reporting enabled.");
        Assert.Equal((1, true), (client.DebugPage14EC, client.Byte1155));
        Says(client, "/fpsx", "17 FPS reporting disabled.");
        Assert.Equal((0, false), (client.DebugPage14EC, client.Byte1155));
        client.DebugPage14EC = 3;
        Says(client, "/fps", "17 FPS reporting enabled.");
        Says(client, "/fps", "17 FPS reporting disabled.");

        Says(client, "/Self Tag On", "17 Your own avatar name tag will now be displayed.");
        Assert.True(client.Options!.GetBoolean("Show_Self_Name"u8));
        Says(client, "/self tag off", "17 Your own avatar name tag will now be hidden.");
        Assert.False(client.Options!.GetBoolean("Show_Self_Name"u8));
        Says(client, "/self tag on", "17 Your own avatar name tag will now be displayed.");
        Assert.True(client.Options!.GetBoolean("Show_Self_Name"u8));
        Says(client, "/deco");
        static int Loaded()
        {
            int loaded = 0;
            foreach (var texture in EnbW3DAssetManager.Instance!.WalkTextures()) if (texture.Loaded) loaded++;
            return loaded;
        }
        int before = Loaded();
        Assert.NotEqual(0, before);
        Says(client, "/texture_flush", "0 TEXTURES FLUSHED");
        Assert.InRange(Loaded(), 0, before - 1);
        Goes(client, "/Texture_flush", Line("/Texture_flush", 4));
        Assert.Empty(_reports);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheLandLosesItsDecorations() => With(client =>
    {
        client.SetMode(1);
        client.EnterSector(-1, 1493);
        var land = client.MainView1354!.Land!;
        Assert.True(land.Field192);
        Says(client, "/deco", "17 Decoration rendering is off.");
        Assert.False(land.Field192);
        Says(client, "/DECO", "17 Decoration rendering is on.");
        Assert.True(land.Field192);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheShipAsNewIsAskedAboutOnce() => With(client =>
    {
        var question = (EnbQuestionWindow)client.MainView1354!.Object34!;
        Goes(client, "/resetship");
        Assert.Equal((1, true, "YES_NO", 0), (client.ResetShip1378, question.Open7C, Encoding.Latin1.GetString(question.Name18C), question.WaitingCount));
        Goes(client, "/resetship");
        Assert.Equal(0, question.WaitingCount);
        var e = new EnbInputEvent { Key = (ushort)question.AnswerGadget(0)!.Number04 };
        client.HandleEvent(ref e);
        Frame(client);
        Assert.Equal((0, false, Line("/resetship", 4)), (client.ResetShip1378, question.Open7C, Assert.Single(s_sent)));
        client.ActiveView1350 = null;
        Goes(client, "/resetship");
        Assert.Equal(0, client.ResetShip1378);
        client.ActiveView1350 = client.MainView1354;
        Assert.Empty(_reports);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ThePlayerLeaves()
    {
        foreach (var (line, ends) in new[] { ("/logoff", false), ("/LOG", false), ("/log c", false), ("/quit", true), ("/Quitting", true) })
            With(client =>
            {
                var input = Chat(client).Input140!;
                Chat(client).Window138!.OpenInput(false);
                fixed (byte* text = Z(line)) input.SetText(text, false);
                var enter = new EnbInputEvent { Key = 0xD };
                EnbInputHandlers.PutEvent(ref enter);
                Assert.Equal((ends, 1, "B9 " + Start), (Frame(client) == EnbSClient.FrameResult.End3, client.LogoffKind138C, Assert.Single(s_sent)));
                Assert.False(input.Active3C);
                Goes(client, "/logoff", "B9 " + Start);
                Assert.Equal(EnbSClient.FrameResult.GoOn, Frame(client));
                Assert.Empty(_reports);
            });
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheColoursOfTheChat() => With(client =>
    {
        string[] usage = ["6 type = context, ooc, broadcast, tell, group, npc, tip, local, guild, general, ooc_channel, new_player, market, private, race, class, echo, error_context, error_ooc, error_system, combat, warning."];
        string[] words = ["context", "ooc", "broadcast", "tell", "group", "npc", "tip", "local", "guild", "general", "ooc_channel", "new_player", "market", "private", "race", "class", "echo", "error_context", "error_ooc", "error_system", "combat", "warning"];
        string[] options = ["Context", "OOC", "Broadcast", "Tell", "Group", "NPC", "Tip", "Local", "Guild", "General_Channel", "OOC_Channel", "Newbie_Channel", "Market_Channel", "Private_Channel", "Race_Channel", "Class_Channel", "Echo", "Error_Context", "Error_OOC", "Error_System", "Combat", "Warning", "Attention", "Debug"];
        Vector3 Kept(int i) => client.Options!.GetVector(Encoding.Latin1.GetBytes("Color_" + options[i]));
        Vector3[] first = [.. options.Select((_, i) => Kept(i))];
        for (int i = 0; i < words.Length; i++)
        {
            var (_, now) = Type(client, $"/setcolor {words[i]} 0.25\t.5 {i / 32f}");
            Assert.StartsWith($"{i:X}! This is the new ", Assert.Single(now));
            var colour = new Vector3(0.25f, 0.5f, i / 32f);
            Assert.Equal((colour, colour), (client.ChatColours13CC[i], Kept(i)));
            var (_, seen) = Type(client, "/seecolor " + words[i].ToUpperInvariant());
            Assert.StartsWith($"{i:X}! This is the current ", Assert.Single(seen));
        }
        Assert.Equal((first[22], first[23]), (Kept(22), Kept(23)));
        Says(client, "/setcolor reply -1 2 1e-1", "3! This is the new tell & reply color.");
        Assert.Equal(new Vector3(0f, 1f, 0.1f), Kept(3));
        Says(client, "/seecolor reply", "3! This is the current tell & reply color.");
        Says(client, "/seecolor race", "E! This is the current race channelmessaging color.");
        Says(client, "/setcolor new_player 0 0 0", "B! This is the new player channel messaging color.");

        Vector3[] before = [.. client.ChatColours13CC];
        foreach (string line in new[] { "/setcolor", "/setcolor tell", "/setcolor tell 1", "/setcolor tell 1 1" })
            Says(client, line, ["6 Usage: /setcolor <type> <red> <green> <blue>", .. usage, "6 red, green & blue = numbers between 0.0 to 1.0."]);
        Says(client, "/setcolor tel 1 1 1", ["6! Invalid type specified. No text colors have changed.", "6 Usage: /setcolor <type> <red> <green> <blue>", .. usage, "6 red, green & blue = numbers between 0.0 and 1.0."]);
        Says(client, "/seecolor", ["6 Usage: /seecolor <type>", .. usage]);
        Says(client, "/seecolor tel", ["6! Invalid type specified.", "6 Usage: /seecolor <type>", .. usage]);
        Assert.Equal(before, client.ChatColours13CC);
        Says(client, "/resetcolors", "13 All text colors have been reset to default values.");
        Assert.Equal(first, options.Select((_, i) => Kept(i)));     // 00765BE0 is what the options begin with
        Assert.Equal(first, client.ChatColours13CC);
        Goes(client, "/Setcolor tell 1 1 1", Line("/Setcolor tell 1 1 1", 4));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void HowTheShipsAtTheEdgeAreShown() => With(client =>
    {
        string[] usage = ["6 Usage: /sethud <type> <value>", "6 type = closedist, fardist, minscale", "6 value = between 100 & 20000 for closedist, fardist", "6 value = between 0.25 & 1.0 for minscale"];
        (float, float, float) Now() => (client.Options!.GetFloat("Gutter_Icon_Min_Distance"u8), client.Options.GetFloat("Gutter_Icon_Max_Distance"u8), client.Options.GetFloat("Gutter_Icon_Min_Scale"u8));
        Assert.Equal((1000f, 6000f, 0.5f), Now());
        Says(client, "/sethud closedist", "13 Current HUD closedist value is 1000.");
        Says(client, "/sethud FARDIST", "13 Current HUD fardist value is 6000.");
        Says(client, "/sethud minscale", "13 Current HUD minscale value is 0.50.");
        Says(client, "/sethud closedist 100", "13 HUD closedist value is now set at 100.");
        Says(client, "/sethud closedist 5999.5", "13 HUD closedist value is now set at 5999.");
        Assert.Equal((5999.5f, 6000f, 0.5f), Now());
        Says(client, "/sethud closedist 6000", "13 closedist must be less than fardist. Current fardist is 6000.");
        Says(client, "/sethud fardist 5999.5", "13 fardist must be more than closedist. Current closedist is 5999");
        Says(client, "/sethud fardist 20000", "13 HUD fardist value is now set at 20000.");
        Says(client, "/sethud minscale 0.25", "13 HUD minscale value is now set at 0.25");
        Says(client, "/sethud minscale 1", "13 HUD minscale value is now set at 1.00");
        Assert.Equal((5999.5f, 20000f, 1f), Now());
        foreach (string value in new[] { "99.9", "20000.1", "x" })
        {
            Says(client, "/sethud closedist " + value, ["13! closedist value out of range.", .. usage]);
            Says(client, "/sethud fardist " + value, ["13! fardist value out of range.", .. usage]);
        }
        Says(client, "/sethud minscale 0.24", ["13! minscale value out of range.", .. usage]);
        Says(client, "/sethud minscale 1.01", ["13! minscale value out of range.", .. usage]);
        Says(client, "/sethud", usage);
        Says(client, "/sethud size", ["13! Invalid type specified.", .. usage]);
        Says(client, "/sethud size 1", ["13! Invalid type specified.", .. usage]);
        Assert.Equal((5999.5f, 20000f, 1f), Now());
        Says(client, "/resethud", "1 Hud option values have been reset.");
        Assert.Equal((1000f, 6000f, 0.5f), Now());
    });

    private static string Entries(EnbClientAvatarObject person) => Convert.ToHexString(new ReadOnlySpan<byte>(person.FE8.Data(), person.FE8.Length()));

    [InstalledRetailFact(windowsOnly: true)]
    public void AWordToOnePlayer() => With(client =>
    {
        var chat = Chat(client);
        // Without a person of the player nothing goes out; the one is chosen all the same.
        Goes(client, "/tell Ann hello");
        Assert.Equal((6, "Ann\0"), (chat.Channel148, Encoding.Latin1.GetString(chat.Player)));
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "");
        var person = client.FindAvatar(9)!;
        foreach (string line in new[] { "/tell Bo  \t hello there ", "/t Bo hello there" })
        {
            var (sent, said) = Type(client, line);
            Assert.Equal((Asked(1, "Bo", "", "hello there", Entries(person)), "10 To Bo: hello there"), (Assert.Single(sent), Assert.Single(said)));
            Assert.Contains(Hex("hello there"), Entries(person));
            Assert.Equal((6, "Bo\0"), (chat.Channel148, Encoding.Latin1.GetString(chat.Player)));
        }
        foreach (string line in new[] { "/tell", "/tell ", "/tell Bo", "/tell Bo " }) Says(client, line, "6 Usage: /tell <player> <message>.");
        var (sentTo, toldTo) = Type(client, "/tellBo hi");       // five letters are enough, and the sixth is lost
        Assert.Equal((Asked(1, "o", "", "hi", Entries(person)), "10 To o: hi"), (Assert.Single(sentTo), Assert.Single(toldTo)));
        foreach (string line in new[] { "/t", "/t ", "/t Bo" }) Says(client, line, "6 Usage: /t <player> <message>.");
        chat.SelectChannel(0);
        Goes(client, "/to Bo hi", Line("/to Bo hi", 4));

        // The one who wrote last.
        foreach (string line in new[] { "/reply hi", "/r hi" }) Says(client, line, "11 Unable to reply - nothing to reply to.");
        Says(client, "/r", "11 Unable to reply - no one to reply to.");
        fixed (byte* cy = "Cy\0"u8) chat.HeardFrom(cy);
        foreach (string line in new[] { "/reply  hi ", "/r  hi " })
        {
            var (sent, said) = Type(client, line);
            Assert.Equal((Asked(1, "Cy", "", " hi ", Entries(person)), "10 To Cy:  hi "), (Assert.Single(sent), Assert.Single(said)));
        }
        foreach (string line in new[] { "/reply", "/reply ", "/r", "/r " })
        {
            Assert.False(chat.Reply1E8!.Open7C);
            Goes(client, line);
            Assert.True(chat.Reply1E8.Open7C);
            chat.Reply1E8.Close();
        }
        Goes(client, "/ready", Line("/ready", 4));

        // Without a command, to the one that is chosen: one who has a person, and one who has none.
        fixed (byte* cy = "Cy\0"u8) chat.SelectPlayer(cy);
        var (toCy, told) = Type(client, "a word");
        Assert.Equal((Asked(1, "Cy", "", "a word", Entries(person)), "10 To Cy: a word"), (Assert.Single(toCy), Assert.Single(told)));
        (toCy, told) = Type(client, "/nothing");       // no command: he gets it, and it is not said that he does
        Assert.Equal((Asked(1, "Cy", "", "/nothing", Entries(person)), 0), (Assert.Single(toCy), told.Length));
        client.PlayerObjectId = 10;
        (toCy, told) = Type(client, "a word");
        Assert.Equal((Asked(1, "Cy", "", "a word"), "10 To Cy: a word"), (Assert.Single(toCy), Assert.Single(told)));
        client.PlayerObjectId = 9;
        Assert.Empty(_reports);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ALineToAChannel() => With(client =>
    {
        foreach (var (word, option, name) in new[]
        {
            ("gen", "General", "General"), ("ooc", "OOC", "OOC"), ("mkt", "Market", "Market"), ("new", "Newbie", "New Players"), ("jen", "Jenquai", "Jenquai"), ("ter", "Terran", "Terran"), ("pro", "Progen", "Progen"),
            ("exp", "Explorers", "Explorers"), ("tra", "Traders", "Tradesmen"), ("war", "Warriors", "Warriors"), ("sen", "Sentinels", "Sentinels"), ("def", "Defenders", "Defenders"), ("enf", "Enforcers", "Enforcers"),
        })
        {
            var on = client.Options!.FindBoolean(Encoding.Latin1.GetBytes("Channel_" + option));
            on->Value = 0;
            Says(client, $"/{word} hi", "11 Not monitoring that channel.");
            on->Value = 1;
            Goes(client, $"/{word}  a word ", Asked(0, "", name, "a word"));
            Says(client, "/" + word, "11 No message to send.");
            Says(client, $"/{word}   ", "11 No message to send.");
            Goes(client, $"/{word}s hi", Line($"/{word}s hi", 4));
        }
        Says(client, "/rad hi", "11 Not monitoring a private channel.");
        Goes(client, "/radio hi", Line("/radio hi", 4));

        // Where the chat stands.
        var chat = Chat(client);
        Goes(client, "a word", Line("a word", 4));
        Assert.True(chat.SelectChannel(1));
        Goes(client, "a word", Line("a word", 3));
        Goes(client, "");
        Assert.Empty(_reports);
    });

    /// <summary>What becomes of the lines: ten are kept, not the same one twice, and nothing stays when the client ends.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheLinesAreKept() => With(client =>
    {
        var input = Chat(client).Input140!;
        string Kept(int i) => input.Line48(i) == 0 ? "" : Marshal.PtrToStringAnsi(input.Line48(i))!;
        Type(client, "");
        Assert.Equal(("", 0, 0), (Kept(0), input.NextLine70, input.ShownLine74));
        Type(client, "one");
        Type(client, "/camp");
        Type(client, "/camp");
        Assert.Equal(("one", "/camp", "", 2, 1), (Kept(0), Kept(1), Kept(2), input.NextLine70, input.ShownLine74));
        for (int i = 0; i < 40; i++)
        {
            Type(client, $"line {i:00}");
            Assert.Equal(($"line {i:00}", (i + 2) % 10), (Kept((i + 2) % 10), input.ShownLine74));
            Assert.InRange(input.NextLine70, 0, 9);
        }
        input.SetActive(true);
        foreach (string shown in new[] { "line 39", "line 38", "line 37" })
        {
            var up = new EnbInputEvent { Key = 0x26 };
            input.OnEvent(ref up, 0.5f, 0.5f, 0x100);
            Assert.Equal(shown, Encoding.Latin1.GetString(EnbGadget.TextOf(input.CopyText())));
        }
        Assert.True(input.Recalled7C);
        var enter = new EnbInputEvent { Key = 0xD };
        int next = input.NextLine70;
        input.OnEvent(ref enter, 0.5f, 0.5f, 0x100);
        Assert.Equal((next, false, false), (input.NextLine70, input.Recalled7C, input.Active3C));     // the one that was brought back is not kept again
        Assert.True(EnbGadget.TextOf(input.CopyText()).IsEmpty);
    });

    private static EnbShipAuxData* Ship(EnbSClient client) => (EnbShipAuxData*)client.FindClientObjectByObjectId(9)!.AuxDataTree;

    /// <summary>Where the chat stands: the group, the guild, his private channel and a public one.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ALineToWhereTheChatStands() => With(client =>
    {
        var chat = Chat(client);
        fixed (byte* name = Z("Bo"))
        {
            var group = &((EnbLocalPlayerAuxData*)client.LocalPlayer.Player)->GroupInfo;
            group->Object.Property.State = 1;
            ref byte* member = ref ((EnbGroupMemberAuxData*)group->Members.Begin[1])->Name.Value;
            member = name;
            Assert.True(chat.SelectChannel(3));
            Goes(client, "a word", Line("a word", 1));
            member = null;
            Says(client, "a word", "11 Not in a group.");
        }
        Ship(client)->GuildRank.Value = 0;
        Assert.True(chat.SelectChannel(2));
        Goes(client, "a word", Line("a word", 2));
        Ship(client)->GuildRank.Value = (EnbGuildRank)(-1);
        Says(client, "a word", "11 Not in a guild.");
        chat.SetPrivateChannel("miners"u8);
        Assert.True(chat.SelectChannel(4));
        Goes(client, "a  word", Asked(0, "", "miners", "a  word"));
        Goes(client, "/rad  hi there", Asked(0, "", "miners", "hi there"));
        Says(client, "/rad", "11 No message to send.");
        client.Options!.FindBoolean("Channel_General"u8)->Value = 1;
        chat.RebuildDestinations();
        for (int i = 0; i < 20 && chat.Channel148 != 5; i++) chat.NextDestination(false);
        Assert.Equal(5, chat.Channel148);
        string open = Encoding.Latin1.GetString(chat.PublicName[..^1]);
        Goes(client, "a word", Asked(0, "", open, "a word"));
        Assert.Empty(_reports);
    });

    private sealed class Station : IEnbCockpitView, IEnbServerStation, IEnbServerRoom
    {
        public int Reset;
        public void GoToSafeSpot00640150() => Reset++;
        public IEnbServerRoom? Room60 { get; set; }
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

    /// <summary>In a station the player's person says it: what it does and says goes out as entries, and the words of them as a line.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ALineInAStation() => With(client =>
    {
        var station = new Station();
        client.CockpitView135C = station;
        client.ActiveView1350 = station;
        Goes(client, "/starbase reset");       // no room yet
        station.Room60 = station;
        Goes(client, "/Starbase Reset");
        Assert.Equal(1, station.Reset);
        Goes(client, "hello there");           // nobody to say it
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "");
        var person = client.FindAvatar(9)!;
        string Says5E() => $"5E {Me}01{Size(person.FE8.Length())}{Entries(person)}0000";
        var (sent, said) = Type(client, "hello there");
        Assert.Equal([Says5E(), Line("hello there", 4)], sent);
        Assert.Empty(said);
        Assert.True(Chat(client).SelectChannel(1));
        (sent, _) = Type(client, "well (smile) then");
        Assert.Equal([Says5E(), Line("well (smile) then", 3)], sent);
        // Only something to do: no words, so no line.
        (sent, _) = Type(client, "/happy");
        Assert.Equal(person.FE8.HasText() ? 2 : 1, sent.Length);
        Assert.Equal(Says5E(), sent[0]);
        Assert.False(person.FE8.HasText());
        client.ActiveView1350 = client.MainView1354;
        client.CockpitView135C = null;
        Assert.Empty(_reports);
    });

    /// <summary>Not as in retail: what a ship can do belongs to space. In a station the ship hears none of it; "/wave" is the hand of the person, as "Wave" in the menu, and the others are nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatAShipCanDoIsNotForAStation() => With(client =>
    {
        string[] words = ["/wave", "/loop", "/dive", "/roll", "/rightroll", "/leftroll", "/spin", "/rightspin", "/leftspin"];
        var station = new Station();
        client.CockpitView135C = station;
        client.ActiveView1350 = station;
        foreach (string word in words) Goes(client, word);          // nobody to do it
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "");
        var person = client.FindAvatar(9)!;
        string Says5E() => $"5E {Me}01{Size(person.FE8.Length())}{Entries(person)}0000";
        foreach (string word in words[1..]) Goes(client, word);
        fixed (byte* command = EnbChatPanel.EmoteCommand(22)) ((IEnbInterfaceClient)client).PlayEmote00781760(person, command); // "Wave" of the menu
        string wave = Says5E();
        Assert.False(person.FE8.HasText());
        foreach (string word in new[] { "/wave", "/wave ", "/waves" }) Goes(client, word, wave);
        // With words they are said too, when those in the room hear the chat; else the line goes its way.
        var (sent, said) = Type(client, "/wave hello all");
        Assert.Equal([Says5E(), Line("hello all", 4)], sent);
        Assert.StartsWith(wave.Split(' ')[1][14..22], Entries(person));
        Assert.Empty(said);
        Chat(client).SetPrivateChannel("miners"u8);
        Assert.True(Chat(client).SelectChannel(4));
        Goes(client, "/wave", wave);
        Goes(client, "/wave ", wave);
        Goes(client, "/wave hello all", Asked(0, "", "miners", "/wave hello all"));
        Assert.True(Chat(client).SelectChannel(1));
        Assert.Equal(Line("hello all", 3), Type(client, "/wave hello all").Sent[1]);
        // The people of the game's own: one has another name for it, one has none.
        foreach (var (personality, does) in new[] { (7, true), (8, false) })
        {
            person.Nlp!.Personality = EnbPersonalityManager.Current!.GetPersonality(personality);
            sent = Type(client, "/wave").Sent;
            Assert.Equal((does ? 1 : 0, false), (sent.Length, does && person.FE8.HasText()));
        }
        client.ActiveView1350 = client.MainView1354;
        client.CockpitView135C = null;
        foreach (string word in words) Assert.StartsWith("A1 ", Assert.Single(Type(client, word).Sent));
        Assert.Empty(_reports);
    });

    /// <summary>"/fps": with the Modern UI the counter stands in the title of the window, without it the original's on the picture. A change of the interface takes the counter along, so "/fps" switches off what is seen.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheCounterOfFramesByTheInterface() => With(client =>
    {
        bool modern = true;
        var titles = new List<string>();
        var title = new EnbNextFrameTitle(client, () => modern, static () => "EnbNext: Jenna", titles.Add);
        client.OwnCommands = new EnbNextCommands(title);
        long now = 0;
        void Pass(int frames, int milliseconds)
        {
            for (int i = 0; i < frames; i++) title.Step(now += milliseconds * System.Diagnostics.Stopwatch.Frequency / 1000);
        }
        now = System.Diagnostics.Stopwatch.Frequency;
        Pass(100, 10);
        Goes(client, "/fps");
        Assert.Equal((true, false, 0), (title.IsShown, client.Byte1155, titles.Count));
        Pass(101, 10);
        Assert.Equal(["EnbNext: Jenna — 100.0 FPS | 10.00 ms", "EnbNext: Jenna — 100.0 FPS | 10.00 ms"], titles);
        titles.Clear();
        Pass(25, 20);
        Goes(client, "/FPS now"); // the first letters, as in retail
        Assert.Equal((false, "EnbNext: Jenna — 50.0 FPS | 20.00 ms", "EnbNext: Jenna"), (title.IsShown, titles[0], titles[^1]));
        titles.Clear();
        Pass(100, 10);
        Assert.Empty(titles);
        Goes(client, "/fps");
        Pass(51, 10);
        Goes(client, "/fps");
        Assert.Equal(["EnbNext: Jenna — 100.0 FPS | 10.00 ms", "EnbNext: Jenna"], titles); // the pause does not count

        // Shown in the title, and the player goes back to the original interface: it is on the picture now, and "/fps" switches it off.
        client.Byte1155 = false;
        client.DebugPage14EC = 0;
        Goes(client, "/fps");
        modern = false;
        Pass(1, 10);
        Assert.Equal((false, true, 1, "EnbNext: Jenna"), (title.IsShown, client.Byte1155, client.DebugPage14EC, titles[^1]));
        titles.Clear();
        Pass(100, 10);
        Says(client, "/fps", "17 FPS reporting disabled.");
        Says(client, "/fps", "17 FPS reporting enabled.");
        modern = true;
        Pass(1, 10);
        Assert.Equal((true, false, 0), (title.IsShown, client.Byte1155, client.DebugPage14EC));
        Goes(client, "/fps");
        Pass(1, 10);
        Assert.Equal((false, false, "EnbNext: Jenna"), (title.IsShown, client.Byte1155, titles[^1]));
        // Without a title bar it stands on the picture, and what was counted goes along.
        bool hasTitle = false;
        title = new EnbNextFrameTitle(client, () => modern, static () => "EnbNext: Jenna", titles.Add, () => hasTitle);
        client.OwnCommands = new EnbNextCommands(title);
        titles.Clear();
        Goes(client, "/fps");
        Pass(51, 10);
        Assert.Equal(("100 FPS | 10.00 ms", "EnbNext: Jenna"), (title.OnPicture, Assert.Single(titles)));
        long between = GC.GetAllocatedBytesForCurrentThread();
        Pass(49, 10);
        Assert.Equal(between, GC.GetAllocatedBytesForCurrentThread());
        hasTitle = true;
        Pass(1, 10);
        Assert.Equal((null, "EnbNext: Jenna — 100.0 FPS | 10.00 ms"), (title.OnPicture, titles[^1]));
        hasTitle = false;
        Pass(1, 10);
        Assert.Equal(("100 FPS | 10.00 ms", "EnbNext: Jenna"), (title.OnPicture, titles[^1]));
        Goes(client, "/fps");
        Assert.Equal((null, false), (title.OnPicture, title.IsShown));
        // None is shown: nothing is made.
        long before = GC.GetAllocatedBytesForCurrentThread();
        Pass(1000, 10);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheNamesUnderTheMouseAreForThoseWhoMadeTheGame() => With(client =>
    {
        var radar = (EnbRadarSystem)client.MainView1354!.Radar80!;
        fixed (byte* player = Z("Bo"), maker = Z("Bo [DEV]"))
        {
            var ship = Ship(client);
            ref byte* owner = ref ship->Owner.Value;
            byte* before = owner;
            ship->Owner.Property.State = 1;
            try
            {
            owner = player;
            Goes(client, "/art name", Line("/art name", 4));
            owner = maker;
            Says(client, "/Art Name", "17 Showing of objects under mouse.");
            Assert.True(radar.ShowsNames4D);
            Says(client, "/art name", "17 No longer showing name of objects under mouse.");
            Assert.False(radar.ShowsNames4D);
            Goes(client, "/art_name", Line("/art_name", 4));
            }
            finally { owner = before; }
        }
    });

    private sealed class Own : IEnbOwnCommands
    {
        public readonly List<string> Seen = [];
        public bool Run(ReadOnlySpan<byte> line)
        {
            Seen.Add(Encoding.Latin1.GetString(line));
            return line.SequenceEqual("/reconnect"u8);
        }
    }

    /// <summary>Next's own commands come first, and a line that is none of them goes its way.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void NextsOwnCommandsComeFirst() => With(client =>
    {
        var own = new Own();
        client.OwnCommands = own;
        Goes(client, "/reconnect");
        Goes(client, "/beacon", "8E 0000000901");
        Goes(client, "/reconnec", Line("/reconnec", 4));
        Goes(client, "a word", Line("a word", 4));
        Assert.Equal(["/reconnect", "/beacon", "/reconnec"], own.Seen);
    });

    /// <summary>From the keys to the line that goes out, in frames of the client.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ThePlayerTypesALine() => With(client =>
    {
        EnbInputHandlers.Host = new EnbInputGadgetTests.Window();
        var input = Chat(client).Input140!;
        Chat(client).Window138!.OpenInput(false);
        Assert.True(input.Active3C);
        foreach (char key in "HI YOU\r")
            foreach (int up in new[] { 0, 0x1000 })
            {
                var e = new EnbInputEvent { Key = key, Flags = (ushort)up, X = 0.5f, Y = 0.5f };
                EnbInputHandlers.PutEvent(ref e);
            }
        for (int i = 0; i < 20; i++) Frame(client);
        Assert.False(input.Active3C);
        Assert.Equal(Line("hi you", 4), Assert.Single(s_sent), ignoreCase: true);
    });

    /// <summary>A round of lines of each kind leaves no block and makes nothing. (What the chat makes of a line that it shows is measured with the chat)</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredRoundsLeaveNothing() => With(client =>
    {
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "");
        client.Listens = false;
        s_quiet = true;
        string[] lines = ["/chat channel Den say a word", "/chat ignore Bo", "/chat nonsense", "/gen a word", "/beacon", "/group accept", "/spin", "/g a word", "/nothing", "a word", "/deco", "/starbase reset", ""];
        client.Options!.FindBoolean("Channel_General"u8)->Value = 1;
        var input = Chat(client).Input140!;
        byte[][] bytes = [.. lines.Select(Z)];
        Round();
        Round();
        uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        EnbAllocations.None(100, Round);
        Assert.Equal(used, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());

        void Round()
        {
            foreach (byte[] line in bytes)
            {
                input.SetActive(true);
                fixed (byte* text = line) input.SetText(text, false);
                var e = new EnbInputEvent { Key = 0xD };
                input.OnEvent(ref e, 0.5f, 0.5f, 0x100);
            }
        }
    });
}
