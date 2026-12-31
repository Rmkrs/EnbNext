using System.Globalization;
using System.Text;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What the packets of the server's messages do: the lines of the chat, the lines over the screen, the time and the questions.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbMessagePacketTests : EnbEffectPacketTestBase
{
    private EnbPacketTestClient _client => Client;

    private static EnbPacketTestFrame Counted(int number, string text) => new EnbPacketTestFrame().Short((short)(text.Length + 1)).Byte((byte)number).Text(text);
    private static EnbPacketTestFrame Dialog(int type, string text) => new EnbPacketTestFrame().Short((short)(text.Length + 1)).Int(type).Text(text);
    private static EnbPacketTestFrame Line(string text, string kind, int time, int priority) => new EnbPacketTestFrame().Text(text).Text(kind).Int(time, priority);

    [Fact]
    public void AMessageIsALineOfTheChatInItsColour()
    {
        Run(0x1D, Counted(200, "Docking."));
        Assert.Equal([(200, "Docking.", false)], _client.Chat);
        Assert.Empty(_client.Asked);
    }

    [Fact]
    public void OnlyTheInvitationToAGroupAsks()
    {
        Run(0x1E, Counted(0, "no"));
        Run(0x1E, Counted(2, "no"));
        Assert.Empty(_client.Asked);
        Run(0x1E, Counted(1, "Join us?"));
        Assert.Equal([("GROUP_INVITE", false, "Join us?", 0x140, false, false)], _client.Asked);
        Assert.Empty(_client.Chat);
    }

    [Fact]
    public void WithoutAViewNothingIsAskedAndWithoutTheLinesNothingIsShown()
    {
        _client.HasView = _client.HasLines = false;
        Run(0x1E, Counted(1, "Join us?"));
        Run(0x62, Dialog(0, "Well."));
        foreach (short opcode in (short[])[0x20, 0x21, 0x22]) Run(opcode, Line("a", "b", 1, 2));
        Run(0x23, new EnbPacketTestFrame().Text("a"));
        Run(0x24, new EnbPacketTestFrame());
        Assert.Empty(_client.Asked);
        Assert.Empty(_client.Lines);
    }

    [Theory]
    [InlineData(0x20, 5)]       // the packet's own
    [InlineData(0x21, 7)]
    [InlineData(0x22, 3)]
    public void ALineOverTheScreenHasItsPriorityFromThePacketOnlyIn20(short opcode, int priority)
    {
        Run(opcode, Line("Entering Sol", "SectorName", 4000, 5));
        Assert.Equal([$"Entering Sol|4000|SectorName|{priority}"], _client.Lines);
    }

    [Fact]
    public void TheSuperLineIsShownAndTheLinesAreCleared()
    {
        Run(0x23, new EnbPacketTestFrame().Text("Welcome"));
        Run(0x24, new EnbPacketTestFrame());
        Assert.Equal(["super Welcome", "clear"], _client.Lines);
    }

    [Theory]
    [InlineData(0, "OK", true)]
    [InlineData(1, "YES_NO", false)]
    [InlineData(2, "OK_CANCEL", false)]
    [InlineData(3, "server_message", true)]
    [InlineData(-1, "server_message", true)]
    public void ADialogAsksWithTheAnswersOfItsKind(int type, string name, bool closes)
    {
        Run(0x62, Dialog(type, "Are you sure?"));
        Assert.Equal([(name, false, "Are you sure?", 0x140, closes, false)], _client.Asked);
    }

    [Fact]
    public void TheTimeIsTwoLinesTheServersAndThatOfThisPc()
    {
        long before = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        Run(0x60, new EnbPacketTestFrame().Byte(9).Int(1_000_000_000));
        long after = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        Assert.Equal(2, _client.Chat.Count);
        Assert.Equal((9, "Server Time: " + Local(1_000_000_000), false), _client.Chat[0]);
        string[] possible = [.. Enumerable.Range(0, (int)(after - before) + 1).Select(i => "Local Time: " + Local(before + i))];
        Assert.Contains(_client.Chat[1].Text, possible);
        Assert.Equal(9, _client.Chat[1].Kind);
    }

    private static string Local(long seconds) => DateTimeOffset.FromUnixTimeSeconds(seconds).LocalDateTime.ToString("ddd MMM dd HH:mm:ss yyyy", CultureInfo.InvariantCulture) + "\n";

    [Fact]
    public void ATimeIsWrittenAsTheCLibraryWritesIt()
    {
        Span<byte> room = stackalloc byte[EnbCTime.Size];
        string text = Encoding.ASCII.GetString(EnbCTime.Format(new DateTimeOffset(new DateTime(1980, 1, 2, 2, 3, 55, DateTimeKind.Local)).ToUnixTimeSeconds() is var at ? (int)at : 0, room));
        Assert.Equal("Wed Jan 02 02:03:55 1980\n", text);
        Assert.Equal("(null)", Encoding.ASCII.GetString(EnbCTime.Format(-1, room)));
        Assert.Equal(25, EnbCTime.Format(0, room).Length);
        Assert.Equal(25, EnbCTime.Format(int.MaxValue, room).Length);
    }

    [Fact]
    public void ATimeBelowZeroIsNoTime()
    {
        Run(0x60, new EnbPacketTestFrame().Byte(1).Int(-5));
        Assert.Equal("Server Time: (null)", _client.Chat[0].Text);
    }

    //

    private static byte[] Title(string text)
    {
        var title = new byte[0x41];
        Encoding.ASCII.GetBytes(text).CopyTo(title, 0);
        return title;
    }

    [Fact]
    public void TheListOfNotesIsALineForEachAndHowToReadOne()
    {
        Run(0xB7, new EnbPacketTestFrame().Net(7, 1_000_000_000).Byte(Title("Megan")).Net(12345, -1).Byte(Title(new string('x', 0x41))).Byte(new byte[6]));
        string when = Local(1_000_000_000).TrimEnd('\n');
        Assert.Equal([(6, $"  7 : Megan : {when}", false), (6, $"12345 : {new string('x', 0x41)} : (null", false), (6, "Usage: /mail read X or /mail delete X", false)], _client.Chat);
    }

    [Theory]
    [InlineData(0, "  0")]
    [InlineData(99, " 99")]
    [InlineData(-5, " -5")]
    [InlineData(-1234, "-1234")]
    public void TheNumberOfANoteHasThreePlaces(int number, string text)
    {
        Run(0xB7, new EnbPacketTestFrame().Net(number, 0).Byte(Title("a")).Byte(new byte[3]));
        Assert.StartsWith(text + " : a : ", _client.Chat[0].Text);
    }

    [Fact]
    public void ANoteIsShownLineByLineWithoutTheEmptyOnes()
    {
        Run(0xB8, new EnbPacketTestFrame().Net(1_000_000_000).Byte(Title("Megan")).Text("\r\nHello,\r\n\r\nsee you\nsoon."));
        Assert.Equal(["From: Megan", "Sent: " + Local(1_000_000_000).TrimEnd('\n'), "Hello,", "see you", "soon."], _client.Chat.Select(static line => line.Text));
        Assert.All(_client.Chat, static line => Assert.Equal((6, false), (line.Kind, line.Plain)));
        _client.Chat.Clear();
        Run(0xB8, new EnbPacketTestFrame().Net(-1).Byte(Title(new string('y', 0x41))).Text(""));
        Assert.Equal(["From: " + new string('y', 0x41), "Sent: (null"], _client.Chat.Select(static line => line.Text));
    }

    private readonly List<int> _reports = [];

    // The lines retail reports while this is done.
    private int[] Reports(Action act)
    {
        var before = EnbRetailReport.DiagnosticManager;
        _reports.Clear();
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _reports.Add(line);
        try { act(); }
        finally { EnbRetailReport.DiagnosticManager = before; }
        return [.. _reports];
    }

    private EnbClientGameObject Ship(uint id)
    {
        var obj = EnbClientGameObject.Create(_client, 0, id);
        _client.AddGameObject(obj);
        return obj;
    }

    [Fact]
    public void AnEmoteWaitsForItsObject()
    {
        var ship = Ship(0x01020304);
        var body = new EnbPacketTestFrame().Net(0x01020304).Int(9);
        Assert.Empty(Reports(() => Run(0xA2, body)));
        Assert.Empty(Reports(() => Run(0xA2, body)));
        Assert.Equal([0x902], Reports(() => Run(0xA2, new EnbPacketTestFrame().Net(5).Int(9))));
        var emotes = EnbEmoteData.FindOrCreate(ship, false);
        Assert.Equal((2, EnbEmoteData.None), (emotes->WaitingCount, emotes->Shown3C));
        emotes->Update(ship);           // no emote has the number 9: it is over at once, without a sound
        Assert.Equal((1, EnbEmoteData.None, true), (emotes->WaitingCount, emotes->Shown3C, emotes->Sound44 == null));
    }

    private static EnbPacketTestFrame Call(int type) => new EnbPacketTestFrame().Int(77, type).Byte(1);

    [Fact]
    public void TheWindowOfTheGroupHearsWhatCameOfACall()
    {
        Assert.Equal([0xC3D], Reports(() => Run(0xBD, Call(0xF))));
        _client.MainView1354 = (EnbMainView)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(EnbMainView));
        try
        {
            _client.HasGroup = false;
            Assert.Equal([0xC40], Reports(() => Run(0xBD, Call(0xF))));
            Assert.False(_client.LooksForGroup13C0);
            _client.HasGroup = true;
            Assert.Empty(Reports(() =>
            {
                Run(0xBD, Call(0xD));
                Run(0xBD, Call(0xF));
                Assert.True(_client.LooksForGroup13C0);
                Run(0xBD, Call(0xE));
                Assert.False(_client.LooksForGroup13C0);
                Run(0xBD, Call(0x11));
            }));
            Assert.Equal(["start", "stop", "player 77"], _client.Heard);
            foreach (int type in (int[])[0xC, 0x10, 0x12, -1]) Assert.Equal([0xC61], Reports(() => Run(0xBD, Call(type))));
            _client.Leads = true;       // who leads a group is not told, but it is kept
            Run(0xBD, Call(0xF));
            Assert.True(_client.LooksForGroup13C0);
            Run(0xBD, Call(0xE));
            Assert.False(_client.LooksForGroup13C0);
            Assert.Equal(3, _client.Heard.Count);
            _client.ShowsCockpit = true;        // in a station
            Run(0xBD, Call(0x11));
            Assert.Equal(3, _client.Heard.Count);
        }
        finally { _client.MainView1354 = null; }
    }

    [Fact]
    public void AnActionToConfirmGoesToTheClient()
    {
        Run(0xBE, new EnbPacketTestFrame().Net(1, 0x01020304).Shared("Jump?"));
        Run(0xBF, new EnbPacketTestFrame().Net(1, 0x01020304));
        Assert.Equal([$"offer Jump? {0x01020304} 1", $"end 1 {0x01020304}"], _client.Heard);
    }

    // An entry of what somebody says: its type, a value, the length and the data.
    private static byte[] Entry(byte type, string text = "") => [type, 0, (byte)(text.Length + (type == 1 ? 1 : 0)), 0, .. Encoding.ASCII.GetBytes(text), .. new byte[type == 1 ? 1 : 0]];

    private static EnbPacketTestFrame Speech(int ship, int colour, params byte[][] entries)
    {
        byte[] all = [.. entries.SelectMany(static entry => entry)];
        return new EnbPacketTestFrame().Short((short)all.Length).Byte((byte)colour).Int(ship).Byte(all);
    }

    private EnbClientAvatarObject Person(uint id, string first, string last)
    {
        var data = EnbClientAvatarData.CreateDefault(0, 0, 0);
        data.Bytes.AsSpan(0xD4, 0x28).Clear();
        Encoding.ASCII.GetBytes(first).CopyTo(data.Bytes, 0xD4);
        Encoding.ASCII.GetBytes(last).CopyTo(data.Bytes, 0xE8);
        var avatar = new EnbClientAvatarObject(data, 0, 0, null);
        _client.Avatars.Set(id, avatar);
        return avatar;
    }

    [Fact]
    public void WhoIsThereSpeaksAndAPrivateWordIsALineToo()
    {
        try
        {
            var person = Person(5, "Megan", "Dax");
            var self = Person(1, "Me", "");
            byte[][] said = [Entry(3), Entry(1, "Hello "), Entry(2, "xy"), Entry(1, "there"), Entry(8)];
            Run(0x5F, Speech(6, 3, said));          // nobody
            Assert.Equal((0, true), (_client.Chat.Count, person.FE8.Buffer == null));
            (person.F214, person.F220, person.F24C) = (0, 1, 7);
            Run(0x5F, Speech(5, 2, said));          // to all: he speaks, no line
            Assert.Equal((1, 1, 0, -1), (person.F208, person.F214, person.F220, person.F24C));
            Assert.True(person.FE8.HasText());
            Assert.Empty(_client.Chat);
            Assert.Empty(_client.Heard);
            Run(0x5F, Speech(5, 3, said));
            Run(0x5F, Speech(5, 4, said));
            Assert.Equal([(3, "Megan Dax (private): Hello there", false), (4, "Megan Dax (group): Hello there", false)], _client.Chat);
            Assert.Equal(["speaker 5", "from Megan Dax", "speaker 5"], _client.Heard);
            (person.F210, person.F20C) = (0, 2);
            Run(0x5F, Speech(5, 2, Entry(6), Entry(8)));        // he sits down
            Assert.Equal(0, person.F20C);
            Run(0x5F, Speech(5, 3, Entry(3), Entry(8)));        // nothing to read
            Run(0x5F, Speech(1, 3, said));                      // the player's own words
            Assert.Equal((2, 4), (_client.Chat.Count, _client.Heard.Count));
            Assert.Equal(1, self.F208);
            _client.HasChat = false;
            Run(0x5F, Speech(5, 3, said));
            Assert.Equal((3, 4), (_client.Chat.Count, _client.Heard.Count));
        }
        finally { _client.Avatars.ReleaseAll(); }
    }

    // What sounds while this is done.
    private static List<string> Sounds(Action act)
    {
        List<string> sounds = [];
        var before = EnbNext.RetailRender.EnbRslSoundSystem.LoadAudioResource;
        EnbNext.RetailRender.EnbRslSoundSystem.LoadAudioResource = (name, bus) =>
        {
            sounds.Add(Encoding.ASCII.GetString(name[..name.IndexOf((byte)0)]) + " " + bus);
            return null;
        };
        try { act(); }
        finally { EnbNext.RetailRender.EnbRslSoundSystem.LoadAudioResource = before; }
        return sounds;
    }

    [Fact]
    public void APrivateWordSoundsAndLeavesNoBlock()
    {
        try
        {
            Person(5, "Megan", "Dax");
            byte[][] said = [Entry(1, "Hello"), Entry(8)];
            Assert.Equal(["private_message_beep 2"], Sounds(() => Run(0x5F, Speech(5, 3, said))));
            Assert.Empty(Sounds(() => Run(0x5F, Speech(5, 2, said))));
            var heap = EnbNext.RetailMath.EnbRetailHeap.GetGlobalMemoryAllocator();
            uint blocks = heap->GetUsedBlocks();
            for (int i = 0; i < 3; i++) Run(0x5F, Speech(5, 4, said));
            Assert.Equal(blocks, heap->GetUsedBlocks());
        }
        finally { _client.Avatars.ReleaseAll(); }
    }

    [Fact]
    public void WhatHasNoEndIsNotSaid()
    {
        try
        {
            var person = Person(5, "Megan", "");
            byte[][][] senseless = [[Entry(1, "Hello")], [], [[1, 0, 2, 0, 65, 66], Entry(8)], [[2, 0, 0xFF, 0xFF], Entry(8)], [[2, 0, 9, 0], Entry(8)], [[2, 0]], [[2, 8, 0xFD, 0xFF], Entry(8)]];
            foreach (var said in senseless) Assert.Single(Reports(() => Run(0x5F, Speech(5, 3, said))));
            Assert.True(person.FE8.Buffer == null);
            Assert.Empty(_client.Chat);
            person.F2F8 = 4;                        // he turns
            Assert.Empty(Reports(() => Run(0x5F, Speech(5, 2, Entry(1, "Hello"), Entry(8)))));
            Assert.True(person.FE8.Buffer == null);
            person.F2F8 = 0;
            person.F308 = 1f;                       // he walks
            Run(0x5F, Speech(5, 2, Entry(1, "Hello"), Entry(8)));
            Assert.True(person.FE8.Buffer == null);
            person.F308 = 0f;
            person.Nlp = null;
            _client.MakesReady = false;
            Assert.Contains(0xA90, Reports(() => Run(0x5F, Speech(5, 2, Entry(1, "Hello"), Entry(8)))));
            Assert.True(person.FE8.Buffer == null);
        }
        finally { _client.Avatars.ReleaseAll(); }
    }

    [Theory]
    [InlineData("Megan", "", "Megan")]
    [InlineData("Megan", "Dax", "Megan Dax")]
    [InlineData("ABCDEFGHIJKLMNOPQRST", "abcdefghijklmnopqrst", "ABCDEFGHIJKLMNOPQRST abcdefghijklmnopqrst")]
    public void ANameEndsWithItsRoom(string first, string last, string whole)
    {
        var data = new EnbClientAvatarData();
        Encoding.ASCII.GetBytes(first).CopyTo(data.Bytes, 0xD4);
        Encoding.ASCII.GetBytes(last).CopyTo(data.Bytes, 0xE8);
        byte* name = stackalloc byte[0x2A];
        int length = EnbClientAvatarData.FullName(data, name);
        Assert.Equal(whole, Encoding.ASCII.GetString(name, length));
        Assert.Equal(0, name[length]);
    }

    private sealed class Lines1280 : EnbInterfaceWindow, IEnbServerLines
    {
        private Lines1280() : base(null!, null!, 0) { }
        public void Show(byte* text, int milliseconds, byte* kind, int priority) { }
        public void ShowSuperLine(byte* text) { }
        public void Clear() { }
    }

    private sealed class Station : EnbClientView, IEnbCockpitView
    {
        public IEnbCockpitObject174? Object174 => null;
        public bool Byte18C { get; set; }
    }

    private static T Blank<T>() where T : class => (T)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(T));

    [Fact]
    public void TheSClientFindsTheQuestionOfTheViewThatIsShownAndTheLines()
    {
        var client = Blank<EnbSClient>();
        IEnbPacketSClient asked = client;
        Assert.Null(asked.ServerQuestion34);
        Assert.Null(asked.ServerLines1280);
        EnbQuestionWindow ofSpace = Blank<EnbQuestionWindow>(), ofStation = Blank<EnbQuestionWindow>();
        var space = client.MainView1354 = Blank<EnbMainView>();
        Assert.Null(asked.ServerQuestion34);
        space.Object34 = ofSpace;
        var station = Blank<Station>();
        station.Object34 = ofStation;
        client.CockpitView135C = station;
        Assert.Same(ofSpace, asked.ServerQuestion34);
        client.ActiveView1350 = station;
        Assert.Same(ofStation, asked.ServerQuestion34);
        var lines = Blank<Lines1280>();
        typeof(EnbSClient).GetProperty(nameof(EnbSClient.Lines1280))!.SetValue(client, lines);
        Assert.Same(lines, asked.ServerLines1280);
        // A window that cannot take the lines is reported, not passed over.
        typeof(EnbSClient).GetProperty(nameof(EnbSClient.Lines1280))!.SetValue(client, ofSpace);
        Lines.Clear();
        Assert.Null(asked.ServerLines1280);
        Assert.Single(Lines);
    }
}
